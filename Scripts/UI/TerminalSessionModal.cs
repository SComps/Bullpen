using System;
using System.IO;
using System.Threading.Tasks;
using BullPen.Core;
using BullPen.Devices;
using BullPen.Room;
using Godot;
using j3270;

namespace BullPen.UI
{
    /// <summary>
    /// IBM 3279 / 3179G Terminal UI matching E:\ComputerRoom's ComputerRoomUiController.Terminal.cs:
    /// - Top toolbar: Disconnect/Reconnect, Model buttons (M2 24x80, M3 32x80, M4 43x80, M5 27x132),
    ///   Style buttons (3278, 3279, 3472), IND$FILE, Copy, Paste, Focus 3D, Close
    /// - When unconnected: ComputerRoom's TN3270 Connection Setup with Saved Host Directory dropdown,
    ///   Host / Port (plain text) / optional LU, Save on Connect, Save to List, Remove, and Connect
    /// - When connected: Live CRT display + full 3270 AID / PF1-PF24 bar
    /// </summary>
    public partial class TerminalSessionModal : PanelContainer
    {
        private static readonly string[] ModelKeys = { "Mod2", "Mod3", "Mod4", "Mod5" };
        private static readonly string[] ModelShortLabels = { "M2 24x80", "M3 32x80", "M4 43x80", "M5 27x132" };
        private static readonly string[] StyleKeys = { "3278", "3279", "3472" };

        private RoomManager _roomManager;
        private PlacedDeviceNode _device;

        private StyleBoxFlat _activeBlueStyle;
        private StyleBoxFlat _disconnectRedStyle;
        private StyleBoxFlat _connectGreenStyle;
        private StyleBoxFlat _insActiveStyle;

        private Label _titleLabel;
        private Label _statusLabel;
        private Button _disconnectBtn;
        private Button _reconnectBtn;
        private Button _indFileBtn;
        private Button _copyBtn;
        private Button _pasteBtn;
        private readonly Button[] _modelBtns = new Button[4];
        private readonly Button[] _styleBtns = new Button[3];

        // IND$FILE Drawer
        private PanelContainer _indFileDrawer;
        private OptionButton _ftDirOpt;
        private OptionButton _ftHostTypeOpt;
        private OptionButton _ftModeOpt;
        private LineEdit _ftLocalEdit;
        private LineEdit _ftHostDsnEdit;
        private Label _ftStatusLabel;

        // Unconnected Setup Panel (matches ComputerRoom DrawUnconnectedUserTerminalSetup)
        private VBoxContainer _setupView;
        private OptionButton _savedConnOpt;
        private Button _removeSavedBtn;
        private LineEdit _hostEdit;
        private LineEdit _portEdit;
        private LineEdit _luEdit;
        private Label _canonicalPreviewLabel;
        private CheckBox _saveOnConnectCheck;
        private Button _setupConnectBtn;
        private Label _setupStatusBoxLabel;

        // Connected Live CRT Panel
        private VBoxContainer _liveCrtView;
        private TextureRect _crtRect;
        private Button _insBtn;
        private Button _pfToggleBtn;
        private readonly Button[] _pfButtons = new Button[12];
        private bool _showPf13To24;
        private bool _syncingUi;

        public event Action CloseRequested;
        public event Action<PlacedDeviceNode> Focus3DRequested;

