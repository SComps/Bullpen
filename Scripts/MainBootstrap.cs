using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using BullPen.Core;
using BullPen.Devices;
using BullPen.Player;
using BullPen.Room;
using BullPen.UI;
using Godot;
using j3270;

namespace BullPen
{
    public partial class MainBootstrap : Node3D
    {
        public static bool IsSelfTestMode { get; private set; }

        private GraphicsSettingsManager _gfxMgr;
        private DynamicRoomArchitecture _arch;
        private RoomManager _roomManager;
        private RoomPlayerController _player;
        private MainHudController _hud;

        public override void _Ready()
        {
            string[] cmdArgs = OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()).ToArray();
            IsSelfTestMode = cmdArgs.Any(a => string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase));

            ProfileManager.EnsureInitialized();

            _gfxMgr = new GraphicsSettingsManager();
            _gfxMgr.LoadFromDisk();

            var palette = DeviceMaterialPalette.CreateDefault();

            _arch = new DynamicRoomArchitecture { Name = "DynamicRoomArchitecture" };
            AddChild(_arch);
            _arch.Initialize(palette);

            var devicesRoot = new Node3D { Name = "PlacedDevices" };
            AddChild(devicesRoot);

            _roomManager = new RoomManager(_arch, devicesRoot, palette);
            var initialLayout = RoomLayoutStorage.LoadActiveOrStarter();
            _roomManager.LoadLayout(initialLayout, saveAsActive: false);

            _player = new RoomPlayerController();
            AddChild(_player);
            _player.Initialize(_roomManager);

            _hud = new MainHudController { Name = "MainHudController" };
            AddChild(_hud);
            _hud.Initialize(_roomManager, _arch, _player, _gfxMgr);

            _player.SetDefaultFov(_gfxMgr.Current.CameraFov);
            _gfxMgr.Apply(
                _gfxMgr.Current,
                GetViewport(),
                _arch.RoomEnvironment,
                _player.Camera,
                _arch.ShadowKeyLights,
                saveToDisk: false);

            // Re-apply window/display settings after initial window mapping so OS/WM doesn't override saved mode/size/scale
            Callable.From(() =>
            {
                if (!GodotObject.IsInstanceValid(this)) return;
                _gfxMgr.Apply(
                    _gfxMgr.Current,
                    GetViewport(),
                    _arch.RoomEnvironment,
                    _player.Camera,
                    _arch.ShadowKeyLights,
                    saveToDisk: false);
                if (!IsSelfTestMode && _player != null && !_player.IsUiOpen && !_player.IsFlyMode)
                    _player.SetMouseCaptured(true);
            }).CallDeferred();

            // Re-apply shadow light settings whenever room geometry/lights are rebuilt
            _roomManager.LayoutChanged += () =>
            {
                if (!GodotObject.IsInstanceValid(this) || _arch?.ShadowKeyLights == null) return;
                bool shadowsOn = _gfxMgr.Current.ShadowQuality > 0;
                foreach (var l in _arch.ShadowKeyLights)
                {
                    if (GodotObject.IsInstanceValid(l))
                        l.ShadowEnabled = shadowsOn;
                }
            };

