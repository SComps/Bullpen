using System;
using System.Threading.Tasks;
using BullPen.Core;
using BullPen.Devices;
using BullPen.Room;
using BullPen.Vt;
using Godot;

namespace BullPen.UI
{
    /// <summary>
    /// Interactive DEC VT100 / VT220 Terminal Modal:
    /// - Saved Host Directory + Host / Port (default 23) connection setup when offline
    /// - Live Hi-DPI CRT display when connected (80-col / 132-col, P4 White / P31 Green / P3 Amber / ANSI Color)
    /// - Full DEC VT100/VT220 function key strip (ESC, TAB, CTRL-C/D/Z, PF1-PF4, and VT220 F6-F20 / Edit keys)
    /// - Focus 3D Screen (Y / T) button for direct in-world CRT typing
    /// </summary>
    public partial class VtTerminalModal : PanelContainer
    {
        private RoomManager _roomManager;
        private PlacedDeviceNode _device;

        private StyleBoxFlat _activeBlueStyle;
        private StyleBoxFlat _disconnectRedStyle;
        private StyleBoxFlat _connectGreenStyle;

        private Label _titleLabel;
        private Label _statusLabel;
        private Button _disconnectBtn;
        private Button _reconnectBtn;
        private Button _col80Btn;
        private Button _col132Btn;
        private OptionButton _phosphorOpt;
        private CheckBox _localEchoChk;
        private CheckBox _crLfChk;
        private CheckBox _bsModeChk;
        private Button _breakBtn;
        private Button _resetBtn;
        private Button _copyBtn;
        private Button _pasteBtn;

        // Unconnected setup view
        private VBoxContainer _setupView;
        private OptionButton _savedConnOpt;
        private Button _removeSavedBtn;
        private LineEdit _hostEdit;
        private LineEdit _portEdit;
        private CheckBox _saveOnConnectCheck;
        private Button _setupConnectBtn;
        private Label _setupStatusBoxLabel;

        // Connected live CRT view
        private VBoxContainer _liveCrtView;
        private TextureRect _crtRect;
        private HBoxContainer _vt220ExtRow;
        private Button _vt220ToggleBtn;
        private bool _syncingUi;

        public event Action CloseRequested;
        public event Action<PlacedDeviceNode> Focus3DRequested;

        public void Initialize(RoomManager roomManager)
        {
            _roomManager = roomManager;
            _activeBlueStyle = UiThemeFactory.MakeAccentButton(new Color(0.20f, 0.48f, 0.82f), new Color(0.45f, 0.78f, 1.0f));
            _disconnectRedStyle = UiThemeFactory.MakeAccentButton(new Color(0.68f, 0.22f, 0.20f), new Color(0.95f, 0.42f, 0.38f));
            _connectGreenStyle = UiThemeFactory.MakeAccentButton(new Color(0.16f, 0.54f, 0.30f), new Color(0.32f, 0.88f, 0.52f));

            SetAnchorsPreset(LayoutPreset.Center);
            AnchorLeft = 0.05f;
            AnchorRight = 0.95f;
            AnchorTop = 0.04f;
            AnchorBottom = 0.96f;
            OffsetLeft = 0;
            OffsetRight = 0;
            OffsetTop = 0;
            OffsetBottom = 0;

            BuildUi();
        }

        private VtSession Session => _device?.VtTerminal?.Session;