        public void Initialize(RoomManager roomManager)
        {
            _roomManager = roomManager;
            _activeBlueStyle = UiThemeFactory.MakeAccentButton(new Color(0.20f, 0.48f, 0.82f), new Color(0.45f, 0.78f, 1.0f));
            _disconnectRedStyle = UiThemeFactory.MakeAccentButton(new Color(0.68f, 0.22f, 0.20f), new Color(0.95f, 0.42f, 0.38f));
            _connectGreenStyle = UiThemeFactory.MakeAccentButton(new Color(0.16f, 0.54f, 0.30f), new Color(0.32f, 0.88f, 0.52f));
            _insActiveStyle = UiThemeFactory.MakeAccentButton(new Color(0.72f, 0.52f, 0.12f), new Color(1.0f, 0.82f, 0.30f));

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

        private J3270Session Session => _device?.Terminal?.Session;

        private void BuildUi()
        {
            var root = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            root.AddThemeConstantOverride("separation", 6);
            AddChild(root);

            // Header bar
            var hdrRow = new HBoxContainer();
            hdrRow.AddThemeConstantOverride("separation", 8);
            root.AddChild(hdrRow);

            _titleLabel = new Label { Text = "IBM 3279 COLOR DISPLAY", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _titleLabel.AddThemeFontSizeOverride("font_size", 16);
            _titleLabel.AddThemeColorOverride("font_color", new Color(0.55f, 0.85f, 1.0f));
            hdrRow.AddChild(_titleLabel);

            _statusLabel = new Label { Text = "Offline", CustomMinimumSize = new Vector2(260, 0), HorizontalAlignment = HorizontalAlignment.Right, ClipText = true };
            hdrRow.AddChild(_statusLabel);

            var focus3dBtn = new Button { Text = "Focus 3D Screen (Y / T)", CustomMinimumSize = new Vector2(165, 26) };
            focus3dBtn.AddThemeStyleboxOverride("normal", _activeBlueStyle);
            focus3dBtn.Pressed += () =>
            {
                var dev = _device;
                if (dev != null) Focus3DRequested?.Invoke(dev);
            };
            hdrRow.AddChild(focus3dBtn);

            var closeBtn = new Button { Text = "Close (Esc)", CustomMinimumSize = new Vector2(96, 26) };
            closeBtn.Pressed += () => CloseRequested?.Invoke();
            hdrRow.AddChild(closeBtn);

            // ComputerRoom Toolbar Row: Disconnect/Reconnect | Model M2-M5 | Style 3278/3279/3472 | IND$FILE | Copy/Paste
            var toolRow = new HBoxContainer();
            toolRow.AddThemeConstantOverride("separation", 5);
            root.AddChild(toolRow);

            _disconnectBtn = new Button { Text = "Disconnect", CustomMinimumSize = new Vector2(92, 26), Visible = false };
            _disconnectBtn.AddThemeStyleboxOverride("normal", _disconnectRedStyle);
            _disconnectBtn.Pressed += () =>
            {
                _device?.Disconnect();
                SyncConnectionStateUi();
            };
            toolRow.AddChild(_disconnectBtn);

            _reconnectBtn = new Button { Text = "Reconnect", CustomMinimumSize = new Vector2(88, 26), Visible = false };
            _reconnectBtn.Pressed += OnReconnectPressed;
            toolRow.AddChild(_reconnectBtn);

            toolRow.AddChild(new Label { Text = "Model:" });
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var mb = new Button { Text = ModelShortLabels[i], CustomMinimumSize = new Vector2(78, 26) };
                mb.AddThemeFontSizeOverride("font_size", 12);
                mb.Pressed += () => SwitchTerminalModel(ModelKeys[idx]);
                _modelBtns[i] = mb;
                toolRow.AddChild(mb);
            }

            toolRow.AddChild(new Label { Text = "  Style:" });
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var sb = new Button { Text = StyleKeys[i], CustomMinimumSize = new Vector2(48, 26) };
                sb.AddThemeFontSizeOverride("font_size", 12);
                sb.Pressed += () => SwitchTerminalStyle(StyleKeys[idx]);
                _styleBtns[i] = sb;
                toolRow.AddChild(sb);
            }

            toolRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

            _indFileBtn = new Button { Text = "IND$FILE", CustomMinimumSize = new Vector2(86, 26) };
            _indFileBtn.Pressed += () =>
            {
                _indFileDrawer.Visible = !_indFileDrawer.Visible;
                SyncConnectionStateUi();
            };
            toolRow.AddChild(_indFileBtn);

            _copyBtn = new Button { Text = "Copy", CustomMinimumSize = new Vector2(54, 26), Visible = false };
            _copyBtn.Pressed += () => { if (Session != null) DisplayServer.ClipboardSet(Session.Screen.ExtractScreenText()); };
            toolRow.AddChild(_copyBtn);

            _pasteBtn = new Button { Text = "Paste", CustomMinimumSize = new Vector2(54, 26), Visible = false };
            _pasteBtn.Pressed += () => { if (Session != null) Session.Screen.PasteText(DisplayServer.ClipboardGet()); };
            toolRow.AddChild(_pasteBtn);

            // Optional Collapsible IND$FILE Drawer
            BuildIndFileDrawer(root);

            // View A: Unconnected TN3270 Connection Setup (matches ComputerRoom)
            BuildUnconnectedSetupView(root);

            // View B: Connected Live 3270 CRT + AID/PF Key Bar
            BuildLiveCrtView(root);
        }

        private void BuildUnconnectedSetupView(VBoxContainer root)
        {
            _setupView = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _setupView.AddThemeConstantOverride("separation", 10);
            root.AddChild(_setupView);

            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeSectionCard(new Color(0.32f, 0.66f, 0.96f, 0.85f)));
            _setupView.AddChild(card);

            var vbox = new VBoxContainer();
            vbox.AddThemeConstantOverride("separation", 8);
            card.AddChild(vbox);

            var hdr = new Label { Text = "TN3270 Connection Setup & Saved Host Directory" };
            hdr.AddThemeFontSizeOverride("font_size", 14);
            hdr.AddThemeColorOverride("font_color", new Color(0.62f, 0.86f, 1.0f));
            vbox.AddChild(hdr);

            // Row 1: Saved Host Directory Dropdown + Remove
            var savedRow = new HBoxContainer();
            savedRow.AddThemeConstantOverride("separation", 8);
            vbox.AddChild(savedRow);

