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
    /// TCP/IP NJE (VMNET / Hercules TCPNJE, Port 175) wire-protocol client for
    /// MVS 3.8J + NJE38 (Hercules TCPNJE), VM/370 CE RSCS TCPNJE, z/OS JES2, and z/VM RSCS.
    /// Implements the full 33-byte TTC OPEN/ACK/NAK handshake, BSC-over-TCPNJE contention
    /// (SOH ENQ / DLE ACK0), TTB/TTR/TPB framing (DLE STX + BCB + FCS + records + 0x00 + DLE ETB),
    /// 41-byte NCC 'I'/'J' Sign-On, Stream Initiation (0x90/0xA0/0xC0), SCB RLE codec,
    /// NJHG/NDHG/NJTG job/SYSOUT records, and NMR commands/messages.
    /// </summary>
    public sealed class NjeTcpClient : IDisposable
    {
        public const int DefaultPort = 175;

        // BSC control bytes (EBCDIC)
        private const byte BscSoh = 0x01;
        private const byte BscStx = 0x02;
        private const byte BscDle = 0x10;
        private const byte BscEtb = 0x26;
        private const byte BscEnq = 0x2D;
        private const byte BscSyn = 0x32;
        private const byte BscNak = 0x3D;
        private const byte BscAck0 = 0x70;

        // NJE Record Control Bytes (RCB)
        private const byte RcbReqInit = 0x90;   // Request to Initiate Stream
        private const byte RcbPermInit = 0xA0;  // Permission to Initiate Stream
        private const byte RcbRecCancel = 0xB0; // Receiver Cancel
        private const byte RcbAckComp = 0xC0;   // Acknowledge Transmission Complete
        private const byte RcbReady = 0xD0;     // Ready to Receive
        private const byte RcbSignOn = 0xF0;    // Network Control Command (NCC)
        private const byte RcbNmr = 0x9A;       // Nodal Message Record (NMR)
        private const byte RcbSysin1 = 0x98;    // SYSIN Stream 1 (low nibble 0x8 = SYSIN)
        private const byte RcbSysout1 = 0x99;   // SYSOUT Stream 1 (low nibble 0x9 = SYSOUT)

        // Sub-Record Control Bytes (SRCB) — [Z p.155] 10cc ss00: cc=00 none(0x80), 01 machine(0x90), 10 ASA(0xA0)
        private const byte SrcbJobHeader = 0xC0;
        private const byte SrcbDatasetHeader = 0xE0;
        private const byte SrcbJobTrailer = 0xD0;
        private const byte SrcbNormalData = 0x80;
        private const byte SrcbMachineData = 0x90;
        private const byte SrcbAsaData = 0xA0;

        private TcpClient _tcp;
        private NetworkStream _stream;
        private CancellationTokenSource _cts;
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);

        // Handshake & stream synchronization
        private TaskCompletionSource<bool> _ack0Tcs;
        private TaskCompletionSource<bool> _nccJTcs;
        private TaskCompletionSource<bool> _streamPermTcs;
        private byte _waitingPermStream;

        private int _txBcbSeq;
        private int _negotiatedBufSize = 1024;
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

            _txBcbSeq = 0;
            _negotiatedBufSize = 1024;

            try
            {
                Log($"[NJE-TCP] Connecting to {host}:{port} ({LocalNode} -> {RemoteNode})...");
                _tcp = new TcpClient { NoDelay = true };
                _cts = new CancellationTokenSource();

                using var connectTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token, connectTimeout.Token);
                await _tcp.ConnectAsync(host, port, linked.Token);
                _stream = _tcp.GetStream();

                // 1. Send 33-byte VMNET/TCPNJE OPEN control record (struct TTC)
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
                Log($"[NJE-TCP] Received ACK from {RemoteNode}. Starting BSC-over-TCPNJE sign-on...");

                // Prepare handshake signals and start background receive loop
                _ack0Tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _nccJTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _ = Task.Run(() => ReceiveLoopAsync(_cts.Token));

                // 3. Send BSC Primary Contention SOH ENQ (0x01, 0x2D) in a TTB/TTR
                byte[] sohEnqTtb = WrapRawControlInTtb(new[] { BscSoh, BscEnq });
                await SendRawAsync(sohEnqTtb, linked.Token);
                Log("[NJE-TCP] Sent SOH ENQ; waiting for DLE ACK0...");

                var ackWait = await Task.WhenAny(_ack0Tcs.Task, Task.Delay(3500, linked.Token));
                if (ackWait == _ack0Tcs.Task && _ack0Tcs.Task.Result)
                    Log("[NJE-TCP] Received DLE ACK0. Sending NCC 'I' Initial Sign-On...");
                else
                    Log("[NJE-TCP] No DLE ACK0 within 3.5s (direct TCPNJE mode); sending NCC 'I'...");

                // 4. Send 41-byte NJE Initial Sign-On (NCC 'I') wrapped in a TPB (DLE STX + BCB=0x80 + FCS + NCCI, no EOB/ETB for F0)
                byte[] nccI = BuildNccSignOnRecord(LocalNode, password, _negotiatedBufSize, isResponse: false);
                byte[] signOnTtb = WrapTpbInTtb(new List<byte[]> { nccI }, bcb: 0x80, appendEob: false);
                _txBcbSeq = 1;
                await SendRawAsync(signOnTtb, linked.Token);

                // 5. Wait for NCC 'J' Response Sign-On from NJE38 / RSCS / JES2
                var nccWait = await Task.WhenAny(_nccJTcs.Task, Task.Delay(5000, linked.Token));
                if (nccWait == _nccJTcs.Task && _nccJTcs.Task.Result)
                {
                    IsSignedOn = true;
                    OnStateChanged?.Invoke(true, $"NJE Online ({LocalNode} <-> {RemoteNode})");
                    return true;
                }

                // Connection is still open at TCP level even if peer didn't reply with NCC 'J' yet
                Log("[NJE-TCP] Warning: NCC 'J' not received within 5s (link remains open; check node names/passwords).");
                OnStateChanged?.Invoke(true, $"NJE Pending Sign-On ({LocalNode} -> {RemoteNode})");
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
            if (IsConnected && _stream != null)
            {
                try
                {
                    // Send clean NJE Sign-Off (NCC 'B') TPB before closing socket (no EOB for F0)
                    byte[] signOffRec = new byte[] { RcbSignOn, 0xC2 }; // EBCDIC 'B'
                    byte[] ttb = WrapTpbInTtb(new List<byte[]> { signOffRec }, bcb: 0x90, appendEob: false);
                    _stream.Write(ttb, 0, ttb.Length);
                    _stream.Flush();
                }
                catch { }
            }

            IsSignedOn = false;
            try { _ack0Tcs?.TrySetResult(false); } catch { }
            try { _nccJTcs?.TrySetResult(false); } catch { }
            try { _streamPermTcs?.TrySetResult(false); } catch { }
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
        /// Submits an 80-column JCL deck over NJE SYSIN Stream 1 (0x98):
        /// Request-to-Initiate (0x90/0x98) -> wait Permission (0xA0/0x98) ->
        /// SCB-encoded NJHG -> SCB-encoded 80-byte cards -> SCB-encoded NJTG -> EOF.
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
                CancellationToken ct = _cts?.Token ?? CancellationToken.None;

                // 1. Request to Initiate SYSIN Stream 1: 10 02 BCB 8F CF 90 98 00 00
                _waitingPermStream = RcbSysin1;
                _streamPermTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                byte[] reqInit = new byte[] { RcbReqInit, RcbSysin1, 0x00 };
                await SendRawAsync(WrapTpbInTtb(new List<byte[]> { reqInit }, NextBcb()), ct);
                Log($"[NJE-TCP] Requested SYSIN stream 1 (0x98) for {jobName}...");

                var permWait = await Task.WhenAny(_streamPermTcs.Task, Task.Delay(2500, ct));
                if (permWait == _streamPermTcs.Task && _streamPermTcs.Task.Result)
                    Log("[NJE-TCP] Permission granted (0xA0/0x98). Transmitting job...");
                else
                    Log("[NJE-TCP] Proceeding with SYSIN transmission...");

                // 2. Send NJHG (Job Header) in its own separate TPB [Z p.147]
                byte[] njhRec = BuildJobHeaderRecord(jobName, jobNo, LocalNode, userId, target);
                await SendRawAsync(WrapTpbInTtb(new List<byte[]> { njhRec }, NextBcb()), ct);

                // 3. Send 80-column JCL cards (each prefixed with 1-byte LRECL=0x50 inside SCB!) packed into TPBs
                var cardRecords = new List<byte[]>(cards.Count);
                foreach (string card in cards)
                {
                    byte[] cardWithLen = new byte[81];
                    cardWithLen[0] = 80; // 0x50 = 80-byte card LRECL prefix
                    Buffer.BlockCopy(EbcdicCodec.EncodeFixed(card, 80, upper: false), 0, cardWithLen, 1, 80);
                    byte[] scb = EncodeScb(cardWithLen);
                    var rec = new byte[2 + scb.Length];
                    rec[0] = RcbSysin1;
                    rec[1] = SrcbNormalData;
                    Buffer.BlockCopy(scb, 0, rec, 2, scb.Length);
                    cardRecords.Add(rec);
                }
                await SendRecordsInTpbsAsync(cardRecords, ct);

                // 4. Send NJTG (Job Trailer) in its own separate TPB [Z p.147]
                byte[] njtRec = BuildJobTrailerRecord(cards.Count);
                await SendRawAsync(WrapTpbInTtb(new List<byte[]> { njtRec }, NextBcb()), ct);

                // 5. Send Stream EOF record (98 80 00) in its own TPB
                byte[] eofRec = new byte[] { RcbSysin1, SrcbNormalData, 0x00 };
                await SendRawAsync(WrapTpbInTtb(new List<byte[]> { eofRec }, NextBcb()), ct);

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
                // Exact 30-byte IBM NJE NMR header [Z p.129-139, verified against mvslovers/njord nmr.rs]:
                // +0: flag (0xA0 = COMMAND | USERID)
                // +1: level_prio (0x77)
                // +2: typ (0x00)
                // +3: ml (msgLen)
                // +4..+11: to_node (8)
                // +12: to_qual (0x00)
                // +13..+20: out (8 = origin userid for commands, e.g. "OP")
                // +21..+28: from_node (8 = LocalNode, e.g. "BPEN")
                // +29: from_qual (0x00)
                // +30..: msgBytes
                var nmrBody = new byte[30 + msgLen];
                int p = 0;
                nmrBody[p++] = 0xA0; // COMMAND (0x80) | USERID (0x20)
                nmrBody[p++] = 0x77; // Level 7 / Prio 7
                nmrBody[p++] = 0x00; // Type
                nmrBody[p++] = (byte)msgLen;
                Buffer.BlockCopy(EbcdicCodec.EncodeFixed(target, 8), 0, nmrBody, p, 8); p += 8;
                nmrBody[p++] = 0x00; // to_qual
                Buffer.BlockCopy(EbcdicCodec.EncodeFixed("OP", 8), 0, nmrBody, p, 8); p += 8;
                Buffer.BlockCopy(EbcdicCodec.EncodeFixed(LocalNode, 8), 0, nmrBody, p, 8); p += 8;
                nmrBody[p++] = 0x00; // from_qual
                Buffer.BlockCopy(msgEbcdic, 0, nmrBody, p, msgLen);

                byte[] scb = EncodeScb(nmrBody);
                var rec = new byte[2 + scb.Length];
                rec[0] = RcbNmr;
                rec[1] = 0x80; // NMR SRCB = 0x80 [Z p.153]
                Buffer.BlockCopy(scb, 0, rec, 2, scb.Length);

                byte[] ttb = WrapTpbInTtb(new List<byte[]> { rec }, NextBcb());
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

                    await ProcessTtbBodyAsync(body, ct);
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

        private async Task ProcessTtbBodyAsync(byte[] body, CancellationToken ct)
        {
            int pos = 0;
            while (pos + 4 <= body.Length)
            {
                byte ttrFlags = body[pos];
                int ttrLen = (body[pos + 2] << 8) | body[pos + 3];
                pos += 4;
                if (ttrFlags == 0x00 && ttrLen == 0) break; // End-of-block sentinel (00 00 00 00)
                if (ttrLen <= 0 || pos + ttrLen > body.Length) break;

                await ProcessTtrPayloadAsync(body, pos, ttrLen, ct);
                pos += ttrLen;
            }
        }

        private async Task ProcessTtrPayloadAsync(byte[] buf, int offset, int len, CancellationToken ct)
        {
            if (len == 2)
            {
                byte b0 = buf[offset];
                byte b1 = buf[offset + 1];
                if (b0 == BscDle && b1 == BscAck0)
                {
                    _ack0Tcs?.TrySetResult(true);
                    return;
                }
                if (b0 == BscSoh && b1 == BscEnq)
                {
                    Log("[NJE-TCP] Received SOH ENQ; replying DLE ACK0.");
                    await SendRawAsync(WrapRawControlInTtb(new[] { BscDle, BscAck0 }), ct);
                    return;
                }
                if ((b0 == BscDle || b0 == BscSyn) && b1 == BscNak)
                {
                    Log($"[NJE-TCP] Received BSC NAK ({b0:X2} {b1:X2}).");
                    return;
                }
                return;
            }

            // Standard Hercules TCPNJE / BSC TPB starts with DLE STX (0x10, 0x02) + BCB(1) + FCS(2)
            int recPos = offset;
            int end = offset + len;
            if (len >= 6 && buf[offset] == BscDle && buf[offset + 1] == BscStx)
            {
                // Strip optional trailing DLE ETB (0x10, 0x26)
                if (end - offset >= 8 && buf[end - 2] == BscDle && buf[end - 1] == BscEtb)
                    end -= 2;
                recPos = offset + 5; // Skip DLE STX (2) + BCB (1) + FCS (2)
            }

            while (recPos < end)
            {
                byte rcb = buf[recPos];
                if (rcb == 0x00) break; // End-of-TPB null RCB
                if (recPos + 1 >= end) break;
                byte srcb = buf[recPos + 1];

                // 1. Network Control Command (NCC, RCB=0xF0)
                if (rcb == RcbSignOn)
                {
                    char kind = EbcdicCodec.ToAscii(srcb);
                    if (srcb == 0xD1 || srcb == 0xC9) // 'J' Response Sign-On or 'I' Initial Sign-On
                    {
                        int nccLen = (recPos + 2 < end) ? buf[recPos + 2] : (end - recPos);
                        if (nccLen < 3 || recPos + nccLen > end) nccLen = end - recPos;

                        string peer = (nccLen >= 11) ? EbcdicCodec.Decode(buf, recPos + 3, 8).Trim() : RemoteNode;
                        if (!string.IsNullOrEmpty(peer)) RemoteNode = peer;
                        if (nccLen >= 20)
                        {
                            int peerBuf = (buf[recPos + 18] << 8) | buf[recPos + 19];
                            if (peerBuf >= 256 && peerBuf <= 8192)
                                _negotiatedBufSize = Math.Min(_negotiatedBufSize, peerBuf);
                        }

                        if (srcb == 0xD1)
                        {
                            Log($"[NJE-TCP] Received NCC 'J' from {RemoteNode} (TPbuf={_negotiatedBufSize}) — Link ACTIVE!");
                            IsSignedOn = true;
                            _nccJTcs?.TrySetResult(true);
                            OnStateChanged?.Invoke(true, $"NJE Online ({LocalNode} <-> {RemoteNode})");
                        }
                        else
                        {
                            Log($"[NJE-TCP] Received NCC 'I' from {RemoteNode}; sending NCC 'J' response...");
                            byte[] nccJ = BuildNccSignOnRecord(LocalNode, "", _negotiatedBufSize, isResponse: true);
                            await SendRawAsync(WrapTpbInTtb(new List<byte[]> { nccJ }, NextBcb(), appendEob: false), ct);
                            IsSignedOn = true;
                            _nccJTcs?.TrySetResult(true);
                            OnStateChanged?.Invoke(true, $"NJE Online ({LocalNode} <-> {RemoteNode})");
                        }
                        recPos += nccLen;
                        continue;
                    }
                    if (srcb == 0xC2) // 'B' Sign-Off
                    {
                        Log($"[NJE-TCP] Received NCC 'B' Sign-Off from {RemoteNode}.");
                        recPos += 2;
                        continue;
                    }
                    // Other NCC (e.g. 'K'/'L' topology records)
                    Log($"[NJE-TCP] Received NCC '{kind}' control record ({end - recPos} B).");
                    break;
                }

                // 2. Stream Control RCBs (0x90, 0xA0, 0xB0, 0xC0, 0xD0): 3 bytes RCB, SRCB, 0x00
                if (rcb == RcbReqInit)
                {
                    Log($"[NJE-TCP] Peer requested stream 0x{srcb:X2}; granting permission (0xA0).");
                    byte[] perm = new byte[] { RcbPermInit, srcb, 0x00 };
                    await SendRawAsync(WrapTpbInTtb(new List<byte[]> { perm }, NextBcb()), ct);
                    recPos += (recPos + 2 < end && buf[recPos + 2] == 0x00) ? 3 : 2;
                    continue;
                }
                if (rcb == RcbPermInit)
                {
                    Log($"[NJE-TCP] Peer granted stream 0x{srcb:X2}.");
                    if (srcb == _waitingPermStream)
                        _streamPermTcs?.TrySetResult(true);
                    recPos += (recPos + 2 < end && buf[recPos + 2] == 0x00) ? 3 : 2;
                    continue;
                }
                if (rcb == RcbAckComp || rcb == RcbReady || rcb == RcbRecCancel)
                {
                    Log($"[NJE-TCP] Stream control RCB=0x{rcb:X2} SRCB=0x{srcb:X2}.");
                    recPos += (recPos + 2 < end && buf[recPos + 2] == 0x00) ? 3 : 2;
                    continue;
                }

                // 3. Nodal Message Record (NMR, RCB=0x9A) — SCB encoded, 30-byte header
                if (rcb == RcbNmr)
                {
                    byte[] nmr = DecodeScb(buf, recPos + 2, end - (recPos + 2), out int consumed);
                    recPos += 2 + Math.Max(1, consumed);
                    if (nmr.Length > 30)
                    {
                        byte nmrFlag = nmr[0];
                        byte nmrType = nmr[2];
                        int msgOff = 30;
                        bool isMsg = (nmrFlag & 0x80) == 0;
                        // Skip optional 8-byte timestamp if NO_TIMESTAMP (0x04) is clear
                        if (isMsg && (nmrType & 0x04) == 0 && nmr.Length >= msgOff + 8)
                            msgOff += 8;
                        // Skip optional 8-byte sending userid if USERID_IN_MSG (0x08) is set
                        if (isMsg && (nmrType & 0x08) != 0 && nmr.Length >= msgOff + 8)
                            msgOff += 8;
                        int avail = nmr.Length - msgOff;
                        string fromNode = EbcdicCodec.Decode(nmr, 21, 8).Trim();
                        if (string.IsNullOrEmpty(fromNode)) fromNode = RemoteNode;
                        string text = avail > 0 ? EbcdicCodec.Decode(nmr, msgOff, avail).TrimEnd() : "";
                        if (!string.IsNullOrEmpty(text))
                        {
                            string line = $"[{fromNode}] {text}";
                            Log($"[NJE-MSG] {line}");
                            OnMessageReceived?.Invoke(line);
                        }
                    }
                    continue;
                }

                // 4. SYSOUT (low nibble 0x9) or SYSIN (low nibble 0x8) streams — SCB encoded
                bool isSysout = (rcb & 0x0F) == 0x09 && rcb >= 0x99;
                bool isSysin = (rcb & 0x0F) == 0x08 && rcb >= 0x98;
                if (isSysout || isSysin)
                {
                    byte[] decoded = DecodeScb(buf, recPos + 2, end - (recPos + 2), out int consumed);
                    recPos += 2 + Math.Max(1, consumed);

                    if (!isSysout) continue;

                    // Empty SCB payload (e.g. 99 80 00) = End-of-Stream EOF!
                    if (decoded.Length == 0 && (srcb == 0x00 || (srcb & 0xF0) == SrcbNormalData))
                    {
                        FlushInboundSysoutIfAny();
                        byte[] ack = new byte[] { RcbAckComp, rcb, 0x00 };
                        await SendRawAsync(WrapTpbInTtb(new List<byte[]> { ack }, NextBcb()), ct);
                        continue;
                    }

                    byte srcbType = (byte)(srcb & 0xF0);
                    if (srcbType == SrcbJobHeader)
                    {
                        FlushInboundSysoutIfAny();
                        _inJobActive = true;
                        _inSysout.Clear();
                        _inSysoutLines = 0;
                        ParseJobHeader(decoded, 0, decoded.Length);
                        Log($"[NJE-TCP] Receiving SYSOUT: {_inJobName} ({_inJobId}) from {_inOriginNode}/{_inOriginUser}");
                    }
                    else if (srcbType == SrcbDatasetHeader)
                    {
                        ParseDatasetHeader(decoded, 0, decoded.Length);
                    }
                    else if (srcbType == SrcbJobTrailer)
                    {
                        FlushInboundSysoutIfAny();
                        byte[] ack = new byte[] { RcbAckComp, rcb, 0x00 };
                        await SendRawAsync(WrapTpbInTtb(new List<byte[]> { ack }, NextBcb()), ct);
                    }
                    else if (srcbType == SrcbNormalData || srcbType == SrcbAsaData || srcbType == SrcbMachineData)
                    {
                        if (!_inJobActive)
                        {
                            _inJobActive = true;
                            _inJobName = "SYSOUT";
                            _inOriginNode = RemoteNode;
                        }
                        if (decoded.Length > 0)
                        {
                            // First byte is 1-byte record length prefix (LRECL); carriage control (if any) is at decoded[1]
                            int startIdx = decoded.Length > 1 ? 1 : 0;
                            if (srcbType == SrcbAsaData && decoded.Length > 2)
                            {
                                if (EbcdicCodec.ToAscii(decoded[1]) == '1' && _inSysoutLines > 0)
                                    _inSysout.Append('\f');
                                startIdx = 2;
                            }
                            else if (srcbType == SrcbMachineData && decoded.Length > 2)
                            {
                                if ((decoded[1] == 0x89 || decoded[1] == 0x8B) && _inSysoutLines > 0)
                                    _inSysout.Append('\f');
                                startIdx = 2;
                            }
                            string line = EbcdicCodec.Decode(decoded, startIdx, decoded.Length - startIdx).TrimEnd();
                            _inSysout.AppendLine(line);
                            _inSysoutLines++;
                        }
                    }
                    continue;
                }

                // Unknown RCB — log hex and stop parsing this TPB safely
                Log($"[NJE-TCP] Unhandled RCB=0x{rcb:X2} SRCB=0x{srcb:X2} ({end - recPos} B remaining).");
                break;
            }
        }

        private void ParseJobHeader(byte[] buf, int offset, int len)
        {
            _inJobName = "SYSOUT";
            _inJobId = $"JOB{Interlocked.Increment(ref _jobSeqCounter):00000}";
            _inOriginNode = RemoteNode;
            _inOriginUser = "SYSTEM";
            _inClass = "A";

            // General section starts after 4-byte NJH prefix (s = offset + 4)
            // NJHGJNAM (+0x18), NJHGUSID (+0x20), NJHGORGN (+0x40)
            if (len >= 76)
            {
                int baseOff = offset + 4;
                int jobNo = (buf[baseOff + 4] << 8) | buf[baseOff + 5];
                if (jobNo > 0) _inJobId = $"JOB{jobNo:00000}";
                char cls = EbcdicCodec.ToAscii(buf[baseOff + 6]);
                if (char.IsLetterOrDigit(cls)) _inClass = cls.ToString();
                string jn = EbcdicCodec.Decode(buf, baseOff + 0x18, 8).Trim();
                if (!string.IsNullOrWhiteSpace(jn)) _inJobName = jn;
                string usr = EbcdicCodec.Decode(buf, baseOff + 0x20, 8).Trim();
                if (!string.IsNullOrWhiteSpace(usr)) _inOriginUser = usr;
                string onode = EbcdicCodec.Decode(buf, baseOff + 0x40, 8).Trim();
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

        private async Task SendRecordsInTpbsAsync(List<byte[]> records, CancellationToken ct)
        {
            int maxTpbPayload = Math.Max(256, Math.Min(_negotiatedBufSize, 4000) - 16);
            var chunk = new List<byte[]>();
            int chunkBytes = 0;

            foreach (var rec in records)
            {
                if (chunk.Count > 0 && chunkBytes + rec.Length > maxTpbPayload)
                {
                    await SendRawAsync(WrapTpbInTtb(chunk, NextBcb()), ct);
                    chunk.Clear();
                    chunkBytes = 0;
                }
                chunk.Add(rec);
                chunkBytes += rec.Length;
            }
            if (chunk.Count > 0)
                await SendRawAsync(WrapTpbInTtb(chunk, NextBcb()), ct);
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

        private byte NextBcb()
        {
            int seq = Interlocked.Increment(ref _txBcbSeq) - 1;
            return (byte)(0x80 | (seq & 0x0F));
        }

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

        /// <summary>
        /// Builds the exact 41-byte (0x29) IBM NJE Initial ('I') or Response ('J') Sign-On record
        /// matching Hercules tcpnje.h struct TPB (rcb..nccifeat).
        /// </summary>
        public static byte[] BuildNccSignOnRecord(string localNode, string password, int bufSize = 1024, bool isResponse = false)
        {
            var rec = new byte[41];
            rec[0] = RcbSignOn;                        // rcb = 0xF0
            rec[1] = isResponse ? (byte)0xD1 : (byte)0xC9; // srcb = 'J' (0xD1) or 'I' (0xC9)
            rec[2] = 0x29;                             // nccidl = 41 bytes total
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(localNode, 8), 0, rec, 3, 8); // nccinode[8]
            rec[11] = 0x01;                            // ncciqual = 1
            // rec[12..15] = nccievnt[4] = 0
            rec[16] = 0x00; rec[17] = 0x64;            // nccirest[2] = 100
            rec[18] = (byte)((bufSize >> 8) & 0xFF);   // nccibfsz[2]
            rec[19] = (byte)(bufSize & 0xFF);
            byte[] pwdEb = EbcdicCodec.EncodeFixed(password ?? "", 8);
            Buffer.BlockCopy(pwdEb, 0, rec, 20, 8);    // nccilpas[8]
            Buffer.BlockCopy(pwdEb, 0, rec, 28, 8);    // nccinpas[8]
            rec[36] = 0x00;                            // ncciflgs = 0
            // rec[37..40] = nccifeat[4] = 0 (PREPARE bit 0x80 must be 0 for TCPNJE)
            return rec;
        }

        public static byte[] BuildJobHeaderRecord(string jobName, int jobNo, string origNode, string origUser, string destNode)
        {
            // Standard IBM NJE Job Header (NJH prefix 4 B + NJHG General Section 208 B = 212 B / 0x00D4)
            // Verified against IBM SA22-7539 / NJE38:
            //   NJHGJNAM = +0x18 (24), NJHGUSID = +0x20 (32), NJHGORGN = +0x40 (64),
            //   NJHGXEQN = +0x50 (80), NJHGPRTN = +0x60 (96), NJHGPUNN = +0x70 (112)
            const int sectionLen = 208; // 0x00D0
            const int totalHdrLen = 4 + sectionLen; // 212 = 0x00D4
            var raw = new byte[totalHdrLen];

            // 4-byte NJH prefix
            raw[0] = (byte)((totalHdrLen >> 8) & 0xFF);
            raw[1] = (byte)(totalHdrLen & 0xFF);
            raw[2] = 0x00; // flags
            raw[3] = 0x00; // sequence

            // NJHG General Section (starts at s = 4)
            int s = 4;
            raw[s + 0] = (byte)((sectionLen >> 8) & 0xFF);
            raw[s + 1] = (byte)(sectionLen & 0xFF);
            raw[s + 2] = 0x00; // General section type
            raw[s + 3] = 0x00; // General section modifier
            raw[s + 4] = (byte)((jobNo >> 8) & 0xFF); // NJHGJID
            raw[s + 5] = (byte)(jobNo & 0xFF);
            raw[s + 6] = EbcdicCodec.ToEbcdic('A');   // NJHGCLAS
            raw[s + 7] = 0x09;                        // NJHGPRIO
            raw[s + 8] = 0x00;                        // NJHGFLG1
            raw[s + 9] = 0x01;                        // NJHGJCPY (1 copy)

            // Fill character fields with EBCDIC spaces (0x40)
            byte[] sp8 = EbcdicCodec.EncodeFixed("", 8);
            byte[] sp20 = EbcdicCodec.EncodeFixed("", 20);
            Buffer.BlockCopy(sp8, 0, raw, s + 0x10, 8); // NJHGPASS
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(jobName, 8), 0, raw, s + 0x18, 8);  // NJHGJNAM (+24)
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(origUser, 8), 0, raw, s + 0x20, 8); // NJHGUSID (+32)
            Buffer.BlockCopy(sp8, 0, raw, s + 0x28, 8); // NJHGPASS/ACCT
            Buffer.BlockCopy(sp8, 0, raw, s + 0x30, 8); // NJHGNPAS
            Buffer.BlockCopy(sp8, 0, raw, s + 0x38, 8); // NJHGETOD/etc
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(origNode, 8), 0, raw, s + 0x40, 8); // NJHGORGN (+64)
            Buffer.BlockCopy(sp8, 0, raw, s + 0x48, 8);                                  // NJHGORGR (+72)
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(destNode, 8), 0, raw, s + 0x50, 8); // NJHGXEQN (+80)
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(origUser, 8), 0, raw, s + 0x58, 8); // NJHGXEQU (+88)
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(origNode, 8), 0, raw, s + 0x60, 8); // NJHGPRTN (+96 -> return SYSOUT here!)
            Buffer.BlockCopy(sp8, 0, raw, s + 0x68, 8);                                  // NJHGPRTR (+104)
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(origNode, 8), 0, raw, s + 0x70, 8); // NJHGPUNN (+112)
            Buffer.BlockCopy(sp8, 0, raw, s + 0x78, 8);                                  // NJHGPUNR (+120)
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed("STD", 8), 0, raw, s + 0x80, 8);    // NJHGFORM (+128)
            Buffer.BlockCopy(sp20, 0, raw, s + 0x94, 20);                                // NJHGPRGN (+148)
            Buffer.BlockCopy(sp8, 0, raw, s + 0xA8, 8);                                  // NJHGROOM
            Buffer.BlockCopy(sp8, 0, raw, s + 0xB0, 8);                                  // NJHGDEPT
            Buffer.BlockCopy(sp8, 0, raw, s + 0xB8, 8);                                  // NJHGBLDG
            Buffer.BlockCopy(EbcdicCodec.EncodeFixed(origUser, 8), 0, raw, s + 0xC0, 8); // NJHGNTFY

            byte[] scb = EncodeScb(raw);
            var rec = new byte[2 + scb.Length];
            rec[0] = RcbSysin1;
            rec[1] = SrcbJobHeader;
            Buffer.BlockCopy(scb, 0, rec, 2, scb.Length);
            return rec;
        }

        public static byte[] BuildJobTrailerRecord(int cardCount)
        {
            const int sectionLen = 48; // 0x0030
            const int totalTrlLen = 4 + sectionLen; // 52 = 0x0034
            var raw = new byte[totalTrlLen];
            raw[0] = (byte)((totalTrlLen >> 8) & 0xFF);
            raw[1] = (byte)(totalTrlLen & 0xFF);
            raw[4] = (byte)((sectionLen >> 8) & 0xFF);
            raw[5] = (byte)(sectionLen & 0xFF);
            // NJTGACNT (actual record count) at general section +16 (raw +20)
            raw[20] = (byte)((cardCount >> 24) & 0xFF);
            raw[21] = (byte)((cardCount >> 16) & 0xFF);
            raw[22] = (byte)((cardCount >> 8) & 0xFF);
            raw[23] = (byte)(cardCount & 0xFF);

            byte[] scb = EncodeScb(raw);
            var rec = new byte[2 + scb.Length];
            rec[0] = RcbSysin1;
            rec[1] = SrcbJobTrailer;
            Buffer.BlockCopy(scb, 0, rec, 2, scb.Length);
            return rec;
        }

        /// <summary>
        /// Wraps a raw 2-byte BSC control sequence (e.g. SOH ENQ or DLE ACK0) in a TTB/TTR.
        /// </summary>
        public static byte[] WrapRawControlInTtb(byte[] controlBytes)
        {
            int total = 8 + 4 + controlBytes.Length + 4;
            var ttb = new byte[total];
            ttb[2] = (byte)((total >> 8) & 0xFF);
            ttb[3] = (byte)(total & 0xFF);
            // TTR: flags=0x00, unused=0x00, length=controlBytes.Length
            ttb[10] = (byte)((controlBytes.Length >> 8) & 0xFF);
            ttb[11] = (byte)(controlBytes.Length & 0xFF);
            Buffer.BlockCopy(controlBytes, 0, ttb, 12, controlBytes.Length);
            return ttb;
        }

        /// <summary>
        /// Wraps one or more NJE logical records inside a Hercules TCPNJE / CTC TPB
        /// (DLE STX + BCB + FCS[8F CF] + records + optional 0x00 EOB, NO trailing DLE ETB) inside a TTB/TTR.
        /// Verified against mvslovers/njord wire captures of NJE38 and RSCS.
        /// </summary>
        public static byte[] WrapTpbInTtb(List<byte[]> records, byte bcb, bool appendEob = true)
        {
            int dataLen = 0;
            foreach (var r in records) dataLen += r.Length;
            int tpbLen = 5 + dataLen + (appendEob ? 1 : 0); // DLE STX(2) + BCB(1) + FCS(2) + records + optional 0x00 EOB
            int total = 8 + 4 + tpbLen + 4; // TTB(8) + TTR(4) + TPB + TTREOB(4)
            var ttb = new byte[total];
            ttb[2] = (byte)((total >> 8) & 0xFF);
            ttb[3] = (byte)(total & 0xFF);
            // TTR: flags=0x00, unused=0x00, length=tpbLen
            ttb[10] = (byte)((tpbLen >> 8) & 0xFF);
            ttb[11] = (byte)(tpbLen & 0xFF);

            int p = 12;
            ttb[p++] = BscDle;
            ttb[p++] = BscStx;
            ttb[p++] = bcb;
            ttb[p++] = 0x8F; // FCS byte 0: all SYSIN/SYSOUT streams enabled
            ttb[p++] = 0xCF; // FCS byte 1: all streams enabled
            foreach (var r in records)
            {
                Buffer.BlockCopy(r, 0, ttb, p, r.Length);
                p += r.Length;
            }
            if (appendEob)
                ttb[p++] = 0x00; // End-of-TPB null RCB (non-F0 buffers)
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
            return DecodeScb(buf, offset, len, out _);
        }

        public static byte[] DecodeScb(byte[] buf, int offset, int len, out int bytesConsumed)
        {
            using var ms = new MemoryStream(Math.Max(80, len * 2));
            int end = Math.Min(buf.Length, offset + len);
            int p = offset;
            while (p < end)
            {
                byte scb = buf[p++];
                if (scb == 0x00 || scb == 0x40) break; // EOR (0x00) or End-of-Stream (0x40)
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
            bytesConsumed = p - offset;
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
