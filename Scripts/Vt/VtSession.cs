using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BullPen.Core;

namespace BullPen.Vt
{
    public struct VtCell
    {
        public char Char;
        public byte FgColor; // 0 = default phosphor, 1..16 = ANSI palette
        public byte BgColor; // 0 = default black, 1..16 = ANSI palette
        public byte Attr;    // bit0=Bold, bit1=Dim, bit2=Underline, bit3=Blink, bit4=Reverse, bit5=Hidden, bit6=Protected
    }

    /// <summary>
    /// Pure C# async TCP/IP Telnet + Raw TCP + DEC VT100 / VT220 / VT52 terminal emulator.
    /// Supports 80 &amp; 132 columns (DECCOLM), scroll regions (DECSTBM), double-width &amp; double-height
    /// lines (DECDWL/DECDHL), full G0-G3 character sets (US, UK, DEC Special Graphics, DEC Supplemental),
    /// SGR attributes/colors, ENQ answerback, DA1/DA2/DECID/DSR/CPR/DECREQTPARM host queries,
    /// DECSTR/DECSCL/DECSCA/DECSED/DECSEL, DCS/OSC/PM/APC framing, 7-bit &amp; 8-bit C1 controls,
    /// VT52 sub-mode, alternate screen buffer, and Telnet IAC negotiation (TTYPE, NAWS, SGA, ECHO, BINARY).
    /// </summary>
    public sealed class VtSession : IDisposable
    {
        public const byte AttrBold      = 1 << 0;
        public const byte AttrDim       = 1 << 1;
        public const byte AttrUnderline = 1 << 2;
        public const byte AttrBlink     = 1 << 3;
        public const byte AttrReverse   = 1 << 4;
        public const byte AttrHidden    = 1 << 5;
        public const byte AttrProtected = 1 << 6;

        public const byte LineAttrNormal       = 0;
        public const byte LineAttrDoubleWidth  = 1;
        public const byte LineAttrDoubleTop    = 2;
        public const byte LineAttrDoubleBottom = 3;

        private enum Charset { UsAscii, Uk, DecSpecialGraphics, DecSupplemental }

        private readonly object _lock = new object();
        private VtCell[] _cells;
        private byte[] _lineAttrs;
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
        private bool _send8BitC1;
        private bool _vt52Mode;
        private bool _vt52Graphics;
        private bool _protectedWrite;
        private char _lastGraphicChar = ' ';

        // G0..G3 character sets + GL/GR locking shifts + single shift
        private readonly Charset[] _gSets = { Charset.UsAscii, Charset.UsAscii, Charset.DecSupplemental, Charset.DecSupplemental };
        private int _glIndex;       // 0..3
        private int _grIndex = 2;   // 0..3 (G2 = DEC Supplemental by default on VT220)
        private int _singleShift = -1; // -1 = none, 2 = SS2, 3 = SS3

        private bool[] _tabStops;
        private byte _curFg;
        private byte _curBg;
        private byte _curAttr;

        // Saved cursor (DECSC / DECRC & ANSI SCP/RCP)
        private int _savedRow, _savedCol;
        private byte _savedFg, _savedBg, _savedAttr;
        private bool _savedOrigin, _savedAutoWrap, _savedProtected;
        private readonly Charset[] _savedGSets = { Charset.UsAscii, Charset.UsAscii, Charset.DecSupplemental, Charset.DecSupplemental };
        private int _savedGlIndex, _savedGrIndex = 2;

        // Alternate screen buffer (CSI ? 47 / 1047 / 1049)
        private bool _usingAltScreen;
        private VtCell[] _mainScreenBackup;
        private byte[] _mainLineAttrsBackup;
        private int _mainSavedRow, _mainSavedCol;

        // VT500-style parser state
        private enum ParseState
        {
            Normal,
            Esc,
            EscIntermediate,
            Csi,
            Osc,
            OscEsc,
            Dcs,
            DcsEsc,
            StringIgnore,
            StringIgnoreEsc,
            Vt52Esc,
            Vt52CupRow,
            Vt52CupCol
        }
        private ParseState _pState = ParseState.Normal;
        private readonly StringBuilder _escInter = new StringBuilder(8);
        private readonly StringBuilder _csiBuf = new StringBuilder(64);
        private readonly StringBuilder _csiInter = new StringBuilder(8);
        private char _csiPrefix;
        private int _vt52PendingRow;

        // Data General Dasher D2 (Model 6053) native single-byte protocol state
        private enum DasherState { Normal, CupCol, CupRow, Ext1E, AnsiEsc, AnsiCsi, AnsiOsc, AnsiOscEsc, AnsiSkipOne, AnsiStr, AnsiStrEsc }
        private DasherState _dasherState = DasherState.Normal;
        private int _dasherPendingCol;
        private bool _dasherRollEnabled = true;
        private bool _dasherBlinkEnabled = true;
        private readonly StringBuilder _dasherCsiBuf = new StringBuilder(32);
        private readonly byte[] _dasherUtf8Buf = new byte[4];
        private int _dasherUtf8Len;
        private int _dasherUtf8Need;

        // Interactive in-terminal SSH login/password prompt state (PuTTY / OpenSSH style)
        private enum SshPromptState { None, Username, Password, Authenticating }
        private SshPromptState _sshPromptState = SshPromptState.None;
        private readonly StringBuilder _sshPromptBuf = new StringBuilder(64);
        private string _sshPendingUser = "";
        private string _sshPendingKeyPath = "";
        private int _sshAuthAttempts;

        // Telnet IAC state
        private enum TelnetState { Data, Iac, Will, Wont, Do, Dont, Sb, SbIac }
        private TelnetState _tState = TelnetState.Data;
        private readonly List<byte> _sbBuf = new List<byte>(64);

        private TcpClient _tcp;
        private NetworkStream _stream;
        private SshTerminalTransport _ssh;
        private CancellationTokenSource _cts;
        private readonly object _sendLock = new object();

        public bool IsSshSession { get; private set; }

