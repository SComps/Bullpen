using System;
using System.Collections.Generic;
using System.IO;
using BullPen.Core;
using BullPen.Devices;
using BullPen.NjeRje;
using BullPen.Room;
using Godot;

namespace BullPen.UI
{
    /// <summary>
    /// Interactive operator console modal for the IBM NJE/RJE Communications Station.
    /// Supports both TCP/IP NJE (VMNET:175) and BSC 3780 RJE (Hercules 2703 dial=in),
    /// JCL submission from CardDecks/, greenbar SYSOUT viewing & PDF launch, and live console commands.
    /// </summary>
    public partial class NjeRjeStationModal : Control
    {
        public event Action CloseRequested;

        private RoomManager _roomManager;
        private PlacedDeviceNode _device;

        private Label _titleLabel;
        private Label _statusLabel;
        private OptionButton _protoOpt;
        private LineEdit _hostEdit;
        private SpinBox _portSpin;
        private LineEdit _localNodeEdit;
        private LineEdit _remoteNodeEdit;
        private LineEdit _passwordEdit;
        private Button _connectBtn;

        // Submit JCL tab
        private OptionButton _deckOpt;
        private readonly List<string> _deckPaths = new List<string>();
        private TextEdit _jclEdit;
        private Button _submitBtn;

        // Received SYSOUT tab
        private ItemList _jobsList;
        private TextEdit _sysoutPreview;
        private OptionButton _fontOpt;
        private Button _openPdfBtn;
        private List<NjeRjeSysoutJob> _jobsSnapshot = new List<NjeRjeSysoutJob>();

        // Console tab
        private TextEdit _consoleView;
        private LineEdit _cmdInput;

        private int _lastLogVersion = -1;
        private int _lastJobVersion = -1;
        private bool _syncing;

        public void Initialize(RoomManager roomManager)
        {
            _roomManager = roomManager;
            SetAnchorsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Stop;
            BuildUi();
        }

        public void OpenForDevice(PlacedDeviceNode device)
        {
            _device = device;
            _lastLogVersion = -1;
            _lastJobVersion = -1;
            SyncFieldsFromDevice();
            RefreshDeckList();
            Visible = true;
            MoveToFront();
            RefreshRuntimeViews(force: true);
        }

        private void BuildUi()
        {
            var backdrop = new ColorRect { Color = new Color(0.02f, 0.04f, 0.07f, 0.78f) };
            backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
            AddChild(backdrop);

            var center = new CenterContainer();
            center.SetAnchorsPreset(LayoutPreset.FullRect);
            AddChild(center);

            var panel = new PanelContainer { CustomMinimumSize = new Vector2(1040, 670) };
            panel.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeSectionCard(new Color(0.24f, 0.68f, 0.82f, 0.92f)));
            center.AddChild(panel);

            var root = new VBoxContainer();
            root.AddThemeConstantOverride("separation", 10);
            panel.AddChild(root);

            // Header row
            var hdr = new HBoxContainer();
            hdr.AddThemeConstantOverride("separation", 12);
            root.AddChild(hdr);

            _titleLabel = new Label
            {
                Text = "IBM NJE/RJE Communications Console",
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            _titleLabel.AddThemeFontSizeOverride("font_size", 18);
            _titleLabel.AddThemeColorOverride("font_color", new Color(0.45f, 0.88f, 0.96f));
            hdr.AddChild(_titleLabel);

            _statusLabel = new Label { Text = "Offline" };
            _statusLabel.AddThemeFontSizeOverride("font_size", 13);
            _statusLabel.AddThemeColorOverride("font_color", new Color(0.85f, 0.88f, 0.92f));
            hdr.AddChild(_statusLabel);

            var closeBtn = new Button { Text = "Close (Esc)", CustomMinimumSize = new Vector2(105, 30) };
            closeBtn.Pressed += () => CloseRequested?.Invoke();
            hdr.AddChild(closeBtn);

            // Connection bar (2 compact rows)
            var connCard = new PanelContainer();
            connCard.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeSectionCard(new Color(0.22f, 0.62f, 0.78f, 0.65f)));
            root.AddChild(connCard);

            var connBox = new VBoxContainer();
            connBox.AddThemeConstantOverride("separation", 6);
            connCard.AddChild(connBox);

            var row1 = new HBoxContainer();
            row1.AddThemeConstantOverride("separation", 8);
            connBox.AddChild(row1);

