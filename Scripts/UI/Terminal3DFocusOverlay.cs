using System;
using BullPen.Core;
using BullPen.Devices;
using BullPen.Player;
using BullPen.Room;
using Godot;
using j3270;

namespace BullPen.UI
{
    /// <summary>
    /// Minimal single-bar 3D Direct-Type Terminal Focus overlay matching E:\ComputerRoom's
    /// DrawFocused3DTerminalBar: leaves the 3D CRT monitor completely unobstructed, auto-connects
    /// when focused, routes all keyboard typing & mouse clicks directly to the 3D CRT screen,
    /// and exits cleanly on Esc / Gamepad B / Gamepad Y.
    /// </summary>
    public partial class Terminal3DFocusOverlay : Control
    {
        private RoomManager _roomManager;
        private RoomPlayerController _player;
        private PlacedDeviceNode _device;

        private Label _statusLabel;
        private Button _exitBtn;
        private HBoxContainer _cheatRibbon;
        private string _builtRibbonMode = "";

        public event Action ExitRequested;
        public event Action<PlacedDeviceNode> SwitchTo2DModalRequested;

        public void Initialize(RoomManager roomManager, RoomPlayerController player)
        {
            _roomManager = roomManager;
            _player = player;
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsPreset(LayoutPreset.FullRect);
            BuildUi();
        }

        private J3270Session Session => _device?.Terminal?.Session;
        private Vt.VtSession VtSession => _device?.VtTerminal?.Session;
        private bool IsVt => _device?.VtTerminal != null;
        private bool IsNjeRje => _device?.NjeRje != null;
        private bool HasSupportedRuntime => _device != null && (_device.Terminal != null || _device.VtTerminal != null || _device.NjeRje != null);

        private void BuildUi()
        {
            // Sleek two-tier bottom ribbon tucked cleanly below the 3D CRT monitor (never obscures the screen)
            var botPanel = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
            botPanel.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeCompactHudPanel(0.66f, 0.30f));
            botPanel.SetAnchorsPreset(LayoutPreset.BottomWide);
            botPanel.AnchorLeft = 0.02f;
            botPanel.AnchorRight = 0.98f;
            botPanel.OffsetTop = -52;
            botPanel.OffsetBottom = -4;
            AddChild(botPanel);

            var stack = new VBoxContainer();
            stack.AddThemeConstantOverride("separation", 3);
            botPanel.AddChild(stack);

            // Top slim status + window controls bar
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            stack.AddChild(row);

            _statusLabel = new Label
            {
                Text = "3D FOCUS",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true
            };
            UiThemeFactory.ApplyCompactHudLabelStyle(_statusLabel, 11, new Color(0.82f, 0.90f, 0.96f, 0.92f));
            row.AddChild(_statusLabel);

            var open2dBtn = new Button { Text = "2D Window", CustomMinimumSize = new Vector2(78, 19) };
            UiThemeFactory.ApplyCompactHudButtonStyle(open2dBtn);
            open2dBtn.Pressed += () =>
            {
                var dev = _device;
                if (dev != null) SwitchTo2DModalRequested?.Invoke(dev);
            };
            row.AddChild(open2dBtn);

            _exitBtn = new Button { Text = "Step Back (Esc)", CustomMinimumSize = new Vector2(106, 19) };
            UiThemeFactory.ApplyCompactHudButtonStyle(_exitBtn);
            _exitBtn.Pressed += () => ExitRequested?.Invoke();
            row.AddChild(_exitBtn);

            // Bottom cheat-sheet keycap ribbon (dynamically populated for 3270 / VT / NJE-RJE)
            _cheatRibbon = new HBoxContainer
            {
                Alignment = BoxContainer.AlignmentMode.Center,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            _cheatRibbon.AddThemeConstantOverride("separation", 6);
            stack.AddChild(_cheatRibbon);
        }

