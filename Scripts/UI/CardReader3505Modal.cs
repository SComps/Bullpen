using System;
using System.IO;
using BullPen.Core;
using BullPen.Devices;
using BullPen.Room;
using Godot;

namespace BullPen.UI
{
    /// <summary>
    /// Interactive IBM 3505 Card Reader modal:
    /// - Target Host, Port (default 3505), and ASCII / EBCDIC encoding selector
    /// - Lists all card decks in the active profile's CardDecks/ folder (including decks
    ///   punched on the IBM 029 Keypunch) + Browse Any File dialog
    /// - Live deck preview / quick editor
    /// - On-Demand "Read & Submit Deck" (connects -> sends -> flushes -> disconnects immediately)
    /// - Submission history log
    /// </summary>
    public partial class CardReader3505Modal : PanelContainer
    {
        private RoomManager _roomManager;
        private PlacedDeviceNode _device;
        private CardReader3505Runtime _reader;
        private int _lastSeenVersion = -1;

        private Label _titleLabel;
        private Label _statusLabel;
        private LineEdit _hostEdit;
        private LineEdit _portEdit;
        private OptionButton _modeOpt;

        private ItemList _deckList;
        private Label _selectedFileLabel;
        private TextEdit _previewEdit;
        private Button _submitFileBtn;
        private Button _submitTextBtn;
        private ItemList _historyList;
        private Label _feedbackLabel;
        private FileDialog _fileDialog;

        private string _selectedFilePath = "";

        public event Action CloseRequested;

        public void Initialize(RoomManager roomManager)
        {
            _roomManager = roomManager;
            SetAnchorsPreset(LayoutPreset.Center);
            AnchorLeft = 0.06f;
            AnchorRight = 0.94f;
            AnchorTop = 0.05f;
            AnchorBottom = 0.95f;
            OffsetLeft = 0;
            OffsetRight = 0;
            OffsetTop = 0;
            OffsetBottom = 0;

            BuildUi();
        }

