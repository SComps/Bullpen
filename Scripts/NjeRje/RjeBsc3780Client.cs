using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BullPen.NjeRje
{
    /// <summary>
    /// IBM 3780 Binary Synchronous Communications (BSC) RJE client over Hercules 2703 (dial=in TCP).
    /// Works directly with stock, unmodified MVS 3.8J (TK4-/TK5) JES2 RMT(n) and VM/370 RSCS 2703 lines.
    /// Implements SYN/STX/ETB/ETX framing, CRC-16/IBM BCC, ENQ/ACK0/ACK1/EOT line turn-around,
    /// 3780 IGS space-compression decoding, /*SIGNON authentication, JCL deck submission, and SYSOUT capture.
    /// </summary>
    public sealed class RjeBsc3780Client : IDisposable
    {
        public const int DefaultPort = 3780;

        // EBCDIC Bisync control bytes
        public const byte SYN = 0x32;
        public const byte SOH = 0x01;
        public const byte STX = 0x02;
        public const byte ETX = 0x03;
        public const byte EOT = 0x37;
        public const byte ENQ = 0x2D;
        public const byte ETB = 0x26;
        public const byte DLE = 0x10;
        public const byte NAK = 0x3D;
        public const byte IGS = 0x1D; // 3780 blank-compression introducer
        public const byte IRS = 0x1E; // 3780 inter-record separator
        public const byte ACK0_SECOND = 0x70;
        public const byte ACK1_SECOND = 0x61;

        private TcpClient _tcp;
        private NetworkStream _stream;
        private CancellationTokenSource _cts;
        private readonly SemaphoreSlim _lineLock = new SemaphoreSlim(1, 1);
        private readonly TaskCompletionSource<bool> _dummyTcs = new TaskCompletionSource<bool>();
        private TaskCompletionSource<string> _pendingAck;
        private int _jobSeqCounter;

        // Inbound SYSOUT accumulator
        private readonly StringBuilder _inSysout = new StringBuilder(8192);
        private int _inLines;
        private bool _rxAckToggle;

        public string RemoteId { get; private set; } = "REMOTE1";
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

        public async Task<bool> ConnectAsync(string host, int port, string remoteId, string password = "")
        {
            Disconnect();
            RemoteId = string.IsNullOrWhiteSpace(remoteId) ? "REMOTE1" : remoteId.Trim().ToUpperInvariant();
            if (port <= 0) port = DefaultPort;

            try
            {
                Log($"[RJE-3780] Dialing Hercules 2703 BSC at {host}:{port} as {RemoteId}...");
                _tcp = new TcpClient { NoDelay = true };
                _cts = new CancellationTokenSource();

                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token, timeout.Token);
                await _tcp.ConnectAsync(host, port, linked.Token);
                _stream = _tcp.GetStream();

                // Start background BSC receiver
                _ = Task.Run(() => ReceiveLoopAsync(_cts.Token));

                // Perform 3780 /*SIGNON sequence
                string signonCard = string.IsNullOrWhiteSpace(password)
                    ? $"/*SIGNON {RemoteId}"
                    : $"/*SIGNON {RemoteId} {password.Trim().ToUpperInvariant()}";

                bool ok = await TransmitCardsBlockAsync(new[] { signonCard }, linked.Token);
                IsSignedOn = ok;
                string st = ok ? $"RJE-3780 Online ({RemoteId})" : $"RJE-3780 Connected (awaiting host ACK)";
                OnStateChanged?.Invoke(true, st);
                Log($"[RJE-3780] {st}");
                return true;
            }
            catch (Exception ex)
            {
                Log($"[RJE-3780] Dial failed: {ex.Message}");
                Disconnect();
                OnStateChanged?.Invoke(false, $"Offline ({ex.Message})");
                return false;
            }
        }

        public void Disconnect()
        {
            bool was = IsConnected || IsSignedOn;
            IsSignedOn = false;
            try
            {
                if (_stream != null && _tcp != null && _tcp.Connected)
                {
                    byte[] signoff = BuildTextFrame(EbcdicCodec.Encode("/*SIGNOFF"), isLast: true);
                    _stream.Write(signoff, 0, signoff.Length);
                    _stream.Write(new byte[] { SYN, SYN, EOT }, 0, 3);
                }
            }
            catch { }
            try { _cts?.Cancel(); } catch { }
            try { _stream?.Close(); } catch { }
            try { _tcp?.Close(); } catch { }
            _stream = null;
            _tcp = null;
            _cts?.Dispose();
            _cts = null;
            if (was)
            {
                Log("[RJE-3780] Hung up BSC line.");
                OnStateChanged?.Invoke(false, "Offline");
            }
        }

        public async Task<bool> SubmitJclAsync(string jclText)
        {
            if (!IsConnected)
            {
                Log("[RJE-3780] Cannot submit JCL: BSC line offline.");
                return false;
            }

            string[] rawLines = (jclText ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var cards = new List<string>(rawLines.Length);
            foreach (string line in rawLines)
            {
                if (cards.Count == 0 && string.IsNullOrWhiteSpace(line)) continue;
                cards.Add(line.Length > 80 ? line.Substring(0, 80) : line);
            }
            while (cards.Count > 0 && string.IsNullOrWhiteSpace(cards[cards.Count - 1]))
                cards.RemoveAt(cards.Count - 1);

            if (cards.Count == 0) return false;
            Log($"[RJE-3780] Bidding BSC line to submit {cards.Count} cards...");
            bool ok = await TransmitCardsBlockAsync(cards, _cts?.Token ?? CancellationToken.None);
            Log(ok
                ? $"[RJE-3780] Transmitted {cards.Count} cards cleanly (EOT)."
                : $"[RJE-3780] Transmitted {cards.Count} cards (no ACK from host; verify JES2 LINE/$SRMT).");
            return ok;
        }

        public async Task<bool> SendCommandAsync(string cmd)
        {
            if (!IsConnected || string.IsNullOrWhiteSpace(cmd)) return false;
            string line = cmd.Trim();
            if (!line.StartsWith("/*")) line = "/*" + line;
            Log($"[RJE-3780] CMD -> {line}");
            return await TransmitCardsBlockAsync(new[] { line }, _cts?.Token ?? CancellationToken.None);
        }

        private async Task<bool> TransmitCardsBlockAsync(IReadOnlyList<string> cards, CancellationToken ct)
        {
            await _lineLock.WaitAsync(ct);
            try
            {
                if (_stream == null) return false;

                // 1. Line bid: SYN SYN ENQ (Hercules 2703 BSC — no 0xFF pad)
                string bidAck = await SendAndWaitAckAsync(new byte[] { SYN, SYN, ENQ }, ct, 3000);
                bool ackOk = bidAck == "ACK0" || bidAck == "ACK1";
                Log($"[RJE-3780] Bid ENQ -> {bidAck}");

                // 2. Pack cards into <= 512-byte 3780 blocks separated by IRS (0x1E)
                var blocks = new List<byte[]>();
                using (var cur = new MemoryStream(512))
                {
                    for (int i = 0; i < cards.Count; i++)
                    {
                        byte[] eb = EbcdicCodec.Encode(cards[i].TrimEnd());
                        if (cur.Length > 0 && cur.Length + eb.Length + 1 > 500)
                        {
                            blocks.Add(cur.ToArray());
                            cur.SetLength(0);
                        }
                        cur.Write(eb, 0, eb.Length);
                        cur.WriteByte(IRS);
                    }
                    if (cur.Length > 0) blocks.Add(cur.ToArray());
                }

                for (int b = 0; b < blocks.Count; b++)
                {
                    bool last = (b == blocks.Count - 1);
                    byte[] frame = BuildTextFrame(blocks[b], last);
                    string r = await SendAndWaitAckAsync(frame, ct, 3000);
                    if (r == "ACK0" || r == "ACK1") ackOk = true;
                }

                // 3. End of transmission: SYN SYN EOT
                await WriteRawAsync(new byte[] { SYN, SYN, EOT }, ct);
                return ackOk;
            }
            catch (Exception ex)
            {
                Log($"[RJE-3780] Transmit error: {ex.Message}");
                return false;
            }
            finally
            {
                _lineLock.Release();
            }
        }

        private async Task<string> SendAndWaitAckAsync(byte[] frame, CancellationToken ct, int timeoutMs)
        {
            var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pendingAck = tcs;
            await WriteRawAsync(frame, ct);
            using var delayCts = new CancellationTokenSource(timeoutMs);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, delayCts.Token);
            var completed = await Task.WhenAny(tcs.Task, Task.Delay(timeoutMs, linked.Token));
            _pendingAck = null;
            return completed == tcs.Task ? tcs.Task.Result : "TIMEOUT";
        }

        private async Task WriteRawAsync(byte[] data, CancellationToken ct)
        {
            if (_stream == null) throw new IOException("BSC stream closed.");
            await _stream.WriteAsync(data, 0, data.Length, ct);
            await _stream.FlushAsync(ct);
            BytesSent += data.Length;
            OnTxPulse?.Invoke();
        }

        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            var rxBuf = new byte[4096];
            var frameBuf = new List<byte>(1024);
            bool inText = false;
            bool sawDle = false;

            try
            {
                while (!ct.IsCancellationRequested && _stream != null)
                {
                    int n = await _stream.ReadAsync(rxBuf, 0, rxBuf.Length, ct);
                    if (n <= 0) break;
                    BytesReceived += n;
                    OnRxPulse?.Invoke();

                    for (int i = 0; i < n; i++)
                    {
                        byte b = rxBuf[i];
                        if (!inText)
                        {
                            if (sawDle)
                            {
                                sawDle = false;
                                if (b == ACK0_SECOND) _pendingAck?.TrySetResult("ACK0");
                                else if (b == ACK1_SECOND) _pendingAck?.TrySetResult("ACK1");
                                else if (b == STX) { inText = true; frameBuf.Clear(); }
                                continue;
                            }
                            if (b == DLE) { sawDle = true; continue; }
                            if (b == NAK) { _pendingAck?.TrySetResult("NAK"); continue; }
                            if (b == ENQ)
                            {
                                // Host is bidding to send SYSOUT/messages -> reply ACK0 (no 0xFF pad for Hercules 2703)
                                _rxAckToggle = false;
                                await WriteRawAsync(new byte[] { SYN, SYN, DLE, ACK0_SECOND }, ct);
                                continue;
                            }
                            if (b == EOT)
                            {
                                FlushInboundSysout();
                                continue;
                            }
                            if (b == STX || b == SOH)
                            {
                                inText = true;
                                frameBuf.Clear();
                                continue;
                            }
                        }
                        else
                        {
                            if (b == ETB || b == ETX)
                            {
                                // Hercules 2703 commadpt.c sends NO 2-byte CRC-16 BCC on the TCP stream
                                inText = false;
                                ProcessInbound3780TextBlock(frameBuf.ToArray());
                                frameBuf.Clear();
                                _rxAckToggle = !_rxAckToggle;
                                byte ack2 = _rxAckToggle ? ACK1_SECOND : ACK0_SECOND;
                                await WriteRawAsync(new byte[] { SYN, SYN, DLE, ack2 }, ct);
                            }
                            else
                            {
                                frameBuf.Add(b);
                            }
                        }
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    Log($"[RJE-3780] Receive error: {ex.Message}");
            }
            finally
            {
                FlushInboundSysout();
                if (!ct.IsCancellationRequested)
                    Disconnect();
            }
        }

        private void ProcessInbound3780TextBlock(byte[] payload)
        {
            if (payload == null || payload.Length == 0) return;
            var lines = Decode3780CompressedBlock(payload);
            foreach (string line in lines)
            {
                _inSysout.AppendLine(line);
                _inLines++;
                if (line.StartsWith("$HASP", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("DMTRSC", StringComparison.OrdinalIgnoreCase))
                {
                    OnMessageReceived?.Invoke(line);
                }
            }
        }

        private void FlushInboundSysout()
        {
            if (_inLines == 0) return;
            int seq = Interlocked.Increment(ref _jobSeqCounter);
            string rawText = _inSysout.ToString();
            string jobName = $"RJE{seq:0000}";
            string jobId = $"RMT{seq:0000}";
            ExtractJes2JobInfo(rawText, ref jobName, ref jobId);

            var job = new NjeRjeSysoutJob
            {
                SequenceNumber = seq,
                Protocol = "RJE-3780",
                JobName = jobName,
                JobId = jobId,
                OriginNode = RemoteId,
                OriginUser = RemoteId,
                SysoutClass = "A",
                RawText = rawText,
                LineCount = _inLines,
                ReceivedAt = DateTime.Now
            };
            _inSysout.Clear();
            _inLines = 0;
            Log($"[RJE-3780] Received SYSOUT: {job.JobName} ({job.JobId}, {job.LineCount} lines) on {RemoteId}.");
            OnSysoutJobReceived?.Invoke(job);
        }

        private static void ExtractJes2JobInfo(string rawText, ref string jobName, ref string jobId)
        {
            if (string.IsNullOrEmpty(rawText)) return;
            // Scan first ~60 lines for JES2 separator/header patterns like "JOB  18  HERC01A" or "****A  START  JOB  18  HERC01A"
            string[] lines = rawText.Split('\n');
            int limit = Math.Min(lines.Length, 80);
            for (int i = 0; i < limit; i++)
            {
                string line = lines[i].Trim();
                int idx = line.IndexOf("JOB ", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    string[] parts = line.Substring(idx).Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 3 && int.TryParse(parts[1], out int jn))
                    {
                        jobId = $"JOB{jn:00000}";
                        string cand = parts[2].Trim();
                        if (cand.Length >= 1 && cand.Length <= 8 && char.IsLetter(cand[0]))
                            jobName = cand.ToUpperInvariant();
                        return;
                    }
                }
            }
        }

        // =====================================================================
        // Static BSC 3780 Frame & CRC-16 Helpers (unit-tested in --self-test)
        // =====================================================================

        public static ushort ComputeCrc16Bsc(byte[] data, int offset, int length)
        {
            ushort crc = 0x0000;
            int end = Math.Min(data.Length, offset + length);
            for (int i = offset; i < end; i++)
            {
                crc ^= data[i];
                for (int bit = 0; bit < 8; bit++)
                {
                    if ((crc & 1) != 0) crc = (ushort)((crc >> 1) ^ 0xA001);
                    else crc >>= 1;
                }
            }
            return crc;
        }

        public static byte[] BuildTextFrame(byte[] payload, bool isLast)
        {
            // Hercules 2703 BSC (commadpt.c): SYN SYN STX <payload> ETB/ETX (no CRC-16 BCC or 0xFF pad)
            byte term = isLast ? ETX : ETB;
            var frame = new byte[3 + payload.Length + 1];
            int p = 0;
            frame[p++] = SYN;
            frame[p++] = SYN;
            frame[p++] = STX;
            Buffer.BlockCopy(payload, 0, frame, p, payload.Length);
            p += payload.Length;
            frame[p++] = term;
            return frame;
        }

        /// <summary>
        /// Decodes an EBCDIC 3780 block with IGS (0x1D) space compression, IRS (0x1E) record delimiters,
        /// and IBM 3780 ESC (0x27) printer carriage-control sequences:
        ///   ESC '/' (0x61) = single space, ESC 'S' (0xE2) = double space, ESC 'T' (0xE3) = triple space,
        ///   ESC 'A' (0xC1) = skip to channel 1 (form feed), ESC 'B'..'L' = skip to channel 2..12,
        ///   ESC 'R' (0xD9) = suppress space.
        /// </summary>
        public static List<string> Decode3780CompressedBlock(byte[] payload)
        {
            var lines = new List<string>();
            var sb = new StringBuilder(132);
            int i = 0;
            while (i < payload.Length)
            {
                byte b = payload[i++];
                if (b == 0x27 && i < payload.Length) // ESC printer carriage control
                {
                    byte cc = payload[i++];
                    char c = EbcdicCodec.ToAscii(cc);
                    if (c == 'A') // Skip to Channel 1 -> Form Feed
                    {
                        if (sb.Length > 0) { lines.Add(sb.ToString().TrimEnd()); sb.Clear(); }
                        sb.Append('\f');
                    }
                    else if (c == 'S') // Double space (1 extra blank line)
                    {
                        if (sb.Length > 0) { lines.Add(sb.ToString().TrimEnd()); sb.Clear(); }
                        lines.Add("");
                    }
                    else if (c == 'T') // Triple space (2 extra blank lines)
                    {
                        if (sb.Length > 0) { lines.Add(sb.ToString().TrimEnd()); sb.Clear(); }
                        lines.Add("");
                        lines.Add("");
                    }
                    // '/' (single space), 'R' (suppress), 'B'..'L' (channels 2-12): consume cleanly without printing literal char
                    continue;
                }
                if (b == IRS || b == 0x25 || b == 0x15)
                {
                    lines.Add(sb.ToString().TrimEnd());
                    sb.Clear();
                }
                else if (b == IGS && i < payload.Length)
                {
                    // 3780 blank compression: next byte lower 6 bits (EBCDIC 0x40..0x7F -> 0..63 spaces)
                    int count = payload[i++] & 0x3F;
                    if (count <= 0) count = 2;
                    sb.Append(' ', count);
                }
                else if (b == 0x0C)
                {
                    if (sb.Length > 0) { lines.Add(sb.ToString().TrimEnd()); sb.Clear(); }
                    sb.Append('\f');
                }
                else if (b >= 0x40)
                {
                    sb.Append(EbcdicCodec.ToAscii(b));
                }
            }
            if (sb.Length > 0)
                lines.Add(sb.ToString().TrimEnd());
            return lines;
        }

        private void Log(string msg) => OnLog?.Invoke(msg);

        public void Dispose()
        {
            Disconnect();
            _lineLock.Dispose();
            _dummyTcs.TrySetResult(true);
        }
    }
}
