using System;
using BullPen.Core;
using BullPen.Devices;
using BullPen.Room;
using Godot;

namespace BullPen.Player
{
    /// <summary>
    /// Dual-mode room navigator:
    /// - Walk Mode (default): First-person collision walkthrough (WASD + Shift sprint + Mouse look).
    /// - Free Fly Mode (Tab): Orbit/fly inspection above the floor plan (WASD + E/Space up + Q/Ctrl down + Right-click look + Wheel speed).
    /// Also supports raycast hovering and teleporting directly in front of any rotated device.
    /// </summary>
    public partial class RoomPlayerController : CharacterBody3D
    {
        public Camera3D Camera { get; private set; }
        public bool IsFlyMode { get; private set; }
        public bool IsUiOpen { get; set; }
        public bool Is3DTerminalFocused { get; private set; }
        public string HoveredDeviceId { get; private set; } = "";
        public string HoveredWallSwitchId { get; private set; } = "";
        public string HoveredDeviceSummary { get; private set; } = "";

        public float WalkSpeed { get; set; } = 4.2f;
        public float SprintMultiplier { get; set; } = 1.75f;
        public float FlySpeed { get; set; } = 6.5f;
        public float MouseSensitivity { get; set; } = 0.0024f;
        public float GamepadLookSensitivity { get; set; } = 2.35f;
        public float GamepadDeadzone { get; set; } = GamepadHelper.DefaultDeadzone;

        private float _yaw;
        private float _pitch = -0.10f;
        private bool _mouseCaptured;
        private bool _rightMouseLooking;
        private int _quickTeleportIndex = -1;
        private RoomManager _roomManager;
        private PhysicsRayQueryParameters3D _rayQuery;
        private Godot.Collections.Array<Rid> _rayExclude;
        private double _raycastTimer;
        private string _lastHoverKey = "";

        // 3D Direct-Screen Terminal Focus camera state
        private bool _returningFrom3DFocus;
        private Vector3 _focusWorldPos;
        private Basis _focusWorldBasis;
        private float _savedDefaultFov = 72f;
        private const float FocusTargetFov = 40f;

        public void SetDefaultFov(float fov)
        {
            _savedDefaultFov = Mathf.Clamp(fov, 55f, 105f);
            if (Camera != null && !Is3DTerminalFocused && !_returningFrom3DFocus)
                Camera.Fov = _savedDefaultFov;
        }
        private const float FocusLerpSpeed = 10f;

        public event Action<bool> CameraModeChanged;
        public event Action<string> DeviceInteractRequested;
        public event Action<string> WallSwitchInteractRequested;
        public event Action<string> Terminal3DFocusRequested;

        public void Initialize(RoomManager roomManager)
        {
            _roomManager = roomManager;
            Name = "RoomPlayerController";
            PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;

            var col = new CollisionShape3D
            {
                Name = "PlayerCapsule",
                Position = new Vector3(0f, 0.9f, 0f),
                Shape = new CapsuleShape3D { Radius = 0.32f, Height = 1.80f }
            };
            AddChild(col);

            Camera = new Camera3D
            {
                Name = "PlayerCamera",
                Position = new Vector3(0f, 1.65f, 0f),
                Fov = 72f,
                Current = true,
                Far = 120f
            };
            AddChild(Camera);

            // Spawn near South observation wall looking North into the room
            ResetToDefaultSpawn();
        }

        public void ResetToDefaultSpawn()
        {
            float hd = _roomManager?.Layout?.DepthMeters * 0.5f ?? 7f;
            Position = new Vector3(0f, 0.05f, Mathf.Max(2.0f, hd - 2.0f));
            _yaw = 0f; // Looking toward -Z (North)
            _pitch = -0.10f;
            ApplyLookRotation();
            ResetPhysicsInterpolation();
        }

        public void SetFlyMode(bool fly)
        {
            IsFlyMode = fly;
            if (fly && Position.Y < 1.2f)
            {
                Position = new Vector3(Position.X, 3.0f, Position.Z);
                _pitch = -0.45f;
                ApplyLookRotation();
                ResetPhysicsInterpolation();
            }
            else if (!fly)
            {
                Position = new Vector3(Position.X, 0.05f, Position.Z);
                _pitch = Mathf.Clamp(_pitch, -1.2f, 1.2f);
                ApplyLookRotation();
            }
            SetMouseCaptured(false);
            CameraModeChanged?.Invoke(IsFlyMode);
        }

