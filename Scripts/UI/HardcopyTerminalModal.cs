using System;
using System.IO;
using System.Threading.Tasks;
using BullPen.Core;
using BullPen.Devices;
using BullPen.Room;
using Godot;

namespace BullPen.UI
{
    /// <summary>
    /// Interactive Hardcopy Printing Terminal Modal powering:
    /// - DECwriter III (LA120): 132-column continuous fanfold greenbar printing terminal
    /// - Teletype ASR-33: 80-column roll-paper printing terminal + live 8-channel Paper Tape Punch & Reader
    /// </summary>
    public partial class HardcopyTerminalModal : PanelContainer
    {
        private RoomManager _roomManager;
        private PlacedDeviceNode _device;

        private StyleBoxFlat _activeBlueStyle;
        private StyleBoxFlat _connectGreenStyle;
        private StyleBoxFlat _disconnectRedStyle;
        private StyleBoxFlat _punchOnStyle;

        private Label _titleLabel;
        private Label _statusLabel;
        private OptionButton _protoOpt;
        private LineEdit _hostEdit;
        private LineEdit _portEdit;
        private HBoxContainer _sshRow;
        private LineEdit _sshUserEdit;
        private LineEdit _sshPassEdit;
        private LineEdit _sshKeyEdit;
        private FileDialog _sshKeyDialog;
        private Button _connectBtn;
        private CheckBox _localModeChk;
        private CheckBox _localEchoChk;
        private CheckBox _uppercaseChk;
        private CheckBox _bsModeChk;

        private Label _rulerLabel;
        private TextEdit _paperView;
        private PanelContainer _greenbarFrame;
        private ScrollContainer _greenbarScroll;
        private DecwriterGreenbarCanvas _greenbarCanvas;
        private Button _tailBtn;
        private bool _followTail = true;
        private bool _programmaticScroll;
        private Label _feedbackLabel;

        // ASR-33 Paper Tape Panel
        private PanelContainer _tapePanel;
        private PaperTapeStripControl _tapeVisual;
        private Button _punchToggleBtn;
        private LineEdit _tapeSaveNameEdit;
        private OptionButton _savedTapesOpt;
        private CheckBox _tapeFastChk;
        private Button _tapeReadBtn;
        private Label _tapeStatusLabel;
        private FileDialog _browseTapeDialog;

        private int _lastBufVer = -1;
        private int _lastTapeVer = -1;
        private bool _syncingUi;

        public event Action CloseRequested;

