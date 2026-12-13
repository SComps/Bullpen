using System;
using BullPen.Core;
using Godot;

namespace BullPen.Devices
{
    /// <summary>
    /// Live audio mixer state synchronized from GraphicsSettingsData (saved per user profile).
    /// </summary>
    public static class RoomAudioMix
    {
        public static bool Muted { get; private set; } = false;
        public static bool AutoStartAudio { get; private set; } = true;
        public static bool EnablePrinterSounds { get; private set; } = true;
        public static bool EnableKeyboardSounds { get; private set; } = true;
        public static bool EnablePaAnnouncements { get; private set; } = true;
        public static bool EnableAmbientHum { get; private set; } = true;
        public static float MasterVolume { get; private set; } = 1.0f;
        public static float PrintersVolume { get; private set; } = 0.75f;
        public static float KeyboardVolume { get; private set; } = 0.70f;
        public static float PaVolume { get; private set; } = 0.75f;
        public static float AmbientVolume { get; private set; } = 0.28f;
        public static float MaxPrinterSoundSeconds { get; private set; } = 30.0f;

        public static void ApplyFrom(GraphicsSettingsData d)
        {
            if (d == null) return;
            Muted = d.AudioMuted;
            AutoStartAudio = d.AutoStartAudio;
            EnablePrinterSounds = d.EnablePrinterSounds;
            EnableKeyboardSounds = d.EnableKeyboardSounds;
            EnablePaAnnouncements = d.EnablePaAnnouncements;
            EnableAmbientHum = d.EnableAmbientHum;
            MasterVolume = Mathf.Clamp(d.AudioMasterVolume, 0f, 1f);
            PrintersVolume = Mathf.Clamp(d.AudioPrintersVolume, 0f, 1f);
            KeyboardVolume = Mathf.Clamp(d.AudioKeyboardVolume, 0f, 1f);
            PaVolume = Mathf.Clamp(d.AudioPaVolume, 0f, 1f);
            AmbientVolume = Mathf.Clamp(d.AudioAmbientVolume, 0f, 1f);
            MaxPrinterSoundSeconds = Mathf.Clamp(d.MaxPrinterSoundSeconds, 5f, 120f);
        }

        public static float EffectivePrinterGain =>
            (Muted || !EnablePrinterSounds) ? 0f : (MasterVolume * PrintersVolume);

        public static float EffectiveKeyboardGain =>
            (Muted || !EnableKeyboardSounds) ? 0f : (MasterVolume * KeyboardVolume);

        public static float EffectivePaGain =>
            (Muted || !EnablePaAnnouncements) ? 0f : (MasterVolume * PaVolume);

        public static float EffectiveAmbientGain =>
            (Muted || !EnableAmbientHum) ? 0f : (MasterVolume * AmbientVolume);

        public static float EffectiveUiGain =>
            Muted ? 0f : MasterVolume;
    }

    /// <summary>
    /// Procedural 48 kHz 16-bit PCM audio synthesizer ported from E:\ComputerRoom.
    /// Synthesizes authentic IBM 1403/3211 chain-printer, 3287 7-wire matrix,
    /// Proprinter XL 9-pin matrix, IBM Beam-Spring & Model M buckling-spring keystrokes,
    /// card reader feed, and industrial wall switch clicks with zero external assets.
    /// </summary>
    public static class MainframeAudioSynth
    {
        private const int SampleRate = 48000;

        private static AudioStreamWav _printer1403Line;
        private static AudioStreamWav _printer3287Line;
        private static AudioStreamWav _printerProprinterLine;
        private static AudioStreamWav _beamSpringKeyClick;
        private static AudioStreamWav _modelMKeyClick;
        private static AudioStreamWav _cardFeed;
        private static AudioStreamWav _lightSwitchClick;
        private static AudioStreamWav _ambientRoomHum;

