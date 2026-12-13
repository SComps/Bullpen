// Ported from j3270 / lib3270j (haus.nightmare.lib3270j.telnet.TelnetConnection & TelnetFSM)
// Original work released into the public domain under the Unlicense (see LICENSE).

using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace j3270
{
    /// <summary>
    /// Native .NET TN3270 / TN3270E client session ported from j3270 / lib3270j.
    /// Connects to Hercules' IP and configured 3270 port, negotiates IBM-3279-2-E,
    /// and drives ScreenBuffer3270.
    /// </summary>
    public sealed class J3270Session : IDisposable
    {
        public ScreenBuffer3270 Screen { get; }
        public ProgramSymbolManager ProgramSymbols { get; }
        public GraphicsPlane GraphicsPlane { get; }
        public GocaDecoder GocaDecoder { get; }
        public FileTransferCoordinator FileTransfer { get; }
        public string TerminalTypeName { get; private set; } = "IBM-3279-2-E";
        public bool IsConnected { get; private set; }
        public bool IsTn3270E { get; private set; }
        public bool HasReceivedFirst3270Record { get; private set; }
        public string ConnectedHost { get; private set; } = "";
        public int ConnectedPort { get; private set; }
        public string RequestedLuName { get; private set; } = "";
        public string StatusMessage { get; private set; } = "Disconnected";

        private readonly DataStreamProcessor3270 _processor;
        private readonly object _sendLock = new object();
        private TcpClient _tcp;
        private NetworkStream _stream;
        private CancellationTokenSource _cts;

        private enum TelnetState { Data, Iac, Will, Wont, Do, Dont, Sb, SbIac }
        private TelnetState _state = TelnetState.Data;
        private readonly List<byte> _recordBuf = new List<byte>(4096);
        private readonly List<byte> _sbBuf = new List<byte>(128);
        private bool _retriedWithoutLu;

        public J3270Session(int rows = 24, int cols = 80)
        {
            Screen = new ScreenBuffer3270(rows, cols);
            ProgramSymbols = new ProgramSymbolManager(QueryReplyBuilder3270.CharWidth, QueryReplyBuilder3270.CharHeight);
            GraphicsPlane = new GraphicsPlane(cols * QueryReplyBuilder3270.CharWidth, rows * QueryReplyBuilder3270.CharHeight)
            {
                ProgramSymbols = ProgramSymbols
            };
            GocaDecoder = new GocaDecoder(GraphicsPlane, ProgramSymbols);
            _processor = new DataStreamProcessor3270(Screen, Send3270Record, ProgramSymbols, GraphicsPlane, GocaDecoder);
            FileTransfer = new FileTransferCoordinator(this);
            _processor.FileTransfer = FileTransfer;
            SetTerminalModel(rows, cols);
        }

        public void SetTerminalModel(int altRows, int altCols, string modelOverride = null)
        {
            Screen.SetAlternateDimensions(altRows, altCols);
            if (!string.IsNullOrWhiteSpace(modelOverride))
            {
                TerminalTypeName = modelOverride.Trim();
            }
            else if (altRows == 32 && altCols == 80)
            {
                TerminalTypeName = "IBM-3279-3-E";
            }
            else if (altRows == 43 && altCols == 80)
            {
                TerminalTypeName = "IBM-3279-4-E";
            }
            else if (altRows == 27 && altCols == 132)
            {
                TerminalTypeName = "IBM-3279-5-E";
            }
            else if (altRows != 24 || altCols != 80)
            {
                TerminalTypeName = "IBM-DYNAMIC";
            }
            else
            {
                TerminalTypeName = "IBM-3279-2-E";
            }
        }

        public async Task<bool> ConnectAsync(string host, int port, string luName = "")
        {
            Disconnect();

            ConnectedHost = host;
            ConnectedPort = port;
            RequestedLuName = luName ?? "";
            StatusMessage = $"Connecting to {host}:{port}...";

            try
            {
                _cts = new CancellationTokenSource();
                _tcp = new TcpClient { NoDelay = true };
                var connectTask = _tcp.ConnectAsync(host, port);
                var timeout = Task.Delay(5000, _cts.Token);
                if (await Task.WhenAny(connectTask, timeout) != connectTask)
                    throw new TimeoutException($"Timed out connecting to {host}:{port}");
                await connectTask;

                _stream = _tcp.GetStream();
                IsConnected = true;
                IsTn3270E = false;
                HasReceivedFirst3270Record = false;
                _state = TelnetState.Data;
                _recordBuf.Clear();
                _sbBuf.Clear();
                ProgramSymbols.ClearAll();
                GraphicsPlane.Clear();
                GocaDecoder.ResetDefaults();
                Screen.SwitchSize(false);
                StatusMessage = $"Connected to {host}:{port}";

                _ = Task.Run(() => ReceiveLoopAsync(_cts.Token));
                return true;
            }
            catch (Exception ex)
            {
                StatusMessage = $"Connect failed ({host}:{port}): {ex.Message}";
                Disconnect();
                return false;
            }
        }

        public void Disconnect()
        {
            IsConnected = false;
            IsTn3270E = false;
            FileTransfer?.Dispose();
            try { _cts?.Cancel(); } catch { }
            try { _tcp?.Client?.Shutdown(SocketShutdown.Both); } catch { }
            try { _stream?.Close(); } catch { }
            try { _tcp?.Close(); } catch { }
            _cts = null;
            _stream = null;
            _tcp = null;
        }

        public void SendAid(byte aid)
        {
            if (!IsConnected) return;
            Screen.LastAid = aid;
            Screen.KeyboardLocked = true;
            Screen.InsertMode = false;
            Screen.Touch();

            if (GocaDecoder != null && GocaDecoder.IsGraphicsCursorActive)
            {
                var sf = GraphicInputBuilder.BuildGraphicInput(GocaDecoder.GraphicCursorX, GocaDecoder.GraphicCursorY, aid, false);
                var rma = Screen.BuildReadModified(aid);
                var combined = new byte[1 + sf.Length + rma.Length];
                combined[0] = DS3270Constants.AID_SF;
                Array.Copy(sf, 0, combined, 1, sf.Length);
                Array.Copy(rma, 0, combined, 1 + sf.Length, rma.Length);
                Send3270Record(combined);
                return;
            }

            var payload = Screen.BuildReadModified(aid);
            Send3270Record(payload);
        }

        /// <summary>
        /// Moves the 3270/GOCA cursor to normalized screen coordinates (0..1 across active screen rows, excluding OIA).
        /// When GOCA graphics cursor is active and transmitPick is true, transmits a 3179G graphic pick structured field.
        /// </summary>
        public void HandleScreenPointerClick(float normX, float normY, int mouseButton = 1, bool transmitGraphicPick = false, bool shift = false, bool ctrl = false)
        {
            normX = Math.Max(0f, Math.Min(1f, normX));
            normY = Math.Max(0f, Math.Min(1f, normY));

            lock (Screen.SyncRoot)
            {
                int col = Math.Min(Screen.Cols - 1, (int)(normX * Screen.Cols));
                int row = Math.Min(Screen.Rows - 1, (int)(normY * Screen.Rows));
                Screen.CursorPos = row * Screen.Cols + col;
                Screen.Touch();
            }

            if (GraphicsPlane != null && GocaDecoder != null && (GocaDecoder.IsGraphicsCursorActive || GraphicsPlane.HasContent))
            {
                int px = (int)Math.Round(normX * Math.Max(1, GraphicsPlane.CanvasWidth - 1));
                int py = (int)Math.Round(normY * Math.Max(1, GraphicsPlane.CanvasHeight - 1));
                int gx = GraphicsPlane.UnmapX(px);
                int gy = GraphicsPlane.UnmapY(py);
                GocaDecoder.SetGraphicCursorPosition(gx, gy);
                Screen.Touch();

                if (transmitGraphicPick && IsConnected && !Screen.KeyboardLocked && GocaDecoder.IsGraphicsCursorActive)
                {
                    Screen.KeyboardLocked = true;
                    var sf = GraphicInputBuilder.BuildGraphicInput(gx, gy, (byte)(mouseButton == 2 ? 2 : 1), true, shift, ctrl);
                    var rma = Screen.BuildReadModified(DS3270Constants.AID_ENTER);
                    var combined = new byte[1 + sf.Length + rma.Length];
                    combined[0] = DS3270Constants.AID_SF;
                    Array.Copy(sf, 0, combined, 1, sf.Length);
                    Array.Copy(rma, 0, combined, 1 + sf.Length, rma.Length);
                    Send3270Record(combined);
                }
            }
        }

        public void SendEnter() => SendAid(DS3270Constants.AID_ENTER);
        public void SendClear() => SendAid(DS3270Constants.AID_CLEAR);
        public void SendPf(int pfNumber)
        {
            if (pfNumber >= 1 && pfNumber <= 24)
                SendAid(DS3270Constants.PfAids[pfNumber - 1]);
        }

        public void SendPa(int paNumber)
        {
            if (paNumber == 1) SendAid(DS3270Constants.AID_PA1);
            else if (paNumber == 2) SendAid(DS3270Constants.AID_PA2);
            else if (paNumber == 3) SendAid(DS3270Constants.AID_PA3);
        }

        public void SendSysReq() => SendAid(DS3270Constants.AID_SYSREQ);

        public void SendAttn()
        {
            if (!IsConnected) return;
            // Telnet Interrupt Process (IAC IP = 255, 244) or PA1 fallback for TSO attention
            if (IsTn3270E)
                SendRaw(new byte[] { DS3270Constants.IAC, 244 });
            else
                SendAid(DS3270Constants.AID_PA1);
        }

        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            var buf = new byte[4096];
            try
            {
                while (!ct.IsCancellationRequested && _stream != null)
                {
                    int n = await _stream.ReadAsync(buf, 0, buf.Length, ct);
                    if (n <= 0)
                        break;
                    FeedBytes(buf, n);
                }
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    StatusMessage = $"Disconnected: {ex.Message}";
            }
            finally
            {
                IsConnected = false;
                if (!StatusMessage.StartsWith("Disconnected"))
                    StatusMessage = "Disconnected by host";
                Screen.Touch();
            }
        }

        private void FeedBytes(byte[] data, int count)
        {
            for (int i = 0; i < count; i++)
            {
                byte b = data[i];
                switch (_state)
                {
                    case TelnetState.Data:
                        if (b == DS3270Constants.IAC)
                            _state = TelnetState.Iac;
                        else
                            _recordBuf.Add(b);
                        break;

                    case TelnetState.Iac:
                        if (b == DS3270Constants.IAC)
                        {
                            _recordBuf.Add(DS3270Constants.IAC);
                            _state = TelnetState.Data;
                        }
                        else if (b == DS3270Constants.EOR)
                        {
                            DispatchCompleteRecord();
                            _state = TelnetState.Data;
                        }
                        else if (b == DS3270Constants.DO) _state = TelnetState.Do;
                        else if (b == DS3270Constants.DONT) _state = TelnetState.Dont;
                        else if (b == DS3270Constants.WILL) _state = TelnetState.Will;
                        else if (b == DS3270Constants.WONT) _state = TelnetState.Wont;
                        else if (b == DS3270Constants.SB)
                        {
                            _sbBuf.Clear();
                            _state = TelnetState.Sb;
                        }
                        else
                        {
                            _state = TelnetState.Data;
                        }
                        break;

                    case TelnetState.Do:
                        HandleDo(b);
                        _state = TelnetState.Data;
                        break;

                    case TelnetState.Dont:
                        SendTelnetCmd(DS3270Constants.WONT, b);
                        _state = TelnetState.Data;
                        break;

                    case TelnetState.Will:
                        HandleWill(b);
                        _state = TelnetState.Data;
                        break;

                    case TelnetState.Wont:
                        SendTelnetCmd(DS3270Constants.DONT, b);
                        _state = TelnetState.Data;
                        break;

                    case TelnetState.Sb:
                        if (b == DS3270Constants.IAC)
                            _state = TelnetState.SbIac;
                        else
                            _sbBuf.Add(b);
                        break;

                    case TelnetState.SbIac:
                        if (b == DS3270Constants.SE)
                        {
                            HandleSubnegotiation(_sbBuf.ToArray());
                            _state = TelnetState.Data;
                        }
                        else if (b == DS3270Constants.IAC)
                        {
                            _sbBuf.Add(DS3270Constants.IAC);
                            _state = TelnetState.Sb;
                        }
                        else
                        {
                            _state = TelnetState.Data;
                        }
                        break;
                }
            }
        }

        private void HandleDo(byte opt)
        {
            if (opt == DS3270Constants.TELOPT_TTYPE ||
                opt == DS3270Constants.TELOPT_EOR ||
                opt == DS3270Constants.TELOPT_BINARY ||
                opt == DS3270Constants.TELOPT_TN3270E)
            {
                SendTelnetCmd(DS3270Constants.WILL, opt);
                if (opt == DS3270Constants.TELOPT_TN3270E)
                    IsTn3270E = true;
            }
            else
            {
                SendTelnetCmd(DS3270Constants.WONT, opt);
            }
        }

        private void HandleWill(byte opt)
        {
            if (opt == DS3270Constants.TELOPT_EOR ||
                opt == DS3270Constants.TELOPT_BINARY ||
                opt == DS3270Constants.TELOPT_TN3270E)
            {
                SendTelnetCmd(DS3270Constants.DO, opt);
            }
            else
            {
                SendTelnetCmd(DS3270Constants.DONT, opt);
            }
        }

        private void HandleSubnegotiation(byte[] sb)
        {
            if (sb.Length < 2) return;

            if (sb[0] == DS3270Constants.TELOPT_TTYPE && sb[1] == DS3270Constants.TELQUAL_SEND)
            {
                var termType = string.IsNullOrWhiteSpace(RequestedLuName)
                    ? TerminalTypeName
                    : $"{TerminalTypeName}@{RequestedLuName.Trim()}";

                var reply = new List<byte>
                {
                    DS3270Constants.IAC, DS3270Constants.SB,
                    DS3270Constants.TELOPT_TTYPE, DS3270Constants.TELQUAL_IS
                };
                reply.AddRange(Encoding.ASCII.GetBytes(termType));
                reply.Add(DS3270Constants.IAC);
                reply.Add(DS3270Constants.SE);
                SendRaw(reply.ToArray());
            }
            else if (sb[0] == DS3270Constants.TELOPT_TN3270E)
            {
                if (sb[1] == DS3270Constants.TN3270E_OP_SEND && sb.Length >= 3 && sb[2] == DS3270Constants.TN3270E_OP_DEVICE_TYPE)
                {
                    var reply = new List<byte>
                    {
                        DS3270Constants.IAC, DS3270Constants.SB,
                        DS3270Constants.TELOPT_TN3270E,
                        DS3270Constants.TN3270E_OP_DEVICE_TYPE,
                        DS3270Constants.TN3270E_OP_REQUEST
                    };
                    reply.AddRange(Encoding.ASCII.GetBytes(TerminalTypeName));
                    if (!string.IsNullOrWhiteSpace(RequestedLuName))
                    {
                        reply.Add(DS3270Constants.TN3270E_OP_CONNECT);
                        reply.AddRange(Encoding.ASCII.GetBytes(RequestedLuName.Trim()));
                    }
                    reply.Add(DS3270Constants.IAC);
                    reply.Add(DS3270Constants.SE);
                    SendRaw(reply.ToArray());
                }
                else if (sb[1] == DS3270Constants.TN3270E_OP_DEVICE_TYPE && sb.Length >= 3 && sb[2] == DS3270Constants.TN3270E_OP_IS)
                {
                    // Accept basic TN3270E functions (empty list)
                    SendRaw(new byte[]
                    {
                        DS3270Constants.IAC, DS3270Constants.SB,
                        DS3270Constants.TELOPT_TN3270E,
                        DS3270Constants.TN3270E_OP_FUNCTIONS,
                        DS3270Constants.TN3270E_OP_REQUEST,
                        DS3270Constants.IAC, DS3270Constants.SE
                    });
                }
                else if (sb[1] == DS3270Constants.TN3270E_OP_FUNCTIONS && sb.Length >= 3 && sb[2] == DS3270Constants.TN3270E_OP_REQUEST)
                {
                    SendRaw(new byte[]
                    {
                        DS3270Constants.IAC, DS3270Constants.SB,
                        DS3270Constants.TELOPT_TN3270E,
                        DS3270Constants.TN3270E_OP_FUNCTIONS,
                        DS3270Constants.TN3270E_OP_IS,
                        DS3270Constants.IAC, DS3270Constants.SE
                    });
                }
            }
        }

        private void DispatchCompleteRecord()
        {
            if (_recordBuf.Count == 0)
                return;

            var record = _recordBuf.ToArray();
            _recordBuf.Clear();
            HasReceivedFirst3270Record = true;

            if (IsTn3270E && record.Length >= DS3270Constants.TN3270E_HEADER_SIZE)
            {
                byte dataType = record[0];
                if (dataType == DS3270Constants.TN3270E_DT_3270_DATA)
                {
                    _processor.ProcessRecord(record, DS3270Constants.TN3270E_HEADER_SIZE, record.Length - DS3270Constants.TN3270E_HEADER_SIZE);
                }
                else if (dataType == DS3270Constants.TN3270E_DT_NVT_DATA)
                {
                    WriteNvtText(record, DS3270Constants.TN3270E_HEADER_SIZE, record.Length - DS3270Constants.TN3270E_HEADER_SIZE);
                }
            }
            else
            {
                _processor.ProcessRecord(record, 0, record.Length);
            }
        }

        private void WriteNvtText(byte[] data, int offset, int length)
        {
            var text = Encoding.ASCII.GetString(data, offset, length);
            lock (Screen.SyncRoot)
            {
                foreach (char ch in text)
                {
                    if (ch == '\r' || ch == '\n')
                        Screen.BufferPos = Screen.Wrap(((Screen.BufferPos / Screen.Cols) + 1) * Screen.Cols);
                    else if (ch >= 0x20 && ch <= 0x7E)
                    {
                        var eb = BullPen.Core.EbcdicConverter.AsciiToEbcdic(ch.ToString());
                        Screen.SetChar(Screen.BufferPos, eb.Length > 0 ? eb[0] : (byte)0x40, DS3270Constants.COLOR_GREEN);
                        Screen.BufferPos = Screen.Wrap(Screen.BufferPos + 1);
                    }
                }
                Screen.Touch();
            }
        }

        private void SendTelnetCmd(byte cmd, byte opt) =>
            SendRaw(new byte[] { DS3270Constants.IAC, cmd, opt });

        internal void Send3270RecordInternal(byte[] payload) => Send3270Record(payload);

        private void Send3270Record(byte[] payload)
        {
            if (payload == null || !IsConnected)
                return;

            int len = payload.Length;
            if (len >= 2 && payload[len - 2] == DS3270Constants.IAC && payload[len - 1] == DS3270Constants.EOR)
                len -= 2;

            var framed = new List<byte>(len + 16);
            if (IsTn3270E)
            {
                framed.Add(DS3270Constants.TN3270E_DT_3270_DATA);
                framed.Add(0x00);
                framed.Add(0x00);
                framed.Add(0x00);
                framed.Add(0x00);
            }

            for (int i = 0; i < len; i++)
            {
                byte b = payload[i];
                framed.Add(b);
                if (b == DS3270Constants.IAC)
                    framed.Add(DS3270Constants.IAC);
            }

            framed.Add(DS3270Constants.IAC);
            framed.Add(DS3270Constants.EOR);
            SendRaw(framed.ToArray());
        }

        private void SendRaw(byte[] bytes)
        {
            lock (_sendLock)
            {
                try
                {
                    if (_stream != null && _stream.CanWrite)
                    {
                        _stream.Write(bytes, 0, bytes.Length);
                        _stream.Flush();
                    }
                }
                catch { }
            }
        }

        public void Dispose() => Disconnect();
    }

    /// <summary>
    /// Built-in TN3270 / TN3270E IBM-3287-1 cluster printer receiver.
    /// Connects to Hercules' TN3270 port as device type "IBM-3287-1", decodes incoming
    /// 3270/SCS print records into ASCII text lines, acknowledges TN3270E responses,
    /// and notifies listeners so Printer1403Unit can append to spool files and animate printing.
    /// </summary>
    public sealed class Pr3287Session : IDisposable
    {
        private enum TelnetState { Data, Iac, Do, Dont, Will, Wont, Sb, SbIac }

        private TcpClient _tcp;
        private NetworkStream _stream;
        private CancellationTokenSource _cts;
        private readonly object _sendLock = new object();
        private TelnetState _state = TelnetState.Data;
        private readonly List<byte> _recordBuf = new List<byte>(4096);
        private readonly List<byte> _sbBuf = new List<byte>(128);
        private bool _retriedWithoutLu;

        public bool IsConnected { get; private set; }
        public bool IsTn3270E { get; private set; }
        public string Host { get; private set; } = "";
        public int Port { get; private set; } = 3270;
        public string RequestedLuName { get; private set; } = "";
        public string StatusMessage { get; private set; } = "Disconnected";

        public event Action<string, int> PrintDataReceived;

        public async Task<bool> ConnectAsync(string host, int port, string luName = "", int timeoutMs = 4000)
        {
            Disconnect();
            Host = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
            Port = port > 0 ? port : 3270;
            RequestedLuName = (luName ?? "").Trim();
            StatusMessage = $"Connecting 3287 to {Host}:{Port}...";

            try
            {
                _tcp = new TcpClient { NoDelay = true };
                var connectTask = _tcp.ConnectAsync(Host, Port);
                if (await Task.WhenAny(connectTask, Task.Delay(timeoutMs)) != connectTask)
                    throw new TimeoutException($"Timed out connecting 3287 to {Host}:{Port}");
                await connectTask;

                _stream = _tcp.GetStream();
                _cts = new CancellationTokenSource();
                _state = TelnetState.Data;
                _recordBuf.Clear();
                _sbBuf.Clear();
                _retriedWithoutLu = false;
                IsTn3270E = false;
                IsConnected = true;
                StatusMessage = $"Connected 3287 ({Host}:{Port})";

                _ = Task.Run(() => ReceiveLoopAsync(_cts.Token));
                return true;
            }
            catch (Exception ex)
            {
                StatusMessage = $"3287 connect failed: {ex.Message}";
                Disconnect();
                return false;
            }
        }

        public void Disconnect()
        {
            IsConnected = false;
            IsTn3270E = false;
            try { _cts?.Cancel(); } catch { }
            try { _tcp?.Client?.Shutdown(SocketShutdown.Both); } catch { }
            try { _stream?.Close(); } catch { }
            try { _tcp?.Close(); } catch { }
            _cts = null;
            _stream = null;
            _tcp = null;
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
                    FeedBytes(buf, n);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    StatusMessage = $"3287 disconnected: {ex.Message}";
            }
            finally
            {
                IsConnected = false;
            }
        }

        private void FeedBytes(byte[] data, int count)
        {
            for (int i = 0; i < count; i++)
            {
                byte b = data[i];
                switch (_state)
                {
                    case TelnetState.Data:
                        if (b == DS3270Constants.IAC) _state = TelnetState.Iac;
                        else _recordBuf.Add(b);
                        break;
                    case TelnetState.Iac:
                        if (b == DS3270Constants.IAC) { _recordBuf.Add(DS3270Constants.IAC); _state = TelnetState.Data; }
                        else if (b == DS3270Constants.EOR) { DispatchRecord(); _state = TelnetState.Data; }
                        else if (b == DS3270Constants.DO) _state = TelnetState.Do;
                        else if (b == DS3270Constants.DONT) _state = TelnetState.Dont;
                        else if (b == DS3270Constants.WILL) _state = TelnetState.Will;
                        else if (b == DS3270Constants.WONT) _state = TelnetState.Wont;
                        else if (b == DS3270Constants.SB) { _sbBuf.Clear(); _state = TelnetState.Sb; }
                        else _state = TelnetState.Data;
                        break;
                    case TelnetState.Do:
                        if (b == DS3270Constants.TELOPT_TTYPE || b == DS3270Constants.TELOPT_EOR ||
                            b == DS3270Constants.TELOPT_BINARY || b == DS3270Constants.TELOPT_TN3270E)
                        {
                            SendTelnetCmd(DS3270Constants.WILL, b);
                            if (b == DS3270Constants.TELOPT_TN3270E) IsTn3270E = true;
                        }
                        else SendTelnetCmd(DS3270Constants.WONT, b);
                        _state = TelnetState.Data;
                        break;
                    case TelnetState.Dont:
                        SendTelnetCmd(DS3270Constants.WONT, b);
                        _state = TelnetState.Data;
                        break;
                    case TelnetState.Will:
                        if (b == DS3270Constants.TELOPT_EOR || b == DS3270Constants.TELOPT_BINARY || b == DS3270Constants.TELOPT_TN3270E)
                            SendTelnetCmd(DS3270Constants.DO, b);
                        else
                            SendTelnetCmd(DS3270Constants.DONT, b);
                        _state = TelnetState.Data;
                        break;
                    case TelnetState.Wont:
                        SendTelnetCmd(DS3270Constants.DONT, b);
                        _state = TelnetState.Data;
                        break;
                    case TelnetState.Sb:
                        if (b == DS3270Constants.IAC) _state = TelnetState.SbIac;
                        else _sbBuf.Add(b);
                        break;
                    case TelnetState.SbIac:
                        if (b == DS3270Constants.SE) { HandleSubnegotiation(_sbBuf.ToArray()); _state = TelnetState.Data; }
                        else if (b == DS3270Constants.IAC) { _sbBuf.Add(DS3270Constants.IAC); _state = TelnetState.Sb; }
                        else _state = TelnetState.Data;
                        break;
                }
            }
        }

        private void HandleSubnegotiation(byte[] sb)
        {
            if (sb.Length < 2) return;

            if (sb[0] == DS3270Constants.TELOPT_TTYPE && sb[1] == DS3270Constants.TELQUAL_SEND)
            {
                string ttype = string.IsNullOrEmpty(RequestedLuName) ? "IBM-3287-1" : $"IBM-3287-1@{RequestedLuName}";
                var reply = new List<byte> { DS3270Constants.IAC, DS3270Constants.SB, DS3270Constants.TELOPT_TTYPE, DS3270Constants.TELQUAL_IS };
                reply.AddRange(Encoding.ASCII.GetBytes(ttype));
                reply.Add(DS3270Constants.IAC);
                reply.Add(DS3270Constants.SE);
                SendRaw(reply.ToArray());
            }
            else if (sb[0] == DS3270Constants.TELOPT_TN3270E)
            {
                if (sb[1] == DS3270Constants.TN3270E_OP_SEND && sb.Length >= 3 && sb[2] == DS3270Constants.TN3270E_OP_DEVICE_TYPE)
                {
                    SendTn3270EDeviceTypeRequest(!string.IsNullOrEmpty(RequestedLuName) && !_retriedWithoutLu);
                }
                else if (sb[1] == DS3270Constants.TN3270E_OP_DEVICE_TYPE && sb.Length >= 3 && sb[2] == 0x06) // REJECT
                {
                    // If explicit CONNECT <LU> (e.g. 0C7) was rejected because Hercules has no GROUP on 00C7, retry generic IBM-3287-1 once
                    if (!string.IsNullOrEmpty(RequestedLuName) && !_retriedWithoutLu)
                    {
                        _retriedWithoutLu = true;
                        SendTn3270EDeviceTypeRequest(includeLu: false);
                    }
                }
                else if (sb[1] == DS3270Constants.TN3270E_OP_DEVICE_TYPE && sb.Length >= 3 && sb[2] == DS3270Constants.TN3270E_OP_IS)
                {
                    // Request standard pr3287 TN3270E functions: DATA-STREAM-CTL (0x01), RESPONSES (0x02), SCS-CTL-CODES (0x03)
                    SendRaw(new byte[]
                    {
                        DS3270Constants.IAC, DS3270Constants.SB, DS3270Constants.TELOPT_TN3270E,
                        DS3270Constants.TN3270E_OP_FUNCTIONS, DS3270Constants.TN3270E_OP_REQUEST,
                        0x01, 0x02, 0x03,
                        DS3270Constants.IAC, DS3270Constants.SE
                    });
                }
                else if (sb[1] == DS3270Constants.TN3270E_OP_FUNCTIONS && sb.Length >= 3 && sb[2] == DS3270Constants.TN3270E_OP_REQUEST)
                {
                    // Accept server's proposed subset of functions cleanly (echo back proposed function list as IS)
                    var reply = new List<byte>
                    {
                        DS3270Constants.IAC, DS3270Constants.SB, DS3270Constants.TELOPT_TN3270E,
                        DS3270Constants.TN3270E_OP_FUNCTIONS, DS3270Constants.TN3270E_OP_IS
                    };
                    for (int i = 3; i < sb.Length; i++)
                        reply.Add(sb[i]);
                    reply.Add(DS3270Constants.IAC);
                    reply.Add(DS3270Constants.SE);
                    SendRaw(reply.ToArray());
                }
            }
        }

        private void SendTn3270EDeviceTypeRequest(bool includeLu)
        {
            var reply = new List<byte>
            {
                DS3270Constants.IAC, DS3270Constants.SB, DS3270Constants.TELOPT_TN3270E,
                DS3270Constants.TN3270E_OP_DEVICE_TYPE, DS3270Constants.TN3270E_OP_REQUEST
            };
            reply.AddRange(Encoding.ASCII.GetBytes("IBM-3287-1"));
            if (includeLu && !string.IsNullOrEmpty(RequestedLuName))
            {
                reply.Add(DS3270Constants.TN3270E_OP_CONNECT);
                reply.AddRange(Encoding.ASCII.GetBytes(RequestedLuName));
            }
            reply.Add(DS3270Constants.IAC);
            reply.Add(DS3270Constants.SE);
            SendRaw(reply.ToArray());
        }

        private void DispatchRecord()
        {
            if (_recordBuf.Count == 0) return;
            var rec = _recordBuf.ToArray();
            _recordBuf.Clear();

            int offset = 0;
            bool isScs = false;
            if (IsTn3270E && rec.Length >= DS3270Constants.TN3270E_HEADER_SIZE)
            {
                byte dataType = rec[0];
                byte responseFlag = rec[2];
                byte seqHi = rec[3];
                byte seqLo = rec[4];
                offset = DS3270Constants.TN3270E_HEADER_SIZE;

                if (dataType == 0x01) isScs = true; // SCS-DATA
                else if (dataType == 0x06) // PRINT-EOJ
                {
                    PrintDataReceived?.Invoke("\n--- END OF PRINT JOB ---\n", 1);
                    if (responseFlag == 0x02) SendTn3270EPositiveResponse(seqHi, seqLo);
                    return;
                }
                else if (dataType != DS3270Constants.TN3270E_DT_3270_DATA)
                {
                    return;
                }

                if (responseFlag == 0x02) // ALWAYS-RESPONSE
                    SendTn3270EPositiveResponse(seqHi, seqLo);
            }

            string decoded = Decode3287PrintRecord(rec, offset, rec.Length - offset, isScs, out int lineCount);
            if (!string.IsNullOrEmpty(decoded))
                PrintDataReceived?.Invoke(decoded, Math.Max(1, lineCount));
        }

        private void SendTn3270EPositiveResponse(byte seqHi, byte seqLo)
        {
            // TN3270E RESPONSE header (0x02), request-flag=0, response-flag=0x00 (POSITIVE-RESPONSE), seq, payload 0x00
            var resp = new List<byte> { 0x02, 0x00, 0x00, seqHi, seqLo, 0x00 };
            if (seqHi == DS3270Constants.IAC) resp.Insert(4, DS3270Constants.IAC);
            if (seqLo == DS3270Constants.IAC) resp.Add(DS3270Constants.IAC);
            resp.Add(DS3270Constants.IAC);
            resp.Add(DS3270Constants.EOR);
            SendRaw(resp.ToArray());
        }

        private static string Decode3287PrintRecord(byte[] data, int offset, int length, bool isScs, out int lines)
        {
            lines = 0;
            if (length <= 0 || offset >= data.Length) return "";

            int pos = offset;
            int end = Math.Min(data.Length, offset + length);

            // Skip 3270 Write command + WCC if present (non-SCS)
            if (!isScs && pos < end)
            {
                byte cmd = data[pos];
                if (cmd == DS3270Constants.CMD_W || cmd == DS3270Constants.SNA_CMD_W ||
                    cmd == DS3270Constants.CMD_EW || cmd == DS3270Constants.SNA_CMD_EW ||
                    cmd == DS3270Constants.CMD_EWA || cmd == DS3270Constants.SNA_CMD_EWA)
                {
                    pos += Math.Min(2, end - pos); // command + WCC
                }
            }

            var sb = new StringBuilder(length);
            int col = 0;
            while (pos < end)
            {
                byte b = data[pos++];
                if (b == 0x15) // EBCDIC NL (New Line)
                {
                    sb.Append('\n'); col = 0; lines++;
                }
                else if (b == 0x0C) // FF (Form Feed)
                {
                    sb.Append("\n--------------------------------------------------------------------------------\n");
                    col = 0; lines += 2;
                }
                else if (b == 0x0D) // CR
                {
                    if (col > 0) { sb.Append('\n'); col = 0; lines++; }
                }
                else if (b == 0x19) // EM (End of Message)
                {
                    break;
                }
                else if (!isScs && b == DS3270Constants.ORDER_SBA)
                {
                    pos = Math.Min(end, pos + 2);
                    if (col > 0) { sb.Append('\n'); col = 0; lines++; }
                }
                else if (!isScs && b == DS3270Constants.ORDER_SF)
                {
                    pos = Math.Min(end, pos + 1);
                    sb.Append(' '); col++;
                }
                else if (!isScs && b == DS3270Constants.ORDER_SFE && pos < end)
                {
                    int pairs = data[pos++];
                    pos = Math.Min(end, pos + pairs * 2);
                    sb.Append(' '); col++;
                }
                else if (!isScs && b == DS3270Constants.ORDER_SA)
                {
                    pos = Math.Min(end, pos + 2);
                }
                else if (!isScs && b == DS3270Constants.ORDER_RA && pos + 2 < end)
                {
                    pos += 2; // target addr
                    byte rep = data[pos++];
                    if (rep == 0x40) { sb.Append(' '); col++; }
                }
                else if (!isScs && b == DS3270Constants.ORDER_EUA)
                {
                    pos = Math.Min(end, pos + 2);
                }
                else if (b >= 0x40)
                {
                    string ch = BullPen.Core.EbcdicConverter.EbcdicToAscii(new[] { b });
                    if (!string.IsNullOrEmpty(ch)) { sb.Append(ch); col++; }
                }
            }

            if (sb.Length > 0 && sb[sb.Length - 1] != '\n')
            {
                sb.Append('\n');
                lines++;
            }
            return sb.ToString();
        }

        private void SendTelnetCmd(byte cmd, byte opt) =>
            SendRaw(new byte[] { DS3270Constants.IAC, cmd, opt });

        private void SendRaw(byte[] bytes)
        {
            lock (_sendLock)
            {
                try
                {
                    if (_stream != null && _stream.CanWrite)
                    {
                        _stream.Write(bytes, 0, bytes.Length);
                        _stream.Flush();
                    }
                }
                catch { }
            }
        }

        public void Dispose() => Disconnect();
    }
}