        private void BuildUi()
        {
            var root = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            root.AddThemeConstantOverride("separation", 6);
            AddChild(root);

            // Header
            var hdrRow = new HBoxContainer();
            hdrRow.AddThemeConstantOverride("separation", 8);
            root.AddChild(hdrRow);

            _titleLabel = new Label { Text = "IBM 3505 CARD READER", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _titleLabel.AddThemeFontSizeOverride("font_size", 16);
            _titleLabel.AddThemeColorOverride("font_color", new Color(0.55f, 0.86f, 1.0f));
            hdrRow.AddChild(_titleLabel);

            _statusLabel = new Label { Text = "Ready (Idle)", CustomMinimumSize = new Vector2(300, 0), HorizontalAlignment = HorizontalAlignment.Right, ClipText = true };
            _statusLabel.AddThemeColorOverride("font_color", new Color(0.55f, 0.94f, 0.65f));
            hdrRow.AddChild(_statusLabel);

            var closeBtn = new Button { Text = "Close (Esc)", CustomMinimumSize = new Vector2(105, 28) };
            closeBtn.Pressed += () => CloseRequested?.Invoke();
            hdrRow.AddChild(closeBtn);

            // On-Demand TCP/IP Target Bar
            var connRow = new HBoxContainer();
            connRow.AddThemeConstantOverride("separation", 8);
            root.AddChild(connRow);

            connRow.AddChild(new Label { Text = "Host:" });
            _hostEdit = new LineEdit { CustomMinimumSize = new Vector2(165, 0), PlaceholderText = "127.0.0.1", SelectAllOnFocus = true };
            _hostEdit.TextChanged += _ => CommitTargetSettings();
            connRow.AddChild(_hostEdit);

            connRow.AddChild(new Label { Text = "Port:" });
            _portEdit = new LineEdit { CustomMinimumSize = new Vector2(80, 0), PlaceholderText = "3505", SelectAllOnFocus = true };
            _portEdit.TextChanged += _ => CommitTargetSettings();
            connRow.AddChild(_portEdit);

            connRow.AddChild(new Label { Text = "Send Mode:" });
            _modeOpt = new OptionButton { CustomMinimumSize = new Vector2(180, 0) };
            _modeOpt.AddItem("ASCII (CRLF lines)");
            _modeOpt.AddItem("EBCDIC (80-byte binary)");
            connRow.AddChild(_modeOpt);

            var modeNote = new Label
            {
                Text = "On-Demand TCP/IP: connects only while feeding a deck, then disconnects",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                HorizontalAlignment = HorizontalAlignment.Right,
                ClipText = true
            };
            modeNote.AddThemeFontSizeOverride("font_size", 11);
            modeNote.AddThemeColorOverride("font_color", new Color(0.75f, 0.86f, 0.96f));
            connRow.AddChild(modeNote);

            // Middle Split: Left = Card Decks List, Right = Preview & Submit
            var midRow = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            midRow.AddThemeConstantOverride("separation", 10);
            root.AddChild(midRow);

            // Left Column: Profile CardDecks/ List
            var leftCol = new VBoxContainer { CustomMinimumSize = new Vector2(280, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
            leftCol.AddThemeConstantOverride("separation", 5);
            midRow.AddChild(leftCol);

            var leftHdr = new HBoxContainer();
            leftHdr.AddThemeConstantOverride("separation", 4);
            leftCol.AddChild(leftHdr);
            var decksLbl = new Label { Text = "Profile Card Decks", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            decksLbl.AddThemeColorOverride("font_color", new Color(0.95f, 0.85f, 0.55f));
            leftHdr.AddChild(decksLbl);

            var refreshBtn = new Button { Text = "Refresh" };
            refreshBtn.Pressed += RefreshDeckList;
            leftHdr.AddChild(refreshBtn);

            _deckList = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _deckList.ItemSelected += idx =>
            {
                string fn = _deckList.GetItemText((int)idx);
                SelectDeckFile(Path.Combine(ProfileManager.ActiveCardDecksDirectory, fn));
            };
            leftCol.AddChild(_deckList);

            var browseRow = new HBoxContainer();
            browseRow.AddThemeConstantOverride("separation", 6);
            leftCol.AddChild(browseRow);

            var browseBtn = new Button { Text = "Browse File...", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            browseBtn.Pressed += () =>
            {
                _fileDialog.CurrentDir = ProfileManager.ActiveCardDecksDirectory;
                _fileDialog.PopupCentered(new Vector2I(720, 480));
            };
            browseRow.AddChild(browseBtn);

            var openFolderBtn = new Button { Text = "Open Folder", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            openFolderBtn.Pressed += () =>
            {
                Directory.CreateDirectory(ProfileManager.ActiveCardDecksDirectory);
                OS.ShellOpen(ProfileManager.ActiveCardDecksDirectory);
            };
            browseRow.AddChild(openFolderBtn);

            // Right Column: Deck Preview / Quick JCL Editor + Submit buttons
            var rightCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
            rightCol.AddThemeConstantOverride("separation", 5);
            midRow.AddChild(rightCol);

            _selectedFileLabel = new Label { Text = "Select a deck on the left, browse a file, or paste/edit JCL cards below:", ClipText = true };
            _selectedFileLabel.AddThemeColorOverride("font_color", new Color(0.78f, 0.88f, 0.98f));
            rightCol.AddChild(_selectedFileLabel);

            _previewEdit = new TextEdit
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                WrapMode = TextEdit.LineWrappingMode.None,
                PlaceholderText = "//MYJOB    JOB (ACCT),'BULLPEN',CLASS=A,MSGCLASS=A\n//STEP1    EXEC PGM=IEFBR14\n/*"
            };
            if (ResourceLoader.Exists("res://Assets/Fonts/ibmplexmono.ttf"))
            {
                var mono = ResourceLoader.Load<Font>("res://Assets/Fonts/ibmplexmono.ttf");
                if (mono != null) _previewEdit.AddThemeFontOverride("font", mono);
            }
            _previewEdit.AddThemeFontSizeOverride("font_size", 13);
            _previewEdit.AddThemeColorOverride("font_color", new Color(0.92f, 0.95f, 0.85f));
            _previewEdit.AddThemeColorOverride("background_color", new Color(0.05f, 0.07f, 0.09f));
            rightCol.AddChild(_previewEdit);

            var subRow = new HBoxContainer();
            subRow.AddThemeConstantOverride("separation", 8);
            rightCol.AddChild(subRow);

            _submitFileBtn = new Button { Text = "Read & Submit Selected File", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(200, 32) };
            _submitFileBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.16f, 0.50f, 0.30f), new Color(0.32f, 0.86f, 0.52f)));
            _submitFileBtn.Pressed += OnSubmitSelectedFilePressed;
            subRow.AddChild(_submitFileBtn);

            _submitTextBtn = new Button { Text = "Submit Editor Text as Deck", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(200, 32) };
            _submitTextBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.16f, 0.42f, 0.68f), new Color(0.40f, 0.72f, 1.0f)));
            _submitTextBtn.Pressed += OnSubmitEditorTextPressed;
            subRow.AddChild(_submitTextBtn);

