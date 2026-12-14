using System;
using BullPen.Core;
using BullPen.Player;
using BullPen.Room;
using Godot;

namespace BullPen.UI
{
    public partial class GraphicsSettingsPanel : MarginContainer
    {
        private static readonly (int W, int H)[] Resolutions =
        {
            (1280, 720),
            (1600, 900),
            (1920, 1080),
            (2560, 1440),
            (3840, 2160)
        };

        private static readonly int[] FpsCaps = { 0, 30, 60, 120, 144, 240 };

        private GraphicsSettingsManager _mgr;
        private DynamicRoomArchitecture _arch;
        private RoomPlayerController _player;
        private GraphicsSettingsData _draft;

        private OptionButton _dispModeOpt;
        private OptionButton _resOpt;
        private OptionButton _vsyncOpt;
        private OptionButton _fpsCapOpt;
        private HSlider _uiScaleSlider;
        private Label _uiScaleVal;

        private OptionButton _presetOpt;
        private HSlider _renderScaleSlider;
        private Label _renderScaleVal;
        private CheckBox _fsr2Check;
        private OptionButton _msaaOpt;
        private OptionButton _ssaaOpt;
        private CheckBox _taaCheck;
        private OptionButton _shadowOpt;
        private CheckBox _ssaoCheck;
        private CheckBox _glowCheck;
        private CheckBox _ssrCheck;
        private HSlider _brightnessSlider;
        private Label _brightnessVal;
        private HSlider _fovSlider;
        private Label _fovVal;
        private CheckBox _fpsCounterCheck;
        private CheckBox _audioMutedCheck;
        private CheckBox _autoStartAudioCheck;
        private CheckBox _printerSoundsCheck;
        private CheckBox _keyboardSoundsCheck;
        private CheckBox _paAnnouncementsCheck;
        private CheckBox _ambientHumCheck;
        private HSlider _masterVolSlider;
        private Label _masterVolVal;
        private HSlider _printerVolSlider;
        private Label _printerVolVal;
        private HSlider _kbdVolSlider;
        private Label _kbdVolVal;
        private HSlider _paVolSlider;
        private Label _paVolVal;
        private HSlider _ambientVolSlider;
        private Label _ambientVolVal;
        private HSlider _maxPrintSecSlider;
        private Label _maxPrintSecVal;
        private Label _savedMsg;

        public event Action TestPaRequested;

        private bool _syncing;

        public void Initialize(GraphicsSettingsManager mgr, DynamicRoomArchitecture arch, RoomPlayerController player)
        {
            _mgr = mgr;
            _arch = arch;
            _player = player;
            Name = "Graphics & Audio";

            AddThemeConstantOverride("margin_left", 8);
            AddThemeConstantOverride("margin_right", 8);
            AddThemeConstantOverride("margin_top", 8);
            AddThemeConstantOverride("margin_bottom", 8);

            BuildUi();
            RefreshFromCurrent();
        }

        public void RefreshFromCurrent()
        {
            _draft = _mgr.Current.Clone();
            SyncControlsFromDraft();
            if (_savedMsg != null) _savedMsg.Text = "";
        }

        private void BuildUi()
        {
            var root = new VBoxContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            root.AddThemeConstantOverride("separation", 10);
            AddChild(root);

            var scroll = new ScrollContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
            };
            root.AddChild(scroll);

            var scrollVBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            scrollVBox.AddThemeConstantOverride("separation", 12);
            scroll.AddChild(scrollVBox);

            var cols = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            cols.AddThemeConstantOverride("separation", 14);
            scrollVBox.AddChild(cols);

            // Left Column: Display & UI Scaling
            var leftCard = CreateSection(cols, "Display & UI Scaling");
            var leftGrid = new GridContainer { Columns = 2 };
            leftGrid.AddThemeConstantOverride("h_separation", 10);
            leftGrid.AddThemeConstantOverride("v_separation", 8);
            leftCard.AddChild(leftGrid);

            leftGrid.AddChild(new Label { Text = "Window Mode:" });
            _dispModeOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _dispModeOpt.AddItem("Windowed");
            _dispModeOpt.AddItem("Borderless Fullscreen");
            _dispModeOpt.AddItem("Exclusive Fullscreen");
            _dispModeOpt.ItemSelected += idx => { if (!_syncing) { _draft.DisplayMode = (int)idx; ApplyDraftLive(true); } };
            leftGrid.AddChild(_dispModeOpt);