        private void RebuildCheatRibbon(string mode)
        {
            if (_cheatRibbon == null || _builtRibbonMode == mode) return;
            _builtRibbonMode = mode;
            foreach (Node ch in _cheatRibbon.GetChildren())
                ch.QueueFree();

            (string key, string label, Color accent)[] items = mode switch
            {
                "dasher" => new[]
                {
                    ("F1-F10", "0x1E q-z", new Color(0.28f, 0.88f, 0.96f)),
                    ("F11/F12", "C1 / C2", new Color(0.28f, 0.88f, 0.96f)),
                    ("Home", "0x08", new Color(0.55f, 0.95f, 0.65f)),
                    ("Arrows", "0x17-1A", new Color(0.55f, 0.95f, 0.65f)),
                    ("End", "Erase EOL", new Color(1.0f, 0.80f, 0.36f)),
                    ("PgUp", "Erase Pg", new Color(1.0f, 0.56f, 0.48f)),
                    ("PgDn", "New Line", new Color(1.0f, 0.80f, 0.36f)),
                    ("Ctrl+[", "ESC", new Color(1.0f, 0.80f, 0.36f)),
                    ("Esc", "Step Back", new Color(0.78f, 0.84f, 0.90f))
                },
                "vt" => new[]
                {
                    ("F1-F4", "PF1-PF4", new Color(0.42f, 0.86f, 1.0f)),
                    ("Ctrl+[", "ESC", new Color(1.0f, 0.80f, 0.36f)),
                    ("Ctrl+C", "Break", new Color(1.0f, 0.56f, 0.48f)),
                    ("Ctrl+Z", "Suspend", new Color(1.0f, 0.80f, 0.36f)),
                    ("Arrows / Home / End", "Cursor", new Color(0.55f, 0.95f, 0.65f)),
                    ("PgUp / PgDn", "Scroll", new Color(0.55f, 0.95f, 0.65f)),
                    ("Esc", "Step Back", new Color(0.78f, 0.84f, 0.90f))
                },
                "njerje" => new[]
                {
                    ("CONNECT", "Open Link", new Color(0.45f, 0.96f, 0.62f)),
                    ("DISCONNECT", "Hang Up", new Color(1.0f, 0.56f, 0.48f)),
                    ("$DN", "Nodes", new Color(0.42f, 0.86f, 1.0f)),
                    ("$DA", "Active Jobs", new Color(0.42f, 0.86f, 1.0f)),
                    ("Q SYSTEM", "RSCS Status", new Color(0.42f, 0.86f, 1.0f)),
                    ("CLEAR", "Clear Log", new Color(1.0f, 0.80f, 0.36f)),
                    ("HELP", "Commands", new Color(1.0f, 0.80f, 0.36f)),
                    ("2D Window", "JCL & PDFs", new Color(0.78f, 0.84f, 0.90f))
                },
                _ => new[]
                {
                    ("Enter", "Send", new Color(0.45f, 0.96f, 0.62f)),
                    ("Tab / Sh+Tab", "Field", new Color(0.55f, 0.95f, 0.65f)),
                    ("Home", "1st Field", new Color(0.55f, 0.95f, 0.65f)),
                    ("End", "Erase EOF", new Color(1.0f, 0.80f, 0.36f)),
                    ("Ins", "Insert", new Color(1.0f, 0.80f, 0.36f)),
                    ("PgUp / PgDn", "PF7 / PF8", new Color(0.42f, 0.86f, 1.0f)),
                    ("F1-12 / Sh+F", "PF1-24", new Color(0.42f, 0.86f, 1.0f)),
                    ("Alt+C", "Clear", new Color(1.0f, 0.56f, 0.48f)),
                    ("Alt+1-3", "PA1-3", new Color(1.0f, 0.80f, 0.36f)),
                    ("Alt+R", "Reset", new Color(1.0f, 0.56f, 0.48f)),
                    ("Alt+S", "SysReq", new Color(1.0f, 0.80f, 0.36f)),
                    ("Click", "Cursor", new Color(0.78f, 0.84f, 0.90f))
                }
            };

            foreach (var (key, label, accent) in items)
            {
                var pill = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
                var sb = new StyleBoxFlat
                {
                    BgColor = new Color(0.08f, 0.11f, 0.16f, 0.86f),
                    BorderColor = new Color(accent.R, accent.G, accent.B, 0.45f),
                    BorderWidthLeft = 1,
                    BorderWidthRight = 1,
                    BorderWidthTop = 1,
                    BorderWidthBottom = 1,
                    CornerRadiusTopLeft = 3,
                    CornerRadiusTopRight = 3,
                    CornerRadiusBottomLeft = 3,
                    CornerRadiusBottomRight = 3,
                    ContentMarginLeft = 5,
                    ContentMarginRight = 5,
                    ContentMarginTop = 1,
                    ContentMarginBottom = 1
                };
                pill.AddThemeStyleboxOverride("panel", sb);

                var hb = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                hb.AddThemeConstantOverride("separation", 4);
                pill.AddChild(hb);

                var kLbl = new Label { Text = key, MouseFilter = MouseFilterEnum.Ignore };
                UiThemeFactory.ApplyCompactHudLabelStyle(kLbl, 10, accent);
                hb.AddChild(kLbl);

                var aLbl = new Label { Text = label, MouseFilter = MouseFilterEnum.Ignore };
                UiThemeFactory.ApplyCompactHudLabelStyle(aLbl, 10, new Color(0.84f, 0.88f, 0.93f, 0.86f));
                hb.AddChild(aLbl);

                _cheatRibbon.AddChild(pill);
            }
        }