            savedRow.AddChild(new Label { Text = "Saved List:", CustomMinimumSize = new Vector2(84, 0) });
            _savedConnOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _savedConnOpt.ItemSelected += OnSavedConnectionSelected;
            savedRow.AddChild(_savedConnOpt);

            _removeSavedBtn = new Button { Text = "Remove", CustomMinimumSize = new Vector2(80, 26) };
            _removeSavedBtn.Pressed += OnRemoveSavedConnectionPressed;
            savedRow.AddChild(_removeSavedBtn);

            // Row 2: Host / Port / Optional LU
            var inputRow = new HBoxContainer();
            inputRow.AddThemeConstantOverride("separation", 8);
            vbox.AddChild(inputRow);

            inputRow.AddChild(new Label { Text = "Host:", CustomMinimumSize = new Vector2(44, 0) });
            _hostEdit = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = "hostname or lu@hostname:port", SelectAllOnFocus = true };
            _hostEdit.TextChanged += _ => UpdateCanonicalPreview();
            _hostEdit.TextSubmitted += txt => { _ = ConnectFromInputsAsync(); };
            inputRow.AddChild(_hostEdit);

            inputRow.AddChild(new Label { Text = "Port:" });
            _portEdit = new LineEdit { CustomMinimumSize = new Vector2(76, 0), PlaceholderText = "3270", SelectAllOnFocus = true };
            _portEdit.TextChanged += _ => UpdateCanonicalPreview();
            _portEdit.TextSubmitted += txt => { _ = ConnectFromInputsAsync(); };
            inputRow.AddChild(_portEdit);

            inputRow.AddChild(new Label { Text = "LU (optional):" });
            _luEdit = new LineEdit { CustomMinimumSize = new Vector2(125, 0), PlaceholderText = "optional", SelectAllOnFocus = true };
            _luEdit.TextChanged += _ => UpdateCanonicalPreview();
            _luEdit.TextSubmitted += txt => { _ = ConnectFromInputsAsync(); };
            inputRow.AddChild(_luEdit);

            // Row 3: Target preview + Save on Connect + Save to List + Connect
            var actRow = new HBoxContainer();
            actRow.AddThemeConstantOverride("separation", 8);
            vbox.AddChild(actRow);

            _canonicalPreviewLabel = new Label { Text = "Target: 127.0.0.1:3270", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _canonicalPreviewLabel.AddThemeColorOverride("font_color", new Color(0.84f, 0.92f, 1.0f));
            actRow.AddChild(_canonicalPreviewLabel);

            _saveOnConnectCheck = new CheckBox { Text = "Save on Connect", ButtonPressed = true };
            actRow.AddChild(_saveOnConnectCheck);

            var saveBtn = new Button { Text = "Save to List", CustomMinimumSize = new Vector2(100, 28) };
            saveBtn.Pressed += OnSaveConnectionPressed;
            actRow.AddChild(saveBtn);

            _setupConnectBtn = new Button { Text = "Connect", CustomMinimumSize = new Vector2(110, 28) };
            _setupConnectBtn.AddThemeStyleboxOverride("normal", _connectGreenStyle);
            _setupConnectBtn.Pressed += () => { _ = ConnectFromInputsAsync(); };
            actRow.AddChild(_setupConnectBtn);

            var tip = new Label { Text = "Tip: Enter Host / Port / optional LU separately, or paste lu@hostname:port (or hostname:port) into Host. Saved hosts are stored in your profile directory." };
            tip.AddThemeFontSizeOverride("font_size", 11);
            tip.AddThemeColorOverride("font_color", new Color(0.68f, 0.78f, 0.88f));
            vbox.AddChild(tip);

            // Status Info Panel (matches ComputerRoom's unconnected status readout)
            var statusCard = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            statusCard.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeSectionCard());
            _setupView.AddChild(statusCard);

            _setupStatusBoxLabel = new Label
            {
                Text = "",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            if (ResourceLoader.Exists("res://Assets/Fonts/ibmplexmono.ttf"))
            {
                var mono = ResourceLoader.Load<Font>("res://Assets/Fonts/ibmplexmono.ttf");
                if (mono != null) _setupStatusBoxLabel.AddThemeFontOverride("font", mono);
            }
            _setupStatusBoxLabel.AddThemeFontSizeOverride("font_size", 13);
            _setupStatusBoxLabel.AddThemeColorOverride("font_color", new Color(0.75f, 0.92f, 0.80f));
            statusCard.AddChild(_setupStatusBoxLabel);
        }

        private void BuildLiveCrtView(VBoxContainer root)
        {
            _liveCrtView = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
            _liveCrtView.AddThemeConstantOverride("separation", 5);
            root.AddChild(_liveCrtView);

            var crtFrame = new PanelContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            crtFrame.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeSectionCard(new Color(0.22f, 0.45f, 0.68f)));
            _liveCrtView.AddChild(crtFrame);