        public static AudioStreamWav Printer1403Line => _printer1403Line ??= BuildPrinter1403Line();
        public static AudioStreamWav Printer3287Line => _printer3287Line ??= BuildPrinter3287Line();
        public static AudioStreamWav PrinterProprinterLine => _printerProprinterLine ??= BuildPrinterProprinterLine();
        public static AudioStreamWav BeamSpringKeyClick => _beamSpringKeyClick ??= BuildBeamSpringKeyClick();
        public static AudioStreamWav ModelMKeyClick => _modelMKeyClick ??= BuildModelMKeyClick();
        public static AudioStreamWav CardFeed => _cardFeed ??= BuildCardFeed();
        public static AudioStreamWav LightSwitchClick => _lightSwitchClick ??= BuildLightSwitchClick();
        public static AudioStreamWav AmbientRoomHum => _ambientRoomHum ??= BuildAmbientRoomHum();

        public sealed class RoomAudioTrackInfo
        {
            public string PathOrRes { get; init; } = "";
            public bool IsExternal { get; init; }
            public string TrackName { get; init; } = "";
        }

        /// <summary>
        /// Discovers all MP3 files in the Audio folder (checking external Audio/ beside the executable first,
        /// then res://Audio/ inside the project/PCK), sorted alphabetically so multi-track folders play in order once.
        /// </summary>
        public static System.Collections.Generic.List<RoomAudioTrackInfo> DiscoverRoomIntroMp3Tracks()
        {
            var tracks = new System.Collections.Generic.List<RoomAudioTrackInfo>();
            try
            {
                // 1. Check external Audio/ folder next to executable (ensure directory exists so users can drop MP3s in)
                string extDir = System.IO.Path.Combine(ProfileManager.BaseExecutableDirectory, "Audio");
                if (!System.IO.Directory.Exists(extDir))
                {
                    try { System.IO.Directory.CreateDirectory(extDir); } catch { }
                }
                if (System.IO.Directory.Exists(extDir))
                {
                    string[] extFiles = System.IO.Directory.GetFiles(extDir, "*.mp3");
                    Array.Sort(extFiles, StringComparer.OrdinalIgnoreCase);
                    foreach (string full in extFiles)
                    {
                        tracks.Add(new RoomAudioTrackInfo
                        {
                            PathOrRes = full,
                            IsExternal = true,
                            TrackName = System.IO.Path.GetFileNameWithoutExtension(full)
                        });
                    }
                    if (tracks.Count > 0)
                        return tracks;
                }

                // 2. Check res://Audio/ inside project or exported .pck
                // Note: In exported Godot PCKs, imported assets appear as "<name>.mp3.import" in DirAccess!
                using var dir = DirAccess.Open("res://Audio");
                if (dir != null)
                {
                    var seen = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var resFiles = new System.Collections.Generic.List<string>();
                    dir.ListDirBegin();
                    string file = dir.GetNext();
                    while (!string.IsNullOrEmpty(file))
                    {
                        if (!dir.CurrentIsDir())
                        {
                            string baseName = file;
                            if (baseName.EndsWith(".mp3.import", StringComparison.OrdinalIgnoreCase))
                                baseName = baseName.Substring(0, baseName.Length - ".import".Length);
                            else if (baseName.EndsWith(".mp3.remap", StringComparison.OrdinalIgnoreCase))
                                baseName = baseName.Substring(0, baseName.Length - ".remap".Length);

                            if (baseName.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) && seen.Add(baseName))
                                resFiles.Add(baseName);
                        }
                        file = dir.GetNext();
                    }
                    dir.ListDirEnd();

                    resFiles.Sort(StringComparer.OrdinalIgnoreCase);
                    foreach (string baseName in resFiles)
                    {
                        tracks.Add(new RoomAudioTrackInfo
                        {
                            PathOrRes = "res://Audio/" + baseName,
                            IsExternal = false,
                            TrackName = System.IO.Path.GetFileNameWithoutExtension(baseName)
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[MainframeAudioSynth] Failed to scan room intro audio: {ex.Message}");
            }
            return tracks;
        }

        public static AudioStreamMP3 LoadRoomIntroMp3Track(RoomAudioTrackInfo track)
        {
            if (track == null || string.IsNullOrEmpty(track.PathOrRes)) return null;
            try
            {
                if (track.IsExternal)
                {
                    if (!System.IO.File.Exists(track.PathOrRes)) return null;
                    byte[] bytes = System.IO.File.ReadAllBytes(track.PathOrRes);
                    return bytes.Length > 128 ? new AudioStreamMP3 { Data = bytes, Loop = false } : null;
                }

                if (ResourceLoader.Exists(track.PathOrRes))
                {
                    var loaded = ResourceLoader.Load<AudioStreamMP3>(track.PathOrRes);
                    if (loaded != null)
                    {
                        loaded.Loop = false;
                        return loaded;
                    }
                }
                if (FileAccess.FileExists(track.PathOrRes))
                {
                    byte[] bytes = FileAccess.GetFileAsBytes(track.PathOrRes);
                    if (bytes.Length > 128)
                        return new AudioStreamMP3 { Data = bytes, Loop = false };
                }
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[MainframeAudioSynth] Failed to load room intro track '{track.TrackName}': {ex.Message}");
            }
            return null;
        }

        public static AudioStreamMP3 LoadRoomIntroMp3(out string trackName)
        {
            trackName = "";
            var tracks = DiscoverRoomIntroMp3Tracks();
            if (tracks.Count == 0) return null;
            trackName = tracks[0].TrackName;
            return LoadRoomIntroMp3Track(tracks[0]);
        }

        /// <summary>
        /// Discovers all pre-baked overhead PA announcement WAV clips in res://Assets/Audio/PA
        /// (handling both raw .wav and exported .wav.import/.remap entries inside Godot PCKs).
        /// </summary>
        public static System.Collections.Generic.List<string> DiscoverPaAnnouncementClips()
        {
            var result = new System.Collections.Generic.List<string>();
            try
            {
                using var dir = DirAccess.Open("res://Assets/Audio/PA");
                if (dir == null) return result;

                var seen = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                dir.ListDirBegin();
                string file = dir.GetNext();
                while (!string.IsNullOrEmpty(file))
                {
                    if (!dir.CurrentIsDir())
                    {
                        string baseName = file;
                        if (baseName.EndsWith(".wav.import", StringComparison.OrdinalIgnoreCase))
                            baseName = baseName.Substring(0, baseName.Length - ".import".Length);
                        else if (baseName.EndsWith(".wav.remap", StringComparison.OrdinalIgnoreCase))
                            baseName = baseName.Substring(0, baseName.Length - ".remap".Length);

                        if (baseName.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) && seen.Add(baseName))
                            result.Add("res://Assets/Audio/PA/" + baseName);
                    }
                    file = dir.GetNext();
                }
                dir.ListDirEnd();
                result.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[MainframeAudioSynth] Failed to scan PA clips: {ex.Message}");
            }
            return result;
        }

        public static AudioStream LoadPaAnnouncementClip(string resPath)
        {
            if (string.IsNullOrEmpty(resPath)) return null;
            try
            {
                if (ResourceLoader.Exists(resPath))
                    return ResourceLoader.Load<AudioStream>(resPath);
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[MainframeAudioSynth] Failed to load PA clip '{resPath}': {ex.Message}");
            }
            return null;
        }

        // Pooled 2D one-shot voice ring for crisp overlapping keystrokes & UI clicks
        private const int KeyVoicePoolSize = 4;
        private static readonly AudioStreamPlayer[] _keyPool = new AudioStreamPlayer[KeyVoicePoolSize];
        private static int _keyPoolIndex;
        private static readonly Random _rng = new Random();

        public static float LinearToDbSafe(float linear)
        {
            if (linear <= 0.0001f) return -80f;
            return Mathf.LinearToDb(Mathf.Clamp(linear, 0.0001f, 2.0f));
        }

        public static float RandomRange(float min, float max)
        {
            return min + (float)_rng.NextDouble() * (max - min);
        }

        /// <summary>
        /// Plays a mechanical keystroke click appropriate for the given terminal/keyboard model
        /// (Beam-Spring + Solenoid for 3278/3279/029; Model M buckling-spring for 3472/VT/DECwriter/ASR-33).
        /// </summary>
        public static void PlayKeyClick(Node host, DeviceModelType modelType)
        {
            if (MainBootstrap.IsSelfTestMode || host == null || !host.IsInsideTree()) return;
            float gain = RoomAudioMix.EffectiveKeyboardGain;
            if (gain <= 0.001f) return;

            bool useBeamSpring = modelType == DeviceModelType.Terminal3278 ||
                                 modelType == DeviceModelType.Terminal3279 ||
                                 modelType == DeviceModelType.Keypunch029;
            var clip = useBeamSpring ? BeamSpringKeyClick : ModelMKeyClick;
            PlayPooled2D(host.GetTree().Root, clip, 0.30f * gain, RandomRange(0.95f, 1.05f));
        }

        public static void PlayLightSwitchClick(Node host)
        {
            if (MainBootstrap.IsSelfTestMode || host == null || !host.IsInsideTree()) return;
            float gain = RoomAudioMix.EffectiveUiGain;
            if (gain <= 0.001f) return;
            PlayPooled2D(host.GetTree().Root, LightSwitchClick, 0.42f * gain, RandomRange(0.96f, 1.04f));
        }

        public static void PlayCardFeed(Node host)
        {
            if (MainBootstrap.IsSelfTestMode || host == null || !host.IsInsideTree()) return;
            float gain = RoomAudioMix.EffectivePrinterGain;
            if (gain <= 0.001f) return;
            PlayPooled2D(host.GetTree().Root, CardFeed, 0.30f * gain, 1.0f);
        }

        private static void PlayPooled2D(Node root, AudioStreamWav clip, float linearVol, float pitch)
        {
            if (root == null || clip == null) return;
            int idx = _keyPoolIndex % KeyVoicePoolSize;
            _keyPoolIndex++;

            var player = _keyPool[idx];
            if (player == null || !GodotObject.IsInstanceValid(player) || !player.IsInsideTree())
            {
                player = new AudioStreamPlayer { Name = $"MainframeUiAudio_{idx}" };
                root.AddChild(player);
                _keyPool[idx] = player;
            }
            player.Stream = clip;
            player.VolumeDb = LinearToDbSafe(linearVol);
            player.PitchScale = pitch;
            player.Play();
        }

        private static AudioStreamWav CreateMonoWav16(float[] samples)
        {
            byte[] pcm = new byte[samples.Length * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                float s = Mathf.Clamp(samples[i], -1f, 1f);
                short v = (short)Mathf.RoundToInt(s * 32767f);
                pcm[i * 2] = (byte)(v & 0xFF);
                pcm[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
            }
            return new AudioStreamWav
            {
                Format = AudioStreamWav.FormatEnum.Format16Bits,
                MixRate = SampleRate,
                Stereo = false,
                Data = pcm
            };
        }

        private static AudioStreamWav BuildPrinter1403Line()
        {
            // Single crisp IBM 1403/3211 chain-printer line impact (~52ms: hammer strike + quick paper feed tick)
            int len = Mathf.RoundToInt(SampleRate * 0.052f);
            var data = new float[len];
            var rng = new Random(14031);

            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float t = (float)i / SampleRate;
                float env = u < 0.06f ? (u / 0.06f) : Mathf.Exp(-(u - 0.06f) * 6.5f);
                if (u > 0.72f && u < 0.88f)
                    env = Mathf.Max(env, 0.22f * Mathf.Sin(((u - 0.72f) / 0.16f) * Mathf.Pi));

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hammer = Mathf.Sin(Mathf.Tau * 440f * t) * 0.34f
                             + Mathf.Sin(Mathf.Tau * 1020f * t) * 0.24f
                             + white * 0.42f;
                data[i] = hammer * env * 0.72f;
            }
            return CreateMonoWav16(data);
        }

        private static AudioStreamWav BuildPrinter3287Line()
        {
            // Authentic IBM 3287 Model 2 (120 CPS bidirectional 7x8 wire-matrix cluster printer, ~550ms per line):
            // 7-wire ballistic solenoid chatter + word-burst cadence + DC-servo carriage whine + tractor ratchet
            int len = Mathf.RoundToInt(SampleRate * 0.55f);
            var data = new float[len];
            var rng = new Random(32872);

            float phasePin = 0f;
            float phaseCarriage = 0f;
            float phaseBody = 0f;
            float hpPrev = 0f;
            float gateTarget = 1f;
            float gateEnv = 1f;
            int nextGateChange = 0;
            float pinFreq = 940f;

            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                if (i >= nextGateChange)
                {
                    bool isGap = rng.NextDouble() < 0.22;
                    gateTarget = isGap ? 0.08f : (0.74f + (float)rng.NextDouble() * 0.26f);
                    pinFreq = 870f + (float)rng.NextDouble() * 175f;
                    nextGateChange = i + rng.Next(isGap ? 220 : 520, isGap ? 560 : 1450);
                }
                gateEnv += (gateTarget - gateEnv) * 0.055f;

                float sample = 0f;
                if (u < 0.85f)
                {
                    float passU = u / 0.85f;
                    float sweepEnv = passU < 0.03f ? (passU / 0.03f)
                                   : (passU > 0.94f ? (1f - passU) / 0.06f : 1f);

                    phasePin += pinFreq / SampleRate;
                    if (phasePin >= 1f) phasePin -= 1f;

                    float pulse = phasePin < 0.26f ? 1f : -0.32f;
                    float harm = Mathf.Sin(Mathf.Tau * phasePin) * 0.42f
                               + Mathf.Sin(2f * Mathf.Tau * phasePin) * 0.30f
                               + Mathf.Sin(3f * Mathf.Tau * phasePin) * 0.20f
                               + Mathf.Sin(4f * Mathf.Tau * phasePin) * 0.12f;

                    phaseBody += 255f / SampleRate;
                    if (phaseBody >= 1f) phaseBody -= 1f;
                    float bodyThrum = Mathf.Sin(Mathf.Tau * phaseBody) * 0.22f;

                    float servoSpeed = passU < 0.08f ? Mathf.Lerp(0.72f, 1.0f, passU / 0.08f)
                                     : (passU > 0.90f ? Mathf.Lerp(1.0f, 0.76f, (passU - 0.90f) / 0.10f) : 1.0f);
                    phaseCarriage += (305f * servoSpeed) / SampleRate;
                    if (phaseCarriage >= 1f) phaseCarriage -= 1f;
                    float carriage = (Mathf.Sin(Mathf.Tau * phaseCarriage) * 0.65f + (phaseCarriage * 2f - 1f) * 0.35f) * 0.14f;

                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float hp = white - hpPrev * 0.75f;
                    hpPrev = white;

                    float raw = (pulse * 0.38f + harm * 0.36f + bodyThrum + hp * 0.24f) * gateEnv + carriage;
                    sample = (float)Math.Tanh(raw * 1.40) * sweepEnv * 0.56f;
                }
                else if (u >= 0.87f && u < 0.985f)
                {
                    float fu = (u - 0.87f) / 0.115f;
                    float clickEnv = Mathf.Exp(-fu * 7.5f) * 0.75f + Mathf.Sin(fu * Mathf.Pi) * 0.45f;
                    float t = (float)i / SampleRate;
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float ratchet = Mathf.Sin(Mathf.Tau * 390f * t) * 0.48f
                                  + Mathf.Sin(Mathf.Tau * 780f * t) * 0.28f
                                  + white * 0.32f;
                    sample = ratchet * clickEnv * 0.34f;
                }
                data[i] = sample;
            }
            return CreateMonoWav16(data);
        }

        private static AudioStreamWav BuildPrinterProprinterLine()
        {
            // Authentic 1985 IBM Proprinter XL 9-pin draft dot-matrix screech (~200 CPS, ~250ms per line)
            int len = Mathf.RoundToInt(SampleRate * 0.25f);
            var data = new float[len];
            var rng = new Random(42029);

            float phasePin = 0f;
            float phaseCarriage = 0f;
            float hpPrev = 0f;
            float gateTarget = 1f;
            float gateEnv = 1f;
            int nextGateChange = 0;
            float pinFreq = 1260f;

            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                if (i >= nextGateChange)
                {
                    bool isGap = rng.NextDouble() < 0.18;
                    gateTarget = isGap ? 0.12f : (0.72f + (float)rng.NextDouble() * 0.28f);
                    pinFreq = 1200f + (float)rng.NextDouble() * 250f;
                    nextGateChange = i + rng.Next(isGap ? 180 : 380, isGap ? 420 : 1020);
                }
                gateEnv += (gateTarget - gateEnv) * 0.048f;

                float sample = 0f;
                if (u < 0.84f)
                {
                    float sweepEnv = u < 0.03f ? (u / 0.03f)
                                   : (u > 0.78f ? (0.84f - u) / 0.06f : 1f);
                    phasePin += pinFreq / SampleRate;
                    if (phasePin >= 1f) phasePin -= 1f;

                    float pulse = phasePin < 0.21f ? 1f : -0.26f;
                    float harm = Mathf.Sin(Mathf.Tau * phasePin) * 0.34f
                               + Mathf.Sin(2f * Mathf.Tau * phasePin) * 0.30f
                               + Mathf.Sin(3f * Mathf.Tau * phasePin) * 0.24f
                               + Mathf.Sin(4f * Mathf.Tau * phasePin) * 0.18f;

                    phaseCarriage += 385f / SampleRate;
                    if (phaseCarriage >= 1f) phaseCarriage -= 1f;
                    float carriage = (phaseCarriage * 2f - 1f) * 0.16f;

                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float hp = white - hpPrev * 0.78f;
                    hpPrev = white;

                    float raw = (pulse * 0.42f + harm * 0.38f + hp * 0.26f) * gateEnv + carriage;
                    sample = (float)Math.Tanh(raw * 1.45) * sweepEnv * 0.54f;
                }
                else if (u >= 0.87f && u < 0.98f)
                {
                    float fu = (u - 0.87f) / 0.11f;
                    float feedEnv = Mathf.Sin(fu * Mathf.Pi);
                    float t = (float)i / SampleRate;
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float stepper = Mathf.Sin(Mathf.Tau * 540f * t) * 0.45f
                                  + Mathf.Sin(Mathf.Tau * 1080f * t) * 0.25f
                                  + white * 0.30f;
                    sample = stepper * feedEnv * 0.28f;
                }
                data[i] = sample;
            }
            return CreateMonoWav16(data);
        }