            leftGrid.AddChild(new Label { Text = "Window Resolution:" });
            _resOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (var r in Resolutions) _resOpt.AddItem($"{r.W} × {r.H}");
            _resOpt.ItemSelected += idx =>
            {
                if (_syncing) return;
                _draft.ResolutionWidth = Resolutions[idx].W;
                _draft.ResolutionHeight = Resolutions[idx].H;
                ApplyDraftLive(true);
            };
            leftGrid.AddChild(_resOpt);

            leftGrid.AddChild(new Label { Text = "V-Sync:" });
            _vsyncOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _vsyncOpt.AddItem("Disabled");
            _vsyncOpt.AddItem("Enabled");
            _vsyncOpt.AddItem("Adaptive");
            _vsyncOpt.AddItem("Mailbox");
            _vsyncOpt.ItemSelected += idx => { if (!_syncing) { _draft.VSyncMode = (int)idx; ApplyDraftLive(true); } };
            leftGrid.AddChild(_vsyncOpt);

            leftGrid.AddChild(new Label { Text = "FPS Limit:" });
            _fpsCapOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (int c in FpsCaps) _fpsCapOpt.AddItem(c == 0 ? "Unlimited" : $"{c} FPS");
            _fpsCapOpt.ItemSelected += idx => { if (!_syncing) { _draft.MaxFps = FpsCaps[idx]; ApplyDraftLive(true); } };
            leftGrid.AddChild(_fpsCapOpt);

