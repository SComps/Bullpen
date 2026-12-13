using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BullPen.Core;
using Godot;

namespace BullPen.Devices
{
    public sealed class CardDeckSubmissionRecord
    {
        public string Timestamp { get; init; } = "";
        public string DeckName { get; init; } = "";
        public string Endpoint { get; init; } = "";
        public int CardCount { get; init; }
        public int BytesSent { get; init; }
        public string Mode { get; init; } = "ASCII";
        public bool Success { get; init; }
        public string Message { get; init; } = "";
    }

    /// <summary>
    /// IBM 3505 Card Reader runtime:
    /// Strictly on-demand TCP/IP (Hercules SockDev compatible) — NEVER holds an open
    /// connection when idle. When a card deck is submitted, it connects to Host:Port,
    /// transmits the deck (ASCII or 80-byte EBCDIC), flushes, and immediately disconnects.
    /// </summary>
    public sealed class CardReader3505Runtime : IDisposable
    {
        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jcl", ".txt", ".crd", ".card", ".ebcdic", ".ebc", ".pch", ".deck", ".job"
        };

        public bool IsSending { get; private set; }
        public bool IsFeeding => IsSending || _feedAnimTimer > 0.0;
        public string StatusText { get; private set; } = "Ready (Idle — connects only while sending)";
        public int TotalJobsSubmitted { get; private set; }
        public int TotalCardsSubmitted { get; private set; }
        public int StateVersion { get; private set; }
        public List<CardDeckSubmissionRecord> History { get; } = new List<CardDeckSubmissionRecord>();

        // 3D animated lamps & stacks
        private MeshInstance3D _readyLamp;
        private MeshInstance3D _feedLamp;
        private MeshInstance3D _powerLamp;
        private StandardMaterial3D _readyMat;
        private StandardMaterial3D _feedMat;
        private StandardMaterial3D _powerMat;
        private Node3D _hopperStack;
        private Vector3 _hopperBasePos;
        private Node3D _outDeck1;
        private Vector3 _outDeckBaseScale = Vector3.One;

        private double _feedAnimTimer;
        private double _animTime;

        public void BindVisuals(Node3D visualRoot)
        {
            _readyLamp = visualRoot.FindChild("ReadyLamp3505", recursive: true, owned: false) as MeshInstance3D;
            _feedLamp = visualRoot.FindChild("FeedLamp3505", recursive: true, owned: false) as MeshInstance3D;
            _powerLamp = visualRoot.FindChild("PowerLamp3505", recursive: true, owned: false) as MeshInstance3D;
            _hopperStack = visualRoot.FindChild("HopperCardStack", recursive: true, owned: false) as Node3D;
            _outDeck1 = visualRoot.FindChild("OutDeck1", recursive: true, owned: false) as Node3D;

            if (_hopperStack != null) _hopperBasePos = _hopperStack.Position;
            if (_outDeck1 != null) _outDeckBaseScale = _outDeck1.Scale;

            _readyMat = MakeLampMat();
            _feedMat = MakeLampMat();
            _powerMat = MakeLampMat();

            if (_readyLamp != null) _readyLamp.MaterialOverride = _readyMat;
            if (_feedLamp != null) _feedLamp.MaterialOverride = _feedMat;
            if (_powerLamp != null) _powerLamp.MaterialOverride = _powerMat;
        }

        private static StandardMaterial3D MakeLampMat() => new StandardMaterial3D
        {
            AlbedoColor = new Color(0.14f, 0.14f, 0.14f),
            Roughness = 0.25f,
            EmissionEnabled = true,
            Emission = Colors.Black,
            EmissionEnergyMultiplier = 0f
        };

        public void Tick(double delta)
        {
            _animTime += delta;
            if (_feedAnimTimer > 0.0)
                _feedAnimTimer = Math.Max(0.0, _feedAnimTimer - delta);

            bool feeding = IsFeeding;
            bool pulse = (_animTime * 10.0) % 1.0 < 0.62;

            // Warm 1970s incandescent bulbs matching ComputerRoom's CardReaderPunchUnit
            ApplyLamp(_readyMat, new Color(0.52f, 0.90f, 0.30f), feeding ? 0.55f : 1.0f, 1.65f);
            ApplyLamp(_feedMat, new Color(1.00f, 0.72f, 0.20f), feeding ? (pulse ? 1.0f : 0.42f) : 0.0f, 2.10f);
            ApplyLamp(_powerMat, new Color(1.00f, 0.30f, 0.16f), 1.0f, 1.35f);

            if (_hopperStack != null)
            {
                if (feeding)
                {
                    float jitter = Mathf.Sin((float)_animTime * 38f) * 0.005f;
                    _hopperStack.Position = _hopperBasePos + new Vector3(0f, jitter - 0.012f, 0f);
                }
                else
                {
                    _hopperStack.Position = _hopperStack.Position.MoveToward(_hopperBasePos, (float)delta * 0.2f);
                }
            }

            if (_outDeck1 != null)
            {
                float stackMul = Mathf.Clamp(0.8f + TotalJobsSubmitted * 0.12f, 0.8f, 2.2f);
                _outDeck1.Scale = new Vector3(_outDeckBaseScale.X, _outDeckBaseScale.Y * stackMul, _outDeckBaseScale.Z);
            }
        }