            row1.AddChild(new Label { Text = "Protocol:" });
            _protoOpt = new OptionButton { CustomMinimumSize = new Vector2(265, 28) };
            _protoOpt.AddItem("TCP/IP NJE (VMNET — Port 175)");
            _protoOpt.AddItem("BSC RJE 3780 (Hercules 2703)");
            _protoOpt.ItemSelected += idx =>
            {
                if (_syncing) return;
                bool isRje = idx == 1;
                _portSpin.Value = isRje ? RjeBsc3780Client.DefaultPort : NjeTcpClient.DefaultPort;
                _remoteNodeEdit.Editable = !isRje;
                _localNodeEdit.PlaceholderText = isRje ? "REMOTE1" : "BULLPEN";
                if (isRje && string.Equals(_localNodeEdit.Text.Trim(), "BULLPEN", StringComparison.OrdinalIgnoreCase))
                    _localNodeEdit.Text = "REMOTE1";
                else if (!isRje && string.Equals(_localNodeEdit.Text.Trim(), "REMOTE1", StringComparison.OrdinalIgnoreCase))
                    _localNodeEdit.Text = "BULLPEN";
                SaveFieldsToDevice();
            };
            row1.AddChild(_protoOpt);

            row1.AddChild(new Label { Text = "Host:" });
            _hostEdit = new LineEdit { CustomMinimumSize = new Vector2(150, 28), PlaceholderText = "127.0.0.1" };
            _hostEdit.TextChanged += _ => { if (!_syncing) SaveFieldsToDevice(); };
            row1.AddChild(_hostEdit);

            row1.AddChild(new Label { Text = "Port:" });
            _portSpin = new SpinBox { MinValue = 1, MaxValue = 65535, Step = 1, CustomMinimumSize = new Vector2(88, 28) };
            _portSpin.ValueChanged += _ => { if (!_syncing) SaveFieldsToDevice(); };
            row1.AddChild(_portSpin);

            _connectBtn = new Button { Text = "Connect Link", CustomMinimumSize = new Vector2(130, 28) };
            _connectBtn.Pressed += OnConnectTogglePressed;
            row1.AddChild(_connectBtn);

            var row2 = new HBoxContainer();
            row2.AddThemeConstantOverride("separation", 8);
            connBox.AddChild(row2);

            row2.AddChild(new Label { Text = "Local Node / RMT#:" });
            _localNodeEdit = new LineEdit { CustomMinimumSize = new Vector2(125, 28), MaxLength = 8, PlaceholderText = "BULLPEN" };
            _localNodeEdit.TextChanged += _ => { if (!_syncing) SaveFieldsToDevice(); };
            row2.AddChild(_localNodeEdit);

            row2.AddChild(new Label { Text = "Remote Node:" });
            _remoteNodeEdit = new LineEdit { CustomMinimumSize = new Vector2(125, 28), MaxLength = 8, PlaceholderText = "MVS38J" };
            _remoteNodeEdit.TextChanged += _ => { if (!_syncing) SaveFieldsToDevice(); };
            row2.AddChild(_remoteNodeEdit);

            row2.AddChild(new Label { Text = "Password (opt):" });
            _passwordEdit = new LineEdit { CustomMinimumSize = new Vector2(125, 28), MaxLength = 8, Secret = true, PlaceholderText = "(none)" };
            _passwordEdit.TextChanged += _ => { if (!_syncing) SaveFieldsToDevice(); };
            row2.AddChild(_passwordEdit);

