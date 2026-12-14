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
                    _stream.Write(new byte[] { SYN, SYN, EOT, 0xFF }, 0, 4);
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

                // 1. Line bid: SYN SYN ENQ
                string bidAck = await SendAndWaitAckAsync(new byte[] { SYN, SYN, ENQ, 0xFF }, ct, 3000);
                bool ackOk = bidAck == "ACK0" || bidAck == "ACK1";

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
                await WriteRawAsync(new byte[] { SYN, SYN, EOT, 0xFF }, ct);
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
            int bccRemaining = 0;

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
                        if (bccRemaining > 0)
                        {
                            bccRemaining--;
                            if (bccRemaining == 0)
                            {
                                ProcessInbound3780TextBlock(frameBuf.ToArray());
                                frameBuf.Clear();
                                // Reply alternating ACK1 / ACK0
                                _rxAckToggle = !_rxAckToggle;
                                byte ack2 = _rxAckToggle ? ACK1_SECOND : ACK0_SECOND;
                                _ = WriteRawAsync(new byte[] { SYN, SYN, DLE, ack2, 0xFF }, ct);
                            }
                            continue;
                        }

                        if (!inText)
                        {
                            if (sawDle)
                            {
                                sawDle = false;
                                if (b == ACK0_SECOND) _pendingAck?.TrySetResult("ACK0");
                                else if (b == ACK1_SECOND) _pendingAck?.TrySetResult("ACK1");
                                continue;
                            }
                            if (b == DLE) { sawDle = true; continue; }
                            if (b == NAK) { _pendingAck?.TrySetResult("NAK"); continue; }
                            if (b == ENQ)
                            {
                                // Host is bidding to send SYSOUT/messages -> reply ACK0
                                _rxAckToggle = false;
                                _ = WriteRawAsync(new byte[] { SYN, SYN, DLE, ACK0_SECOND, 0xFF }, ct);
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
                                inText = false;
                                bccRemaining = 2; // Skip 2-byte CRC-16 BCC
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
            var job = new NjeRjeSysoutJob
            {
                SequenceNumber = seq,
                Protocol = "RJE-3780",
                JobName = $"RJE{seq:0000}",
                JobId = $"RMT{seq:0000}",
                OriginNode = RemoteId,
                OriginUser = RemoteId,
                SysoutClass = "A",
                RawText = _inSysout.ToString(),
                LineCount = _inLines,
                ReceivedAt = DateTime.Now
            };
            _inSysout.Clear();
            _inLines = 0;
            Log($"[RJE-3780] Received SYSOUT ({job.LineCount} lines) on {RemoteId}.");
            OnSysoutJobReceived?.Invoke(job);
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
            byte term = isLast ? ETX : ETB;
            var frame = new byte[3 + payload.Length + 1 + 2 + 1];
            int p = 0;
            frame[p++] = SYN;
            frame[p++] = SYN;
            frame[p++] = STX;
            Buffer.BlockCopy(payload, 0, frame, p, payload.Length);
            p += payload.Length;
            frame[p++] = term;
            // CRC-16 computed over payload + ETB/ETX (excluding SYN and STX)
            ushort crc = ComputeCrc16Bsc(frame, 3, payload.Length + 1);
            frame[p++] = (byte)(crc & 0xFF);
            frame[p++] = (byte)((crc >> 8) & 0xFF);
            frame[p++] = 0xFF; // Pad
            return frame;
        }

        /// <summary>
        /// Decodes an EBCDIC 3780 block with IGS (0x1D) space compression and IRS (0x1E) record delimiters.
        /// </summary>
        public static List<string> Decode3780CompressedBlock(byte[] payload)
        {
            var lines = new List<string>();
            var sb = new StringBuilder(132);
            int i = 0;
            while (i < payload.Length)
            {
                byte b = payload[i++];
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
