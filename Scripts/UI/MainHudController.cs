using BullPen.Core;
using BullPen.Devices;
using BullPen.Player;
using BullPen.Room;
using Godot;

namespace BullPen.UI
{
    public partial class MainHudController : CanvasLayer
    {
        private RoomManager _roomManager;
        private DynamicRoomArchitecture _arch;
        private RoomPlayerController _player;
        private GraphicsSettingsManager _gfxMgr;

        private Control _rootUi;
        private Label _roomInfoLabel;
        private Button _audioToggleBtn;
        private Button _cameraBtn;
        private Label _fpsLabel;
        private AudioStreamPlayer _introAudioPlayer;
        private AudioStreamMP3 _introAudioStream;
        private System.Collections.Generic.List<MainframeAudioSynth.RoomAudioTrackInfo> _introPlaylist =
            new System.Collections.Generic.List<MainframeAudioSynth.RoomAudioTrackInfo>();
        private int _introTrackIndex;
        private int _introPlayGeneration;
        private bool _introManualStop;
        private string _introTrackName = "";

        // Overhead PA intercom announcement scheduler & ambient room hum
        private AudioStreamPlayer _paAudioPlayer;
        private AudioStreamPlayer _ambientAudioPlayer;
        private readonly System.Collections.Generic.List<string> _paNormalClips = new System.Collections.Generic.List<string>();
        private readonly System.Collections.Generic.List<string> _paGagClips = new System.Collections.Generic.List<string>();
        private readonly System.Random _paRng = new System.Random();
        private string _lastPaClip = "";
        private double _nextPaTimer = 55.0;
        private Control _crosshair;
        private PanelContainer _hoverBanner;
        private Label _hoverBannerLabel;

        private RoomSetupDialog _setupDialog;
        private TerminalSessionModal _terminalModal;
        private VtTerminalModal _vtModal;
        private HardcopyTerminalModal _hardcopyModal;
        private Terminal3DFocusOverlay _terminal3DOverlay;
        private PrinterSessionModal _printerModal;
        private Keypunch029Modal _keypunchModal;
        private CardReader3505Modal _cardReaderModal;
        private NjeRjeStationModal _njeRjeModal;
        private BookshelfDocumentsModal _bookshelfModal;
        private PanelContainer _exitConfirmDialog;
        private PanelContainer _topBar;
        private double _fpsAccum;
        private string _lastBannerText = "";
        private bool _lastBannerHighlight;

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

            Layer = 10;
            BuildUi();

            _roomManager.LayoutChanged += () =>
            {
                _roomManager.SyncLightingFixturesAndSwitches();
                UpdateHeaderSummary();
            };
            ProfileManager.ActiveProfileChanged += _ => UpdateHeaderSummary();
            _player.CameraModeChanged += UpdateCameraButton;
            _player.DeviceInteractRequested += HandleDeviceInteractRequested;
            _player.WallSwitchInteractRequested += HandleWallSwitchInteractRequested;
            _player.Terminal3DFocusRequested += HandleTerminal3DFocusRequested;
            _gfxMgr.SettingsApplied += s =>
            {
                if (_fpsLabel != null) _fpsLabel.Visible = s.ShowFpsCounter;
                SyncIntroAudioVolume();
                SyncPaAudioVolume();
                SyncAmbientHumAudio();
            };

            UpdateHeaderSummary();
            UpdateCameraButton(_player.IsFlyMode);
            _fpsLabel.Visible = _gfxMgr.Current.ShowFpsCounter;

            SetupRoomIntroAudio();
            SetupPaAnnouncements();
            SetupAmbientRoomHum();

            // Start directly inside the 3D computer room; user can open Room Setup (M / Menu) anytime to modify.
        }

        private void BuildUi()
        {
            _rootUi = new Control
            {
                Name = "UiRoot",
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _rootUi.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _rootUi.Theme = UiThemeFactory.CreateBullPenTheme();
            AddChild(_rootUi);

            // Top Compact HUD Bar
            _topBar = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
            var topBar = _topBar;
            topBar.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeCompactHudPanel(0.58f, 0.28f));
            topBar.SetAnchorsPreset(Control.LayoutPreset.TopWide);
            topBar.OffsetLeft = 8;
            topBar.OffsetRight = -8;
            topBar.OffsetTop = 4;
            topBar.OffsetBottom = 26;
            _rootUi.AddChild(topBar);

            var barRow = new HBoxContainer();
            barRow.AddThemeConstantOverride("separation", 6);
            topBar.AddChild(barRow);

            var titleLbl = new Label { Text = "BULLPEN", VerticalAlignment = VerticalAlignment.Center };
            UiThemeFactory.ApplyCompactHudLabelStyle(titleLbl, 11, new Color(0.58f, 0.80f, 0.94f, 0.80f));
            barRow.AddChild(titleLbl);

            _roomInfoLabel = new Label
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true
            };
            UiThemeFactory.ApplyCompactHudLabelStyle(_roomInfoLabel, 10, new Color(0.76f, 0.82f, 0.88f, 0.72f));
            barRow.AddChild(_roomInfoLabel);

