using System;
using System.Collections.Generic;
using BullPen.Core;
using BullPen.Devices;
using BullPen.Player;
using BullPen.Room;
using Godot;

namespace BullPen.UI
{
    /// <summary>
    /// Unified BullPen Configuration Dialog with 3 tabs:
    ///   Tab 0: Room & Placement (define room size, place/move/fine-rotate devices, per-device inspector + TCP/IP)
    ///   Tab 1: Connections (TCP/IP) (bulk & per-device Host, Port, LU, Protocol/Model, Auto-Connect, Connect/Open)
    ///   Tab 2: Graphics (full display, UI scaling, quality preset, AA, shadows, post-processing)
    /// </summary>
    public partial class RoomSetupDialog : PanelContainer
    {
        private static readonly string[] TerminalModelKeys = { "Mod2", "Mod3", "Mod4", "Mod5" };
        private static readonly string[] TerminalModelLabels = { "Mod 2 (24x80)", "Mod 3 (32x80)", "Mod 4 (43x80)", "Mod 5 (27x132)" };

        private RoomManager _roomManager;
        private DynamicRoomArchitecture _arch;
        private RoomPlayerController _player;
        private GraphicsSettingsManager _gfxMgr;

        private Label _headerLabel;
        private TabContainer _tabs;

        // Tab 0: Room & Placement
        private Button _editModeBtn;
        private Button _drawWallBtn;
        private Button _drawGlassWallBtn;
        private BlueprintCanvas _canvas;
        private Label _statusLabel;
        private ScrollContainer _sidebarScroll;
        private VBoxContainer _catalogRoot;

        private LineEdit _roomNameEdit;
        private SpinBox _widthSpin;
        private SpinBox _depthSpin;
        private SpinBox _heightSpin;
        private OptionButton _gridSnapOpt;
        private OptionButton _rotStepOpt;
        private CheckBox _snapGridLinesCheck;

        // Selected Device Inspector (Placement + TCP/IP)
        private Label _selEmptyLabel;
        private VBoxContainer _selDetailsBox;
        private LineEdit _selLabelEdit;
        private OptionButton _selModelOpt;
        private SpinBox _selPosXSpin;
        private SpinBox _selPosZSpin;
        private HSlider _selYawSlider;
        private SpinBox _selYawSpin;
        private LineEdit _selHostEdit;
        private SpinBox _selPortSpin;
        private LineEdit _selLuEdit;
        private Label _selExtraOptLabel;
        private OptionButton _selExtraOpt;
        private CheckBox _selAutoConnCheck;
        private Button _selConnectBtn;
        private Button _selOpenBtn;
        private Label _selConnStatusLabel;

        private LineEdit _saveNameEdit;
        private OptionButton _savedLayoutsOpt;
        private Label _profileActiveLabel;
        private Label _profilePathLabel;
        private Button _resetConfirmBtn;
        private bool _confirmingReset;

        // Tab 1: Connections (TCP/IP)
        private LineEdit _defHostEdit;
        private SpinBox _defTnPortSpin;
        private SpinBox _defLpPortSpin;
        private VBoxContainer _connRowsBox;
        private Label _connTabStatusLabel;

        // Tab 2: Graphics
        private GraphicsSettingsPanel _gfxPanel;

        private bool _syncingUi;
        private bool _committingConnRow;
        private double _padTriggerRepeatUntil;

        public int ActiveTabIndex => _tabs != null ? _tabs.CurrentTab : 0;

        public event Action CloseRequested;
        public event Action ExitRequested;
        public event Action TestPaRequested;
        public event Action<PlacedDeviceNode> OpenDeviceRequested;

        public void Initialize(
            RoomManager roomManager,
            DynamicRoomArchitecture arch,
            RoomPlayerController player,
            GraphicsSettingsManager gfxMgr)
        {
            _roomManager = roomManager;
            _arch = arch;
            _player = player;
            _gfxMgr = gfxMgr;

            SetAnchorsPreset(LayoutPreset.Center);
            AnchorLeft = 0.04f;
            AnchorRight = 0.96f;
            AnchorTop = 0.05f;
            AnchorBottom = 0.95f;
            OffsetLeft = 0;
            OffsetRight = 0;
            OffsetTop = 0;
            OffsetBottom = 0;

            BuildUi();
            _roomManager.LayoutChanged += OnLayoutChanged;
            RefreshAllTabs();
        }

        public void OpenTab(int tabIndex)
        {
            Visible = true;
            if (_tabs != null)
                _tabs.CurrentTab = Mathf.Clamp(tabIndex, 0, 2);
            RefreshAllTabs();
            if (tabIndex == 2)
                _gfxPanel?.RefreshFromCurrent();
        }

        private void BuildUi()
        {
            var rootVBox = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            rootVBox.AddThemeConstantOverride("separation", 8);
            AddChild(rootVBox);

            // Top Dialog Header
            var hdrRow = new HBoxContainer();
            hdrRow.AddThemeConstantOverride("separation", 10);
            rootVBox.AddChild(hdrRow);

            _headerLabel = new Label
            {
                Text = "BULLPEN — ROOM DESIGNER, CONNECTIONS & GRAPHICS",
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            _headerLabel.AddThemeFontSizeOverride("font_size", 14);
            _headerLabel.AddThemeColorOverride("font_color", new Color(0.62f, 0.85f, 1.0f));
            hdrRow.AddChild(_headerLabel);

            var enterRoomBtn = new Button { Text = "Enter 3D Room (Esc)", CustomMinimumSize = new Vector2(165, 30) };
            enterRoomBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.14f, 0.48f, 0.28f), new Color(0.30f, 0.82f, 0.50f)));
            enterRoomBtn.Pressed += () => CloseRequested?.Invoke();
            hdrRow.AddChild(enterRoomBtn);