        public void OpenForDevice(PlacedDeviceNode device)
        {
            _device = device;
            if (_device?.Data == null || !HasSupportedRuntime) return;

            Visible = true;
            var f = GetViewport()?.GuiGetFocusOwner();
            if (f != null) f.ReleaseFocus();

            // Auto-connect terminals when entering 3D focus (NJE/RJE stays on-demand via CONNECT or 2D Window)
            if (!IsNjeRje && !_device.IsConnected && !_device.IsConnecting && !string.IsNullOrWhiteSpace(_device.Data.Host))
                _ = _device.ConnectAsync();

            SyncStatusUi();
        }

        public void Close()
        {
            Visible = false;
            _device = null;
        }

        private void SyncStatusUi()
        {
            if (!HasSupportedRuntime) return;
            bool hasPad = GamepadHelper.IsConnected;
            string exitHint = hasPad
                ? $"Esc / {GamepadHelper.BackLabel(GamepadHelper.GetFamily())} / {GamepadHelper.FlyToggleLabel(GamepadHelper.GetFamily())}"
                : "Esc";
            _exitBtn.Text = $"Step Back ({exitHint})";

            if (IsNjeRje)
            {
                RebuildCheatRibbon("njerje");
                _statusLabel.Text = $"3D FOCUS: {_device.CatalogEntry.DisplayName}  •  {_device.NjeRje.StatusText}  ({(_device.Data.Host ?? "127.0.0.1")}:{_device.Data.Port})";
                return;
            }

            if (IsVt)
            {
                RebuildCheatRibbon(VtSession != null && VtSession.IsDasherD2 ? "dasher" : "vt");
                string spec = $"{_device.Data.Host}:{_device.Data.Port}";
                _statusLabel.Text = _device.IsConnected
                    ? $"3D FOCUS: {_device.CatalogEntry.DisplayName} ({VtSession.Cols}x{VtSession.Rows})  •  Connected ({spec})"
                    : $"3D FOCUS: {_device.CatalogEntry.DisplayName} ({spec})  •  {_device.VtTerminal.StatusText}  •  Click '2D Window' to choose host";
                return;
            }

            RebuildCheatRibbon("3270");
            string spec3270 = TerminalSessionModal.FormatCanonical(_device.Data.Host, _device.Data.Port, _device.Data.LuName);
            _statusLabel.Text = _device.IsConnected
                ? $"3D FOCUS: {_device.CatalogEntry.DisplayName} ({_device.Data.TerminalModel})  •  Connected ({spec3270})"
                : $"3D FOCUS: {_device.CatalogEntry.DisplayName} ({spec3270})  •  {_device.Terminal.StatusText}  •  Click '2D Window' to choose host/model";
        }

        public override void _Process(double delta)
        {
            if (!Visible || !HasSupportedRuntime) return;
            SyncStatusUi();
        }