            _fpsLabel = new Label
            {
                Text = "60 FPS",
                CustomMinimumSize = new Vector2(46, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            UiThemeFactory.ApplyCompactHudLabelStyle(_fpsLabel, 10, new Color(0.58f, 0.86f, 0.66f, 0.72f));
            barRow.AddChild(_fpsLabel);

            var mapBtn = new Button { Text = "Room & Placement (M)", CustomMinimumSize = new Vector2(122, 18) };
            UiThemeFactory.ApplyCompactHudButtonStyle(mapBtn, accent: true);
            mapBtn.Pressed += () => ToggleSetupTab(0);
            barRow.AddChild(mapBtn);

            var connBtn = new Button { Text = "Connections (F9)", CustomMinimumSize = new Vector2(98, 18) };
            UiThemeFactory.ApplyCompactHudButtonStyle(connBtn);
            connBtn.Pressed += () => ToggleSetupTab(1);
            barRow.AddChild(connBtn);

            var gfxBtn = new Button { Text = "Graphics (F10)", CustomMinimumSize = new Vector2(84, 18) };
            UiThemeFactory.ApplyCompactHudButtonStyle(gfxBtn);
            gfxBtn.Pressed += () => ToggleSetupTab(2);
            barRow.AddChild(gfxBtn);

            _audioToggleBtn = new Button { Text = "Play Audio (F8)", CustomMinimumSize = new Vector2(96, 18) };
            UiThemeFactory.ApplyCompactHudButtonStyle(_audioToggleBtn);
            _audioToggleBtn.Pressed += ToggleRoomAudio;
            barRow.AddChild(_audioToggleBtn);

            _cameraBtn = new Button { Text = "Camera: Walk (Tab)", CustomMinimumSize = new Vector2(106, 18) };
            UiThemeFactory.ApplyCompactHudButtonStyle(_cameraBtn);
            _cameraBtn.Pressed += () => _player.ToggleFlyMode();
            barRow.AddChild(_cameraBtn);

            var exitHudBtn = new Button { Text = "Exit (F12)", CustomMinimumSize = new Vector2(68, 18) };
            UiThemeFactory.ApplyCompactHudButtonStyle(exitHudBtn, danger: true);
            exitHudBtn.Pressed += RequestExit;
            barRow.AddChild(exitHudBtn);

            // Center Crosshair
            _crosshair = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            _crosshair.SetAnchorsPreset(Control.LayoutPreset.Center);
            _rootUi.AddChild(_crosshair);

            var hBar = new ColorRect { Color = new Color(1, 1, 1, 0.65f), Position = new Vector2(-7, -1), Size = new Vector2(14, 2), MouseFilter = Control.MouseFilterEnum.Ignore };
            var vBar = new ColorRect { Color = new Color(1, 1, 1, 0.65f), Position = new Vector2(-1, -7), Size = new Vector2(2, 14), MouseFilter = Control.MouseFilterEnum.Ignore };
            _crosshair.AddChild(hBar);
            _crosshair.AddChild(vBar);

            // Bottom Hover / Controls Prompt Banner
            _hoverBanner = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            _hoverBanner.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeCompactHudPanel(0.52f, 0.24f));
            _hoverBanner.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
            _hoverBanner.AnchorLeft = 0.12f;
            _hoverBanner.AnchorRight = 0.88f;
            _hoverBanner.OffsetTop = -24;
            _hoverBanner.OffsetBottom = -4;
            _rootUi.AddChild(_hoverBanner);

            _hoverBannerLabel = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true,
                Text = "Click 3D view to look around • Aim at any Terminal/Printer and press E to open • M = Room Setup • F9 = Connections • F10 = Graphics"
            };
            UiThemeFactory.ApplyCompactHudLabelStyle(_hoverBannerLabel, 10, new Color(0.76f, 0.82f, 0.89f, 0.72f));
            _hoverBanner.AddChild(_hoverBannerLabel);

            // Unified Room Setup / Connections / Graphics Dialog
            _setupDialog = new RoomSetupDialog { Visible = false };
            _setupDialog.Initialize(_roomManager, _arch, _player, _gfxMgr);
            _setupDialog.CloseRequested += CloseAllModals;
            _setupDialog.ExitRequested += RequestExit;
            _setupDialog.TestPaRequested += PlayTestPaAnnouncement;
            _setupDialog.OpenDeviceRequested += OpenDeviceModal;
            _rootUi.AddChild(_setupDialog);

            // Interactive Terminal & Printer Modals
            _terminalModal = new TerminalSessionModal { Visible = false };
            _terminalModal.Initialize(_roomManager);
            _terminalModal.CloseRequested += CloseAllModals;
            _terminalModal.Focus3DRequested += OpenTerminal3DFocus;
            _rootUi.AddChild(_terminalModal);

            _vtModal = new VtTerminalModal { Visible = false };
            _vtModal.Initialize(_roomManager);
            _vtModal.CloseRequested += CloseAllModals;
            _vtModal.Focus3DRequested += OpenTerminal3DFocus;
            _rootUi.AddChild(_vtModal);

            _hardcopyModal = new HardcopyTerminalModal { Visible = false };
            _hardcopyModal.Initialize(_roomManager);
            _hardcopyModal.CloseRequested += CloseAllModals;
            _rootUi.AddChild(_hardcopyModal);