            leftGrid.AddChild(new Label { Text = "UI Scale:" });
            var uiScaleRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _uiScaleSlider = new HSlider { MinValue = 0.60, MaxValue = 1.75, Step = 0.05, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _uiScaleVal = new Label { CustomMinimumSize = new Vector2(54, 0), HorizontalAlignment = HorizontalAlignment.Right };
            _uiScaleSlider.ValueChanged += v =>
            {
                if (_syncing) return;
                _draft.UiScale = (float)v;
                _uiScaleVal.Text = $"{v * 100:0}%";
                ApplyDraftLive(true);
            };
            uiScaleRow.AddChild(_uiScaleSlider);
            uiScaleRow.AddChild(_uiScaleVal);
            leftGrid.AddChild(uiScaleRow);

            leftGrid.AddChild(new Label { Text = "Camera FOV:" });
            var fovRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _fovSlider = new HSlider { MinValue = 58, MaxValue = 100, Step = 1, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _fovVal = new Label { CustomMinimumSize = new Vector2(54, 0), HorizontalAlignment = HorizontalAlignment.Right };
            _fovSlider.ValueChanged += v =>
            {
                if (_syncing) return;
                _draft.CameraFov = (float)v;
                _fovVal.Text = $"{v:0}°";
                ApplyDraftLive(true);
            };
            fovRow.AddChild(_fovSlider);
            fovRow.AddChild(_fovVal);
            leftGrid.AddChild(fovRow);

            leftGrid.AddChild(new Label { Text = "Brightness:" });
            var briRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _brightnessSlider = new HSlider { MinValue = 0.65, MaxValue = 1.55, Step = 0.05, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _brightnessVal = new Label { CustomMinimumSize = new Vector2(54, 0), HorizontalAlignment = HorizontalAlignment.Right };
            _brightnessSlider.ValueChanged += v =>
            {
                if (_syncing) return;
                _draft.AmbientBrightness = (float)v;
                _brightnessVal.Text = $"{v * 100:0}%";
                ApplyDraftLive(true);
            };
            briRow.AddChild(_brightnessSlider);
            briRow.AddChild(_brightnessVal);
            leftGrid.AddChild(briRow);

            _fpsCounterCheck = new CheckBox { Text = "Show Live FPS Counter in HUD" };
            _fpsCounterCheck.Toggled += on => { if (!_syncing) { _draft.ShowFpsCounter = on; ApplyDraftLive(true); } };
            leftCard.AddChild(_fpsCounterCheck);

            // Right Column: 3D Rendering Quality
            var rightCard = CreateSection(cols, "3D Rendering & Capabilities");
            var rightGrid = new GridContainer { Columns = 2 };
            rightGrid.AddThemeConstantOverride("h_separation", 10);
            rightGrid.AddThemeConstantOverride("v_separation", 8);
            rightCard.AddChild(rightGrid);

            rightGrid.AddChild(new Label { Text = "Quality Preset:" });
            _presetOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (string p in new[] { "Low", "Medium", "High", "Ultra", "Custom" }) _presetOpt.AddItem(p);
            _presetOpt.ItemSelected += idx =>
            {
                if (_syncing) return;
                string name = _presetOpt.GetItemText((int)idx);
                if (name != "Custom")
                {
                    _draft.ApplyPreset(name);
                    SyncControlsFromDraft();
                    ApplyDraftLive(true);
                }
            };
            rightGrid.AddChild(_presetOpt);

            rightGrid.AddChild(new Label { Text = "3D Render Scale:" });
            var rsRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _renderScaleSlider = new HSlider { MinValue = 0.50, MaxValue = 1.00, Step = 0.05, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _renderScaleVal = new Label { CustomMinimumSize = new Vector2(54, 0), HorizontalAlignment = HorizontalAlignment.Right };
            _renderScaleSlider.ValueChanged += v =>
            {
                if (_syncing) return;
                _draft.RenderScale3D = (float)v;
                _draft.QualityPreset = "Custom";
                _renderScaleVal.Text = $"{v * 100:0}%";
                SyncPresetDropdown();
                ApplyDraftLive(true);
            };
            rsRow.AddChild(_renderScaleSlider);
            rsRow.AddChild(_renderScaleVal);
            rightGrid.AddChild(rsRow);

            rightGrid.AddChild(new Label { Text = "MSAA 3D:" });
            _msaaOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _msaaOpt.AddItem("Off");
            _msaaOpt.AddItem("2x MSAA");
            _msaaOpt.AddItem("4x MSAA");
            _msaaOpt.AddItem("8x MSAA");
            _msaaOpt.ItemSelected += idx => { if (!_syncing) { _draft.Msaa3D = (int)idx; MarkCustomAndApply(); } };
            rightGrid.AddChild(_msaaOpt);

            rightGrid.AddChild(new Label { Text = "Screen-Space AA:" });
            _ssaaOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _ssaaOpt.AddItem("Off");
            _ssaaOpt.AddItem("FXAA");
            _ssaaOpt.ItemSelected += idx => { if (!_syncing) { _draft.ScreenSpaceAA = (int)idx; MarkCustomAndApply(); } };
            rightGrid.AddChild(_ssaaOpt);

            rightGrid.AddChild(new Label { Text = "Shadow Quality:" });
            _shadowOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _shadowOpt.AddItem("Off");
            _shadowOpt.AddItem("Low (1024)");
            _shadowOpt.AddItem("Medium (2048)");
            _shadowOpt.AddItem("High (4096)");
            _shadowOpt.ItemSelected += idx => { if (!_syncing) { _draft.ShadowQuality = (int)idx; MarkCustomAndApply(); } };
            rightGrid.AddChild(_shadowOpt);

            _fsr2Check = new CheckBox { Text = "FSR 2.2 Upscaling (when Render Scale < 100%)" };
            _fsr2Check.Toggled += on => { if (!_syncing) { _draft.UseFsr2 = on; MarkCustomAndApply(); } };
            rightCard.AddChild(_fsr2Check);

            _taaCheck = new CheckBox { Text = "Temporal Anti-Aliasing (TAA)" };
            _taaCheck.Toggled += on => { if (!_syncing) { _draft.UseTaa = on; MarkCustomAndApply(); } };
            rightCard.AddChild(_taaCheck);

            _ssaoCheck = new CheckBox { Text = "Ambient Occlusion (SSAO)" };
            _ssaoCheck.Toggled += on => { if (!_syncing) { _draft.SsaoEnabled = on; MarkCustomAndApply(); } };
            rightCard.AddChild(_ssaoCheck);

            _glowCheck = new CheckBox { Text = "Bloom / Glow (LEDs & Ceiling Troffers)" };
            _glowCheck.Toggled += on => { if (!_syncing) { _draft.GlowEnabled = on; MarkCustomAndApply(); } };
            rightCard.AddChild(_glowCheck);

            _ssrCheck = new CheckBox { Text = "Screen-Space Reflections (SSR)" };
            _ssrCheck.Toggled += on => { if (!_syncing) { _draft.SsrEnabled = on; MarkCustomAndApply(); } };
            rightCard.AddChild(_ssrCheck);

            // Audio & Hardware Sounds Section (full width below graphics cards)
            var audioPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            audioPanel.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeSectionCard(new Color(0.32f, 0.78f, 0.96f, 0.75f)));
            scrollVBox.AddChild(audioPanel);

            var audioBox = new VBoxContainer();
            audioBox.AddThemeConstantOverride("separation", 8);
            audioPanel.AddChild(audioBox);

            var audioHdr = new Label { Text = "Audio & Hardware Sounds (Printers & Keyboards)" };
            audioHdr.AddThemeFontSizeOverride("font_size", 15);
            audioHdr.AddThemeColorOverride("font_color", new Color(0.62f, 0.84f, 1.0f));
            audioBox.AddChild(audioHdr);

            var toggleRow = new HBoxContainer();
            toggleRow.AddThemeConstantOverride("separation", 18);
            audioBox.AddChild(toggleRow);

            _audioMutedCheck = new CheckBox { Text = "Mute All Audio" };
            _audioMutedCheck.Toggled += on => { if (!_syncing) { _draft.AudioMuted = on; ApplyAudioOnly(true); } };
            toggleRow.AddChild(_audioMutedCheck);

            _autoStartAudioCheck = new CheckBox
            {
                Text = "Auto-start Music on Room Entry",
                TooltipText = "Automatically play MP3 tracks from the Audio folder once when entering the room (uncheck to keep music off until you press F8)"
            };
            _autoStartAudioCheck.Toggled += on => { if (!_syncing) { _draft.AutoStartAudio = on; ApplyAudioOnly(true); } };
            toggleRow.AddChild(_autoStartAudioCheck);

            _ambientHumCheck = new CheckBox
            {
                Text = "Ambient Room / HVAC Hum",
                TooltipText = "Subtle continuous computer-room HVAC airflow & fluorescent room tone"
            };
            _ambientHumCheck.Toggled += on => { if (!_syncing) { _draft.EnableAmbientHum = on; ApplyAudioOnly(true); } };
            toggleRow.AddChild(_ambientHumCheck);

            var toggleRow2 = new HBoxContainer();
            toggleRow2.AddThemeConstantOverride("separation", 18);
            audioBox.AddChild(toggleRow2);

            _paAnnouncementsCheck = new CheckBox
            {
                Text = "Overhead PA Announcements",
                TooltipText = "Play periodic vintage office bullpen PA intercom pages and humorous announcements"
            };
            _paAnnouncementsCheck.Toggled += on => { if (!_syncing) { _draft.EnablePaAnnouncements = on; ApplyAudioOnly(true); } };
            toggleRow2.AddChild(_paAnnouncementsCheck);

            var testPaBtn = new Button
            {
                Text = "Test PA Announcement",
                TooltipText = "Play a sample overhead PA intercom announcement right now",
                CustomMinimumSize = new Vector2(160, 24)
            };
            testPaBtn.Pressed += () => TestPaRequested?.Invoke();
            toggleRow2.AddChild(testPaBtn);

            var toggleRow3 = new HBoxContainer();
            toggleRow3.AddThemeConstantOverride("separation", 18);
            audioBox.AddChild(toggleRow3);

            _printerSoundsCheck = new CheckBox
            {
                Text = "Printer Sounds (1403 / 3211 / 3287 / Proprinter)",
                TooltipText = "Enable realistic chain-printer and dot-matrix line impact sounds while printers are active"
            };
            _printerSoundsCheck.Toggled += on => { if (!_syncing) { _draft.EnablePrinterSounds = on; ApplyAudioOnly(true); } };
            toggleRow3.AddChild(_printerSoundsCheck);

            _keyboardSoundsCheck = new CheckBox
            {
                Text = "Keyboard Keystroke Clicks (Beam-Spring & Model M)",
                TooltipText = "Enable mechanical beam-spring and Model M buckling-spring keystroke clicks on terminals"
            };
            _keyboardSoundsCheck.Toggled += on => { if (!_syncing) { _draft.EnableKeyboardSounds = on; ApplyAudioOnly(true); } };
            toggleRow3.AddChild(_keyboardSoundsCheck);

            var audioGrid = new GridContainer { Columns = 2 };
            audioGrid.AddThemeConstantOverride("h_separation", 12);
            audioGrid.AddThemeConstantOverride("v_separation", 6);
            audioBox.AddChild(audioGrid);

            audioGrid.AddChild(new Label { Text = "Master Volume:" });
            var masterRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _masterVolSlider = new HSlider { MinValue = 0.0, MaxValue = 1.0, Step = 0.05, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _masterVolVal = new Label { CustomMinimumSize = new Vector2(54, 0), HorizontalAlignment = HorizontalAlignment.Right };
            _masterVolSlider.ValueChanged += v =>
            {
                _masterVolVal.Text = $"{v * 100:0}%";
                if (!_syncing) { _draft.AudioMasterVolume = (float)v; ApplyAudioOnly(false); }
            };
            _masterVolSlider.DragEnded += _ => { if (!_syncing) ApplyAudioOnly(true); };
            masterRow.AddChild(_masterVolSlider);
            masterRow.AddChild(_masterVolVal);
            audioGrid.AddChild(masterRow);

            audioGrid.AddChild(new Label { Text = "Printer Sounds Volume:" });
            var prtVolRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _printerVolSlider = new HSlider { MinValue = 0.0, MaxValue = 1.0, Step = 0.05, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _printerVolVal = new Label { CustomMinimumSize = new Vector2(54, 0), HorizontalAlignment = HorizontalAlignment.Right };
            _printerVolSlider.ValueChanged += v =>
            {
                _printerVolVal.Text = $"{v * 100:0}%";
                if (!_syncing) { _draft.AudioPrintersVolume = (float)v; ApplyAudioOnly(false); }
            };
            _printerVolSlider.DragEnded += _ => { if (!_syncing) ApplyAudioOnly(true); };
            prtVolRow.AddChild(_printerVolSlider);
            prtVolRow.AddChild(_printerVolVal);
            audioGrid.AddChild(prtVolRow);

            audioGrid.AddChild(new Label { Text = "Keyboard Click Volume:" });
            var kbdVolRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _kbdVolSlider = new HSlider { MinValue = 0.0, MaxValue = 1.0, Step = 0.05, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _kbdVolVal = new Label { CustomMinimumSize = new Vector2(54, 0), HorizontalAlignment = HorizontalAlignment.Right };
            _kbdVolSlider.ValueChanged += v =>
            {
                _kbdVolVal.Text = $"{v * 100:0}%";
                if (!_syncing) { _draft.AudioKeyboardVolume = (float)v; ApplyAudioOnly(false); }
            };
            _kbdVolSlider.DragEnded += _ => { if (!_syncing) ApplyAudioOnly(true); };
            kbdVolRow.AddChild(_kbdVolSlider);
            kbdVolRow.AddChild(_kbdVolVal);
            audioGrid.AddChild(kbdVolRow);

            audioGrid.AddChild(new Label { Text = "PA Announcements Volume:" });
            var paVolRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _paVolSlider = new HSlider { MinValue = 0.0, MaxValue = 1.0, Step = 0.05, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _paVolVal = new Label { CustomMinimumSize = new Vector2(54, 0), HorizontalAlignment = HorizontalAlignment.Right };
            _paVolSlider.ValueChanged += v =>
            {
                _paVolVal.Text = $"{v * 100:0}%";
                if (!_syncing) { _draft.AudioPaVolume = (float)v; ApplyAudioOnly(false); }
            };
            _paVolSlider.DragEnded += _ => { if (!_syncing) ApplyAudioOnly(true); };
            paVolRow.AddChild(_paVolSlider);
            paVolRow.AddChild(_paVolVal);
            audioGrid.AddChild(paVolRow);

            audioGrid.AddChild(new Label { Text = "Ambient Room Hum Volume:" });
            var ambVolRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _ambientVolSlider = new HSlider { MinValue = 0.0, MaxValue = 1.0, Step = 0.05, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _ambientVolVal = new Label { CustomMinimumSize = new Vector2(54, 0), HorizontalAlignment = HorizontalAlignment.Right };
            _ambientVolSlider.ValueChanged += v =>
            {
                _ambientVolVal.Text = $"{v * 100:0}%";
                if (!_syncing) { _draft.AudioAmbientVolume = (float)v; ApplyAudioOnly(false); }
            };
            _ambientVolSlider.DragEnded += _ => { if (!_syncing) ApplyAudioOnly(true); };
            ambVolRow.AddChild(_ambientVolSlider);
            ambVolRow.AddChild(_ambientVolVal);
            audioGrid.AddChild(ambVolRow);

            var capLbl = new Label
            {
                Text = "Max Print Job Sound Duration:",
                TooltipText = "Caps continuous printer sound per job so long printouts never become irritating (PDF/output capture continues unaffected)"
            };
            audioGrid.AddChild(capLbl);
            var capRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _maxPrintSecSlider = new HSlider { MinValue = 5.0, MaxValue = 60.0, Step = 5.0, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _maxPrintSecVal = new Label { CustomMinimumSize = new Vector2(54, 0), HorizontalAlignment = HorizontalAlignment.Right };
            _maxPrintSecSlider.ValueChanged += v =>
            {
                _maxPrintSecVal.Text = $"{v:0}s";
                if (!_syncing) { _draft.MaxPrinterSoundSeconds = (float)v; ApplyAudioOnly(false); }
            };
            _maxPrintSecSlider.DragEnded += _ => { if (!_syncing) ApplyAudioOnly(true); };
            capRow.AddChild(_maxPrintSecSlider);
            capRow.AddChild(_maxPrintSecVal);
            audioGrid.AddChild(capRow);

            // Footer Actions
            var footer = new HBoxContainer();
            footer.AddThemeConstantOverride("separation", 10);
            root.AddChild(footer);

            var resetBtn = new Button { Text = "Reset Defaults", CustomMinimumSize = new Vector2(130, 34) };
            resetBtn.Pressed += () =>
            {
                _draft = new GraphicsSettingsData();
                SyncControlsFromDraft();
                ApplyDraftLive(true);
                _savedMsg.Text = "Reset graphics settings to defaults.";
            };
            footer.AddChild(resetBtn);

            _savedMsg = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _savedMsg.AddThemeColorOverride("font_color", new Color(0.55f, 0.95f, 0.65f));
            footer.AddChild(_savedMsg);

            var saveBtn = new Button { Text = "Save Graphics Settings", CustomMinimumSize = new Vector2(175, 34) };
            saveBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.14f, 0.48f, 0.28f), new Color(0.28f, 0.82f, 0.48f)));
            saveBtn.Pressed += () =>
            {
                ApplyDraftLive(true);
                _savedMsg.Text = "Graphics settings saved.";
            };
            footer.AddChild(saveBtn);
        }

        private VBoxContainer CreateSection(HBoxContainer cols, string title)
        {
            var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            panel.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeSectionCard());
            cols.AddChild(panel);

            var vbox = new VBoxContainer();
            vbox.AddThemeConstantOverride("separation", 8);
            panel.AddChild(vbox);

            var lbl = new Label { Text = title };
            lbl.AddThemeFontSizeOverride("font_size", 15);
            lbl.AddThemeColorOverride("font_color", new Color(0.62f, 0.84f, 1.0f));
            vbox.AddChild(lbl);
            return vbox;
        }

        private void MarkCustomAndApply()
        {
            _draft.QualityPreset = "Custom";
            SyncPresetDropdown();
            ApplyDraftLive(true);
        }

        private void ApplyDraftLive(bool save)
        {
            _player?.SetDefaultFov(_draft.CameraFov);
            _mgr.Apply(_draft, GetViewport(), _arch?.RoomEnvironment, _player?.Camera, _arch?.ShadowKeyLights, saveToDisk: save);
            if (save && _savedMsg != null)
                _savedMsg.Text = "Applied & saved.";
        }

        private void ApplyAudioOnly(bool save)
        {
            _mgr.Current.AudioMuted = _draft.AudioMuted;
            _mgr.Current.AutoStartAudio = _draft.AutoStartAudio;
            _mgr.Current.EnablePrinterSounds = _draft.EnablePrinterSounds;
            _mgr.Current.EnableKeyboardSounds = _draft.EnableKeyboardSounds;
            _mgr.Current.EnablePaAnnouncements = _draft.EnablePaAnnouncements;
            _mgr.Current.EnableAmbientHum = _draft.EnableAmbientHum;
            _mgr.Current.AudioMasterVolume = _draft.AudioMasterVolume;
            _mgr.Current.AudioPrintersVolume = _draft.AudioPrintersVolume;
            _mgr.Current.AudioKeyboardVolume = _draft.AudioKeyboardVolume;
            _mgr.Current.AudioPaVolume = _draft.AudioPaVolume;
            _mgr.Current.AudioAmbientVolume = _draft.AudioAmbientVolume;
            _mgr.Current.MaxPrinterSoundSeconds = _draft.MaxPrinterSoundSeconds;
            BullPen.Devices.RoomAudioMix.ApplyFrom(_mgr.Current);
            _mgr.NotifyAudioChanged(save);
            if (save && _savedMsg != null)
                _savedMsg.Text = "Audio settings saved.";
        }

        private void SyncPresetDropdown()
        {
            _syncing = true;
            for (int i = 0; i < _presetOpt.ItemCount; i++)
            {
                if (string.Equals(_presetOpt.GetItemText(i), _draft.QualityPreset, StringComparison.OrdinalIgnoreCase))
                {
                    _presetOpt.Selected = i;
                    break;
                }
            }
            _syncing = false;
        }

        private void SyncControlsFromDraft()
        {
            _syncing = true;
            _dispModeOpt.Selected = _draft.DisplayMode;

            int resIdx = 1;
            for (int i = 0; i < Resolutions.Length; i++)
            {
                if (Resolutions[i].W == _draft.ResolutionWidth && Resolutions[i].H == _draft.ResolutionHeight)
                {
                    resIdx = i;
                    break;
                }
            }
            _resOpt.Selected = resIdx;
            _vsyncOpt.Selected = _draft.VSyncMode;

            int fpsIdx = 0;
            for (int i = 0; i < FpsCaps.Length; i++)
            {
                if (FpsCaps[i] == _draft.MaxFps) { fpsIdx = i; break; }
            }
            _fpsCapOpt.Selected = fpsIdx;

            _uiScaleSlider.Value = _draft.UiScale;
            _uiScaleVal.Text = $"{_draft.UiScale * 100:0}%";
            _fovSlider.Value = _draft.CameraFov;
            _fovVal.Text = $"{_draft.CameraFov:0}°";
            _brightnessSlider.Value = _draft.AmbientBrightness;
            _brightnessVal.Text = $"{_draft.AmbientBrightness * 100:0}%";
            _fpsCounterCheck.ButtonPressed = _draft.ShowFpsCounter;

            _renderScaleSlider.Value = _draft.RenderScale3D;
            _renderScaleVal.Text = $"{_draft.RenderScale3D * 100:0}%";
            _fsr2Check.ButtonPressed = _draft.UseFsr2;
            _msaaOpt.Selected = _draft.Msaa3D;
            _ssaaOpt.Selected = _draft.ScreenSpaceAA;
            _taaCheck.ButtonPressed = _draft.UseTaa;
            _shadowOpt.Selected = _draft.ShadowQuality;
            _ssaoCheck.ButtonPressed = _draft.SsaoEnabled;
            _glowCheck.ButtonPressed = _draft.GlowEnabled;
            _ssrCheck.ButtonPressed = _draft.SsrEnabled;

            _audioMutedCheck.ButtonPressed = _draft.AudioMuted;
            _autoStartAudioCheck.ButtonPressed = _draft.AutoStartAudio;
            _printerSoundsCheck.ButtonPressed = _draft.EnablePrinterSounds;
            _keyboardSoundsCheck.ButtonPressed = _draft.EnableKeyboardSounds;
            _paAnnouncementsCheck.ButtonPressed = _draft.EnablePaAnnouncements;
            _ambientHumCheck.ButtonPressed = _draft.EnableAmbientHum;
            _masterVolSlider.Value = _draft.AudioMasterVolume;
            _masterVolVal.Text = $"{_draft.AudioMasterVolume * 100:0}%";
            _printerVolSlider.Value = _draft.AudioPrintersVolume;
            _printerVolVal.Text = $"{_draft.AudioPrintersVolume * 100:0}%";
            _kbdVolSlider.Value = _draft.AudioKeyboardVolume;
            _kbdVolVal.Text = $"{_draft.AudioKeyboardVolume * 100:0}%";
            _paVolSlider.Value = _draft.AudioPaVolume;
            _paVolVal.Text = $"{_draft.AudioPaVolume * 100:0}%";
            _ambientVolSlider.Value = _draft.AudioAmbientVolume;
            _ambientVolVal.Text = $"{_draft.AudioAmbientVolume * 100:0}%";
            _maxPrintSecSlider.Value = _draft.MaxPrinterSoundSeconds;
            _maxPrintSecVal.Text = $"{_draft.MaxPrinterSoundSeconds:0}s";
            _syncing = false;

            SyncPresetDropdown();
        }
    }
}
