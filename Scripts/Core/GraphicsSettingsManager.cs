using System;
using System.IO;
using System.Text.Json;
using Godot;

namespace BullPen.Core
{
    public sealed class GraphicsSettingsData
    {
        // 0 = Windowed, 1 = Borderless Fullscreen, 2 = Exclusive Fullscreen
        public int DisplayMode { get; set; } = 0;
        public int ResolutionWidth { get; set; } = 1600;
        public int ResolutionHeight { get; set; } = 900;
        // 0 = Disabled, 1 = Enabled, 2 = Adaptive, 3 = Mailbox
        public int VSyncMode { get; set; } = 1;
        public int MaxFps { get; set; } = 0;
        public float UiScale { get; set; } = 1.0f;

        public string QualityPreset { get; set; } = "High";
        public float RenderScale3D { get; set; } = 1.0f;
        public bool UseFsr2 { get; set; } = false;
        // 0 = Off, 1 = 2x, 2 = 4x, 3 = 8x
        public int Msaa3D { get; set; } = 2;
        // 0 = Off, 1 = FXAA
        public int ScreenSpaceAA { get; set; } = 0;
        public bool UseTaa { get; set; } = false;
        // 0 = Off, 1 = Low, 2 = Medium, 3 = High
        public int ShadowQuality { get; set; } = 2;
        public bool SsaoEnabled { get; set; } = true;
        public bool GlowEnabled { get; set; } = true;
        public bool SsrEnabled { get; set; } = false;
        public float AmbientBrightness { get; set; } = 1.0f;
        public float CameraFov { get; set; } = 72.0f;
        public bool ShowFpsCounter { get; set; } = true;

        // Hardware Audio & Sound Effects (printers & beam-spring / Model M keyboards)
        public bool AudioMuted { get; set; } = false;
        public bool AutoStartAudio { get; set; } = true;
        public bool EnablePrinterSounds { get; set; } = true;
        public bool EnableKeyboardSounds { get; set; } = true;
        public bool EnablePaAnnouncements { get; set; } = true;
        public bool EnableAmbientHum { get; set; } = true;
        public float AudioMasterVolume { get; set; } = 1.0f;
        public float AudioPrintersVolume { get; set; } = 0.75f;
        public float AudioKeyboardVolume { get; set; } = 0.70f;
        public float AudioPaVolume { get; set; } = 0.75f;
        public float AudioAmbientVolume { get; set; } = 0.28f;
        public float MaxPrinterSoundSeconds { get; set; } = 30.0f;

        public void ApplyPreset(string presetName)
        {
            QualityPreset = presetName;
            switch (presetName)
            {
                case "Low":
                    RenderScale3D = 0.75f;
                    UseFsr2 = false;
                    Msaa3D = 0;
                    ScreenSpaceAA = 0;
                    UseTaa = false;
                    ShadowQuality = 0;
                    SsaoEnabled = false;
                    GlowEnabled = false;
                    SsrEnabled = false;
                    break;
                case "Medium":
                    RenderScale3D = 0.90f;
                    UseFsr2 = false;
                    Msaa3D = 1;
                    ScreenSpaceAA = 1;
                    UseTaa = false;
                    ShadowQuality = 1;
                    SsaoEnabled = false;
                    GlowEnabled = true;
                    SsrEnabled = false;
                    break;
                case "High":
                    RenderScale3D = 1.0f;
                    UseFsr2 = false;
                    Msaa3D = 2;
                    ScreenSpaceAA = 0;
                    UseTaa = false;
                    ShadowQuality = 2;
                    SsaoEnabled = true;
                    GlowEnabled = true;
                    SsrEnabled = false;
                    break;
                case "Ultra":
                    RenderScale3D = 1.0f;
                    UseFsr2 = false;
                    Msaa3D = 3;
                    ScreenSpaceAA = 1;
                    UseTaa = false;
                    ShadowQuality = 3;
                    SsaoEnabled = true;
                    GlowEnabled = true;
                    SsrEnabled = true;
                    break;
            }
        }

