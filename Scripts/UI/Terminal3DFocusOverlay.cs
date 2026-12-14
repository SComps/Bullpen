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
            // Single slim bottom bar matching ComputerRoom's DrawFocused3DTerminalBar
            var botPanel = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
            botPanel.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeCompactHudPanel(0.54f, 0.24f));
            botPanel.SetAnchorsPreset(LayoutPreset.BottomWide);
            botPanel.AnchorLeft = 0.10f;
            botPanel.AnchorRight = 0.90f;
            botPanel.OffsetTop = -26;
            botPanel.OffsetBottom = -4;
            AddChild(botPanel);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            botPanel.AddChild(row);

            _statusLabel = new Label
            {
                Text = "3D FOCUS",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true
            };
            UiThemeFactory.ApplyCompactHudLabelStyle(_statusLabel, 10, new Color(0.76f, 0.83f, 0.90f, 0.76f));
            row.AddChild(_statusLabel);

            var open2dBtn = new Button { Text = "2D Window", CustomMinimumSize = new Vector2(74, 18) };
            UiThemeFactory.ApplyCompactHudButtonStyle(open2dBtn);
            open2dBtn.Pressed += () =>
            {
                var dev = _device;
                if (dev != null) SwitchTo2DModalRequested?.Invoke(dev);
            };
            row.AddChild(open2dBtn);

            _exitBtn = new Button { Text = "Step Back (Esc)", CustomMinimumSize = new Vector2(106, 18) };
            UiThemeFactory.ApplyCompactHudButtonStyle(_exitBtn);
            _exitBtn.Pressed += () => ExitRequested?.Invoke();
            row.AddChild(_exitBtn);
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
                _statusLabel.Text = $"3D FOCUS: {_device.CatalogEntry.DisplayName} ({_device.NjeRje.StatusText})  •  Type commands (CONNECT, $DN, $DA, Q SYSTEM, HELP)  •  '2D Window' for JCL & PDFs";
                return;
            }

            if (IsVt)
            {
                string spec = $"{_device.Data.Host}:{_device.Data.Port}";
                _statusLabel.Text = _device.IsConnected
                    ? $"3D FOCUS: {_device.CatalogEntry.DisplayName} ({VtSession.Cols}x{VtSession.Rows})  •  Type directly  •  F1-F4=PF1-PF4  •  Ctrl+[=ESC  •  Click '2D Window' for options"
                    : $"3D FOCUS: {_device.CatalogEntry.DisplayName} ({spec})  •  {_device.VtTerminal.StatusText}  •  Click '2D Window' to choose host";
                return;
            }

            string spec3270 = TerminalSessionModal.FormatCanonical(_device.Data.Host, _device.Data.Port, _device.Data.LuName);
            _statusLabel.Text = _device.IsConnected
                ? $"3D FOCUS: {_device.CatalogEntry.DisplayName} ({_device.Data.TerminalModel})  •  Alt+C=Clear  •  Alt+1-3=PA1-3  •  Alt+R=Reset  •  Alt+S=SysReq  •  F1-12/Shift=PF1-24"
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