        private static AudioStreamWav BuildBeamSpringKeyClick()
        {
            // Realistic IBM 3278/3279 Beam-Spring + Solenoid mechanical clack (~42ms)
            int len = Mathf.RoundToInt(SampleRate * 0.042f);
            var data = new float[len];
            var rng = new Random(32781);

            float lp1 = 0f, lp2 = 0f, hpPrev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = white - hpPrev * 0.86f;
                hpPrev = white;

                lp1 += (white - lp1) * 0.14f;
                lp2 += (lp1 - lp2) * 0.14f;
                float bodyNoise = lp1 - lp2 * 0.55f;

                float snap = hp * Mathf.Exp(-t * 950f) * 0.72f;

                float ts = t - 0.0030f;
                float solenoid = 0f;
                if (ts > 0f)
                {
                    float attack = ts < 0.0008f ? (ts / 0.0008f) : 1f;
                    float clackEnv = Mathf.Exp(-ts * 195f) * attack;
                    float sharpHit = Mathf.Exp(-ts * 680f) * hp * 0.42f;
                    solenoid = (bodyNoise * 2.2f * clackEnv + sharpHit) * 0.78f;
                }

                float tr = t - 0.0115f;
                float rebound = tr > 0f ? hp * Mathf.Exp(-tr * 820f) * 0.18f : 0f;

                data[i] = (float)Math.Tanh((snap + solenoid + rebound) * 1.35);
            }
            return CreateMonoWav16(data);
        }