            // Bottom Submission History
            var histLbl = new Label { Text = "Submission Log (Connect → Send → Disconnect)" };
            histLbl.AddThemeFontSizeOverride("font_size", 12);
            histLbl.AddThemeColorOverride("font_color", new Color(0.65f, 0.84f, 0.98f));
            root.AddChild(histLbl);

            _historyList = new ItemList { CustomMinimumSize = new Vector2(0, 95), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _historyList.AddThemeFontSizeOverride("font_size", 11);
            root.AddChild(_historyList);

            _feedbackLabel = new Label { Text = "Ready — decks punched on the IBM 029 Keypunch appear automatically in Profile Card Decks.", ClipText = true };
            _feedbackLabel.AddThemeFontSizeOverride("font_size", 11);
            _feedbackLabel.AddThemeColorOverride("font_color", new Color(0.80f, 0.90f, 1.0f));
            root.AddChild(_feedbackLabel);

            // FileDialog for browsing any deck file on disk
            _fileDialog = new FileDialog
            {
                FileMode = FileDialog.FileModeEnum.OpenFile,
                Access = FileDialog.AccessEnum.Filesystem,
                Title = "Select Card Deck File (.jcl, .txt, .crd, .deck, .ebcdic)",
                Filters = new[] { "*.jcl,*.txt,*.crd,*.card,*.deck,*.job,*.ebcdic,*.ebc ; Card Deck Files", "* ; All Files" }
            };
            _fileDialog.FileSelected += path => SelectDeckFile(path);
            AddChild(_fileDialog);
        }

        public void OpenForDevice(PlacedDeviceNode device)
        {
            _device = device;
            _reader = device?.CardReader;
            if (_device?.Data == null || _reader == null) return;

            var rec = _device.Data;
            _titleLabel.Text = $"{_device.CatalogEntry.DisplayName} [{rec.Label}]";
            _hostEdit.Text = rec.Host ?? "127.0.0.1";
            _portEdit.Text = (rec.Port > 0 ? rec.Port : 3505).ToString();
            _selectedFilePath = "";
            _selectedFileLabel.Text = "Select a deck on the left, browse a file, or paste/edit JCL cards below:";
            _lastSeenVersion = -1;

            RefreshDeckList();
            Visible = true;
            SyncStatusUi();
        }

        private void RefreshDeckList()
        {
            _deckList.Clear();
            var files = CardReader3505Runtime.ListProfileDecks();
            foreach (string fn in files)
                _deckList.AddItem(fn);
        }