        public void ToggleFlyMode() => SetFlyMode(!IsFlyMode);

        public void Enter3DTerminalFocus(Node3D screenNode)
        {
            if (screenNode == null || Camera == null) return;
            _savedDefaultFov = Camera.Fov > 50f ? Camera.Fov : _savedDefaultFov;

            // CrtScreen's local +Z points straight out the front of the CRT glass.
            // Compute exact camera distance from the CRT quad's world dimensions so the
            // active screen fills ~80% of the viewport height (above the slim bottom ribbon).
            Vector3 screenPos = screenNode.GlobalPosition;
            Vector3 screenFwd = screenNode.GlobalTransform.Basis.Z.Normalized();

            float glassW = 0.34f;
            float glassH = 0.25f;
            if (screenNode is MeshInstance3D mi && mi.Mesh is QuadMesh qm)
            {
                Vector3 scale = screenNode.GlobalTransform.Basis.Scale;
                glassW = Mathf.Max(0.12f, qm.Size.X * scale.X);
                glassH = Mathf.Max(0.10f, qm.Size.Y * scale.Y);
            }

            float tanHalfFov = Mathf.Tan(Mathf.DegToRad(FocusTargetFov * 0.5f));
            Vector2 vpSize = GetViewport()?.GetVisibleRect().Size ?? new Vector2(1280f, 720f);
            float aspect = vpSize.Y > 1f ? (vpSize.X / vpSize.Y) : (16f / 9f);

            float distV = (glassH * 0.5f) / (0.80f * tanHalfFov);
            float distH = (glassW * 0.5f) / (0.88f * tanHalfFov * aspect);
            float dist = Mathf.Clamp(Mathf.Max(distV, distH), 0.20f, 0.72f);

            // Slight downward aim offset keeps the CRT glass comfortably above the bottom cheat-sheet ribbon
            Vector3 lookTarget = screenPos - Vector3.Up * (glassH * 0.035f);
            _focusWorldPos = lookTarget + screenFwd * dist;
            _focusWorldBasis = Transform3D.Identity.LookingAt(lookTarget - _focusWorldPos, Vector3.Up).Basis;

            Is3DTerminalFocused = true;
            _returningFrom3DFocus = false;
            SetMouseCaptured(false);
        }

        public void Exit3DTerminalFocus()
        {
            if (!Is3DTerminalFocused) return;
            Is3DTerminalFocused = false;
            _returningFrom3DFocus = true;
        }

        public void SetMouseCaptured(bool capture)
        {
            if (DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase))
                return;

            _mouseCaptured = capture && !IsUiOpen && !IsFlyMode;
            Input.MouseMode = _mouseCaptured ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
            if (!capture)
                _rightMouseLooking = false;
        }

        public void TeleportInFrontOf(PlacedDeviceNode device)
        {
            if (device?.Data == null || device.CatalogEntry == null) return;

            float hw = (_roomManager?.Layout?.WidthMeters ?? 18f) * 0.5f;
            float hd = (_roomManager?.Layout?.DepthMeters ?? 14f) * 0.5f;

            Vector2 fwd = Obb2D.GetForwardXZ(device.Data.YawDegrees);
            float standOff = device.CatalogEntry.TeleportStandOffMeters;

            float tx = Mathf.Clamp(device.Data.PosX + fwd.X * standOff, -hw + 0.7f, hw - 0.7f);
            float tz = Mathf.Clamp(device.Data.PosZ + fwd.Y * standOff, -hd + 0.7f, hd - 0.7f);

            IsFlyMode = false;
            Position = new Vector3(tx, 0.05f, tz);
            ResetPhysicsInterpolation();

            Vector2 toDev = new Vector2(device.Data.PosX - tx, device.Data.PosZ - tz);
            if (toDev.LengthSquared() > 0.0001f)
            {
                toDev = toDev.Normalized();
                // In Godot, Camera forward is (-sin(yaw), 0, -cos(yaw)) for Rotation.Y = yaw.
                _yaw = Mathf.Atan2(-toDev.X, -toDev.Y);
            }
            _pitch = -0.14f;
            ApplyLookRotation();
            CameraModeChanged?.Invoke(IsFlyMode);
        }