            var guideHint = new Label
            {
                Text = "Setup Guide: open Bookshelf -> BullPen_NJE_RJE_Setup_Guide.md",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            guideHint.AddThemeFontSizeOverride("font_size", 11);
            guideHint.AddThemeColorOverride("font_color", new Color(0.62f, 0.78f, 0.88f));
            row2.AddChild(guideHint);

            // Tabs
            var tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            root.AddChild(tabs);

            // TAB 1: Submit Job (Card Hopper)
            var submitTab = new VBoxContainer { Name = "Submit Job (Card Hopper)" };
            submitTab.AddThemeConstantOverride("separation", 8);
            tabs.AddChild(submitTab);

            var deckRow = new HBoxContainer();
            deckRow.AddThemeConstantOverride("separation", 8);
            submitTab.AddChild(deckRow);

            deckRow.AddChild(new Label { Text = "CardDecks/:" });
            _deckOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            deckRow.AddChild(_deckOpt);

            var loadDeckBtn = new Button { Text = "Load Deck", CustomMinimumSize = new Vector2(95, 28) };
            loadDeckBtn.Pressed += LoadSelectedDeck;
            deckRow.AddChild(loadDeckBtn);

            var refreshDeckBtn = new Button { Text = "Refresh", CustomMinimumSize = new Vector2(78, 28) };
            refreshDeckBtn.Pressed += RefreshDeckList;
            deckRow.AddChild(refreshDeckBtn);

            var sampleBtn = new Button { Text = "Sample JCL", CustomMinimumSize = new Vector2(98, 28) };
            sampleBtn.Pressed += InsertSampleJcl;
            deckRow.AddChild(sampleBtn);

            _submitBtn = new Button { Text = "Transmit Job", CustomMinimumSize = new Vector2(130, 28) };
            _submitBtn.Pressed += OnTransmitJclPressed;
            deckRow.AddChild(_submitBtn);

            Font monoFont = ResourceLoader.Exists("res://Assets/Fonts/ibmplexmono.ttf")
                ? ResourceLoader.Load<Font>("res://Assets/Fonts/ibmplexmono.ttf")
                : null;

            _jclEdit = new TextEdit
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                PlaceholderText = "//BPJOB01  JOB (ACCT),'BULLPEN NJE',CLASS=A,MSGCLASS=A\n//STEP1    EXEC PGM=IEFBR14\n//",
                Text = "//BPJOB01  JOB (ACCT),'BULLPEN NJE',CLASS=A,MSGCLASS=A\n//STEP1    EXEC PGM=IEFBR14\n//"
            };
            if (monoFont != null) _jclEdit.AddThemeFontOverride("font", monoFont);
            _jclEdit.AddThemeFontSizeOverride("font_size", 13);
            submitTab.AddChild(_jclEdit);

            // TAB 2: Received SYSOUT (Tabletop Greenbar Printer)
            var sysoutTab = new VBoxContainer { Name = "Received SYSOUT (Tabletop Printer)" };
            sysoutTab.AddThemeConstantOverride("separation", 8);
            tabs.AddChild(sysoutTab);

            var sysBar = new HBoxContainer();
            sysBar.AddThemeConstantOverride("separation", 8);
            sysoutTab.AddChild(sysBar);

            var sysInfo = new Label
            {
                Text = "Inbound SYSOUT -> UserData/PrintOutput/NJE_RJE/",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true
            };
            sysInfo.AddThemeFontSizeOverride("font_size", 12);
            sysInfo.AddThemeColorOverride("font_color", new Color(0.72f, 0.88f, 0.76f));
            sysBar.AddChild(sysInfo);

            sysBar.AddChild(new Label { Text = "Print Font:" });
            _fontOpt = new OptionButton { CustomMinimumSize = new Vector2(205, 28) };
            for (int i = 0; i < PrinterFontCatalog.Labels.Length; i++)
                _fontOpt.AddItem(PrinterFontCatalog.Labels[i]);
            _fontOpt.ItemSelected += idx =>
            {
                if (_syncing || _device?.Data == null) return;
                _device.Data.PrintFont = PrinterFontCatalog.KeyAtIndex((int)idx);
                _roomManager?.SaveActiveLayout();
                ApplySysoutPreviewFont();
            };
            sysBar.AddChild(_fontOpt);

            _openPdfBtn = new Button { Text = "Open Greenbar PDF", CustomMinimumSize = new Vector2(145, 28), Disabled = true };
            _openPdfBtn.Pressed += OpenSelectedPdf;
            sysBar.AddChild(_openPdfBtn);

            var openDirBtn = new Button { Text = "Open Output Folder", CustomMinimumSize = new Vector2(140, 28) };
            openDirBtn.Pressed += () =>
            {
                string dir = Path.Combine(ProfileManager.ActivePrintoutsDirectory, "NJE_RJE");
                Directory.CreateDirectory(dir);
                OS.ShellOpen(dir);
            };
            sysBar.AddChild(openDirBtn);

            var sysSplit = new HSplitContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            sysoutTab.AddChild(sysSplit);

            _jobsList = new ItemList { CustomMinimumSize = new Vector2(310, 0) };
            _jobsList.ItemSelected += idx => ShowSelectedJob((int)idx);
            sysSplit.AddChild(_jobsList);

            _sysoutPreview = new TextEdit
            {
                Editable = false,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                PlaceholderText = "Received SYSOUT listings will appear here..."
            };
            if (monoFont != null) _sysoutPreview.AddThemeFontOverride("font", monoFont);
            _sysoutPreview.AddThemeFontSizeOverride("font_size", 12);
            _sysoutPreview.AddThemeColorOverride("font_color", new Color(0.84f, 0.96f, 0.86f));
            sysSplit.AddChild(_sysoutPreview);