        public override void _Input(InputEvent @event)
        {
            if (!Visible || !HasSupportedRuntime) return;

            // Direct mouse click onto the 3D CRT screen places the 3270 cursor (IBM 3270 only)
            if (!IsVt && !IsNjeRje && @event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            {
                var hoveredCtrl = GetViewport()?.GuiGetHoveredControl();
                if (hoveredCtrl == null || hoveredCtrl.MouseFilter == MouseFilterEnum.Ignore)
                {
                    if (TryClick3DScreen(mb.Position, mb.ShiftPressed, mb.CtrlPressed))
                        GetViewport().SetInputAsHandled();
                }
                return;
            }

            if (@event is InputEventJoypadButton jb && jb.Pressed)
            {
                if (jb.ButtonIndex == JoyButton.B || jb.ButtonIndex == JoyButton.Y)
                {
                    ExitRequested?.Invoke();
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }

            if (@event is InputEventKey key && key.Pressed)
            {
                if (key.Keycode == Key.Escape)
                {
                    ExitRequested?.Invoke();
                    GetViewport().SetInputAsHandled();
                    return;
                }

                if (IsNjeRje)
                {
                    if (_device.NjeRje.Handle3DKeyEvent(key))
                    {
                        MainframeAudioSynth.PlayKeyClick(this, DeviceModelType.Terminal3472);
                        GetViewport().SetInputAsHandled();
                    }
                    return;
                }

                if (!_device.IsConnected) return;

                if (IsVt)
                {
                    if (VtSession != null && VtTerminalModal.HandleVtKeyEvent(VtSession, key))
                    {
                        MainframeAudioSynth.PlayKeyClick(this, _device.CatalogEntry.ModelType);
                        GetViewport().SetInputAsHandled();
                    }
                }
                else
                {
                    if (Session != null && TerminalSessionModal.HandleTerminalKeyEvent(Session, key))
                    {
                        MainframeAudioSynth.PlayKeyClick(this, _device.CatalogEntry.ModelType);
                        GetViewport().SetInputAsHandled();
                    }
                }
            }
        }

        private bool TryClick3DScreen(Vector2 mousePos, bool shift, bool ctrl)
        {
            if (Session == null || _player?.Camera == null || _device?.Terminal?.ScreenMesh == null)
                return false;

            var screenMesh = _device.Terminal.ScreenMesh;
            float sizeX, sizeY, planeZ;
            if (screenMesh.Mesh is QuadMesh quad)
            {
                sizeX = quad.Size.X;
                sizeY = quad.Size.Y;
                planeZ = 0f;
            }
            else if (screenMesh.Mesh is BoxMesh box)
            {
                sizeX = box.Size.X;
                sizeY = box.Size.Y;
                planeZ = box.Size.Z * 0.5f;
            }
            else
            {
                return false;
            }

            Vector3 rayOrigin = _player.Camera.ProjectRayOrigin(mousePos);
            Vector3 rayDir = _player.Camera.ProjectRayNormal(mousePos);

            Transform3D inv = screenMesh.GlobalTransform.AffineInverse();
            Vector3 localO = inv * rayOrigin;
            Vector3 localD = (inv.Basis * rayDir).Normalized();
            if (Mathf.Abs(localD.Z) < 0.0001f) return false;

            float t = (planeZ - localO.Z) / localD.Z;
            if (t <= 0f) return false;

            Vector3 hit = localO + localD * t;
            float hw = sizeX * 0.5f;
            float hh = sizeY * 0.5f;
            if (Mathf.Abs(hit.X) > hw || Mathf.Abs(hit.Y) > hh)
                return false;

            float normX = (hit.X + hw) / sizeX;
            float normYTotal = (hh - hit.Y) / sizeY;
            int rows = Math.Max(24, Session.Screen.Rows);
            float bodyFrac = (float)rows / (rows + 1f);
            float normY = Mathf.Clamp(normYTotal / bodyFrac, 0f, 1f);

            Session.HandleScreenPointerClick(normX, normY, 1, transmitGraphicPick: false, shift: shift, ctrl: ctrl);
            return true;
        }
    }
}