        public void Initialize(RoomManager roomManager)
        {
            _roomManager = roomManager;
            _activeBlueStyle = UiThemeFactory.MakeAccentButton(new Color(0.20f, 0.48f, 0.82f), new Color(0.45f, 0.78f, 1.0f));
            _connectGreenStyle = UiThemeFactory.MakeAccentButton(new Color(0.16f, 0.54f, 0.30f), new Color(0.32f, 0.88f, 0.52f));
            _disconnectRedStyle = UiThemeFactory.MakeAccentButton(new Color(0.68f, 0.22f, 0.20f), new Color(0.95f, 0.42f, 0.38f));
            _punchOnStyle = UiThemeFactory.MakeAccentButton(new Color(0.76f, 0.52f, 0.12f), new Color(1.0f, 0.82f, 0.32f));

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

        private HardcopyTerminalRuntime Tty => _device?.Hardcopy;

        private void BuildUi()
        {
            var root = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            root.AddThemeConstantOverride("separation", 6);
            AddChild(root);

            // Header
            var hdr = new HBoxContainer();
            hdr.AddThemeConstantOverride("separation", 8);
            root.AddChild(hdr);

            _titleLabel = new Label { Text = "PRINTING TERMINAL", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _titleLabel.AddThemeFontSizeOverride("font_size", 16);
            _titleLabel.AddThemeColorOverride("font_color", new Color(0.55f, 0.85f, 1.0f));
            hdr.AddChild(_titleLabel);

            _statusLabel = new Label { Text = "Offline", CustomMinimumSize = new Vector2(260, 0), HorizontalAlignment = HorizontalAlignment.Right, ClipText = true };
            hdr.AddChild(_statusLabel);

            var closeBtn = new Button { Text = "Close (Esc)", CustomMinimumSize = new Vector2(96, 26) };
            closeBtn.Pressed += () => CloseRequested?.Invoke();
            hdr.AddChild(closeBtn);

            // Connection & Mode Toolbar
            var connRow = new HBoxContainer();
            connRow.AddThemeConstantOverride("separation", 6);
            root.AddChild(connRow);

            _protoOpt = new OptionButton { CustomMinimumSize = new Vector2(82, 26), FocusMode = FocusModeEnum.None };
            _protoOpt.AddItem("Telnet", 0);
            _protoOpt.AddItem("SSH", 1);
            _protoOpt.ItemSelected += idx =>
            {
                if (_syncingUi) return;
                bool useSsh = _protoOpt.GetItemId((int)idx) == 1;
                if (_sshRow != null) _sshRow.Visible = useSsh;
                string curPort = _portEdit.Text.Trim();
                if (useSsh && (curPort == "23" || string.IsNullOrEmpty(curPort)))
                    _portEdit.Text = "22";
                else if (!useSsh && (curPort == "22" || string.IsNullOrEmpty(curPort)))
                    _portEdit.Text = "23";
            };
            connRow.AddChild(_protoOpt);

            connRow.AddChild(new Label { Text = "Host:" });
            _hostEdit = new LineEdit { PlaceholderText = "127.0.0.1", CustomMinimumSize = new Vector2(140, 26) };
            _hostEdit.TextSubmitted += s => { _ = ToggleConnectAsync(); };
            connRow.AddChild(_hostEdit);

            connRow.AddChild(new Label { Text = "Port:" });
            _portEdit = new LineEdit { Text = "23", CustomMinimumSize = new Vector2(56, 26) };
            _portEdit.TextSubmitted += s => { _ = ToggleConnectAsync(); };
            connRow.AddChild(_portEdit);

            _connectBtn = new Button { Text = "Connect", CustomMinimumSize = new Vector2(92, 26) };
            _connectBtn.AddThemeStyleboxOverride("normal", _connectGreenStyle);
            _connectBtn.Pressed += () => _ = ToggleConnectAsync();
            connRow.AddChild(_connectBtn);

            _localModeChk = new CheckBox { Text = "LOCAL (Offline)" };
            _localModeChk.Toggled += on =>
            {
                if (_syncingUi || Tty == null) return;
                Tty.LocalMode = on;
                SyncStatus();
            };
            connRow.AddChild(_localModeChk);

            _localEchoChk = new CheckBox { Text = "Local Echo" };
            _localEchoChk.Toggled += on =>
            {
                if (!_syncingUi && Tty != null) Tty.LocalEcho = on;
            };
            connRow.AddChild(_localEchoChk);

            _uppercaseChk = new CheckBox { Text = "UPPERCASE" };
            _uppercaseChk.Toggled += on =>
            {
                if (!_syncingUi && Tty != null) Tty.UppercaseOnly = on;
            };
            connRow.AddChild(_uppercaseChk);

            _bsModeChk = new CheckBox { Text = "BS=^H", TooltipText = "Unchecked = DEC DEL/RUBOUT (0x7F); Checked = BS (0x08 / Ctrl-H)" };
            _bsModeChk.Toggled += on =>
            {
                if (!_syncingUi && Tty != null) Tty.BackspaceSendsBs = on;
            };
            connRow.AddChild(_bsModeChk);

            connRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

            var ffBtn = new Button { Text = "Form Feed", CustomMinimumSize = new Vector2(78, 24), FocusMode = FocusModeEnum.None };
            ffBtn.Pressed += () => Tty?.PrintByte((byte)'\f');
            connRow.AddChild(ffBtn);

            var ctrlCBtn = new Button { Text = "Ctrl-C", CustomMinimumSize = new Vector2(56, 24), FocusMode = FocusModeEnum.None };
            ctrlCBtn.Pressed += () => Tty?.SendControlByte(0x03);
            connRow.AddChild(ctrlCBtn);

            var clearBtn = new Button { Text = "Clear Paper", CustomMinimumSize = new Vector2(82, 24), FocusMode = FocusModeEnum.None };
            clearBtn.Pressed += () => Tty?.ClearPaper();
            connRow.AddChild(clearBtn);

            var saveBtn = new Button { Text = "Save Paper (.txt)", CustomMinimumSize = new Vector2(114, 24), FocusMode = FocusModeEnum.None };
            saveBtn.Pressed += OnSavePaper;
            connRow.AddChild(saveBtn);

            _tailBtn = new Button { Text = "Tail: ON", CustomMinimumSize = new Vector2(72, 24), FocusMode = FocusModeEnum.None };
            _tailBtn.Pressed += ScrollToTail;
            connRow.AddChild(_tailBtn);

            // SSH Credentials Row (visible only when Protocol == SSH)
            _sshRow = new HBoxContainer { Visible = false };
            _sshRow.AddThemeConstantOverride("separation", 6);
            root.AddChild(_sshRow);

            _sshRow.AddChild(new Label { Text = "SSH User:" });
            _sshUserEdit = new LineEdit { PlaceholderText = "username", CustomMinimumSize = new Vector2(140, 26) };
            _sshUserEdit.TextSubmitted += s => { _ = ToggleConnectAsync(); };
            _sshRow.AddChild(_sshUserEdit);

            _sshRow.AddChild(new Label { Text = "Password:" });
            _sshPassEdit = new LineEdit
            {
                PlaceholderText = "password / passphrase (session only)",
                Secret = true,
                CustomMinimumSize = new Vector2(180, 26)
            };
            _sshPassEdit.TextSubmitted += s => { _ = ToggleConnectAsync(); };
            _sshRow.AddChild(_sshPassEdit);

            _sshRow.AddChild(new Label { Text = "Key:" });
            _sshKeyEdit = new LineEdit
            {
                PlaceholderText = "Optional — ~/.ssh/id_ed25519",
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            _sshKeyEdit.TextSubmitted += s => { _ = ToggleConnectAsync(); };
            _sshRow.AddChild(_sshKeyEdit);

            var browseKeyBtn = new Button { Text = "Browse...", CustomMinimumSize = new Vector2(76, 26), FocusMode = FocusModeEnum.None };
            browseKeyBtn.Pressed += () =>
            {
                if (_sshKeyDialog == null) return;
                string sshDir = Path.Combine(
                    System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".ssh");
                if (Directory.Exists(sshDir))
                    _sshKeyDialog.CurrentDir = sshDir;
                _sshKeyDialog.PopupCentered(new Vector2I(620, 420));
            };
            _sshRow.AddChild(browseKeyBtn);

            _sshKeyDialog = new FileDialog
            {
                Title = "Select SSH Private Key",
                Access = FileDialog.AccessEnum.Filesystem,
                FileMode = FileDialog.FileModeEnum.OpenFile,
                UseNativeDialog = false
            };
            _sshKeyDialog.FileSelected += path => _sshKeyEdit.Text = path;
            AddChild(_sshKeyDialog);

            // Column Ruler + Paper Roll / Fanfold View
            // The ruler always uses a plain system monospace; the paper view font is set
            // per-device in OpenForDevice() once we know whether this is a DECWriter III
            // (DOTwriter dot-matrix) or ASR-33 (Teletype 1945-1985 typewriter font).
            var monoFallback = new SystemFont { FontNames = new[] { "Consolas", "Cascadia Mono", "Courier New", "DejaVu Sans Mono", "Monospace" } };

            _rulerLabel = new Label
            {
                Text = BuildRuler(132),
                ClipText = true
            };
            _rulerLabel.AddThemeFontOverride("font", monoFallback);
            _rulerLabel.AddThemeFontSizeOverride("font_size", 11);
            _rulerLabel.AddThemeColorOverride("font_color", new Color(0.62f, 0.78f, 0.70f));
            root.AddChild(_rulerLabel);

            _paperView = new TextEdit
            {
                Editable = false,
                WrapMode = TextEdit.LineWrappingMode.None,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                FocusMode = FocusModeEnum.Click
            };
            _paperView.AddThemeFontOverride("font", monoFallback);  // overridden in OpenForDevice
            _paperView.AddThemeFontSizeOverride("font_size", 13);
            root.AddChild(_paperView);

            // DECwriter III Continuous-Form Greenbar Paper View (alternating 3-line green bars + tractor pinholes)
            _greenbarFrame = new PanelContainer
            {
                Visible = false,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            _greenbarFrame.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0.16f, 0.18f, 0.17f),
                BorderColor = new Color(0.32f, 0.44f, 0.38f),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                ContentMarginLeft = 6,
                ContentMarginRight = 6,
                ContentMarginTop = 6,
                ContentMarginBottom = 6
            });
            root.AddChild(_greenbarFrame);

            _greenbarScroll = new ScrollContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            _greenbarFrame.AddChild(_greenbarScroll);
            var gbVbar = _greenbarScroll.GetVScrollBar();
            if (gbVbar != null)
            {
                gbVbar.ValueChanged += _ =>
                {
                    if (_programmaticScroll) return;
                    double maxScroll = Math.Max(0.0, gbVbar.MaxValue - gbVbar.Page);
                    _followTail = maxScroll <= 2.0 || gbVbar.Value >= maxScroll - 24.0;
                    UpdateTailButtonUi();
                };
            }
            var pvVbar = _paperView.GetVScrollBar();
            if (pvVbar != null)
            {
                pvVbar.ValueChanged += _ =>
                {
                    if (_programmaticScroll) return;
                    double maxScroll = Math.Max(0.0, pvVbar.MaxValue - pvVbar.Page);
                    _followTail = maxScroll <= 2.0 || pvVbar.Value >= maxScroll - 2.0;
                    UpdateTailButtonUi();
                };
            }

            _greenbarCanvas = new DecwriterGreenbarCanvas
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                FocusMode = FocusModeEnum.Click
            };
            _greenbarCanvas.GuiInput += ev =>
            {
                if (ev is InputEventMouseButton mb && mb.Pressed)
                {
                    var f = GetViewport()?.GuiGetFocusOwner();
                    if (f != null && f != _greenbarCanvas) f.ReleaseFocus();
                }
            };
            _greenbarScroll.AddChild(_greenbarCanvas);

            // ASR-33 8-Channel Paper Tape Panel
            _tapePanel = new PanelContainer { Visible = false };
            root.AddChild(_tapePanel);
            BuildPaperTapePanel(_tapePanel);

            // Footer hint / feedback
            _feedbackLabel = new Label
            {
                Text = "Click the paper area or release host inputs, then type directly to send keystrokes (or enable LOCAL to type & punch tape offline).",
                ClipText = true
            };
            _feedbackLabel.AddThemeColorOverride("font_color", new Color(0.75f, 0.84f, 0.92f));
            root.AddChild(_feedbackLabel);

            _browseTapeDialog = new FileDialog
            {
                FileMode = FileDialog.FileModeEnum.OpenFile,
                Access = FileDialog.AccessEnum.Filesystem,
                Title = "Load Paper Tape File (.ptp / .tap / .txt)",
                Filters = new[] { "*.ptp,*.tap,*.txt,*.bas,*.asm ; Paper Tape Files", "*.* ; All Files" }
            };
            _browseTapeDialog.FileSelected += path =>
            {
                if (Tty == null) return;
                Tty.LoadTapeIntoReader(path, out string msg);
                _feedbackLabel.Text = msg;
                SyncTapeUi();
            };
            AddChild(_browseTapeDialog);
        }