            _crtRect = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                FocusMode = FocusModeEnum.Click
            };
            _crtRect.GuiInput += OnCrtGuiInput;
            crtFrame.AddChild(_crtRect);

            // Single clean 3270 AID Key Bar
            var actRow = new HBoxContainer();
            actRow.AddThemeConstantOverride("separation", 3);
            _liveCrtView.AddChild(actRow);

            AddKeyBtn(actRow, "Enter", () => Session?.SendEnter(), accent: true);
            AddKeyBtn(actRow, "Clear", () => Session?.SendClear());
            AddKeyBtn(actRow, "Reset", () => Session?.Screen.ResetKeyboardLock());
            _insBtn = AddKeyBtn(actRow, "Ins", () => Session?.Screen.ToggleInsertMode());
            AddKeyBtn(actRow, "Tab", () => Session?.Screen.TabNext());
            AddKeyBtn(actRow, "ErEOF", () => Session?.Screen.EraseEof());
            AddKeyBtn(actRow, "Home", () => Session?.Screen.Home());
            AddKeyBtn(actRow, "PA1", () => Session?.SendPa(1));
            AddKeyBtn(actRow, "PA2", () => Session?.SendPa(2));
            AddKeyBtn(actRow, "PA3", () => Session?.SendPa(3));
            AddKeyBtn(actRow, "Attn", () => Session?.SendAttn());
            AddKeyBtn(actRow, "SysRq", () => Session?.SendSysReq());

            _pfToggleBtn = new Button { Text = "PF1-12", CustomMinimumSize = new Vector2(66, 26) };
            _pfToggleBtn.AddThemeFontSizeOverride("font_size", 11);
            _pfToggleBtn.Pressed += () =>
            {
                _showPf13To24 = !_showPf13To24;
                RefreshPfButtonLabels();
            };
            actRow.AddChild(_pfToggleBtn);

            for (int i = 0; i < 12; i++)
            {
                int idx = i;
                var b = new Button { Text = $"PF{i + 1}", SizeFlagsHorizontal = SizeFlags.ExpandFill };
                b.AddThemeFontSizeOverride("font_size", 11);
                b.Pressed += () =>
                {
                    Session?.SendPf((_showPf13To24 ? 13 : 1) + idx);
                    _crtRect?.GrabFocus();
                };
                _pfButtons[i] = b;
                actRow.AddChild(b);
            }
        }

        private void BuildIndFileDrawer(VBoxContainer parent)
        {
            _indFileDrawer = new PanelContainer { Visible = false };
            _indFileDrawer.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeSectionCard(new Color(0.95f, 0.72f, 0.22f, 0.85f)));
            parent.AddChild(_indFileDrawer);

            var vbox = new VBoxContainer();
            vbox.AddThemeConstantOverride("separation", 4);
            _indFileDrawer.AddChild(vbox);

            var r1 = new HBoxContainer();
            r1.AddThemeConstantOverride("separation", 6);
            vbox.AddChild(r1);

            r1.AddChild(new Label { Text = "IND$FILE:" });
            _ftDirOpt = new OptionButton { CustomMinimumSize = new Vector2(130, 0) };
            _ftDirOpt.AddItem("Receive (GET)");
            _ftDirOpt.AddItem("Send (PUT)");
            r1.AddChild(_ftDirOpt);

            _ftHostTypeOpt = new OptionButton { CustomMinimumSize = new Vector2(76, 0) };
            _ftHostTypeOpt.AddItem("TSO");
            _ftHostTypeOpt.AddItem("CMS");
            _ftHostTypeOpt.AddItem("CICS");
            r1.AddChild(_ftHostTypeOpt);

            _ftModeOpt = new OptionButton { CustomMinimumSize = new Vector2(125, 0) };
            _ftModeOpt.AddItem("ASCII + CRLF");
            _ftModeOpt.AddItem("Binary");
            r1.AddChild(_ftModeOpt);

            r1.AddChild(new Label { Text = "Host DSN:" });
            _ftHostDsnEdit = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = "e.g. 'USER.DATA.TXT'" };
            r1.AddChild(_ftHostDsnEdit);

            var r2 = new HBoxContainer();
            r2.AddThemeConstantOverride("separation", 6);
            vbox.AddChild(r2);

            r2.AddChild(new Label { Text = "Local File:" });
            string defaultTransferPath = Path.Combine(ProfileManager.ActiveProfileDirectory, "Transfers", "host_file.txt");
            _ftLocalEdit = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill, Text = defaultTransferPath };
            r2.AddChild(_ftLocalEdit);

            var startBtn = new Button { Text = "Start Transfer", CustomMinimumSize = new Vector2(115, 26) };
            startBtn.AddThemeStyleboxOverride("normal", _connectGreenStyle);
            startBtn.Pressed += OnStartIndFileTransfer;
            r2.AddChild(startBtn);

            var cancelBtn = new Button { Text = "Cancel", CustomMinimumSize = new Vector2(72, 26) };
            cancelBtn.Pressed += () => Session?.FileTransfer?.Cancel();
            r2.AddChild(cancelBtn);

            _ftStatusLabel = new Label { Text = "IND$FILE: Idle (position cursor at TSO READY / CMS prompt before starting)", ClipText = true };
            _ftStatusLabel.AddThemeColorOverride("font_color", new Color(0.85f, 0.92f, 1.0f));
            vbox.AddChild(_ftStatusLabel);
        }

        private void OnStartIndFileTransfer()
        {
            if (Session?.FileTransfer == null || !_device.IsConnected)
            {
                _ftStatusLabel.Text = "IND$FILE: Connect to host first.";
                return;
            }
            string localPath = (_ftLocalEdit.Text ?? "").Trim();
            string hostDsn = (_ftHostDsnEdit.Text ?? "").Trim();
            if (string.IsNullOrEmpty(localPath) || string.IsNullOrEmpty(hostDsn))
            {
                _ftStatusLabel.Text = "IND$FILE: Both Local File and Host DSN are required.";
                return;
            }
            string dir = Path.GetDirectoryName(localPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var cfg = new FTConfig
            {
                Direction = _ftDirOpt.Selected == 1 ? FTConfig.TransferDirection.Send : FTConfig.TransferDirection.Receive,
                HostType = _ftHostTypeOpt.Selected switch
                {
                    1 => FTConfig.HostSystem.Cms,
                    2 => FTConfig.HostSystem.Cics,
                    _ => FTConfig.HostSystem.Tso
                },
                Mode = _ftModeOpt.Selected == 1 ? FTConfig.TransferMode.Binary : FTConfig.TransferMode.Ascii,
                CrHandling = _ftModeOpt.Selected == 1 ? FTConfig.CrAction.Keep : FTConfig.CrAction.Remove,
                LocalFilename = localPath,
                HostFilename = hostDsn,
                Exists = FTConfig.ExistAction.Replace
            };
            string err = Session.FileTransfer.StartTransfer(cfg);
            _ftStatusLabel.Text = string.IsNullOrEmpty(err)
                ? $"IND$FILE: {Session.FileTransfer.StatusMessage}"
                : $"IND$FILE Error: {err}";
        }

        private Button AddKeyBtn(HBoxContainer row, string text, Action onPress, bool accent = false)
        {
            var b = new Button { Text = text, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            b.AddThemeFontSizeOverride("font_size", 11);
            if (accent)
                b.AddThemeStyleboxOverride("normal", _connectGreenStyle);
            b.Pressed += () =>
            {
                onPress?.Invoke();
                _crtRect?.GrabFocus();
            };
            row.AddChild(b);
            return b;
        }

        private void RefreshPfButtonLabels()
        {
            _pfToggleBtn.Text = _showPf13To24 ? "PF13-24" : "PF1-12";
            for (int i = 0; i < 12; i++)
                _pfButtons[i].Text = $"PF{(_showPf13To24 ? 13 : 1) + i}";
        }

        public void OpenForDevice(PlacedDeviceNode device)
        {
            _device = device;
            if (_device?.Data == null || _device.Terminal == null) return;

            var rec = _device.Data;
            _titleLabel.Text = _device.CatalogEntry.DisplayName;
            _hostEdit.Text = rec.Host ?? "127.0.0.1";
            _portEdit.Text = (rec.Port > 0 ? rec.Port : 3270).ToString();
            _luEdit.Text = rec.LuName ?? "";

            RefreshSavedConnectionsDropdown();
            UpdateCanonicalPreview();
            Visible = true;
            _crtRect.Texture = _device.Terminal.CrtRenderer.Texture;
            SyncConnectionStateUi();
            if (_device.IsConnected)
                _crtRect.GrabFocus();
        }

        private void RefreshSavedConnectionsDropdown()
        {
            _syncingUi = true;
            _savedConnOpt.Clear();
            var list = _roomManager?.Layout?.SavedTerminalConnections;
            if (list == null || list.Count == 0)
            {
                _savedConnOpt.AddItem("(No saved connections — enter Host & Port below)");
                _savedConnOpt.Selected = 0;
                _removeSavedBtn.Disabled = true;
            }
            else
            {
                int fallbackPort = int.TryParse(_portEdit.Text.Trim(), out int p) && p >= 1 && p <= 65535 ? p : 3270;
                ParseConnectionInputs(_hostEdit.Text, fallbackPort, _luEdit.Text, out string h, out int prt, out string lu);
                string currentCanon = FormatCanonical(h, prt, lu);
                int selIdx = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    _savedConnOpt.AddItem(list[i]);
                    if (string.Equals(list[i], currentCanon, StringComparison.OrdinalIgnoreCase))
                        selIdx = i;
                }
                _savedConnOpt.Selected = selIdx;
                _removeSavedBtn.Disabled = false;
            }
            _syncingUi = false;
        }

        private void OnSavedConnectionSelected(long idx)
        {
            if (_syncingUi) return;
            var list = _roomManager?.Layout?.SavedTerminalConnections;
            if (list == null || idx < 0 || idx >= list.Count) return;
            ParseConnectionInputs(list[(int)idx], 3270, "", out string host, out int port, out string lu);
            _hostEdit.Text = host;
            _portEdit.Text = port.ToString();
            _luEdit.Text = lu;
            UpdateCanonicalPreview();
        }

        private void UpdateCanonicalPreview()
        {
            int fallbackPort = int.TryParse(_portEdit.Text.Trim(), out int p) && p >= 1 && p <= 65535 ? p : 3270;
            ParseConnectionInputs(_hostEdit.Text, fallbackPort, _luEdit.Text, out string host, out int port, out string lu);
            string canon = FormatCanonical(host, port, lu);
            _canonicalPreviewLabel.Text = $"Target: {canon}";
        }

        private void OnSaveConnectionPressed()
        {
            int fallbackPort = int.TryParse(_portEdit.Text.Trim(), out int p) && p >= 1 && p <= 65535 ? p : 3270;
            ParseConnectionInputs(_hostEdit.Text, fallbackPort, _luEdit.Text, out string host, out int port, out string lu);
            _hostEdit.Text = host;
            _portEdit.Text = port.ToString();
            _luEdit.Text = lu;
            _roomManager.AddSavedTerminalConnection(FormatCanonical(host, port, lu));
            RefreshSavedConnectionsDropdown();
            UpdateCanonicalPreview();
        }

        private void OnRemoveSavedConnectionPressed()
        {
            var list = _roomManager?.Layout?.SavedTerminalConnections;
            if (list == null || _savedConnOpt.Selected < 0 || _savedConnOpt.Selected >= list.Count) return;
            _roomManager.RemoveSavedTerminalConnection(list[_savedConnOpt.Selected]);
            RefreshSavedConnectionsDropdown();
        }

        private async void SwitchTerminalModel(string modelKey)
        {
            if (_device?.Data == null) return;
            _roomManager.UpdateDeviceConnection(_device.Data.Id, _device.Data.Host, _device.Data.Port, _device.Data.LuName, modelKey, _device.Data.AutoConnect);
            RoomLayoutData.GetTerminalDimensions(modelKey, out int rows, out int cols);
            Session?.SetTerminalModel(rows, cols);
            SyncConnectionStateUi();
            if (_device.IsConnected)
            {
                _device.Disconnect();
                await _device.ConnectAsync();
                SyncConnectionStateUi();
            }
            if (_device.IsConnected) _crtRect?.GrabFocus();
        }

        private void SwitchTerminalStyle(string styleKey)
        {
            if (_device?.Data == null) return;
            if (_roomManager.ChangeDeviceModel(_device.Data.Id, styleKey))
            {
                _titleLabel.Text = _device.CatalogEntry.DisplayName;
                SyncConnectionStateUi();
            }
            if (_device.IsConnected) _crtRect?.GrabFocus();
        }

        private async void OnReconnectPressed()
        {
            if (_device?.Terminal == null) return;
            if (_device.IsConnected)
                _device.Disconnect();
            await ConnectFromInputsAsync();
        }

        private async Task ConnectFromInputsAsync()
        {
            if (_device?.Terminal == null) return;
            int fallbackPort = int.TryParse(_portEdit.Text.Trim(), out int parsedPort) && parsedPort >= 1 && parsedPort <= 65535
                ? parsedPort
                : 3270;
            ParseConnectionInputs(_hostEdit.Text, fallbackPort, _luEdit.Text, out string host, out int port, out string lu);
            _hostEdit.Text = host;
            _portEdit.Text = port.ToString();
            _luEdit.Text = lu;

            if (_saveOnConnectCheck.ButtonPressed)
            {
                _roomManager.AddSavedTerminalConnection(FormatCanonical(host, port, lu));
                RefreshSavedConnectionsDropdown();
            }

            _roomManager.UpdateDeviceConnection(_device.Data.Id, host, port, lu, _device.Data.TerminalModel, _device.Data.AutoConnect);
            _setupConnectBtn.Disabled = true;
            _setupConnectBtn.Text = "Connecting...";
            await _device.ConnectAsync();
            _setupConnectBtn.Disabled = false;
            _setupConnectBtn.Text = "Connect";
            SyncConnectionStateUi();
            if (_device.IsConnected)
                _crtRect.GrabFocus();
        }

        private void SyncConnectionStateUi()
        {
            if (_device == null || _device.Terminal == null) return;
            bool conn = _device.IsConnected;

            _disconnectBtn.Visible = conn;
            _reconnectBtn.Visible = conn;
            _reconnectBtn.Disabled = _device.IsConnecting;
            _copyBtn.Visible = conn;
            _pasteBtn.Visible = conn;

            _setupView.Visible = !conn;
            _liveCrtView.Visible = conn;

            _statusLabel.Text = _device.Terminal.StatusText;
            _statusLabel.AddThemeColorOverride("font_color",
                conn ? new Color(0.45f, 0.95f, 0.55f) : new Color(0.95f, 0.72f, 0.35f));

            if (conn)
                _crtRect.Texture = _device.Terminal.CrtRenderer.Texture;
            else
            {
                int fallbackPort = int.TryParse(_portEdit.Text.Trim(), out int p) && p >= 1 && p <= 65535 ? p : 3270;
                ParseConnectionInputs(_hostEdit.Text, fallbackPort, _luEdit.Text, out string h, out int prt, out string lu);
                string canon = FormatCanonical(h, prt, lu);
                _setupStatusBoxLabel.Text =
                    $"  j3270 — IBM 3279 / 3179G COLOR GRAPHICS DISPLAY STATION (UNCONNECTED)\n" +
                    $"  =====================================================================\n" +
                    $"  Terminal Model : {_device.Data.TerminalModel} ({_device.CatalogEntry.DisplayName})\n" +
                    $"  Target         : {canon}\n" +
                    $"  Status         : {_device.Terminal.StatusText}\n" +
                    $"  Saved Hosts    : {ProfileManager.ActiveSavedHostsPath}\n\n" +
                    $"  Choose a saved host from the Saved List dropdown above or enter Host, Port,\n" +
                    $"  and optional LU name, select your terminal model (M2-M5), then click Connect.";
            }

            // Clear unmistakable blue highlight on active Model & Style buttons (matches ComputerRoom)
            for (int i = 0; i < 4; i++)
            {
                bool sel = string.Equals(ModelKeys[i], _device.Data.TerminalModel, StringComparison.OrdinalIgnoreCase);
                if (sel) _modelBtns[i].AddThemeStyleboxOverride("normal", _activeBlueStyle);
                else _modelBtns[i].RemoveThemeStyleboxOverride("normal");
            }
            for (int i = 0; i < 3; i++)
            {
                bool sel = string.Equals(StyleKeys[i], _device.Data.ModelKey, StringComparison.OrdinalIgnoreCase);
                if (sel) _styleBtns[i].AddThemeStyleboxOverride("normal", _activeBlueStyle);
                else _styleBtns[i].RemoveThemeStyleboxOverride("normal");
            }

            if (_insBtn != null && Session != null)
            {
                if (Session.Screen.InsertMode) _insBtn.AddThemeStyleboxOverride("normal", _insActiveStyle);
                else _insBtn.RemoveThemeStyleboxOverride("normal");
            }

            if (Session?.FileTransfer != null)
            {
                bool ftActive = Session.FileTransfer.IsTransferActive;
                _indFileBtn.Text = ftActive ? "IND$FILE (ACTIVE)" : "IND$FILE";
                if (ftActive) _indFileBtn.AddThemeStyleboxOverride("normal", _connectGreenStyle);
                else if (_indFileDrawer.Visible) _indFileBtn.AddThemeStyleboxOverride("normal", _activeBlueStyle);
                else _indFileBtn.RemoveThemeStyleboxOverride("normal");
                if (_indFileDrawer.Visible)
                    _ftStatusLabel.Text = $"IND$FILE: {Session.FileTransfer.StatusMessage}";
            }
        }

        public override void _Process(double delta)
        {
            if (!Visible || _device?.Terminal == null) return;
            SyncConnectionStateUi();
        }

        private void OnCrtGuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            {
                _crtRect.GrabFocus();
                if (Session == null || _crtRect.Texture == null) return;

                Vector2 texSize = _crtRect.Texture.GetSize();
                Vector2 rectSize = _crtRect.Size;
                if (texSize.X <= 0 || texSize.Y <= 0 || rectSize.X <= 0 || rectSize.Y <= 0) return;

                float scale = Mathf.Min(rectSize.X / texSize.X, rectSize.Y / texSize.Y);
                Vector2 drawn = texSize * scale;
                Vector2 offset = (rectSize - drawn) * 0.5f;

                float normX = (mb.Position.X - offset.X) / drawn.X;
                float normYTotal = (mb.Position.Y - offset.Y) / drawn.Y;
                if (normX < 0f || normX > 1f || normYTotal < 0f || normYTotal > 1f) return;

                int rows = Math.Max(24, Session.Screen.Rows);
                float bodyFrac = (float)rows / (rows + 1f);
                float normY = Mathf.Clamp(normYTotal / bodyFrac, 0f, 1f);
                Session.HandleScreenPointerClick(normX, normY, 1, transmitGraphicPick: false, shift: mb.ShiftPressed, ctrl: mb.CtrlPressed);
            }
        }

        public override void _Input(InputEvent @event)
        {
            if (!Visible) return;

            var focus = GetViewport()?.GuiGetFocusOwner();
            bool typingInField = focus == _hostEdit || focus == _portEdit || focus == _luEdit ||
                                 focus == _ftLocalEdit || focus == _ftHostDsnEdit;

            if (@event is InputEventKey key && key.Pressed)
            {
                if (key.Keycode == Key.Escape)
                {
                    if (typingInField && _device != null && _device.IsConnected)
                        _crtRect?.GrabFocus();
                    else
                        CloseRequested?.Invoke();
                    GetViewport().SetInputAsHandled();
                    return;
                }

                if (typingInField || Session == null || !_device.IsConnected) return;

                if (HandleTerminalKeyEvent(Session, key))
                {
                    MainframeAudioSynth.PlayKeyClick(this, _device.CatalogEntry.ModelType);
                    GetViewport().SetInputAsHandled();
                }
            }
        }

        public static bool HandleTerminalKeyEvent(J3270Session session, InputEventKey key)
        {
            if (session == null || key == null) return false;

            if (key.AltPressed)
            {
                if (key.Keycode == Key.C) { session.SendClear(); return true; }
                if (key.Keycode == Key.R) { session.Screen.ResetKeyboardLock(); return true; }
                if (key.Keycode == Key.S) { session.SendSysReq(); return true; }
                if (key.Keycode == Key.Key1) { session.SendPa(1); return true; }
                if (key.Keycode == Key.Key2) { session.SendPa(2); return true; }
                if (key.Keycode == Key.Key3) { session.SendPa(3); return true; }
            }

            if (key.CtrlPressed)
            {
                if (key.Keycode == Key.R) { session.Screen.ResetKeyboardLock(); return true; }
                if (key.Keycode == Key.L) { session.SendClear(); return true; }
                if (key.Keycode == Key.V) { session.Screen.PasteText(DisplayServer.ClipboardGet()); return true; }
                if (key.Keycode == Key.C) { DisplayServer.ClipboardSet(session.Screen.ExtractScreenText()); return true; }
            }

            switch (key.Keycode)
            {
                case Key.Enter:
                case Key.KpEnter:
                    session.SendEnter();
                    return true;
                case Key.Backspace:
                    session.Screen.Backspace();
                    return true;
                case Key.Delete:
                    session.Screen.DeleteChar();
                    return true;
                case Key.Tab:
                    if (key.ShiftPressed) session.Screen.BackTab();
                    else session.Screen.TabNext();
                    return true;
                case Key.Up:
                    session.Screen.MoveCursor(-1, 0);
                    return true;
                case Key.Down:
                    session.Screen.MoveCursor(1, 0);
                    return true;
                case Key.Left:
                    session.Screen.MoveCursor(0, -1);
                    return true;
                case Key.Right:
                    session.Screen.MoveCursor(0, 1);
                    return true;
                case Key.Home:
                    session.Screen.Home();
                    return true;
                case Key.End:
                    session.Screen.EraseEof();
                    return true;
                case Key.Insert:
                    session.Screen.ToggleInsertMode();
                    return true;
                case Key.Pageup:
                    session.SendPf(7);
                    return true;
                case Key.Pagedown:
                    session.SendPf(8);
                    return true;
            }

            if (key.Keycode >= Key.F1 && key.Keycode <= Key.F12)
            {
                int pf = (int)(key.Keycode - Key.F1) + 1 + (key.ShiftPressed ? 12 : 0);
                session.SendPf(pf);
                return true;
            }

            if (!key.CtrlPressed && !key.AltPressed && key.Unicode >= 32 && key.Unicode <= 126)
            {
                session.Screen.TypeAsciiChar((char)key.Unicode);
                return true;
            }
            return false;
        }

        public static void ParseConnectionInputs(string rawHost, int fallbackPort, string rawLu, out string host, out int port, out string lu)
        {
            host = string.IsNullOrWhiteSpace(rawHost) ? "127.0.0.1" : rawHost.Trim();
            port = fallbackPort >= 1 && fallbackPort <= 65535 ? fallbackPort : 3270;
            lu = (rawLu ?? "").Trim();

            int atIdx = host.IndexOf('@');
            if (atIdx > 0 && atIdx < host.Length - 1)
            {
                string parsedLu = host.Substring(0, atIdx).Trim();
                if (!string.IsNullOrEmpty(parsedLu)) lu = parsedLu;
                host = host.Substring(atIdx + 1).Trim();
            }

            int colonIdx = host.LastIndexOf(':');
            if (colonIdx > 0 && colonIdx < host.Length - 1)
            {
                string portPart = host.Substring(colonIdx + 1).Trim();
                if (int.TryParse(portPart, out int parsedPort) && parsedPort >= 1 && parsedPort <= 65535)
                {
                    port = parsedPort;
                    host = host.Substring(0, colonIdx).Trim();
                }
            }
            if (string.IsNullOrWhiteSpace(host)) host = "127.0.0.1";
        }

        public static string FormatCanonical(string host, int port, string lu)
        {
            string h = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
            int p = port >= 1 && port <= 65535 ? port : 3270;
            string l = (lu ?? "").Trim();
            return string.IsNullOrEmpty(l) ? $"{h}:{p}" : $"{l}@{h}:{p}";
        }
    }
}