            // TAB 3: Console & Commands
            var consoleTab = new VBoxContainer { Name = "Console & Messages" };
            consoleTab.AddThemeConstantOverride("separation", 8);
            tabs.AddChild(consoleTab);

            _consoleView = new TextEdit
            {
                Editable = false,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            if (monoFont != null) _consoleView.AddThemeFontOverride("font", monoFont);
            _consoleView.AddThemeFontSizeOverride("font_size", 12);
            consoleTab.AddChild(_consoleView);

            var cmdRow = new HBoxContainer();
            cmdRow.AddThemeConstantOverride("separation", 8);
            consoleTab.AddChild(cmdRow);

            _cmdInput = new LineEdit
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                PlaceholderText = "Enter JES2 ($DN, $DA, $DU) or RSCS (QUERY SYSTEM) command and press Enter..."
            };
            _cmdInput.TextSubmitted += _ => OnSendCommandPressed();
            cmdRow.AddChild(_cmdInput);

            var sendCmdBtn = new Button { Text = "Send", CustomMinimumSize = new Vector2(80, 28) };
            sendCmdBtn.Pressed += OnSendCommandPressed;
            cmdRow.AddChild(sendCmdBtn);

            foreach (string quick in new[] { "$DN", "$DA", "Q SYSTEM" })
            {
                string q = quick;
                var qb = new Button { Text = q, CustomMinimumSize = new Vector2(68, 28) };
                qb.Pressed += () => { _cmdInput.Text = q; OnSendCommandPressed(); };
                cmdRow.AddChild(qb);
            }
        }

        private void SyncFieldsFromDevice()
        {
            if (_device?.Data == null) return;
            _syncing = true;
            var d = _device.Data;
            _titleLabel.Text = $"IBM NJE/RJE Communications Console — [{d.Label}]";
            bool isRje = string.Equals(d.PrinterProtocol, "RjeBsc3780", StringComparison.OrdinalIgnoreCase);
            _protoOpt.Selected = isRje ? 1 : 0;
            _hostEdit.Text = string.IsNullOrWhiteSpace(d.Host) ? "127.0.0.1" : d.Host;
            _portSpin.Value = d.Port > 0 ? d.Port : (isRje ? RjeBsc3780Client.DefaultPort : NjeTcpClient.DefaultPort);
            _localNodeEdit.Text = string.IsNullOrWhiteSpace(d.NjeLocalNode) ? (isRje ? "REMOTE1" : "BULLPEN") : d.NjeLocalNode;
            _remoteNodeEdit.Text = string.IsNullOrWhiteSpace(d.NjeRemoteNode) ? "MVS38J" : d.NjeRemoteNode;
            _remoteNodeEdit.Editable = !isRje;
            _passwordEdit.Text = d.NjePassword ?? "";
            if (_fontOpt != null)
                _fontOpt.Selected = PrinterFontCatalog.IndexOfKey(d.PrintFont);
            ApplySysoutPreviewFont();
            _syncing = false;
        }

        private void ApplySysoutPreviewFont()
        {
            if (_sysoutPreview == null || _device?.Data == null) return;
            Font f = PrinterFontCatalog.LoadGodotFont(_device.Data.PrintFont, defaultDotMatrix: true);
            if (f != null) _sysoutPreview.AddThemeFontOverride("font", f);
        }

        private void SaveFieldsToDevice()
        {
            if (_device?.Data == null) return;
            var d = _device.Data;
            d.PrinterProtocol = _protoOpt.Selected == 1 ? "RjeBsc3780" : "NjeTcp";
            d.Host = string.IsNullOrWhiteSpace(_hostEdit.Text) ? "127.0.0.1" : _hostEdit.Text.Trim();
            d.Port = (int)_portSpin.Value;
            d.NjeLocalNode = _localNodeEdit.Text.Trim().ToUpperInvariant();
            d.NjeRemoteNode = _remoteNodeEdit.Text.Trim().ToUpperInvariant();
            d.NjePassword = _passwordEdit.Text.Trim();
            if (_fontOpt != null)
                d.PrintFont = PrinterFontCatalog.KeyAtIndex(_fontOpt.Selected);
            _roomManager?.SaveActiveLayout();
        }

        private void OnConnectTogglePressed()
        {
            var rt = _device?.NjeRje;
            if (rt == null) return;
            SaveFieldsToDevice();
            if (rt.IsConnected || rt.IsConnecting)
                rt.Disconnect();
            else
                _ = rt.ConnectAsync(_device.Data);
        }

