using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BullPen.NjeRje
{
    /// <summary>
    /// TCP/IP NJE (VMNET, Port 175) wire-protocol client for z/OS JES2, z/VM RSCS,
    /// MVS 3.8J + NJE38 (Hercules TCPNJE), and VM/370 CE RSCS TCPNJE.
    /// Implements 33-byte OPEN/ACK/NAK handshake, TTB/TTR framing, NCC Sign-On,
    /// SCB RLE compression/decompression, NJHG/NDHG/NJTG job/SYSOUT records, and NMR commands/messages.
    /// </summary>
    public sealed class NjeTcpClient : IDisposable
    {
        public const int DefaultPort = 175;

        // NJE Record Control Bytes (RCB)
        private const byte RcbSignOn = 0xF0;
        private const byte RcbNmr = 0x9A;
        private const byte RcbSysinBase = 0x90;
        private const byte RcbSysoutBase = 0xA0;

        // Sub-Record Control Bytes (SRCB)
        private const byte SrcbJobHeader = 0xC0;
        private const byte SrcbDatasetHeader = 0xE0;
        private const byte SrcbJobTrailer = 0xD0;
        private const byte SrcbNormalData = 0x80;
        private const byte SrcbAsaData = 0x90;

        private TcpClient _tcp;
        private NetworkStream _stream;
        private CancellationTokenSource _cts;
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private byte _ttrSeq;
        private int _jobSeqCounter;
        private int _outJobNumber = 100;

        // Active inbound SYSOUT accumulator
        private readonly StringBuilder _inSysout = new StringBuilder(8192);
        private int _inSysoutLines;
        private string _inJobName = "SYSOUT";
        private string _inJobId = "";
        private string _inOriginNode = "";
        private string _inOriginUser = "";
        private string _inClass = "A";
        private bool _inJobActive;

        public string LocalNode { get; private set; } = "BULLPEN";
        public string RemoteNode { get; private set; } = "MVS38J";
        public bool IsConnected => _tcp != null && _tcp.Connected && _stream != null;
        public bool IsSignedOn { get; private set; }
        public long BytesSent { get; private set; }
        public long BytesReceived { get; private set; }

        public event Action<string> OnLog;
        public event Action<string> OnMessageReceived;
        public event Action<NjeRjeSysoutJob> OnSysoutJobReceived;
        public event Action<bool, string> OnStateChanged;
        public event Action OnTxPulse;
        public event Action OnRxPulse;

        public async Task<bool> ConnectAsync(string host, int port, string localNode, string remoteNode, string password = "")
        {
            Disconnect();
            LocalNode = NormalizeNodeName(localNode, "BULLPEN");
            RemoteNode = NormalizeNodeName(remoteNode, "MVS38J");
            if (port <= 0) port = DefaultPort;

            try
            {
                Log($"[NJE-TCP] Connecting to {host}:{port} ({LocalNode} -> {RemoteNode})...");
                _tcp = new TcpClient { NoDelay = true };
                _cts = new CancellationTokenSource();

                using var connectTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token, connectTimeout.Token);
                await _tcp.ConnectAsync(host, port, linked.Token);
                _stream = _tcp.GetStream();

                // 1. Send 33-byte VMNET OPEN control record
                byte[] localIp = GetIpv4Bytes(_tcp.Client.LocalEndPoint as IPEndPoint);
                byte[] remoteIp = GetIpv4Bytes(_tcp.Client.RemoteEndPoint as IPEndPoint);
                byte[] openRec = BuildOpenControlRecord(LocalNode, localIp, RemoteNode, remoteIp);
                await SendRawAsync(openRec, linked.Token);
                Log($"[NJE-TCP] Sent OPEN ({LocalNode} -> {RemoteNode})");

                // 2. Read 33-byte ACK/NAK response
                byte[] resp = await ReadExactAsync(_stream, 33, linked.Token);
                if (resp == null)
                    throw new IOException("Peer closed connection during OPEN handshake.");

                BytesReceived += resp.Length;
                OnRxPulse?.Invoke();
                string verb = EbcdicCodec.Decode(resp, 0, 8).Trim();
                string peerNode = EbcdicCodec.Decode(resp, 8, 8).Trim();
                if (!string.IsNullOrEmpty(peerNode)) RemoteNode = peerNode;

                if (!string.Equals(verb, "ACK", StringComparison.OrdinalIgnoreCase))
                {
                    byte reason = resp[32];
                    throw new IOException($"NJE OPEN rejected by {RemoteNode}: {verb} (R=0x{reason:X2})");
                }
                Log($"[NJE-TCP] Received ACK from {RemoteNode}. Sending NJE Sign-On (NCC 'I')...");

                // 3. Send NJE Initial Sign-On (NCC 'I' record inside TTB/TTR)
                byte[] signOnPayload = BuildNccSignOnRecord(LocalNode, password);
                byte[] ttb = WrapSingleTtb(signOnPayload, NextSeq());
                await SendRawAsync(ttb, linked.Token);

                IsSignedOn = true;
                OnStateChanged?.Invoke(true, $"NJE Online ({LocalNode} <-> {RemoteNode})");
                _ = Task.Run(() => ReceiveLoopAsync(_cts.Token));
                return true;
            }
            catch (Exception ex)
            {
                Log($"[NJE-TCP] Connection failed: {ex.Message}");
                Disconnect();
                OnStateChanged?.Invoke(false, $"Offline ({ex.Message})");
                return false;
            }
        }

        public void Disconnect()
        {
            bool wasConnected = IsConnected || IsSignedOn;
            IsSignedOn = false;
            try { _cts?.Cancel(); } catch { }
            try { _stream?.Close(); } catch { }
            try { _tcp?.Close(); } catch { }
            _stream = null;
            _tcp = null;
            _cts?.Dispose();
            _cts = null;
            if (wasConnected)
            {
                Log("[NJE-TCP] Disconnected.");
                OnStateChanged?.Invoke(false, "Offline");
            }
        }

        /// <summary>
        /// Submits an 80-column JCL deck over NJE SYSIN (NJHG -> SCB card records -> NJTG).
        /// </summary>
        public async Task<bool> SubmitJclAsync(string jclText, string jobName = "", string userId = "BULLPEN", string destNode = "")
        {
            if (!IsConnected)
            {
                Log("[NJE-TCP] Cannot submit JCL: not connected.");
                return false;
            }

            string target = NormalizeNodeName(string.IsNullOrWhiteSpace(destNode) ? RemoteNode : destNode, RemoteNode);
            string[] rawLines = (jclText ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var cards = new List<string>(rawLines.Length);
            foreach (string line in rawLines)
            {
                if (cards.Count == 0 && string.IsNullOrWhiteSpace(line)) continue;
                cards.Add(line.Length > 80 ? line.Substring(0, 80) : line);
            }
            while (cards.Count > 0 && string.IsNullOrWhiteSpace(cards[cards.Count - 1]))
                cards.RemoveAt(cards.Count - 1);

            if (cards.Count == 0)
            {
                Log("[NJE-TCP] Cannot submit empty JCL deck.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(jobName))
                jobName = ExtractJclJobName(cards[0]);
            jobName = NormalizeNodeName(jobName, "BPJOB01");
            int jobNo = Interlocked.Increment(ref _outJobNumber);

            try
            {
                var records = new List<byte[]>();
                // 1. NJHG (Job Header)
                records.Add(BuildJobHeaderRecord(jobName, jobNo, LocalNode, userId, target));
                // 2. SYSIN 80-byte card records (SCB encoded)
                foreach (string card in cards)
                {
                    byte[] ebcdic80 = EbcdicCodec.EncodeFixed(card, 80, upper: false);
                    byte[] scb = EncodeScb(ebcdic80);
                    var rec = new byte[2 + scb.Length];
                    rec[0] = (byte)(RcbSysinBase | 0x01); // Stream 1 SYSIN
                    rec[1] = SrcbNormalData;
                    Buffer.BlockCopy(scb, 0, rec, 2, scb.Length);
                    records.Add(rec);
                }
                // 3. NJTG (Job Trailer)
                records.Add(BuildJobTrailerRecord(cards.Count));

                // Send in TTB chunks (max ~4 KB per TTB)
                await SendRecordsInTtbsAsync(records, _cts?.Token ?? CancellationToken.None);
                Log($"[NJE-TCP] Submitted job {jobName} (#{jobNo}, {cards.Count} cards) -> {target}");
                return true;
            }
            catch (Exception ex)
            {
                Log($"[NJE-TCP] Submit failed: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Sends an NJE Nodal Message Record (NMR) command or operator message to the partner node.
        /// </summary>
        public async Task<bool> SendCommandAsync(string commandText, string destNode = "")
        {
            if (!IsConnected || string.IsNullOrWhiteSpace(commandText)) return false;
            string target = NormalizeNodeName(string.IsNullOrWhiteSpace(destNode) ? RemoteNode : destNode, RemoteNode);

            try
            {
                byte[] msgEbcdic = EbcdicCodec.Encode(commandText.Trim());
                int msgLen = Math.Min(120, msgEbcdic.Length);
                // NMR record: RCB(0x9A) + SRCB(0x00) + flags(0x80=cmd) + level(0x00) + type(0x00) + msgLen
                // + destNode(8) + destQual(1) + origNode(8) + origUser(8) + msgBytes
                var rec = new byte[2 + 4 + 8 + 1 + 8 + 8 + msgLen];
                int p = 0;
                rec[p++] = RcbNmr;
                rec[p++] = 0x00;
                rec[p++] = 0x80; // Command flag
                rec[p++] = 0x00;
                rec[p++] = 0x00;
                rec[p++] = (byte)msgLen;
                Buffer.BlockCopy(EbcdicCodec.EncodeFixed(target, 8), 0, rec, p, 8); p += 8;
                rec[p++] = 0x00;
                Buffer.BlockCopy(EbcdicCodec.EncodeFixed(LocalNode, 8), 0, rec, p, 8); p += 8;
                Buffer.BlockCopy(EbcdicCodec.EncodeFixed("BULLPEN", 8), 0, rec, p, 8); p += 8;
                Buffer.BlockCopy(msgEbcdic, 0, rec, p, msgLen);

                byte[] ttb = WrapSingleTtb(rec, NextSeq());
                await SendRawAsync(ttb, _cts?.Token ?? CancellationToken.None);
                Log($"[NJE-TCP] CMD -> {target}: {commandText.Trim()}");
                return true;
            }
            catch (Exception ex)
            {
                Log($"[NJE-TCP] Command failed: {ex.Message}");
                return false;
            }
        }

        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested && _stream != null)
                {
                    byte[] ttbHdr = await ReadExactAsync(_stream, 8, ct);
                    if (ttbHdr == null) break;
                    BytesReceived += 8;
                    OnRxPulse?.Invoke();

                    int totalLen = (ttbHdr[2] << 8) | ttbHdr[3];
                    if (totalLen < 8 || totalLen > 65535)
                    {
                        Log($"[NJE-TCP] Invalid TTB length {totalLen}; closing.");
                        break;
                    }
                    int bodyLen = totalLen - 8;
                    if (bodyLen == 0) continue;

                    byte[] body = await ReadExactAsync(_stream, bodyLen, ct);
                    if (body == null) break;
                    BytesReceived += bodyLen;
                    OnRxPulse?.Invoke();

                    ProcessTtbBody(body);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    Log($"[NJE-TCP] Receive error: {ex.Message}");
            }
            finally
            {
                FlushInboundSysoutIfAny();
                if (!ct.IsCancellationRequested)
                    Disconnect();
            }
        }

        private void ProcessTtbBody(byte[] body)
        {
            int pos = 0;
            while (pos + 4 <= body.Length)
            {
                byte ttrFlags = body[pos];
                int ttrLen = (body[pos + 2] << 8) | body[pos + 3];
                pos += 4;
                if (ttrFlags == 0x00 && ttrLen == 0) break; // End-of-block sentinel (00 00 00 00)
                if (ttrLen <= 0 || pos + ttrLen > body.Length) break;

                ProcessNjeRecord(body, pos, ttrLen);
                pos += ttrLen;
            }
        }

        private void ProcessNjeRecord(byte[] buf, int offset, int len)
        {
            if (len < 2) return;
            byte rcb = buf[offset];
            byte srcb = buf[offset + 1];

            if (rcb == RcbSignOn)
            {
                char kind = EbcdicCodec.ToAscii(srcb);
                string peer = len >= 10 ? EbcdicCodec.Decode(buf, offset + 2, 8).Trim() : RemoteNode;
                Log($"[NJE-TCP] Received NCC '{kind}' sign-on record from {peer}.");
                return;
            }

            if (rcb == RcbNmr)
            {
                // Extract readable message text from NMR
                if (len > 31)
                {
                    int msgLen = Math.Min(buf[offset + 5], len - 31);
                    string fromNode = EbcdicCodec.Decode(buf, offset + 15, 8).Trim();
                    string text = EbcdicCodec.Decode(buf, offset + 31, msgLen).TrimEnd();
                    if (!string.IsNullOrEmpty(text))
                    {
                        string line = $"[{fromNode}] {text}";
                        Log($"[NJE-MSG] {line}");
                        OnMessageReceived?.Invoke(line);
                    }
                }
                return;
            }

            // SYSOUT stream (RCB 0xA0..0xAF) or SYSIN stream
            bool isSysout = (rcb & 0xF0) == RcbSysoutBase;
            if (!isSysout) return;

            byte srcbType = (byte)(srcb & 0xF0);
            if (srcbType == SrcbJobHeader)
            {
                FlushInboundSysoutIfAny();
                _inJobActive = true;
                _inSysout.Clear();
                _inSysoutLines = 0;
                ParseJobHeader(buf, offset + 2, len - 2);
                Log($"[NJE-TCP] Receiving SYSOUT: {_inJobName} ({_inJobId}) from {_inOriginNode}/{_inOriginUser}");
            }
            else if (srcbType == SrcbDatasetHeader)
            {
                ParseDatasetHeader(buf, offset + 2, len - 2);
            }
            else if (srcbType == SrcbJobTrailer)
            {
                FlushInboundSysoutIfAny();
            }
            else if (srcbType == SrcbNormalData || srcbType == SrcbAsaData)
            {
                if (!_inJobActive)
                {
                    _inJobActive = true;
                    _inJobName = "SYSOUT";
                    _inOriginNode = RemoteNode;
                }
                byte[] decoded = DecodeScb(buf, offset + 2, len - 2);
                if (decoded.Length > 0)
                {
                    int startIdx = (srcbType == SrcbAsaData && decoded.Length > 1) ? 1 : 0;
                    if (srcbType == SrcbAsaData && EbcdicCodec.ToAscii(decoded[0]) == '1' && _inSysoutLines > 0)
                        _inSysout.Append('\f');
                    string line = EbcdicCodec.Decode(decoded, startIdx, decoded.Length - startIdx).TrimEnd();
                    _inSysout.AppendLine(line);
                    _inSysoutLines++;
                }
            }
        }

        private void ParseJobHeader(byte[] buf, int offset, int len)
        {
            _inJobName = "SYSOUT";
            _inJobId = $"JOB{Interlocked.Increment(ref _jobSeqCounter):00000}";
            _inOriginNode = RemoteNode;
            _inOriginUser = "SYSTEM";
            _inClass = "A";

            // General section starts after 4-byte NJH length/flags + 4-byte section header
            // Standard NJHG offsets: JobNum(+4,2), JobClass(+6,1), JobName(+24,8), UserId(+32,8), OrigNode(+40,8)
            if (len >= 56)
            {
                int baseOff = offset + 4;
                int jobNo = (buf[baseOff + 4] << 8) | buf[baseOff + 5];
                if (jobNo > 0) _inJobId = $"JOB{jobNo:00000}";
                char cls = EbcdicCodec.ToAscii(buf[baseOff + 6]);
                if (char.IsLetterOrDigit(cls)) _inClass = cls.ToString();
                string jn = EbcdicCodec.Decode(buf, baseOff + 24, 8).Trim();
                if (!string.IsNullOrWhiteSpace(jn)) _inJobName = jn;
                string usr = EbcdicCodec.Decode(buf, baseOff + 32, 8).Trim();
                if (!string.IsNullOrWhiteSpace(usr)) _inOriginUser = usr;
                string onode = EbcdicCodec.Decode(buf, baseOff + 40, 8).Trim();
                if (!string.IsNullOrWhiteSpace(onode)) _inOriginNode = onode;
            }
        }

        private void ParseDatasetHeader(byte[] buf, int offset, int len)
        {
            if (len >= 32)
            {
                string node = EbcdicCodec.Decode(buf, offset + 8, 8).Trim();
                string usr = EbcdicCodec.Decode(buf, offset + 16, 8).Trim();
                if (!string.IsNullOrWhiteSpace(node)) _inOriginNode = node;
                if (!string.IsNullOrWhiteSpace(usr)) _inOriginUser = usr;
            }
        }

        private void FlushInboundSysoutIfAny()
        {
            if (!_inJobActive || _inSysoutLines == 0)
            {
                _inJobActive = false;
                return;
            }
            var job = new NjeRjeSysoutJob
            {
                SequenceNumber = Interlocked.Increment(ref _jobSeqCounter),
                Protocol = "NJE-TCP",
                JobName = _inJobName,
                JobId = _inJobId,
                OriginNode = _inOriginNode,
                OriginUser = _inOriginUser,
                SysoutClass = _inClass,
                RawText = _inSysout.ToString(),
                LineCount = _inSysoutLines,
                ReceivedAt = DateTime.Now
            };
            _inJobActive = false;
            _inSysout.Clear();
            _inSysoutLines = 0;
            Log($"[NJE-TCP] Completed SYSOUT job {job.JobName} ({job.JobId}, {job.LineCount} lines).");
            OnSysoutJobReceived?.Invoke(job);
        }

        private async Task SendRecordsInTtbsAsync(List<byte[]> records, CancellationToken ct)
        {
            var chunk = new List<byte[]>();
            int chunkBytes = 12; // 8-byte TTB + 4-byte EOB
            foreach (var rec in records)
            {
                int entryBytes = 4 + rec.Length;
                if (chunk.Count > 0 && chunkBytes + entryBytes > 4000)
                {
                    await SendRawAsync(WrapMultiTtb(chunk), ct);
                    chunk.Clear();
                    chunkBytes = 12;
                }
                chunk.Add(rec);
                chunkBytes += entryBytes;
            }
            if (chunk.Count > 0)
                await SendRawAsync(WrapMultiTtb(chunk), ct);
        }

        private byte[] WrapMultiTtb(List<byte[]> records)
        {
            int bodyLen = 4; // trailing 00 00 00 00 EOB
            foreach (var r in records) bodyLen += 4 + r.Length;
            int total = 8 + bodyLen;
            var ttb = new byte[total];
            ttb[2] = (byte)((total >> 8) & 0xFF);
            ttb[3] = (byte)(total & 0xFF);
            int p = 8;
            foreach (var r in records)
            {
                ttb[p++] = 0x80; // Standard data TTR
                ttb[p++] = NextSeq();
                ttb[p++] = (byte)((r.Length >> 8) & 0xFF);
                ttb[p++] = (byte)(r.Length & 0xFF);
                Buffer.BlockCopy(r, 0, ttb, p, r.Length);
                p += r.Length;
            }
            return ttb;
        }

        private async Task SendRawAsync(byte[] data, CancellationToken ct)
        {
            await _sendLock.WaitAsync(ct);
            try
            {
                if (_stream == null) throw new IOException("Stream closed.");
                await _stream.WriteAsync(data, 0, data.Length, ct);
                await _stream.FlushAsync(ct);
                BytesSent += data.Length;
                OnTxPulse?.Invoke();
            }
            finally
            {
                _sendLock.Release();
            }
        }

        private byte NextSeq() => unchecked(++_ttrSeq);

        // =====================================================================
        // Static Protocol Builders & Codecs (also unit-tested in --self-test)
        // =====================================================================

        public static byte[] BuildOpenControlRecord(string localNode, byte[] localIp, string remoteNode, byte[] remoteIp)
        {
            var rec = new byte[33];
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed("OPEN", 8), 0, rec, 0, 8);
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(localNode, 8), 0, rec, 8, 8);
            Buffer.BlockCopy(localIp ?? new byte[] { 127, 0, 0, 1 }, 0, rec, 16, 4);
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(remoteNode, 8), 0, rec, 20, 8);
            Buffer.BlockCopy(remoteIp ?? new byte[] { 127, 0, 0, 1 }, 0, rec, 28, 4);
            rec[32] = 0x00;
            return rec;
        }

        public static byte[] BuildNccSignOnRecord(string localNode, string password)
        {
            // Minimal NJE Initial Sign-On (NCC 'I'): RCB=0xF0, SRCB=0xC9('I'), 8-byte node, qual, rest, bufSize(4096), pwd(8), features(4)
            var rec = new byte[32];
            rec[0] = RcbSignOn;
            rec[1] = 0xC9; // EBCDIC 'I'
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(localNode, 8), 0, rec, 2, 8);
            rec[10] = 0x01; // Qualifier
            rec[11] = 0x00; // Rest
            rec[12] = 0x10; rec[13] = 0x00; // Buffer size = 4096
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(password ?? "", 8), 0, rec, 14, 8);
            rec[22] = 0x00; rec[23] = 0x00; rec[24] = 0x00; rec[25] = 0x00;
            return rec;
        }

        public static byte[] BuildJobHeaderRecord(string jobName, int jobNo, string origNode, string origUser, string destNode)
        {
            // Compact NJHG (Job Header General Section)
            var rec = new byte[2 + 4 + 64];
            rec[0] = (byte)(RcbSysinBase | 0x01);
            rec[1] = SrcbJobHeader;
            int totalHdrLen = 4 + 64;
            rec[2] = (byte)((totalHdrLen >> 8) & 0xFF);
            rec[3] = (byte)(totalHdrLen & 0xFF);
            rec[4] = 0x00; rec[5] = 0x00;
            int s = 6;
            rec[s + 0] = 0x00; rec[s + 1] = 64; // Section length
            rec[s + 2] = 0x00; rec[s + 3] = 0x00; // General section ID
            rec[s + 4] = (byte)((jobNo >> 8) & 0xFF);
            rec[s + 5] = (byte)(jobNo & 0xFF);
            rec[s + 6] = EbcdicCodec.ToEbcdic('A'); // Class A
            rec[s + 7] = 0x09; // Priority
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(jobName, 8), 0, rec, s + 24, 8);
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(origUser, 8), 0, rec, s + 32, 8);
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(origNode, 8), 0, rec, s + 40, 8);
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(destNode, 8), 0, rec, s + 48, 8);
            return rec;
        }

        public static byte[] BuildJobTrailerRecord(int cardCount)
        {
            var rec = new byte[2 + 4 + 24];
            rec[0] = (byte)(RcbSysinBase | 0x01);
            rec[1] = SrcbJobTrailer;
            rec[2] = 0x00; rec[3] = 28;
            rec[6] = 0x00; rec[7] = 24;
            rec[14] = (byte)((cardCount >> 24) & 0xFF);
            rec[15] = (byte)((cardCount >> 16) & 0xFF);
            rec[16] = (byte)((cardCount >> 8) & 0xFF);
            rec[17] = (byte)(cardCount & 0xFF);
            return rec;
        }

        public static byte[] WrapSingleTtb(byte[] payload, byte seq)
        {
            int total = 8 + 4 + payload.Length + 4;
            var ttb = new byte[total];
            ttb[2] = (byte)((total >> 8) & 0xFF);
            ttb[3] = (byte)(total & 0xFF);
            ttb[8] = 0x80;
            ttb[9] = seq;
            ttb[10] = (byte)((payload.Length >> 8) & 0xFF);
            ttb[11] = (byte)(payload.Length & 0xFF);
            Buffer.BlockCopy(payload, 0, ttb, 12, payload.Length);
            return ttb;
        }

        /// <summary>
        /// NJE String Control Byte (SCB) run-length encoder (blanks, repeated bytes, literal runs + 0x00 EOR).
        /// </summary>
        public static byte[] EncodeScb(byte[] data)
        {
            using var ms = new MemoryStream(data.Length + 8);
            int i = 0;
            while (i < data.Length)
            {
                // Run of EBCDIC blanks (0x40)
                if (data[i] == 0x40)
                {
                    int run = 0;
                    while (i + run < data.Length && data[i + run] == 0x40 && run < 31) run++;
                    if (run >= 3)
                    {
                        ms.WriteByte((byte)(0x80 | run)); // Duplicate blank count (1..31)
                        i += run;
                        continue;
                    }
                }
                // Run of identical non-blank byte
                int same = 1;
                while (i + same < data.Length && data[i + same] == data[i] && same < 31) same++;
                if (same >= 4)
                {
                    ms.WriteByte((byte)(0xA0 | same)); // Duplicate char count (1..31)
                    ms.WriteByte(data[i]);
                    i += same;
                    continue;
                }
                // Literal non-repeating run (up to 63 bytes)
                int litStart = i;
                int litLen = 0;
                while (i + litLen < data.Length && litLen < 63)
                {
                    if (data[i + litLen] == 0x40 && i + litLen + 2 < data.Length &&
                        data[i + litLen + 1] == 0x40 && data[i + litLen + 2] == 0x40)
                        break;
                    litLen++;
                }
                if (litLen == 0) litLen = 1;
                ms.WriteByte((byte)(0xC0 | litLen));
                ms.Write(data, litStart, litLen);
                i += litLen;
            }
            ms.WriteByte(0x00); // EOR
            return ms.ToArray();
        }

        /// <summary>
        /// NJE String Control Byte (SCB) run-length decoder.
        /// </summary>
        public static byte[] DecodeScb(byte[] buf, int offset, int len)
        {
            using var ms = new MemoryStream(Math.Max(80, len * 2));
            int end = Math.Min(buf.Length, offset + len);
            int p = offset;
            while (p < end)
            {
                byte scb = buf[p++];
                if (scb == 0x00) break; // End of record
                if ((scb & 0xC0) == 0xC0)
                {
                    // Literal run (1..63 bytes)
                    int cnt = scb & 0x3F;
                    int avail = Math.Min(cnt, end - p);
                    if (avail > 0) ms.Write(buf, p, avail);
                    p += avail;
                }
                else if ((scb & 0xE0) == 0xA0)
                {
                    // Repeated character (1..31)
                    int cnt = scb & 0x1F;
                    if (p < end)
                    {
                        byte ch = buf[p++];
                        for (int k = 0; k < cnt; k++) ms.WriteByte(ch);
                    }
                }
                else if ((scb & 0xE0) == 0x80)
                {
                    // Repeated EBCDIC blank (1..31)
                    int cnt = scb & 0x1F;
                    for (int k = 0; k < cnt; k++) ms.WriteByte(0x40);
                }
            }
            return ms.ToArray();
        }

        private static async Task<byte[]> ReadExactAsync(NetworkStream stream, int count, CancellationToken ct)
        {
            var buf = new byte[count];
            int got = 0;
            while (got < count)
            {
                int n = await stream.ReadAsync(buf, got, count - got, ct);
                if (n <= 0) return null;
                got += n;
            }
            return buf;
        }

        private static byte[] GetIpv4Bytes(IPEndPoint ep)
        {
            if (ep?.Address != null)
            {
                var ip = ep.Address.IsIPv4MappedToIPv6 ? ep.Address.MapToIPv4() : ep.Address;
                byte[] b = ip.GetAddressBytes();
                if (b.Length == 4) return b;
            }
            return new byte[] { 127, 0, 0, 1 };
        }

        private static string NormalizeNodeName(string name, string fallback)
        {
            string s = (name ?? "").Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(s)) s = fallback;
            return s.Length > 8 ? s.Substring(0, 8) : s;
        }

        private static string ExtractJclJobName(string firstCard)
        {
            if (string.IsNullOrWhiteSpace(firstCard) || !firstCard.StartsWith("//")) return "BPJOB01";
            int sp = firstCard.IndexOf(' ', 2);
            string cand = sp > 2 ? firstCard.Substring(2, sp - 2) : firstCard.Substring(2);
            return NormalizeNodeName(cand, "BPJOB01");
        }

        private void Log(string msg) => OnLog?.Invoke(msg);

        public void Dispose()
        {
            Disconnect();
            _sendLock.Dispose();
        }
    }
}