        private void BuildUi()
        {
            var root = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            root.AddThemeConstantOverride("separation", 6);
            AddChild(root);

            // Header bar
            var hdrRow = new HBoxContainer();
            hdrRow.AddThemeConstantOverride("separation", 8);
            root.AddChild(hdrRow);

            _titleLabel = new Label { Text = "DEC VT220 TERMINAL", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _titleLabel.AddThemeFontSizeOverride("font_size", 16);
            _titleLabel.AddThemeColorOverride("font_color", new Color(0.55f, 0.85f, 1.0f));
            hdrRow.AddChild(_titleLabel);

            _statusLabel = new Label { Text = "Offline", CustomMinimumSize = new Vector2(260, 0), HorizontalAlignment = HorizontalAlignment.Right, ClipText = true };
            hdrRow.AddChild(_statusLabel);

            var focus3dBtn = new Button { Text = "Focus 3D Screen (Y / T)", CustomMinimumSize = new Vector2(165, 26) };
            focus3dBtn.AddThemeStyleboxOverride("normal", _activeBlueStyle);
            focus3dBtn.Pressed += () =>
            {
                if (_device != null) Focus3DRequested?.Invoke(_device);
            };
            hdrRow.AddChild(focus3dBtn);

            var closeBtn = new Button { Text = "Close (Esc)", CustomMinimumSize = new Vector2(96, 26) };
            closeBtn.Pressed += () => CloseRequested?.Invoke();
            hdrRow.AddChild(closeBtn);

            // Toolbar
            var toolRow = new HBoxContainer();
            toolRow.AddThemeConstantOverride("separation", 6);
            root.AddChild(toolRow);

            _disconnectBtn = new Button { Text = "Disconnect", CustomMinimumSize = new Vector2(88, 24) };
            _disconnectBtn.AddThemeStyleboxOverride("normal", _disconnectRedStyle);
            _disconnectBtn.Pressed += () =>
            {
                _device?.Disconnect();
                SyncUiState();
            };
            toolRow.AddChild(_disconnectBtn);

            _reconnectBtn = new Button { Text = "Reconnect", CustomMinimumSize = new Vector2(82, 24) };
            _reconnectBtn.Pressed += () => _ = ConnectCurrentAsync();
            toolRow.AddChild(_reconnectBtn);

            toolRow.AddChild(new Label { Text = "Width:" });
            _col80Btn = new Button { Text = "80-Col", CustomMinimumSize = new Vector2(58, 24) };
            _col80Btn.Pressed += () => SetColumns(80);
            toolRow.AddChild(_col80Btn);

            _col132Btn = new Button { Text = "132-Col", CustomMinimumSize = new Vector2(64, 24) };
            _col132Btn.Pressed += () => SetColumns(132);
            toolRow.AddChild(_col132Btn);

            toolRow.AddChild(new Label { Text = "Phosphor:" });
            _phosphorOpt = new OptionButton { CustomMinimumSize = new Vector2(106, 24) };
            _phosphorOpt.AddItem("P4 White", (int)VtPhosphorMode.WhiteP4);
            _phosphorOpt.AddItem("P31 Green", (int)VtPhosphorMode.GreenP31);
            _phosphorOpt.AddItem("P3 Amber", (int)VtPhosphorMode.AmberP3);
            _phosphorOpt.AddItem("ANSI Color", (int)VtPhosphorMode.AnsiColor);
            _phosphorOpt.ItemSelected += idx =>
            {
                if (_syncingUi || _device?.VtTerminal == null) return;
                _device.VtTerminal.CrtRenderer.Phosphor = (VtPhosphorMode)(int)_phosphorOpt.GetItemId((int)idx);
                if (Session != null && Session.IsConnected)
                    _device.VtTerminal.CrtRenderer.Render(Session, true);
            };
            toolRow.AddChild(_phosphorOpt);

            _localEchoChk = new CheckBox { Text = "Local Echo" };
            _localEchoChk.Toggled += on =>
            {
                if (!_syncingUi && Session != null) Session.LocalEcho = on;
            };
            toolRow.AddChild(_localEchoChk);

            _crLfChk = new CheckBox { Text = "CR/LF" };
            _crLfChk.Toggled += on =>
            {
                if (!_syncingUi && Session != null) Session.SendCrLf = on;
            };
            toolRow.AddChild(_crLfChk);

            _bsModeChk = new CheckBox { Text = "BS=^H", TooltipText = "Unchecked = DEC DEL (0x7F); Checked = BS (0x08 / Ctrl-H)" };
            _bsModeChk.Toggled += on =>
            {
                if (!_syncingUi && Session != null) Session.BackspaceSendsBs = on;
            };
            toolRow.AddChild(_bsModeChk);

            toolRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

            _breakBtn = new Button { Text = "Break", CustomMinimumSize = new Vector2(56, 24) };
            _breakBtn.Pressed += () => Session?.SendBreak();
            toolRow.AddChild(_breakBtn);

            _resetBtn = new Button { Text = "Reset", CustomMinimumSize = new Vector2(56, 24) };
            _resetBtn.Pressed += () => Session?.ResetTerminal(Session.Cols, Session.Rows);
            toolRow.AddChild(_resetBtn);

            _copyBtn = new Button { Text = "Copy", CustomMinimumSize = new Vector2(52, 24) };
            _copyBtn.Pressed += () =>
            {
                if (Session != null) DisplayServer.ClipboardSet(Session.ExtractScreenText());
            };
            toolRow.AddChild(_copyBtn);

            _pasteBtn = new Button { Text = "Paste", CustomMinimumSize = new Vector2(54, 24) };
            _pasteBtn.Pressed += () =>
            {
                if (Session == null || !Session.IsConnected) return;
                string clip = DisplayServer.ClipboardGet();
                if (!string.IsNullOrEmpty(clip))
                    Session.SendText(clip.Replace("\r\n", "\r").Replace("\n", "\r"));
            };
            toolRow.AddChild(_pasteBtn);

            // 1. Unconnected Setup Panel
            _setupView = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            _setupView.AddThemeConstantOverride("separation", 10);
            root.AddChild(_setupView);
            BuildSetupView(_setupView);

            // 2. Connected Live CRT Panel
            _liveCrtView = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false };
            _liveCrtView.AddThemeConstantOverride("separation", 6);
            root.AddChild(_liveCrtView);
            BuildLiveCrtView(_liveCrtView);
        }

