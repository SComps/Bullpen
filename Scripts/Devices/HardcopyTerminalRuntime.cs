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
    /// <summary>
    /// Live interactive hardcopy printing terminal runtime powering:
    /// - DECwriter III (LA120): 132-column continuous fanfold printing terminal over TCP/IP (Telnet/Raw)
    /// - Teletype ASR-33: 80-column roll-paper printing terminal + 8-channel Paper Tape Punch & Reader
    /// </summary>
    public sealed class HardcopyTerminalRuntime : IDisposable
    {
        public int ColumnWidth { get; }
        public bool HasPaperTape { get; }
        public string TerminalType => HasPaperTape ? "TTY33" : "LA120";
        public string Answerback { get; set; }
        public bool UppercaseOnly { get; set; }
        public bool LocalEcho { get; set; } = false;
        public bool LocalMode { get; set; } = false; // LINE vs LOCAL (ASR-33 offline typing / tape punching)
        public bool BackspaceSendsBs { get; set; } = false; // false = DEC DEL/RUBOUT (0x7F), true = BS (^H / 0x08)
        public bool TapePunchEnabled { get; set; } = false;
        public bool IsTapeReading { get; private set; }
        public bool TapeFastMode { get; set; } = false;

        public bool IsConnected => (_tcp != null && _tcp.Connected) || (_ssh != null && _ssh.IsConnected);
        public bool IsConnecting { get; private set; }
        public bool IsSshSession { get; private set; }
        public string SessionSshPassword { get; set; } = "";
        public string StatusText { get; private set; } = "Offline";
        public int BufferVersion => Volatile.Read(ref _bufferVersion);
        public int TapeVersion => Volatile.Read(ref _tapeVersion);

        private readonly object _bufLock = new object();
        private readonly List<string> _lines = new List<string>();
        private readonly StringBuilder _currentLine = new StringBuilder(140);
        private int _curCol;
        private int _bufferVersion;

        // 8-channel paper tape buffers (ASR-33)
        private readonly object _tapeLock = new object();
        private readonly List<byte> _punchedTape = new List<byte>(4096);
        private byte[] _readerTape = Array.Empty<byte>();
        private int _readerPos;
        private int _tapeVersion;
        private CancellationTokenSource _tapeReadCts;

        private TcpClient _tcp;
        private NetworkStream _stream;
        private SshTerminalTransport _ssh;
        private CancellationTokenSource _cts;
        private readonly object _sendLock = new object();

        // Telnet IAC parser
        private enum TelnetState { Data, Iac, Will, Wont, Do, Dont, Sb, SbIac }
        private TelnetState _tState = TelnetState.Data;
        private readonly List<byte> _sbBuf = new List<byte>(64);

        // DECwriter III (LA120) ANSI X3.64 ESC/CSI parser & programmable tab stops
        private enum AnsiState { Normal, Esc, EscInter, Csi }
        private AnsiState _ansiState = AnsiState.Normal;
        private readonly StringBuilder _csiBuf = new StringBuilder(32);
        private bool[] _tabStops;

        // 3D animation
        private Node3D _printHead;
        private Vector3 _headBasePos;
        private double _printAnimTimer;
        private double _animTime;

        public HardcopyTerminalRuntime(int columnWidth, bool hasPaperTape)
        {
            ColumnWidth = columnWidth;
            HasPaperTape = hasPaperTape;
            Answerback = hasPaperTape ? "ASR33\r" : "LA120\r";
            UppercaseOnly = hasPaperTape; // Classic ASR-33 is uppercase by default
            LocalEcho = false;
            ResetTabStops();
        }

        private void ResetTabStops()
        {
            _tabStops = new bool[Math.Max(1, ColumnWidth)];
            for (int c = 8; c < _tabStops.Length; c += 8) _tabStops[c] = true;
        }

        public void BindVisuals(Node3D visualRoot)
        {
            _printHead = visualRoot.FindChild("HardcopyPrintHead", recursive: true, owned: false) as Node3D;
            if (_printHead != null) _headBasePos = _printHead.Position;
        }

        public void Tick(double delta)
        {
            _animTime += delta;
            if (_printAnimTimer > 0.0)
                _printAnimTimer = Math.Max(0.0, _printAnimTimer - delta);

            if (_printHead != null)
            {
                float frac = Mathf.Clamp((float)_curCol / Math.Max(1, ColumnWidth), 0f, 1f);
                float span = ColumnWidth >= 132 ? 0.34f : 0.22f;
                float targetX = (frac - 0.5f) * span;
                Vector3 target = _headBasePos + new Vector3(targetX, 0f, 0f);
                _printHead.Position = _printHead.Position.Lerp(target, Mathf.Clamp((float)delta * 18f, 0f, 1f));
            }
        }

        public async Task<bool> ConnectAsync(PlacedDeviceRecord rec)
        {
            if (rec == null || IsConnecting) return IsConnected;
            Disconnect();

            string host = string.IsNullOrWhiteSpace(rec.Host) ? "127.0.0.1" : rec.Host.Trim();
            int port = rec.Port > 0 ? rec.Port : (rec.UseSsh ? 22 : 23);
            IsConnecting = true;
            StatusText = rec.UseSsh
                ? $"SSH connecting {rec.SshUsername}@{host}:{port}..."
                : $"Connecting {host}:{port}...";

            try
            {
                _ansiState = AnsiState.Normal;
                _csiBuf.Clear();
                if (rec.UseSsh)
                {
                    var ssh = new SshTerminalTransport();
                    string ptyTerm = HasPaperTape ? "tty33" : "la120";
                    uint rows = HasPaperTape ? 24u : 66u;
                    await ssh.ConnectAsync(
                        host,
                        port,
                        rec.SshUsername ?? "",
                        SessionSshPassword ?? "",
                        rec.SshKeyPath ?? "",
                        ptyTerm,
                        (uint)ColumnWidth,
                        rows,
                        onData: (buf, n) =>
                        {
                            for (int i = 0; i < n; i++)
                            {
                                PrintByte(buf[i]);
                                if (HasPaperTape && TapePunchEnabled)
                                    PunchTapeByte(buf[i]);
                            }
                        },
                        onDisconnected: reason =>
                        {
                            IsSshSession = false;
                            StatusText = LocalMode ? "LOCAL (Offline)" : reason;
                        });
                    _ssh = ssh;
                    IsSshSession = true;
                    LocalMode = false;
                    StatusText = $"Connected SSH ({rec.SshUsername}@{host}:{port})";
                    return true;
                }

                _cts = new CancellationTokenSource();
                _tcp = new TcpClient { NoDelay = true };
                var connectTask = _tcp.ConnectAsync(host, port);
                if (await Task.WhenAny(connectTask, Task.Delay(5000, _cts.Token)) != connectTask)
                    throw new TimeoutException($"Timed out connecting to {host}:{port}");
                await connectTask;

                _stream = _tcp.GetStream();
                _tState = TelnetState.Data;
                _sbBuf.Clear();
                IsSshSession = false;
                LocalMode = false;
                StatusText = $"Connected ({host}:{port})";
                _ = Task.Run(() => ReceiveLoopAsync(_cts.Token));
                return true;
            }
            catch (Exception ex)
            {
                StatusText = rec.UseSsh
                    ? $"SSH failed ({host}:{port}): {ex.Message}"
                    : $"Connect failed ({host}:{port}): {ex.Message}";
                Disconnect();
                return false;
            }
            finally
            {
                IsConnecting = false;
            }
        }

        public void Disconnect()
        {
            StopPaperTapeReader();
            IsSshSession = false;
            try { _ssh?.Dispose(); } catch { }
            _ssh = null;
            try { _cts?.Cancel(); } catch { }
            try { _tcp?.Client?.Shutdown(SocketShutdown.Both); } catch { }
            try { _stream?.Close(); } catch { }
            try { _tcp?.Close(); } catch { }
            _cts = null;
            _stream = null;
            _tcp = null;
            if (!StatusText.StartsWith("Connect failed") && !StatusText.StartsWith("SSH failed"))
                StatusText = LocalMode ? "LOCAL (Offline)" : "Offline";
        }

        public void TypeChar(char ch)
        {
            if (UppercaseOnly && ch >= 'a' && ch <= 'z')
                ch = char.ToUpperInvariant(ch);
            byte b = (byte)(ch & 0x7F);

            if (LocalMode || !IsConnected)
            {
                PrintByte(b);
                if (HasPaperTape && TapePunchEnabled)
                    PunchTapeByte(b);
                return;
            }

            SendRaw(new[] { b });
            if (LocalEcho)
                PrintByte(b);
        }

        public void SendEnter()
        {
            if (LocalMode || !IsConnected)
            {
                PrintByte((byte)'\r');
                PrintByte((byte)'\n');
                if (HasPaperTape && TapePunchEnabled)
                {
                    PunchTapeByte((byte)'\r');
                    PunchTapeByte((byte)'\n');
                }
                return;
            }
            SendRaw(new byte[] { (byte)'\r' });
            if (LocalEcho)
            {
                PrintByte((byte)'\r');
                PrintByte((byte)'\n');
            }
        }

        public void SendControlByte(byte b)
        {
            if (LocalMode || !IsConnected)
            {
                PrintByte(b);
                if (HasPaperTape && TapePunchEnabled) PunchTapeByte(b);
                return;
            }
            SendRaw(new[] { b });
        }

        public void SendBackspace()
        {
            byte b = BackspaceSendsBs ? (byte)0x08 : (byte)0x7F;
            if (LocalMode || !IsConnected)
            {
                BackspaceErase();
                if (HasPaperTape && TapePunchEnabled) PunchTapeByte(b);
                return;
            }
            SendRaw(new[] { b });
            if (LocalEcho)
                BackspaceErase();
        }

        private void BackspaceErase()
        {
            lock (_bufLock)
            {
                if (_curCol == 0) return;

                // Authentic hardcopy-terminal rubout (DEL / RUBOUT) behaviour:
                // A real printing terminal CANNOT erase ink already on paper.
                // The convention (used by all DEC/Unix systems of that era) is:
                //   - Print '\' in the NEXT column position (after the deleted char)
                //   - The deleted character's column is now "cancelled" but still visible
                //   - Subsequent typed characters continue AFTER the backslash
                // So typing  "HELLO" then rubbing 'O' produces the paper line "HELLO\"
                // and the next char lands in column 7.
                //
                // In the internal buffer we model this by:
                //   1. Ensuring the buffer is long enough to hold the deleted char
                //   2. Appending '\' at _curCol (the CURRENT position, one past the
                //      character being cancelled) — this is a new printed glyph
                //   3. Advancing _curCol past the '\', just as a real printed '\' would

                // Pad buffer so the deleted char position exists
                while (_currentLine.Length < _curCol)
                    _currentLine.Append(' ');

                // Append the rubout mark at the current print position
                if (_curCol < _currentLine.Length)
                    _currentLine[_curCol] = '\\';
                else
                    _currentLine.Append('\\');

                // Advance past the rubout mark — the print head has moved one more column
                _curCol++;

                Interlocked.Increment(ref _bufferVersion);
            }
        }

        public void SendRaw(byte[] data)
        {
            if (!IsConnected || data == null || data.Length == 0) return;
            if (IsSshSession)
            {
                _ssh?.Send(data);
                return;
            }
            if (_stream == null) return;
            lock (_sendLock)
            {
                try
                {
                    _stream.Write(data, 0, data.Length);
                    _stream.Flush();
                }
                catch { }
            }
        }

        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            var buf = new byte[2048];
            try
            {
                while (!ct.IsCancellationRequested && _stream != null)
                {
                    int n = await _stream.ReadAsync(buf, 0, buf.Length, ct);
                    if (n <= 0) break;
                    ProcessIncomingTelnet(buf, n);
                }
            }
            catch { }
            finally
            {
                StatusText = LocalMode ? "LOCAL (Offline)" : "Disconnected";
            }
        }

        private void ProcessIncomingTelnet(byte[] buf, int count)
        {
            for (int i = 0; i < count; i++)
            {
                byte b = buf[i];
                switch (_tState)
                {
                    case TelnetState.Data:
                        if (b == 255) _tState = TelnetState.Iac;
                        else
                        {
                            PrintByte(b);
                            if (HasPaperTape && TapePunchEnabled)
                                PunchTapeByte(b);
                        }
                        break;
                    case TelnetState.Iac:
                        if (b == 255) { PrintByte(255); _tState = TelnetState.Data; }
                        else if (b == 251) _tState = TelnetState.Will;
                        else if (b == 252) _tState = TelnetState.Wont;
                        else if (b == 253) _tState = TelnetState.Do;
                        else if (b == 254) _tState = TelnetState.Dont;
                        else if (b == 250) { _sbBuf.Clear(); _tState = TelnetState.Sb; }
                        else _tState = TelnetState.Data;
                        break;
                    case TelnetState.Will:
                        SendRaw(new byte[] { 255, (byte)(b == 3 || b == 1 || b == 0 ? 253 : 254), b });
                        _tState = TelnetState.Data;
                        break;
                    case TelnetState.Wont:
                        SendRaw(new byte[] { 255, 254, b });
                        _tState = TelnetState.Data;
                        break;
                    case TelnetState.Do:
                        if (b == 24 || b == 31 || b == 3 || b == 0) // TTYPE, NAWS, SGA, BINARY
                        {
                            SendRaw(new byte[] { 255, 251, b }); // IAC WILL
                            if (b == 31) SendNaws();
                        }
                        else
                        {
                            SendRaw(new byte[] { 255, 252, b }); // IAC WONT
                        }
                        _tState = TelnetState.Data;
                        break;
                    case TelnetState.Dont:
                        SendRaw(new byte[] { 255, 252, b });
                        _tState = TelnetState.Data;
                        break;
                    case TelnetState.Sb:
                        if (b == 255) _tState = TelnetState.SbIac;
                        else _sbBuf.Add(b);
                        break;
                    case TelnetState.SbIac:
                        if (b == 240) // SE
                        {
                            HandleTelnetSubneg();
                            _tState = TelnetState.Data;
                        }
                        else if (b == 255)
                        {
                            _sbBuf.Add(255);
                            _tState = TelnetState.Sb;
                        }
                        else
                        {
                            _tState = TelnetState.Data;
                        }
                        break;
                }
            }
        }

        private void HandleTelnetSubneg()
        {
            if (_sbBuf.Count >= 2 && _sbBuf[0] == 24 && _sbBuf[1] == 1) // TTYPE SEND
            {
                byte[] name = Encoding.ASCII.GetBytes(TerminalType);
                var resp = new byte[4 + name.Length + 2];
                resp[0] = 255; resp[1] = 250; resp[2] = 24; resp[3] = 0; // IAC SB TTYPE IS
                Array.Copy(name, 0, resp, 4, name.Length);
                resp[^2] = 255; resp[^1] = 240; // IAC SE
                SendRaw(resp);
            }
        }

        private void SendNaws()
        {
            int rows = HasPaperTape ? 0 : 66;
            byte wHi = (byte)((ColumnWidth >> 8) & 0xFF);
            byte wLo = (byte)(ColumnWidth & 0xFF);
            byte hHi = (byte)((rows >> 8) & 0xFF);
            byte hLo = (byte)(rows & 0xFF);
            SendRaw(new byte[] { 255, 250, 31, wHi, wLo, hHi, hLo, 255, 240 });
        }

        private void SendAnswerback()
        {
            if (IsConnected && !string.IsNullOrEmpty(Answerback))
                SendRaw(Encoding.ASCII.GetBytes(Answerback));
        }

        public void PrintByte(byte raw)
        {
            byte b = (byte)(raw & 0x7F);

            // ENQ (0x05) — WRU / Answerback on both DECwriter III (LA120) and Teletype ASR-33
            if (b == 0x05)
            {
                SendAnswerback();
                return;
            }

            // DECwriter III (LA120) is an ANSI X3.64 printing terminal: parse ESC / CSI sequences
            // so host INQ (DA/DECID/DSR) replies work and ESC codes don't print garbage on paper.
            if (!HasPaperTape)
            {
                if (b == 0x18 || b == 0x1A) // CAN / SUB abort active ESC/CSI
                {
                    _ansiState = AnsiState.Normal;
                    _csiBuf.Clear();
                    return;
                }
                if (b == 0x1B) // ESC
                {
                    _ansiState = AnsiState.Esc;
                    _csiBuf.Clear();
                    return;
                }
                if (_ansiState == AnsiState.Esc)
                {
                    if (b == '[') { _ansiState = AnsiState.Csi; _csiBuf.Clear(); return; }
                    if (b >= 0x20 && b <= 0x2F) { _ansiState = AnsiState.EscInter; return; }
                    if (b >= 0x30 && b <= 0x7E)
                    {
                        HandleLa120Esc((char)b);
                        _ansiState = AnsiState.Normal;
                        return;
                    }
                    // C0 controls fall through to execute immediately
                }
                else if (_ansiState == AnsiState.EscInter)
                {
                    if (b >= 0x20 && b <= 0x2F) return;
                    if (b >= 0x30 && b <= 0x7E) { _ansiState = AnsiState.Normal; return; }
                }
                else if (_ansiState == AnsiState.Csi)
                {
                    if (b >= 0x40 && b <= 0x7E)
                    {
                        HandleLa120Csi(_csiBuf.ToString(), (char)b);
                        _csiBuf.Clear();
                        _ansiState = AnsiState.Normal;
                        return;
                    }
                    if (b >= 0x20 && b <= 0x3F)
                    {
                        if (_csiBuf.Length < 32) _csiBuf.Append((char)b);
                        return;
                    }
                }
            }

            lock (_bufLock)
            {
                if (b == '\r')
                {
                    _curCol = 0;
                }
                else if (b == '\n')
                {
                    _lines.Add(_currentLine.ToString());
                    if (_lines.Count > 2000) _lines.RemoveAt(0);
                    _currentLine.Clear();
                    _curCol = 0;
                }
                else if (b == '\f')
                {
                    _lines.Add(_currentLine.ToString());
                    _lines.Add(new string('-', Math.Min(80, ColumnWidth)) + " [FORM FEED]");
                    _currentLine.Clear();
                    _curCol = 0;
                }
                else if (b == '\b')
                {
                    if (_curCol > 0)
                    {
                        _curCol--;
                        if (_curCol == _currentLine.Length - 1)
                            _currentLine.Remove(_curCol, 1);
                    }
                }
                else if (b == 0x7F)
                {
                    // DEL / RUBOUT ignored on receive
                }
                else if (b == '\t')
                {
                    int next = _curCol + 1;
                    while (next < ColumnWidth - 1 && (_tabStops == null || next >= _tabStops.Length || !_tabStops[next]))
                        next++;
                    next = Math.Min(ColumnWidth - 1, next);
                    while (_currentLine.Length < next) _currentLine.Append(' ');
                    _curCol = next;
                }
                else if (b >= 32 && b <= 126)
                {
                    char ch = (char)b;
                    if (UppercaseOnly && ch >= 'a' && ch <= 'z') ch = char.ToUpperInvariant(ch);
                    if (_curCol >= ColumnWidth)
                    {
                        _lines.Add(_currentLine.ToString());
                        _currentLine.Clear();
                        _curCol = 0;
                    }
                    while (_currentLine.Length <= _curCol) _currentLine.Append(' ');
                    _currentLine[_curCol] = ch;
                    _curCol++;
                }
                _printAnimTimer = 0.25;
                Interlocked.Increment(ref _bufferVersion);
            }
        }

        private void HandleLa120Esc(char ch)
        {
            switch (ch)
            {
                case 'Z': // DECID -> DEC LA120 Device Attributes
                    SendRaw(Encoding.ASCII.GetBytes("\x1b[?2c"));
                    break;
                case 'H': // HTS — Set Horizontal Tab Stop
                    lock (_bufLock)
                    {
                        if (_tabStops != null && _curCol >= 0 && _curCol < _tabStops.Length)
                            _tabStops[_curCol] = true;
                    }
                    break;
                case 'D': // IND — Line Feed
                    PrintByte((byte)'\n');
                    break;
                case 'E': // NEL — Next Line
                    PrintByte((byte)'\r');
                    PrintByte((byte)'\n');
                    break;
                case 'c': // RIS — Reset
                    ResetTabStops();
                    break;
            }
        }

        private void HandleLa120Csi(string rawParams, char cmd)
        {
            int p0 = 0;
            if (!string.IsNullOrEmpty(rawParams))
            {
                string first = rawParams.Split(';')[0].TrimStart('?', '>');
                int.TryParse(first, out p0);
            }

            switch (cmd)
            {
                case 'c': // Primary DA (CSI c / CSI 0 c) -> DEC LA120
                    if (!rawParams.StartsWith(">") && p0 == 0)
                        SendRaw(Encoding.ASCII.GetBytes("\x1b[?2c"));
                    break;
                case 'n': // DSR (CSI 5 n) / CPR (CSI 6 n)
                    if (p0 == 5)
                        SendRaw(Encoding.ASCII.GetBytes("\x1b[0n"));
                    else if (p0 == 6)
                    {
                        int col;
                        lock (_bufLock) col = _curCol + 1;
                        SendRaw(Encoding.ASCII.GetBytes($"\x1b[1;{col}R"));
                    }
                    break;
                case 'g': // TBC — Tab Clear
                    lock (_bufLock)
                    {
                        if (_tabStops != null)
                        {
                            if (p0 == 0 && _curCol >= 0 && _curCol < _tabStops.Length) _tabStops[_curCol] = false;
                            else if (p0 == 3) Array.Clear(_tabStops, 0, _tabStops.Length);
                        }
                    }
                    break;
                // Other LA120 sequences (pitch 'w', vertical pitch 'z', margins 's'/'r', SGR 'm') consumed cleanly
            }
        }

        public string GetPaperText()
        {
            lock (_bufLock)
            {
                if (_lines.Count == 0 && _currentLine.Length == 0)
                    return "";
                var sb = new StringBuilder((_lines.Count + 1) * (ColumnWidth + 2));
                foreach (string l in _lines) sb.AppendLine(l);
                sb.Append(_currentLine);
                return sb.ToString();
            }
        }

        public void ClearPaper()
        {
            lock (_bufLock)
            {
                _lines.Clear();
                _currentLine.Clear();
                _curCol = 0;
                Interlocked.Increment(ref _bufferVersion);
            }
        }

        public bool SavePaperToText(string label, out string pathOrError)
        {
            string txt = GetPaperText();
            if (string.IsNullOrEmpty(txt)) { pathOrError = "Paper is empty."; return false; }
            try
            {
                string dir = ProfileManager.ActivePrintoutsDirectory;
                Directory.CreateDirectory(dir);
                string full = Path.Combine(dir, $"TTY_{label}_{DateTime.Now:yyyyMMdd-HHmmss}.txt");
                File.WriteAllText(full, txt, Encoding.UTF8);
                pathOrError = full;
                return true;
            }
            catch (Exception ex) { pathOrError = ex.Message; return false; }
        }

        // =====================================================================
        // ASR-33 8-CHANNEL PAPER TAPE PUNCH & READER
        // =====================================================================
        public void PunchTapeByte(byte b)
        {
            lock (_tapeLock)
            {
                _punchedTape.Add(b);
                Interlocked.Increment(ref _tapeVersion);
            }
        }

        public void PunchLeader(int count = 12)
        {
            lock (_tapeLock)
            {
                for (int i = 0; i < count; i++) _punchedTape.Add(0x00);
                Interlocked.Increment(ref _tapeVersion);
            }
        }

        public byte[] GetPunchedTapeBytes()
        {
            lock (_tapeLock) return _punchedTape.ToArray();
        }

        public void ClearPunchedTape()
        {
            lock (_tapeLock)
            {
                _punchedTape.Clear();
                Interlocked.Increment(ref _tapeVersion);
            }
        }

        public static string GetPaperTapesDirectory()
        {
            string dir = ProfileManager.ActivePaperTapesDirectory;
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static List<string> ListSavedPaperTapes()
        {
            var res = new List<string>();
            string dir = GetPaperTapesDirectory();
            if (!Directory.Exists(dir)) return res;
            foreach (string f in Directory.GetFiles(dir))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".ptp" || ext == ".tap" || ext == ".txt" || ext == ".bas" || ext == ".asm")
                    res.Add(Path.GetFileName(f));
            }
            res.Sort(StringComparer.OrdinalIgnoreCase);
            return res;
        }

        public bool SavePunchedTapeToFile(string rawFileName, out string pathOrError)
        {
            byte[] data = GetPunchedTapeBytes();
            if (data.Length == 0) { pathOrError = "Punched tape buffer is empty."; return false; }
            try
            {
                string dir = GetPaperTapesDirectory();
                string fn = string.IsNullOrWhiteSpace(rawFileName) ? $"tape_{DateTime.Now:yyyyMMdd_HHmmss}.ptp" : rawFileName.Trim();
                foreach (char bad in Path.GetInvalidFileNameChars()) fn = fn.Replace(bad, '_');
                if (string.IsNullOrEmpty(Path.GetExtension(fn))) fn += ".ptp";
                string full = Path.Combine(dir, fn);
                File.WriteAllBytes(full, data);
                pathOrError = full;
                return true;
            }
            catch (Exception ex) { pathOrError = ex.Message; return false; }
        }

        public bool LoadTapeIntoReader(string fileNameOrFullPath, out string msg)
        {
            try
            {
                string full = Path.IsPathRooted(fileNameOrFullPath)
                    ? fileNameOrFullPath
                    : Path.Combine(GetPaperTapesDirectory(), fileNameOrFullPath);
                if (!File.Exists(full)) { msg = $"Tape not found: {full}"; return false; }
                _readerTape = File.ReadAllBytes(full);
                _readerPos = 0;
                Interlocked.Increment(ref _tapeVersion);
                msg = $"Loaded tape '{Path.GetFileName(full)}' ({_readerTape.Length} bytes) into reader.";
                return true;
            }
            catch (Exception ex) { msg = ex.Message; return false; }
        }

        public int ReaderTapeLength => _readerTape.Length;
        public int ReaderTapePosition => _readerPos;

        public async Task StartPaperTapeReaderAsync()
        {
            if (IsTapeReading || _readerTape.Length == 0) return;
            if (_readerPos >= _readerTape.Length) _readerPos = 0;

            _tapeReadCts = new CancellationTokenSource();
            var ct = _tapeReadCts.Token;
            IsTapeReading = true;
            Interlocked.Increment(ref _tapeVersion);

            try
            {
                int delayMs = TapeFastMode ? 2 : 100; // Authentic ASR-33 = 10 CPS (100ms/char)
                while (!ct.IsCancellationRequested && _readerPos < _readerTape.Length)
                {
                    byte b = _readerTape[_readerPos++];
                    if (b != 0x00) // Skip blank leader frames
                    {
                        if (LocalMode || !IsConnected)
                            PrintByte(b);
                        else
                        {
                            SendRaw(new[] { b });
                            if (LocalEcho) PrintByte(b);
                        }
                    }
                    Interlocked.Increment(ref _tapeVersion);
                    if (delayMs > 0)
                        await Task.Delay(delayMs, ct);
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                IsTapeReading = false;
                Interlocked.Increment(ref _tapeVersion);
            }
        }

        public void StopPaperTapeReader()
        {
            try { _tapeReadCts?.Cancel(); } catch { }
            IsTapeReading = false;
        }

        public void Dispose() => Disconnect();
    }
}