        public override void _Input(InputEvent @event)
        {
            if (IsUiOpen || Is3DTerminalFocused)
            {
                if (_mouseCaptured) SetMouseCaptured(false);
                return;
            }

            if (@event is InputEventMouseButton mb)
            {
                if (IsFlyMode)
                {
                    if (mb.ButtonIndex == MouseButton.Right)
                    {
                        _rightMouseLooking = mb.Pressed;
                        Input.MouseMode = _rightMouseLooking ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
                    }
                    else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp)
                    {
                        FlySpeed = Mathf.Clamp(FlySpeed * 1.15f, 2.0f, 24.0f);
                    }
                    else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
                    {
                        FlySpeed = Mathf.Clamp(FlySpeed / 1.15f, 2.0f, 24.0f);
                    }
                }
                else
                {
                    // Middle-click (center wheel) toggles mouse cursor release/capture
                    if (mb.Pressed && mb.ButtonIndex == MouseButton.Middle)
                    {
                        SetMouseCaptured(!_mouseCaptured);
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    // Clicking both Left + Right mouse buttons together releases the cursor cleanly
                    if (mb.Pressed && _mouseCaptured &&
                        (mb.ButtonIndex == MouseButton.Left || mb.ButtonIndex == MouseButton.Right) &&
                        Input.IsMouseButtonPressed(MouseButton.Left) &&
                        Input.IsMouseButtonPressed(MouseButton.Right))
                    {
                        SetMouseCaptured(false);
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                    {
                        if (_mouseCaptured && !string.IsNullOrEmpty(HoveredWallSwitchId))
                        {
                            BullPen.Devices.MainframeAudioSynth.PlayLightSwitchClick(this);
                            WallSwitchInteractRequested?.Invoke(HoveredWallSwitchId);
                            GetViewport().SetInputAsHandled();
                            return;
                        }
                        if (_mouseCaptured && !string.IsNullOrEmpty(HoveredDeviceId))
                        {
                            DeviceInteractRequested?.Invoke(HoveredDeviceId);
                            GetViewport().SetInputAsHandled();
                            return;
                        }
                        if (!_mouseCaptured)
                        {
                            // Only capture if click wasn't consumed by top HUD controls
                            var focus = GetViewport().GuiGetHoveredControl();
                            if (focus == null || focus.MouseFilter == Control.MouseFilterEnum.Ignore)
                            {
                                SetMouseCaptured(true);
                            }
                        }
                    }
                    else if (mb.Pressed && mb.ButtonIndex == MouseButton.Right && !string.IsNullOrEmpty(HoveredDeviceId))
                    {
                        var rec = _roomManager?.FindRecord(HoveredDeviceId);
                        var entry = rec != null ? DeviceCatalog.GetOrDefault(rec.ModelKey) : null;
                        if (entry != null && (entry.Category == DeviceCategory.Terminal || entry.ModelType == DeviceModelType.NjeRjeStation))
                            Terminal3DFocusRequested?.Invoke(HoveredDeviceId);
                        else
                            DeviceInteractRequested?.Invoke(HoveredDeviceId);
                        GetViewport().SetInputAsHandled();
                    }
                }
            }
            else if (@event is InputEventMouseMotion mm)
            {
                if (_mouseCaptured || (IsFlyMode && _rightMouseLooking))
                {
                    _yaw -= mm.Relative.X * MouseSensitivity;
                    _pitch = Mathf.Clamp(_pitch - mm.Relative.Y * MouseSensitivity, -1.42f, 1.42f);
                    ApplyLookRotation();
                }
            }
            else if (@event is InputEventKey key && key.Pressed && !key.Echo)
            {
                if (IsTextInputFocused()) return;

                if (key.Keycode == Key.Escape && _mouseCaptured)
                {
                    SetMouseCaptured(false);
                }
                else if (key.Keycode == Key.Tab)
                {
                    ToggleFlyMode();
                    GetViewport().SetInputAsHandled();
                }
                else if (key.Keycode == Key.E && !IsFlyMode && !string.IsNullOrEmpty(HoveredWallSwitchId))
                {
                    BullPen.Devices.MainframeAudioSynth.PlayLightSwitchClick(this);
                    WallSwitchInteractRequested?.Invoke(HoveredWallSwitchId);
                    GetViewport().SetInputAsHandled();
                }
                else if (key.Keycode == Key.E && !IsFlyMode && !string.IsNullOrEmpty(HoveredDeviceId))
                {
                    DeviceInteractRequested?.Invoke(HoveredDeviceId);
                    GetViewport().SetInputAsHandled();
                }
                else if (key.Keycode >= Key.Key1 && key.Keycode <= Key.Key9 && !key.CtrlPressed && !key.AltPressed)
                {
                    int slot = (int)(key.Keycode - Key.Key1);
                    if (TeleportToStationSlot(slot))
                        GetViewport().SetInputAsHandled();
                }
                else if (key.Keycode == Key.T && !IsFlyMode && !string.IsNullOrEmpty(HoveredDeviceId))
                {
                    var rec = _roomManager?.FindRecord(HoveredDeviceId);
                    var entry = rec != null ? DeviceCatalog.GetOrDefault(rec.ModelKey) : null;
                    if (entry != null && (entry.Category == DeviceCategory.Terminal || entry.ModelType == DeviceModelType.NjeRjeStation))
                    {
                        Terminal3DFocusRequested?.Invoke(HoveredDeviceId);
                        GetViewport().SetInputAsHandled();
                    }
                }
            }
            else if (@event is InputEventJoypadButton jb && jb.Pressed)
            {
                if (jb.ButtonIndex == JoyButton.A && !string.IsNullOrEmpty(HoveredWallSwitchId))
                {
                    WallSwitchInteractRequested?.Invoke(HoveredWallSwitchId);
                    GetViewport().SetInputAsHandled();
                }
                else if (jb.ButtonIndex == JoyButton.A && !string.IsNullOrEmpty(HoveredDeviceId))
                {
                    DeviceInteractRequested?.Invoke(HoveredDeviceId);
                    GetViewport().SetInputAsHandled();
                }
                else if (jb.ButtonIndex == JoyButton.Y && !string.IsNullOrEmpty(HoveredDeviceId))
                {
                    var rec = _roomManager?.FindRecord(HoveredDeviceId);
                    var entry = rec != null ? DeviceCatalog.GetOrDefault(rec.ModelKey) : null;
                    if (entry != null && (entry.Category == DeviceCategory.Terminal || entry.ModelType == DeviceModelType.NjeRjeStation))
                    {
                        Terminal3DFocusRequested?.Invoke(HoveredDeviceId);
                        GetViewport().SetInputAsHandled();
                    }
                }
                else if (jb.ButtonIndex == JoyButton.DpadRight || jb.ButtonIndex == JoyButton.DpadLeft)
                {
                    CycleQuickTeleport(jb.ButtonIndex == JoyButton.DpadRight ? 1 : -1);
                    GetViewport().SetInputAsHandled();
                }
            }
        }

        private bool TeleportToStationSlot(int slotIndex)
        {
            if (_roomManager?.Layout == null || slotIndex < 0) return false;
            int found = 0;
            foreach (var rec in _roomManager.Layout.Devices)
            {
                var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                if (entry.Category == DeviceCategory.Partition ||
                    entry.Category == DeviceCategory.Lighting ||
                    entry.Category == DeviceCategory.OfficeProp)
                    continue;
                if (found == slotIndex)
                {
                    var node = _roomManager.FindNode(rec.Id);
                    if (node != null)
                    {
                        TeleportInFrontOf(node);
                        return true;
                    }
                }
                found++;
            }
            return false;
        }

        private void CycleQuickTeleport(int dir)
        {
            if (_roomManager?.Layout == null || _roomManager.Layout.Devices.Count == 0) return;
            int count = _roomManager.Layout.Devices.Count;
            _quickTeleportIndex = ((_quickTeleportIndex + dir) % count + count) % count;
            var rec = _roomManager.Layout.Devices[_quickTeleportIndex];
            var node = _roomManager.FindNode(rec.Id);
            if (node != null)
                TeleportInFrontOf(node);
        }

        public override void _Process(double delta)
        {
            float dt = Mathf.Min((float)delta, 0.05f);

            if (Is3DTerminalFocused)
            {
                HoveredDeviceId = "";
                HoveredDeviceSummary = "";
                if (Camera != null)
                {
                    float t = 1f - Mathf.Exp(-FocusLerpSpeed * dt);
                    Camera.GlobalPosition = Camera.GlobalPosition.Lerp(_focusWorldPos, t);
                    Quaternion curQ = Camera.GlobalTransform.Basis.GetRotationQuaternion();
                    Quaternion tgtQ = _focusWorldBasis.GetRotationQuaternion();
                    Camera.GlobalBasis = new Basis(curQ.Slerp(tgtQ, t));
                    Camera.Fov = Mathf.Lerp(Camera.Fov, FocusTargetFov, t);
                }
                return;
            }

            if (_returningFrom3DFocus && Camera != null)
            {
                float t = 1f - Mathf.Exp(-FocusLerpSpeed * dt);
                Vector3 defLocal = new Vector3(0f, 1.65f, 0f);
                Camera.Position = Camera.Position.Lerp(defLocal, t);
                Quaternion curQ = Camera.Transform.Basis.GetRotationQuaternion();
                Quaternion tgtQ = Basis.FromEuler(new Vector3(_pitch, 0f, 0f)).GetRotationQuaternion();
                Camera.Transform = new Transform3D(new Basis(curQ.Slerp(tgtQ, t)), Camera.Position);
                Camera.Fov = Mathf.Lerp(Camera.Fov, _savedDefaultFov, t);
                if (Camera.Position.DistanceSquaredTo(defLocal) < 0.0002f)
                {
                    Camera.Position = defLocal;
                    Camera.Rotation = new Vector3(_pitch, 0f, 0f);
                    Camera.Fov = _savedDefaultFov;
                    _returningFrom3DFocus = false;
                }
            }

            if (IsUiOpen)
            {
                HoveredDeviceId = "";
                HoveredDeviceSummary = "";
                return;
            }

            HandleGamepadLook(dt);
            HandleMovement(dt);
        }

        public override void _PhysicsProcess(double delta)
        {
            if (Is3DTerminalFocused || IsUiOpen)
                return;

            UpdateCenterRaycast();
        }

        private void HandleGamepadLook(float dt)
        {
            if (!GamepadHelper.TryGetPrimaryDevice(out int joyId))
                return;

            Vector2 rightStick = GamepadHelper.GetStickVector(joyId, JoyAxis.RightX, JoyAxis.RightY, GamepadDeadzone);
            if (rightStick.LengthSquared() > 0.0001f)
            {
                _yaw -= rightStick.X * GamepadLookSensitivity * dt;
                _pitch = Mathf.Clamp(_pitch - rightStick.Y * GamepadLookSensitivity * dt, -1.42f, 1.42f);
                ApplyLookRotation();
            }
        }

        private void HandleMovement(float dt)
        {
            if (IsTextInputFocused()) return;

            float fInput = 0f;
            float rInput = 0f;
            float uInput = 0f;

            if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) fInput += 1f;
            if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) fInput -= 1f;
            if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) rInput += 1f;
            if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) rInput -= 1f;
            if (Input.IsKeyPressed(Key.E) || Input.IsKeyPressed(Key.Space)) uInput += 1f;
            if (Input.IsKeyPressed(Key.Q) || Input.IsKeyPressed(Key.Ctrl)) uInput -= 1f;

            bool sprint = Input.IsKeyPressed(Key.Shift);

            if (GamepadHelper.TryGetPrimaryDevice(out int joyId))
            {
                Vector2 leftStick = GamepadHelper.GetStickVector(joyId, JoyAxis.LeftX, JoyAxis.LeftY, GamepadDeadzone);
                rInput += leftStick.X;
                fInput -= leftStick.Y; // Stick Up is -1 in Godot JoyAxis.LeftY

                float rt = GamepadHelper.GetTrigger(joyId, JoyAxis.TriggerRight);
                float lt = GamepadHelper.GetTrigger(joyId, JoyAxis.TriggerLeft);

                if (Input.IsJoyButtonPressed(joyId, JoyButton.LeftStick))
                    sprint = true;

                if (IsFlyMode)
                {
                    if (Input.IsJoyButtonPressed(joyId, JoyButton.RightShoulder)) uInput += 1f;
                    if (Input.IsJoyButtonPressed(joyId, JoyButton.LeftShoulder)) uInput -= 1f;
                    uInput += rt - lt;
                }
                else
                {
                    if (rt > 0.45f)
                        sprint = true;
                }
            }

            if (IsFlyMode)
            {
                Basis camBasis = Camera.GlobalTransform.Basis;
                Vector3 dir = (-camBasis.Z * fInput + camBasis.X * rInput + Vector3.Up * uInput);
                if (dir.LengthSquared() > 1f)
                    dir = dir.Normalized();
                float spd = FlySpeed * (sprint ? SprintMultiplier : 1f);
                Position += dir * spd * dt;
                ClampPositionInsideRoom(isFly: true);
            }
            else
            {
                Basis bodyBasis = Transform.Basis;
                Vector3 move = (-bodyBasis.Z * fInput + bodyBasis.X * rInput);
                move.Y = 0f;
                if (move.LengthSquared() > 1f)
                    move = move.Normalized();

                float spd = WalkSpeed * (sprint ? SprintMultiplier : 1f);
                Vector3 remaining = move * spd * dt;
                remaining.Y = 0f;
                for (int iter = 0; iter < 3 && remaining.LengthSquared() > 0.000001f; iter++)
                {
                    var col = MoveAndCollide(remaining);
                    if (col == null) break;
                    Vector3 n = col.GetNormal();
                    n.Y = 0f;
                    if (n.LengthSquared() > 0.0001f)
                        remaining = col.GetRemainder().Slide(n.Normalized());
                    else
                        break;
                }
                Position = new Vector3(Position.X, 0.05f, Position.Z);
                ClampPositionInsideRoom(isFly: false);
            }
        }

        private void ClampPositionInsideRoom(bool isFly)
        {
            float hw = (_roomManager?.Layout?.WidthMeters ?? 18f) * 0.5f;
            float hd = (_roomManager?.Layout?.DepthMeters ?? 14f) * 0.5f;
            float h = _roomManager?.Layout?.CeilingHeightMeters ?? 3.4f;

            float x = Mathf.Clamp(Position.X, -hw + 0.45f, hw - 0.45f);
            float z = Mathf.Clamp(Position.Z, -hd + 0.45f, hd - 0.45f);
            float y = isFly
                ? Mathf.Clamp(Position.Y, 0.3f, h + 14.0f)
                : Mathf.Max(0.0f, Position.Y);

            Position = new Vector3(x, y, z);
        }

        private void ApplyLookRotation()
        {
            Rotation = new Vector3(0f, _yaw, 0f);
            if (Camera != null)
                Camera.Rotation = new Vector3(_pitch, 0f, 0f);
        }

        private void UpdateCenterRaycast()
        {
            _raycastTimer += GetPhysicsProcessDeltaTime();
            if (_raycastTimer < 0.05) return; // 20 Hz hover raycast
            _raycastTimer = 0.0;

            if (Camera == null || _roomManager == null)
            {
                HoveredDeviceId = "";
                HoveredWallSwitchId = "";
                HoveredDeviceSummary = "";
                _lastHoverKey = "";
                return;
            }

            var spaceState = GetWorld3D()?.DirectSpaceState;
            if (spaceState == null) return;

            Vector3 from = Camera.GlobalPosition;
            Vector3 to = from + (-Camera.GlobalTransform.Basis.Z) * 14.0f;
            if (_rayQuery == null)
            {
                _rayExclude = new Godot.Collections.Array<Rid> { GetRid() };
                _rayQuery = new PhysicsRayQueryParameters3D { Exclude = _rayExclude };
            }
            _rayQuery.From = from;
            _rayQuery.To = to;

            var hit = spaceState.IntersectRay(_rayQuery);
            if (hit.Count > 0 && hit.TryGetValue("collider", out var colVar))
            {
                var obj = colVar.AsGodotObject() as Node;
                if (obj != null && obj.HasMeta("wall_switch"))
                {
                    string swId = obj.GetMeta("wall_switch").AsString();
                    HoveredDeviceId = "";
                    HoveredWallSwitchId = swId;
                    string st = swId == "room_lights"
                        ? ((_roomManager.Architecture?.RoomLightsOn ?? true) ? "ON" : "OFF")
                        : (_roomManager.IsDiscoBallActive ? "ON" : "OFF");
                    string hKey = $"sw:{swId}:{st}";
                    if (hKey != _lastHoverKey)
                    {
                        _lastHoverKey = hKey;
                        HoveredDeviceSummary = swId == "room_lights"
                            ? $"Room Lights Switch [{st}]  •  Press E or Click to toggle"
                            : $"Disco Ball Switch [{st}]  •  Press E or Click to toggle";
                    }
                    return;
                }
                if (obj != null && obj.HasMeta("device_id"))
                {
                    string devId = obj.GetMeta("device_id").AsString();
                    var rec = _roomManager.FindRecord(devId);
                    if (rec != null)
                    {
                        var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                        if (entry.Category == DeviceCategory.Partition ||
                            (entry.Category == DeviceCategory.OfficeProp && entry.ModelType != DeviceModelType.Bookshelf))
                        {
                            HoveredDeviceId = ""; HoveredWallSwitchId = ""; HoveredDeviceSummary = ""; _lastHoverKey = "";
                            return;
                        }
                        var node = _roomManager.FindNode(devId);
                        string conn = node != null ? node.ConnectionStatusText : "Offline";
                        HoveredWallSwitchId = "";
                        HoveredDeviceId = rec.Id;
                        string hKey = $"dev:{rec.Id}:{conn}:{GamepadHelper.IsConnected}";
                        if (hKey == _lastHoverKey) return;
                        _lastHoverKey = hKey;

                        if (entry.ModelType == DeviceModelType.Bookshelf)
                        {
                            string openAct = GamepadHelper.IsConnected
                                ? $"Press E / {GamepadHelper.InteractLabel(GamepadHelper.GetFamily())} or Click to browse Documents"
                                : "Press E or Click to browse Documents";
                            HoveredDeviceSummary = $"{entry.DisplayName}  •  {openAct}";
                            return;
                        }

                        if (entry.Category == DeviceCategory.Lighting)
                        {
                            string suffix = entry.ModelType == DeviceModelType.WallSconce ? " (toggles all sconces)" : "";
                            HoveredDeviceSummary = $"{entry.DisplayName} [{conn}]  •  Press E or Click to toggle{suffix}";
                            return;
                        }
                        string devTitle = (entry.Category == DeviceCategory.Terminal ||
                                           entry.Category == DeviceCategory.HardcopyTerminal ||
                                           entry.Category == DeviceCategory.CardEquipment)
                            ? entry.DisplayName
                            : $"{entry.DisplayName} [{rec.Label}]";
                        bool has3DFocus = entry.Category == DeviceCategory.Terminal || entry.ModelType == DeviceModelType.NjeRjeStation;
                        string actions = has3DFocus
                            ? (GamepadHelper.IsConnected
                                ? $"E / {GamepadHelper.InteractLabel(GamepadHelper.GetFamily())} = Console UI  •  T / {GamepadHelper.FlyToggleLabel(GamepadHelper.GetFamily())} / R-Click = Focus 3D Screen"
                                : "E / Click = Console UI  •  T / Right-Click = Focus 3D Screen")
                            : (GamepadHelper.IsConnected
                                ? $"Press E / {GamepadHelper.InteractLabel(GamepadHelper.GetFamily())} or Click to open"
                                : "Press E or Click to open");
                        HoveredDeviceSummary = entry.Category == DeviceCategory.CardEquipment
                            ? $"{devTitle}  •  {conn}  •  {actions}"
                            : $"{devTitle}  •  {rec.Host}:{rec.Port} ({conn})  •  {actions}";
                        return;
                    }
                }
            }

            HoveredDeviceId = "";
            HoveredWallSwitchId = "";
            if (_lastHoverKey.Length > 0)
            {
                _lastHoverKey = "";
                HoveredDeviceSummary = "";
            }
        }

        private bool IsTextInputFocused()
        {
            var focus = GetViewport()?.GuiGetFocusOwner();
            return focus is LineEdit || focus is TextEdit || focus is SpinBox;
        }
    }
}