        private void BuildPaperTapePanel(PanelContainer panel)
        {
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 6);
            panel.AddChild(v);

            var hdr = new HBoxContainer();
            hdr.AddThemeConstantOverride("separation", 8);
            v.AddChild(hdr);

            var title = new Label { Text = "ASR-33 8-CHANNEL PAPER TAPE PUNCH & READER" };
            title.AddThemeFontSizeOverride("font_size", 13);
            title.AddThemeColorOverride("font_color", new Color(0.98f, 0.85f, 0.42f));
            hdr.AddChild(title);

            _tapeStatusLabel = new Label { Text = "Punch: 0 bytes  |  Reader: empty", SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right };
            _tapeStatusLabel.AddThemeColorOverride("font_color", new Color(0.84f, 0.88f, 0.92f));
            hdr.AddChild(_tapeStatusLabel);

            // Live 8-channel yellow tape visual strip
            _tapeVisual = new PaperTapeStripControl { CustomMinimumSize = new Vector2(0, 62) };
            v.AddChild(_tapeVisual);

            // Punch controls
            var punchRow = new HBoxContainer();
            punchRow.AddThemeConstantOverride("separation", 6);
            v.AddChild(punchRow);

            _punchToggleBtn = new Button { Text = "PUNCH: OFF", CustomMinimumSize = new Vector2(104, 26), FocusMode = FocusModeEnum.None };
            _punchToggleBtn.Pressed += () =>
            {
                if (Tty == null) return;
                Tty.TapePunchEnabled = !Tty.TapePunchEnabled;
                SyncTapeUi();
            };
            punchRow.AddChild(_punchToggleBtn);

