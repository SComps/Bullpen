using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BullPen.Vt
{
    public struct VtCell
    {
        public char Char;
        public byte FgColor; // 0 = default phosphor, 1..16 = ANSI palette
        public byte BgColor; // 0 = default black, 1..16 = ANSI palette
        public byte Attr;    // bit0=Bold, bit1=Dim, bit2=Underline, bit3=Blink, bit4=Reverse
    }

    /// <summary>
    /// Pure C# async TCP/IP Telnet + Raw TCP + DEC VT100 / VT220 terminal emulator.
    /// Supports 80 & 132 columns (DECCOLM), scroll regions (DECSTBM), DEC Special Graphics
    /// line-drawing characters, SGR attributes/colors, DA/DSR host queries, application
    /// cursor/keypad modes, and full Telnet IAC negotiation (TTYPE, NAWS, SGA, ECHO, BINARY).
    /// </summary>
    public sealed class VtSession : IDisposable
    {
        public const byte AttrBold = 1 << 0;
        public const byte AttrDim = 1 << 1;
        public const byte AttrUnderline = 1 << 2;
        public const byte AttrBlink = 1 << 3;
        public const byte AttrReverse = 1 << 4;

        private readonly object _lock = new object();
        private VtCell[] _cells;
        private int _rows = 24;
        private int _cols = 80;
        private int _curRow;
        private int _curCol;
        private bool _pendingWrap;
        private int _scrollTop;
        private int _scrollBottom = 23;
        private bool _originMode;
        private bool _autoWrap = true;
        private bool _appCursorKeys;
        private bool _appKeypad;
        private bool _cursorVisible = true;
        private bool _insertMode;
        private bool _newLineMode;
        private bool _reverseScreen;
        private bool _useDecGraphicsG0;
        private bool _useDecGraphicsG1;
        private bool _useG1Shift; // SO (0x0E) / SI (0x0F)
        private bool[] _tabStops;
        private byte _curFg;
        private byte _curBg;
        private byte _curAttr;

        // Saved cursor (DECSC / DECRC & ANSI SCP/RCP)
        private int _savedRow, _savedCol;
        private byte _savedFg, _savedBg, _savedAttr;
        private bool _savedOrigin, _savedDecG0, _savedDecG1, _savedG1Shift;

        // Parser state
        private enum ParseState { Normal, Esc, EscCharset, EscHash, Csi, Osc, OscEsc }
        private ParseState _pState = ParseState.Normal;
        private readonly StringBuilder _csiBuf = new StringBuilder(64);
        private char _charsetSlot;

        // Telnet IAC state
        private enum TelnetState { Data, Iac, Will, Wont, Do, Dont, Sb, SbIac }
        private TelnetState _tState = TelnetState.Data;
        private readonly List<byte> _sbBuf = new List<byte>(64);

        private TcpClient _tcp;
        private NetworkStream _stream;
        private CancellationTokenSource _cts;
        private readonly object _sendLock = new object();

        public string TerminalType { get; set; } = "VT220"; // "VT100" or "VT220"
        public bool LocalEcho { get; set; } = false;
        public bool SendCrLf { get; set; } = false;
        public bool BackspaceSendsBs { get; set; } = false; // false = DEC DEL (0x7F), true = BS (^H / 0x08)
        public bool IsConnected { get; private set; }
        public bool IsConnecting { get; private set; }
        public string ConnectedHost { get; private set; } = "";
        public int ConnectedPort { get; private set; }
        public string StatusMessage { get; private set; } = "Offline";
        public int Version { get; private set; }
        public int Rows => _rows;
        public int Cols => _cols;
        public bool ReverseScreen => _reverseScreen;
        public bool AppCursorKeys => _appCursorKeys;
        public bool AppKeypad => _appKeypad;
        public bool CursorVisible => _cursorVisible;
        public int CursorRow => _curRow;
        public int CursorCol => _curCol;

        public VtSession(string terminalType = "VT220", int cols = 80, int rows = 24)
        {
            TerminalType = string.IsNullOrWhiteSpace(terminalType) ? "VT220" : terminalType.ToUpperInvariant();
            ResetTerminal(cols, rows);
        }

        public void ResetTerminal(int cols = 80, int rows = 24)
        {
            lock (_lock)
            {
                _cols = cols == 132 ? 132 : 80;
                _rows = Math.Clamp(rows, 24, 48);
                _cells = new VtCell[_rows * _cols];
                ClearCells(0, _cells.Length);
                _curRow = 0;
                _curCol = 0;
                _pendingWrap = false;
                _scrollTop = 0;
                _scrollBottom = _rows - 1;
                _originMode = false;
                _autoWrap = true;
                _appCursorKeys = false;
                _appKeypad = false;
                _cursorVisible = true;
                _insertMode = false;
                _newLineMode = false;
                _reverseScreen = false;
                _useDecGraphicsG0 = false;
                _useDecGraphicsG1 = false;
                _useG1Shift = false;
                _tabStops = new bool[_cols];
                for (int c = 8; c < _cols; c += 8) _tabStops[c] = true;
                _curFg = 0;
                _curBg = 0;
                _curAttr = 0;
                _pState = ParseState.Normal;
                Version++;
            }
        }

        public void SetColumnMode(int cols)
        {
            ResetTerminal(cols == 132 ? 132 : 80, _rows);
            if (IsConnected) SendNaws();
        }

        public int Snapshot(ref VtCell[] dest, out int rows, out int cols, out int curRow, out int curCol, out bool reverseScreen)
        {
            lock (_lock)
            {
                rows = _rows;
                cols = _cols;
                curRow = _curRow;
                curCol = _curCol;
                reverseScreen = _reverseScreen;
                int n = _cells.Length;
                if (dest == null || dest.Length != n)
                    dest = new VtCell[n];
                Array.Copy(_cells, dest, n);
                return n;
            }
        }

        public string ExtractScreenText()
        {
            lock (_lock)
            {
                var sb = new StringBuilder(_rows * (_cols + 2));
                for (int r = 0; r < _rows; r++)
                {
                    int rowOff = r * _cols;
                    int end = _cols - 1;
                    while (end >= 0 && (_cells[rowOff + end].Char == '\0' || _cells[rowOff + end].Char == ' '))
                        end--;
                    for (int c = 0; c <= end; c++)
                    {
                        char ch = _cells[rowOff + c].Char;
                        sb.Append(ch == '\0' ? ' ' : ch);
                    }
                    sb.AppendLine();
                }
                return sb.ToString();
            }
        }

        public async Task<bool> ConnectAsync(string host, int port)
        {
            Disconnect();
            ConnectedHost = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
            ConnectedPort = port > 0 ? port : 23;
            IsConnecting = true;
            StatusMessage = $"Connecting to {ConnectedHost}:{ConnectedPort}...";

            try
            {
                _cts = new CancellationTokenSource();
                _tcp = new TcpClient { NoDelay = true };
                var connectTask = _tcp.ConnectAsync(ConnectedHost, ConnectedPort);
                if (await Task.WhenAny(connectTask, Task.Delay(5000, _cts.Token)) != connectTask)
                    throw new TimeoutException($"Timed out connecting to {ConnectedHost}:{ConnectedPort}");
                await connectTask;

                _stream = _tcp.GetStream();
                _tState = TelnetState.Data;
                _sbBuf.Clear();
                IsConnected = true;
                StatusMessage = $"Connected ({ConnectedHost}:{ConnectedPort})";
                _ = Task.Run(() => ReceiveLoopAsync(_cts.Token));
                return true;
            }
            catch (Exception ex)
            {
                StatusMessage = $"Connect failed ({ConnectedHost}:{ConnectedPort}): {ex.Message}";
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
            IsConnected = false;
            try { _cts?.Cancel(); } catch { }
            try { _tcp?.Client?.Shutdown(SocketShutdown.Both); } catch { }
            try { _stream?.Close(); } catch { }
            try { _tcp?.Close(); } catch { }
            _cts = null;
            _stream = null;
            _tcp = null;
        }

        public void SendText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            SendRaw(bytes);
            if (LocalEcho)
                FeedHostBytes(bytes, 0, bytes.Length);
        }

        public void SendEnter()
        {
            SendText((SendCrLf || _newLineMode) ? "\r\n" : "\r");
        }

        public void SendBackspace()
        {
            byte b = BackspaceSendsBs ? (byte)0x08 : (byte)0x7F;
            SendRaw(new[] { b });
            if (LocalEcho)
            {
                byte[] erase = { (byte)'\b', (byte)' ', (byte)'\b' };
                FeedHostBytes(erase, 0, erase.Length);
            }
        }

        public void SendBreak()
        {
            if (!IsConnected) return;
            // Telnet IAC BRK (255, 243)
            SendRaw(new byte[] { 255, 243 });
        }

        public void SendRaw(byte[] data)
        {
            if (!IsConnected || _stream == null || data == null || data.Length == 0) return;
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
            var buf = new byte[4096];
            try
            {
                while (!ct.IsCancellationRequested && _stream != null)
                {
                    int n = await _stream.ReadAsync(buf, 0, buf.Length, ct);
                    if (n <= 0) break;
                    ProcessTelnetAndFeed(buf, n);
                }
            }
            catch { }
            finally
            {
                IsConnected = false;
                if (StatusMessage.StartsWith("Connected"))
                    StatusMessage = $"Disconnected ({ConnectedHost}:{ConnectedPort})";
            }
        }

        private void ProcessTelnetAndFeed(byte[] buf, int count)
        {
            var clean = new byte[count];
            int cleanLen = 0;

            for (int i = 0; i < count; i++)
            {
                byte b = buf[i];
                switch (_tState)
                {
                    case TelnetState.Data:
                        if (b == 255) _tState = TelnetState.Iac;
                        else clean[cleanLen++] = b;
                        break;
                    case TelnetState.Iac:
                        if (b == 255) { clean[cleanLen++] = 255; _tState = TelnetState.Data; }
                        else if (b == 251) _tState = TelnetState.Will;
                        else if (b == 252) _tState = TelnetState.Wont;
                        else if (b == 253) _tState = TelnetState.Do;
                        else if (b == 254) _tState = TelnetState.Dont;
                        else if (b == 250) { _sbBuf.Clear(); _tState = TelnetState.Sb; }
                        else _tState = TelnetState.Data;
                        break;
                    case TelnetState.Will:
                        // Accept SGA (3), ECHO (1), BINARY (0); refuse others
                        if (b == 3 || b == 1 || b == 0)
                            SendRaw(new byte[] { 255, 253, b }); // IAC DO
                        else
                            SendRaw(new byte[] { 255, 254, b }); // IAC DONT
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

            if (cleanLen > 0)
                FeedHostBytes(clean, 0, cleanLen);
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
            byte wHi = (byte)((_cols >> 8) & 0xFF);
            byte wLo = (byte)(_cols & 0xFF);
            byte hHi = (byte)((_rows >> 8) & 0xFF);
            byte hLo = (byte)(_rows & 0xFF);
            SendRaw(new byte[] { 255, 250, 31, wHi, wLo, hHi, hLo, 255, 240 });
        }

        /// <summary>
        /// Feeds raw ANSI/VT100/VT220 bytes directly into the terminal state machine.
        /// Public so self-tests and local echo can also drive the emulator directly.
        /// </summary>
        public void FeedHostBytes(byte[] data, int offset, int length)
        {
            lock (_lock)
            {
                for (int i = 0; i < length; i++)
                {
                    char ch = (char)data[offset + i];
                    ProcessChar(ch);
                }
                Version++;
            }
        }

        private void ProcessChar(char ch)
        {
            if (_pState == ParseState.Osc)
            {
                if (ch == '\a') _pState = ParseState.Normal;
                else if (ch == '\x1b') _pState = ParseState.OscEsc;
                return;
            }
            if (_pState == ParseState.OscEsc)
            {
                _pState = ch == '\\' ? ParseState.Normal : ParseState.Osc;
                return;
            }
            if (_pState == ParseState.EscCharset)
            {
                if (_charsetSlot == '(')
                    _useDecGraphicsG0 = (ch == '0');
                else if (_charsetSlot == ')')
                    _useDecGraphicsG1 = (ch == '0');
                _pState = ParseState.Normal;
                return;
            }
            if (_pState == ParseState.EscHash)
            {
                if (ch == '8') // DECALN — fill screen with 'E'
                {
                    for (int i = 0; i < _cells.Length; i++)
                        _cells[i] = new VtCell { Char = 'E', FgColor = 0, BgColor = 0, Attr = 0 };
                    _curRow = 0;
                    _curCol = 0;
                    _pendingWrap = false;
                }
                // ESC # 3/4/5/6 (DECDHL/DECSWL/DECDWL) consumed cleanly
                _pState = ParseState.Normal;
                return;
            }
            if (_pState == ParseState.Esc)
            {
                HandleEscChar(ch);
                return;
            }
            if (_pState == ParseState.Csi)
            {
                if (ch >= 0x40 && ch <= 0x7E)
                {
                    HandleCsi(_csiBuf.ToString(), ch);
                    _pState = ParseState.Normal;
                }
                else if (ch == '\x1b')
                {
                    _pState = ParseState.Esc;
                }
                else
                {
                    _csiBuf.Append(ch);
                }
                return;
            }

            // VT220 8-bit C1 control characters
            if (ch == '\x9b') { _csiBuf.Clear(); _pState = ParseState.Csi; return; }
            if (ch == '\x84') { LineFeed(); return; }
            if (ch == '\x85') { _curCol = 0; _pendingWrap = false; LineFeed(); return; }
            if (ch == '\x8d') { ReverseIndex(); return; }

            // Normal state control characters
            switch (ch)
            {
                case '\x1b':
                    _pState = ParseState.Esc;
                    return;
                case '\r':
                    _curCol = 0;
                    _pendingWrap = false;
                    return;
                case '\n':
                case '\v':
                case '\f':
                    if (_newLineMode) _curCol = 0;
                    LineFeed();
                    return;
                case '\b':
                    if (_curCol > 0) _curCol--;
                    _pendingWrap = false;
                    return;
                case '\t':
                {
                    _pendingWrap = false;
                    int next = _curCol + 1;
                    while (next < _cols - 1 && (_tabStops == null || next >= _tabStops.Length || !_tabStops[next]))
                        next++;
                    _curCol = Math.Min(_cols - 1, next);
                    return;
                }
                case '\x0e': // SO — Shift Out (select G1)
                    _useG1Shift = true;
                    return;
                case '\x0f': // SI — Shift In (select G0)
                    _useG1Shift = false;
                    return;
                case '\a':
                case '\0':
                case '\x7f': // DEL is ignored on receive per DEC VT100/VT220 spec
                    return;
            }

            if (ch < 0x20) return;

            if (_pendingWrap)
            {
                if (_autoWrap)
                {
                    _curCol = 0;
                    LineFeed();
                }
                _pendingWrap = false;
            }

            if (_insertMode)
            {
                int rowStart = _curRow * _cols;
                for (int c = _cols - 1; c > _curCol; c--)
                    _cells[rowStart + c] = _cells[rowStart + c - 1];
            }

            bool decGfx = _useG1Shift ? _useDecGraphicsG1 : _useDecGraphicsG0;
            char drawCh = decGfx ? MapDecSpecialGraphics(ch) : ch;
            _cells[_curRow * _cols + _curCol] = new VtCell
            {
                Char = drawCh,
                FgColor = _curFg,
                BgColor = _curBg,
                Attr = _curAttr
            };

            if (_curCol >= _cols - 1)
                _pendingWrap = true;
            else
                _curCol++;
        }

        private void HandleEscChar(char ch)
        {
            switch (ch)
            {
                case '[':
                    _csiBuf.Clear();
                    _pState = ParseState.Csi;
                    return;
                case ']':
                    _pState = ParseState.Osc;
                    return;
                case '#':
                    _pState = ParseState.EscHash;
                    return;
                case '(':
                case ')':
                case '*':
                case '+':
                    _charsetSlot = ch;
                    _pState = ParseState.EscCharset;
                    return;
                case 'D': // IND
                    LineFeed();
                    break;
                case 'E': // NEL
                    _curCol = 0;
                    _pendingWrap = false;
                    LineFeed();
                    break;
                case 'H': // HTS (Horizontal Tab Set)
                    if (_tabStops != null && _curCol >= 0 && _curCol < _tabStops.Length)
                        _tabStops[_curCol] = true;
                    break;
                case 'M': // RI (Reverse Index)
                    ReverseIndex();
                    break;
                case '7': // DECSC
                    SaveCursorState();
                    break;
                case '8': // DECRC
                    RestoreCursorState();
                    break;
                case '=': // DECKPAM (Application Keypad)
                    _appKeypad = true;
                    break;
                case '>': // DECKPNM (Normal Keypad)
                    _appKeypad = false;
                    break;
                case 'Z': // DECID (legacy VT100 identify)
                {
                    string da = TerminalType == "VT100" ? "\x1b[?1;2c" : "\x1b[?62;1;2;6;7;8;9c";
                    SendRaw(Encoding.ASCII.GetBytes(da));
                    break;
                }
                case 'c': // RIS
                    ResetTerminal(_cols, _rows);
                    break;
            }
            _pState = ParseState.Normal;
        }

        private void SaveCursorState()
        {
            _savedRow = _curRow; _savedCol = _curCol;
            _savedFg = _curFg; _savedBg = _curBg; _savedAttr = _curAttr;
            _savedOrigin = _originMode; _savedDecG0 = _useDecGraphicsG0;
            _savedDecG1 = _useDecGraphicsG1; _savedG1Shift = _useG1Shift;
        }

        private void RestoreCursorState()
        {
            _curRow = Math.Clamp(_savedRow, 0, _rows - 1);
            _curCol = Math.Clamp(_savedCol, 0, _cols - 1);
            _curFg = _savedFg; _curBg = _savedBg; _savedAttr = _savedAttr;
            _curAttr = _savedAttr;
            _originMode = _savedOrigin; _useDecGraphicsG0 = _savedDecG0;
            _useDecGraphicsG1 = _savedDecG1; _useG1Shift = _savedG1Shift;
            _pendingWrap = false;
        }

        private void HandleCsi(string rawParams, char cmd)
        {
            bool decPrivate = rawParams.StartsWith("?");
            bool secondaryPrefix = rawParams.StartsWith(">");
            string clean = (decPrivate || secondaryPrefix) ? rawParams.Substring(1) : rawParams;
            int[] p = ParseParams(clean);
            int P(int idx, int def) => (idx < p.Length && p[idx] > 0) ? p[idx] : def;
            int P0(int idx, int def) => (idx < p.Length && p[idx] >= 0) ? p[idx] : def;

            if (secondaryPrefix)
            {
                if (cmd == 'c') // Secondary DA (VT220 = >1;10;0c)
                    SendRaw(Encoding.ASCII.GetBytes(TerminalType == "VT100" ? "\x1b[>0;10;0c" : "\x1b[>1;10;0c"));
                return;
            }

            if (decPrivate)
            {
                if (cmd == 'n') // DECXCPR (?6n)
                {
                    if (P0(0, 0) == 6)
                    {
                        int rptRow = _originMode ? (_curRow - _scrollTop + 1) : (_curRow + 1);
                        SendRaw(Encoding.ASCII.GetBytes($"\x1b[?{rptRow};{_curCol + 1}R"));
                    }
                    return;
                }
                bool set = cmd == 'h';
                if (cmd == 'h' || cmd == 'l')
                {
                    foreach (int mode in p)
                    {
                        switch (mode)
                        {
                            case 1: _appCursorKeys = set; break;
                            case 3: // DECCOLM 132 / 80 column switch
                                ResetTerminal(set ? 132 : 80, _rows);
                                break;
                            case 5: _reverseScreen = set; break;
                            case 6: _originMode = set; _curRow = _originMode ? _scrollTop : 0; _curCol = 0; _pendingWrap = false; break;
                            case 7: _autoWrap = set; break;
                            case 25: _cursorVisible = set; break; // DECTCEM Show/Hide Cursor
                        }
                    }
                }
                return;
            }

            switch (cmd)
            {
                case 'A': // CUU — clamp at scrollTop only if starting inside/below scrollTop
                {
                    int limit = _curRow >= _scrollTop ? _scrollTop : 0;
                    _curRow = Math.Max(limit, _curRow - P(0, 1));
                    _pendingWrap = false;
                    break;
                }
                case 'B': // CUD — clamp at scrollBottom only if starting inside/above scrollBottom
                {
                    int limit = _curRow <= _scrollBottom ? _scrollBottom : _rows - 1;
                    _curRow = Math.Min(limit, _curRow + P(0, 1));
                    _pendingWrap = false;
                    break;
                }
                case 'C': _curCol = Math.Min(_cols - 1, _curCol + P(0, 1)); _pendingWrap = false; break;
                case 'D': _curCol = Math.Max(0, _curCol - P(0, 1)); _pendingWrap = false; break;
                case 'E': // CNL — Cursor Next Line
                {
                    int limit = _curRow <= _scrollBottom ? _scrollBottom : _rows - 1;
                    _curRow = Math.Min(limit, _curRow + P(0, 1));
                    _curCol = 0;
                    _pendingWrap = false;
                    break;
                }
                case 'F': // CPL — Cursor Previous Line
                {
                    int limit = _curRow >= _scrollTop ? _scrollTop : 0;
                    _curRow = Math.Max(limit, _curRow - P(0, 1));
                    _curCol = 0;
                    _pendingWrap = false;
                    break;
                }
                case 'G': // CHA — Cursor Horizontal Absolute
                case '`':
                    _curCol = Math.Clamp(P(0, 1) - 1, 0, _cols - 1);
                    _pendingWrap = false;
                    break;
                case 'd': // VPA — Vertical Position Absolute
                {
                    int r = P(0, 1) - 1;
                    if (_originMode)
                        _curRow = Math.Clamp(_scrollTop + r, _scrollTop, _scrollBottom);
                    else
                        _curRow = Math.Clamp(r, 0, _rows - 1);
                    _pendingWrap = false;
                    break;
                }
                case 'H': // CUP
                case 'f': // HVP
                {
                    int r = P(0, 1) - 1;
                    int c = P(1, 1) - 1;
                    if (_originMode)
                        _curRow = Math.Clamp(_scrollTop + r, _scrollTop, _scrollBottom);
                    else
                        _curRow = Math.Clamp(r, 0, _rows - 1);
                    _curCol = Math.Clamp(c, 0, _cols - 1);
                    _pendingWrap = false;
                    break;
                }
                case 'J': // Erase Display (ED)
                {
                    int m = P0(0, 0);
                    int curIdx = _curRow * _cols + _curCol;
                    if (m == 0) ClearCells(curIdx, _cells.Length - curIdx);
                    else if (m == 1) ClearCells(0, curIdx + 1);
                    else if (m == 2 || m == 3) ClearCells(0, _cells.Length);
                    break;
                }
                case 'K': // Erase Line (EL)
                {
                    int m = P0(0, 0);
                    int rowStart = _curRow * _cols;
                    if (m == 0) ClearCells(rowStart + _curCol, _cols - _curCol);
                    else if (m == 1) ClearCells(rowStart, _curCol + 1);
                    else if (m == 2) ClearCells(rowStart, _cols);
                    break;
                }
                case 'X': // ECH — Erase Characters (without moving cursor)
                {
                    int n = Math.Min(P(0, 1), _cols - _curCol);
                    ClearCells(_curRow * _cols + _curCol, n);
                    break;
                }
                case 'L': // IL — Insert Lines (ignored outside scroll region)
                    if (_curRow >= _scrollTop && _curRow <= _scrollBottom)
                    {
                        ScrollDown(_curRow, _scrollBottom, P(0, 1));
                        _curCol = 0;
                        _pendingWrap = false;
                    }
                    break;
                case 'M': // DL — Delete Lines (ignored outside scroll region)
                    if (_curRow >= _scrollTop && _curRow <= _scrollBottom)
                    {
                        ScrollUp(_curRow, _scrollBottom, P(0, 1));
                        _curCol = 0;
                        _pendingWrap = false;
                    }
                    break;
                case 'S': // SU — Scroll Up
                    ScrollUp(_scrollTop, _scrollBottom, P(0, 1));
                    break;
                case 'T': // SD — Scroll Down
                    ScrollDown(_scrollTop, _scrollBottom, P(0, 1));
                    break;
                case 'P': // DCH — Delete Chars
                {
                    int n = P(0, 1);
                    int rowStart = _curRow * _cols;
                    for (int c = _curCol; c < _cols; c++)
                        _cells[rowStart + c] = (c + n < _cols) ? _cells[rowStart + c + n] : BlankCell();
                    break;
                }
                case '@': // ICH — Insert Chars
                {
                    int n = P(0, 1);
                    int rowStart = _curRow * _cols;
                    for (int c = _cols - 1; c >= _curCol; c--)
                        _cells[rowStart + c] = (c - n >= _curCol) ? _cells[rowStart + c - n] : BlankCell();
                    break;
                }
                case 'h': // Standard ANSI modes (IRM=4, LNM=20)
                case 'l':
                {
                    bool set = cmd == 'h';
                    foreach (int mode in p)
                    {
                        if (mode == 4) _insertMode = set;
                        else if (mode == 20) _newLineMode = set;
                    }
                    break;
                }
                case 'g': // TBC — Tab Clear
                {
                    int m = P0(0, 0);
                    if (_tabStops != null)
                    {
                        if (m == 0 && _curCol >= 0 && _curCol < _tabStops.Length) _tabStops[_curCol] = false;
                        else if (m == 3) Array.Clear(_tabStops, 0, _tabStops.Length);
                    }
                    break;
                }
                case 'r': // DECSTBM Set Scroll Region
                {
                    int top = Math.Clamp(P(0, 1) - 1, 0, _rows - 1);
                    int bot = Math.Clamp(P(1, _rows) - 1, top, _rows - 1);
                    _scrollTop = top;
                    _scrollBottom = bot;
                    _curRow = _originMode ? _scrollTop : 0;
                    _curCol = 0;
                    _pendingWrap = false;
                    break;
                }
                case 's': // ANSI Save Cursor (SCP)
                    SaveCursorState();
                    break;
                case 'u': // ANSI Restore Cursor (RCP)
                    RestoreCursorState();
                    break;
                case 'm': // SGR
                    ApplySgr(p);
                    break;
                case 'c': // Primary DA (Device Attributes)
                {
                    string da = TerminalType == "VT100" ? "\x1b[?1;2c" : "\x1b[?62;1;2;6;7;8;9c";
                    SendRaw(Encoding.ASCII.GetBytes(da));
                    break;
                }
                case 'n': // DSR / CPR (Device Status Report)
                {
                    int m = P0(0, 0);
                    if (m == 5) SendRaw(Encoding.ASCII.GetBytes("\x1b[0n"));
                    else if (m == 6)
                    {
                        int rptRow = _originMode ? (_curRow - _scrollTop + 1) : (_curRow + 1);
                        SendRaw(Encoding.ASCII.GetBytes($"\x1b[{rptRow};{_curCol + 1}R"));
                    }
                    break;
                }
            }
        }

        private void ApplySgr(int[] p)
        {
            if (p.Length == 0) { _curFg = 0; _curBg = 0; _curAttr = 0; return; }
            foreach (int code in p)
            {
                if (code <= 0) { _curFg = 0; _curBg = 0; _curAttr = 0; }
                else if (code == 1) _curAttr |= AttrBold;
                else if (code == 2) _curAttr |= AttrDim;
                else if (code == 4) _curAttr |= AttrUnderline;
                else if (code == 5) _curAttr |= AttrBlink;
                else if (code == 7) _curAttr |= AttrReverse;
                else if (code == 22) _curAttr &= unchecked((byte)~(AttrBold | AttrDim));
                else if (code == 24) _curAttr &= unchecked((byte)~AttrUnderline);
                else if (code == 25) _curAttr &= unchecked((byte)~AttrBlink);
                else if (code == 27) _curAttr &= unchecked((byte)~AttrReverse);
                else if (code >= 30 && code <= 37) _curFg = (byte)(code - 30 + 1);
                else if (code == 39) _curFg = 0;
                else if (code >= 40 && code <= 47) _curBg = (byte)(code - 40 + 1);
                else if (code == 49) _curBg = 0;
                else if (code >= 90 && code <= 97) _curFg = (byte)(code - 90 + 9);
                else if (code >= 100 && code <= 107) _curBg = (byte)(code - 100 + 9);
            }
        }

        private void LineFeed()
        {
            _pendingWrap = false;
            if (_curRow == _scrollBottom)
                ScrollUp(_scrollTop, _scrollBottom, 1);
            else if (_curRow < _rows - 1)
                _curRow++;
        }

        private void ReverseIndex()
        {
            _pendingWrap = false;
            if (_curRow == _scrollTop)
                ScrollDown(_scrollTop, _scrollBottom, 1);
            else if (_curRow > 0)
                _curRow--;
        }

        private void ScrollUp(int top, int bot, int count)
        {
            count = Math.Clamp(count, 1, bot - top + 1);
            for (int r = top; r <= bot - count; r++)
                Array.Copy(_cells, (r + count) * _cols, _cells, r * _cols, _cols);
            ClearCells((bot - count + 1) * _cols, count * _cols);
        }

        private void ScrollDown(int top, int bot, int count)
        {
            count = Math.Clamp(count, 1, bot - top + 1);
            for (int r = bot; r >= top + count; r--)
                Array.Copy(_cells, (r - count) * _cols, _cells, r * _cols, _cols);
            ClearCells(top * _cols, count * _cols);
        }

        private VtCell BlankCell() => new VtCell { Char = ' ', FgColor = _curFg, BgColor = _curBg, Attr = 0 };

        private void ClearCells(int start, int count)
        {
            int end = Math.Min(_cells.Length, start + count);
            for (int i = Math.Max(0, start); i < end; i++)
                _cells[i] = new VtCell { Char = ' ', FgColor = 0, BgColor = 0, Attr = 0 };
        }

        private static int[] ParseParams(string s)
        {
            if (string.IsNullOrEmpty(s)) return Array.Empty<int>();
            string[] parts = s.Split(';');
            var res = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                res[i] = int.TryParse(parts[i], out int v) ? v : 0;
            return res;
        }

        private static char MapDecSpecialGraphics(char ch) => ch switch
        {
            'j' => '\u2518', 'k' => '\u2510', 'l' => '\u250C', 'm' => '\u2514',
            'n' => '\u253C', 'q' => '\u2500', 't' => '\u251C', 'u' => '\u2524',
            'v' => '\u2534', 'w' => '\u252C', 'x' => '\u2502',
            'a' => '\u2592', 'f' => '\u00B0', 'g' => '\u00B1',
            _ => ch
        };

        public void Dispose() => Disconnect();
    }
}