        public string TerminalType { get; set; } = "VT220"; // "VT100", "VT220", or "D2" (Data General Dasher D2 / 6053)
        public bool IsDasherD2 =>
            string.Equals(TerminalType, "D2", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(TerminalType, "DASHERD2", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(TerminalType, "DG6053", StringComparison.OrdinalIgnoreCase);
        public string Answerback { get; set; } = "";        // Sent in response to ENQ (0x05); defaults to TerminalType + CR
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
        public bool Vt52Mode => _vt52Mode;
        public int CursorRow => _curRow;
        public int CursorCol => _curCol;

        public VtSession(string terminalType = "VT220", int cols = 80, int rows = 24)
        {
            TerminalType = string.IsNullOrWhiteSpace(terminalType) ? "VT220" : terminalType.ToUpperInvariant();
            Answerback = TerminalType + "\r";
            ResetTerminal(cols, rows);
        }

        public void ResetTerminal(int cols = 80, int rows = 24)
        {
            lock (_lock)
            {
                _cols = cols == 132 ? 132 : 80;
                _rows = Math.Clamp(rows, 24, 48);
                _cells = new VtCell[_rows * _cols];
                _lineAttrs = new byte[_rows];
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
                _send8BitC1 = false;
                _vt52Mode = false;
                _vt52Graphics = false;
                _protectedWrite = false;
                _lastGraphicChar = ' ';
                _gSets[0] = Charset.UsAscii;
                _gSets[1] = Charset.UsAscii;
                _gSets[2] = Charset.DecSupplemental;
                _gSets[3] = Charset.DecSupplemental;
                _glIndex = 0;
                _grIndex = 2;
                _singleShift = -1;
                _tabStops = new bool[_cols];
                for (int c = 8; c < _cols; c += 8) _tabStops[c] = true;
                _curFg = 0;
                _curBg = 0;
                _curAttr = 0;
                _usingAltScreen = false;
                _mainScreenBackup = null;
                _mainLineAttrsBackup = null;
                _pState = ParseState.Normal;
                _escInter.Clear();
                _csiBuf.Clear();
                _csiInter.Clear();
                _csiPrefix = '\0';
                _dasherState = DasherState.Normal;
                _dasherRollEnabled = true;
                _dasherBlinkEnabled = true;
                _dasherCsiBuf.Clear();
                _dasherUtf8Len = 0;
                _dasherUtf8Need = 0;
                SaveCursorState();
                Version++;
            }
        }

        /// <summary>
        /// DECSTR (CSI ! p) — Soft Terminal Reset per DEC VT220 spec.
        /// Resets modes, scroll region, charsets, and attributes without clearing the screen.
        /// </summary>
        private void SoftReset()
        {
            _cursorVisible = true;
            _insertMode = false;
            _originMode = false;
            _autoWrap = true;
            _appCursorKeys = false;
            _appKeypad = false;
            _scrollTop = 0;
            _scrollBottom = _rows - 1;
            _curFg = 0;
            _curBg = 0;
            _curAttr = 0;
            _protectedWrite = false;
            _gSets[0] = Charset.UsAscii;
            _gSets[1] = Charset.UsAscii;
            _gSets[2] = Charset.DecSupplemental;
            _gSets[3] = Charset.DecSupplemental;
            _glIndex = 0;
            _grIndex = 2;
            _singleShift = -1;
            _vt52Mode = false;
            _vt52Graphics = false;
            _pendingWrap = false;
            SaveCursorState();
        }

        /// <summary>
        /// DECCOLM (CSI ? 3 h / l) — Switch between 80 and 132 columns.
        /// Clears the screen, resets scroll margins and tab stops, and homes cursor,
        /// while preserving unrelated terminal modes (DECCKM, DECKPAM, DECSCNM, DECAWM, charsets).
        /// </summary>
        private void ApplyDeccolm(int newCols)
        {
            _cols = newCols == 132 ? 132 : 80;
            _cells = new VtCell[_rows * _cols];
            _lineAttrs = new byte[_rows];
            ClearCells(0, _cells.Length);
            _curRow = 0;
            _curCol = 0;
            _pendingWrap = false;
            _scrollTop = 0;
            _scrollBottom = _rows - 1;
            _originMode = false;
            _tabStops = new bool[_cols];
            for (int c = 8; c < _cols; c += 8) _tabStops[c] = true;
            if (IsConnected)
            {
                if (IsSshSession) _ssh?.Resize((uint)_cols, (uint)_rows);
                else SendNaws();
            }
        }

        public void SetColumnMode(int cols)
        {
            lock (_lock)
            {
                ApplyDeccolm(cols);
                Version++;
            }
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

        public void SnapshotLineAttrs(ref byte[] dest)
        {
            lock (_lock)
            {
                if (dest == null || dest.Length != _rows)
                    dest = new byte[_rows];
                Array.Copy(_lineAttrs, dest, _rows);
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
                IsSshSession = false;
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

        public async Task<bool> ConnectSshAsync(string host, int port, string username, string password, string keyPath = "")
        {
            Disconnect();
            ConnectedHost = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
            ConnectedPort = (port > 0 && port <= 65535) ? port : 22;
            username = (username ?? "").Trim();
            password ??= "";
            keyPath = (keyPath ?? "").Trim();

            _sshPendingUser = username;
            _sshPendingKeyPath = keyPath;
            _sshAuthAttempts = 0;
            _sshPromptBuf.Clear();

            // If username is missing, open the live terminal screen and prompt "login as: "
            if (string.IsNullOrEmpty(username))
            {
                ResetTerminal(_cols, _rows);
                IsSshSession = true;
                IsConnected = true;
                _sshPromptState = SshPromptState.Username;
                StatusMessage = $"SSH login ({ConnectedHost}:{ConnectedPort})";
                FeedLocalPrompt($"SSH: {ConnectedHost}:{ConnectedPort}\r\nlogin as: ");
                return true;
            }

            // If password is blank and no explicit key file was provided:
            // try unencrypted default ~/.ssh keys first; if none work, prompt for password on screen
            if (string.IsNullOrEmpty(password) && string.IsNullOrEmpty(keyPath))
            {
                if (SshTerminalTransport.HasUnencryptedDefaultKey())
                {
                    IsConnecting = true;
                    StatusMessage = $"SSH connecting to {username}@{ConnectedHost}:{ConnectedPort}...";
                    try
                    {
                        await OpenSshTransportAsync(username, "", "", keysOnly: true);
                        return true;
                    }
                    catch (Renci.SshNet.Common.SshAuthenticationException)
                    {
                        // Key rejected -> fall through to interactive on-screen password prompt
                    }
                    catch (Exception ex)
                    {
                        StatusMessage = $"SSH failed ({ConnectedHost}:{ConnectedPort}): {ex.Message}";
                        Disconnect();
                        return false;
                    }
                    finally
                    {
                        IsConnecting = false;
                    }
                }

                ResetTerminal(_cols, _rows);
                IsSshSession = true;
                IsConnected = true;
                _sshPromptState = SshPromptState.Password;
                StatusMessage = $"SSH password ({username}@{ConnectedHost}:{ConnectedPort})";
                FeedLocalPrompt($"{username}@{ConnectedHost}'s password: ");
                return true;
            }

            IsConnecting = true;
            StatusMessage = $"SSH connecting to {username}@{ConnectedHost}:{ConnectedPort}...";
            try
            {
                await OpenSshTransportAsync(username, password, keyPath, keysOnly: false);
                return true;
            }
            catch (Exception ex)
            {
                StatusMessage = $"SSH failed ({ConnectedHost}:{ConnectedPort}): {ex.Message}";
                Disconnect();
                return false;
            }
            finally
            {
                IsConnecting = false;
            }
        }

        private async Task OpenSshTransportAsync(string username, string password, string keyPath, bool keysOnly)
        {
            var ssh = new SshTerminalTransport();
            string ptyTerm = IsDasherD2 ? "d200" : TerminalType.ToLowerInvariant();
            await ssh.ConnectAsync(
                ConnectedHost,
                ConnectedPort,
                username,
                password,
                keyPath,
                ptyTerm,
                (uint)_cols,
                (uint)_rows,
                onData: (buf, n) => FeedHostBytes(buf, 0, n),
                onDisconnected: reason =>
                {
                    IsConnected = false;
                    IsSshSession = false;
                    _sshPromptState = SshPromptState.None;
                    if (StatusMessage.StartsWith("Connected"))
                        StatusMessage = $"{reason} ({ConnectedHost}:{ConnectedPort})";
                },
                keysOnly: keysOnly);

            _ssh = ssh;
            _sshPromptState = SshPromptState.None;
            IsSshSession = true;
            IsConnected = true;
            StatusMessage = $"Connected SSH ({username}@{ConnectedHost}:{ConnectedPort})";
        }

        private void FeedLocalPrompt(string text)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            FeedHostBytes(bytes, 0, bytes.Length);
        }

        private void HandleSshPromptBytes(byte[] data)
        {
            if (_sshPromptState == SshPromptState.Authenticating)
            {
                foreach (byte b in data)
                {
                    if (b == 0x03)
                    {
                        FeedLocalPrompt("^C\r\n");
                        Disconnect();
                        return;
                    }
                }
                return;
            }

            foreach (byte b in data)
            {
                if (b == 0x03) // Ctrl-C cancels interactive SSH login
                {
                    FeedLocalPrompt("^C\r\nDisconnected.\r\n");
                    Disconnect();
                    return;
                }
                if (b == 0x0D || b == 0x0A) // Enter submits current prompt
                {
                    string entered = _sshPromptBuf.ToString();
                    _sshPromptBuf.Clear();
                    FeedLocalPrompt("\r\n");

                    if (_sshPromptState == SshPromptState.Username)
                    {
                        _sshPendingUser = entered.Trim();
                        if (string.IsNullOrEmpty(_sshPendingUser))
                        {
                            FeedLocalPrompt("login as: ");
                            return;
                        }
                        _ = TryKeyOrPromptPasswordAsync();
                        return;
                    }
                    else if (_sshPromptState == SshPromptState.Password)
                    {
                        _sshPromptState = SshPromptState.Authenticating;
                        _ = CompleteInteractiveSshAuthAsync(_sshPendingUser, entered, _sshPendingKeyPath);
                        return;
                    }
                }
                else if (b == 0x08 || b == 0x7F) // Backspace / DEL
                {
                    if (_sshPromptBuf.Length > 0)
                    {
                        _sshPromptBuf.Length--;
                        if (_sshPromptState == SshPromptState.Username)
                        {
                            byte[] erase = IsDasherD2
                                ? new byte[] { 0x19, (byte)' ', 0x19 }
                                : new byte[] { (byte)'\b', (byte)' ', (byte)'\b' };
                            FeedHostBytes(erase, 0, erase.Length);
                        }
                    }
                }
                else if (b >= 0x20 && b <= 0x7E)
                {
                    if (_sshPromptBuf.Length < 128)
                    {
                        _sshPromptBuf.Append((char)b);
                        if (_sshPromptState == SshPromptState.Username)
                            FeedHostBytes(new[] { b }, 0, 1);
                    }
                }
            }
        }

        private async Task TryKeyOrPromptPasswordAsync()
        {
            if (string.IsNullOrEmpty(_sshPendingKeyPath) && SshTerminalTransport.HasUnencryptedDefaultKey())
            {
                _sshPromptState = SshPromptState.Authenticating;
                StatusMessage = $"SSH authenticating ({_sshPendingUser}@{ConnectedHost}:{ConnectedPort})...";
                try
                {
                    await OpenSshTransportAsync(_sshPendingUser, "", "", keysOnly: true);
                    return;
                }
                catch (Renci.SshNet.Common.SshAuthenticationException)
                {
                    // Key not accepted by server — prompt for password on screen
                }
                catch (Exception ex)
                {
                    FeedLocalPrompt($"SSH error: {ex.Message}\r\n");
                    StatusMessage = $"SSH failed ({ConnectedHost}:{ConnectedPort}): {ex.Message}";
                    Disconnect();
                    return;
                }
            }

            if (!IsConnected) return;
            _sshPromptState = SshPromptState.Password;
            StatusMessage = $"SSH password ({_sshPendingUser}@{ConnectedHost}:{ConnectedPort})";
            FeedLocalPrompt($"{_sshPendingUser}@{ConnectedHost}'s password: ");
        }

        private async Task CompleteInteractiveSshAuthAsync(string username, string password, string keyPath)
        {
            StatusMessage = $"SSH authenticating ({username}@{ConnectedHost}:{ConnectedPort})...";
            try
            {
                await OpenSshTransportAsync(username, password, keyPath, keysOnly: false);
            }
            catch (Renci.SshNet.Common.SshAuthenticationException)
            {
                if (!IsConnected) return;
                _sshAuthAttempts++;
                if (_sshAuthAttempts >= 3)
                {
                    FeedLocalPrompt("Access denied.\r\nToo many authentication failures.\r\n");
                    StatusMessage = $"SSH authentication failed ({ConnectedHost}:{ConnectedPort})";
                    Disconnect();
                    return;
                }
                _sshPromptState = SshPromptState.Password;
                StatusMessage = $"SSH password ({username}@{ConnectedHost}:{ConnectedPort})";
                FeedLocalPrompt($"Access denied\r\n{username}@{ConnectedHost}'s password: ");
            }
            catch (Exception ex)
            {
                if (!IsConnected) return;
                FeedLocalPrompt($"SSH error: {ex.Message}\r\n");
                StatusMessage = $"SSH failed ({ConnectedHost}:{ConnectedPort}): {ex.Message}";
                Disconnect();
            }
        }

        public void Disconnect()
        {
            IsConnected = false;
            IsSshSession = false;
            _sshPromptState = SshPromptState.None;
            _sshPromptBuf.Clear();
            try { _ssh?.Dispose(); } catch { }
            _ssh = null;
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
            if (_sshPromptState != SshPromptState.None)
            {
                HandleSshPromptBytes(bytes);
                return;
            }
            SendRaw(bytes);
            if (LocalEcho)
                FeedHostBytes(bytes, 0, bytes.Length);
        }

        public void SendEnter()
        {
            if (_sshPromptState != SshPromptState.None)
            {
                HandleSshPromptBytes(new byte[] { 0x0D });
                return;
            }
            SendText((SendCrLf || _newLineMode) ? "\r\n" : "\r");
        }

        public void SendBackspace()
        {
            byte b = BackspaceSendsBs ? (byte)0x08 : (byte)0x7F;
            if (_sshPromptState != SshPromptState.None)
            {
                HandleSshPromptBytes(new[] { b });
                return;
            }
            SendRaw(new[] { b });
            if (LocalEcho)
            {
                byte[] erase = IsDasherD2
                    ? new byte[] { 0x19, (byte)' ', 0x19 } // Dasher D2: Cursor Left, Space, Cursor Left
                    : new byte[] { (byte)'\b', (byte)' ', (byte)'\b' };
                FeedHostBytes(erase, 0, erase.Length);
            }
        }

        public void SendBreak()
        {
            if (!IsConnected) return;
            if (IsSshSession)
            {
                // Send Ctrl-C (ETX) over SSH interactive PTY (or cancel prompt)
                SendRaw(new byte[] { 0x03 });
                return;
            }
            // Telnet IAC BRK (255, 243)
            SendRaw(new byte[] { 255, 243 });
        }

        public void SendRaw(byte[] data)
        {
            if (!IsConnected || data == null || data.Length == 0) return;
            if (_sshPromptState != SshPromptState.None)
            {
                HandleSshPromptBytes(data);
                return;
            }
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

        private void SendCsiReply(string body)
        {
            if (_send8BitC1 && !string.Equals(TerminalType, "VT100", StringComparison.OrdinalIgnoreCase))
            {
                byte[] b = new byte[1 + body.Length];
                b[0] = 0x9B;
                Encoding.ASCII.GetBytes(body, 0, body.Length, b, 1);
                SendRaw(b);
            }
            else
            {
                SendRaw(Encoding.ASCII.GetBytes("\x1b[" + body));
            }
        }

        private void SendPrimaryDa()
        {
            bool isVt100 = string.Equals(TerminalType, "VT100", StringComparison.OrdinalIgnoreCase);
            SendCsiReply(isVt100 ? "?1;2c" : "?62;1;2;6;7;8;9c");
        }

        private void SendAnswerback()
        {
            if (!string.IsNullOrEmpty(Answerback))
                SendRaw(Encoding.ASCII.GetBytes(Answerback));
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
        /// Feeds raw ANSI/VT100/VT220/VT52 bytes directly into the terminal state machine.
        /// Public so self-tests and local echo can also drive the emulator directly.
        /// </summary>
        public void FeedHostBytes(byte[] data, int offset, int length)
        {
            lock (_lock)
            {
                bool dasher = IsDasherD2;
                for (int i = 0; i < length; i++)
                {
                    byte raw = data[offset + i];
                    if (dasher) ProcessDasherD2Byte(raw);
                    else ProcessByte(raw);
                }
                Version++;
            }
        }

        /// <summary>
        /// Native Data General Dasher D2 (Model 6053) single-byte control code state machine.
        /// Uses binary single-byte controls (0x03..0x1E) rather than ANSI ESC [ sequences.
        /// </summary>
        private void ProcessDasherD2Byte(byte raw)
        {
            // Decode multi-byte UTF-8 sequences (e.g. Linux/DietPi MOTD box-drawing, °C, bullets)
            // BEFORE 7-bit parity masking, so high-bit bytes (0xC2/0xE2/0x94/0xB0) don't masquerade
            // as Dasher control codes (0x14 Underline) or ASCII ('b', 'B', '0').
            if (_dasherState == DasherState.Normal)
            {
                if (_dasherUtf8Need > 0)
                {
                    if ((raw & 0xC0) == 0x80)
                    {
                        _dasherUtf8Buf[_dasherUtf8Len++] = raw;
                        if (_dasherUtf8Len < _dasherUtf8Need) return;
                        char mapped = MapDasherUtf8(_dasherUtf8Buf, _dasherUtf8Len);
                        _dasherUtf8Len = 0;
                        _dasherUtf8Need = 0;
                        PutDasherChar(mapped);
                        return;
                    }
                    _dasherUtf8Len = 0;
                    _dasherUtf8Need = 0;
                }
                if (raw >= 0xC0)
                {
                    _dasherUtf8Buf[0] = raw;
                    _dasherUtf8Len = 1;
                    _dasherUtf8Need = (raw < 0xE0) ? 2 : (raw < 0xF0) ? 3 : 4;
                    return;
                }
                if (raw >= 0x80) return; // stray UTF-8 continuation byte
            }

            byte b = (byte)(raw & 0x7F);

            if (_dasherState == DasherState.CupCol)
            {
                _dasherPendingCol = b;
                _dasherState = DasherState.CupRow;
                return;
            }
            if (_dasherState == DasherState.CupRow)
            {
                _curCol = _dasherPendingCol % _cols;
                _curRow = b % _rows;
                _pendingWrap = false;
                _dasherState = DasherState.Normal;
                return;
            }
            if (_dasherState == DasherState.Ext1E)
            {
                _dasherState = DasherState.Normal;
                if (b == 'D') _curAttr |= AttrReverse;
                else if (b == 'E') _curAttr &= unchecked((byte)~AttrReverse);
                else if (b == 'F') SendRaw(new byte[] { 0x1E, (byte)'o', 0x23, 0x21, 0x03 }); // Model ID (D2 / 6053)
                return;
            }
            // Gracefully consume stray ANSI/VT escape sequences (0x1B ...) from Linux/BSD SSH hosts
            // (Dasher D2 native protocol never uses 0x1B on receive, so this keeps D2 100% authentic
            //  while preventing ANSI color/bracketed-paste/title sequences from spewing garbage)
            if (_dasherState == DasherState.AnsiEsc)
            {
                if (b == '[') { _dasherCsiBuf.Clear(); _dasherState = DasherState.AnsiCsi; }
                else if (b == ']') { _dasherState = DasherState.AnsiOsc; }
                else if (b == '(' || b == ')' || b == '*' || b == '+' || b == '#') { _dasherState = DasherState.AnsiSkipOne; }
                else if (b == 'P' || b == 'X' || b == '^' || b == '_') { _dasherState = DasherState.AnsiStr; }
                else { _dasherState = DasherState.Normal; }
                return;
            }
            if (_dasherState == DasherState.AnsiSkipOne)
            {
                _dasherState = DasherState.Normal;
                return;
            }
            if (_dasherState == DasherState.AnsiCsi)
            {
                if (b >= 0x40 && b <= 0x7E)
                {
                    if (b == 'm')
                    {
                        // Honor basic Dasher-compatible SGR attributes (reset, dim, underline, blink, reverse)
                        int[] p = ParseParams(_dasherCsiBuf.ToString());
                        if (p.Length == 0) _curAttr = 0;
                        else
                        {
                            for (int i = 0; i < p.Length; i++)
                            {
                                int code = p[i];
                                if (code <= 0) _curAttr = 0;
                                else if (code == 2) _curAttr |= AttrDim;
                                else if (code == 4) _curAttr |= AttrUnderline;
                                else if (code == 5 || code == 6) _curAttr |= AttrBlink;
                                else if (code == 7) _curAttr |= AttrReverse;
                                else if (code == 22) _curAttr &= unchecked((byte)~AttrDim);
                                else if (code == 24) _curAttr &= unchecked((byte)~AttrUnderline);
                                else if (code == 25) _curAttr &= unchecked((byte)~AttrBlink);
                                else if (code == 27) _curAttr &= unchecked((byte)~AttrReverse);
                                else if ((code == 38 || code == 48) && i + 1 < p.Length)
                                {
                                    if (p[i + 1] == 5) i += 2;
                                    else if (p[i + 1] == 2) i += 4;
                                }
                            }
                        }
                    }
                    _dasherCsiBuf.Clear();
                    _dasherState = DasherState.Normal;
                }
                else if (b == 0x1B) { _dasherCsiBuf.Clear(); _dasherState = DasherState.AnsiEsc; }
                else if (b == 0x18 || b == 0x1A) { _dasherCsiBuf.Clear(); _dasherState = DasherState.Normal; }
                else if (_dasherCsiBuf.Length < 48) _dasherCsiBuf.Append((char)b);
                return;
            }
            if (_dasherState == DasherState.AnsiOsc)
            {
                if (b == 0x07 || b == 0x9C || b == 0x18 || b == 0x1A) _dasherState = DasherState.Normal;
                else if (b == 0x1B) _dasherState = DasherState.AnsiOscEsc;
                return;
            }
            if (_dasherState == DasherState.AnsiOscEsc)
            {
                _dasherState = (b == '\\' || b == 0x18 || b == 0x1A) ? DasherState.Normal : DasherState.AnsiOsc;
                return;
            }
            if (_dasherState == DasherState.AnsiStr)
            {
                if (b == 0x9C || b == 0x18 || b == 0x1A) _dasherState = DasherState.Normal;
                else if (b == 0x1B) _dasherState = DasherState.AnsiStrEsc;
                return;
            }
            if (_dasherState == DasherState.AnsiStrEsc)
            {
                _dasherState = (b == '\\' || b == 0x18 || b == 0x1A) ? DasherState.Normal : DasherState.AnsiStr;
                return;
            }

            if (b == 0x1B) // ANSI ESC from Linux/BSD host -> consume cleanly
            {
                _dasherState = DasherState.AnsiEsc;
                return;
            }

            switch (b)
            {
                case 0x00: // NUL
                case 0x7F: // DEL ignored on receive
                    return;
                case 0x03: // Blink Enable (global)
                    _dasherBlinkEnabled = true;
                    return;
                case 0x04: // Blink Disable (global)
                    _dasherBlinkEnabled = false;
                    return;
                case 0x05: // Read Cursor Address -> reply US (0x1F), col, row
                    SendRaw(new byte[] { 0x1F, (byte)_curCol, (byte)_curRow });
                    return;
                case 0x07: // Bell
                    return;
                case 0x08: // Cursor Home (0, 0) — on Dasher D2, 0x08 is HOME (0x19 is Cursor Left)
                    _curRow = 0;
                    _curCol = 0;
                    _pendingWrap = false;
                    return;
                case 0x09: // Horizontal Tab (every 8 columns)
                {
                    int next = ((_curCol / 8) + 1) * 8;
                    if (next >= _cols)
                    {
                        _curCol = 0;
                        DasherAdvanceRow();
                    }
                    else
                    {
                        _curCol = next;
                    }
                    _pendingWrap = false;
                    return;
                }
                case 0x0A: // New Line (CR + LF on Dasher D2)
                    _curCol = 0;
                    _pendingWrap = false;
                    DasherAdvanceRow();
                    return;
                case 0x0B: // Erase to End of Line (EOL)
                    ClearCells(_curRow * _cols + _curCol, _cols - _curCol);
                    return;
                case 0x0C: // Erase Page (Clear Screen + Home + Reset Attributes)
                    ClearCells(0, _cells.Length);
                    Array.Clear(_lineAttrs, 0, _lineAttrs.Length);
                    _curRow = 0;
                    _curCol = 0;
                    _pendingWrap = false;
                    _curAttr = 0;
                    return;
                case 0x0D: // Carriage Return
                    _curCol = 0;
                    _pendingWrap = false;
                    return;
                case 0x0E: // Start Blink
                    _curAttr |= AttrBlink;
                    return;
                case 0x0F: // End Blink
                    _curAttr &= unchecked((byte)~AttrBlink);
                    return;
                case 0x10: // Write Cursor Address (followed by raw col, row)
                    _dasherState = DasherState.CupCol;
                    return;
                case 0x12: // Roll Enable (scroll at bottom)
                    _dasherRollEnabled = true;
                    return;
                case 0x13: // Roll Disable (wrap to top row instead of scrolling)
                    _dasherRollEnabled = false;
                    return;
                case 0x14: // Start Underscore (Underline On)
                    _curAttr |= AttrUnderline;
                    return;
                case 0x15: // End Underscore (Underline Off)
                    _curAttr &= unchecked((byte)~AttrUnderline);
                    return;
                case 0x17: // Cursor Up (wraps top -> bottom)
                    _curRow = _curRow == 0 ? (_rows - 1) : (_curRow - 1);
                    _pendingWrap = false;
                    return;
                case 0x18: // Cursor Right (wraps col 79 -> next row col 0)
                    _curCol++;
                    if (_curCol >= _cols)
                    {
                        _curCol = 0;
                        DasherAdvanceRow();
                    }
                    _pendingWrap = false;
                    return;
                case 0x19: // Cursor Left (wraps col 0 -> prev row col 79)
                    _curCol--;
                    if (_curCol < 0)
                    {
                        _curCol = _cols - 1;
                        _curRow = _curRow == 0 ? (_rows - 1) : (_curRow - 1);
                    }
                    _pendingWrap = false;
                    return;
                case 0x1A: // Cursor Down (wraps bottom -> top)
                    _curRow = (_curRow + 1 >= _rows) ? 0 : (_curRow + 1);
                    _pendingWrap = false;
                    return;
                case 0x1C: // Start Dim (Reduced Intensity)
                    _curAttr |= AttrDim;
                    return;
                case 0x1D: // End Dim (Normal Intensity)
                    _curAttr &= unchecked((byte)~AttrDim);
                    return;
                case 0x1E: // Extended command prefix
                    _dasherState = DasherState.Ext1E;
                    return;
            }

            if (b < 0x20) return;
            PutDasherChar((char)b);
        }

        private void PutDasherChar(char ch)
        {
            byte attr = _curAttr;
            if (!_dasherBlinkEnabled)
                attr &= unchecked((byte)~AttrBlink);

            _cells[_curRow * _cols + _curCol] = new VtCell
            {
                Char = ch,
                FgColor = 0,
                BgColor = 0,
                Attr = attr
            };

            _curCol++;
            if (_curCol >= _cols)
            {
                _curCol = 0;
                DasherAdvanceRow();
            }
        }

        private static char MapDasherUtf8(byte[] buf, int len)
        {
            string s;
            try { s = Encoding.UTF8.GetString(buf, 0, len); }
            catch { return ' '; }
            if (string.IsNullOrEmpty(s)) return ' ';
            char ch = s[0];
            if (ch >= 0x20 && ch <= 0x7E) return ch;
            return ch switch
            {
                '\u00A0' => ' ',
                '\u2500' or '\u2501' or '\u2550' or '\u2013' or '\u2014' => '-',
                '\u2502' or '\u2503' or '\u2551' => '|',
                '\u250C' or '\u2510' or '\u2514' or '\u2518' or '\u251C' or '\u2524' or '\u252C' or '\u2534' or '\u253C' or
                '\u2552' or '\u2553' or '\u2554' or '\u2555' or '\u2556' or '\u2557' or '\u2558' or '\u2559' or '\u255A' or
                '\u255B' or '\u255C' or '\u255D' or '\u255E' or '\u255F' or '\u2560' or '\u2561' or '\u2562' or '\u2563' or
                '\u2564' or '\u2565' or '\u2566' or '\u2567' or '\u2568' or '\u2569' or '\u256A' or '\u256B' or '\u256C' => '+',
                '\u2022' or '\u25CF' or '\u25AA' or '\u25B8' or '\u25BA' or '\u2713' or '\u2714' => '*',
                '\u2018' or '\u2019' => '\'',
                '\u201C' or '\u201D' => '"',
                '\u00B0' => 'o',
                '\u00B7' => '.',
                _ => ' '
            };
        }

        private void DasherAdvanceRow()
        {
            if (_curRow + 1 >= _rows)
            {
                if (_dasherRollEnabled)
                    ScrollUp(0, _rows - 1, 1);
                else
                    _curRow = 0;
            }
            else
            {
                _curRow++;
            }
        }

        private void ProcessByte(byte b)
        {
            // String states (OSC / DCS / SOS / PM / APC) consume until ST (ESC \ or 0x9C) or CAN/SUB
            if (_pState == ParseState.Osc)
            {
                if (b == 0x07 || b == 0x9C || b == 0x18 || b == 0x1A) _pState = ParseState.Normal;
                else if (b == 0x1B) _pState = ParseState.OscEsc;
                return;
            }
            if (_pState == ParseState.OscEsc)
            {
                _pState = (b == '\\' || b == 0x18 || b == 0x1A) ? ParseState.Normal : ParseState.Osc;
                return;
            }
            if (_pState == ParseState.Dcs)
            {
                if (b == 0x9C || b == 0x18 || b == 0x1A) _pState = ParseState.Normal;
                else if (b == 0x1B) _pState = ParseState.DcsEsc;
                return;
            }
            if (_pState == ParseState.DcsEsc)
            {
                _pState = (b == '\\' || b == 0x18 || b == 0x1A) ? ParseState.Normal : ParseState.Dcs;
                return;
            }
            if (_pState == ParseState.StringIgnore)
            {
                if (b == 0x9C || b == 0x18 || b == 0x1A) _pState = ParseState.Normal;
                else if (b == 0x1B) _pState = ParseState.StringIgnoreEsc;
                return;
            }
            if (_pState == ParseState.StringIgnoreEsc)
            {
                _pState = (b == '\\' || b == 0x18 || b == 0x1A) ? ParseState.Normal : ParseState.StringIgnore;
                return;
            }

            // Anywhere rules per DEC VT100/VT220/VT500 state machine:
            // CAN (0x18) and SUB (0x1A) abort any active escape/CSI sequence immediately.
            if (b == 0x18 || b == 0x1A)
            {
                _pState = ParseState.Normal;
                _escInter.Clear();
                _csiBuf.Clear();
                _csiInter.Clear();
                _csiPrefix = '\0';
                return;
            }

            // ESC (0x1B) always begins a fresh escape sequence (even mid-CSI).
            if (b == 0x1B)
            {
                _escInter.Clear();
                _pState = _vt52Mode ? ParseState.Vt52Esc : ParseState.Esc;
                return;
            }

            // VT52 sub-mode states
            if (_pState == ParseState.Vt52Esc)
            {
                HandleVt52Esc((char)b);
                return;
            }
            if (_pState == ParseState.Vt52CupRow)
            {
                _vt52PendingRow = b - 32;
                _pState = ParseState.Vt52CupCol;
                return;
            }
            if (_pState == ParseState.Vt52CupCol)
            {
                int col = b - 32;
                if (_vt52PendingRow >= 0 && _vt52PendingRow < _rows)
                    _curRow = _vt52PendingRow;
                if (col >= 0 && col < EffectiveColsForRow(_curRow))
                    _curCol = col;
                _pendingWrap = false;
                _pState = ParseState.Normal;
                return;
            }

            // C0 control characters execute immediately EVEN inside ESC / CSI per DEC VT spec!
            if (b < 0x20)
            {
                ExecuteC0(b);
                return;
            }

            // DEL (0x7F) is always ignored on receive in VT100/VT220
            if (b == 0x7F) return;

            // 8-bit C1 control characters (0x80..0x9F) in ANSI / VT220 mode
            if (!_vt52Mode && b >= 0x80 && b <= 0x9F)
            {
                ExecuteC1(b);
                return;
            }

            // Active ESC / CSI states
            if (_pState == ParseState.Esc)
            {
                if (b >= 0x20 && b <= 0x2F)
                {
                    _escInter.Append((char)b);
                    _pState = ParseState.EscIntermediate;
                    return;
                }
                HandleEscFinal((char)b);
                return;
            }

            if (_pState == ParseState.EscIntermediate)
            {
                if (b >= 0x20 && b <= 0x2F)
                {
                    if (_escInter.Length < 4) _escInter.Append((char)b);
                    return;
                }
                HandleEscIntermediateFinal(_escInter.ToString(), (char)b);
                _escInter.Clear();
                _pState = ParseState.Normal;
                return;
            }

            if (_pState == ParseState.Csi)
            {
                if (b >= 0x40 && b <= 0x7E)
                {
                    HandleCsi(_csiPrefix, _csiBuf.ToString(), _csiInter.ToString(), (char)b);
                    _pState = ParseState.Normal;
                }
                else if (b >= 0x3C && b <= 0x3F) // Private/secondary prefix: '<', '=', '>', '?'
                {
                    if (_csiBuf.Length == 0 && _csiInter.Length == 0 && _csiPrefix == '\0')
                        _csiPrefix = (char)b;
                }
                else if (b >= 0x30 && b <= 0x3B) // Parameter bytes: '0'..'9', ':', ';'
                {
                    if (_csiBuf.Length < 64) _csiBuf.Append((char)b);
                }
                else if (b >= 0x20 && b <= 0x2F) // Intermediate bytes: ' ', '!', '"', '$', '\'', '*'
                {
                    if (_csiInter.Length < 4) _csiInter.Append((char)b);
                }
                return;
            }

            // Normal graphic character (GL 0x20..0x7E or GR 0xA0..0xFF)
            WriteGraphicByte(b);
        }

        private void ExecuteC0(byte b)
        {
            switch (b)
            {
                case 0x05: // ENQ — Answerback / INQ
                    SendAnswerback();
                    break;
                case 0x07: // BEL
                    break;
                case 0x08: // BS
                    if (_curCol > 0) _curCol--;
                    _pendingWrap = false;
                    break;
                case 0x09: // HT
                {
                    _pendingWrap = false;
                    int maxCol = EffectiveColsForRow(_curRow) - 1;
                    int next = _curCol + 1;
                    while (next < maxCol && (_tabStops == null || next >= _tabStops.Length || !_tabStops[next]))
                        next++;
                    _curCol = Math.Min(maxCol, next);
                    break;
                }
                case 0x0A: // LF
                case 0x0B: // VT
                case 0x0C: // FF
                    if (_newLineMode) _curCol = 0;
                    LineFeed();
                    break;
                case 0x0D: // CR
                    _curCol = 0;
                    _pendingWrap = false;
                    break;
                case 0x0E: // SO — Shift Out (GL = G1)
                    _glIndex = 1;
                    break;
                case 0x0F: // SI — Shift In (GL = G0)
                    _glIndex = 0;
                    break;
                // XON (0x11), XOFF (0x13), NUL (0x00), etc. ignored cleanly
            }
        }

        private void ExecuteC1(byte b)
        {
            switch (b)
            {
                case 0x84: // IND
                    LineFeed();
                    break;
                case 0x85: // NEL
                    _curCol = 0;
                    _pendingWrap = false;
                    LineFeed();
                    break;
                case 0x88: // HTS
                    if (_tabStops != null && _curCol >= 0 && _curCol < _tabStops.Length)
                        _tabStops[_curCol] = true;
                    break;
                case 0x8D: // RI
                    ReverseIndex();
                    break;
                case 0x8E: // SS2
                    _singleShift = 2;
                    break;
                case 0x8F: // SS3
                    _singleShift = 3;
                    break;
                case 0x90: // DCS
                    _pState = ParseState.Dcs;
                    break;
                case 0x98: // SOS
                case 0x9E: // PM
                case 0x9F: // APC
                    _pState = ParseState.StringIgnore;
                    break;
                case 0x9B: // CSI
                    EnterCsi();
                    break;
                case 0x9C: // ST
                    _pState = ParseState.Normal;
                    break;
                case 0x9D: // OSC
                    _pState = ParseState.Osc;
                    break;
            }
        }

        private void EnterCsi()
        {
            _csiBuf.Clear();
            _csiInter.Clear();
            _csiPrefix = '\0';
            _pState = ParseState.Csi;
        }

        private void HandleEscFinal(char ch)
        {
            switch (ch)
            {
                case '[': // CSI
                    EnterCsi();
                    return;
                case ']': // OSC
                    _pState = ParseState.Osc;
                    return;
                case 'P': // DCS
                    _pState = ParseState.Dcs;
                    return;
                case 'X': // SOS
                case '^': // PM
                case '_': // APC
                    _pState = ParseState.StringIgnore;
                    return;
                case 'D': // IND
                    LineFeed();
                    break;
                case 'E': // NEL
                    _curCol = 0;
                    _pendingWrap = false;
                    LineFeed();
                    break;
                case 'H': // HTS
                    if (_tabStops != null && _curCol >= 0 && _curCol < _tabStops.Length)
                        _tabStops[_curCol] = true;
                    break;
                case 'M': // RI
                    ReverseIndex();
                    break;
                case 'N': // SS2
                    _singleShift = 2;
                    break;
                case 'O': // SS3
                    _singleShift = 3;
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
                case 'Z': // DECID (legacy VT100/VT220 identify)
                    SendPrimaryDa();
                    break;
                case 'c': // RIS (Hard Reset)
                    ResetTerminal(_cols, _rows);
                    break;
                case 'n': // LS2 (GL = G2)
                    _glIndex = 2;
                    break;
                case 'o': // LS3 (GL = G3)
                    _glIndex = 3;
                    break;
                case '~': // LS1R (GR = G1)
                    _grIndex = 1;
                    break;
                case '}': // LS2R (GR = G2)
                    _grIndex = 2;
                    break;
                case '|': // LS3R (GR = G3)
                    _grIndex = 3;
                    break;
                case '\\': // ST
                    break;
            }
            _pState = ParseState.Normal;
        }

        private void HandleEscIntermediateFinal(string inter, char ch)
        {
            if (inter == " ")
            {
                if (ch == 'F') _send8BitC1 = false;      // S7C1T — 7-bit C1 transmission
                else if (ch == 'G') _send8BitC1 = true;  // S8C1T — 8-bit C1 transmission
                return;
            }

            if (inter == "#")
            {
                switch (ch)
                {
                    case '3': // DECDHL — Double-Height Top Half
                        _lineAttrs[_curRow] = LineAttrDoubleTop;
                        ClampCursorToRowWidth();
                        break;
                    case '4': // DECDHL — Double-Height Bottom Half
                        _lineAttrs[_curRow] = LineAttrDoubleBottom;
                        ClampCursorToRowWidth();
                        break;
                    case '5': // DECSWL — Single-Width Single-Height
                        _lineAttrs[_curRow] = LineAttrNormal;
                        break;
                    case '6': // DECDWL — Double-Width Single-Height
                        _lineAttrs[_curRow] = LineAttrDoubleWidth;
                        ClampCursorToRowWidth();
                        break;
                    case '8': // DECALN — Screen Alignment Pattern ('E')
                        Array.Clear(_lineAttrs, 0, _lineAttrs.Length);
                        for (int i = 0; i < _cells.Length; i++)
                            _cells[i] = new VtCell { Char = 'E', FgColor = 0, BgColor = 0, Attr = 0 };
                        _scrollTop = 0;
                        _scrollBottom = _rows - 1;
                        _originMode = false;
                        _curRow = 0;
                        _curCol = 0;
                        _pendingWrap = false;
                        break;
                }
                return;
            }

            // Character set designation: ESC ( / ) / * / + <designator>
            if (inter.Length >= 1 && (inter[0] == '(' || inter[0] == ')' || inter[0] == '*' || inter[0] == '+'))
            {
                int slot = inter[0] switch
                {
                    '(' => 0,
                    ')' => 1,
                    '*' => 2,
                    '+' => 3,
                    _ => 0
                };
                if (inter.Length == 2 && inter[1] == '%')
                {
                    // ESC ( % 5 = DEC Supplemental
                    _gSets[slot] = ch == '5' ? Charset.DecSupplemental : Charset.UsAscii;
                }
                else
                {
                    _gSets[slot] = ch switch
                    {
                        '0' => Charset.DecSpecialGraphics,
                        '2' => Charset.DecSpecialGraphics,
                        'A' => Charset.Uk,
                        '<' => Charset.DecSupplemental,
                        _   => Charset.UsAscii
                    };
                }
            }
        }

        private void HandleVt52Esc(char ch)
        {
            switch (ch)
            {
                case 'A': // Cursor Up
                    if (_curRow > 0) _curRow--;
                    _pendingWrap = false;
                    break;
                case 'B': // Cursor Down
                    if (_curRow < _rows - 1) _curRow++;
                    _pendingWrap = false;
                    break;
                case 'C': // Cursor Right
                    if (_curCol < EffectiveColsForRow(_curRow) - 1) _curCol++;
                    _pendingWrap = false;
                    break;
                case 'D': // Cursor Left
                    if (_curCol > 0) _curCol--;
                    _pendingWrap = false;
                    break;
                case 'F': // Enter VT52 Graphics mode
                    _vt52Graphics = true;
                    break;
                case 'G': // Exit VT52 Graphics mode
                    _vt52Graphics = false;
                    break;
                case 'H': // Cursor Home
                    _curRow = 0;
                    _curCol = 0;
                    _pendingWrap = false;
                    break;
                case 'I': // Reverse Line Feed
                    ReverseIndex();
                    break;
                case 'J': // Erase to End of Screen
                {
                    int curIdx = _curRow * _cols + _curCol;
                    ClearCells(curIdx, _cells.Length - curIdx);
                    for (int r = _curRow + 1; r < _rows; r++) _lineAttrs[r] = LineAttrNormal;
                    break;
                }
                case 'K': // Erase to End of Line
                    ClearCells(_curRow * _cols + _curCol, _cols - _curCol);
                    break;
                case 'Y': // Direct Cursor Address (ESC Y <row+32> <col+32>)
                    _pState = ParseState.Vt52CupRow;
                    return;
                case 'Z': // Identify (VT100/VT220 in VT52 mode -> ESC / Z)
                    SendRaw(Encoding.ASCII.GetBytes("\x1b/Z"));
                    break;
                case '=': // Enter Alternate Keypad Mode
                    _appKeypad = true;
                    break;
                case '>': // Exit Alternate Keypad Mode
                    _appKeypad = false;
                    break;
                case '<': // Exit VT52 Mode -> Enter ANSI Mode
                    _vt52Mode = false;
                    _vt52Graphics = false;
                    break;
            }
            _pState = ParseState.Normal;
        }

        private void WriteGraphicByte(byte b)
        {
            char drawCh;
            if (_vt52Mode)
            {
                char raw = (char)(b & 0x7F);
                drawCh = (_vt52Graphics && raw >= 0x5E && raw <= 0x7E) ? MapVt52Graphics(raw) : raw;
            }
            else if (b >= 0xA0)
            {
                int setIdx = _singleShift >= 0 ? _singleShift : _grIndex;
                _singleShift = -1;
                drawCh = MapCharsetChar((char)(b & 0x7F), _gSets[setIdx], isGr: true);
            }
            else
            {
                int setIdx = _singleShift >= 0 ? _singleShift : _glIndex;
                _singleShift = -1;
                drawCh = MapCharsetChar((char)b, _gSets[setIdx], isGr: false);
            }

            _lastGraphicChar = drawCh;
            PutChar(drawCh);
        }

        private void PutChar(char drawCh)
        {
            int maxCol = EffectiveColsForRow(_curRow) - 1;
            if (_pendingWrap)
            {
                if (_autoWrap)
                {
                    _curCol = 0;
                    LineFeed();
                    maxCol = EffectiveColsForRow(_curRow) - 1;
                }
                _pendingWrap = false;
            }

            if (_curCol > maxCol) _curCol = maxCol;

            if (_insertMode)
            {
                int rowStart = _curRow * _cols;
                for (int c = maxCol; c > _curCol; c--)
                    _cells[rowStart + c] = _cells[rowStart + c - 1];
            }

            byte cellAttr = _curAttr;
            if (_protectedWrite) cellAttr |= AttrProtected;

            _cells[_curRow * _cols + _curCol] = new VtCell
            {
                Char = drawCh,
                FgColor = _curFg,
                BgColor = _curBg,
                Attr = cellAttr
            };

            if (_curCol >= maxCol)
                _pendingWrap = true;
            else
                _curCol++;
        }

        private int EffectiveColsForRow(int row)
        {
            if (row >= 0 && row < _lineAttrs.Length && _lineAttrs[row] != LineAttrNormal)
                return Math.Max(1, _cols / 2);
            return _cols;
        }

        private void ClampCursorToRowWidth()
        {
            int maxCol = EffectiveColsForRow(_curRow) - 1;
            if (_curCol > maxCol) _curCol = maxCol;
            _pendingWrap = false;
        }

        private void SaveCursorState()
        {
            _savedRow = _curRow; _savedCol = _curCol;
            _savedFg = _curFg; _savedBg = _curBg; _savedAttr = _curAttr;
            _savedOrigin = _originMode; _savedAutoWrap = _autoWrap; _savedProtected = _protectedWrite;
            Array.Copy(_gSets, _savedGSets, 4);
            _savedGlIndex = _glIndex; _savedGrIndex = _grIndex;
        }

        private void RestoreCursorState()
        {
            _curRow = Math.Clamp(_savedRow, 0, _rows - 1);
            _curCol = Math.Clamp(_savedCol, 0, EffectiveColsForRow(_curRow) - 1);
            _curFg = _savedFg; _curBg = _savedBg; _curAttr = _savedAttr;
            _originMode = _savedOrigin; _autoWrap = _savedAutoWrap; _protectedWrite = _savedProtected;
            Array.Copy(_savedGSets, _gSets, 4);
            _glIndex = _savedGlIndex; _grIndex = _savedGrIndex;
            _singleShift = -1;
            _pendingWrap = false;
        }

        private void SetAlternateScreen(bool enable, bool saveCursor)
        {
            if (enable)
            {
                if (saveCursor) SaveCursorState();
                if (!_usingAltScreen)
                {
                    _mainScreenBackup = (VtCell[])_cells.Clone();
                    _mainLineAttrsBackup = (byte[])_lineAttrs.Clone();
                    _mainSavedRow = _curRow;
                    _mainSavedCol = _curCol;
                    _usingAltScreen = true;
                }
                ClearCells(0, _cells.Length);
                Array.Clear(_lineAttrs, 0, _lineAttrs.Length);
                _curRow = 0;
                _curCol = 0;
                _pendingWrap = false;
            }
            else
            {
                if (_usingAltScreen && _mainScreenBackup != null)
                {
                    if (_mainScreenBackup.Length == _cells.Length)
                        Array.Copy(_mainScreenBackup, _cells, _cells.Length);
                    if (_mainLineAttrsBackup != null && _mainLineAttrsBackup.Length == _lineAttrs.Length)
                        Array.Copy(_mainLineAttrsBackup, _lineAttrs, _lineAttrs.Length);
                    _curRow = Math.Clamp(_mainSavedRow, 0, _rows - 1);
                    _curCol = Math.Clamp(_mainSavedCol, 0, EffectiveColsForRow(_curRow) - 1);
                    _usingAltScreen = false;
                    _mainScreenBackup = null;
                    _mainLineAttrsBackup = null;
                }
                if (saveCursor) RestoreCursorState();
                _pendingWrap = false;
            }
        }

        private void HandleCsi(char prefix, string rawParams, string inter, char cmd)
        {
            int[] p = ParseParams(rawParams);
            int P(int idx, int def) => (idx < p.Length && p[idx] > 0) ? p[idx] : def;
            int P0(int idx, int def) => (idx < p.Length && p[idx] >= 0) ? p[idx] : def;

            // CSI with intermediate bytes ('!', '"', etc.)
            if (!string.IsNullOrEmpty(inter))
            {
                if (inter == "!" && cmd == 'p') // DECSTR — Soft Terminal Reset
                {
                    SoftReset();
                }
                else if (inter == "\"" && cmd == 'p') // DECSCL — Select Conformance Level
                {
                    int level = P(0, 62);
                    int c1Mode = p.Length > 1 ? p[1] : 0;
                    SoftReset();
                    if (level <= 61)
                        _send8BitC1 = false; // VT100 7-bit mode
                    else
                        _send8BitC1 = (c1Mode != 1); // 1 = 7-bit C1, 0 or 2 = 8-bit C1
                }
                else if (inter == "\"" && cmd == 'q') // DECSCA — Select Character Protection Attribute
                {
                    int mode = P0(0, 0);
                    _protectedWrite = (mode == 1);
                }
                return;
            }

            // Secondary DA (CSI > c)
            if (prefix == '>')
            {
                if (cmd == 'c')
                {
                    bool isVt100 = string.Equals(TerminalType, "VT100", StringComparison.OrdinalIgnoreCase);
                    SendCsiReply(isVt100 ? ">0;10;0c" : ">1;10;0c");
                }
                return;
            }

            // DEC Private CSI (CSI ? ...)
            if (prefix == '?')
            {
                if (cmd == 'n') // DECDSR (?6n, ?15n, ?25n, ?26n)
                {
                    int q = P0(0, 0);
                    switch (q)
                    {
                        case 6: // DECXCPR
                        {
                            int rptRow = _originMode ? (_curRow - _scrollTop + 1) : (_curRow + 1);
                            SendCsiReply($"?{rptRow};{_curCol + 1}R");
                            break;
                        }
                        case 15: // Printer Status -> No printer
                            SendCsiReply("?13n");
                            break;
                        case 25: // UDK Status -> Unlocked
                            SendCsiReply("?20n");
                            break;
                        case 26: // Keyboard Dialect -> North American
                            SendCsiReply("?27;1n");
                            break;
                    }
                    return;
                }

                if (cmd == 'J') // DECSED — Selective Erase in Display
                {
                    int m = P0(0, 0);
                    int curIdx = _curRow * _cols + _curCol;
                    if (m == 0) ClearCellsSelective(curIdx, _cells.Length - curIdx);
                    else if (m == 1) ClearCellsSelective(0, curIdx + 1);
                    else if (m == 2) ClearCellsSelective(0, _cells.Length);
                    return;
                }

                if (cmd == 'K') // DECSEL — Selective Erase in Line
                {
                    int m = P0(0, 0);
                    int rowStart = _curRow * _cols;
                    if (m == 0) ClearCellsSelective(rowStart + _curCol, _cols - _curCol);
                    else if (m == 1) ClearCellsSelective(rowStart, _curCol + 1);
                    else if (m == 2) ClearCellsSelective(rowStart, _cols);
                    return;
                }

                if (cmd == 'h' || cmd == 'l')
                {
                    bool set = cmd == 'h';
                    foreach (int mode in p)
                    {
                        switch (mode)
                        {
                            case 1: _appCursorKeys = set; break; // DECCKM
                            case 2: // DECANM — Reset enters VT52 mode
                                if (!set) { _vt52Mode = true; _vt52Graphics = false; }
                                break;
                            case 3: // DECCOLM — 132 / 80 column switch
                                ApplyDeccolm(set ? 132 : 80);
                                break;
                            case 5: _reverseScreen = set; break; // DECSCNM
                            case 6: // DECOM — Origin Mode
                                _originMode = set;
                                _curRow = _originMode ? _scrollTop : 0;
                                _curCol = 0;
                                _pendingWrap = false;
                                break;
                            case 7: _autoWrap = set; break; // DECAWM
                            case 25: _cursorVisible = set; break; // DECTCEM
                            case 47:
                            case 1047:
                                SetAlternateScreen(set, saveCursor: false);
                                break;
                            case 1049:
                                SetAlternateScreen(set, saveCursor: true);
                                break;
                            // Modes 4 (DECSCLM), 8 (DECARM), 12, 42 (DECNRCM), etc. accepted cleanly
                        }
                    }
                }
                return;
            }

            if (prefix != '\0') return;

            switch (cmd)
            {
                case 'A': // CUU — clamp at scrollTop only if starting inside/below scrollTop
                {
                    int limit = _curRow >= _scrollTop ? _scrollTop : 0;
                    _curRow = Math.Max(limit, _curRow - P(0, 1));
                    ClampCursorToRowWidth();
                    break;
                }
                case 'B': // CUD — clamp at scrollBottom only if starting inside/above scrollBottom
                case 'e': // VPR
                {
                    int limit = _curRow <= _scrollBottom ? _scrollBottom : _rows - 1;
                    _curRow = Math.Min(limit, _curRow + P(0, 1));
                    ClampCursorToRowWidth();
                    break;
                }
                case 'C': // CUF
                case 'a': // HPR
                    _curCol = Math.Min(EffectiveColsForRow(_curRow) - 1, _curCol + P(0, 1));
                    _pendingWrap = false;
                    break;
                case 'D': // CUB
                    _curCol = Math.Max(0, _curCol - P(0, 1));
                    _pendingWrap = false;
                    break;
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
                case '`': // HPA
                    _curCol = Math.Clamp(P(0, 1) - 1, 0, EffectiveColsForRow(_curRow) - 1);
                    _pendingWrap = false;
                    break;
                case 'd': // VPA — Vertical Position Absolute
                {
                    int r = P(0, 1) - 1;
                    if (_originMode)
                        _curRow = Math.Clamp(_scrollTop + r, _scrollTop, _scrollBottom);
                    else
                        _curRow = Math.Clamp(r, 0, _rows - 1);
                    ClampCursorToRowWidth();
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
                    _curCol = Math.Clamp(c, 0, EffectiveColsForRow(_curRow) - 1);
                    _pendingWrap = false;
                    break;
                }
                case 'I': // CHT — Cursor Horizontal Tabulation forward
                {
                    int n = P(0, 1);
                    int maxCol = EffectiveColsForRow(_curRow) - 1;
                    for (int k = 0; k < n && _curCol < maxCol; k++)
                    {
                        int next = _curCol + 1;
                        while (next < maxCol && (_tabStops == null || next >= _tabStops.Length || !_tabStops[next]))
                            next++;
                        _curCol = Math.Min(maxCol, next);
                    }
                    _pendingWrap = false;
                    break;
                }
                case 'Z': // CBT — Cursor Backward Tabulation
                {
                    int n = P(0, 1);
                    for (int k = 0; k < n && _curCol > 0; k++)
                    {
                        int prev = _curCol - 1;
                        while (prev > 0 && (_tabStops == null || prev >= _tabStops.Length || !_tabStops[prev]))
                            prev--;
                        _curCol = Math.Max(0, prev);
                    }
                    _pendingWrap = false;
                    break;
                }
                case 'b': // REP — Repeat Preceding Graphic Character
                {
                    int n = Math.Clamp(P(0, 1), 1, _cols * _rows);
                    for (int k = 0; k < n; k++) PutChar(_lastGraphicChar);
                    break;
                }
                case 'J': // Erase Display (ED)
                {
                    int m = P0(0, 0);
                    int curIdx = _curRow * _cols + _curCol;
                    if (m == 0)
                    {
                        ClearCells(curIdx, _cells.Length - curIdx);
                        for (int r = _curRow + 1; r < _rows; r++) _lineAttrs[r] = LineAttrNormal;
                    }
                    else if (m == 1)
                    {
                        ClearCells(0, curIdx + 1);
                        for (int r = 0; r < _curRow; r++) _lineAttrs[r] = LineAttrNormal;
                    }
                    else if (m == 2 || m == 3)
                    {
                        ClearCells(0, _cells.Length);
                        Array.Clear(_lineAttrs, 0, _lineAttrs.Length);
                    }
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
                    int maxCol = EffectiveColsForRow(_curRow);
                    int rowStart = _curRow * _cols;
                    for (int c = _curCol; c < maxCol; c++)
                        _cells[rowStart + c] = (c + n < maxCol) ? _cells[rowStart + c + n] : BlankCell();
                    break;
                }
                case '@': // ICH — Insert Chars
                {
                    int n = P(0, 1);
                    int maxCol = EffectiveColsForRow(_curRow);
                    int rowStart = _curRow * _cols;
                    for (int c = maxCol - 1; c >= _curCol; c--)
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
                    int bot = Math.Clamp(P(1, _rows) - 1, 0, _rows - 1);
                    if (top < bot) // Per DEC VT100/VT220 spec, top must be strictly less than bottom
                    {
                        _scrollTop = top;
                        _scrollBottom = bot;
                        _curRow = _originMode ? _scrollTop : 0;
                        _curCol = 0;
                        _pendingWrap = false;
                    }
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
                    if (P0(0, 0) == 0) SendPrimaryDa();
                    break;
                case 'n': // DSR / CPR (Device Status Report)
                {
                    int m = P0(0, 0);
                    if (m == 5) SendCsiReply("0n");
                    else if (m == 6)
                    {
                        int rptRow = _originMode ? (_curRow - _scrollTop + 1) : (_curRow + 1);
                        SendCsiReply($"{rptRow};{_curCol + 1}R");
                    }
                    break;
                }
                case 'x': // DECREQTPARM (VT100 Terminal Parameters Request)
                {
                    int sol = P0(0, 0);
                    if (sol == 0 || sol == 1)
                        SendCsiReply($"{sol + 2};1;1;112;112;1;0x");
                    break;
                }
            }
        }

        private void ApplySgr(int[] p)
        {
            if (p.Length == 0) { _curFg = 0; _curBg = 0; _curAttr = 0; return; }
            for (int i = 0; i < p.Length; i++)
            {
                int code = p[i];
                if (code <= 0) { _curFg = 0; _curBg = 0; _curAttr = 0; }
                else if (code == 1) _curAttr |= AttrBold;
                else if (code == 2) _curAttr |= AttrDim;
                else if (code == 4) _curAttr |= AttrUnderline;
                else if (code == 5 || code == 6) _curAttr |= AttrBlink;
                else if (code == 7) _curAttr |= AttrReverse;
                else if (code == 8) _curAttr |= AttrHidden;
                else if (code == 22) _curAttr &= unchecked((byte)~(AttrBold | AttrDim));
                else if (code == 24) _curAttr &= unchecked((byte)~AttrUnderline);
                else if (code == 25) _curAttr &= unchecked((byte)~AttrBlink);
                else if (code == 27) _curAttr &= unchecked((byte)~AttrReverse);
                else if (code == 28) _curAttr &= unchecked((byte)~AttrHidden);
                else if (code >= 30 && code <= 37) _curFg = (byte)(code - 30 + 1);
                else if (code == 38 && i + 1 < p.Length)
                {
                    // Skip extended 256-color (38;5;n) or RGB (38;2;r;g;b) cleanly without triggering Blink/Dim
                    if (p[i + 1] == 5) i += 2;
                    else if (p[i + 1] == 2) i += 4;
                }
                else if (code == 39) _curFg = 0;
                else if (code >= 40 && code <= 47) _curBg = (byte)(code - 40 + 1);
                else if (code == 48 && i + 1 < p.Length)
                {
                    if (p[i + 1] == 5) i += 2;
                    else if (p[i + 1] == 2) i += 4;
                }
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
            {
                Array.Copy(_cells, (r + count) * _cols, _cells, r * _cols, _cols);
                _lineAttrs[r] = _lineAttrs[r + count];
            }
            ClearCells((bot - count + 1) * _cols, count * _cols);
            for (int r = bot - count + 1; r <= bot; r++)
                _lineAttrs[r] = LineAttrNormal;
        }

        private void ScrollDown(int top, int bot, int count)
        {
            count = Math.Clamp(count, 1, bot - top + 1);
            for (int r = bot; r >= top + count; r--)
            {
                Array.Copy(_cells, (r - count) * _cols, _cells, r * _cols, _cols);
                _lineAttrs[r] = _lineAttrs[r - count];
            }
            ClearCells(top * _cols, count * _cols);
            for (int r = top; r < top + count; r++)
                _lineAttrs[r] = LineAttrNormal;
        }

        private VtCell BlankCell() => new VtCell { Char = ' ', FgColor = _curFg, BgColor = _curBg, Attr = 0 };

        private void ClearCells(int start, int count)
        {
            int end = Math.Min(_cells.Length, start + count);
            for (int i = Math.Max(0, start); i < end; i++)
                _cells[i] = new VtCell { Char = ' ', FgColor = 0, BgColor = 0, Attr = 0 };
        }

        private void ClearCellsSelective(int start, int count)
        {
            int end = Math.Min(_cells.Length, start + count);
            for (int i = Math.Max(0, start); i < end; i++)
            {
                if ((_cells[i].Attr & AttrProtected) == 0)
                    _cells[i] = new VtCell { Char = ' ', FgColor = 0, BgColor = 0, Attr = 0 };
            }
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

        private static char MapCharsetChar(char ch, Charset cs, bool isGr)
        {
            switch (cs)
            {
                case Charset.DecSpecialGraphics:
                    return MapDecSpecialGraphics(ch);
                case Charset.Uk:
                    return ch == '#' ? '\u00A3' : ch;
                case Charset.DecSupplemental:
                    if (isGr || ch >= 0x20)
                        return MapDecSupplemental((byte)((ch & 0x7F) | 0x80));
                    return ch;
                default:
                    return ch;
            }
        }

        private static char MapDecSpecialGraphics(char ch) => ch switch
        {
            '_' => ' ',
            '`' => '\u25C6', // diamond
            'a' => '\u2592', // checkerboard
            'b' => '\u2409', // HT
            'c' => '\u240C', // FF
            'd' => '\u240D', // CR
            'e' => '\u240A', // LF
            'f' => '\u00B0', // degree
            'g' => '\u00B1', // plus/minus
            'h' => '\u2424', // NL
            'i' => '\u240B', // VT
            'j' => '\u2518', // lower-right corner
            'k' => '\u2510', // upper-right corner
            'l' => '\u250C', // upper-left corner
            'm' => '\u2514', // lower-left corner
            'n' => '\u253C', // crossing lines
            'o' => '\u23BA', // scan line 1
            'p' => '\u23BB', // scan line 3
            'q' => '\u2500', // horizontal line (scan line 5)
            'r' => '\u23BC', // scan line 7
            's' => '\u23BD', // scan line 9
            't' => '\u251C', // left tee
            'u' => '\u2524', // right tee
            'v' => '\u2534', // bottom tee
            'w' => '\u252C', // top tee
            'x' => '\u2502', // vertical line
            'y' => '\u2264', // <=
            'z' => '\u2265', // >=
            '{' => '\u03C0', // pi
            '|' => '\u2260', // !=
            '}' => '\u00A3', // UK pound
            '~' => '\u00B7', // centered dot
            _ => ch
        };

        private static char MapVt52Graphics(char ch) => ch switch
        {
            '_' => ' ',
            'a' => '\u2588',
            'f' => '\u00B0',
            'g' => '\u00B1',
            'h' => '\u2192',
            'k' => '\u2193',
            'l' => '\u2500',
            'm' => '\u2500',
            'n' => '\u2500',
            'o' => '\u23BA',
            'p' => '\u23BB',
            'q' => '\u2500',
            'r' => '\u23BC',
            's' => '\u23BD',
            _ => ch
        };

        private static char MapDecSupplemental(byte b) => b switch
        {
            0xA8 => '\u00A4',
            0xD7 => '\u0152',
            0xDD => '\u0178',
            0xF7 => '\u0153',
            0xFD => '\u00FF',
            _ => (char)b
        };

        public void Dispose() => Disconnect();
    }
}