            var leaderBtn = new Button { Text = "Punch Leader", CustomMinimumSize = new Vector2(96, 26), FocusMode = FocusModeEnum.None };
            leaderBtn.Pressed += () =>
            {
                Tty?.PunchLeader(12);
                SyncTapeUi();
            };
            punchRow.AddChild(leaderBtn);

            var clearTapeBtn = new Button { Text = "Clear Tape", CustomMinimumSize = new Vector2(82, 26), FocusMode = FocusModeEnum.None };
            clearTapeBtn.Pressed += () =>
            {
                Tty?.ClearPunchedTape();
                SyncTapeUi();
            };
            punchRow.AddChild(clearTapeBtn);

            punchRow.AddChild(new Label { Text = "File:" });
            _tapeSaveNameEdit = new LineEdit { Text = "program.ptp", CustomMinimumSize = new Vector2(150, 26) };
            punchRow.AddChild(_tapeSaveNameEdit);

            var saveTapeBtn = new Button { Text = "Save Tape (.ptp)", CustomMinimumSize = new Vector2(118, 26), FocusMode = FocusModeEnum.None };
            saveTapeBtn.Pressed += () =>
            {
                if (Tty == null) return;
                if (Tty.SavePunchedTapeToFile(_tapeSaveNameEdit.Text, out string res))
                {
                    _feedbackLabel.Text = $"Saved paper tape: {res}";
                    RefreshSavedTapes();
                }
                else
                {
                    _feedbackLabel.Text = $"Tape save failed: {res}";
                }
            };
            punchRow.AddChild(saveTapeBtn);

            // Reader controls
            var readRow = new HBoxContainer();
            readRow.AddThemeConstantOverride("separation", 6);
            v.AddChild(readRow);

            readRow.AddChild(new Label { Text = "Reader Tape:" });
            _savedTapesOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            readRow.AddChild(_savedTapesOpt);

            var refBtn = new Button { Text = "Refresh", CustomMinimumSize = new Vector2(68, 26), FocusMode = FocusModeEnum.None };
            refBtn.Pressed += RefreshSavedTapes;
            readRow.AddChild(refBtn);

            var loadBtn = new Button { Text = "Load", CustomMinimumSize = new Vector2(60, 26), FocusMode = FocusModeEnum.None };
            loadBtn.Pressed += () =>
            {
                if (Tty == null || _savedTapesOpt.Selected < 0) return;
                string fn = _savedTapesOpt.GetItemText(_savedTapesOpt.Selected);
                if (fn.StartsWith("—")) return;
                Tty.LoadTapeIntoReader(fn, out string msg);
                _feedbackLabel.Text = msg;
                SyncTapeUi();
            };
            readRow.AddChild(loadBtn);

            var browseBtn = new Button { Text = "Browse...", CustomMinimumSize = new Vector2(76, 26), FocusMode = FocusModeEnum.None };
            browseBtn.Pressed += () =>
            {
                _browseTapeDialog.CurrentDir = HardcopyTerminalRuntime.GetPaperTapesDirectory();
                _browseTapeDialog.PopupCentered(new Vector2I(680, 460));
            };
            readRow.AddChild(browseBtn);

            _tapeFastChk = new CheckBox { Text = "Fast (else 10 CPS)", FocusMode = FocusModeEnum.None };
            _tapeFastChk.Toggled += on =>
            {
                if (!_syncingUi && Tty != null) Tty.TapeFastMode = on;
            };
            readRow.AddChild(_tapeFastChk);

            _tapeReadBtn = new Button { Text = "READ START", CustomMinimumSize = new Vector2(104, 26), FocusMode = FocusModeEnum.None };
            _tapeReadBtn.AddThemeStyleboxOverride("normal", _activeBlueStyle);
            _tapeReadBtn.Pressed += () =>
            {
                if (Tty == null) return;
                if (Tty.IsTapeReading) Tty.StopPaperTapeReader();
                else _ = Tty.StartPaperTapeReaderAsync();
                SyncTapeUi();
            };
            readRow.AddChild(_tapeReadBtn);
        }