        private void SelectDeckFile(string fullPath)
        {
            if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath)) return;
            _selectedFilePath = fullPath;
            _selectedFileLabel.Text = $"Selected File: {fullPath}";
            try
            {
                byte[] bytes = File.ReadAllBytes(fullPath);
                if (EbcdicConverter.AutoDetectIsEbcdic(bytes))
                {
                    _previewEdit.Text = CardReader3505Runtime.PreviewDeckFile(fullPath, 200);
                    _modeOpt.Selected = 1;
                }
                else
                {
                    _previewEdit.Text = File.ReadAllText(fullPath);
                }
            }
            catch (Exception ex)
            {
                _previewEdit.Text = $"(Unable to read file: {ex.Message})";
            }
        }

        private void CommitTargetSettings()
        {
            if (_device?.Data == null || _roomManager == null) return;
            string host = string.IsNullOrWhiteSpace(_hostEdit.Text) ? "127.0.0.1" : _hostEdit.Text.Trim();
            int port = int.TryParse(_portEdit.Text.Trim(), out int p) && p >= 1 && p <= 65535 ? p : 3505;
            _roomManager.UpdateDeviceConnection(_device.Data.Id, host, port, "", "RawTcp", autoConnect: false);
        }

        private async void OnSubmitSelectedFilePressed()
        {
            if (_reader == null || _device?.Data == null) return;
            if (string.IsNullOrWhiteSpace(_selectedFilePath) || !File.Exists(_selectedFilePath))
            {
                _feedbackLabel.Text = "No deck file selected — select a file on the left or click 'Submit Editor Text as Deck'.";
                return;
            }

            CommitTargetSettings();
            SetButtonsBusy(true);
            bool ebcdic = _modeOpt.Selected == 1;
            var (ok, msg) = await _reader.SubmitDeckFileAsync(_device.Data, _selectedFilePath, ebcdic);
            SetButtonsBusy(false);
            _feedbackLabel.Text = msg;
            SyncStatusUi();
        }

        private async void OnSubmitEditorTextPressed()
        {
            if (_reader == null || _device?.Data == null) return;
            if (string.IsNullOrWhiteSpace(_previewEdit.Text))
            {
                _feedbackLabel.Text = "Editor is empty — load a deck or type/paste JCL cards first.";
                return;
            }

            CommitTargetSettings();
            SetButtonsBusy(true);
            bool ebcdic = _modeOpt.Selected == 1;
            string name = string.IsNullOrWhiteSpace(_selectedFilePath) ? "hopper_deck.jcl" : Path.GetFileName(_selectedFilePath);
            var (ok, msg) = await _reader.SubmitDeckTextAsync(_device.Data, name, _previewEdit.Text, ebcdic);
            SetButtonsBusy(false);
            _feedbackLabel.Text = msg;
            SyncStatusUi();
        }

        private void SetButtonsBusy(bool busy)
        {
            _submitFileBtn.Disabled = busy;
            _submitTextBtn.Disabled = busy;
            _submitFileBtn.Text = busy ? "Feeding Deck..." : "Read & Submit Selected File";
        }

        private void SyncStatusUi()
        {
            if (_reader == null) return;
            _lastSeenVersion = _reader.StateVersion;
            _statusLabel.Text = _reader.StatusText;
            _statusLabel.AddThemeColorOverride("font_color",
                _reader.IsSending ? new Color(1.0f, 0.78f, 0.24f) : new Color(0.55f, 0.94f, 0.65f));

            _historyList.Clear();
            foreach (var h in _reader.History)
            {
                string tag = h.Success ? "OK" : "ERR";
                _historyList.AddItem($"[{h.Timestamp}] {tag} • {h.Message}");
            }
        }

        public override void _Process(double delta)
        {
            if (!Visible || _reader == null) return;
            if (_reader.StateVersion != _lastSeenVersion)
                SyncStatusUi();
        }
    }
}