        public GraphicsSettingsData Clone()
        {
            return (GraphicsSettingsData)MemberwiseClone();
        }
    }

    public sealed class GraphicsSettingsManager
    {
        private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static string SettingsPath => ProfileManager.ActiveGraphicsPath;

        public GraphicsSettingsData Current { get; private set; } = new GraphicsSettingsData();

        public event Action<GraphicsSettingsData> SettingsApplied;

        public void LoadFromDisk()
        {
            string full = SettingsPath;
            if (!File.Exists(full))
            {
                Current = new GraphicsSettingsData();
                SaveToDisk();
                return;
            }
            try
            {
                var loaded = JsonSerializer.Deserialize<GraphicsSettingsData>(File.ReadAllText(full), JsonOpts);
                if (loaded != null)
                {
                    ClampValues(loaded);
                    Current = loaded;
                }
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[GraphicsSettingsManager] Failed to load settings: {ex.Message}");
                Current = new GraphicsSettingsData();
            }
        }

        public void SaveToDisk()
        {
            string full = SettingsPath;
            try
            {
                string dir = Path.GetDirectoryName(full);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(full, JsonSerializer.Serialize(Current, JsonOpts));
                ProfileManager.TouchActiveProfile();
            }
            catch (Exception ex)
            {
                GD.PushError($"[GraphicsSettingsManager] Failed to save settings: {ex.Message}");
            }
        }

        public void Apply(
            GraphicsSettingsData settings,
            Viewport viewport,
            Godot.Environment worldEnv,
            Camera3D camera,
            System.Collections.Generic.IEnumerable<Light3D> shadowKeyLights,
            bool saveToDisk = true)
        {
            if (settings == null) return;
            ClampValues(settings);
            Current = settings.Clone();

            bool isHeadless = DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase);

            // 1. Display mode, resolution, V-Sync, FPS cap (skip window calls in headless mode)
            if (!isHeadless)
            {
                var winMode = settings.DisplayMode switch
                {
                    1 => DisplayServer.WindowMode.Fullscreen,
                    2 => DisplayServer.WindowMode.ExclusiveFullscreen,
                    _ => DisplayServer.WindowMode.Windowed
                };
                var prevMode = DisplayServer.WindowGetMode();
                bool modeChanged = prevMode != winMode;
                if (modeChanged)
                    DisplayServer.WindowSetMode(winMode);

                if (settings.DisplayMode == 0)
                {
                    var targetSize = new Vector2I(settings.ResolutionWidth, settings.ResolutionHeight);
                    if (modeChanged)
                    {
                        Callable.From(() =>
                        {
                            if (DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed)
                                DisplayServer.WindowSetSize(targetSize);
                        }).CallDeferred();
                    }
                    else if (DisplayServer.WindowGetSize() != targetSize)
                    {
                        DisplayServer.WindowSetSize(targetSize);
                    }
                }

                var vsync = settings.VSyncMode switch
                {
                    0 => DisplayServer.VSyncMode.Disabled,
                    2 => DisplayServer.VSyncMode.Adaptive,
                    3 => DisplayServer.VSyncMode.Mailbox,
                    _ => DisplayServer.VSyncMode.Enabled
                };
                DisplayServer.WindowSetVsyncMode(vsync);
            }

            Engine.MaxFps = settings.MaxFps;

            // 2. Viewport rendering, anti-aliasing, scaling, UI scale
            if (viewport != null)
            {
                Window win = viewport as Window ?? viewport.GetTree()?.Root;
                if (win != null)
                    win.ContentScaleFactor = settings.UiScale;
                viewport.Scaling3DScale = settings.RenderScale3D;
                viewport.Scaling3DMode = (settings.UseFsr2 && settings.RenderScale3D < 0.999f)
                    ? Viewport.Scaling3DModeEnum.Fsr2
                    : Viewport.Scaling3DModeEnum.Bilinear;

                viewport.Msaa3D = settings.Msaa3D switch
                {
                    1 => Viewport.Msaa.Msaa2X,
                    2 => Viewport.Msaa.Msaa4X,
                    3 => Viewport.Msaa.Msaa8X,
                    _ => Viewport.Msaa.Disabled
                };
                viewport.ScreenSpaceAA = settings.ScreenSpaceAA == 1
                    ? Viewport.ScreenSpaceAAEnum.Fxaa
                    : Viewport.ScreenSpaceAAEnum.Disabled;
                viewport.UseTaa = settings.UseTaa;

                viewport.PositionalShadowAtlasSize = settings.ShadowQuality switch
                {
                    1 => 1024,
                    2 => 2048,
                    3 => 4096,
                    _ => 512
                };
            }