        public void OpenForDevice(PlacedDeviceNode device)
        {
            _device = device;
            if (_device?.Data == null || Tty == null) return;

            _syncingUi = true;
            _titleLabel.Text = Tty.HasPaperTape
                ? $"{_device.CatalogEntry.DisplayName}  (80-Col + 8-Channel Paper Tape)"
                : $"{_device.CatalogEntry.DisplayName}  ({Tty.ColumnWidth}-Column Fanfold Printing Terminal)";
            bool useSsh = _device.Data.UseSsh;
            _protoOpt.Select(useSsh ? 1 : 0);
            _sshRow.Visible = useSsh;
            _hostEdit.Text = string.IsNullOrWhiteSpace(_device.Data.Host) ? "127.0.0.1" : _device.Data.Host;
            int defaultPort = useSsh ? 22 : 23;
            _portEdit.Text = (_device.Data.Port > 0 ? _device.Data.Port : defaultPort).ToString();
            _sshUserEdit.Text = _device.Data.SshUsername ?? "";
            _sshPassEdit.Text = Tty.SessionSshPassword ?? "";
            _sshKeyEdit.Text = _device.Data.SshKeyPath ?? "";

            _localModeChk.ButtonPressed = Tty.LocalMode;
            _localEchoChk.ButtonPressed = Tty.LocalEcho;
            _uppercaseChk.ButtonPressed = Tty.UppercaseOnly;
            _bsModeChk.ButtonPressed = Tty.BackspaceSendsBs;
            _tapeFastChk.ButtonPressed = Tty.TapeFastMode;
            _rulerLabel.Text = BuildRuler(Tty.ColumnWidth);

            // Style paper authentically: greenbar tint for DECwriter III, warm cream roll for ASR-33
            var paperBg = new StyleBoxFlat
            {
                BgColor = Tty.HasPaperTape ? new Color(0.95f, 0.92f, 0.84f) : new Color(0.91f, 0.96f, 0.91f),
                BorderColor = new Color(0.32f, 0.36f, 0.38f),
                BorderWidthLeft = 2,
                BorderWidthRight = 2,
                BorderWidthTop = 2,
                BorderWidthBottom = 2,
                ContentMarginLeft = 8,
                ContentMarginRight = 8,
                ContentMarginTop = 6,
                ContentMarginBottom = 6
            };
            _paperView.AddThemeStyleboxOverride("normal", paperBg);
            _paperView.AddThemeStyleboxOverride("read_only", paperBg);
            _paperView.AddThemeColorOverride("font_readonly_color", new Color(0.10f, 0.12f, 0.14f));
            _paperView.AddThemeColorOverride("font_color", new Color(0.10f, 0.12f, 0.14f));

            // Apply the authentic period-correct font & paper style for each device type:
            //   DECwriter III (LA120) -> Greenbar continuous-form paper + DOTwriter.ttf dot-matrix font
            //   ASR-33 Teletype       -> Warm cream roll paper + TTY33MA-Book.ttf typewriter font
            bool isDecwriter = !Tty.HasPaperTape;
            _paperView.Visible = !isDecwriter;
            _greenbarFrame.Visible = isDecwriter;

            if (Tty.HasPaperTape)
            {
                // ASR-33 — TTY33MA-Book typewriter font
                const string ttyFontPath = "res://Assets/Fonts/TTY33MA-Book.ttf";
                if (ResourceLoader.Exists(ttyFontPath))
                {
                    var ttyFont = ResourceLoader.Load<Font>(ttyFontPath);
                    if (ttyFont != null)
                    {
                        _paperView.AddThemeFontOverride("font", ttyFont);
                        _paperView.AddThemeFontSizeOverride("font_size", 14);
                    }
                }
            }
            else
            {
                // DECwriter III — DOTwriter dot-matrix font on Greenbar continuous-form paper
                Font dotFont = null;
                const string dotFontPath = "res://Assets/Fonts/DOTwriter.ttf";
                if (ResourceLoader.Exists(dotFontPath))
                    dotFont = ResourceLoader.Load<Font>(dotFontPath);
                if (dotFont == null && ResourceLoader.Exists("res://Assets/Fonts/ibmplexmono.ttf"))
                    dotFont = ResourceLoader.Load<Font>("res://Assets/Fonts/ibmplexmono.ttf");
                _greenbarCanvas.SetFont(dotFont, 14);
            }

            _tapePanel.Visible = Tty.HasPaperTape;
            _syncingUi = false;

            if (Tty.HasPaperTape)
                RefreshSavedTapes();

            _lastBufVer = -1;
            _lastTapeVer = -1;
            _followTail = true;
            UpdateTailButtonUi();
            Visible = true;
            SyncStatus();
            SyncPaperText();
            SyncTapeUi();

            var f = GetViewport()?.GuiGetFocusOwner();
            if (f != null) f.ReleaseFocus();
        }

        private async Task ToggleConnectAsync()
        {
            if (_device?.Data == null || Tty == null) return;
            if (Tty.IsConnected)
            {
                _device.Disconnect();
                SyncStatus();
                return;
            }

            bool useSsh = _protoOpt != null && _protoOpt.GetSelectedId() == 1;
            int defaultPort = useSsh ? 22 : 23;

            string host = _hostEdit.Text.Trim();
            if (string.IsNullOrEmpty(host)) host = "127.0.0.1";
            if (!int.TryParse(_portEdit.Text.Trim(), out int port) || port < 1 || port > 65535)
                port = defaultPort;

            _device.Data.UseSsh = useSsh;
            _device.Data.Host = host;
            _device.Data.Port = port;
            if (useSsh)
            {
                _device.Data.SshUsername = _sshUserEdit.Text.Trim();
                _device.Data.SshKeyPath = _sshKeyEdit.Text.Trim();
                Tty.SessionSshPassword = _sshPassEdit.Text;
            }
            _roomManager?.SaveActiveLayout();

            _feedbackLabel.Text = useSsh
                ? $"SSH connecting to {_device.Data.SshUsername}@{host}:{port}..."
                : $"Connecting to {host}:{port}...";

            bool ok = await _device.ConnectAsync();
            _feedbackLabel.Text = ok
                ? (useSsh
                    ? $"SSH connected to {_device.Data.SshUsername}@{host}:{port}. Type directly to transmit."
                    : $"Connected to {host}:{port}. Type directly to transmit.")
                : Tty.StatusText;

            SyncStatus();
            if (ok)
            {
                var f = GetViewport()?.GuiGetFocusOwner();
                if (f != null) f.ReleaseFocus();
            }
        }

        private void OnSavePaper()
        {
            if (Tty == null || _device == null) return;
            string label = _device.CatalogEntry.Key;
            if (Tty.SavePaperToText(label, out string res))
                _feedbackLabel.Text = $"Saved printout: {res}";
            else
                _feedbackLabel.Text = $"Save failed: {res}";
        }

        private void RefreshSavedTapes()
        {
            _savedTapesOpt.Clear();
            var list = HardcopyTerminalRuntime.ListSavedPaperTapes();
            if (list.Count == 0)
            {
                _savedTapesOpt.AddItem("— No saved tapes in PaperTapes/ —");
            }
            else
            {
                foreach (string fn in list)
                    _savedTapesOpt.AddItem(fn);
            }
        }