        private static void ApplyLamp(StandardMaterial3D mat, Color litCol, float glow01, float energy)
        {
            if (mat == null) return;
            var offCol = new Color(0.12f, 0.12f, 0.12f);
            mat.AlbedoColor = offCol.Lerp(litCol, glow01);
            mat.Emission = litCol;
            mat.EmissionEnergyMultiplier = glow01 * glow01 * energy;
        }

        public static List<string> ListProfileDecks()
        {
            var result = new List<string>();
            string dir = ProfileManager.ActiveCardDecksDirectory;
            Directory.CreateDirectory(dir);
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*.*", SearchOption.TopDirectoryOnly))
                {
                    if (SupportedExtensions.Contains(Path.GetExtension(f)))
                        result.Add(Path.GetFileName(f));
                }
                result.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch { }
            return result;
        }

        public static string PreviewDeckFile(string fullPath, int maxCards = 120)
        {
            if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
                return "(file not found)";

            try
            {
                byte[] bytes = File.ReadAllBytes(fullPath);
                bool isEbcdic = EbcdicConverter.AutoDetectIsEbcdic(bytes);
                if (isEbcdic)
                {
                    string ascii = EbcdicConverter.EbcdicToAscii(bytes);
                    var sb = new StringBuilder();
                    int cards = Math.Min(maxCards, (ascii.Length + 79) / 80);
                    for (int i = 0; i < cards; i++)
                    {
                        int off = i * 80;
                        int len = Math.Min(80, ascii.Length - off);
                        sb.AppendLine($"{i + 1:0000} | {ascii.Substring(off, len).TrimEnd()}");
                    }
                    return sb.ToString();
                }
                else
                {
                    string[] lines = File.ReadAllLines(fullPath);
                    var sb = new StringBuilder();
                    int count = Math.Min(maxCards, lines.Length);
                    for (int i = 0; i < count; i++)
                        sb.AppendLine($"{i + 1:0000} | {lines[i]}");
                    if (lines.Length > maxCards)
                        sb.AppendLine($"... ({lines.Length - maxCards} more cards)");
                    return sb.ToString();
                }
            }
            catch (Exception ex)
            {
                return $"(preview error: {ex.Message})";
            }
        }

        public async Task<(bool Success, string Message)> SubmitDeckFileAsync(
            PlacedDeviceRecord rec,
            string filePath,
            bool sendAsEbcdic,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return (false, $"Deck file not found: {filePath}");

            byte[] rawBytes = File.ReadAllBytes(filePath);
            if (rawBytes.Length == 0)
                return (false, "Deck file is empty.");

            bool fileIsEbcdic = EbcdicConverter.AutoDetectIsEbcdic(rawBytes);
            byte[] payload;
            int cardCount;

            if (sendAsEbcdic)
            {
                if (fileIsEbcdic)
                {
                    payload = rawBytes;
                    cardCount = Math.Max(1, (rawBytes.Length + 79) / 80);
                }
                else
                {
                    string text = Encoding.ASCII.GetString(rawBytes);
                    payload = BuildEbcdic80ByteDeck(text, out cardCount);
                }
            }
            else
            {
                if (fileIsEbcdic)
                {
                    string ascii = EbcdicConverter.EbcdicToAscii(rawBytes);
                    var sb = new StringBuilder();
                    cardCount = Math.Max(1, (ascii.Length + 79) / 80);
                    for (int i = 0; i < cardCount; i++)
                    {
                        int off = i * 80;
                        int len = Math.Min(80, ascii.Length - off);
                        sb.Append(ascii.Substring(off, len).TrimEnd()).Append("\r\n");
                    }
                    payload = Encoding.ASCII.GetBytes(sb.ToString());
                }
                else
                {
                    string text = Encoding.ASCII.GetString(rawBytes);
                    payload = BuildAsciiDeckBytes(text, out cardCount);
                }
            }

            return await SendPayloadConnectAndDisconnectAsync(rec, Path.GetFileName(filePath), payload, cardCount, sendAsEbcdic, ct);
        }

        public async Task<(bool Success, string Message)> SubmitDeckTextAsync(
            PlacedDeviceRecord rec,
            string deckName,
            string asciiText,
            bool sendAsEbcdic,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(asciiText))
                return (false, "Deck text is empty.");

            byte[] payload = sendAsEbcdic
                ? BuildEbcdic80ByteDeck(asciiText, out int cardCount)
                : BuildAsciiDeckBytes(asciiText, out cardCount);