            // 3. WorldEnvironment post-processing & brightness
            if (worldEnv != null)
            {
                worldEnv.SsaoEnabled = settings.SsaoEnabled;
                worldEnv.GlowEnabled = settings.GlowEnabled;
                worldEnv.SsrEnabled = settings.SsrEnabled;
                worldEnv.AdjustmentEnabled = true;
                worldEnv.AdjustmentBrightness = settings.AmbientBrightness;
            }

            // 4. Shadow key lights
            if (shadowKeyLights != null)
            {
                bool shadowsOn = settings.ShadowQuality > 0;
                foreach (var l in shadowKeyLights)
                {
                    if (GodotObject.IsInstanceValid(l))
                        l.ShadowEnabled = shadowsOn;
                }
            }

            // 5. Camera FOV
            if (camera != null && GodotObject.IsInstanceValid(camera))
            {
                camera.Fov = settings.CameraFov;
            }

            // 6. Live Hardware Audio Mix
            BullPen.Devices.RoomAudioMix.ApplyFrom(Current);

            if (saveToDisk)
                SaveToDisk();

            SettingsApplied?.Invoke(Current);
        }

        public void NotifyAudioChanged(bool saveToDisk)
        {
            ClampValues(Current);
            BullPen.Devices.RoomAudioMix.ApplyFrom(Current);
            if (saveToDisk)
                SaveToDisk();
            SettingsApplied?.Invoke(Current);
        }

        private static void ClampValues(GraphicsSettingsData s)
        {
            s.DisplayMode = Mathf.Clamp(s.DisplayMode, 0, 2);
            s.ResolutionWidth = Mathf.Clamp(s.ResolutionWidth, 800, 7680);
            s.ResolutionHeight = Mathf.Clamp(s.ResolutionHeight, 600, 4320);
            s.VSyncMode = Mathf.Clamp(s.VSyncMode, 0, 3);
            s.MaxFps = Mathf.Clamp(s.MaxFps, 0, 360);
            s.UiScale = Mathf.Clamp(s.UiScale, 0.60f, 1.75f);
            s.RenderScale3D = Mathf.Clamp(s.RenderScale3D, 0.50f, 1.00f);
            s.Msaa3D = Mathf.Clamp(s.Msaa3D, 0, 3);
            s.ScreenSpaceAA = Mathf.Clamp(s.ScreenSpaceAA, 0, 1);
            s.ShadowQuality = Mathf.Clamp(s.ShadowQuality, 0, 3);
            s.AmbientBrightness = Mathf.Clamp(s.AmbientBrightness, 0.60f, 1.60f);
            s.CameraFov = Mathf.Clamp(s.CameraFov, 55f, 105f);
            s.AudioMasterVolume = Mathf.Clamp(s.AudioMasterVolume, 0f, 1f);
            s.AudioPrintersVolume = Mathf.Clamp(s.AudioPrintersVolume, 0f, 1f);
            s.AudioKeyboardVolume = Mathf.Clamp(s.AudioKeyboardVolume, 0f, 1f);
            s.AudioPaVolume = Mathf.Clamp(s.AudioPaVolume, 0f, 1f);
            s.AudioAmbientVolume = Mathf.Clamp(s.AudioAmbientVolume, 0f, 1f);
            s.MaxPrinterSoundSeconds = Mathf.Clamp(s.MaxPrinterSoundSeconds, 5f, 120f);
        }
    }
}