        private void SyncStatus()
        {
            if (Tty == null) return;
            bool conn = Tty.IsConnected;
            _statusLabel.Text = Tty.StatusText;
            _statusLabel.AddThemeColorOverride("font_color",
                conn ? new Color(0.45f, 0.95f, 0.55f) :
                Tty.LocalMode ? new Color(0.98f, 0.84f, 0.40f) :
                new Color(0.75f, 0.80f, 0.86f));

            _connectBtn.Text = conn ? "Disconnect" : "Connect";
            _connectBtn.AddThemeStyleboxOverride("normal", conn ? _disconnectRedStyle : _connectGreenStyle);
        }

        private void UpdateTailButtonUi()
        {
            if (_tailBtn == null) return;
            _tailBtn.Text = _followTail ? "Tail: ON" : "Jump to Tail";
            if (_followTail)
                _tailBtn.AddThemeStyleboxOverride("normal", _connectGreenStyle);
            else
                _tailBtn.AddThemeStyleboxOverride("normal", _activeBlueStyle);
        }

        private void ScrollToTail()
        {
            _followTail = true;
            UpdateTailButtonUi();
            if (Tty == null) return;

            if (!Tty.HasPaperTape && _greenbarScroll != null)
            {
                Callable.From(() =>
                {
                    if (!GodotObject.IsInstanceValid(_greenbarScroll)) return;
                    var vbar = _greenbarScroll.GetVScrollBar();
                    if (vbar != null)
                    {
                        _programmaticScroll = true;
                        _greenbarScroll.ScrollVertical = (int)Math.Max(0, vbar.MaxValue - vbar.Page);
                        _programmaticScroll = false;
                    }
                }).CallDeferred();
            }
            else if (_paperView != null)
            {
                int lines = _paperView.GetLineCount();
                if (lines > 0)
                {
                    _programmaticScroll = true;
                    int lastLine = lines - 1;
                    _paperView.SetCaretLine(lastLine);
                    _paperView.SetCaretColumn(_paperView.GetLine(lastLine).Length);
                    _paperView.ScrollVertical = lines;
                    _programmaticScroll = false;
                }
            }
        }

        private void SyncPaperText()
        {
            if (Tty == null) return;
            int v = Tty.BufferVersion;
            if (v == _lastBufVer) return;
            _lastBufVer = v;
            string text = Tty.GetPaperText();

            if (!Tty.HasPaperTape && _greenbarCanvas != null)
            {
                bool stickToBottom = _followTail;
                _greenbarCanvas.SetText(text);
                if (stickToBottom)
                {
                    Callable.From(() =>
                    {
                        if (!GodotObject.IsInstanceValid(_greenbarScroll) || !_followTail) return;
                        var vbar = _greenbarScroll.GetVScrollBar();
                        if (vbar != null)
                        {
                            _programmaticScroll = true;
                            _greenbarScroll.ScrollVertical = (int)Math.Max(0, vbar.MaxValue - vbar.Page);
                            _programmaticScroll = false;
                        }
                    }).CallDeferred();
                }
                return;
            }

            bool tailAsr = _followTail;
            double savedScroll = _paperView.ScrollVertical;
            _programmaticScroll = true;
            _paperView.Text = text;
            int lines = _paperView.GetLineCount();
            if (lines > 0)
            {
                if (tailAsr)
                {
                    int lastLine = lines - 1;
                    _paperView.SetCaretLine(lastLine);
                    _paperView.SetCaretColumn(_paperView.GetLine(lastLine).Length);
                    _paperView.ScrollVertical = lines;
                }
                else
                {
                    _paperView.ScrollVertical = savedScroll;
                }
            }
            _programmaticScroll = false;
        }

        private void SyncTapeUi()
        {
            if (Tty == null || !Tty.HasPaperTape) return;
            _lastTapeVer = Tty.TapeVersion;
            byte[] punched = Tty.GetPunchedTapeBytes();
            _tapeVisual.SetBytes(punched);

            _punchToggleBtn.Text = Tty.TapePunchEnabled ? "PUNCH: ON" : "PUNCH: OFF";
            if (Tty.TapePunchEnabled) _punchToggleBtn.AddThemeStyleboxOverride("normal", _punchOnStyle);
            else _punchToggleBtn.RemoveThemeStyleboxOverride("normal");

            _tapeReadBtn.Text = Tty.IsTapeReading ? "READ STOP" : "READ START";
            _tapeReadBtn.AddThemeStyleboxOverride("normal", Tty.IsTapeReading ? _disconnectRedStyle : _activeBlueStyle);

            string readerInfo = Tty.ReaderTapeLength > 0
                ? $"{Tty.ReaderTapePosition}/{Tty.ReaderTapeLength} bytes" + (Tty.IsTapeReading ? " (READING)" : "")
                : "empty";
            _tapeStatusLabel.Text = $"Punch: {punched.Length} bytes  |  Reader: {readerInfo}";
        }

        public override void _Process(double delta)
        {
            if (!Visible || Tty == null) return;
            SyncStatus();
            if (Tty.BufferVersion != _lastBufVer)
                SyncPaperText();
            if (Tty.HasPaperTape && Tty.TapeVersion != _lastTapeVer)
                SyncTapeUi();
        }