        private void BuildSetupView(VBoxContainer parent)
        {
            parent.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });

            var centerBox = new HBoxContainer();
            parent.AddChild(centerBox);
            centerBox.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

            var card = new PanelContainer { CustomMinimumSize = new Vector2(560, 0) };
            centerBox.AddChild(card);
            centerBox.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 8);
            card.AddChild(v);

            var heading = new Label { Text = "DEC VT100 / VT220 Telnet / TCP Connection Setup" };
            heading.AddThemeFontSizeOverride("font_size", 15);
            heading.AddThemeColorOverride("font_color", new Color(0.65f, 0.88f, 1.0f));
            v.AddChild(heading);

            var sub = new Label
            {
                Text = "Connect to any Telnet / SIMH / VAX / PDP-11 / Linux / BBS TCP host (default port 23).",
                AutowrapMode = TextServer.AutowrapMode.Word
            };
            sub.AddThemeColorOverride("font_color", new Color(0.74f, 0.80f, 0.88f));
            v.AddChild(sub);

            // Saved Host Directory row
            var savedRow = new HBoxContainer();
            savedRow.AddThemeConstantOverride("separation", 6);
            v.AddChild(savedRow);

            savedRow.AddChild(new Label { Text = "Saved Hosts:", CustomMinimumSize = new Vector2(92, 0) });
            _savedConnOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _savedConnOpt.ItemSelected += OnSavedHostSelected;
            savedRow.AddChild(_savedConnOpt);

            _removeSavedBtn = new Button { Text = "Remove", CustomMinimumSize = new Vector2(72, 26) };
            _removeSavedBtn.Pressed += OnRemoveSavedHost;
            savedRow.AddChild(_removeSavedBtn);

            // Host / Port row
            var hpRow = new HBoxContainer();
            hpRow.AddThemeConstantOverride("separation", 6);
            v.AddChild(hpRow);

            hpRow.AddChild(new Label { Text = "Host / IP:", CustomMinimumSize = new Vector2(92, 0) });
            _hostEdit = new LineEdit { PlaceholderText = "127.0.0.1 or hostname", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _hostEdit.TextSubmitted += s => { _ = ConnectCurrentAsync(); };
            hpRow.AddChild(_hostEdit);

            hpRow.AddChild(new Label { Text = "Port:" });
            _portEdit = new LineEdit { Text = "23", CustomMinimumSize = new Vector2(76, 0) };
            _portEdit.TextSubmitted += s => { _ = ConnectCurrentAsync(); };
            hpRow.AddChild(_portEdit);

            // Save & Connect row
            var actRow = new HBoxContainer();
            actRow.AddThemeConstantOverride("separation", 8);
            v.AddChild(actRow);

            _saveOnConnectCheck = new CheckBox { Text = "Save on Connect", ButtonPressed = true };
            actRow.AddChild(_saveOnConnectCheck);

            var saveListBtn = new Button { Text = "Save to List", CustomMinimumSize = new Vector2(96, 28) };
            saveListBtn.Pressed += () =>
            {
                string spec = BuildCanonicalSpec();
                if (!string.IsNullOrEmpty(spec))
                {
                    _roomManager?.AddSavedTerminalConnection(spec);
                    RefreshSavedHostsDropdown();
                }
            };
            actRow.AddChild(saveListBtn);

            actRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

            _setupConnectBtn = new Button { Text = "Connect", CustomMinimumSize = new Vector2(124, 30) };
            _setupConnectBtn.AddThemeStyleboxOverride("normal", _connectGreenStyle);
            _setupConnectBtn.Pressed += () => _ = ConnectCurrentAsync();
            actRow.AddChild(_setupConnectBtn);

            _setupStatusBoxLabel = new Label
            {
                Text = "Ready to connect.",
                AutowrapMode = TextServer.AutowrapMode.Word
            };
            _setupStatusBoxLabel.AddThemeColorOverride("font_color", new Color(0.75f, 0.84f, 0.94f));
            v.AddChild(_setupStatusBoxLabel);

            parent.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        }

        private void BuildLiveCrtView(VBoxContainer parent)
        {
            var crtFrame = new PanelContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            var crtBg = new StyleBoxFlat
            {
                BgColor = new Color(0.01f, 0.015f, 0.02f),
                BorderColor = new Color(0.22f, 0.28f, 0.36f),
                BorderWidthLeft = 2,
                BorderWidthRight = 2,
                BorderWidthTop = 2,
                BorderWidthBottom = 2
            };
            crtFrame.AddThemeStyleboxOverride("panel", crtBg);
            parent.AddChild(crtFrame);

            _crtRect = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                TextureFilter = TextureFilterEnum.LinearWithMipmapsAnisotropic
            };
            crtFrame.AddChild(_crtRect);

            // Primary DEC key strip (VT100 + VT220)
            var keyRow = new HBoxContainer();
            keyRow.AddThemeConstantOverride("separation", 4);
            parent.AddChild(keyRow);

            AddSeqButton(keyRow, "ESC", "\x1b");
            AddSeqButton(keyRow, "TAB", "\t");
            AddSeqButton(keyRow, "CTRL-C", "\x03");
            AddSeqButton(keyRow, "CTRL-D", "\x04");
            AddSeqButton(keyRow, "CTRL-Z", "\x1a");
            AddSeqButton(keyRow, "CTRL-L", "\x0c");
            keyRow.AddChild(new VSeparator());
            AddSeqButton(keyRow, "PF1", "\x1bOP");
            AddSeqButton(keyRow, "PF2", "\x1bOQ");
            AddSeqButton(keyRow, "PF3", "\x1bOR");
            AddSeqButton(keyRow, "PF4", "\x1bOS");

            keyRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

            _vt220ToggleBtn = new Button { Text = "VT220 Keys (F6-F20)", CustomMinimumSize = new Vector2(138, 24) };
            _vt220ToggleBtn.Pressed += () =>
            {
                if (_vt220ExtRow != null)
                    _vt220ExtRow.Visible = !_vt220ExtRow.Visible;
            };
            keyRow.AddChild(_vt220ToggleBtn);

            // Secondary VT220 LK201 key strip
            _vt220ExtRow = new HBoxContainer { Visible = false };
            _vt220ExtRow.AddThemeConstantOverride("separation", 4);
            parent.AddChild(_vt220ExtRow);

            AddSeqButton(_vt220ExtRow, "F6", "\x1b[17~");
            AddSeqButton(_vt220ExtRow, "F7", "\x1b[18~");
            AddSeqButton(_vt220ExtRow, "F8", "\x1b[19~");
            AddSeqButton(_vt220ExtRow, "F9", "\x1b[20~");
            AddSeqButton(_vt220ExtRow, "F10", "\x1b[21~");
            AddSeqButton(_vt220ExtRow, "F11", "\x1b[23~");
            AddSeqButton(_vt220ExtRow, "F12", "\x1b[24~");
            AddSeqButton(_vt220ExtRow, "F14", "\x1b[26~");
            AddSeqButton(_vt220ExtRow, "Help", "\x1b[28~");
            AddSeqButton(_vt220ExtRow, "Do", "\x1b[29~");
            _vt220ExtRow.AddChild(new VSeparator());
            AddSeqButton(_vt220ExtRow, "Find", "\x1b[1~");
            AddSeqButton(_vt220ExtRow, "Ins", "\x1b[2~");
            AddSeqButton(_vt220ExtRow, "Rem", "\x1b[3~");
            AddSeqButton(_vt220ExtRow, "Sel", "\x1b[4~");
            AddSeqButton(_vt220ExtRow, "Prev", "\x1b[5~");
            AddSeqButton(_vt220ExtRow, "Next", "\x1b[6~");
        }

        private void AddSeqButton(HBoxContainer row, string label, string seq)
        {
            var btn = new Button { Text = label, CustomMinimumSize = new Vector2(46, 24), FocusMode = FocusModeEnum.None };
            btn.Pressed += () => Session?.SendText(seq);
            row.AddChild(btn);
        }

        public void OpenForDevice(PlacedDeviceNode device)
        {
            _device = device;
            if (_device?.Data == null || _device.VtTerminal == null) return;

            _syncingUi = true;
            _titleLabel.Text = _device.CatalogEntry.DisplayName;
            _hostEdit.Text = string.IsNullOrWhiteSpace(_device.Data.Host) ? "127.0.0.1" : _device.Data.Host;
            _portEdit.Text = (_device.Data.Port > 0 ? _device.Data.Port : 23).ToString();

            bool isVt220 = _device.CatalogEntry.ModelType == DeviceModelType.TerminalVt220;
            _vt220ToggleBtn.Visible = isVt220;
            if (!isVt220) _vt220ExtRow.Visible = false;

            int pId = (int)_device.VtTerminal.CrtRenderer.Phosphor;
            for (int i = 0; i < _phosphorOpt.ItemCount; i++)
            {
                if (_phosphorOpt.GetItemId(i) == pId) { _phosphorOpt.Select(i); break; }
            }

            _localEchoChk.ButtonPressed = Session.LocalEcho;
            _crLfChk.ButtonPressed = Session.SendCrLf;
            _bsModeChk.ButtonPressed = Session.BackspaceSendsBs;
            _syncingUi = false;

            RefreshSavedHostsDropdown();
            Visible = true;
            SyncUiState();

            if (_device.IsConnected)
            {
                var f = GetViewport()?.GuiGetFocusOwner();
                if (f != null) f.ReleaseFocus();
            }
        }

        private void SetColumns(int cols)
        {
            if (Session == null) return;
            Session.SetColumnMode(cols);
            if (_device?.VtTerminal != null && Session.IsConnected)
                _device.VtTerminal.CrtRenderer.Render(Session, true);
            SyncUiState();
        }

        private string BuildCanonicalSpec()
        {
            string h = _hostEdit.Text.Trim();
            if (string.IsNullOrEmpty(h)) return "";
            int p = int.TryParse(_portEdit.Text.Trim(), out int parsed) && parsed >= 1 && parsed <= 65535 ? parsed : 23;
            return $"{h}:{p}";
        }

        private void RefreshSavedHostsDropdown()
        {
            _savedConnOpt.Clear();
            _savedConnOpt.AddItem("— Select saved host —", 0);
            var list = _roomManager?.Layout?.SavedTerminalConnections;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                    _savedConnOpt.AddItem(list[i], i + 1);
            }
            _savedConnOpt.Select(0);
            _removeSavedBtn.Disabled = list == null || list.Count == 0;
        }

        private void OnSavedHostSelected(long index)
        {
            if (index <= 0) return;
            string spec = _savedConnOpt.GetItemText((int)index);
            TerminalSessionModal.ParseConnectionInputs(spec, 23, "", out string host, out int port, out _);
            _hostEdit.Text = host;
            _portEdit.Text = port.ToString();
        }

        private void OnRemoveSavedHost()
        {
            int idx = _savedConnOpt.Selected;
            if (idx <= 0) return;
            string spec = _savedConnOpt.GetItemText(idx);
            _roomManager?.RemoveSavedTerminalConnection(spec);
            RefreshSavedHostsDropdown();
        }

        private async Task ConnectCurrentAsync()
        {
            if (_device?.Data == null || _device.VtTerminal == null) return;
            string host = _hostEdit.Text.Trim();
            if (string.IsNullOrEmpty(host)) host = "127.0.0.1";
            if (!int.TryParse(_portEdit.Text.Trim(), out int port) || port < 1 || port > 65535)
                port = 23;

            _device.Data.Host = host;
            _device.Data.Port = port;
            _roomManager?.SaveActiveLayout();

            if (_saveOnConnectCheck.ButtonPressed)
            {
                _roomManager?.AddSavedTerminalConnection($"{host}:{port}");
                RefreshSavedHostsDropdown();
            }

            _setupStatusBoxLabel.Text = $"Connecting to {host}:{port}...";
            bool ok = await _device.ConnectAsync();
            if (!ok)
                _setupStatusBoxLabel.Text = _device.VtTerminal.StatusText;

            SyncUiState();
            if (ok)
            {
                var f = GetViewport()?.GuiGetFocusOwner();
                if (f != null) f.ReleaseFocus();
            }
        }

        private void SyncUiState()
        {
            if (_device?.VtTerminal == null || Session == null) return;
            bool conn = _device.IsConnected;

            _setupView.Visible = !conn;
            _liveCrtView.Visible = conn;
            _disconnectBtn.Disabled = !conn;
            _breakBtn.Disabled = !conn;
            _pasteBtn.Disabled = !conn;

            _statusLabel.Text = _device.VtTerminal.StatusText;
            _statusLabel.AddThemeColorOverride("font_color",
                conn ? new Color(0.45f, 0.95f, 0.55f) :
                _device.IsConnecting ? new Color(1.0f, 0.80f, 0.35f) :
                new Color(0.75f, 0.80f, 0.86f));

            bool is132 = Session.Cols == 132;
            if (is132)
            {
                _col132Btn.AddThemeStyleboxOverride("normal", _activeBlueStyle);
                _col80Btn.RemoveThemeStyleboxOverride("normal");
            }
            else
            {
                _col80Btn.AddThemeStyleboxOverride("normal", _activeBlueStyle);
                _col132Btn.RemoveThemeStyleboxOverride("normal");
            }

            if (conn)
                _crtRect.Texture = _device.VtTerminal.CrtRenderer.Texture;
        }

        public override void _Process(double delta)
        {
            if (!Visible || _device?.VtTerminal == null) return;
            bool conn = _device.IsConnected;
            if (conn != _liveCrtView.Visible)
                SyncUiState();
            else if (conn && _crtRect.Texture != _device.VtTerminal.CrtRenderer.Texture)
                _crtRect.Texture = _device.VtTerminal.CrtRenderer.Texture;
        }

        public override void _Input(InputEvent @event)
        {
            if (!Visible || _device?.VtTerminal == null) return;

            if (@event is InputEventKey key && key.Pressed)
            {
                if (key.Keycode == Key.Escape)
                {
                    CloseRequested?.Invoke();
                    GetViewport().SetInputAsHandled();
                    return;
                }

                if (!_device.IsConnected || Session == null) return;

                var focus = GetViewport().GuiGetFocusOwner();
                if (focus is LineEdit || focus is TextEdit) return;

                if (HandleVtKeyEvent(Session, key))
                {
                    MainframeAudioSynth.PlayKeyClick(this, _device.CatalogEntry.ModelType);
                    GetViewport().SetInputAsHandled();
                }
            }
        }

        /// <summary>
        /// Translates Godot keyboard events into authentic DEC VT100 / VT220 escape sequences.
        /// Shared between the 2D VtTerminalModal and the 3D Terminal3DFocusOverlay.
        /// </summary>
        public static bool HandleVtKeyEvent(VtSession session, InputEventKey key)
        {
            if (session == null || !session.IsConnected) return false;

            // Clipboard shortcuts
            if (key.CtrlPressed && key.ShiftPressed && key.Keycode == Key.C)
            {
                DisplayServer.ClipboardSet(session.ExtractScreenText());
                return true;
            }
            if (key.CtrlPressed && key.ShiftPressed && key.Keycode == Key.V)
            {
                string clip = DisplayServer.ClipboardGet();
                if (!string.IsNullOrEmpty(clip))
                    session.SendText(clip.Replace("\r\n", "\r").Replace("\n", "\r"));
                return true;
            }

            // Ctrl+A .. Ctrl+Z -> 0x01 .. 0x1A, Ctrl+[ -> ESC (0x1B)
            if (key.CtrlPressed && !key.AltPressed)
            {
                if (key.Keycode >= Key.A && key.Keycode <= Key.Z)
                {
                    byte ctrlByte = (byte)(1 + (key.Keycode - Key.A));
                    session.SendRaw(new[] { ctrlByte });
                    return true;
                }
                if (key.Keycode == Key.Bracketleft)
                {
                    session.SendRaw(new byte[] { 0x1B });
                    return true;
                }
            }

            string arrowPrefix = session.AppCursorKeys ? "\x1bO" : "\x1b[";
            switch (key.Keycode)
            {
                case Key.Enter:
                case Key.KpEnter:
                    session.SendEnter();
                    return true;
                case Key.Backspace:
                    session.SendBackspace();
                    return true;
                case Key.Tab:
                    session.SendRaw(new byte[] { 0x09 });
                    return true;
                case Key.Up:
                    session.SendText(arrowPrefix + "A");
                    return true;
                case Key.Down:
                    session.SendText(arrowPrefix + "B");
                    return true;
                case Key.Right:
                    session.SendText(arrowPrefix + "C");
                    return true;
                case Key.Left:
                    session.SendText(arrowPrefix + "D");
                    return true;
                case Key.Home:
                    session.SendText("\x1b[1~");
                    return true;
                case Key.Insert:
                    session.SendText("\x1b[2~");
                    return true;
                case Key.Delete:
                    session.SendText("\x1b[3~");
                    return true;
                case Key.End:
                    session.SendText("\x1b[4~");
                    return true;
                case Key.Pageup:
                    session.SendText("\x1b[5~");
                    return true;
                case Key.Pagedown:
                    session.SendText("\x1b[6~");
                    return true;
                case Key.F1: session.SendText("\x1bOP"); return true; // PF1
                case Key.F2: session.SendText("\x1bOQ"); return true; // PF2
                case Key.F3: session.SendText("\x1bOR"); return true; // PF3
                case Key.F4: session.SendText("\x1bOS"); return true; // PF4
                case Key.F5: session.SendText("\x1b[15~"); return true;
                case Key.F6: session.SendText("\x1b[17~"); return true;
                case Key.F7: session.SendText("\x1b[18~"); return true;
                case Key.F8: session.SendText("\x1b[19~"); return true;
                case Key.F9: session.SendText("\x1b[20~"); return true;
                case Key.F10: session.SendText("\x1b[21~"); return true;
                case Key.F11: session.SendText("\x1b[23~"); return true;
                case Key.F12: session.SendText("\x1b[24~"); return true;
            }

            if (!key.CtrlPressed && !key.AltPressed && key.Unicode >= 32 && key.Unicode <= 126)
            {
                session.SendText(((char)key.Unicode).ToString());
                return true;
            }

            return false;
        }
    }
}