            _terminal3DOverlay = new Terminal3DFocusOverlay { Visible = false };
            _terminal3DOverlay.Initialize(_roomManager, _player);
            _terminal3DOverlay.ExitRequested += CloseAllModals;
            _terminal3DOverlay.SwitchTo2DModalRequested += OpenDeviceModal;
            _rootUi.AddChild(_terminal3DOverlay);

            _printerModal = new PrinterSessionModal { Visible = false };
            _printerModal.Initialize(_roomManager);
            _printerModal.CloseRequested += CloseAllModals;
            _rootUi.AddChild(_printerModal);

            _keypunchModal = new Keypunch029Modal { Visible = false };
            _keypunchModal.Initialize();
            _keypunchModal.CloseRequested += CloseAllModals;
            _rootUi.AddChild(_keypunchModal);

            _cardReaderModal = new CardReader3505Modal { Visible = false };
            _cardReaderModal.Initialize(_roomManager);
            _cardReaderModal.CloseRequested += CloseAllModals;
            _rootUi.AddChild(_cardReaderModal);

            _njeRjeModal = new NjeRjeStationModal { Visible = false };
            _njeRjeModal.Initialize(_roomManager);
            _njeRjeModal.CloseRequested += CloseAllModals;
            _rootUi.AddChild(_njeRjeModal);

            _bookshelfModal = new BookshelfDocumentsModal { Name = "BookshelfDocumentsModal" };
            _bookshelfModal.Initialize();
            _bookshelfModal.CloseRequested += CloseAllModals;
            _rootUi.AddChild(_bookshelfModal);