        public override void _Input(InputEvent @event)
        {
            if (!Visible || Tty == null) return;

            if (@event is InputEventKey key && key.Pressed)
            {
                if (key.Keycode == Key.Escape)
                {
                    CloseRequested?.Invoke();
                    GetViewport().SetInputAsHandled();
                    return;
                }

                var focus = GetViewport().GuiGetFocusOwner();
                if (focus is LineEdit) return;

                // Scrollback navigation keys (PgUp / PgDn / End) when viewing paper
                if (key.Keycode == Key.Pageup || key.Keycode == Key.Pagedown || key.Keycode == Key.End)
                {
                    if (key.Keycode == Key.End)
                    {
                        ScrollToTail();
                    }
                    else if (!Tty.HasPaperTape && _greenbarScroll != null)
                    {
                        var vbar = _greenbarScroll.GetVScrollBar();
                        if (vbar != null)
                        {
                            double step = Math.Max(120.0, vbar.Page * 0.8);
                            double next = key.Keycode == Key.Pageup ? vbar.Value - step : vbar.Value + step;
                            _greenbarScroll.ScrollVertical = (int)Math.Clamp(next, 0.0, Math.Max(0.0, vbar.MaxValue - vbar.Page));
                        }
                    }
                    else if (_paperView != null)
                    {
                        double step = 18.0;
                        double next = key.Keycode == Key.Pageup ? _paperView.ScrollVertical - step : _paperView.ScrollVertical + step;
                        _paperView.ScrollVertical = Math.Max(0.0, next);
                    }
                    GetViewport().SetInputAsHandled();
                    return;
                }

                // Allow typing whenever connected OR in LOCAL mode
                if (!Tty.IsConnected && !Tty.LocalMode) return;

                if (key.CtrlPressed && !key.AltPressed && key.Keycode >= Key.A && key.Keycode <= Key.Z)
                {
                    if (!_followTail) ScrollToTail();
                    Tty.SendControlByte((byte)(1 + (key.Keycode - Key.A)));
                    MainframeAudioSynth.PlayKeyClick(this, _device.CatalogEntry.ModelType);
                    GetViewport().SetInputAsHandled();
                    return;
                }

                if (key.Keycode == Key.Enter || key.Keycode == Key.KpEnter)
                {
                    if (!_followTail) ScrollToTail();
                    Tty.SendEnter();
                    MainframeAudioSynth.PlayKeyClick(this, _device.CatalogEntry.ModelType);
                    GetViewport().SetInputAsHandled();
                    return;
                }
                if (key.Keycode == Key.Backspace)
                {
                    if (!_followTail) ScrollToTail();
                    Tty.SendBackspace();
                    MainframeAudioSynth.PlayKeyClick(this, _device.CatalogEntry.ModelType);
                    GetViewport().SetInputAsHandled();
                    return;
                }
                if (key.Keycode == Key.Tab)
                {
                    if (!_followTail) ScrollToTail();
                    Tty.SendControlByte(0x09);
                    MainframeAudioSynth.PlayKeyClick(this, _device.CatalogEntry.ModelType);
                    GetViewport().SetInputAsHandled();
                    return;
                }
                if (!key.CtrlPressed && !key.AltPressed && key.Unicode >= 32 && key.Unicode <= 126)
                {
                    if (!_followTail) ScrollToTail();
                    Tty.TypeChar((char)key.Unicode);
                    MainframeAudioSynth.PlayKeyClick(this, _device.CatalogEntry.ModelType);
                    GetViewport().SetInputAsHandled();
                }
            }
        }

        private static string BuildRuler(int cols)
        {
            var chars = new char[cols];
            for (int i = 0; i < cols; i++)
            {
                int col = i + 1;
                if (col % 10 == 0) chars[i] = (char)('0' + ((col / 10) % 10));
                else if (col % 5 == 0) chars[i] = '+';
                else chars[i] = '.';
            }
            return new string(chars);
        }

        /// <summary>
        /// Custom 2D visual drawing an authentic yellow 8-channel ASR-33 punched paper tape strip
        /// (8 data bits + smaller sprocket feed hole between bit 2 and bit 3).
        /// </summary>
        private sealed partial class PaperTapeStripControl : Control
        {
            private byte[] _bytes = Array.Empty<byte>();

            public void SetBytes(byte[] data)
            {
                _bytes = data ?? Array.Empty<byte>();
                QueueRedraw();
            }