            var exitBtn = new Button { Text = "Exit BullPen", CustomMinimumSize = new Vector2(118, 30) };
            exitBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.50f, 0.16f, 0.18f), new Color(0.85f, 0.36f, 0.38f)));
            exitBtn.AddThemeStyleboxOverride("hover", UiThemeFactory.MakeAccentButton(new Color(0.64f, 0.20f, 0.22f), new Color(0.96f, 0.46f, 0.48f)));
            exitBtn.Pressed += () => ExitRequested?.Invoke();
            hdrRow.AddChild(exitBtn);

            _tabs = new TabContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            _tabs.TabChanged += tab =>
            {
                if (tab == 1) RebuildConnectionsRows();
                else if (tab == 2) _gfxPanel?.RefreshFromCurrent();
            };
            rootVBox.AddChild(_tabs);

            BuildRoomAndPlacementTab();
            BuildConnectionsTab();

            _gfxPanel = new GraphicsSettingsPanel();
            _gfxPanel.Initialize(_gfxMgr, _arch, _player);
            _gfxPanel.TestPaRequested += () => TestPaRequested?.Invoke();
            _tabs.AddChild(_gfxPanel);
        }

        // =====================================================================
        // TAB 0: ROOM & PLACEMENT
        // =====================================================================
        private void BuildRoomAndPlacementTab()
        {
            var tab = new MarginContainer { Name = "Room & Placement" };
            tab.AddThemeConstantOverride("margin_left", 6);
            tab.AddThemeConstantOverride("margin_right", 6);
            tab.AddThemeConstantOverride("margin_top", 6);
            tab.AddThemeConstantOverride("margin_bottom", 6);
            _tabs.AddChild(tab);

            var bodyRow = new HBoxContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            bodyRow.AddThemeConstantOverride("separation", 10);
            tab.AddChild(bodyRow);

            // Left Blueprint Area
            var leftCol = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill
            };
            leftCol.AddThemeConstantOverride("separation", 6);
            bodyRow.AddChild(leftCol);

            var mapToolRow = new HBoxContainer();
            mapToolRow.AddThemeConstantOverride("separation", 8);
            leftCol.AddChild(mapToolRow);

            _editModeBtn = new Button { Text = "Mode: Edit Layout", CustomMinimumSize = new Vector2(148, 28) };
            _editModeBtn.Pressed += ToggleEditMode;
            mapToolRow.AddChild(_editModeBtn);

            _drawWallBtn = new Button
            {
                Text = "Draw Wall",
                TooltipText = "Free-form straight-line cubicle wall tool (45°/90° snap, attaches flush to walls & corners; Shift=15°, Ctrl=90°)",
                CustomMinimumSize = new Vector2(96, 28)
            };
            _drawWallBtn.Pressed += () => ToggleDrawWallMode("Part180");
            mapToolRow.AddChild(_drawWallBtn);

            _drawGlassWallBtn = new Button
            {
                Text = "Draw Glass",
                TooltipText = "Free-form straight-line glass-top cubicle wall tool (45°/90° snap, attaches flush to walls & corners; Shift=15°, Ctrl=90°)",
                CustomMinimumSize = new Vector2(98, 28)
            };
            _drawGlassWallBtn.Pressed += () => ToggleDrawWallMode("Part180Glass");
            mapToolRow.AddChild(_drawGlassWallBtn);

            var modeHint = new Label
            {
                Text = "Drag to move • Gold handle / Wheel / [ ] rotate • G = Grid • Del = Remove",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true
            };
            modeHint.AddThemeColorOverride("font_color", new Color(0.74f, 0.86f, 0.96f));
            mapToolRow.AddChild(modeHint);

            _canvas = new BlueprintCanvas
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(460, 360)
            };
            _canvas.Initialize(_roomManager, _player);
            _canvas.SelectionChanged += _ => RefreshInspector();
            _canvas.StatusTextChanged += txt => { if (_statusLabel != null) _statusLabel.Text = txt; };
            _canvas.DrawWallModeChanged += _ => RefreshDrawWallButtons();
            _canvas.TeleportRequested += devNode =>
            {
                _player?.TeleportInFrontOf(devNode);
                CloseRequested?.Invoke();
            };
            leftCol.AddChild(_canvas);

            var legendRow = new HBoxContainer();
            legendRow.AddThemeConstantOverride("separation", 14);
            leftCol.AddChild(legendRow);
            AddLegendChip(legendRow, new Color(0.18f, 0.68f, 0.40f), "Terminals");
            AddLegendChip(legendRow, new Color(0.76f, 0.80f, 0.86f), "Printers");
            AddLegendChip(legendRow, new Color(0.84f, 0.68f, 0.34f), "Keypunch");
            AddLegendChip(legendRow, new Color(0.22f, 0.96f, 1.0f), "Front Face");
            AddLegendChip(legendRow, new Color(1.0f, 0.75f, 0.16f), "Rotate Handle");
            AddLegendChip(legendRow, new Color(0.22f, 0.96f, 0.42f), "Connected");

            _statusLabel = new Label
            {
                Text = "Ready — place terminals and printers anywhere in the room.",
                ClipText = true
            };
            _statusLabel.AddThemeColorOverride("font_color", new Color(0.84f, 0.92f, 1.0f));
            leftCol.AddChild(_statusLabel);

            // Right Scrollable Sidebar
            _sidebarScroll = new ScrollContainer
            {
                CustomMinimumSize = new Vector2(345, 0),
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                FollowFocus = false,
                SizeFlagsVertical = SizeFlags.ExpandFill
            };
            bodyRow.AddChild(_sidebarScroll);

            var sideVBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            sideVBox.AddThemeConstantOverride("separation", 6);
            _sidebarScroll.AddChild(sideVBox);

            BuildProfilesCard(sideVBox);
            BuildRoomSizeCard(sideVBox);
            BuildPrecisionCard(sideVBox);
            BuildInspectorCard(sideVBox);
            _catalogRoot = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _catalogRoot.AddThemeConstantOverride("separation", 6);
            sideVBox.AddChild(_catalogRoot);
            BuildAddCatalogCards(_catalogRoot);
        }

        private void BuildRoomSizeCard(VBoxContainer parent)
        {
            var card = CreateCard(parent, "Room Size & Name");
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 8);
            grid.AddThemeConstantOverride("v_separation", 4);
            card.AddChild(grid);

            grid.AddChild(new Label { Text = "Room Name:" });
            _roomNameEdit = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _roomNameEdit.TextChanged += txt =>
            {
                if (_syncingUi) return;
                _roomManager.SetRoomDefaults(txt, _roomManager.Layout.DefaultHost, _roomManager.Layout.DefaultTn3270Port, _roomManager.Layout.DefaultLinePrinterPort);
            };
            grid.AddChild(_roomNameEdit);

            grid.AddChild(new Label { Text = "Width (E-W):" });
            _widthSpin = new SpinBox { MinValue = 8, MaxValue = 44, Step = 0.5, Suffix = "m", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _widthSpin.ValueChanged += _ => ApplyRoomSizeFromUi();
            grid.AddChild(_widthSpin);

            grid.AddChild(new Label { Text = "Depth (N-S):" });
            _depthSpin = new SpinBox { MinValue = 8, MaxValue = 38, Step = 0.5, Suffix = "m", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _depthSpin.ValueChanged += _ => ApplyRoomSizeFromUi();
            grid.AddChild(_depthSpin);

            grid.AddChild(new Label { Text = "Ceiling Height:" });
            _heightSpin = new SpinBox { MinValue = 2.8, MaxValue = 4.6, Step = 0.1, Suffix = "m", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _heightSpin.ValueChanged += _ => ApplyRoomSizeFromUi();
            grid.AddChild(_heightSpin);
        }

        private void BuildPrecisionCard(VBoxContainer parent)
        {
            var card = CreateCard(parent, "Snap & Fine Rotation Step");
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 8);
            grid.AddThemeConstantOverride("v_separation", 4);
            card.AddChild(grid);

            grid.AddChild(new Label { Text = "Move Snap:" });
            _gridSnapOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _gridSnapOpt.AddItem("Free (0.05m)", 0);
            _gridSnapOpt.AddItem("0.10m", 1);
            _gridSnapOpt.AddItem("0.25m", 2);
            _gridSnapOpt.AddItem("0.50m", 3);
            _gridSnapOpt.AddItem("1.00m", 4);
            _gridSnapOpt.ItemSelected += _ => ApplyPrecisionFromUi();
            grid.AddChild(_gridSnapOpt);

            grid.AddChild(new Label { Text = "Rotate Step:" });
            _rotStepOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _rotStepOpt.AddItem("0.1° (Ultra-Fine)", 0);
            _rotStepOpt.AddItem("0.5° (Precision)", 1);
            _rotStepOpt.AddItem("1° (Fine)", 2);
            _rotStepOpt.AddItem("5°", 3);
            _rotStepOpt.AddItem("15° (Default)", 4);
            _rotStepOpt.AddItem("45°", 5);
            _rotStepOpt.AddItem("90° (Grid Lines)", 6);
            _rotStepOpt.ItemSelected += _ => ApplyPrecisionFromUi();
            grid.AddChild(_rotStepOpt);

            _snapGridLinesCheck = new CheckBox
            {
                Text = "Snap to Grid Lines (magnetic 90° & step multiples)",
                ButtonPressed = true
            };
            _snapGridLinesCheck.Toggled += _ => ApplyPrecisionFromUi();
            card.AddChild(_snapGridLinesCheck);

            var alignAllBtn = new Button
            {
                Text = "Align All Devices to Grid Lines (Pos & 90°)",
                TooltipText = "Snaps every placed device cleanly to the grid and nearest 0°/90°/180°/270° angle"
            };
            alignAllBtn.Pressed += () =>
            {
                int count = _roomManager.AlignAllDevicesToGridLines(snapAnglesToCardinal: true);
                _statusLabel.Text = $"Aligned {count} device(s) cleanly to grid lines (0°/90°/180°/270°).";
                _canvas.QueueRedraw();
            };
            card.AddChild(alignAllBtn);
        }

        private void BuildInspectorCard(VBoxContainer parent)
        {
            var card = CreateCard(parent, "Selected Device Inspector", new Color(0.95f, 0.72f, 0.22f, 0.85f));

            _selEmptyLabel = new Label
            {
                Text = "Click any terminal or printer on the blueprint to adjust position, fine rotation, or TCP/IP address & port.",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            card.AddChild(_selEmptyLabel);

            _selDetailsBox = new VBoxContainer { Visible = false };
            _selDetailsBox.AddThemeConstantOverride("separation", 5);
            card.AddChild(_selDetailsBox);

            // Tag + Model
            var rowLabel = new HBoxContainer();
            rowLabel.AddThemeConstantOverride("separation", 6);
            _selDetailsBox.AddChild(rowLabel);
            rowLabel.AddChild(new Label { Text = "Tag:", CustomMinimumSize = new Vector2(56, 0) });
            _selLabelEdit = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = "e.g. 0400" };
            _selLabelEdit.TextChanged += txt =>
            {
                if (_syncingUi || string.IsNullOrEmpty(_canvas.SelectedId)) return;
                _roomManager.RenameDevice(_canvas.SelectedId, txt);
            };
            rowLabel.AddChild(_selLabelEdit);

            var rowModel = new HBoxContainer();
            rowModel.AddThemeConstantOverride("separation", 6);
            _selDetailsBox.AddChild(rowModel);
            rowModel.AddChild(new Label { Text = "Model:", CustomMinimumSize = new Vector2(56, 0) });
            _selModelOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (var e in DeviceCatalog.Entries)
                _selModelOpt.AddItem(e.DisplayName);
            _selModelOpt.ItemSelected += idx =>
            {
                if (_syncingUi || string.IsNullOrEmpty(_canvas.SelectedId)) return;
                string newKey = DeviceCatalog.Entries[idx].Key;
                if (!_roomManager.ChangeDeviceModel(_canvas.SelectedId, newKey))
                {
                    _canvas.ShowWarning("Cannot switch to larger model here — overlaps neighbor.");
                    RefreshInspector();
                }
            };
            rowModel.AddChild(_selModelOpt);

            // Position X / Z
            var posRow = new HBoxContainer();
            posRow.AddThemeConstantOverride("separation", 6);
            _selDetailsBox.AddChild(posRow);
            posRow.AddChild(new Label { Text = "X:" });
            _selPosXSpin = new SpinBox { MinValue = -22, MaxValue = 22, Step = 0.05, Suffix = "m", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _selPosXSpin.ValueChanged += _ => ApplySelectedPosFromUi();
            posRow.AddChild(_selPosXSpin);
            posRow.AddChild(new Label { Text = "Z:" });
            _selPosZSpin = new SpinBox { MinValue = -19, MaxValue = 19, Step = 0.05, Suffix = "m", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _selPosZSpin.ValueChanged += _ => ApplySelectedPosFromUi();
            posRow.AddChild(_selPosZSpin);

            // Fine Rotation
            _selDetailsBox.AddChild(new Label { Text = "Rotation (0°=N, 90°=E, 180°=S, 270°=W):" });
            var yawControlRow = new HBoxContainer();
            yawControlRow.AddThemeConstantOverride("separation", 6);
            _selDetailsBox.AddChild(yawControlRow);
            _selYawSlider = new HSlider { MinValue = 0, MaxValue = 359.9, Step = 0.1, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _selYawSlider.ValueChanged += val => { if (!_syncingUi) ApplySelectedYaw((float)val); };
            yawControlRow.AddChild(_selYawSlider);

            _selYawSpin = new SpinBox { MinValue = 0, MaxValue = 359.9, Step = 0.1, Suffix = "°", CustomMinimumSize = new Vector2(92, 0) };
            _selYawSpin.ValueChanged += val => { if (!_syncingUi) ApplySelectedYaw((float)val); };
            yawControlRow.AddChild(_selYawSpin);

            var nudgeRow = new HBoxContainer();
            nudgeRow.AddThemeConstantOverride("separation", 3);
            _selDetailsBox.AddChild(nudgeRow);
            foreach (float d in new[] { -15f, -5f, -1f, -0.5f, 0.5f, 1f, 5f, 15f })
            {
                var btn = new Button { Text = d > 0 ? $"+{d:0.#}" : $"{d:0.#}", SizeFlagsHorizontal = SizeFlags.ExpandFill };
                btn.AddThemeFontSizeOverride("font_size", 11);
                float delta = d;
                btn.Pressed += () => NudgeSelectedYaw(delta);
                nudgeRow.AddChild(btn);
            }

            var cardRow = new HBoxContainer();
            cardRow.AddThemeConstantOverride("separation", 4);
            _selDetailsBox.AddChild(cardRow);
            foreach (var pair in new[] { ("N 0°", 0f), ("E 90°", 90f), ("S 180°", 180f), ("W 270°", 270f) })
            {
                var btn = new Button { Text = pair.Item1, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                btn.AddThemeFontSizeOverride("font_size", 11);
                float ang = pair.Item2;
                btn.Pressed += () => ApplySelectedYaw(ang);
                cardRow.AddChild(btn);
            }

            var snapSelBtn = new Button
            {
                Text = "Snap Selected to Grid Lines (G)",
                TooltipText = "Snaps selected device position to grid and angle to nearest 90° cardinal line"
            };
            snapSelBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.14f, 0.44f, 0.56f), new Color(0.32f, 0.86f, 0.96f)));
            snapSelBtn.Pressed += SnapSelectedToGrid;
            _selDetailsBox.AddChild(snapSelBtn);

            // TCP/IP Settings for Selected Device
            var tcpHdr = new Label { Text = "TCP/IP Endpoint" };
            tcpHdr.AddThemeColorOverride("font_color", new Color(0.55f, 0.85f, 1.0f));
            _selDetailsBox.AddChild(tcpHdr);

            var tcpGrid = new GridContainer { Columns = 2 };
            tcpGrid.AddThemeConstantOverride("h_separation", 6);
            tcpGrid.AddThemeConstantOverride("v_separation", 4);
            _selDetailsBox.AddChild(tcpGrid);

            tcpGrid.AddChild(new Label { Text = "Host / IP:" });
            _selHostEdit = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = "127.0.0.1", SelectAllOnFocus = true };
            _selHostEdit.TextChanged += _ => ApplySelectedConnectionFromUi();
            tcpGrid.AddChild(_selHostEdit);

            tcpGrid.AddChild(new Label { Text = "Port:" });
            _selPortSpin = new SpinBox { MinValue = 1, MaxValue = 65535, Step = 1, UpdateOnTextChanged = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _selPortSpin.GetLineEdit().SelectAllOnFocus = true;
            _selPortSpin.ValueChanged += _ => ApplySelectedConnectionFromUi();
            tcpGrid.AddChild(_selPortSpin);

            tcpGrid.AddChild(new Label { Text = "LU Name:" });
            _selLuEdit = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = "optional" };
            _selLuEdit.TextChanged += _ => ApplySelectedConnectionFromUi();
            tcpGrid.AddChild(_selLuEdit);

            _selExtraOptLabel = new Label { Text = "Protocol:" };
            tcpGrid.AddChild(_selExtraOptLabel);
            _selExtraOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _selExtraOpt.ItemSelected += _ => ApplySelectedConnectionFromUi();
            tcpGrid.AddChild(_selExtraOpt);

            _selAutoConnCheck = new CheckBox { Text = "Auto-connect on startup" };
            _selAutoConnCheck.Toggled += _ => ApplySelectedConnectionFromUi();
            _selDetailsBox.AddChild(_selAutoConnCheck);

            _selConnStatusLabel = new Label { Text = "Status: Offline", ClipText = true };
            _selDetailsBox.AddChild(_selConnStatusLabel);

            var connBtnRow = new HBoxContainer();
            connBtnRow.AddThemeConstantOverride("separation", 6);
            _selDetailsBox.AddChild(connBtnRow);

            _selConnectBtn = new Button { Text = "Connect", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _selConnectBtn.Pressed += async () =>
            {
                var node = _roomManager.FindNode(_canvas.SelectedId);
                if (node == null) return;
                if (node.IsConnected) node.Disconnect();
                else await node.ConnectAsync();
                RefreshInspector();
                _canvas.QueueRedraw();
            };
            connBtnRow.AddChild(_selConnectBtn);

            _selOpenBtn = new Button { Text = "Open View", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _selOpenBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.16f, 0.42f, 0.68f), new Color(0.40f, 0.72f, 1.0f)));
            _selOpenBtn.Pressed += () =>
            {
                var node = _roomManager.FindNode(_canvas.SelectedId);
                if (node != null) OpenDeviceRequested?.Invoke(node);
            };
            connBtnRow.AddChild(_selOpenBtn);

            // Duplicate / Remove
            var actRow = new HBoxContainer();
            actRow.AddThemeConstantOverride("separation", 6);
            _selDetailsBox.AddChild(actRow);
            var dupBtn = new Button { Text = "Duplicate", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            dupBtn.Pressed += () =>
            {
                if (string.IsNullOrEmpty(_canvas.SelectedId)) return;
                var dup = _roomManager.DuplicateDevice(_canvas.SelectedId);
                if (dup != null) _canvas.SetSelectedId(dup.Id);
            };
            actRow.AddChild(dupBtn);

            var remBtn = new Button { Text = "Remove (Del)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            remBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.65f, 0.18f, 0.18f), new Color(0.95f, 0.38f, 0.34f)));
            remBtn.Pressed += RemoveSelectedDevice;
            actRow.AddChild(remBtn);
        }

        private void BuildAddCatalogCards(VBoxContainer parent)
        {
            foreach (DeviceCategory cat in Enum.GetValues(typeof(DeviceCategory)))
            {
                string title = cat switch
                {
                    DeviceCategory.Terminal => "Place Terminals (IBM 3270 & DEC VT)",
                    DeviceCategory.HardcopyTerminal => "Place Printing Terminals (DECwriter / ASR-33)",
                    DeviceCategory.Printer => "Place Printers (Line & Cluster Printers)",
                    DeviceCategory.CardEquipment => "Place Card Equipment (Keypunch & Reader)",
                    DeviceCategory.Lighting => "Place Lighting (Wall Sconces & Disco Ball)",
                    DeviceCategory.OfficeProp => "Place Office Props (Water Cooler, Coffee, Files, Board)",
                    _ => "Place Cubicle Partitions"
                };
                var card = CreateCard(parent, title);
                if (cat == DeviceCategory.Partition)
                {
                    var drawRow = new HBoxContainer();
                    drawRow.AddThemeConstantOverride("separation", 6);
                    card.AddChild(drawRow);

                    var btnDrawSolid = new Button
                    {
                        Text = "Draw Straight Wall",
                        TooltipText = "Draw custom-length straight cubicle walls on the blueprint (snaps to 45°/90° & attaches flush to walls)",
                        SizeFlagsHorizontal = SizeFlags.ExpandFill
                    };
                    btnDrawSolid.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.14f, 0.44f, 0.56f), new Color(0.32f, 0.78f, 0.96f)));
                    btnDrawSolid.Pressed += () => ToggleDrawWallMode("Part180");
                    drawRow.AddChild(btnDrawSolid);

                    var btnDrawGlass = new Button
                    {
                        Text = "Draw Glass Wall",
                        TooltipText = "Draw custom-length straight glass-top cubicle walls on the blueprint (snaps to 45°/90° & attaches flush to walls)",
                        SizeFlagsHorizontal = SizeFlags.ExpandFill
                    };
                    btnDrawGlass.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.16f, 0.42f, 0.62f), new Color(0.38f, 0.80f, 1.0f)));
                    btnDrawGlass.Pressed += () => ToggleDrawWallMode("Part180Glass");
                    drawRow.AddChild(btnDrawGlass);
                }
                foreach (var entry in DeviceCatalog.GetByCategory(cat))
                    AddCatalogRow(card, entry);
            }
        }

        private void AddCatalogRow(VBoxContainer container, DeviceCatalogEntry entry)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);
            container.AddChild(row);

            var addBtn = new Button
            {
                Text = $"+ {entry.DisplayName}",
                TooltipText = entry.Description,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Alignment = HorizontalAlignment.Left,
                ClipText = true
            };
            addBtn.Pressed += () =>
            {
                int savedScroll = _sidebarScroll?.ScrollVertical ?? 0;
                float prevCatY = _catalogRoot?.Position.Y ?? 0f;
                float dx = _player != null ? _player.Position.X : 0f;
                float dz = _player != null ? _player.Position.Z - 1.5f : 0f;
                var rec = _roomManager.AddDevice(entry.Key, dx, dz, yawDeg: 180f);
                if (rec != null)
                {
                    _canvas.CancelPendingPlacement();
                    _canvas.SetSelectedId(rec.Id);
                    PreserveSidebarScrollAfterLayout(savedScroll, prevCatY);
                }
                else if (entry.ModelType == DeviceModelType.DiscoBall && _roomManager.HasDiscoBallInstalled())
                {
                    if (_statusLabel != null)
                        _statusLabel.Text = "Only one Mirror Disco Ball can be installed in the room.";
                }
            };
            row.AddChild(addBtn);

            var placeBtn = new Button
            {
                Text = "Place",
                TooltipText = "Click on the blueprint to place at an exact spot & angle",
                CustomMinimumSize = new Vector2(52, 0)
            };
            placeBtn.Pressed += () =>
            {
                if (entry.ModelType == DeviceModelType.DiscoBall && _roomManager.HasDiscoBallInstalled())
                {
                    if (_statusLabel != null)
                        _statusLabel.Text = "Only one Mirror Disco Ball can be installed in the room.";
                    return;
                }
                int savedScroll = _sidebarScroll?.ScrollVertical ?? 0;
                _canvas.BeginPendingPlacement(entry.Key);
                Callable.From(() =>
                {
                    if (GodotObject.IsInstanceValid(_sidebarScroll))
                        _sidebarScroll.ScrollVertical = savedScroll;
                }).CallDeferred();
            };
            row.AddChild(placeBtn);
        }

        private void PreserveSidebarScrollAfterLayout(int savedScroll, float prevCatalogY)
        {
            if (_sidebarScroll == null) return;
            Callable.From(() =>
            {
                if (!GodotObject.IsInstanceValid(_sidebarScroll)) return;
                float deltaY = (_catalogRoot != null && GodotObject.IsInstanceValid(_catalogRoot))
                    ? (_catalogRoot.Position.Y - prevCatalogY)
                    : 0f;
                int target = savedScroll > 80 ? Math.Max(0, savedScroll + Mathf.RoundToInt(deltaY)) : savedScroll;
                _sidebarScroll.ScrollVertical = target;
            }).CallDeferred();
        }

        private void BuildProfilesCard(VBoxContainer parent)
        {
            var card = CreateCard(parent, "User Profiles (Room, Connections & Graphics)", new Color(0.32f, 0.78f, 0.96f, 0.85f));

            _profileActiveLabel = new Label
            {
                Text = $"Active Profile: {ProfileManager.ActiveProfileName}",
                ClipText = true
            };
            _profileActiveLabel.AddThemeColorOverride("font_color", new Color(0.55f, 0.95f, 0.72f));
            card.AddChild(_profileActiveLabel);

            _profilePathLabel = new Label
            {
                Text = ProfileManager.ActiveProfileDirectory,
                ClipText = true,
                TooltipText = ProfileManager.ActiveProfileDirectory
            };
            _profilePathLabel.AddThemeFontSizeOverride("font_size", 10);
            _profilePathLabel.AddThemeColorOverride("font_color", new Color(0.65f, 0.74f, 0.84f));
            card.AddChild(_profilePathLabel);

            var loadRow = new HBoxContainer();
            loadRow.AddThemeConstantOverride("separation", 6);
            card.AddChild(loadRow);
            _savedLayoutsOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            loadRow.AddChild(_savedLayoutsOpt);

            var loadBtn = new Button { Text = "Load" };
            loadBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.16f, 0.42f, 0.68f), new Color(0.40f, 0.72f, 1.0f)));
            loadBtn.Pressed += () =>
            {
                if (_savedLayoutsOpt.ItemCount == 0 || _savedLayoutsOpt.Selected < 0) return;
                string nm = _savedLayoutsOpt.GetItemText(_savedLayoutsOpt.Selected);
                SwitchToProfile(nm);
            };
            loadRow.AddChild(loadBtn);

            var delBtn = new Button { Text = "Del", TooltipText = "Delete selected profile" };
            delBtn.Pressed += () =>
            {
                if (_savedLayoutsOpt.ItemCount <= 1 || _savedLayoutsOpt.Selected < 0)
                {
                    _statusLabel.Text = "Cannot delete the last remaining profile.";
                    return;
                }
                string nm = _savedLayoutsOpt.GetItemText(_savedLayoutsOpt.Selected);
                if (ProfileManager.DeleteProfile(nm))
                {
                    SwitchToProfile(ProfileManager.ActiveProfileName);
                    _statusLabel.Text = $"Deleted profile '{nm}'.";
                }
            };
            loadRow.AddChild(delBtn);

            var saveRow = new HBoxContainer();
            saveRow.AddThemeConstantOverride("separation", 6);
            card.AddChild(saveRow);
            _saveNameEdit = new LineEdit { PlaceholderText = "New or target profile name...", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            saveRow.AddChild(_saveNameEdit);

            var saveAsBtn = new Button { Text = "Save As", TooltipText = "Save current room, connections & graphics to this profile" };
            saveAsBtn.Pressed += () =>
            {
                string nm = string.IsNullOrWhiteSpace(_saveNameEdit.Text) ? ProfileManager.ActiveProfileName : _saveNameEdit.Text.Trim();
                string saved = ProfileManager.SaveProfileSnapshot(nm, _roomManager.Layout, _gfxMgr.Current);
                RefreshSavedLayoutsList();
                RefreshAllTabs();
                _statusLabel.Text = $"Saved profile '{saved}' (layout, connections & graphics).";
            };
            saveRow.AddChild(saveAsBtn);

            var newProfBtn = new Button { Text = "New", TooltipText = "Create a new profile with a fresh logical room layout" };
            newProfBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.14f, 0.46f, 0.28f), new Color(0.28f, 0.82f, 0.48f)));
            newProfBtn.Pressed += () =>
            {
                string nm = string.IsNullOrWhiteSpace(_saveNameEdit.Text)
                    ? $"Room_{ProfileManager.ListProfiles().Count + 1}"
                    : _saveNameEdit.Text.Trim();
                _roomManager.DisconnectAllDevices();
                string created = ProfileManager.SwitchActiveProfile(nm);
                _roomManager.GenerateNewLogicalRoom(roomName: created);
                _gfxMgr.SaveToDisk();
                _player?.ResetToDefaultSpawn();
                _canvas.SetSelectedId("");
                RefreshSavedLayoutsList();
                RefreshAllTabs();
                _statusLabel.Text = $"Created new profile '{created}' with a logical room layout.";
            };
            saveRow.AddChild(newProfBtn);

            var resetRow = new HBoxContainer();
            resetRow.AddThemeConstantOverride("separation", 6);
            card.AddChild(resetRow);

            var clearBtn = new Button { Text = "Clear Room", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            clearBtn.Pressed += () =>
            {
                _roomManager.ClearAllDevices();
                _canvas.SetSelectedId("");
            };
            resetRow.AddChild(clearBtn);

            _resetConfirmBtn = new Button { Text = "New Logical Room", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _resetConfirmBtn.Pressed += () =>
            {
                if (!_confirmingReset)
                {
                    _confirmingReset = true;
                    _resetConfirmBtn.Text = "Confirm Generate?";
                }
                else
                {
                    _confirmingReset = false;
                    _resetConfirmBtn.Text = "New Logical Room";
                    _roomManager.ResetToStarterLayout();
                    _player?.ResetToDefaultSpawn();
                    _canvas.SetSelectedId("");
                    _statusLabel.Text = "Generated a fresh logical room layout.";
                }
            };
            resetRow.AddChild(_resetConfirmBtn);

            // One-click curated Room Presets (Mainframe BullPen, Cubicle Farm, Print & Card Center, Compact Ops)
            var presetRow = new HBoxContainer();
            presetRow.AddThemeConstantOverride("separation", 6);
            card.AddChild(presetRow);

            var presetOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (var p in RoomLayoutData.RoomPresets)
                presetOpt.AddItem(p.Label);
            presetRow.AddChild(presetOpt);

            var applyPresetBtn = new Button { Text = "Load Preset", TooltipText = "Replace current room layout with the selected curated floor-plan preset" };
            applyPresetBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.16f, 0.42f, 0.62f), new Color(0.38f, 0.78f, 0.98f)));
            applyPresetBtn.Pressed += () =>
            {
                int idx = Mathf.Clamp(presetOpt.Selected, 0, RoomLayoutData.RoomPresets.Length - 1);
                var chosen = RoomLayoutData.RoomPresets[idx];
                _roomManager.DisconnectAllDevices();
                _roomManager.ApplyRoomPreset(chosen.Key);
                _player?.ResetToDefaultSpawn();
                _canvas.SetSelectedId("");
                _statusLabel.Text = $"Loaded preset layout: {chosen.Label}.";
            };
            presetRow.AddChild(applyPresetBtn);

            RefreshSavedLayoutsList();
        }

        private void SwitchToProfile(string profileName)
        {
            if (string.IsNullOrWhiteSpace(profileName)) return;
            _roomManager.DisconnectAllDevices();
            string active = ProfileManager.SwitchActiveProfile(profileName);

            var layout = RoomLayoutStorage.LoadActiveOrStarter();
            _roomManager.LoadLayout(layout, saveAsActive: true);

            _gfxMgr.LoadFromDisk();
            _gfxMgr.Apply(_gfxMgr.Current, GetViewport(), _arch.RoomEnvironment, _player.Camera, _arch.ShadowKeyLights, saveToDisk: false);
            _gfxPanel?.RefreshFromCurrent();

            _player?.ResetToDefaultSpawn();
            _canvas.SetSelectedId("");
            RefreshSavedLayoutsList();
            RefreshAllTabs();
            _statusLabel.Text = $"Loaded profile '{active}' (room layout, connections & graphics).";
        }

        // =====================================================================
        // TAB 1: CONNECTIONS (TCP/IP)
        // =====================================================================
        private void BuildConnectionsTab()
        {
            var tab = new MarginContainer { Name = "Connections (TCP/IP)" };
            tab.AddThemeConstantOverride("margin_left", 10);
            tab.AddThemeConstantOverride("margin_right", 10);
            tab.AddThemeConstantOverride("margin_top", 10);
            tab.AddThemeConstantOverride("margin_bottom", 10);
            _tabs.AddChild(tab);

            var vbox = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            vbox.AddThemeConstantOverride("separation", 10);
            tab.AddChild(vbox);

            // Global defaults bar
            var defCard = CreateCard(vbox, "Default Mainframe / Host TCP/IP Settings");
            var defRow = new HBoxContainer();
            defRow.AddThemeConstantOverride("separation", 8);
            defCard.AddChild(defRow);

            defRow.AddChild(new Label { Text = "Default Host/IP:" });
            _defHostEdit = new LineEdit { CustomMinimumSize = new Vector2(160, 0), PlaceholderText = "127.0.0.1", SelectAllOnFocus = true };
            defRow.AddChild(_defHostEdit);

            defRow.AddChild(new Label { Text = "TN3270 Port:" });
            _defTnPortSpin = new SpinBox { MinValue = 1, MaxValue = 65535, Step = 1, UpdateOnTextChanged = true, CustomMinimumSize = new Vector2(88, 0) };
            _defTnPortSpin.GetLineEdit().SelectAllOnFocus = true;
            defRow.AddChild(_defTnPortSpin);

            defRow.AddChild(new Label { Text = "Line Printer Port:" });
            _defLpPortSpin = new SpinBox { MinValue = 1, MaxValue = 65535, Step = 1, UpdateOnTextChanged = true, CustomMinimumSize = new Vector2(88, 0) };
            _defLpPortSpin.GetLineEdit().SelectAllOnFocus = true;
            defRow.AddChild(_defLpPortSpin);

            var applyDefBtn = new Button { Text = "Apply Defaults to All" };
            applyDefBtn.Pressed += () =>
            {
                _roomManager.ApplyDefaultsToAllDevices(_defHostEdit.Text, (int)_defTnPortSpin.Value, (int)_defLpPortSpin.Value);
                RebuildConnectionsRows();
                _connTabStatusLabel.Text = "Applied default TCP/IP host & ports to all placed devices.";
            };
            defRow.AddChild(applyDefBtn);

            defRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

            var connAllBtn = new Button { Text = "Connect All" };
            connAllBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.14f, 0.46f, 0.28f), new Color(0.28f, 0.82f, 0.48f)));
            connAllBtn.Pressed += async () =>
            {
                _connTabStatusLabel.Text = "Connecting all devices...";
                await _roomManager.ConnectAllDevicesAsync();
                RebuildConnectionsRows();
                _connTabStatusLabel.Text = "Connect All complete.";
            };
            defRow.AddChild(connAllBtn);

            var discAllBtn = new Button { Text = "Disconnect All" };
            discAllBtn.Pressed += () =>
            {
                _roomManager.DisconnectAllDevices();
                RebuildConnectionsRows();
                _connTabStatusLabel.Text = "Disconnected all devices.";
            };
            defRow.AddChild(discAllBtn);

            // Devices table
            var scroll = new ScrollContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
            };
            vbox.AddChild(scroll);

            _connRowsBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _connRowsBox.AddThemeConstantOverride("separation", 6);
            scroll.AddChild(_connRowsBox);

            _connTabStatusLabel = new Label { Text = "Configure any terminal (TN3270/TN3270E) or printer (Raw TCP / TN3270E 3287) endpoint below." };
            _connTabStatusLabel.AddThemeColorOverride("font_color", new Color(0.75f, 0.88f, 0.98f));
            vbox.AddChild(_connTabStatusLabel);
        }

        private void RebuildConnectionsRows()
        {
            if (_connRowsBox == null || _roomManager?.Layout == null) return;

            _syncingUi = true;
            _defHostEdit.Text = _roomManager.Layout.DefaultHost ?? "127.0.0.1";
            _defTnPortSpin.Value = _roomManager.Layout.DefaultTn3270Port;
            _defLpPortSpin.Value = _roomManager.Layout.DefaultLinePrinterPort;
            _syncingUi = false;

            for (int i = _connRowsBox.GetChildCount() - 1; i >= 0; i--)
            {
                var c = _connRowsBox.GetChild(i);
                _connRowsBox.RemoveChild(c);
                c.QueueFree();
            }

            if (_roomManager.Layout.Devices.Count == 0)
            {
                _connRowsBox.AddChild(new Label { Text = "No terminals or printers placed yet. Use the 'Room & Placement' tab to add devices." });
                return;
            }

            foreach (var rec in _roomManager.Layout.Devices)
            {
                var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                if (entry.ModelType == DeviceModelType.Keypunch029 ||
                    entry.Category == DeviceCategory.Partition ||
                    entry.Category == DeviceCategory.Lighting ||
                    entry.Category == DeviceCategory.OfficeProp)
                    continue;
                var node = _roomManager.FindNode(rec.Id);

                var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                card.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeSectionCard());
                _connRowsBox.AddChild(card);

                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 8);
                card.AddChild(row);

                var nameLbl = new Label
                {
                    Text = $"[{rec.Label}] {entry.ShortLabel} ({entry.Category})",
                    CustomMinimumSize = new Vector2(185, 0),
                    ClipText = true
                };
                nameLbl.AddThemeColorOverride("font_color",
                    entry.Category == DeviceCategory.Terminal ? new Color(0.45f, 0.92f, 0.62f) : new Color(0.78f, 0.86f, 0.98f));
                row.AddChild(nameLbl);

                var hostEdit = new LineEdit { Text = rec.Host ?? "127.0.0.1", CustomMinimumSize = new Vector2(145, 0), PlaceholderText = "Host/IP", SelectAllOnFocus = true };
                row.AddChild(hostEdit);

                var portSpin = new SpinBox { MinValue = 1, MaxValue = 65535, Step = 1, UpdateOnTextChanged = true, Value = rec.Port, CustomMinimumSize = new Vector2(88, 0) };
                portSpin.GetLineEdit().SelectAllOnFocus = true;
                row.AddChild(portSpin);

                var luEdit = new LineEdit { Text = rec.LuName ?? "", CustomMinimumSize = new Vector2(80, 0), PlaceholderText = "LU" };
                row.AddChild(luEdit);

                var extraOpt = new OptionButton { CustomMinimumSize = new Vector2(145, 0) };
                bool isVt = entry.ModelType == DeviceModelType.TerminalVt100 ||
                            entry.ModelType == DeviceModelType.TerminalVt220 ||
                            entry.ModelType == DeviceModelType.TerminalDasherD2;
                bool isHardcopy = entry.Category == DeviceCategory.HardcopyTerminal;
                if (isVt || isHardcopy)
                {
                    extraOpt.AddItem("Telnet / Raw TCP");
                    extraOpt.AddItem("SSH");
                    extraOpt.Selected = rec.UseSsh ? 1 : 0;
                    luEdit.PlaceholderText = "SSH User";
                    luEdit.Text = rec.SshUsername ?? "";
                    luEdit.Editable = rec.UseSsh;
                }
                else if (entry.Category == DeviceCategory.Terminal)
                {
                    for (int i = 0; i < TerminalModelLabels.Length; i++) extraOpt.AddItem(TerminalModelLabels[i]);
                    int selIdx = Array.FindIndex(TerminalModelKeys, k => string.Equals(k, rec.TerminalModel, StringComparison.OrdinalIgnoreCase));
                    extraOpt.Selected = selIdx >= 0 ? selIdx : 0;
                }
                else if (entry.ModelType == DeviceModelType.CardReader3505)
                {
                    extraOpt.AddItem("On-Demand TCP (Sockdev)");
                    extraOpt.Selected = 0;
                    extraOpt.Disabled = true;
                }
                else
                {
                    extraOpt.AddItem("Raw TCP (Sockdev)");
                    extraOpt.AddItem("TN3270E (3287)");
                    extraOpt.Selected = string.Equals(rec.PrinterProtocol, "Tn3270E", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                }
                row.AddChild(extraOpt);

                var autoChk = new CheckBox { Text = "Auto", ButtonPressed = rec.AutoConnect, Disabled = entry.ModelType == DeviceModelType.CardReader3505 };
                row.AddChild(autoChk);

                string devId = rec.Id;
                void CommitRow()
                {
                    if (_syncingUi) return;
                    if (isVt || isHardcopy)
                    {
                        bool useSsh = extraOpt.Selected == 1;
                        if (rec.UseSsh != useSsh)
                        {
                            rec.UseSsh = useSsh;
                            if (useSsh && (int)portSpin.Value == 23)
                                portSpin.Value = 22;
                            else if (!useSsh && (int)portSpin.Value == 22)
                                portSpin.Value = 23;
                        }
                        luEdit.Editable = useSsh;
                        rec.SshUsername = luEdit.Text.Trim();
                    }
                    string extra = entry.Category == DeviceCategory.Terminal
                        ? TerminalModelKeys[Mathf.Clamp(extraOpt.Selected, 0, TerminalModelKeys.Length - 1)]
                        : (extraOpt.Selected == 1 ? "Tn3270E" : "RawTcp");
                    _committingConnRow = true;
                    try
                    {
                        _roomManager.UpdateDeviceConnection(devId, hostEdit.Text, (int)portSpin.Value, (isVt || isHardcopy) ? "" : luEdit.Text, extra, autoChk.ButtonPressed);
                    }
                    finally
                    {
                        _committingConnRow = false;
                    }
                }

                hostEdit.TextChanged += _ => CommitRow();
                portSpin.ValueChanged += _ => CommitRow();
                luEdit.TextChanged += _ => CommitRow();
                extraOpt.ItemSelected += _ => CommitRow();
                autoChk.Toggled += _ => CommitRow();

                bool isConn = node != null && node.IsConnected;
                var statusLbl = new Label
                {
                    Text = node != null ? node.ConnectionStatusText : "Offline",
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    ClipText = true
                };
                statusLbl.AddThemeColorOverride("font_color", isConn ? new Color(0.45f, 0.95f, 0.55f) : new Color(0.75f, 0.80f, 0.88f));
                row.AddChild(statusLbl);

                bool isOnDemandReader = entry.ModelType == DeviceModelType.CardReader3505;
                var connBtn = new Button
                {
                    Text = isOnDemandReader ? "On-Demand" : (isConn ? "Disconnect" : "Connect"),
                    Disabled = isOnDemandReader,
                    CustomMinimumSize = new Vector2(96, 0)
                };
                connBtn.Pressed += async () =>
                {
                    CommitRow();
                    var n = _roomManager.FindNode(devId);
                    if (n == null) return;
                    if (n.IsConnected) n.Disconnect();
                    else
                    {
                        connBtn.Disabled = true;
                        connBtn.Text = "...";
                        await n.ConnectAsync();
                    }
                    RebuildConnectionsRows();
                    _canvas.QueueRedraw();
                };
                row.AddChild(connBtn);

                var openBtn = new Button { Text = "Open", CustomMinimumSize = new Vector2(68, 0) };
                openBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.16f, 0.42f, 0.68f), new Color(0.40f, 0.72f, 1.0f)));
                openBtn.Pressed += () =>
                {
                    CommitRow();
                    var n = _roomManager.FindNode(devId);
                    if (n != null) OpenDeviceRequested?.Invoke(n);
                };
                row.AddChild(openBtn);
            }
        }

        // =====================================================================
        // SHARED HELPERS & STATE SYNC
        // =====================================================================
        private VBoxContainer CreateCard(VBoxContainer parent, string title, Color? borderCol = null)
        {
            var panel = new PanelContainer();
            panel.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeSectionCard(borderCol));
            parent.AddChild(panel);

            var vbox = new VBoxContainer();
            vbox.AddThemeConstantOverride("separation", 5);
            panel.AddChild(vbox);

            var hdr = new Label { Text = title };
            hdr.AddThemeFontSizeOverride("font_size", 13);
            hdr.AddThemeColorOverride("font_color", new Color(0.62f, 0.84f, 1.0f));
            vbox.AddChild(hdr);
            return vbox;
        }

        private void AddLegendChip(HBoxContainer row, Color col, string label)
        {
            var box = new HBoxContainer();
            box.AddThemeConstantOverride("separation", 4);
            var swatch = new ColorRect { Color = col, CustomMinimumSize = new Vector2(12, 12), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            box.AddChild(swatch);
            var lbl = new Label { Text = label };
            lbl.AddThemeFontSizeOverride("font_size", 12);
            box.AddChild(lbl);
            row.AddChild(box);
        }

        private void ToggleEditMode()
        {
            _canvas.EditMode = !_canvas.EditMode;
            if (!_canvas.EditMode)
            {
                _canvas.CancelPendingPlacement();
                _canvas.CancelDrawWallMode(silent: true);
                _canvas.SetSelectedId("");
            }
            _editModeBtn.Text = _canvas.EditMode ? "Mode: Edit Layout" : "Mode: View / Teleport";
            _sidebarScroll.Visible = _canvas.EditMode;
            if (_drawWallBtn != null) _drawWallBtn.Visible = _canvas.EditMode;
            if (_drawGlassWallBtn != null) _drawGlassWallBtn.Visible = _canvas.EditMode;
            RefreshDrawWallButtons();
            _canvas.QueueRedraw();
        }

        private void ToggleDrawWallMode(string modelKey)
        {
            if (!_canvas.EditMode)
                ToggleEditMode();
            if (string.Equals(_canvas.DrawWallModelKey, modelKey, StringComparison.OrdinalIgnoreCase))
                _canvas.CancelDrawWallMode();
            else
                _canvas.BeginDrawWallMode(modelKey);
            RefreshDrawWallButtons();
        }

        private void RefreshDrawWallButtons()
        {
            if (_drawWallBtn != null)
            {
                bool active = string.Equals(_canvas.DrawWallModelKey, "Part180", StringComparison.OrdinalIgnoreCase);
                _drawWallBtn.Text = active ? "Drawing Wall..." : "Draw Wall";
                if (active)
                    _drawWallBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.14f, 0.54f, 0.42f), new Color(0.32f, 0.96f, 0.72f)));
                else
                    _drawWallBtn.RemoveThemeStyleboxOverride("normal");
            }
            if (_drawGlassWallBtn != null)
            {
                bool active = string.Equals(_canvas.DrawWallModelKey, "Part180Glass", StringComparison.OrdinalIgnoreCase);
                _drawGlassWallBtn.Text = active ? "Drawing Glass..." : "Draw Glass";
                if (active)
                    _drawGlassWallBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.14f, 0.54f, 0.42f), new Color(0.32f, 0.96f, 0.72f)));
                else
                    _drawGlassWallBtn.RemoveThemeStyleboxOverride("normal");
            }
        }

        private void OnLayoutChanged()
        {
            RefreshAllTabs();
            _canvas.QueueRedraw();
        }

        public void RefreshAllTabs()
        {
            if (_roomManager?.Layout == null) return;
            var l = _roomManager.Layout;
            _headerLabel.Text = $"BULLPEN [{ProfileManager.ActiveProfileName}] — {l.RoomName} ({l.WidthMeters:0.#}m × {l.DepthMeters:0.#}m  •  {l.Devices.Count} units)";
            if (_profileActiveLabel != null)
                _profileActiveLabel.Text = $"Active Profile: {ProfileManager.ActiveProfileName}";
            if (_profilePathLabel != null)
            {
                _profilePathLabel.Text = ProfileManager.ActiveProfileDirectory;
                _profilePathLabel.TooltipText = ProfileManager.ActiveProfileDirectory;
            }

            _syncingUi = true;
            if (_roomNameEdit.Text != l.RoomName)
                _roomNameEdit.Text = l.RoomName ?? "Custom Computer Room";
            _widthSpin.Value = l.WidthMeters;
            _depthSpin.Value = l.DepthMeters;
            _heightSpin.Value = l.CeilingHeightMeters;

            _gridSnapOpt.Selected = l.GridSnapMeters switch
            {
                <= 0.06f => 0,
                <= 0.15f => 1,
                <= 0.35f => 2,
                <= 0.75f => 3,
                _ => 4
            };
            _rotStepOpt.Selected = l.RotationStepDegrees switch
            {
                <= 0.25f => 0,
                <= 0.75f => 1,
                <= 2.5f => 2,
                <= 8f => 3,
                <= 25f => 4,
                <= 60f => 5,
                _ => 6
            };
            if (_snapGridLinesCheck != null)
                _snapGridLinesCheck.ButtonPressed = l.SnapToGridLines;
            _syncingUi = false;

            RefreshInspector();
            if (_tabs != null && _tabs.CurrentTab == 1 && !_committingConnRow)
                RebuildConnectionsRows();
        }

        private void RefreshInspector()
        {
            var rec = _roomManager?.FindRecord(_canvas.SelectedId);
            if (rec == null)
            {
                _selEmptyLabel.Visible = true;
                _selDetailsBox.Visible = false;
                return;
            }

            var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
            var node = _roomManager.FindNode(rec.Id);

            int savedScroll = _sidebarScroll?.ScrollVertical ?? 0;
            float prevCatY = _catalogRoot?.Position.Y ?? 0f;

            _selEmptyLabel.Visible = false;
            _selDetailsBox.Visible = true;
            PreserveSidebarScrollAfterLayout(savedScroll, prevCatY);

            _syncingUi = true;
            if (_selLabelEdit.Text != rec.Label)
                _selLabelEdit.Text = rec.Label ?? "";

            for (int i = 0; i < DeviceCatalog.Entries.Length; i++)
            {
                if (string.Equals(DeviceCatalog.Entries[i].Key, rec.ModelKey, StringComparison.OrdinalIgnoreCase))
                {
                    _selModelOpt.Selected = i;
                    break;
                }
            }

            _selPosXSpin.Value = rec.PosX;
            _selPosZSpin.Value = rec.PosZ;
            _selYawSlider.Value = rec.YawDegrees;
            _selYawSpin.Value = rec.YawDegrees;

            if (_selHostEdit.Text != rec.Host)
                _selHostEdit.Text = rec.Host ?? "127.0.0.1";
            _selPortSpin.Value = rec.Port > 0 ? rec.Port : 3270;
            if (_selLuEdit.Text != rec.LuName)
                _selLuEdit.Text = rec.LuName ?? "";

            _selExtraOpt.Clear();
            bool isPartition = entry.Category == DeviceCategory.Partition ||
                               entry.Category == DeviceCategory.Lighting ||
                               entry.Category == DeviceCategory.OfficeProp;
            bool isKeypunch = entry.ModelType == DeviceModelType.Keypunch029;
            bool isCardReader = entry.ModelType == DeviceModelType.CardReader3505;
            bool isVt = entry.ModelType == DeviceModelType.TerminalVt100 ||
                        entry.ModelType == DeviceModelType.TerminalVt220 ||
                        entry.ModelType == DeviceModelType.TerminalDasherD2;
            bool isHardcopy = entry.Category == DeviceCategory.HardcopyTerminal;
            _selHostEdit.Editable = !isKeypunch && !isPartition;
            _selPortSpin.Editable = !isKeypunch && !isPartition;
            _selLuEdit.Editable = !isKeypunch && !isCardReader && !isVt && !isHardcopy && !isPartition;
            _selExtraOpt.Disabled = isKeypunch || isCardReader || isPartition;
            _selAutoConnCheck.Disabled = isKeypunch || isCardReader || isPartition;
            _selConnectBtn.Visible = !isKeypunch && !isCardReader && !isPartition;
            _selOpenBtn.Visible = !isPartition;

            if (isPartition)
            {
                _selExtraOptLabel.Text = "Structure:";
                _selExtraOpt.AddItem(entry.FootprintParts != null ? "Hollow Cubicle (Open Interior)" : "Acoustic Partition Wall");
                _selExtraOpt.Selected = 0;
            }
            else if (isVt || isHardcopy)
            {
                _selExtraOptLabel.Text = "Protocol:";
                _selExtraOpt.AddItem("Telnet / Raw TCP");
                _selExtraOpt.AddItem("SSH (Secure Shell)");
                _selExtraOpt.Selected = rec.UseSsh ? 1 : 0;
            }
            else if (entry.Category == DeviceCategory.Terminal)
            {
                _selExtraOptLabel.Text = "Screen Model:";
                foreach (string lbl in TerminalModelLabels) _selExtraOpt.AddItem(lbl);
                int mIdx = Array.FindIndex(TerminalModelKeys, k => string.Equals(k, rec.TerminalModel, StringComparison.OrdinalIgnoreCase));
                _selExtraOpt.Selected = mIdx >= 0 ? mIdx : 0;
            }
            else if (isKeypunch)
            {
                _selExtraOptLabel.Text = "Output:";
                _selExtraOpt.AddItem("Local CardDecks (.txt/.jcl)");
                _selExtraOpt.Selected = 0;
            }
            else if (isCardReader)
            {
                _selExtraOptLabel.Text = "Mode:";
                _selExtraOpt.AddItem("On-Demand TCP (Connect/Send/Close)");
                _selExtraOpt.Selected = 0;
            }
            else
            {
                _selExtraOptLabel.Text = "Protocol:";
                _selExtraOpt.AddItem("Raw TCP (Sockdev)");
                _selExtraOpt.AddItem("TN3270E (IBM-3287-1)");
                _selExtraOpt.Selected = string.Equals(rec.PrinterProtocol, "Tn3270E", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            }

            _selAutoConnCheck.ButtonPressed = rec.AutoConnect;
            bool conn = node != null && node.IsConnected;
            _selConnStatusLabel.Text = $"Status: {(node != null ? node.ConnectionStatusText : "Offline")}";
            _selConnStatusLabel.AddThemeColorOverride("font_color",
                conn ? new Color(0.45f, 0.95f, 0.55f) : new Color(0.84f, 0.88f, 0.94f));
            _selConnectBtn.Text = conn ? "Disconnect" : "Connect";
            _selOpenBtn.Text = entry.ModelType switch
            {
                DeviceModelType.Keypunch029 => "Open Keypunch",
                DeviceModelType.CardReader3505 => "Open Card Reader",
                DeviceModelType.TerminalVt100 or DeviceModelType.TerminalVt220 => "Open VT Terminal",
                DeviceModelType.TerminalDasherD2 => "Open Dasher D2",
                DeviceModelType.DecwriterIII or DeviceModelType.TeletypeAsr33 => "Open Printing Terminal",
                _ => entry.Category == DeviceCategory.Terminal ? "Open Terminal" : "Open Printer"
            };
            _syncingUi = false;
        }

        private void ApplyRoomSizeFromUi()
        {
            if (_syncingUi) return;
            if (!_roomManager.ApplyRoomSize((float)_widthSpin.Value, (float)_depthSpin.Value, (float)_heightSpin.Value, save: true, out string reason))
            {
                _syncingUi = true;
                _widthSpin.Value = _roomManager.Layout.WidthMeters;
                _depthSpin.Value = _roomManager.Layout.DepthMeters;
                _heightSpin.Value = _roomManager.Layout.CeilingHeightMeters;
                _syncingUi = false;
                _canvas.ShowWarning(string.IsNullOrEmpty(reason) ? "Cannot reduce room size — devices would overlap or not fit." : reason, 2.8);
            }
        }

        private void ApplyPrecisionFromUi()
        {
            if (_syncingUi) return;
            float snap = _gridSnapOpt.Selected switch
            {
                0 => 0.05f,
                1 => 0.10f,
                2 => 0.25f,
                3 => 0.50f,
                _ => 1.00f
            };
            float rot = _rotStepOpt.Selected switch
            {
                0 => 0.1f,
                1 => 0.5f,
                2 => 1f,
                3 => 5f,
                4 => 15f,
                5 => 45f,
                _ => 90f
            };
            bool snapLines = _snapGridLinesCheck == null || _snapGridLinesCheck.ButtonPressed;
            _roomManager.SetGridAndRotationStep(snap, rot, snapLines);
        }

        private void ApplySelectedPosFromUi()
        {
            if (_syncingUi || string.IsNullOrEmpty(_canvas.SelectedId)) return;
            _roomManager.MoveDevice(_canvas.SelectedId, (float)_selPosXSpin.Value, (float)_selPosZSpin.Value, checkOverlap: false, save: true);
            _canvas.QueueRedraw();
        }

        private void ApplySelectedConnectionFromUi()
        {
            if (_syncingUi || string.IsNullOrEmpty(_canvas.SelectedId)) return;
            var rec = _roomManager.FindRecord(_canvas.SelectedId);
            if (rec == null) return;
            var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);

            bool isVtOrHardcopy = entry.ModelType == DeviceModelType.TerminalVt100 ||
                                  entry.ModelType == DeviceModelType.TerminalVt220 ||
                                  entry.ModelType == DeviceModelType.TerminalDasherD2 ||
                                  entry.Category == DeviceCategory.HardcopyTerminal;
            if (isVtOrHardcopy)
            {
                bool useSsh = _selExtraOpt.Selected == 1;
                if (rec.UseSsh != useSsh)
                {
                    rec.UseSsh = useSsh;
                    _syncingUi = true;
                    if (useSsh && (int)_selPortSpin.Value == 23)
                        _selPortSpin.Value = 22;
                    else if (!useSsh && (int)_selPortSpin.Value == 22)
                        _selPortSpin.Value = 23;
                    _syncingUi = false;
                }
            }

            string extra = entry.Category == DeviceCategory.Terminal
                ? TerminalModelKeys[Mathf.Clamp(_selExtraOpt.Selected, 0, TerminalModelKeys.Length - 1)]
                : (_selExtraOpt.Selected == 1 ? "Tn3270E" : "RawTcp");

            _roomManager.UpdateDeviceConnection(
                rec.Id,
                _selHostEdit.Text,
                (int)_selPortSpin.Value,
                _selLuEdit.Text,
                extra,
                _selAutoConnCheck.ButtonPressed);
        }

        private void ApplySelectedYaw(float yawDeg)
        {
            if (string.IsNullOrEmpty(_canvas.SelectedId)) return;
            float norm = Obb2D.NormalizeYaw(yawDeg);
            _roomManager.RotateDevice(_canvas.SelectedId, norm, checkOverlap: false, save: true);
            _canvas.QueueRedraw();
        }

        private void NudgeSelectedYaw(float deltaDeg)
        {
            var rec = _roomManager?.FindRecord(_canvas.SelectedId);
            if (rec == null) return;
            ApplySelectedYaw(Mathf.Round((rec.YawDegrees + deltaDeg) * 10f) * 0.1f);
        }

        private void StepRotateSelected(float direction, float stepDeg, bool allowMultipleSnap)
        {
            var rec = _roomManager?.FindRecord(_canvas.SelectedId);
            if (rec == null) return;
            float nextYaw = RoomManager.StepSnapAngle(rec.YawDegrees, direction, stepDeg, allowMultipleSnap && _roomManager.Layout.SnapToGridLines);
            ApplySelectedYaw(nextYaw);
        }

        public void SnapSelectedToGrid()
        {
            if (string.IsNullOrEmpty(_canvas.SelectedId)) return;
            if (!_roomManager.SnapDeviceToGridLines(_canvas.SelectedId, snapAngleToCardinal: true, save: true))
                _canvas.ShowWarning("Cannot snap to grid here — overlaps neighbor.");
            else
            {
                var rec = _roomManager.FindRecord(_canvas.SelectedId);
                if (rec != null)
                    _statusLabel.Text = $"Snapped [{rec.Label}] to grid ({rec.PosX:0.00}m, {rec.PosZ:0.00}m, {rec.YawDegrees:0.#}°).";
                _canvas.QueueRedraw();
            }
        }

        private void RemoveSelectedDevice()
        {
            if (string.IsNullOrEmpty(_canvas.SelectedId)) return;
            _roomManager.RemoveDevice(_canvas.SelectedId);
            _canvas.SetSelectedId("");
        }

        private void RefreshSavedLayoutsList()
        {
            _savedLayoutsOpt.Clear();
            List<string> names = ProfileManager.ListProfiles();
            int activeIdx = 0;
            for (int i = 0; i < names.Count; i++)
            {
                _savedLayoutsOpt.AddItem(names[i]);
                if (string.Equals(names[i], ProfileManager.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
                    activeIdx = i;
            }
            if (_savedLayoutsOpt.ItemCount > 0)
                _savedLayoutsOpt.Selected = activeIdx;
        }

        public override void _Input(InputEvent @event)
        {
            if (!Visible) return;

            if (@event is InputEventKey key && key.Pressed && !key.Echo)
            {
                var focus = GetViewport().GuiGetFocusOwner();
                if (focus is LineEdit || focus is TextEdit || focus is SpinBox || (focus != null && focus.GetParent() is SpinBox))
                    return;

                if (_tabs.CurrentTab == 0 && key.Keycode == Key.Escape && _canvas.EditMode)
                {
                    if (_canvas.HandleEscapeInDrawMode())
                    {
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                    if (!string.IsNullOrEmpty(_canvas.PendingPlaceModelKey))
                    {
                        _canvas.CancelPendingPlacement();
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                }
                else if (_tabs.CurrentTab == 0 && (key.Keycode == Key.R || key.Keycode == Key.Bracketright || key.Keycode == Key.Bracketleft) && _canvas.EditMode)
                {
                    float dir = key.Keycode == Key.Bracketleft ? -1f : 1f;
                    float step = key.AltPressed ? 0.1f : (key.ShiftPressed ? 1f : _roomManager.Layout.RotationStepDegrees);
                    if (!string.IsNullOrEmpty(_canvas.PendingPlaceModelKey))
                    {
                        _canvas.RotateGhostStep(dir * step);
                        GetViewport().SetInputAsHandled();
                    }
                    else if (!string.IsNullOrEmpty(_canvas.SelectedId))
                    {
                        StepRotateSelected(dir, step, !key.AltPressed);
                        GetViewport().SetInputAsHandled();
                    }
                }
                else if (_tabs.CurrentTab == 0 && key.Keycode == Key.G && _canvas.EditMode)
                {
                    if (!string.IsNullOrEmpty(_canvas.SelectedId))
                    {
                        SnapSelectedToGrid();
                        GetViewport().SetInputAsHandled();
                    }
                }
                else if (_tabs.CurrentTab == 0 && (key.Keycode == Key.Delete || key.Keycode == Key.Backspace) && _canvas.EditMode)
                {
                    if (!string.IsNullOrEmpty(_canvas.PendingPlaceModelKey))
                    {
                        _canvas.CancelPendingPlacement();
                        GetViewport().SetInputAsHandled();
                    }
                    else if (!string.IsNullOrEmpty(_canvas.SelectedId))
                    {
                        RemoveSelectedDevice();
                        GetViewport().SetInputAsHandled();
                    }
                }
            }
            else if (@event is InputEventJoypadButton jb && jb.Pressed && _tabs.CurrentTab == 0 && _canvas.EditMode)
            {
                if (_roomManager?.Layout == null || _roomManager.Layout.Devices.Count == 0) return;

                // Ensure a device is selected when using gamepad D-Pad/buttons on the floor plan
                if (string.IsNullOrEmpty(_canvas.SelectedId))
                    _canvas.SetSelectedId(_roomManager.Layout.Devices[0].Id);

                if (jb.ButtonIndex == JoyButton.X)
                {
                    SnapSelectedToGrid();
                    GetViewport().SetInputAsHandled();
                }
                else if (jb.ButtonIndex == JoyButton.Y)
                {
                    // Cycle selected device on blueprint
                    var devs = _roomManager.Layout.Devices;
                    int idx = devs.FindIndex(d => string.Equals(d.Id, _canvas.SelectedId, StringComparison.OrdinalIgnoreCase));
                    _canvas.SetSelectedId(devs[(idx + 1) % devs.Count].Id);
                    GetViewport().SetInputAsHandled();
                }
                else if (jb.ButtonIndex == JoyButton.DpadUp || jb.ButtonIndex == JoyButton.DpadDown ||
                         jb.ButtonIndex == JoyButton.DpadLeft || jb.ButtonIndex == JoyButton.DpadRight)
                {
                    var rec = _roomManager.FindRecord(_canvas.SelectedId);
                    if (rec != null)
                    {
                        float step = _roomManager.Layout.GridSnapMeters;
                        float dx = jb.ButtonIndex == JoyButton.DpadRight ? step : (jb.ButtonIndex == JoyButton.DpadLeft ? -step : 0f);
                        float dz = jb.ButtonIndex == JoyButton.DpadDown ? step : (jb.ButtonIndex == JoyButton.DpadUp ? -step : 0f);
                        float tx = Mathf.Round((rec.PosX + dx) / step) * step;
                        float tz = Mathf.Round((rec.PosZ + dz) / step) * step;
                        if (!_roomManager.MoveDevice(rec.Id, tx, tz, checkOverlap: true, save: true))
                            _canvas.ShowWarning("Cannot move here — overlaps another unit.", 1.2);
                        else
                            _canvas.QueueRedraw();
                    }
                    GetViewport().SetInputAsHandled();
                }
            }
        }

        public override void _Process(double delta)
        {
            if (!Visible || _tabs == null || _tabs.CurrentTab != 0 || !_canvas.EditMode) return;
            if (!GamepadHelper.TryGetPrimaryDevice(out int joyId)) return;
            if (string.IsNullOrEmpty(_canvas.SelectedId)) return;

            double now = Time.GetTicksMsec() / 1000.0;
            if (now < _padTriggerRepeatUntil) return;

            float lt = GamepadHelper.GetTrigger(joyId, JoyAxis.TriggerLeft, 0.35f);
            float rt = GamepadHelper.GetTrigger(joyId, JoyAxis.TriggerRight, 0.35f);
            if (lt > 0f || rt > 0f)
            {
                float dir = rt > lt ? 1f : -1f;
                StepRotateSelected(dir, _roomManager.Layout.RotationStepDegrees, allowMultipleSnap: true);
                _padTriggerRepeatUntil = now + 0.18;
            }
        }
    }
}