            // Exit Confirmation Modal
            BuildExitConfirmDialog();
        }

        private void BuildExitConfirmDialog()
        {
            _exitConfirmDialog = new PanelContainer { Visible = false };
            _exitConfirmDialog.SetAnchorsPreset(Control.LayoutPreset.Center);
            _exitConfirmDialog.OffsetLeft = -190;
            _exitConfirmDialog.OffsetRight = 190;
            _exitConfirmDialog.OffsetTop = -78;
            _exitConfirmDialog.OffsetBottom = 78;
            _rootUi.AddChild(_exitConfirmDialog);

            var vbox = new VBoxContainer();
            vbox.AddThemeConstantOverride("separation", 12);
            _exitConfirmDialog.AddChild(vbox);

            var title = new Label
            {
                Text = "Exit BullPen?",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            title.AddThemeFontSizeOverride("font_size", 18);
            title.AddThemeColorOverride("font_color", new Color(0.95f, 0.85f, 0.82f));
            vbox.AddChild(title);

            var body = new Label
            {
                Text = "Any active terminal or printer sessions will be closed.",
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            body.AddThemeFontSizeOverride("font_size", 13);
            body.AddThemeColorOverride("font_color", new Color(0.78f, 0.84f, 0.90f));
            vbox.AddChild(body);

            var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            btnRow.AddThemeConstantOverride("separation", 12);
            vbox.AddChild(btnRow);

            var cancelBtn = new Button { Text = "Cancel (Esc / B)", CustomMinimumSize = new Vector2(142, 32) };
            cancelBtn.Pressed += CancelExit;
            btnRow.AddChild(cancelBtn);

            var quitBtn = new Button { Text = "Exit Program (Enter / A)", CustomMinimumSize = new Vector2(178, 32) };
            quitBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.54f, 0.16f, 0.18f), new Color(0.88f, 0.36f, 0.38f)));
            quitBtn.AddThemeStyleboxOverride("hover", UiThemeFactory.MakeAccentButton(new Color(0.68f, 0.20f, 0.22f), new Color(0.98f, 0.48f, 0.48f)));
            quitBtn.Pressed += ConfirmExit;
            btnRow.AddChild(quitBtn);
        }

        private void SetupRoomIntroAudio()
        {
            _introAudioPlayer = new AudioStreamPlayer { Name = "RoomIntroAudioPlayer" };
            _introAudioPlayer.Finished += OnIntroTrackFinished;
            AddChild(_introAudioPlayer);

            if (MainBootstrap.IsSelfTestMode)
            {
                UpdateAudioButton();
                return;
            }

            // Discover playlist & load first MP3 asynchronously on a background thread so startup & GUI never stall
            int gen = ++_introPlayGeneration;
            System.Threading.Tasks.Task.Run(() =>
            {
                var tracks = MainframeAudioSynth.DiscoverRoomIntroMp3Tracks();
                AudioStreamMP3 firstStream = tracks.Count > 0 ? MainframeAudioSynth.LoadRoomIntroMp3Track(tracks[0]) : null;
                return (tracks, firstStream);
            }).ContinueWith(t =>
            {
                if (t.IsFaulted || t.IsCanceled) return;
                var (tracks, firstStream) = t.Result;
                Callable.From(() =>
                {
                    if (!GodotObject.IsInstanceValid(this) || !GodotObject.IsInstanceValid(_introAudioPlayer)) return;
                    if (gen != _introPlayGeneration) return;
                    _introPlaylist = tracks ?? new System.Collections.Generic.List<MainframeAudioSynth.RoomAudioTrackInfo>();
                    _introTrackIndex = 0;
                    _introManualStop = false;
                    _introAudioStream = firstStream;
                    _introTrackName = _introPlaylist.Count > 0 ? _introPlaylist[0].TrackName : "";
                    if (_introAudioStream != null)
                    {
                        _introAudioPlayer.Stream = _introAudioStream;
                        SyncIntroAudioVolume();
                        if (_gfxMgr.Current.AutoStartAudio && !_gfxMgr.Current.AudioMuted && !_introAudioPlayer.Playing)
                            _introAudioPlayer.Play();
                    }
                    UpdateAudioButton();
                }).CallDeferred();
            });
            UpdateAudioButton();
        }

        private void OnIntroTrackFinished()
        {
            if (_introManualStop || RoomAudioMix.Muted || _introPlaylist.Count <= 1)
            {
                _introTrackIndex = 0;
                UpdateAudioButton();
                return;
            }

            // Cycle through remaining MP3 tracks in Audio/ ONE time, then stop
            int nextIdx = _introTrackIndex + 1;
            if (nextIdx >= _introPlaylist.Count)
            {
                _introTrackIndex = 0;
                UpdateAudioButton();
                return;
            }

            PlayIntroTrackAsync(nextIdx);
        }

        private void PlayIntroTrackAsync(int index)
        {
            if (index < 0 || index >= _introPlaylist.Count)
            {
                UpdateAudioButton();
                return;
            }
            var track = _introPlaylist[index];
            _introTrackIndex = index;
            _introTrackName = track.TrackName;
            int gen = ++_introPlayGeneration;

            System.Threading.Tasks.Task.Run(() => MainframeAudioSynth.LoadRoomIntroMp3Track(track))
                .ContinueWith(t =>
                {
                    if (t.IsFaulted || t.IsCanceled) return;
                    var stream = t.Result;
                    Callable.From(() =>
                    {
                        if (!GodotObject.IsInstanceValid(this) || !GodotObject.IsInstanceValid(_introAudioPlayer)) return;
                        if (gen != _introPlayGeneration || _introManualStop) return;
                        if (stream == null)
                        {
                            // Skip unreadable file and try next in playlist once
                            OnIntroTrackFinished();
                            return;
                        }
                        stream.Loop = false;
                        _introAudioStream = stream;
                        _introAudioPlayer.Stream = stream;
                        float gain = RoomAudioMix.EffectiveUiGain;
                        if (gain <= 0.001f)
                        {
                            UpdateAudioButton();
                            return;
                        }
                        _introAudioPlayer.VolumeDb = MainframeAudioSynth.LinearToDbSafe(0.55f * gain);
                        _introAudioPlayer.Play();
                        UpdateAudioButton();
                    }).CallDeferred();
                });
            UpdateAudioButton();
        }

        private void SyncIntroAudioVolume()
        {
            if (_introAudioPlayer == null || !GodotObject.IsInstanceValid(_introAudioPlayer)) return;
            float gain = RoomAudioMix.EffectiveUiGain;
            if (gain <= 0.001f)
            {
                if (_introAudioPlayer.Playing)
                {
                    _introManualStop = true;
                    _introAudioPlayer.Stop();
                }
                _introAudioPlayer.VolumeDb = -80f;
            }
            else
            {
                _introAudioPlayer.VolumeDb = MainframeAudioSynth.LinearToDbSafe(0.55f * gain);
            }
            UpdateAudioButton();
        }

        public void ToggleRoomAudio()
        {
            if (_introAudioPlayer == null || !GodotObject.IsInstanceValid(_introAudioPlayer)) return;
            if (_introAudioPlayer.Playing)
            {
                _introManualStop = true;
                _introPlayGeneration++;
                _introAudioPlayer.Stop();
                UpdateAudioButton();
                return;
            }

            if (RoomAudioMix.EffectiveUiGain <= 0.001f) return;

            // Re-scan Audio/ folder in case user added or changed MP3 files, then play through playlist once
            _introManualStop = false;
            int gen = ++_introPlayGeneration;
            System.Threading.Tasks.Task.Run(() => MainframeAudioSynth.DiscoverRoomIntroMp3Tracks())
                .ContinueWith(t =>
                {
                    if (t.IsFaulted || t.IsCanceled) return;
                    var tracks = t.Result;
                    Callable.From(() =>
                    {
                        if (!GodotObject.IsInstanceValid(this) || !GodotObject.IsInstanceValid(_introAudioPlayer)) return;
                        if (gen != _introPlayGeneration || _introManualStop) return;
                        _introPlaylist = tracks ?? new System.Collections.Generic.List<MainframeAudioSynth.RoomAudioTrackInfo>();
                        if (_introPlaylist.Count == 0)
                        {
                            _introAudioStream = null;
                            _introTrackName = "";
                            UpdateAudioButton();
                            return;
                        }
                        PlayIntroTrackAsync(0);
                    }).CallDeferred();
                });
        }

        private void UpdateAudioButton()
        {
            if (_audioToggleBtn == null || !GodotObject.IsInstanceValid(_audioToggleBtn)) return;
            bool hasTrack = _introPlaylist.Count > 0 || _introAudioStream != null;
            bool playing = _introAudioPlayer != null && GodotObject.IsInstanceValid(_introAudioPlayer) && _introAudioPlayer.Playing;
            _audioToggleBtn.Disabled = !hasTrack;
            _audioToggleBtn.Text = playing ? "Stop Audio (F8)" : "Play Audio (F8)";
            string countTag = _introPlaylist.Count > 1 ? $" ({_introTrackIndex + 1}/{_introPlaylist.Count})" : "";
            _audioToggleBtn.TooltipText = hasTrack
                ? (playing ? $"Playing{countTag}: {_introTrackName} — Click or press F8 to stop"
                           : (_introPlaylist.Count > 1 ? $"Play {_introPlaylist.Count} tracks in Audio folder once (F8)" : $"Play {_introTrackName} once (F8)"))
                : "No MP3 found in Audio folder";
        }

        private void SetupPaAnnouncements()
        {
            _paAudioPlayer = new AudioStreamPlayer { Name = "OverheadPaAudioPlayer" };
            AddChild(_paAudioPlayer);

            _paNormalClips.Clear();
            _paGagClips.Clear();
            foreach (string path in MainframeAudioSynth.DiscoverPaAnnouncementClips())
            {
                if (path.Contains("pa_gag_", System.StringComparison.OrdinalIgnoreCase))
                    _paGagClips.Add(path);
                else
                    _paNormalClips.Add(path);
            }
            _nextPaTimer = 45.0 + _paRng.NextDouble() * 30.0;
            SyncPaAudioVolume();
        }

        private void SyncPaAudioVolume()
        {
            if (_paAudioPlayer == null || !GodotObject.IsInstanceValid(_paAudioPlayer)) return;
            float gain = RoomAudioMix.EffectivePaGain;
            if (gain <= 0.001f)
            {
                if (_paAudioPlayer.Playing) _paAudioPlayer.Stop();
                _paAudioPlayer.VolumeDb = -80f;
            }
            else
            {
                _paAudioPlayer.VolumeDb = MainframeAudioSynth.LinearToDbSafe(0.58f * gain);
            }
        }

        public void PlayTestPaAnnouncement()
        {
            PlayRandomPaAnnouncement(ignoreTimer: true);
        }

        private void PlayRandomPaAnnouncement(bool ignoreTimer = false)
        {
            if (MainBootstrap.IsSelfTestMode || _paAudioPlayer == null || !GodotObject.IsInstanceValid(_paAudioPlayer)) return;
            float gain = RoomAudioMix.EffectivePaGain;
            if (gain <= 0.001f) return;
            if (!ignoreTimer && _introAudioPlayer != null && _introAudioPlayer.Playing) return;
            if (_paNormalClips.Count == 0 && _paGagClips.Count == 0) return;

            bool pickGag = _paGagClips.Count > 0 && (_paNormalClips.Count == 0 || _paRng.NextDouble() < 0.35);
            var pool = pickGag ? _paGagClips : _paNormalClips;
            string chosen = pool[_paRng.Next(pool.Count)];
            if (pool.Count > 1 && string.Equals(chosen, _lastPaClip, System.StringComparison.OrdinalIgnoreCase))
                chosen = pool[(_paRng.Next(pool.Count - 1) + 1) % pool.Count];
            _lastPaClip = chosen;

            var stream = MainframeAudioSynth.LoadPaAnnouncementClip(chosen);
            if (stream == null) return;

            _paAudioPlayer.Stream = stream;
            _paAudioPlayer.VolumeDb = MainframeAudioSynth.LinearToDbSafe(0.58f * gain);
            _paAudioPlayer.Play();
        }

        private void SetupAmbientRoomHum()
        {
            _ambientAudioPlayer = new AudioStreamPlayer { Name = "AmbientRoomHumPlayer" };
            AddChild(_ambientAudioPlayer);
            if (!MainBootstrap.IsSelfTestMode)
            {
                _ambientAudioPlayer.Stream = MainframeAudioSynth.AmbientRoomHum;
                SyncAmbientHumAudio();
            }
        }

        private void SyncAmbientHumAudio()
        {
            if (MainBootstrap.IsSelfTestMode || _ambientAudioPlayer == null || !GodotObject.IsInstanceValid(_ambientAudioPlayer)) return;
            float gain = RoomAudioMix.EffectiveAmbientGain;
            if (gain <= 0.001f)
            {
                if (_ambientAudioPlayer.Playing) _ambientAudioPlayer.Stop();
            }
            else
            {
                if (_ambientAudioPlayer.Stream == null)
                    _ambientAudioPlayer.Stream = MainframeAudioSynth.AmbientRoomHum;
                _ambientAudioPlayer.VolumeDb = MainframeAudioSynth.LinearToDbSafe(0.20f * gain);
                if (!_ambientAudioPlayer.Playing)
                    _ambientAudioPlayer.Play();
            }
        }

        public void RequestExit()
        {
            if (_exitConfirmDialog == null) return;
            _exitConfirmDialog.Visible = true;
            _exitConfirmDialog.MoveToFront();
            SyncModalState();
        }

        private void CancelExit()
        {
            if (_exitConfirmDialog != null)
                _exitConfirmDialog.Visible = false;
            SyncModalState();
            if (!IsAnyModalOpen() && _player != null && !_player.IsFlyMode)
                _player.SetMouseCaptured(true);
        }

        private void ConfirmExit()
        {
            GetTree().Quit();
        }

        public override void _Process(double delta)
        {
            if (_fpsLabel != null && _fpsLabel.Visible)
            {
                _fpsAccum += delta;
                if (_fpsAccum >= 0.25)
                {
                    _fpsAccum = 0.0;
                    _fpsLabel.Text = $"{Engine.GetFramesPerSecond():0} FPS";
                }
            }

            // Periodic overhead PA intercom announcements (paused while room intro MP3 is playing or audio muted)
            if (!MainBootstrap.IsSelfTestMode &&
                RoomAudioMix.EffectivePaGain > 0.001f &&
                (_paNormalClips.Count > 0 || _paGagClips.Count > 0) &&
                (_introAudioPlayer == null || !_introAudioPlayer.Playing) &&
                (_paAudioPlayer == null || !_paAudioPlayer.Playing))
            {
                _nextPaTimer -= delta;
                if (_nextPaTimer <= 0.0)
                {
                    _nextPaTimer = 90.0 + _paRng.NextDouble() * 90.0;
                    PlayRandomPaAnnouncement();
                }
            }

            if (_player == null || _hoverBannerLabel == null) return;
            bool anyModal = IsAnyModalOpen();
            bool in3DFocus = _terminal3DOverlay != null && _terminal3DOverlay.Visible;
            if (_topBar != null && _topBar.Visible == in3DFocus) _topBar.Visible = !in3DFocus;
            bool showCrosshair = !anyModal && !_player.IsFlyMode;
            if (_crosshair.Visible != showCrosshair) _crosshair.Visible = showCrosshair;
            if (_hoverBanner.Visible == anyModal) _hoverBanner.Visible = !anyModal;

            if (!anyModal)
            {
                bool highlight = !string.IsNullOrEmpty(_player.HoveredDeviceSummary);
                string nextText;
                if (highlight)
                {
                    nextText = _player.HoveredDeviceSummary;
                }
                else if (GamepadHelper.IsConnected)
                {
                    var fam = GamepadHelper.GetFamily();
                    string aBtn = GamepadHelper.InteractLabel(fam);
                    string yBtn = GamepadHelper.FlyToggleLabel(fam);
                    string menuBtn = GamepadHelper.MenuLabel(fam);
                    nextText = _player.IsFlyMode
                        ? $"Fly Mode [Gamepad]: L-Stick Move • R-Stick Look • RB/RT Up • LB/LT Down • {menuBtn} = Layout Map • Option/Back = Exit"
                        : $"Walk Mode [Gamepad]: L-Stick Move (L3/RT Sprint) • R-Stick Look • {aBtn} = Open • {yBtn} = 3D View • {menuBtn} = Layout Map • Option/Back = Exit";
                }
                else
                {
                    nextText = _player.IsFlyMode
                        ? "Free Fly Mode: WASD + E/Q move • Hold Right-Mouse to look • Scroll wheel = speed • Tab = Walk • M = Room Setup • F12 = Exit"
                        : "Walk Mode: WASD + Shift • Aim + E/Click to use • Middle-Click / L+R / Esc releases cursor • M = Setup • F8 = Audio • F12 = Exit";
                }

                if (highlight != _lastBannerHighlight)
                {
                    _lastBannerHighlight = highlight;
                    _hoverBannerLabel.AddThemeColorOverride("font_color",
                        highlight ? new Color(0.88f, 0.94f, 1.0f, 0.90f) : new Color(0.76f, 0.82f, 0.89f, 0.72f));
                }
                if (nextText != _lastBannerText)
                {
                    _lastBannerText = nextText;
                    _hoverBannerLabel.Text = nextText;
                }
            }
        }

        public override void _Input(InputEvent @event)
        {
            if (@event is InputEventKey key && key.Pressed && !key.Echo)
            {
                // Terminal modals, 3D CRT Focus, Hardcopy TTY, and 029 Keypunch handle typing keys when open
                if ((_terminalModal != null && _terminalModal.Visible) ||
                    (_vtModal != null && _vtModal.Visible) ||
                    (_hardcopyModal != null && _hardcopyModal.Visible) ||
                    (_terminal3DOverlay != null && _terminal3DOverlay.Visible) ||
                    (_keypunchModal != null && _keypunchModal.Visible))
                    return;

                var focus = GetViewport().GuiGetFocusOwner();
                bool typing = focus is LineEdit || focus is TextEdit || focus is SpinBox ||
                              (focus != null && focus.GetParent() is SpinBox);
                if (typing && key.Keycode != Key.Escape) return;

                if (key.Keycode == Key.F12 || (key.Keycode == Key.Q && key.CtrlPressed && !typing))
                {
                    if (_exitConfirmDialog != null && _exitConfirmDialog.Visible)
                        CancelExit();
                    else
                        RequestExit();
                    GetViewport().SetInputAsHandled();
                }
                else if ((key.Keycode == Key.Enter || key.Keycode == Key.KpEnter) && _exitConfirmDialog != null && _exitConfirmDialog.Visible)
                {
                    ConfirmExit();
                    GetViewport().SetInputAsHandled();
                }
                else if (key.Keycode == Key.Escape && _exitConfirmDialog != null && _exitConfirmDialog.Visible)
                {
                    CancelExit();
                    GetViewport().SetInputAsHandled();
                }
                else if (key.Keycode == Key.M && !typing)
                {
                    ToggleSetupTab(0);
                    GetViewport().SetInputAsHandled();
                }
                else if (key.Keycode == Key.F8)
                {
                    ToggleRoomAudio();
                    GetViewport().SetInputAsHandled();
                }
                else if (key.Keycode == Key.F9)
                {
                    ToggleSetupTab(1);
                    GetViewport().SetInputAsHandled();
                }
                else if (key.Keycode == Key.F10)
                {
                    ToggleSetupTab(2);
                    GetViewport().SetInputAsHandled();
                }
                else if (key.Keycode == Key.Escape && IsAnyModalOpen())
                {
                    CloseAllModals();
                    GetViewport().SetInputAsHandled();
                }
            }
            else if (@event is InputEventJoypadButton jb && jb.Pressed)
            {
                if (_exitConfirmDialog != null && _exitConfirmDialog.Visible)
                {
                    if (jb.ButtonIndex == JoyButton.A)
                    {
                        ConfirmExit();
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                    if (jb.ButtonIndex == JoyButton.B || jb.ButtonIndex == JoyButton.Back)
                    {
                        CancelExit();
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                }

                if (jb.ButtonIndex == JoyButton.Start)
                {
                    ToggleSetupTab(0);
                    GetViewport().SetInputAsHandled();
                }
                else if (jb.ButtonIndex == JoyButton.Back)
                {
                    RequestExit();
                    GetViewport().SetInputAsHandled();
                }
                else if (jb.ButtonIndex == JoyButton.B && IsAnyModalOpen())
                {
                    CloseAllModals();
                    GetViewport().SetInputAsHandled();
                }
                else if (_setupDialog != null && _setupDialog.Visible &&
                         (jb.ButtonIndex == JoyButton.LeftShoulder || jb.ButtonIndex == JoyButton.RightShoulder))
                {
                    int nextTab = (_setupDialog.ActiveTabIndex + (jb.ButtonIndex == JoyButton.RightShoulder ? 1 : 2)) % 3;
                    _setupDialog.OpenTab(nextTab);
                    GetViewport().SetInputAsHandled();
                }
            }
        }

        public void ToggleSetupTab(int tabIdx)
        {
            if (_setupDialog.Visible && _setupDialog.ActiveTabIndex == tabIdx)
            {
                CloseAllModals();
                return;
            }
            OpenSetupTab(tabIdx);
        }

        public void OpenSetupTab(int tabIdx)
        {
            _player?.Exit3DTerminalFocus();
            _terminalModal.Visible = false;
            if (_vtModal != null) _vtModal.Visible = false;
            if (_hardcopyModal != null) _hardcopyModal.Visible = false;
            _terminal3DOverlay?.Close();
            _printerModal.Visible = false;
            if (_keypunchModal != null) _keypunchModal.Visible = false;
            if (_cardReaderModal != null) _cardReaderModal.Visible = false;
            if (_njeRjeModal != null) _njeRjeModal.Visible = false;
            if (_bookshelfModal != null) _bookshelfModal.Visible = false;
            _setupDialog.OpenTab(tabIdx);
            SyncModalState();
        }

        private void HandleWallSwitchInteractRequested(string switchId)
        {
            if (switchId == "room_lights")
                _arch?.ToggleRoomLights();
            else if (switchId == "disco_ball")
                _roomManager?.ToggleDiscoBalls();
        }

        private void HandleDeviceInteractRequested(string deviceId)
        {
            var node = _roomManager?.FindNode(deviceId);
            if (node != null)
                OpenDeviceModal(node);
        }

        private void HandleTerminal3DFocusRequested(string deviceId)
        {
            var node = _roomManager?.FindNode(deviceId);
            if (node != null && (node.Terminal != null || node.VtTerminal != null || node.NjeRje != null))
                OpenTerminal3DFocus(node);
        }

        public void OpenTerminal3DFocus(PlacedDeviceNode node)
        {
            if (node == null || (node.Terminal == null && node.VtTerminal == null && node.NjeRje == null)) return;
            _setupDialog.Visible = false;
            _terminalModal.Visible = false;
            if (_vtModal != null) _vtModal.Visible = false;
            if (_hardcopyModal != null) _hardcopyModal.Visible = false;
            if (_njeRjeModal != null) _njeRjeModal.Visible = false;
            _printerModal.Visible = false;

            Node3D screenTarget = (Node3D)(node.Terminal?.ScreenMesh ?? node.VtTerminal?.ScreenMesh ?? node.NjeRje?.ScreenMesh) ?? node;
            _player.Enter3DTerminalFocus(screenTarget);
            _terminal3DOverlay.OpenForDevice(node);
            SyncModalState();
        }

        public void OpenDeviceModal(PlacedDeviceNode node)
        {
            if (node == null || node.CatalogEntry.Category == DeviceCategory.Partition) return;
            if (node.CatalogEntry.ModelType == DeviceModelType.Bookshelf)
            {
                _player?.Exit3DTerminalFocus();
                _terminal3DOverlay?.Close();
                _setupDialog.Visible = false;
                _terminalModal.Visible = false;
                if (_vtModal != null) _vtModal.Visible = false;
                if (_hardcopyModal != null) _hardcopyModal.Visible = false;
                _printerModal.Visible = false;
                if (_keypunchModal != null) _keypunchModal.Visible = false;
                if (_cardReaderModal != null) _cardReaderModal.Visible = false;
                if (_njeRjeModal != null) _njeRjeModal.Visible = false;
                _bookshelfModal?.OpenLibrary();
                SyncModalState();
                return;
            }
            if (node.CatalogEntry.Category == DeviceCategory.OfficeProp) return;
            if (node.Lighting != null)
            {
                if (node.Lighting.IsDiscoBall)
                    _roomManager?.ToggleDiscoBalls();
                else
                    _roomManager?.ToggleWallSconces();
                return;
            }
            _player?.Exit3DTerminalFocus();
            _terminal3DOverlay?.Close();
            _setupDialog.Visible = false;
            _terminalModal.Visible = false;
            if (_vtModal != null) _vtModal.Visible = false;
            if (_hardcopyModal != null) _hardcopyModal.Visible = false;
            _printerModal.Visible = false;
            if (_keypunchModal != null) _keypunchModal.Visible = false;
            if (_cardReaderModal != null) _cardReaderModal.Visible = false;
            if (_njeRjeModal != null) _njeRjeModal.Visible = false;
            if (_bookshelfModal != null) _bookshelfModal.Visible = false;

            if (node.VtTerminal != null)
            {
                _vtModal.OpenForDevice(node);
            }
            else if (node.Hardcopy != null)
            {
                _hardcopyModal.OpenForDevice(node);
            }
            else if (node.CatalogEntry.Category == DeviceCategory.Terminal)
            {
                _terminalModal.OpenForDevice(node);
            }
            else if (node.CatalogEntry.ModelType == DeviceModelType.Keypunch029)
            {
                _keypunchModal.OpenForDevice(node);
            }
            else if (node.CatalogEntry.ModelType == DeviceModelType.CardReader3505)
            {
                _cardReaderModal.OpenForDevice(node);
            }
            else if (node.CatalogEntry.ModelType == DeviceModelType.NjeRjeStation)
            {
                _njeRjeModal.OpenForDevice(node);
            }
            else
            {
                _printerModal.OpenForDevice(node);
            }
            SyncModalState();
        }

        public void CloseAllModals()
        {
            _player?.Exit3DTerminalFocus();
            _terminal3DOverlay?.Close();
            _setupDialog.Visible = false;
            _terminalModal.Visible = false;
            if (_vtModal != null) _vtModal.Visible = false;
            if (_hardcopyModal != null) _hardcopyModal.Visible = false;
            _printerModal.Visible = false;
            if (_keypunchModal != null) _keypunchModal.Visible = false;
            if (_cardReaderModal != null) _cardReaderModal.Visible = false;
            if (_njeRjeModal != null) _njeRjeModal.Visible = false;
            if (_bookshelfModal != null) _bookshelfModal.Visible = false;
            if (_exitConfirmDialog != null) _exitConfirmDialog.Visible = false;
            SyncModalState();
            if (!IsAnyModalOpen() && _player != null && !_player.IsFlyMode)
                _player.SetMouseCaptured(true);
        }

        private bool IsAnyModalOpen() =>
            (_setupDialog != null && _setupDialog.Visible) ||
            (_terminalModal != null && _terminalModal.Visible) ||
            (_vtModal != null && _vtModal.Visible) ||
            (_hardcopyModal != null && _hardcopyModal.Visible) ||
            (_terminal3DOverlay != null && _terminal3DOverlay.Visible) ||
            (_printerModal != null && _printerModal.Visible) ||
            (_keypunchModal != null && _keypunchModal.Visible) ||
            (_cardReaderModal != null && _cardReaderModal.Visible) ||
            (_njeRjeModal != null && _njeRjeModal.Visible) ||
            (_bookshelfModal != null && _bookshelfModal.Visible) ||
            (_exitConfirmDialog != null && _exitConfirmDialog.Visible);

        private void SyncModalState()
        {
            bool any = IsAnyModalOpen();
            _player.IsUiOpen = any;
            if (any) _player.SetMouseCaptured(false);
        }

        private void UpdateHeaderSummary()
        {
            if (_roomManager?.Layout == null || _roomInfoLabel == null) return;
            int terms = 0, prts = 0, kp = 0, conn = 0;
            foreach (var d in _roomManager.Layout.Devices)
            {
                var entry = DeviceCatalog.GetOrDefault(d.ModelKey);
                if (entry.Category == DeviceCategory.Partition || entry.Category == DeviceCategory.Lighting) continue;
                if (entry.Category == DeviceCategory.Terminal || entry.Category == DeviceCategory.HardcopyTerminal) terms++;
                else if (entry.Category == DeviceCategory.CardEquipment) kp++;
                else prts++;
                var n = _roomManager.FindNode(d.Id);
                if (n != null && n.IsConnected) conn++;
            }
            string kpPart = kp > 0 ? $", {kp} Card Units" : "";
            _roomInfoLabel.Text = $"[{ProfileManager.ActiveProfileName}]  •  {_roomManager.Layout.WidthMeters:0.#}m × {_roomManager.Layout.DepthMeters:0.#}m  •  {terms} Terminals, {prts} Printers{kpPart} ({conn} live)";
        }

        private void UpdateCameraButton(bool isFly)
        {
            if (_cameraBtn != null)
                _cameraBtn.Text = isFly ? "Camera: Fly (Tab)" : "Camera: Walk (Tab)";
        }
    }
}