        private void OnTransmitJclPressed()
        {
            var rt = _device?.NjeRje;
            if (rt == null) return;
            _ = rt.SubmitJclAsync(_jclEdit.Text);
        }

        private void OnSendCommandPressed()
        {
            var rt = _device?.NjeRje;
            string cmd = _cmdInput.Text.Trim();
            if (rt == null || string.IsNullOrEmpty(cmd)) return;
            _cmdInput.Text = "";
            _ = rt.SendCommandAsync(cmd);
        }

        private void RefreshDeckList()
        {
            _deckOpt.Clear();
            _deckPaths.Clear();
            try
            {
                string dir = ProfileManager.ActiveCardDecksDirectory;
                Directory.CreateDirectory(dir);
                foreach (string f in Directory.GetFiles(dir))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext == ".jcl" || ext == ".txt" || ext == ".deck")
                    {
                        _deckPaths.Add(f);
                        _deckOpt.AddItem(Path.GetFileName(f));
                    }
                }
            }
            catch { }
            if (_deckPaths.Count == 0)
                _deckOpt.AddItem("(No .jcl/.txt decks in CardDecks/)");
        }

        private void LoadSelectedDeck()
        {
            int idx = _deckOpt.Selected;
            if (idx < 0 || idx >= _deckPaths.Count) return;
            try { _jclEdit.Text = File.ReadAllText(_deckPaths[idx]); }
            catch { }
        }

        private void InsertSampleJcl()
        {
            _jclEdit.Text =
                "//BPHELLO  JOB (001),'BULLPEN NJE TEST',CLASS=A,MSGCLASS=A,\n" +
                "//         MSGLEVEL=(1,1)\n" +
                "//STEP1    EXEC PGM=IEBGENER\n" +
                "//SYSPRINT DD SYSOUT=A\n" +
                "//SYSIN    DD DUMMY\n" +
                "//SYSUT2   DD SYSOUT=A\n" +
                "//SYSUT1   DD *\n" +
                "HELLO FROM BULLPEN NJE/RJE WORKSTATION!\n" +
                "/*\n" +
                "//\n";
        }

        private void ShowSelectedJob(int idx)
        {
            if (idx < 0 || idx >= _jobsSnapshot.Count)
            {
                _openPdfBtn.Disabled = true;
                return;
            }
            var job = _jobsSnapshot[idx];
            _sysoutPreview.Text = job.RawText ?? "";
            _openPdfBtn.Disabled = string.IsNullOrEmpty(job.PdfPath) || !File.Exists(job.PdfPath);
        }

        private void OpenSelectedPdf()
        {
            var sel = _jobsList.GetSelectedItems();
            if (sel.Length == 0) return;
            int idx = sel[0];
            if (idx < 0 || idx >= _jobsSnapshot.Count) return;
            string pdf = _jobsSnapshot[idx].PdfPath;
            if (!string.IsNullOrEmpty(pdf) && File.Exists(pdf))
                OS.ShellOpen(pdf);
        }

        public override void _Process(double delta)
        {
            if (!Visible || _device?.NjeRje == null) return;
            RefreshRuntimeViews(force: false);
        }

        private void RefreshRuntimeViews(bool force)
        {
            var rt = _device?.NjeRje;
            if (rt == null) return;

            _statusLabel.Text = $"{rt.StatusText}  |  TX {rt.BytesSent:N0} B  RX {rt.BytesReceived:N0} B";
            _connectBtn.Text = (rt.IsConnected || rt.IsConnecting) ? "Disconnect" : "Connect Link";
            _submitBtn.Disabled = !rt.IsConnected;

            if (force || rt.LogVersion != _lastLogVersion)
            {
                _lastLogVersion = rt.LogVersion;
                var lines = rt.GetLogSnapshot();
                _consoleView.Text = string.Join("\n", lines);
                _consoleView.ScrollVertical = _consoleView.GetLineCount();
            }

            if (force || rt.JobVersion != _lastJobVersion)
            {
                _lastJobVersion = rt.JobVersion;
                _jobsSnapshot = rt.GetJobsSnapshot();
                _jobsList.Clear();
                foreach (var j in _jobsSnapshot)
                {
                    string tag = $"{j.JobName} ({j.JobId}) [{j.Protocol}] — {j.LineCount} lines";
                    _jobsList.AddItem(tag);
                }
                if (_jobsSnapshot.Count > 0)
                {
                    _jobsList.Select(0);
                    ShowSelectedJob(0);
                }
            }
        }
    }
}
