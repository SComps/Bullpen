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
        private Label _savedMsg;

        private bool _syncing;

        public void Initialize(GraphicsSettingsManager mgr, DynamicRoomArchitecture arch, RoomPlayerController player)
        {
            _mgr = mgr;
            _arch = arch;
            _player = player;
            Name = "Graphics";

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

            var cols = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            cols.AddThemeConstantOverride("separation", 14);
            scroll.AddChild(cols);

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
            _syncing = false;

            SyncPresetDropdown();
        }
    }
}