            return await SendPayloadConnectAndDisconnectAsync(rec, deckName, payload, cardCount, sendAsEbcdic, ct);
        }

        private static byte[] BuildAsciiDeckBytes(string text, out int cardCount)
        {
            string[] lines = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            var sb = new StringBuilder(text.Length + 64);
            cardCount = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                // Skip trailing empty line from final newline
                if (i == lines.Length - 1 && lines[i].Length == 0) continue;
                string card = lines[i].Length > 80 ? lines[i].Substring(0, 80) : lines[i];
                sb.Append(card).Append("\r\n");
                cardCount++;
            }
            if (cardCount == 0)
            {
                sb.Append("\r\n");
                cardCount = 1;
            }
            return Encoding.ASCII.GetBytes(sb.ToString());
        }

        private static byte[] BuildEbcdic80ByteDeck(string text, out int cardCount)
        {
            string[] lines = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            var validLines = new List<string>(lines.Length);
            for (int i = 0; i < lines.Length; i++)
            {
                if (i == lines.Length - 1 && lines[i].Length == 0) continue;
                string fixed80 = lines[i].Length >= 80 ? lines[i].Substring(0, 80) : lines[i].PadRight(80);
                validLines.Add(fixed80);
            }
            if (validLines.Count == 0) validLines.Add(new string(' ', 80));
            cardCount = validLines.Count;

            var payload = new byte[cardCount * 80];
            for (int i = 0; i < cardCount; i++)
            {
                byte[] ebc = EbcdicConverter.AsciiToEbcdic(validLines[i]);
                Array.Copy(ebc, 0, payload, i * 80, Math.Min(80, ebc.Length));
            }
            return payload;
        }

        /// <summary>
        /// Core 3505 TCP/IP cycle: Connect -> Send Deck -> Flush -> Clean Shutdown & Disconnect.
        /// Never leaves a socket open after sending.
        /// </summary>
        private async Task<(bool Success, string Message)> SendPayloadConnectAndDisconnectAsync(
            PlacedDeviceRecord rec,
            string deckName,
            byte[] payload,
            int cardCount,
            bool isEbcdic,
            CancellationToken ct)
        {
            if (rec == null) return (false, "Invalid device record.");
            if (IsSending) return (false, "Reader is already feeding a deck.");

            string host = string.IsNullOrWhiteSpace(rec.Host) ? "127.0.0.1" : rec.Host.Trim();
            int port = rec.Port > 0 ? rec.Port : 3505;
            string endpoint = $"{host}:{port}";
            string modeStr = isEbcdic ? "EBCDIC" : "ASCII";

            IsSending = true;
            _feedAnimTimer = 2.0;
            StatusText = $"Connecting & feeding {deckName} → {endpoint}...";
            StateVersion++;

            try
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(5000);

                using var client = new TcpClient { NoDelay = true };
                var connectTask = client.ConnectAsync(host, port);
                if (await Task.WhenAny(connectTask, Task.Delay(5000, timeoutCts.Token)) != connectTask)
                    throw new TimeoutException($"Timed out connecting to {endpoint}");
                await connectTask;

                using NetworkStream stream = client.GetStream();
                await stream.WriteAsync(payload, 0, payload.Length, timeoutCts.Token);
                await stream.FlushAsync(timeoutCts.Token);

                // Clean half-close + close so Hercules SockDev sees EOF and submits the job immediately
                try { client.Client.Shutdown(SocketShutdown.Send); } catch { }
                stream.Close();
                client.Close();

                TotalJobsSubmitted++;
                TotalCardsSubmitted += cardCount;
                _feedAnimTimer = Math.Max(_feedAnimTimer, 1.8);

                string okMsg = $"Sent {deckName} ({cardCount} cards, {payload.Length} bytes, {modeStr}) to {endpoint} & disconnected.";
                StatusText = $"Ready (Last: {cardCount} cards → {endpoint})";
                History.Insert(0, new CardDeckSubmissionRecord
                {
                    Timestamp = DateTime.Now.ToString("HH:mm:ss"),
                    DeckName = deckName,
                    Endpoint = endpoint,
                    CardCount = cardCount,
                    BytesSent = payload.Length,
                    Mode = modeStr,
                    Success = true,
                    Message = okMsg
                });
                StateVersion++;
                return (true, okMsg);
            }
            catch (Exception ex)
            {
                string errMsg = $"Submit failed ({endpoint}): {ex.Message}";
                StatusText = $"Error ({endpoint}) — Ready to retry";
                History.Insert(0, new CardDeckSubmissionRecord
                {
                    Timestamp = DateTime.Now.ToString("HH:mm:ss"),
                    DeckName = deckName,
                    Endpoint = endpoint,
                    CardCount = cardCount,
                    BytesSent = 0,
                    Mode = modeStr,
                    Success = false,
                    Message = errMsg
                });
                StateVersion++;
                return (false, errMsg);
            }
            finally
            {
                IsSending = false;
                StateVersion++;
            }
        }

        public void Dispose() { }
    }
}