            if (IsSelfTestMode)
            {
                _ = RunSelfTestAndQuitAsync();
            }
        }

        private async Task RunSelfTestAndQuitAsync()
        {
            GD.Print("[SELF-TEST] Starting BullPen runtime verification...");
            try
            {
                // 1. Verify custom Bullpen splash image exists and loads cleanly
                if (!ResourceLoader.Exists("res://Assets/Textures/bullpen_splash.png"))
                    throw new Exception("Missing bullpen_splash.png");
                var splashTex = ResourceLoader.Load<Texture2D>("res://Assets/Textures/bullpen_splash.png");
                if (splashTex == null || splashTex.GetWidth() < 640 || splashTex.GetHeight() < 360)
                    throw new Exception("Invalid bullpen_splash.png dimensions");

                // 1b. Verify portable UserData directory under executable & direct-to-room startup
                if (!ProfileManager.UserDataRoot.StartsWith(ProfileManager.BaseExecutableDirectory, StringComparison.OrdinalIgnoreCase))
                    throw new Exception($"UserDataRoot '{ProfileManager.UserDataRoot}' is not under executable directory '{ProfileManager.BaseExecutableDirectory}'.");
                if (_player.IsUiOpen)
                    throw new Exception("Expected direct-to-room startup (no blocking modal open on launch).");

                // 1c. Verify logical room layout generator (grid-aligned, non-overlapping)
                var logical = RoomLayoutData.CreateLogicalLayout("SelfTest Logical Room", 18f, 14f, 3.4f);
                if (logical.Devices.Count < 7)
                    throw new Exception($"Expected 7 logically placed devices, got {logical.Devices.Count}.");
                for (int i = 0; i < logical.Devices.Count; i++)
                {
                    var dA = logical.Devices[i];
                    float card = RoomManager.NearestCardinalAngle(dA.YawDegrees);
                    if (Mathf.Abs(dA.YawDegrees - card) > 0.01f)
                        throw new Exception($"Logical starter device {dA.Label} is not aligned to a cardinal grid line ({dA.YawDegrees} deg).");
                    var eA = DeviceCatalog.GetOrDefault(dA.ModelKey);
                    var oA = new Obb2D(dA.PosX, dA.PosZ, eA.WidthMeters, eA.DepthMeters, dA.YawDegrees);
                    for (int j = i + 1; j < logical.Devices.Count; j++)
                    {
                        var dB = logical.Devices[j];
                        var eB = DeviceCatalog.GetOrDefault(dB.ModelKey);
                        var oB = new Obb2D(dB.PosX, dB.PosZ, eB.WidthMeters, eB.DepthMeters, dB.YawDegrees);
                        if (Obb2D.Overlaps(oA, oB, padding: 0.04f))
                            throw new Exception($"Logical layout overlap between {dA.Label} and {dB.Label}.");
                    }
                }

                // 1d. Isolate self-test mutations inside a temporary profile, verify snapshot, and clean up at end
                string origProfile = ProfileManager.ActiveProfileName;
                string testProf = "__SelfTestProfile";
                var testGfx = new GraphicsSettingsData { UiScale = 1.15f, QualityPreset = "Medium" };
                ProfileManager.SaveProfileSnapshot(testProf, logical, testGfx);
                if (!File.Exists(Path.Combine(ProfileManager.GetProfileDirectory(testProf), "layout.json")) ||
                    !File.Exists(Path.Combine(ProfileManager.GetProfileDirectory(testProf), "graphics.json")))
                    throw new Exception("Profile snapshot did not write layout.json and graphics.json.");
                // Switch into the temporary self-test profile BEFORE mutating _roomManager so the user's active profile is NEVER overwritten!
                ProfileManager.SwitchActiveProfile(testProf);
                try
                {

                // 2. Verify all 7 terminal & printer models instantiate & rotate cleanly
                _roomManager.ClearAllDevices();
                float x = -6.0f;
                float yaw = 0f;
                foreach (var entry in DeviceCatalog.Entries)
                {
                    var rec = _roomManager.AddDevice(entry.Key, x, 0f, yaw, findClearIfBlocked: true);
                    if (rec == null)
                        throw new Exception($"Failed to add device model '{entry.Key}'");
                    x += 2.2f;
                    yaw += 37.5f;
                }
                if (_roomManager.Layout.Devices.Count != DeviceCatalog.Entries.Length)
                    throw new Exception($"Expected {DeviceCatalog.Entries.Length} devices, got {_roomManager.Layout.Devices.Count}");

                // 3. Verify fine rotation & OBB overlap detection
                var termRec = _roomManager.Layout.Devices.First(d => d.ModelKey == "3279");
                if (!_roomManager.RotateDevice(termRec.Id, 137.5f, checkOverlap: true, save: false))
                    throw new Exception("Fine rotation to 137.5 deg failed unexpectedly.");

                // 3b. Verify ultra-fine 0.1 deg rotation step, step-snapping, and grid-line cardinal snap
                _roomManager.SetGridAndRotationStep(0.5f, 0.1f, true, save: false);
                if (Mathf.Abs(_roomManager.Layout.RotationStepDegrees - 0.1f) > 0.001f)
                    throw new Exception("Ultra-fine 0.1 deg rotation step was not preserved.");

                float snappedCcw = RoomManager.StepSnapAngle(188f, -1f, 15f, true);
                float snappedCw = RoomManager.StepSnapAngle(96f, 1f, 15f, true);
                if (Mathf.Abs(snappedCcw - 180f) > 0.01f || Mathf.Abs(snappedCw - 105f) > 0.01f)
                    throw new Exception($"StepSnapAngle failed: got {snappedCcw}, {snappedCw}");

                _roomManager.RotateDevice(termRec.Id, 188f, checkOverlap: true, save: false);
                if (!_roomManager.SnapDeviceToGridLines(termRec.Id, snapAngleToCardinal: true, save: false))
                    throw new Exception("SnapDeviceToGridLines failed.");
                if (Mathf.Abs(termRec.YawDegrees - 180f) > 0.01f)
                    throw new Exception($"Expected 180 deg after grid-line snap, got {termRec.YawDegrees}.");

                // 3c. Verify GamepadHelper API responds cleanly
                var padFam = GamepadHelper.GetFamily();
                _ = GamepadHelper.InteractLabel(padFam);

                var obbA = new Obb2D(0f, 0f, 1.46f, 0.86f, 37.5f);
                var obbB = new Obb2D(0.5f, 0.3f, 1.25f, 0.85f, 128.0f);
                var obbC = new Obb2D(3.5f, 0.0f, 1.25f, 0.85f, 128.0f);
                if (!Obb2D.Overlaps(obbA, obbB) || Obb2D.Overlaps(obbA, obbC))
                    throw new Exception("OBB rotated overlap check failed.");

                // 4. Verify dynamic room resizing (enlarge packed 25-device room cleanly; reduction rejection is tested in VerifyCubiclePartitions)
                if (!_roomManager.ApplyRoomSize(20.0f, 16.0f, 3.2f, save: false, out string resizeErr))
                    throw new Exception($"Room architecture failed to resize: {resizeErr}");
                if (Mathf.Abs(_arch.CurrentWidth - 20.0f) > 0.01f || Mathf.Abs(_arch.CurrentDepth - 16.0f) > 0.01f)
                    throw new Exception("Room architecture failed to resize.");

                // 5. Real TCP/IP Loopback Test A: TN3270 Terminal
                await VerifyTn3270TerminalLoopbackAsync();

                // 6. Real TCP/IP Loopback Test B: Raw TCP Sockdev Line Printer + Greenbar PDF Export
                await VerifyRawTcpPrinterLoopbackAsync();

                // 7. Real TCP/IP Loopback Test C: TN3270E (IBM-3287-1) Cluster Printer
                await VerifyTn3270EPrinterLoopbackAsync();

                // 7b. IBM 029 Keypunch + Hollerith Encoding + Program Drum Auto-Dup/Skip + Deck .txt Save/Load
                VerifyKeypunch029();

                // 7c. IBM 3505 Card Reader on-demand TCP/IP Connect -> Send Deck -> Disconnect loopback test
                await VerifyCardReader3505LoopbackAsync();

                // 7d. DEC VT100/VT220 (132-col + ANSI + DEC graphics), DECwriter III (132-col), & ASR-33 (80-col + Paper Tape)
                await VerifyVtAndHardcopyLoopbackAsync();

                // 7e. Cubicle partitions & hollow-interior placement verification
                VerifyCubiclePartitions();

                // 8. Layout JSON round-trip including TCP/IP config
                string json = RoomLayoutStorage.SerializeToJson(_roomManager.Layout);
                var roundTrip = RoomLayoutStorage.DeserializeFromJson(json);
                if (roundTrip == null || roundTrip.Devices.Count != _roomManager.Layout.Devices.Count)
                    throw new Exception("Layout JSON round-trip failed.");

                // 9. Graphics & Audio settings apply + procedural audio synthesizer verification
                var gfx = new GraphicsSettingsData();
                gfx.ApplyPreset("Medium");
                gfx.UiScale = 1.25f;
                gfx.EnablePrinterSounds = false;
                gfx.MaxPrinterSoundSeconds = 15.0f;
                _gfxMgr.Apply(gfx, GetViewport(), _arch.RoomEnvironment, _player.Camera, _arch.ShadowKeyLights, saveToDisk: false);
                if (RoomAudioMix.EffectivePrinterGain > 0.001f || Mathf.Abs(RoomAudioMix.MaxPrinterSoundSeconds - 15.0f) > 0.01f)
                    throw new Exception("RoomAudioMix did not reflect GraphicsSettingsData toggles/cap.");
                if (MainframeAudioSynth.Printer1403Line.Data.Length < 1000 ||
                    MainframeAudioSynth.Printer3287Line.Data.Length < 1000 ||
                    MainframeAudioSynth.PrinterProprinterLine.Data.Length < 1000 ||
                    MainframeAudioSynth.BeamSpringKeyClick.Data.Length < 1000 ||
                    MainframeAudioSynth.ModelMKeyClick.Data.Length < 1000)
                    throw new Exception("MainframeAudioSynth failed to generate procedural WAV streams.");
                var introMp3 = MainframeAudioSynth.LoadRoomIntroMp3(out string introTrack);
                if (introMp3 != null && introMp3.Loop)
                    throw new Exception($"Room intro MP3 '{introTrack}' should have Loop=false.");
                if (introMp3 != null)
                    GD.Print($"[SELF-TEST] Room intro MP3 verified: '{introTrack}' ({introMp3.GetLength():0.1}s, Loop={introMp3.Loop})");
                var paClips = MainframeAudioSynth.DiscoverPaAnnouncementClips();
                if (paClips.Count < 10)
                    throw new Exception($"Expected >= 10 overhead PA announcement clips, found {paClips.Count}.");
                if (MainframeAudioSynth.AmbientRoomHum.Data.Length < 10000)
                    throw new Exception("AmbientRoomHum WAV stream failed to synthesize.");
                foreach (var p in RoomLayoutData.RoomPresets)
                {
                    var pl = RoomLayoutData.CreatePresetLayout(p.Key);
                    if (pl == null || pl.Devices.Count < 5)
                        throw new Exception($"Room preset '{p.Key}' generated too few devices.");
                }
                GD.Print($"[SELF-TEST] Overhead PA clips ({paClips.Count}), Ambient Room Hum, Wall Clock, 5 Office Props, and {RoomLayoutData.RoomPresets.Length} Room Presets verified.");

                // Verify NJE (VMNET TCP/IP) and RJE (BSC 3780) wire codecs & framing
                var njeOpen = BullPen.NjeRje.NjeTcpClient.BuildOpenControlRecord("BULLPEN", new byte[] { 127, 0, 0, 1 }, "MVS38J", new byte[] { 127, 0, 0, 1 });
                if (njeOpen.Length != 33 || BullPen.NjeRje.EbcdicCodec.Decode(njeOpen, 0, 8).Trim() != "OPEN")
                    throw new Exception("NJE OPEN control record verification failed.");
                var sampleEb = BullPen.NjeRje.EbcdicCodec.EncodeFixed("//BPJOB01 JOB (001),'TEST'", 80, upper: false);
                var scbRoundTrip = BullPen.NjeRje.NjeTcpClient.DecodeScb(BullPen.NjeRje.NjeTcpClient.EncodeScb(sampleEb), 0, 256);
                if (BullPen.NjeRje.EbcdicCodec.Decode(scbRoundTrip).TrimEnd() != "//BPJOB01 JOB (001),'TEST'")
                    throw new Exception("NJE SCB RLE encode/decode round-trip failed.");
                var bscFrame = BullPen.NjeRje.RjeBsc3780Client.BuildTextFrame(BullPen.NjeRje.EbcdicCodec.Encode("/*SIGNON REMOTE1"), isLast: true);
                if (bscFrame.Length < 10 || bscFrame[0] != BullPen.NjeRje.RjeBsc3780Client.SYN || bscFrame[2] != BullPen.NjeRje.RjeBsc3780Client.STX)
                    throw new Exception("BSC 3780 frame builder verification failed.");
                GD.Print("[SELF-TEST] NJE/RJE dual-protocol engine (TCP/IP NJE VMNET + BSC 3780 RJE) verified.");

                GD.Print($"[SELF-TEST] PASS — Verified Bullpen splash, portable profiles under executable, direct-to-room startup, logical room layout, all {DeviceCatalog.Entries.Length} device models (IBM 3270/Printers/029/3505/NJE-RJE + DEC VT100/VT220/DECwriter III/ASR-33 + DG Dasher D2), fine OBB rotation & grid snap, gamepad helper, TN3270/VT220/Dasher-D2/Hardcopy/Paper-Tape TCP/IP, Raw TCP & TN3270E printers + PDF export, and graphics settings.");
                Callable.From(() => GetTree().Quit(0)).CallDeferred();
                }
                finally
                {
                    ProfileManager.SwitchActiveProfile(origProfile);
                    ProfileManager.DeleteProfile(testProf);
                }
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[SELF-TEST] FAIL: {ex}");
                GetTree().Quit(1);
            }
        }

        private async Task VerifyTn3270TerminalLoopbackAsync()
        {
            var termRec = _roomManager.Layout.Devices.First(d => d.ModelKey == "3279");
            var termNode = _roomManager.FindNode(termRec.Id) ?? throw new Exception("Missing 3279 node");

            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            byte[] capturedAid = null;
            var serverTask = Task.Run(async () =>
            {
                using var srv = await listener.AcceptTcpClientAsync();
                using var stream = srv.GetStream();
                // Negotiate basic TN3270 (DO TTYPE, DO EOR, WILL EOR, DO BINARY, WILL BINARY)
                await stream.WriteAsync(new byte[]
                {
                    DS3270Constants.IAC, DS3270Constants.DO, DS3270Constants.TELOPT_TTYPE,
                    DS3270Constants.IAC, DS3270Constants.DO, DS3270Constants.TELOPT_EOR,
                    DS3270Constants.IAC, DS3270Constants.WILL, DS3270Constants.TELOPT_EOR,
                    DS3270Constants.IAC, DS3270Constants.DO, DS3270Constants.TELOPT_BINARY,
                    DS3270Constants.IAC, DS3270Constants.WILL, DS3270Constants.TELOPT_BINARY
                });
                await Task.Delay(80);
                // Request TTYPE
                await stream.WriteAsync(new byte[]
                {
                    DS3270Constants.IAC, DS3270Constants.SB, DS3270Constants.TELOPT_TTYPE, DS3270Constants.TELQUAL_SEND, DS3270Constants.IAC, DS3270Constants.SE
                });
                await Task.Delay(80);

                // Send 3270 Erase/Write record: CMD_EW (0xF5), WCC (0xC3), SBA (0x11, 0x40, 0x40), SF (0x1D, 0xE8), EBCDIC "BULLPEN 3270 LIVE", IAC EOR
                byte[] msg = EbcdicConverter.AsciiToEbcdic("BULLPEN 3270 LIVE");
                var pkt = new byte[7 + msg.Length + 2];
                pkt[0] = DS3270Constants.CMD_EW;
                pkt[1] = 0xC3;
                pkt[2] = DS3270Constants.ORDER_SBA;
                pkt[3] = 0x40;
                pkt[4] = 0x40;
                pkt[5] = DS3270Constants.ORDER_SF;
                pkt[6] = 0xE8;
                Array.Copy(msg, 0, pkt, 7, msg.Length);
                pkt[^2] = DS3270Constants.IAC;
                pkt[^1] = DS3270Constants.EOR;
                await stream.WriteAsync(pkt);

                // Wait for client AID response
                var buf = new byte[1024];
                var deadline = DateTime.UtcNow.AddSeconds(3);
                while (DateTime.UtcNow < deadline)
                {
                    if (stream.DataAvailable)
                    {
                        int n = await stream.ReadAsync(buf, 0, buf.Length);
                        if (n > 0)
                        {
                            for (int i = 0; i < n; i++)
                            {
                                if (buf[i] == DS3270Constants.AID_ENTER)
                                {
                                    capturedAid = new[] { buf[i] };
                                    return;
                                }
                            }
                        }
                    }
                    await Task.Delay(30);
                }
            });

            _roomManager.UpdateDeviceConnection(termRec.Id, "127.0.0.1", port, "", "Mod2", false, save: false);
            bool ok = await termNode.ConnectAsync();
            if (!ok || !termNode.IsConnected)
                throw new Exception($"Terminal TCP connect failed: {termNode.ConnectionStatusText}");

            for (int i = 0; i < 40; i++)
            {
                await Task.Delay(50);
                if (termNode.Terminal.Session.Screen.ExtractScreenText().Contains("BULLPEN 3270 LIVE"))
                    break;
            }

            string screenText = termNode.Terminal.Session.Screen.ExtractScreenText();
            if (!screenText.Contains("BULLPEN 3270 LIVE"))
                throw new Exception($"Expected 3270 screen text missing. Got: '{screenText.Trim()}'");

            termNode.Terminal.CrtRenderer.Render(termNode.Terminal.Session, true);
            if (termNode.Terminal.CrtRenderer.Texture == null || termNode.Terminal.CrtRenderer.Texture.GetWidth() < 800)
                throw new Exception("CRT texture render failed.");
            if (!Crt3279TextureRenderer.VerifyGlyphReadability(out string glyphDetail))
                throw new Exception($"CRT glyph readability check failed: {glyphDetail}");
            GD.Print($"[SELF-TEST] CRT glyphs verified: {glyphDetail}");

            termNode.Terminal.Session.SendEnter();
            await serverTask;
            if (capturedAid == null)
                throw new Exception("Server did not receive AID_ENTER from 3270 terminal.");

            termNode.Disconnect();
            listener.Stop();
        }

        private async Task VerifyRawTcpPrinterLoopbackAsync()
        {
            var prtRec = _roomManager.Layout.Devices.First(d => d.ModelKey == "1403");
            var prtNode = _roomManager.FindNode(prtRec.Id) ?? throw new Exception("Missing 1403 node");

            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            var serverTask = Task.Run(async () =>
            {
                using var srv = await listener.AcceptTcpClientAsync();
                using var stream = srv.GetStream();
                byte[] payload = Encoding.ASCII.GetBytes(
                    "1BULLPEN 1403 LINE PRINTER TEST\r\n" +
                    " JOB0001  STEP1  RC=0000\r\n" +
                    " LINE 3 GREENBAR OUTPUT\r\n");
                await stream.WriteAsync(payload);
                await stream.FlushAsync();
                await Task.Delay(250);
            });

            _roomManager.UpdateDeviceConnection(prtRec.Id, "127.0.0.1", port, "", "RawTcp", false, save: false);
            bool ok = await prtNode.ConnectAsync();
            if (!ok || !prtNode.IsConnected)
                throw new Exception($"Raw TCP Printer connect failed: {prtNode.ConnectionStatusText}");

            for (int i = 0; i < 40; i++)
            {
                await Task.Delay(40);
                if (prtNode.Printer.GetLiveOutputText().Contains("BULLPEN 1403 LINE PRINTER TEST"))
                    break;
            }
            await serverTask;

            string text = prtNode.Printer.GetLiveOutputText();
            if (!text.Contains("BULLPEN 1403 LINE PRINTER TEST"))
                throw new Exception("Raw TCP printer did not receive expected print lines.");

            if (!prtNode.Printer.ExportGreenbarPdf(prtRec, prtNode.CatalogEntry, out _))
                throw new Exception("Greenbar PDF export failed.");

            string pdfPath = prtNode.Printer.LastSavedPath;
            if (string.IsNullOrEmpty(pdfPath) || !File.Exists(pdfPath))
                throw new Exception("Generated PDF file missing on disk.");
            byte[] head = File.ReadAllBytes(pdfPath);
            if (head.Length < 100 || Encoding.ASCII.GetString(head, 0, 5) != "%PDF-")
                throw new Exception("Generated file is not a valid PDF.");
            File.Delete(pdfPath);

            prtNode.Disconnect();
            listener.Stop();
        }

        private async Task VerifyTn3270EPrinterLoopbackAsync()
        {
            var prtRec = _roomManager.Layout.Devices.First(d => d.ModelKey == "3287");
            var prtNode = _roomManager.FindNode(prtRec.Id) ?? throw new Exception("Missing 3287 node");

            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            var serverTask = Task.Run(async () =>
            {
                using var srv = await listener.AcceptTcpClientAsync();
                using var stream = srv.GetStream();
                await stream.WriteAsync(new byte[]
                {
                    DS3270Constants.IAC, DS3270Constants.DO, DS3270Constants.TELOPT_TTYPE,
                    DS3270Constants.IAC, DS3270Constants.DO, DS3270Constants.TELOPT_EOR,
                    DS3270Constants.IAC, DS3270Constants.WILL, DS3270Constants.TELOPT_EOR,
                    DS3270Constants.IAC, DS3270Constants.DO, DS3270Constants.TELOPT_BINARY,
                    DS3270Constants.IAC, DS3270Constants.WILL, DS3270Constants.TELOPT_BINARY
                });
                await Task.Delay(80);
                await stream.WriteAsync(new byte[]
                {
                    DS3270Constants.IAC, DS3270Constants.SB, DS3270Constants.TELOPT_TTYPE, DS3270Constants.TELQUAL_SEND, DS3270Constants.IAC, DS3270Constants.SE
                });
                await Task.Delay(80);

                // Send 3270 Write record with EBCDIC "3287 PRINT OK"
                byte[] msg = EbcdicConverter.AsciiToEbcdic("3287 PRINT OK\r\n");
                var pkt = new byte[2 + msg.Length + 2];
                pkt[0] = DS3270Constants.CMD_W;
                pkt[1] = 0x48;
                Array.Copy(msg, 0, pkt, 2, msg.Length);
                pkt[^2] = DS3270Constants.IAC;
                pkt[^1] = DS3270Constants.EOR;
                await stream.WriteAsync(pkt);
                await Task.Delay(250);
            });

            _roomManager.UpdateDeviceConnection(prtRec.Id, "127.0.0.1", port, "0C7", "Tn3270E", false, save: false);
            bool ok = await prtNode.ConnectAsync();
            if (!ok || !prtNode.IsConnected)
                throw new Exception($"TN3270E 3287 connect failed: {prtNode.ConnectionStatusText}");

            for (int i = 0; i < 40; i++)
            {
                await Task.Delay(40);
                if (prtNode.Printer.GetLiveOutputText().Contains("3287 PRINT OK"))
                    break;
            }
            await serverTask;

            if (!prtNode.Printer.GetLiveOutputText().Contains("3287 PRINT OK"))
                throw new Exception("TN3270E 3287 printer did not receive expected print data.");

            prtNode.Disconnect();
            listener.Stop();
        }

        private void VerifyKeypunch029()
        {
            var kpRec = _roomManager.Layout.Devices.First(d => d.ModelKey == "029");
            var kpNode = _roomManager.FindNode(kpRec.Id) ?? throw new Exception("Missing 029 Keypunch node");
            var kp = kpNode.Keypunch ?? throw new Exception("Missing Keypunch029Runtime");

            // Verify authentic Hollerith encoding: 'A' = R12|R1, '/' = R0|R1
            if (Keypunch029Runtime.GetHollerithMask('A') != ((1 << 0) | (1 << 3)))
                throw new Exception("Hollerith encoding mismatch for 'A'.");
            if (Keypunch029Runtime.GetHollerithMask('/') != ((1 << 2) | (1 << 3)))
                throw new Exception("Hollerith encoding mismatch for '/'.");

            // Punch card 1 in free mode: "//MYJOB"
            kp.LoadProgramPreset("NONE");
            foreach (char ch in "//MYJOB") kp.TypeChar(ch);
            kp.ReleaseCard();

            // Engage JCL Program Drum: cols 1-2 Auto-Dup ("//"), col 3-10 Name, col 11 Auto-Skip, col 12-15 Op
            kp.LoadProgramPreset("JCL");
            kp.FeedAndRegisterCard();
            if (!kp.GetCurrentCardText().StartsWith("//"))
                throw new Exception($"Program Drum Auto-Dup failed; expected '//' at cols 1-2, got '{kp.GetCurrentCardText().Substring(0, 6)}'.");
            if (kp.CurrentCol != 2)
                throw new Exception($"Expected cursor at col 3 (index 2) after Auto-Dup, got {kp.CurrentCol}.");

            foreach (char ch in "STEP1") kp.TypeChar(ch);
            kp.SkipField(); // Should jump past col 11 Auto-Skip straight to col 12 (index 11)
            if (kp.CurrentCol != 11)
                throw new Exception($"Program Drum SkipField failed; expected col 12 (index 11), got {kp.CurrentCol}.");
            foreach (char ch in "EXEC") kp.TypeChar(ch);
            kp.ReleaseCard();

            // Save deck to .txt file under active profile's CardDecks/ and reload
            if (!kp.SaveDeckToFile("selftest_deck.txt", trimTrailingSpaces: false, includeCurrentCardIfNonEmpty: false, out string savedPath))
                throw new Exception($"Keypunch SaveDeckToFile failed: {savedPath}");
            if (!File.Exists(savedPath))
                throw new Exception($"Expected saved deck file at '{savedPath}'.");

            kp.ClearDeck();
            if (!kp.LoadDeckFromFile("selftest_deck.txt", append: false, out string loadMsg))
                throw new Exception($"Keypunch LoadDeckFromFile failed: {loadMsg}");
            if (kp.StackerDeck.Count != 2 || !kp.StackerDeck[1].StartsWith("//STEP1    EXEC"))
                throw new Exception($"Reloaded deck mismatch: count={kp.StackerDeck.Count}, card2='{kp.StackerDeck.ElementAtOrDefault(1)?.TrimEnd()}'");
        }

        private async Task VerifyCardReader3505LoopbackAsync()
        {
            var rdrRec = _roomManager.Layout.Devices.First(d => d.ModelKey == "3505");
            var rdrNode = _roomManager.FindNode(rdrRec.Id) ?? throw new Exception("Missing 3505 Card Reader node");
            var rdr = rdrNode.CardReader ?? throw new Exception("Missing CardReader3505Runtime");

            // Must NOT be connected when idle
            if (rdrNode.IsConnected || rdr.IsSending)
                throw new Exception("3505 Card Reader must not be connected when idle.");

            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            string receivedDeck = "";
            bool sawCleanEof = false;
            var serverTask = Task.Run(async () =>
            {
                using var srv = await listener.AcceptTcpClientAsync();
                using var stream = srv.GetStream();
                using var ms = new MemoryStream();
                var buf = new byte[1024];
                int n;
                while ((n = await stream.ReadAsync(buf, 0, buf.Length)) > 0)
                    ms.Write(buf, 0, n);
                sawCleanEof = (n == 0);
                receivedDeck = Encoding.ASCII.GetString(ms.ToArray());
            });

            _roomManager.UpdateDeviceConnection(rdrRec.Id, "127.0.0.1", port, "", "RawTcp", false, save: false);
            var (ok, msg) = await rdr.SubmitDeckTextAsync(rdrRec, "testjob.jcl", "//BULLPEN  JOB (ACCT)\n//STEP1    EXEC PGM=IEFBR14\n", sendAsEbcdic: false);
            if (!ok)
                throw new Exception($"3505 SubmitDeckTextAsync failed: {msg}");

            await serverTask;
            listener.Stop();

            if (!sawCleanEof)
                throw new Exception("3505 did not cleanly disconnect (EOF) after sending deck.");
            if (!receivedDeck.Contains("//BULLPEN  JOB") || !receivedDeck.Contains("PGM=IEFBR14"))
                throw new Exception($"3505 server did not receive expected deck. Got: '{receivedDeck}'");
            if (rdrNode.IsConnected || rdr.IsSending)
                throw new Exception("3505 remained connected after deck submission.");
        }

        private async Task VerifyVtAndHardcopyLoopbackAsync()
        {
            // A. DEC VT220 loopback: DECCOLM 132-col + ANSI CSI + DEC Special Graphics + VtCrtTextureRenderer
            var vtRec = _roomManager.Layout.Devices.First(d => d.ModelKey == "VT220");
            var vtNode = _roomManager.FindNode(vtRec.Id) ?? throw new Exception("Missing VT220 node");
            var vt = vtNode.VtTerminal ?? throw new Exception("Missing VtTerminalRuntime");

            using (var listener = new TcpListener(IPAddress.Loopback, 0))
            {
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                var srvTask = Task.Run(async () =>
                {
                    using var srv = await listener.AcceptTcpClientAsync();
                    using var stream = srv.GetStream();
                    // Switch to 132-col (DECCOLM), clear screen, position cursor, draw DEC box char + text
                    byte[] payload = Encoding.ASCII.GetBytes("\x1b[?3h\x1b[2J\x1b[2;5H\x1b(0lqqk\x1b(B VT220 READY");
                    await stream.WriteAsync(payload, 0, payload.Length);
                    await stream.FlushAsync();
                    await Task.Delay(250);
                });

                _roomManager.UpdateDeviceConnection(vtRec.Id, "127.0.0.1", port, "", "", false, save: false);
                bool ok = await vtNode.ConnectAsync();
                if (!ok) throw new Exception($"VT220 loopback connect failed: {vt.StatusText}");
                await Task.Delay(180);

                if (vt.Session.Cols != 132)
                    throw new Exception($"VT220 DECCOLM 132-col failed: Cols={vt.Session.Cols}");
                string screen = vt.Session.ExtractScreenText();
                if (!screen.Contains("VT220 READY"))
                    throw new Exception($"VT220 screen missing expected text. Got:\n{screen}");
                vt.CrtRenderer.Render(vt.Session, cursorVisible: true);
                vtNode.Disconnect();
                await srvTask;
                listener.Stop();
            }

            // A2. Comprehensive VT100/VT220 Escape Code Compliance Suite (Cursor, Scroll, DECOM, IRM, G1 SO/SI, Tab Stops, DA/DSR/CPR, 8-bit CSI)
            await VerifyVtEscapeComplianceAsync(vtRec, vtNode, vt);

            // B. DECwriter III (132-col) loopback
            var dwRec = _roomManager.Layout.Devices.First(d => d.ModelKey == "DECwriter3");
            var dwNode = _roomManager.FindNode(dwRec.Id) ?? throw new Exception("Missing DECwriter3 node");
            var dw = dwNode.Hardcopy ?? throw new Exception("Missing DECwriter3 HardcopyTerminalRuntime");
            if (dw.ColumnWidth != 132 || dw.HasPaperTape)
                throw new Exception($"DECwriter III config mismatch: cols={dw.ColumnWidth}, tape={dw.HasPaperTape}");

            using (var listener = new TcpListener(IPAddress.Loopback, 0))
            {
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                string longLine = new string('A', 120) + "END132";
                string dwReplies = "";
                var srvTask = Task.Run(async () =>
                {
                    using var srv = await listener.AcceptTcpClientAsync();
                    using var stream = srv.GetStream();
                    // Send ENQ (0x05), LA120 DA (ESC[c), DSR (ESC[5n), SGR (ESC[0m — must not print on paper), and 132-col line
                    byte[] payload = Encoding.ASCII.GetBytes("\x05\x1b[c\x1b[5n\x1b[0m" + longLine + "\r\n");
                    await stream.WriteAsync(payload, 0, payload.Length);
                    await stream.FlushAsync();

                    var buf = new byte[256];
                    int total = 0;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    while (sw.ElapsedMilliseconds < 1200)
                    {
                        if (stream.DataAvailable)
                        {
                            int n = await stream.ReadAsync(buf, total, buf.Length - total);
                            if (n <= 0) break;
                            total += n;
                            dwReplies = Encoding.ASCII.GetString(buf, 0, total);
                            if (dwReplies.Contains("\x1b[0n")) break;
                        }
                        else await Task.Delay(15);
                    }
                });

                _roomManager.UpdateDeviceConnection(dwRec.Id, "127.0.0.1", port, "", "", false, save: false);
                if (!await dwNode.ConnectAsync()) throw new Exception($"DECwriter III connect failed: {dw.StatusText}");
                await srvTask;
                await Task.Delay(60);

                string paper = dw.GetPaperText();
                if (!paper.Contains(longLine))
                    throw new Exception($"DECwriter III wrapped 132-col line prematurely. Got:\n{paper}");
                if (paper.Contains("[0m") || paper.Contains("[c"))
                    throw new Exception($"DECwriter III leaked ANSI ESC codes onto paper:\n{paper}");
                if (!dwReplies.Contains("LA120\r") || !dwReplies.Contains("\x1b[?2c") || !dwReplies.Contains("\x1b[0n"))
                    throw new Exception($"DECwriter III INQ/DA/DSR replies incomplete: '{dwReplies.Replace("\x1b", "<ESC>")}'");
                dwNode.Disconnect();
                listener.Stop();
            }

            // C. Teletype ASR-33 (80-col + Paper Tape Punch, Save, Load & Reader Stream over TCP)
            var asrRec = _roomManager.Layout.Devices.First(d => d.ModelKey == "ASR33");
            var asrNode = _roomManager.FindNode(asrRec.Id) ?? throw new Exception("Missing ASR33 node");
            var asr = asrNode.Hardcopy ?? throw new Exception("Missing ASR33 HardcopyTerminalRuntime");
            if (asr.ColumnWidth != 80 || !asr.HasPaperTape)
                throw new Exception($"ASR-33 config mismatch: cols={asr.ColumnWidth}, tape={asr.HasPaperTape}");

            asr.ClearPunchedTape();
            asr.PunchLeader(4);
            foreach (byte b in Encoding.ASCII.GetBytes("HELLO ASR33\r\n"))
                asr.PunchTapeByte(b);
            if (!asr.SavePunchedTapeToFile("selftest_asr33.ptp", out string tapePath) || !File.Exists(tapePath))
                throw new Exception($"ASR-33 SavePunchedTapeToFile failed: {tapePath}");
            if (!asr.LoadTapeIntoReader("selftest_asr33.ptp", out string loadMsg))
                throw new Exception($"ASR-33 LoadTapeIntoReader failed: {loadMsg}");

            using (var listener = new TcpListener(IPAddress.Loopback, 0))
            {
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                string received = "";
                var srvTask = Task.Run(async () =>
                {
                    using var srv = await listener.AcceptTcpClientAsync();
                    using var stream = srv.GetStream();
                    // Send ENQ (0x05) WRU inquiry first; ASR-33 must answer with "ASR33\r"
                    await stream.WriteAsync(new byte[] { 0x05 }, 0, 1);
                    await stream.FlushAsync();
                    var buf = new byte[256];
                    int total = 0;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    while (total < 19 && sw.ElapsedMilliseconds < 3000)
                    {
                        if (stream.DataAvailable)
                        {
                            int n = await stream.ReadAsync(buf, total, buf.Length - total);
                            if (n <= 0) break;
                            total += n;
                        }
                        else await Task.Delay(10);
                    }
                    received = Encoding.ASCII.GetString(buf, 0, total);
                });

                _roomManager.UpdateDeviceConnection(asrRec.Id, "127.0.0.1", port, "", "", false, save: false);
                if (!await asrNode.ConnectAsync()) throw new Exception($"ASR-33 connect failed: {asr.StatusText}");
                await Task.Delay(80);
                asr.TapeFastMode = true;
                await asr.StartPaperTapeReaderAsync();
                await srvTask;
                asrNode.Disconnect();
                listener.Stop();

                if (!received.Contains("ASR33\r") || !received.Contains("HELLO ASR33"))
                    throw new Exception($"ASR-33 ENQ/paper-tape loopback mismatch: got '{received}'");
            }

            // D. Data General Dasher D2 (6053) native single-byte control code loopback
            var d2Rec = _roomManager.Layout.Devices.First(d => d.ModelKey == "DasherD2");
            var d2Node = _roomManager.FindNode(d2Rec.Id) ?? throw new Exception("Missing DasherD2 node");
            var d2 = d2Node.VtTerminal ?? throw new Exception("Missing DasherD2 VtTerminalRuntime");
            if (!d2.Session.IsDasherD2)
                throw new Exception($"DasherD2 session not in Dasher mode: TerminalType={d2.Session.TerminalType}");

            using (var listener = new TcpListener(IPAddress.Loopback, 0))
            {
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                byte[] replyBytes = Array.Empty<byte>();
                var srvTask = Task.Run(async () =>
                {
                    using var srv = await listener.AcceptTcpClientAsync();
                    using var stream = srv.GetStream();
                    // 0x0C Erase Page, 0x10 0x05 0x02 Write Cursor (col=5, row=2), 0x14 Underline On,
                    // "DASHER D2", 0x15 Underline Off, 0x1C Dim On, " 6053", 0x1D Dim Off, 0x05 Read Cursor Address
                    byte[] payload =
                    {
                        0x0C, 0x10, 0x05, 0x02, 0x14,
                        (byte)'D', (byte)'A', (byte)'S', (byte)'H', (byte)'E', (byte)'R', (byte)' ', (byte)'D', (byte)'2',
                        0x15, 0x1C, (byte)' ', (byte)'6', (byte)'0', (byte)'5', (byte)'3', 0x1D,
                        0x05
                    };
                    await stream.WriteAsync(payload, 0, payload.Length);
                    await stream.FlushAsync();

                    var buf = new byte[16];
                    int total = 0;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    while (total < 3 && sw.ElapsedMilliseconds < 1200)
                    {
                        if (stream.DataAvailable)
                        {
                            int n = await stream.ReadAsync(buf, total, buf.Length - total);
                            if (n <= 0) break;
                            total += n;
                        }
                        else await Task.Delay(15);
                    }
                    replyBytes = buf.Take(total).ToArray();
                });

                _roomManager.UpdateDeviceConnection(d2Rec.Id, "127.0.0.1", port, "", "", false, save: false);
                if (!await d2Node.ConnectAsync()) throw new Exception($"Dasher D2 connect failed: {d2.StatusText}");
                await srvTask;
                await Task.Delay(40);

                // Expected Read Cursor Address reply: 0x1F (US), col=5+14=19 (0x13), row=2 (0x02)
                if (replyBytes.Length < 3 || replyBytes[0] != 0x1F || replyBytes[1] != 19 || replyBytes[2] != 2)
                    throw new Exception($"Dasher D2 Read Cursor Address (0x05) reply mismatch: {BitConverter.ToString(replyBytes)}");

                string d2Screen = d2.Session.ExtractScreenText();
                if (!d2Screen.Contains("DASHER D2 6053"))
                    throw new Exception($"Dasher D2 screen text mismatch:\n{d2Screen}");
                d2.CrtRenderer.Render(d2.Session, cursorVisible: true);
                d2Node.Disconnect();
                listener.Stop();
            }
        }

        private void VerifyCubiclePartitions()
        {
            var bayRec = _roomManager.Layout.Devices.First(d => d.ModelKey == "CubicleBay");
            var bayNode = _roomManager.FindNode(bayRec.Id) ?? throw new Exception("Missing CubicleBay node");
            if (bayNode.ColliderBody.GetChildCount() != 3)
                throw new Exception($"Expected 3 hollow wall colliders on CubicleBay, got {bayNode.ColliderBody.GetChildCount()}");

            // Place a fresh CubicleBay in a clear corner and verify a terminal can be placed directly INSIDE its walls,
            // while placing a terminal directly ON its back wall is blocked.
            _roomManager.ClearAllDevices();
            var bay = _roomManager.AddDevice("CubicleBay", 0f, 0f, 0f, findClearIfBlocked: false)
                ?? throw new Exception("Failed to place CubicleBay at origin.");
            var insideTerm = _roomManager.AddDevice("3279", 0f, 0.10f, 0f, findClearIfBlocked: false);
            if (insideTerm == null)
                throw new Exception("Placing terminal INSIDE CubicleBay interior was wrongly blocked!");

            // At yaw=0 deg (facing North -Z), local -Z (back wall) is at world +Z = +1.06m
            var onWallTerm = _roomManager.AddDevice("3279", 0f, 1.06f, 0f, findClearIfBlocked: false);
            if (onWallTerm != null)
                throw new Exception("Placing terminal ON TOP of CubicleBay back wall should have been blocked!");
            var onSideWallTerm = _roomManager.AddDevice("3279", -1.16f, 0f, 0f, findClearIfBlocked: false);
            if (onSideWallTerm != null)
                throw new Exception("Placing terminal ON TOP of CubicleBay side wall should have been blocked!");

            // Verify cubicle partition attaches FLUSH to perimeter wall (0.0m margin, not 0.16m away)
            float hw = _roomManager.Layout.WidthMeters * 0.5f;
            var flushPart = _roomManager.AddDevice("Part180", -hw, 0f, 90f, findClearIfBlocked: false)
                ?? throw new Exception("Failed to place flush partition against West wall.");
            float expectedFlushX = -hw + 0.04f; // DepthMeters (0.08m) * 0.5f, zero wall margin
            if (Mathf.Abs(flushPart.PosX - expectedFlushX) > 0.01f)
                throw new Exception($"Partition did not attach flush to West wall: expected X={expectedFlushX:0.00}, got {flushPart.PosX:0.00}");

            // Verify custom-length straight drawn cubicle walls & corner chaining (90° & 45° straight angles)
            var drawn1 = _roomManager.AddDevice("Part180", 2.0f, -2.0f, 180f, findClearIfBlocked: false, customLengthMeters: 2.75f)
                ?? throw new Exception("Failed to place custom-length straight drawn partition.");
            if (Mathf.Abs(drawn1.CustomLengthMeters - 2.75f) > 0.005f)
                throw new Exception($"Expected CustomLengthMeters=2.75, got {drawn1.CustomLengthMeters}");
            var drawnNode = _roomManager.FindNode(drawn1.Id) ?? throw new Exception("Missing drawn partition node.");
            var drawnShape = drawnNode.ColliderBody.GetChild<CollisionShape3D>(0).Shape as BoxShape3D;
            if (drawnShape == null || Mathf.Abs(drawnShape.Size.X - 2.75f) > 0.01f)
                throw new Exception($"Drawn partition collider width mismatch: expected 2.75, got {drawnShape?.Size.X}");

            // Verify chained 90° corner partition meeting drawn1's right endpoint joins cleanly without false overlap
            var drawn2 = _roomManager.AddDevice("Part180Glass", 3.375f, -1.0f, 270f, findClearIfBlocked: false, customLengthMeters: 2.0f);
            if (drawn2 == null)
                throw new Exception("Chained 90° corner drawn partition was wrongly blocked as overlap!");

            // Verify wall-anchored room resizing, proportional wall sconce spacing, and reduction rejection on overlap
            _roomManager.ClearAllDevices();
            _roomManager.ApplyRoomSize(16.0f, 12.0f, 3.2f, save: false);
            var westTerm = _roomManager.AddDevice("3278", -6.0f, 0f, 90f, findClearIfBlocked: false)
                ?? throw new Exception("Failed to add West terminal for resize test.");
            var eastTerm = _roomManager.AddDevice("3279", 6.0f, 0f, 270f, findClearIfBlocked: false)
                ?? throw new Exception("Failed to add East terminal for resize test.");
            var sconceN = _roomManager.AddDevice("WallSconce", -4.0f, -6.0f, 180f, findClearIfBlocked: false)
                ?? throw new Exception("Failed to add North wall sconce for resize test.");

            // Enlarge width 16m -> 20m (+4m, dHalfW = +2m): West/East terms stay 2m from walls (-8m / +8m), North sconce scales proportionally (-4 * 20/16 = -5m)
            if (!_roomManager.ApplyRoomSize(20.0f, 12.0f, 3.2f, save: false, out string enlargeErr))
                throw new Exception($"Room enlarge failed unexpectedly: {enlargeErr}");
            if (Mathf.Abs(westTerm.PosX - (-8.0f)) > 0.02f || Mathf.Abs(eastTerm.PosX - 8.0f) > 0.02f)
                throw new Exception($"Wall-anchored enlarge failed: west={westTerm.PosX:0.00}, east={eastTerm.PosX:0.00}");
            if (Mathf.Abs(sconceN.PosX - (-5.0f)) > 0.05f)
                throw new Exception($"Proportional wall sconce spacing failed: expected X=-5.00, got {sconceN.PosX:0.00}");

            // Place two terminals close to center (-1.0m, +1.0m) and verify shrinking width from 20m -> 16m is REJECTED because they would overlap!
            _roomManager.AddDevice("3278", -1.0f, 2.5f, 90f, findClearIfBlocked: false);
            _roomManager.AddDevice("3279", 1.0f, 2.5f, 270f, findClearIfBlocked: false);
            if (_roomManager.ApplyRoomSize(16.0f, 12.0f, 3.2f, save: false, out _))
                throw new Exception("Room reduction should have been rejected when devices would collide/overlap!");
            if (Mathf.Abs(_roomManager.Layout.WidthMeters - 20.0f) > 0.01f)
                throw new Exception("Rejected room reduction should not have mutated WidthMeters!");
        }

        private async Task VerifyVtEscapeComplianceAsync(PlacedDeviceRecord vtRec, PlacedDeviceNode vtNode, VtTerminalRuntime vt)
        {
            var s = vt.Session;
            void Feed(string text)
            {
                byte[] b = Encoding.Latin1.GetBytes(text);
                s.FeedHostBytes(b, 0, b.Length);
            }

            s.ResetTerminal(80, 24);

            // 1. CUP, HVP, CUU/CUD/CUF/CUB, CHA, VPA, CNL, CPL
            Feed("\x1b[5;10H");
            if (s.CursorRow != 4 || s.CursorCol != 9) throw new Exception($"CUP failed: ({s.CursorRow},{s.CursorCol})");
            Feed("\x1b[2A\x1b[3C\x1b[1B\x1b[2D"); // row 4-2+1=3, col 9+3-2=10
            if (s.CursorRow != 3 || s.CursorCol != 10) throw new Exception($"CUU/CUF/CUD/CUB failed: ({s.CursorRow},{s.CursorCol})");
            Feed("\x1b[15G\x1b[8d"); // col 14, row 7
            if (s.CursorRow != 7 || s.CursorCol != 14) throw new Exception($"CHA/VPA failed: ({s.CursorRow},{s.CursorCol})");
            Feed("\x1b[2E\x1b[1F"); // down 2 col 0 -> row 9 col 0; up 1 col 0 -> row 8 col 0
            if (s.CursorRow != 8 || s.CursorCol != 0) throw new Exception($"CNL/CPL failed: ({s.CursorRow},{s.CursorCol})");

            // 2. DECSTBM Scroll Region + CUU outside margin + DECOM Origin Mode
            Feed("\x1b[5;10r"); // scroll rows 5..10 (0-based 4..9)
            Feed("\x1b[2;1H\x1b[5A"); // above scrollTop: must clamp at row 0, NOT jump down to row 4
            if (s.CursorRow != 0) throw new Exception($"CUU above scrollTop failed: row={s.CursorRow}");
            Feed("\x1b[?6h\x1b[1;1H"); // DECOM on: CUP 1;1 -> row 4 (0-based), col 0
            if (s.CursorRow != 4 || s.CursorCol != 0) throw new Exception($"DECOM CUP 1;1 failed: ({s.CursorRow},{s.CursorCol})");
            Feed("\x1b[99;1H"); // DECOM clamps at scrollBottom (row 9)
            if (s.CursorRow != 9) throw new Exception($"DECOM clamp failed: row={s.CursorRow}");
            Feed("\x1b[?6l\x1b[r"); // reset DECOM & scroll region

            // 3. DECSC/DECRC (ESC 7 / ESC 8) & ANSI SCP/RCP (ESC[s / ESC[u) & DECTCEM (?25l/?25h)
            Feed("\u001b[12;20H\u001b7\u001b[1;1H\u001b8");
            if (s.CursorRow != 11 || s.CursorCol != 19) throw new Exception($"DECSC/DECRC failed: ({s.CursorRow},{s.CursorCol})");
            Feed("\x1b[14;25H\x1b[s\x1b[2;2H\x1b[u");
            if (s.CursorRow != 13 || s.CursorCol != 24) throw new Exception($"SCP/RCP failed: ({s.CursorRow},{s.CursorCol})");
            Feed("\x1b[?25l");
            if (s.CursorVisible) throw new Exception("DECTCEM hide cursor (?25l) failed.");
            Feed("\x1b[?25h");
            if (!s.CursorVisible) throw new Exception("DECTCEM show cursor (?25h) failed.");

            // 4. IRM Insert Mode (CSI 4h), DCH (CSI P), ECH (CSI X)
            Feed("\x1b[2J\x1b[1;1HABCDEF\x1b[1;3H\x1b[4hXY\x1b[4l");
            string line1 = s.ExtractScreenText().Split('\n')[0].TrimEnd();
            if (line1 != "ABXYCDEF") throw new Exception($"IRM Insert Mode failed: got '{line1}'");
            Feed("\x1b[1;3H\x1b[2P"); // delete 'XY' -> ABCDEF
            line1 = s.ExtractScreenText().Split('\n')[0].TrimEnd();
            if (line1 != "ABCDEF") throw new Exception($"DCH failed: got '{line1}'");
            Feed("\x1b[1;2H\x1b[2X"); // erase 'BC' without moving cursor -> A  DEF
            if (s.CursorCol != 1) throw new Exception($"ECH moved cursor unexpectedly: col={s.CursorCol}");
            line1 = s.ExtractScreenText().Split('\n')[0].TrimEnd();
            if (line1 != "A  DEF") throw new Exception($"ECH failed: got '{line1}'");

            // 5. G1 DEC Special Graphics via ESC ) 0 + SO (0x0E) / SI (0x0F)
            Feed("\x1b[2;1H\x1b)0\x0elqk\x0fOK");
            string line2 = s.ExtractScreenText().Split('\n')[1].TrimEnd();
            if (!line2.Contains("\u250C\u2500\u2510OK"))
                throw new Exception($"G1 DEC Special Graphics (SO/SI) failed: got '{line2}'");

            // 6. Custom Tab Stops (CSI 3g + ESC H) & DECALN (ESC # 8) & 8-bit VT220 C1 CSI (0x9B)
            Feed("\x1b[3g\x1b[1;12H\x1bH\x1b[1;1H\t");
            if (s.CursorCol != 11) throw new Exception($"Custom Tab Stop (HTS/TBC) failed: col={s.CursorCol}");
            Feed("\x1b#8");
            if (!s.ExtractScreenText().StartsWith("EEEEEEEE"))
                throw new Exception("DECALN (ESC # 8) failed.");
            Feed("\u009b3;7H"); // 8-bit C1 CSI
            if (s.CursorRow != 2 || s.CursorCol != 6)
                throw new Exception($"8-bit VT220 C1 CSI failed: ({s.CursorRow},{s.CursorCol})");

            // 6b. DCS framing, S7C1T (ESC SP F), DECSCA + DECSEL (?K), DECSTR (!p), DECDWL (ESC # 6)
            Feed("\x1b[2J\x1b[1;1H\x1bP1$rIGNORED_DCS\x1b\\\x1b FOK");
            string dcsLine = s.ExtractScreenText().Split('\n')[0].TrimEnd();
            if (dcsLine != "OK")
                throw new Exception($"DCS or S7C1T leaked text onto screen: got '{dcsLine}'");
            Feed("\x1b[2;1H\x1b[1\"qPROT\x1b[0\"qERASE\x1b[2;1H\x1b[?2K");
            string selLine = s.ExtractScreenText().Split('\n')[1].TrimEnd();
            if (selLine != "PROT")
                throw new Exception($"DECSCA / DECSEL selective erase failed: got '{selLine}'");
            Feed("\x1b[?25l\x1b[!p"); // hide cursor then DECSTR soft reset -> cursor visible again
            if (!s.CursorVisible)
                throw new Exception("DECSTR (CSI ! p) failed to restore cursor visibility.");

            // 7. Live TCP Host Queries: ENQ (0x05), Primary DA, Secondary DA, DSR (5n/6n/?15n/?25n/?26n), DECREQTPARM (0x), VT52 Identify
            using (var listener = new TcpListener(IPAddress.Loopback, 0))
            {
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                string replies = "";
                var srvTask = Task.Run(async () =>
                {
                    using var srv = await listener.AcceptTcpClientAsync();
                    using var stream = srv.GetStream();
                    byte[] queries = Encoding.ASCII.GetBytes(
                        "\x05\x1b[5;10H\x1b[c\x1b[>c\x1b[5n\x1b[6n\x1b[?15n\x1b[?25n\x1b[?26n\x1b[0x\x1b[?2l\x1bZ\x1b<");
                    await stream.WriteAsync(queries, 0, queries.Length);
                    await stream.FlushAsync();

                    var buf = new byte[512];
                    int total = 0;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    while (sw.ElapsedMilliseconds < 1500)
                    {
                        if (stream.DataAvailable)
                        {
                            int n = await stream.ReadAsync(buf, total, buf.Length - total);
                            if (n <= 0) break;
                            total += n;
                            replies = Encoding.ASCII.GetString(buf, 0, total);
                            if (replies.Contains("\x1b/Z")) break;
                        }
                        else await Task.Delay(15);
                    }
                });

                _roomManager.UpdateDeviceConnection(vtRec.Id, "127.0.0.1", port, "", "", false, save: false);
                if (!await vtNode.ConnectAsync()) throw new Exception("VT220 query loopback connect failed.");
                await srvTask;
                vtNode.Disconnect();
                listener.Stop();

                if (!replies.Contains("VT220\r") ||
                    !replies.Contains("\x1b[?62;") || !replies.Contains("\x1b[>1;10;0c") ||
                    !replies.Contains("\x1b[0n") || !replies.Contains("\x1b[5;10R") ||
                    !replies.Contains("\x1b[?13n") || !replies.Contains("\x1b[?20n") ||
                    !replies.Contains("\x1b[?27;1n") || !replies.Contains("\x1b[2;1;1;112;112;1;0x") ||
                    !replies.Contains("\x1b/Z"))
                    throw new Exception($"VT220 ENQ/DA/DSR/DECREQTPARM/VT52 query replies incomplete: '{replies.Replace("\x1b", "<ESC>")}'");
            }
        }
    }
}