        private static AudioStreamWav BuildModelMKeyClick()
        {
            // Realistic IBM Model M (3472 InfoWindow) buckling-spring mechanical click (~34ms)
            int len = Mathf.RoundToInt(SampleRate * 0.034f);
            var data = new float[len];
            var rng = new Random(34721);

            float lp1 = 0f, lp2 = 0f, hpPrev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = white - hpPrev * 0.90f;
                hpPrev = white;

                lp1 += (white - lp1) * 0.22f;
                lp2 += (lp1 - lp2) * 0.18f;
                float plateClack = lp1 - lp2 * 0.70f;

                float snap = hp * Mathf.Exp(-t * 1350f) * 0.82f;

                float tb = t - 0.0018f;
                float clack = tb > 0f
                    ? (plateClack * 1.95f * Mathf.Exp(-tb * 240f) + hp * Mathf.Exp(-tb * 780f) * 0.28f) * 0.68f
                    : 0f;

                data[i] = (float)Math.Tanh((snap + clack) * 1.30);
            }
            return CreateMonoWav16(data);
        }

        private static AudioStreamWav BuildCardFeed()
        {
            // Crisp rapid punch-card feed zip/clack (1.2s burst)
            int len = Mathf.RoundToInt(SampleRate * 1.2f);
            var data = new float[len];
            var rng = new Random(2540);
            int cardStep = SampleRate / 18;

            for (int i = 0; i < len; i++)
            {
                int inCard = i % cardStep;
                float env = inCard < 480 ? (1f - inCard / 480f) : 0.04f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                data[i] = white * env * 0.65f;
            }
            return CreateMonoWav16(data);
        }

        private static AudioStreamWav BuildLightSwitchClick()
        {
            // Heavy industrial wall toggle switch mechanical snap (~55ms)
            int len = Mathf.RoundToInt(SampleRate * 0.055f);
            var data = new float[len];
            var rng = new Random(11024);

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float click1 = Mathf.Exp(-t * 360f) * (white * 0.65f + Mathf.Sin(Mathf.Tau * 1650f * t) * 0.35f);
                float t2 = t - 0.008f;
                float clack2 = t2 > 0f
                    ? Mathf.Exp(-t2 * 180f) * (Mathf.Sin(Mathf.Tau * 460f * t2) * 0.60f + white * 0.40f)
                    : 0f;
                data[i] = Mathf.Clamp(click1 * 0.55f + clack2 * 0.65f, -1f, 1f);
            }
            return CreateMonoWav16(data);
        }

        private static AudioStreamWav BuildAmbientRoomHum()
        {
            // Seamless 4.0-second silky HVAC plenum airflow + warm 60Hz/120Hz fluorescent ballast & room hum
            const int xfade = 4096;
            int loopLen = SampleRate * 4;
            int totalLen = loopLen + xfade;
            var raw = new float[totalLen];
            var rng = new Random(1974);
            float lp1 = 0f, lp2 = 0f, lp3 = 0f;

            for (int i = 0; i < totalLen; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = lp1 * 0.92f + white * 0.08f;
                lp2 = lp2 * 0.95f + lp1 * 0.05f;
                lp3 = lp3 * 0.975f + lp2 * 0.025f;
                float hum = Mathf.Sin(Mathf.Tau * 60f * t) * 0.10f
                          + Mathf.Sin(Mathf.Tau * 120f * t) * 0.045f;
                raw[i] = Mathf.Clamp((lp3 * 3.4f + lp2 * 0.45f + hum) * 0.45f, -0.95f, 0.95f);
            }

            // Equal-power crossfade splice for zero-click seamless looping
            for (int i = 0; i < xfade; i++)
            {
                float u = (float)i / xfade;
                raw[i] = raw[i] * Mathf.Sin(u * Mathf.Pi * 0.5f) + raw[loopLen + i] * Mathf.Cos(u * Mathf.Pi * 0.5f);
            }

            var finalData = new float[loopLen];
            Array.Copy(raw, finalData, loopLen);
            var wav = CreateMonoWav16(finalData);
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopBegin = 0;
            wav.LoopEnd = loopLen;
            return wav;
        }
    }
}