            public override void _Draw()
            {
                Vector2 sz = Size;
                // Dark tray background
                DrawRect(new Rect2(0, 0, sz.X, sz.Y), new Color(0.08f, 0.09f, 0.11f));
                // Yellow oiled paper tape ribbon
                float padY = 5f;
                float tapeH = sz.Y - padY * 2f;
                DrawRect(new Rect2(4, padY, sz.X - 8, tapeH), new Color(0.92f, 0.83f, 0.44f));
                DrawRect(new Rect2(4, padY, sz.X - 8, tapeH), new Color(0.65f, 0.56f, 0.24f), filled: false, width: 1.5f);

                if (_bytes.Length == 0)
                {
                    DrawString(ThemeDB.FallbackFont, new Vector2(16, sz.Y * 0.58f), "Empty tape — enable PUNCH ON (or Punch Leader) to punch 8-channel holes", HorizontalAlignment.Left, -1, 12, new Color(0.32f, 0.27f, 0.12f));
                    return;
                }

                float colStep = 12f;
                int maxCols = Math.Max(1, (int)((sz.X - 24f) / colStep));
                int startIdx = Math.Max(0, _bytes.Length - maxCols);
                int count = _bytes.Length - startIdx;

                // 9 vertical tracks: bits 0,1,2, SPROCKET, bits 3,4,5,6,7
                float trackStep = tapeH / 10f;
                for (int i = 0; i < count; i++)
                {
                    byte b = _bytes[startIdx + i];
                    float x = 14f + i * colStep;

                    for (int t = 0; t < 9; t++)
                    {
                        float y = padY + (t + 1) * trackStep;
                        if (t == 3)
                        {
                            // Continuous smaller sprocket feed hole
                            DrawCircle(new Vector2(x, y), 1.6f, new Color(0.12f, 0.12f, 0.14f));
                        }
                        else
                        {
                            int bit = t < 3 ? t : t - 1;
                            if ((b & (1 << bit)) != 0)
                                DrawCircle(new Vector2(x, y), 2.7f, new Color(0.10f, 0.10f, 0.12f));
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Continuous-form Greenbar paper canvas for the DECwriter III (LA120) printing terminal:
        /// alternating 3-line pale-green bars, hairline rules, left/right tractor-feed sprocket
        /// pinholes, vertical tear perforations, page-fold lines, and a live printhead cursor marker.
        /// </summary>
        private sealed partial class DecwriterGreenbarCanvas : Control
        {
            private const float LineHeight = 19f;
            private const float MarginX = 44f;
            private const float TopPad = 12f;
            private const float BottomPad = 24f;
            private const int LinesPerPage = 66;

            private static readonly Color PaperWhite = new Color(0.972f, 0.984f, 0.964f);
            private static readonly Color GreenBar   = new Color(0.845f, 0.935f, 0.855f);
            private static readonly Color RuleGreen  = new Color(0.640f, 0.800f, 0.665f);
            private static readonly Color PerfLine   = new Color(0.720f, 0.780f, 0.730f);
            private static readonly Color HoleFill   = new Color(0.180f, 0.200f, 0.190f);
            private static readonly Color HoleRim    = new Color(0.660f, 0.710f, 0.670f);
            private static readonly Color InkColor   = new Color(0.105f, 0.125f, 0.110f);
            private static readonly Color HeadCaret  = new Color(0.16f, 0.44f, 0.24f, 0.85f);

            private Font _font;
            private int _fontSize = 14;
            private string[] _lines = Array.Empty<string>();
            private int _maxCols = 132;

            public void SetFont(Font font, int fontSize)
            {
                _font = font;
                _fontSize = fontSize;
                UpdateCanvasSize();
                QueueRedraw();
            }

            public void SetText(string text)
            {
                if (string.IsNullOrEmpty(text))
                {
                    _lines = new[] { "" };
                    _maxCols = 132;
                }
                else
                {
                    string normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");
                    _lines = normalized.Split('\n');
                    int mc = 132;
                    for (int i = 0; i < _lines.Length; i++)
                        if (_lines[i].Length > mc) mc = _lines[i].Length;
                    _maxCols = Math.Min(mc, 200);
                }
                UpdateCanvasSize();
                QueueRedraw();
            }

            private void UpdateCanvasSize()
            {
                Font f = _font ?? ThemeDB.FallbackFont;
                float charW = f != null ? f.GetStringSize("M", HorizontalAlignment.Left, -1, _fontSize).X : 8.5f;
                if (charW < 4f) charW = 8.5f;
                float w = MarginX * 2f + _maxCols * charW + 24f;
                int displayLines = Math.Max(32, _lines.Length + 2);
                float h = TopPad + displayLines * LineHeight + BottomPad;
                CustomMinimumSize = new Vector2(w, h);
            }

            public override void _Draw()
            {
                float w = Math.Max(Size.X, CustomMinimumSize.X);
                float h = Math.Max(Size.Y, CustomMinimumSize.Y);

                DrawRect(new Rect2(0, 0, w, h), PaperWhite);

                float bandLeft = MarginX - 8f;
                float bandWidth = Math.Max(100f, w - (MarginX - 8f) * 2f);
                int totalBands = Mathf.CeilToInt((h - TopPad) / (LineHeight * 3f)) + 1;
                for (int b = 0; b < totalBands; b++)
                {
                    float by = TopPad + b * (LineHeight * 3f);
                    if ((b & 1) == 0)
                        DrawRect(new Rect2(bandLeft, by, bandWidth, LineHeight * 3f), GreenBar);
                    DrawLine(new Vector2(bandLeft, by), new Vector2(bandLeft + bandWidth, by), RuleGreen, 1f);
                }

                float perfL = MarginX - 12f;
                float perfR = w - (MarginX - 12f);
                DrawDashedLine(new Vector2(perfL, 0), new Vector2(perfL, h), PerfLine, 1f, 5f);
                DrawDashedLine(new Vector2(perfR, 0), new Vector2(perfR, h), PerfLine, 1f, 5f);

                float holeLX = MarginX * 0.42f;
                float holeRX = w - MarginX * 0.42f;
                for (float hy = TopPad + 12f; hy < h - 10f; hy += LineHeight * 2f)
                {
                    DrawCircle(new Vector2(holeLX, hy), 4.2f, HoleRim);
                    DrawCircle(new Vector2(holeLX, hy), 3.3f, HoleFill);
                    DrawCircle(new Vector2(holeRX, hy), 4.2f, HoleRim);
                    DrawCircle(new Vector2(holeRX, hy), 3.3f, HoleFill);
                }

                Font f = _font ?? ThemeDB.FallbackFont;
                if (f == null || _lines.Length == 0) return;

                float ascent = f.GetAscent(_fontSize);
                for (int i = 0; i < _lines.Length; i++)
                {
                    float yTop = TopPad + i * LineHeight;
                    if (i > 0 && (i % LinesPerPage == 0 || _lines[i].IndexOf('\f') >= 0))
                        DrawDashedLine(new Vector2(0, yTop - 1f), new Vector2(w, yTop - 1f), PerfLine, 1.2f, 8f);

                    string line = _lines[i].Replace("\f", "");
                    if (line.Length > 0)
                        DrawString(f, new Vector2(MarginX, yTop + ascent + 1f), line, HorizontalAlignment.Left, -1, _fontSize, InkColor);

                    // Draw printhead underline marker at the end of the active bottom line
                    if (i == _lines.Length - 1)
                    {
                        float curX = MarginX + (line.Length > 0 ? f.GetStringSize(line, HorizontalAlignment.Left, -1, _fontSize).X : 0f);
                        float cellW = Math.Max(7f, f.GetStringSize("M", HorizontalAlignment.Left, -1, _fontSize).X);
                        DrawRect(new Rect2(curX, yTop + LineHeight - 4f, cellW, 2.5f), HeadCaret);
                    }
                }
            }
        }
    }
}
