using System;
using BullPen.Core;
using BullPen.Player;
using BullPen.Room;
using Godot;

namespace BullPen.UI
{
    /// <summary>
    /// Interactive 2D blueprint floor-plan canvas with true rotated OBB footprints,
    /// drag-to-move with configurable snap, interactive circular front-handle rotation
    /// at arbitrary angles (fine-tuned to 0.1 / 1 / 5 / 15 / 45 / 90 deg), mouse-wheel
    /// rotation, ghost click-to-place mode, and click-to-teleport in View mode.
    /// </summary>
    public partial class BlueprintCanvas : Control
    {
        public bool EditMode { get; set; } = true;
        public string SelectedId { get; private set; } = "";
        public string PendingPlaceModelKey { get; private set; } = "";
        /// <summary>
        /// When non-empty ("Part180" or "Part180Glass"), the blueprint is in straight-line cubicle wall drawing mode.
        /// </summary>
        public string DrawWallModelKey { get; private set; } = "";
        public bool IsDrawingWall => !string.IsNullOrEmpty(DrawWallModelKey);

        private RoomManager _roomManager;
        private RoomPlayerController _player;

        private string _hoveredId = "";
        private string _overlapWarning = "";
        private double _overlapWarningUntil;

        private enum DragAction { None, MoveBody, RotateHandle }
        private DragAction _dragAction = DragAction.None;
        private Vector2 _dragOffsetWorld;
        private Vector2 _lastMouseLocal;
        private bool _hoveringRotateHandle;

        private float _ghostYaw = 180f;

        // Free-form straight-line cubicle wall drawing state (strictly straight segments & snapped angles)
        private bool _hasDrawStart;
        private Vector2 _drawStartWorld;
        private Vector2 _drawPreviewEnd;
        private float _drawPreviewYaw;
        private float _drawPreviewLength;
        private float _drawPreviewLineAngleDeg;
        private bool _drawStartSnappedWall;
        private bool _drawEndSnappedWall;
        private bool _drawStartSnappedEndpoint;
        private bool _drawEndSnappedEndpoint;

        public event Action<string> SelectionChanged;
        public event Action<string> StatusTextChanged;
        public event Action<BullPen.Devices.PlacedDeviceNode> TeleportRequested;
        public event Action<string> PendingPlacementCompleted;
        public event Action<string> DrawWallModeChanged;

        public void Initialize(RoomManager roomManager, RoomPlayerController player)
        {
            _roomManager = roomManager;
            _player = player;
            MouseFilter = MouseFilterEnum.Stop;
            ClipContents = true;
        }

        public void SetSelectedId(string id)
        {
            SelectedId = id ?? "";
            _roomManager?.UpdateSelectionVisuals(SelectedId, _hoveredId);
            SelectionChanged?.Invoke(SelectedId);
            QueueRedraw();
        }

        public void BeginPendingPlacement(string modelKey)
        {
            CancelDrawWallMode(silent: true);
            PendingPlaceModelKey = modelKey ?? "";
            if (!string.IsNullOrEmpty(PendingPlaceModelKey))
            {
                _dragAction = DragAction.None;
                StatusTextChanged?.Invoke($"Click anywhere on blueprint to place {PendingPlaceModelKey} • Wheel/R to rotate ghost ({_ghostYaw:0.#}°) • Right-click/Esc to cancel.");
            }
            QueueRedraw();
        }

        public void CancelPendingPlacement()
        {
            if (string.IsNullOrEmpty(PendingPlaceModelKey)) return;
            PendingPlaceModelKey = "";
            PendingPlacementCompleted?.Invoke("");
            QueueRedraw();
        }

        public void BeginDrawWallMode(string modelKey = "Part180")
        {
            CancelPendingPlacement();
            _dragAction = DragAction.None;
            DrawWallModelKey = string.IsNullOrWhiteSpace(modelKey) ? "Part180" : modelKey;
            _hasDrawStart = false;
            _drawPreviewLength = 0f;
            string style = DrawWallModelKey == "Part180Glass" ? "Glass-Top Cubicle Wall" : "Cubicle Wall";
            StatusTextChanged?.Invoke($"Draw {style}: Click start point (snaps to walls, partition ends & grid) • 45°/90° straight lines (Shift=15°, Ctrl=90°) • Right-click/Esc finishes.");
            DrawWallModeChanged?.Invoke(DrawWallModelKey);
            QueueRedraw();
        }

        public bool HandleEscapeInDrawMode()
        {
            if (!IsDrawingWall) return false;
            if (_hasDrawStart)
            {
                _hasDrawStart = false;
                _drawPreviewLength = 0f;
                StatusTextChanged?.Invoke("Wall chain finished — click a new start point to draw another straight wall, or Right-click/Esc to exit Draw Mode.");
                QueueRedraw();
                return true;
            }
            CancelDrawWallMode();
            return true;
        }

        public void CancelDrawWallMode(bool silent = false)
        {
            if (string.IsNullOrEmpty(DrawWallModelKey)) return;
            DrawWallModelKey = "";
            _hasDrawStart = false;
            _drawPreviewLength = 0f;
            if (!silent)
                StatusTextChanged?.Invoke("Exited Draw Cubicle Wall mode.");
            DrawWallModeChanged?.Invoke("");
            QueueRedraw();
        }

        public void ShowWarning(string msg, double seconds = 2.0)
        {
            _overlapWarning = msg;
            _overlapWarningUntil = Time.GetTicksMsec() / 1000.0 + seconds;
            StatusTextChanged?.Invoke("⚠ " + msg);
            QueueRedraw();
        }

        public override void _Process(double delta)
        {
            if (!Visible) return;
            if (_overlapWarningUntil > 0 && Time.GetTicksMsec() / 1000.0 > _overlapWarningUntil)
            {
                _overlapWarningUntil = 0;
                _overlapWarning = "";
                QueueRedraw();
            }
        }

        public override void _GuiInput(InputEvent @event)
        {
            if (_roomManager?.Layout == null) return;

            ComputeGeometry(out Rect2 canvasOuter, out Rect2 roomRect, out float scale);
            float hw = _roomManager.Layout.WidthMeters * 0.5f;
            float hd = _roomManager.Layout.DepthMeters * 0.5f;

            if (@event is InputEventMouseMotion mm)
            {
                _lastMouseLocal = mm.Position;
                HandleMouseMotion(mm, roomRect, scale, hw, hd);
                AcceptEvent();
            }
            else if (@event is InputEventMouseButton mb)
            {
                _lastMouseLocal = mb.Position;
                HandleMouseButton(mb, roomRect, scale, hw, hd);
                AcceptEvent();
            }
        }

        private void HandleMouseMotion(InputEventMouseMotion mm, Rect2 roomRect, float scale, float hw, float hd)
        {
            Vector2 worldXZ = MapToWorld(mm.Position, hw, hd, roomRect);

            if (!EditMode)
            {
                _hoveredId = HitTestDevice(worldXZ);
                _roomManager.UpdateSelectionVisuals(SelectedId, _hoveredId);
                if (!string.IsNullOrEmpty(_hoveredId))
                {
                    var rec = _roomManager.FindRecord(_hoveredId);
                    var entry = DeviceCatalog.GetOrDefault(rec?.ModelKey);
                    var node = _roomManager.FindNode(_hoveredId);
                    string conn = node != null && node.IsConnected ? "CONNECTED" : "Offline";
                    StatusTextChanged?.Invoke($"{entry.DisplayName} [{rec?.Label}] ({rec?.Host}:{rec?.Port} • {conn}) — Click to teleport in front of this unit.");
                }
                else
                {
                    StatusTextChanged?.Invoke("View Mode: Click any terminal or printer on the floor plan to teleport in front of it.");
                }
                QueueRedraw();
                return;
            }

            if (IsDrawingWall)
            {
                UpdateDrawWallPreview(worldXZ, hw, hd, mm.ShiftPressed, mm.CtrlPressed);
                string style = DrawWallModelKey == "Part180Glass" ? "Glass Wall" : "Cubicle Wall";
                if (!_hasDrawStart)
                {
                    string snapTag = _drawStartSnappedEndpoint ? " [CORNER SNAP]" : (_drawStartSnappedWall ? " [WALL ATTACH]" : "");
                    StatusTextChanged?.Invoke($"Draw {style}: Click start at ({_drawPreviewEnd.X:0.00}m, {_drawPreviewEnd.Y:0.00}m){snapTag} • Right-click/Esc to exit.");
                }
                else
                {
                    string snapTag = _drawEndSnappedEndpoint ? " [CORNER]" : (_drawEndSnappedWall ? " [WALL ATTACH]" : "");
                    string angleHint = mm.CtrlPressed ? "90° lock" : (mm.ShiftPressed ? "15° step" : "45° step");
                    StatusTextChanged?.Invoke($"Draw {style}: {_drawPreviewLength:0.00}m @ {_drawPreviewLineAngleDeg:0.#}°{snapTag} ({angleHint}) • Click to place & chain • Right-click/Esc ends chain.");
                }
                QueueRedraw();
                return;
            }

            if (_dragAction == DragAction.MoveBody && !string.IsNullOrEmpty(SelectedId))
            {
                var rec = _roomManager.FindRecord(SelectedId);
                if (rec == null) return;
                var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                float effW = rec.EffectiveWidth(entry);

                float snap = mm.ShiftPressed ? 0.05f : _roomManager.Layout.GridSnapMeters;
                float targetX = worldXZ.X + _dragOffsetWorld.X;
                float targetZ = worldXZ.Y + _dragOffsetWorld.Y;
                targetX = Mathf.Round(targetX / snap) * snap;
                targetZ = Mathf.Round(targetZ / snap) * snap;

                bool wallAttached = false;
                if (entry.Category == DeviceCategory.Partition || entry.ModelType == DeviceModelType.WallSconce)
                {
                    wallAttached = Obb2D.SnapFlushToRoomWalls(
                        ref targetX, ref targetZ, effW, entry.DepthMeters, rec.YawDegrees, hw, hd,
                        snapThreshold: mm.ShiftPressed ? 0.12f : 0.28f);
                }
                else
                {
                    Obb2D.ClampInsideRoom(ref targetX, ref targetZ, effW, entry.DepthMeters, rec.YawDegrees, hw, hd, entry.WallMarginMeters);
                }

                _roomManager.MoveDevice(rec.Id, targetX, targetZ, checkOverlap: false, save: false);
                bool overlaps = _roomManager.WouldOverlapAny(rec.Id, entry, rec.PosX, rec.PosZ, rec.YawDegrees, rec.CustomLengthMeters);
                string wallTag = wallAttached ? " [WALL ATTACHED]" : "";
                if (overlaps)
                    StatusTextChanged?.Invoke($"Moving [{rec.Label}] → X: {rec.PosX:0.00}m, Z: {rec.PosZ:0.00}m{wallTag}  •  ⚠ OVERLAP (flagged red)");
                else
                    StatusTextChanged?.Invoke($"Moving [{rec.Label}] → X: {rec.PosX:0.00}m, Z: {rec.PosZ:0.00}m{wallTag}  (Shift = fine 0.05m snap)");
                QueueRedraw();
                return;
            }

            if (_dragAction == DragAction.RotateHandle && !string.IsNullOrEmpty(SelectedId))
            {
                var rec = _roomManager.FindRecord(SelectedId);
                if (rec == null) return;

                Vector2 delta = worldXZ - new Vector2(rec.PosX, rec.PosZ);
                if (delta.LengthSquared() > 0.002f)
                {
                    // Compass angle: 0° = North (-Z), 90° = East (+X), 180° = South (+Z), 270° = West (-X)
                    float rawYaw = Obb2D.NormalizeYaw(Mathf.RadToDeg(Mathf.Atan2(delta.X, -delta.Y)));
                    float step = mm.AltPressed ? 0.1f : (mm.ShiftPressed ? 1.0f : _roomManager.Layout.RotationStepDegrees);
                    float snappedYaw = Obb2D.NormalizeYaw(Mathf.Round(rawYaw / step) * step);

                    // Magnetic snap to cardinal grid lines (0/90/180/270) when enabled and not holding Alt/Shift
                    bool snappedCardinal = false;
                    if (_roomManager.Layout.SnapToGridLines && !mm.AltPressed && !mm.ShiftPressed)
                    {
                        float nearestCard = RoomManager.NearestCardinalAngle(rawYaw);
                        float diff = Mathf.Abs(Mathf.Wrap(rawYaw - nearestCard, -180f, 180f));
                        if (diff <= 4.0f)
                        {
                            snappedYaw = nearestCard;
                            snappedCardinal = true;
                        }
                    }
                    snappedYaw = Obb2D.NormalizeYaw(Mathf.Round(snappedYaw * 10f) * 0.1f);

                    _roomManager.RotateDevice(rec.Id, snappedYaw, checkOverlap: false, save: false);
                    var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                    bool overlaps = _roomManager.WouldOverlapAny(rec.Id, entry, rec.PosX, rec.PosZ, rec.YawDegrees, rec.CustomLengthMeters);
                    string cardTag = snappedCardinal ? " [GRID LINE]" : "";
                    string warnTag = overlaps ? "  •  ⚠ OVERLAP (flagged red)" : "";
                    StatusTextChanged?.Invoke($"Rotating [{rec.Label}] → {snappedYaw:0.#}°{cardTag}{warnTag}  (Step: {step:0.#}° • Shift = 1° • Alt = 0.1°)");
                }
                QueueRedraw();
                return;
            }

            // Hover inspection
            _hoveringRotateHandle = IsPointOnRotateHandle(mm.Position, roomRect, scale, hw, hd);
            _hoveredId = _hoveringRotateHandle ? SelectedId : HitTestDevice(worldXZ);
            _roomManager.UpdateSelectionVisuals(SelectedId, _hoveredId);

            if (!string.IsNullOrEmpty(PendingPlaceModelKey))
            {
                StatusTextChanged?.Invoke($"Placing {PendingPlaceModelKey} at ({worldXZ.X:0.0}m, {worldXZ.Y:0.0}m) • Yaw {_ghostYaw:0.#}° • Wheel/R to rotate • Right-click to cancel.");
            }
            else if (_hoveringRotateHandle)
            {
                StatusTextChanged?.Invoke("Drag rotation handle to rotate freely • Hold Shift for 1° steps • Hold Alt for 0.1° precision.");
            }
            else if (!string.IsNullOrEmpty(_hoveredId))
            {
                var rec = _roomManager.FindRecord(_hoveredId);
                var entry = DeviceCatalog.GetOrDefault(rec?.ModelKey);
                var node = _roomManager.FindNode(_hoveredId);
                string conn = node != null && node.IsConnected ? "CONNECTED" : "Offline";
                StatusTextChanged?.Invoke($"{entry.DisplayName} [{rec?.Label}] • {rec?.Host}:{rec?.Port} ({conn}) • Yaw {rec?.YawDegrees:0.#}° — Drag to move • Wheel/Right-click rotate.");
            }
            else
            {
                StatusTextChanged?.Invoke($"Edit Mode: Drag to move (snap {_roomManager.Layout.GridSnapMeters:0.##}m) • Drag front ring handle or Wheel to rotate ({_roomManager.Layout.RotationStepDegrees:0.#}° step).");
            }
            QueueRedraw();
        }

        private void HandleMouseButton(InputEventMouseButton mb, Rect2 roomRect, float scale, float hw, float hd)
        {
            Vector2 worldXZ = MapToWorld(mb.Position, hw, hd, roomRect);

            if (!EditMode)
            {
                if (mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                {
                    string hit = HitTestDevice(worldXZ);
                    if (!string.IsNullOrEmpty(hit))
                    {
                        var node = _roomManager.FindNode(hit);
                        if (node != null)
                        {
                            SetSelectedId(hit);
                            TeleportRequested?.Invoke(node);
                        }
                    }
                }
                return;
            }

            // Free-form straight-line cubicle wall drawing mode
            if (IsDrawingWall)
            {
                if (mb.Pressed && mb.ButtonIndex == MouseButton.Right)
                {
                    if (_hasDrawStart)
                    {
                        _hasDrawStart = false;
                        _drawPreviewLength = 0f;
                        StatusTextChanged?.Invoke("Wall chain finished — click a new start point, or Right-click again / Esc to exit Draw Mode.");
                    }
                    else
                    {
                        CancelDrawWallMode();
                    }
                    QueueRedraw();
                    return;
                }
                if (mb.Pressed && mb.ButtonIndex == MouseButton.Left && roomRect.HasPoint(mb.Position))
                {
                    UpdateDrawWallPreview(worldXZ, hw, hd, mb.ShiftPressed, mb.CtrlPressed);
                    if (!_hasDrawStart)
                    {
                        _drawStartWorld = _drawPreviewEnd;
                        _hasDrawStart = true;
                        _drawPreviewLength = 0f;
                        QueueRedraw();
                        return;
                    }

                    if (_drawPreviewLength < 0.30f)
                    {
                        ShowWarning("Wall segment too short (minimum 0.30m).", 1.2);
                        return;
                    }

                    var wallEntry = DeviceCatalog.GetOrDefault(DrawWallModelKey);
                    Vector2 mid = (_drawStartWorld + _drawPreviewEnd) * 0.5f;
                    float cx = mid.X;
                    float cz = mid.Y;
                    Obb2D.ClampInsideRoom(ref cx, ref cz, _drawPreviewLength, wallEntry.DepthMeters, _drawPreviewYaw, hw, hd, 0.0f);

                    if (_roomManager.WouldOverlapAny("", wallEntry, cx, cz, _drawPreviewYaw, _drawPreviewLength))
                    {
                        ShowWarning("Cannot draw wall here — overlaps existing equipment.", 1.5);
                        return;
                    }

                    var placed = _roomManager.AddDevice(
                        DrawWallModelKey,
                        cx,
                        cz,
                        _drawPreviewYaw,
                        findClearIfBlocked: false,
                        customLengthMeters: _drawPreviewLength);

                    if (placed != null)
                    {
                        SetSelectedId(placed.Id);
                        // Chain seamlessly from the end point so the user can draw L-shapes / U-bays / multi-wall cubicles
                        _drawStartWorld = _drawPreviewEnd;
                        _drawPreviewLength = 0f;
                        StatusTextChanged?.Invoke($"Placed straight wall ({placed.CustomLengthMeters:0.00}m) — click next corner to chain, or Right-click/Esc to finish.");
                    }
                    QueueRedraw();
                    return;
                }
                return;
            }

            // Ghost placement mode
            if (!string.IsNullOrEmpty(PendingPlaceModelKey))
            {
                if (mb.Pressed && mb.ButtonIndex == MouseButton.Left && roomRect.HasPoint(mb.Position))
                {
                    var entry = DeviceCatalog.GetOrDefault(PendingPlaceModelKey);
                    float snap = mb.ShiftPressed ? 0.05f : _roomManager.Layout.GridSnapMeters;
                    float px = Mathf.Round(worldXZ.X / snap) * snap;
                    float pz = Mathf.Round(worldXZ.Y / snap) * snap;
                    if (entry.Category == DeviceCategory.Partition || entry.ModelType == DeviceModelType.WallSconce)
                        Obb2D.SnapFlushToRoomWalls(ref px, ref pz, entry.WidthMeters, entry.DepthMeters, _ghostYaw, hw, hd, snapThreshold: mb.ShiftPressed ? 0.12f : 0.28f);
                    else
                        Obb2D.ClampInsideRoom(ref px, ref pz, entry.WidthMeters, entry.DepthMeters, _ghostYaw, hw, hd, entry.WallMarginMeters);

                    if (_roomManager.WouldOverlapAny("", entry, px, pz, _ghostYaw))
                    {
                        ShowWarning("Cannot place here — overlaps an existing unit.", 1.5);
                        return;
                    }

                    var placed = _roomManager.AddDevice(PendingPlaceModelKey, px, pz, _ghostYaw, findClearIfBlocked: false);
                    if (placed != null)
                    {
                        SetSelectedId(placed.Id);
                        if (!mb.ShiftPressed)
                        {
                            PendingPlaceModelKey = "";
                            PendingPlacementCompleted?.Invoke(placed.Id);
                        }
                    }
                    QueueRedraw();
                    return;
                }
                else if (mb.Pressed && mb.ButtonIndex == MouseButton.Right)
                {
                    CancelPendingPlacement();
                    return;
                }
                else if (mb.Pressed && (mb.ButtonIndex == MouseButton.WheelUp || mb.ButtonIndex == MouseButton.WheelDown))
                {
                    float step = mb.AltPressed ? 0.1f : (mb.ShiftPressed ? 1f : _roomManager.Layout.RotationStepDegrees);
                    float dir = mb.ButtonIndex == MouseButton.WheelUp ? -1f : 1f;
                    _ghostYaw = RoomManager.StepSnapAngle(_ghostYaw, dir, step, _roomManager.Layout.SnapToGridLines && !mb.AltPressed);
                    QueueRedraw();
                    return;
                }
            }

            // Mouse wheel rotation on hovered or selected item
            if (mb.Pressed && (mb.ButtonIndex == MouseButton.WheelUp || mb.ButtonIndex == MouseButton.WheelDown))
            {
                string targetId = !string.IsNullOrEmpty(_hoveredId) ? _hoveredId : SelectedId;
                if (!string.IsNullOrEmpty(targetId))
                {
                    var rec = _roomManager.FindRecord(targetId);
                    if (rec != null)
                    {
                        float step = mb.AltPressed ? 0.1f : (mb.ShiftPressed ? 1.0f : _roomManager.Layout.RotationStepDegrees);
                        float dir = mb.ButtonIndex == MouseButton.WheelUp ? -1f : 1f;
                        float nextYaw = RoomManager.StepSnapAngle(rec.YawDegrees, dir, step, _roomManager.Layout.SnapToGridLines && !mb.AltPressed);
                        _roomManager.RotateDevice(rec.Id, nextYaw, checkOverlap: false, save: true);
                        SetSelectedId(rec.Id);
                        var rotEntry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                        if (_roomManager.WouldOverlapAny(rec.Id, rotEntry, rec.PosX, rec.PosZ, rec.YawDegrees, rec.CustomLengthMeters))
                            StatusTextChanged?.Invoke($"Rotated [{rec.Label}] → {nextYaw:0.#}°  •  ⚠ OVERLAP (flagged red)");
                        QueueRedraw();
                    }
                }
                return;
            }

            // Left-click: rotate handle or select/drag body
            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed)
                {
                    if (IsPointOnRotateHandle(mb.Position, roomRect, scale, hw, hd) && !string.IsNullOrEmpty(SelectedId))
                    {
                        _dragAction = DragAction.RotateHandle;
                        QueueRedraw();
                        return;
                    }

                    string hit = HitTestDevice(worldXZ);
                    SetSelectedId(hit);
                    if (!string.IsNullOrEmpty(hit))
                    {
                        var rec = _roomManager.FindRecord(hit);
                        if (rec != null)
                        {
                            _dragOffsetWorld = new Vector2(rec.PosX - worldXZ.X, rec.PosZ - worldXZ.Y);
                            _dragAction = DragAction.MoveBody;
                        }
                    }
                    else
                    {
                        _dragAction = DragAction.None;
                    }
                }
                else
                {
                    if (_dragAction != DragAction.None)
                    {
                        _dragAction = DragAction.None;
                        _roomManager.SaveActiveLayout();
                    }
                }
                QueueRedraw();
                return;
            }

            // Right-click: quick rotate CW by current rotation step (snapping cleanly to step multiples)
            if (mb.Pressed && mb.ButtonIndex == MouseButton.Right)
            {
                string hit = HitTestDevice(worldXZ);
                if (!string.IsNullOrEmpty(hit))
                {
                    SetSelectedId(hit);
                    var rec = _roomManager.FindRecord(hit);
                    if (rec != null)
                    {
                        float step = mb.AltPressed ? 0.1f : (mb.ShiftPressed ? 1.0f : _roomManager.Layout.RotationStepDegrees);
                        float nextYaw = RoomManager.StepSnapAngle(rec.YawDegrees, 1f, step, _roomManager.Layout.SnapToGridLines && !mb.AltPressed);
                        if (!_roomManager.RotateDevice(rec.Id, nextYaw, checkOverlap: true, save: true))
                            ShowWarning($"Cannot rotate to {nextYaw:0.#}° — overlaps neighbor.", 1.5);
                    }
                }
                QueueRedraw();
            }
        }

        public void RotateGhostStep(float deltaDeg)
        {
            _ghostYaw = Obb2D.NormalizeYaw(_ghostYaw + deltaDeg);
            QueueRedraw();
        }

        public override void _Draw()
        {
            var font = ThemeDB.FallbackFont;
            ComputeGeometry(out Rect2 canvasOuter, out Rect2 roomRect, out float scale);

            // Outer navy blueprint backdrop
            DrawRect(canvasOuter, new Color(0.04f, 0.09f, 0.17f, 0.98f));
            DrawRect(canvasOuter, EditMode ? new Color(0.95f, 0.68f, 0.22f, 0.90f) : new Color(0.28f, 0.56f, 0.85f, 0.85f), filled: false, width: 2f);

            if (_roomManager?.Layout == null) return;

            float w = _roomManager.Layout.WidthMeters;
            float d = _roomManager.Layout.DepthMeters;
            float hw = w * 0.5f;
            float hd = d * 0.5f;

            // Interior raised floor fill
            DrawRect(roomRect, new Color(0.06f, 0.14f, 0.26f, 1.0f));

            // 1m subtle grid + 2m major blueprint grid
            var fineGrid = new Color(0.11f, 0.24f, 0.40f, 0.35f);
            var majorGrid = new Color(0.16f, 0.34f, 0.54f, 0.60f);

            for (float wx = -Mathf.Floor(hw); wx <= hw; wx += 1f)
            {
                float px = WorldToMapX(wx, hw, roomRect);
                bool major = Mathf.RoundToInt(wx) % 2 == 0;
                DrawLine(new Vector2(px, roomRect.Position.Y), new Vector2(px, roomRect.End.Y), major ? majorGrid : fineGrid, 1f);
            }
            for (float wz = -Mathf.Floor(hd); wz <= hd; wz += 1f)
            {
                float py = WorldToMapY(wz, hd, roomRect);
                bool major = Mathf.RoundToInt(wz) % 2 == 0;
                DrawLine(new Vector2(roomRect.Position.X, py), new Vector2(roomRect.End.X, py), major ? majorGrid : fineGrid, 1f);
            }

            // Perimeter walls + South observation glass highlight
            DrawRect(roomRect, new Color(0.45f, 0.72f, 0.98f, 0.95f), filled: false, width: 2.5f);
            DrawLine(
                new Vector2(roomRect.Position.X + 2f, roomRect.End.Y - 1f),
                new Vector2(roomRect.End.X - 2f, roomRect.End.Y - 1f),
                new Color(0.25f, 0.88f, 0.95f, 0.95f), 4f);

            // Exit door marker on South wall (+Z)
            Vector2 exitCenter = WorldToMap(new Vector2(0f, hd - 0.18f), hw, hd, roomRect);
            var exitRect = new Rect2(exitCenter.X - Mathf.Max(22f, 0.7f * scale), exitCenter.Y - 8f, Mathf.Max(44f, 1.4f * scale), 16f);
            DrawRect(exitRect, new Color(0.75f, 0.22f, 0.22f, 0.90f));
            DrawString(font, new Vector2(exitRect.Position.X, exitRect.Position.Y + 12f), "EXIT", HorizontalAlignment.Center, exitRect.Size.X, 11, Colors.White);

            // Compass labels
            var compCol = new Color(0.58f, 0.82f, 1.0f);
            DrawString(font, new Vector2(roomRect.Position.X, roomRect.Position.Y - 7f), $"NORTH  ({w:0.#}m wide)", HorizontalAlignment.Center, roomRect.Size.X, 12, compCol);
            DrawString(font, new Vector2(roomRect.Position.X, roomRect.End.Y + 16f), "SOUTH  (Observation Glass Wall • Exit Door)", HorizontalAlignment.Center, roomRect.Size.X, 12, compCol);
            DrawString(font, new Vector2(roomRect.Position.X - 18f, roomRect.Position.Y + roomRect.Size.Y * 0.5f + 4f), "W", HorizontalAlignment.Center, 16f, 12, compCol);
            DrawString(font, new Vector2(roomRect.End.X + 4f, roomRect.Position.Y + roomRect.Size.Y * 0.5f + 4f), "E", HorizontalAlignment.Center, 16f, 12, compCol);

            // Draw subtle grid-line alignment crosshairs for selected device when squared to cardinal axes
            if (EditMode && !string.IsNullOrEmpty(SelectedId))
            {
                var selRec = _roomManager.FindRecord(SelectedId);
                if (selRec != null)
                {
                    Vector2 cMap = WorldToMap(new Vector2(selRec.PosX, selRec.PosZ), hw, hd, roomRect);
                    float nearestCard = RoomManager.NearestCardinalAngle(selRec.YawDegrees);
                    bool onCardinal = Mathf.Abs(Mathf.Wrap(selRec.YawDegrees - nearestCard, -180f, 180f)) <= 0.05f;
                    if (onCardinal)
                    {
                        var guideCol = new Color(0.22f, 0.96f, 1.0f, _dragAction != DragAction.None ? 0.55f : 0.22f);
                        DrawLine(new Vector2(cMap.X, roomRect.Position.Y), new Vector2(cMap.X, roomRect.End.Y), guideCol, 1.25f);
                        DrawLine(new Vector2(roomRect.Position.X, cMap.Y), new Vector2(roomRect.End.X, cMap.Y), guideCol, 1.25f);
                    }
                }
            }

            // Draw cubicle partitions first (underneath equipment) so devices placed inside cubicles render cleanly on top
            foreach (var rec in _roomManager.Layout.Devices)
            {
                if (DeviceCatalog.GetOrDefault(rec.ModelKey).Category != DeviceCategory.Partition) continue;
                bool sel = EditMode && string.Equals(rec.Id, SelectedId, StringComparison.OrdinalIgnoreCase);
                bool hov = string.Equals(rec.Id, _hoveredId, StringComparison.OrdinalIgnoreCase);
                DrawDeviceObb(font, rec, sel, hov, hw, hd, roomRect, scale);
            }
            foreach (var rec in _roomManager.Layout.Devices)
            {
                if (DeviceCatalog.GetOrDefault(rec.ModelKey).Category == DeviceCategory.Partition) continue;
                bool sel = EditMode && string.Equals(rec.Id, SelectedId, StringComparison.OrdinalIgnoreCase);
                bool hov = string.Equals(rec.Id, _hoveredId, StringComparison.OrdinalIgnoreCase);
                DrawDeviceObb(font, rec, sel, hov, hw, hd, roomRect, scale);
            }

            // Draw rotation handle for selected item in Edit Mode (hidden while drawing walls)
            if (EditMode && !IsDrawingWall && !string.IsNullOrEmpty(SelectedId))
            {
                var selRec = _roomManager.FindRecord(SelectedId);
                if (selRec != null)
                    DrawRotationHandle(font, selRec, hw, hd, roomRect, scale);
            }

            // Draw ghost preview in Click-to-Place mode
            if (EditMode && !string.IsNullOrEmpty(PendingPlaceModelKey) && roomRect.HasPoint(_lastMouseLocal))
            {
                DrawGhostPreview(font, _lastMouseLocal, hw, hd, roomRect, scale);
            }

            // Draw straight-line cubicle wall preview in Draw Wall mode
            if (EditMode && IsDrawingWall)
            {
                DrawWallToolPreview(font, hw, hd, roomRect, scale);
            }

            // Draw live player position & facing wedge ("YOU")
            if (_player != null)
            {
                Vector2 pMap = WorldToMap(new Vector2(_player.Position.X, _player.Position.Z), hw, hd, roomRect);
                Vector3 fwd3 = -_player.GlobalTransform.Basis.Z;
                Vector2 fwd2 = new Vector2(fwd3.X, fwd3.Z);
                if (fwd2.LengthSquared() > 0.001f) fwd2 = fwd2.Normalized();
                Vector2 tip = pMap + fwd2 * 16f;
                DrawLine(pMap, tip, new Color(0.35f, 1.0f, 0.95f), 2.5f);
                DrawCircle(tip, 3.5f, new Color(0.35f, 1.0f, 0.95f));
                DrawCircle(pMap, 6.5f, new Color(0.20f, 1.0f, 0.45f));
                DrawArc(pMap, 6.5f, 0f, Mathf.Tau, 16, Colors.Black, 1.5f);
                DrawString(font, new Vector2(pMap.X - 20f, pMap.Y + 18f), "YOU", HorizontalAlignment.Center, 40f, 11, Colors.White);
            }

            // Overlap notice toast inside canvas top-left
            if (!string.IsNullOrEmpty(_overlapWarning))
            {
                var warnRect = new Rect2(canvasOuter.Position.X + 12f, canvasOuter.Position.Y + 12f, Mathf.Min(460f, canvasOuter.Size.X - 24f), 28f);
                DrawRect(warnRect, new Color(0.55f, 0.12f, 0.12f, 0.94f));
                DrawRect(warnRect, new Color(1.0f, 0.45f, 0.40f), filled: false, width: 1.5f);
                DrawString(font, new Vector2(warnRect.Position.X + 10f, warnRect.Position.Y + 19f), "⚠  " + _overlapWarning, HorizontalAlignment.Left, warnRect.Size.X - 16f, 12, Colors.White);
            }
        }

        private void DrawDeviceObb(Font font, PlacedDeviceRecord rec, bool selected, bool hovered, float hw, float hd, Rect2 roomRect, float scale)
        {
            var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
            bool isPartition = entry.Category == DeviceCategory.Partition;
            bool overlapping = _roomManager.WouldOverlapAny(rec.Id, entry, rec.PosX, rec.PosZ, rec.YawDegrees, rec.CustomLengthMeters);
            Color overlapFill = new Color(0.92f, 0.16f, 0.16f, 0.88f);
            Color overlapBorder = new Color(1.0f, 0.24f, 0.20f, 1.0f);

            // Composite hollow cubicle (3-wall bay / 2-wall L-corner): draw subtle interior tint + crisp wall segments
            if (entry.FootprintParts != null && entry.FootprintParts.Length > 0)
            {
                var outerObb = new Obb2D(rec.PosX, rec.PosZ, entry.WidthMeters, entry.DepthMeters, rec.YawDegrees);
                Span<Vector2> outerW = stackalloc Vector2[4];
                outerObb.GetCorners(outerW);
                var outerPoly = new Vector2[4];
                for (int i = 0; i < 4; i++) outerPoly[i] = WorldToMap(outerW[i], hw, hd, roomRect);
                Color floorTint = overlapping
                    ? new Color(0.95f, 0.18f, 0.18f, 0.16f)
                    : new Color(entry.MapColor.R, entry.MapColor.G, entry.MapColor.B, selected ? 0.16f : 0.07f);
                DrawColoredPolygon(outerPoly, floorTint);

                var segs = new System.Collections.Generic.List<Obb2D>(4);
                entry.GetWorldObbs(rec.PosX, rec.PosZ, rec.YawDegrees, segs, rec.CustomLengthMeters);
                Span<Vector2> segW = stackalloc Vector2[4];
                var segPoly = new Vector2[4];
                for (int s = 0; s < segs.Count; s++)
                {
                    segs[s].GetCorners(segW);
                    for (int i = 0; i < 4; i++) segPoly[i] = WorldToMap(segW[i], hw, hd, roomRect);
                    if (overlapping || selected || hovered)
                    {
                        Color haloCol = overlapping
                            ? overlapBorder
                            : (selected ? new Color(1.0f, 0.78f, 0.18f, 0.95f) : new Color(1f, 1f, 1f, 0.85f));
                        for (int i = 0; i < 4; i++)
                            DrawLine(segPoly[i], segPoly[(i + 1) % 4], haloCol, (overlapping || selected) ? 4.5f : 3.0f);
                    }
                    DrawColoredPolygon(segPoly, overlapping ? overlapFill : entry.MapColor);
                    for (int i = 0; i < 4; i++)
                        DrawLine(segPoly[i], segPoly[(i + 1) % 4], overlapping ? overlapBorder : new Color(0.08f, 0.12f, 0.18f, 0.95f), 1.5f);
                }
                return;
            }

            var obb = new Obb2D(rec.PosX, rec.PosZ, rec.EffectiveWidth(entry), entry.DepthMeters, rec.YawDegrees);
            Span<Vector2> cornersW = stackalloc Vector2[4];
            obb.GetCorners(cornersW);

            var poly = new Vector2[4];
            for (int i = 0; i < 4; i++)
                poly[i] = WorldToMap(cornersW[i], hw, hd, roomRect);

            if (overlapping || selected || hovered)
            {
                Color haloCol = overlapping
                    ? overlapBorder
                    : (selected ? new Color(1.0f, 0.78f, 0.18f, 0.95f) : new Color(1f, 1f, 1f, 0.85f));
                for (int i = 0; i < 4; i++)
                    DrawLine(poly[i], poly[(i + 1) % 4], haloCol, (overlapping || selected) ? 5.0f : 3.5f);
            }

            DrawColoredPolygon(poly, overlapping ? overlapFill : entry.MapColor);
            for (int i = 0; i < 4; i++)
                DrawLine(poly[i], poly[(i + 1) % 4], overlapping ? overlapBorder : new Color(0.05f, 0.09f, 0.14f, 0.95f), 1.5f);

            if (isPartition) return;

            // Bright Front-Face Edge Bar + outward facing arrow (corners[0]..corners[1] is the +Z local front edge!)
            Vector2 fA = poly[0];
            Vector2 fB = poly[1];
            Vector2 fMid = (fA + fB) * 0.5f;
            Vector2 fwdScreen = Obb2D.GetForwardXZ(rec.YawDegrees);
            Color frontCol = selected ? new Color(1.0f, 0.88f, 0.22f, 1.0f) : new Color(0.22f, 0.96f, 1.0f, 0.95f);
            DrawLine(fA, fB, frontCol, 3.5f);
            DrawLine(fMid, fMid + fwdScreen * 8f, frontCol, 2.5f);

            // Centered Label & Model tag
            Vector2 center = WorldToMap(new Vector2(rec.PosX, rec.PosZ), hw, hd, roomRect);
            bool lightFill = (entry.MapColor.R * 0.3f + entry.MapColor.G * 0.6f + entry.MapColor.B * 0.1f) > 0.65f;
            Color txtCol = lightFill ? new Color(0.08f, 0.10f, 0.14f) : Colors.White;

            string mainTxt = string.IsNullOrWhiteSpace(rec.Label) ? entry.ShortLabel : rec.Label;
            DrawString(font, new Vector2(center.X - 38f, center.Y + 3f), mainTxt, HorizontalAlignment.Center, 76f, 11, txtCol);
            if (entry.WidthMeters * scale > 34f)
            {
                DrawString(font, new Vector2(center.X - 38f, center.Y + 14f), $"{entry.ShortLabel} {rec.YawDegrees:0.#}°", HorizontalAlignment.Center, 76f, 9, txtCol);
            }

            // Live TCP/IP connection status dot
            var node = _roomManager.FindNode(rec.Id);
            if (node != null)
            {
                Color dotCol = node.IsConnected
                    ? new Color(0.22f, 0.96f, 0.42f)
                    : (node.IsConnecting ? new Color(1.0f, 0.72f, 0.16f) : new Color(0.32f, 0.36f, 0.42f));
                Vector2 dotPos = poly[2].Lerp(center, 0.28f);
                DrawCircle(dotPos, 4.0f, dotCol);
                DrawArc(dotPos, 4.0f, 0f, Mathf.Tau, 12, Colors.Black, 1.0f);
            }
        }

        private void DrawRotationHandle(Font font, PlacedDeviceRecord rec, float hw, float hd, Rect2 roomRect, float scale)
        {
            var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
            Vector2 centerMap = WorldToMap(new Vector2(rec.PosX, rec.PosZ), hw, hd, roomRect);
            Vector2 fwd = Obb2D.GetForwardXZ(rec.YawDegrees);
            float effW = rec.EffectiveWidth(entry);
            float handleRadiusPx = Mathf.Max(32f, Mathf.Max(effW, entry.DepthMeters) * 0.5f * scale + 18f);
            Vector2 handlePos = centerMap + fwd * handleRadiusPx;

            // Subtle orbit ring + stem + draggable gold knob
            DrawArc(centerMap, handleRadiusPx, 0f, Mathf.Tau, 48, new Color(1.0f, 0.78f, 0.22f, 0.35f), 1.5f);
            DrawLine(centerMap, handlePos, new Color(1.0f, 0.82f, 0.28f, 0.90f), 2.0f);

            float knobR = _hoveringRotateHandle || _dragAction == DragAction.RotateHandle ? 8.5f : 6.5f;
            DrawCircle(handlePos, knobR, new Color(1.0f, 0.72f, 0.14f));
            DrawArc(handlePos, knobR, 0f, Mathf.Tau, 16, Colors.Black, 1.5f);

            if (_dragAction == DragAction.RotateHandle || _hoveringRotateHandle)
            {
                string degTxt = $"{rec.YawDegrees:0.#}°";
                DrawString(font, new Vector2(handlePos.X - 24f, handlePos.Y - 14f), degTxt, HorizontalAlignment.Center, 48f, 12, new Color(1.0f, 0.92f, 0.45f));
            }
        }

        private void DrawGhostPreview(Font font, Vector2 mousePos, float hw, float hd, Rect2 roomRect, float scale)
        {
            var entry = DeviceCatalog.GetOrDefault(PendingPlaceModelKey);
            Vector2 worldXZ = MapToWorld(mousePos, hw, hd, roomRect);
            float snap = Input.IsKeyPressed(Key.Shift) ? 0.05f : _roomManager.Layout.GridSnapMeters;
            float px = Mathf.Round(worldXZ.X / snap) * snap;
            float pz = Mathf.Round(worldXZ.Y / snap) * snap;
            if (entry.Category == DeviceCategory.Partition || entry.ModelType == DeviceModelType.WallSconce)
                Obb2D.SnapFlushToRoomWalls(ref px, ref pz, entry.WidthMeters, entry.DepthMeters, _ghostYaw, hw, hd, snapThreshold: Input.IsKeyPressed(Key.Shift) ? 0.12f : 0.28f);
            else
                Obb2D.ClampInsideRoom(ref px, ref pz, entry.WidthMeters, entry.DepthMeters, _ghostYaw, hw, hd, entry.WallMarginMeters);

            bool blocked = _roomManager.WouldOverlapAny("", entry, px, pz, _ghostYaw);
            Color fill = blocked ? new Color(0.90f, 0.22f, 0.22f, 0.45f) : new Color(0.25f, 0.88f, 0.65f, 0.45f);
            Color edge = blocked ? new Color(1.0f, 0.35f, 0.35f, 0.95f) : new Color(0.35f, 1.0f, 0.85f, 0.95f);

            var segs = new System.Collections.Generic.List<Obb2D>(4);
            entry.GetWorldObbs(px, pz, _ghostYaw, segs);
            Span<Vector2> cornersW = stackalloc Vector2[4];
            var poly = new Vector2[4];
            for (int s = 0; s < segs.Count; s++)
            {
                segs[s].GetCorners(cornersW);
                for (int i = 0; i < 4; i++)
                    poly[i] = WorldToMap(cornersW[i], hw, hd, roomRect);
                DrawColoredPolygon(poly, fill);
                for (int i = 0; i < 4; i++)
                    DrawLine(poly[i], poly[(i + 1) % 4], edge, 2f);
                if (segs.Count == 1)
                    DrawLine(poly[0], poly[1], Colors.Yellow, 3f);
            }

            Vector2 center = WorldToMap(new Vector2(px, pz), hw, hd, roomRect);
            DrawString(font, new Vector2(center.X - 45f, center.Y + 4f), $"{entry.ShortLabel} {_ghostYaw:0.#}°", HorizontalAlignment.Center, 90f, 11, Colors.White);
        }

        private void UpdateDrawWallPreview(Vector2 worldXZ, float hw, float hd, bool shiftPressed, bool ctrlPressed)
        {
            if (!_hasDrawStart)
            {
                _drawPreviewEnd = SnapDrawPoint(worldXZ, hw, hd, shiftPressed, out _drawStartSnappedWall, out _drawStartSnappedEndpoint);
                _drawPreviewLength = 0f;
                return;
            }

            Vector2 delta = worldXZ - _drawStartWorld;
            float rawDist = delta.Length();
            if (rawDist < 0.05f)
            {
                _drawPreviewEnd = _drawStartWorld;
                _drawPreviewLength = 0f;
                _drawEndSnappedWall = false;
                _drawEndSnappedEndpoint = false;
                return;
            }

            // Strictly straight lines constrained to clean angle increments (45° default, 15° Shift, 90° Ctrl)
            float angleStep = ctrlPressed ? 90f : (shiftPressed ? 15f : 45f);
            float rawAngDeg = Mathf.RadToDeg(Mathf.Atan2(delta.Y, delta.X));
            float snappedAngDeg = Mathf.Round(rawAngDeg / angleStep) * angleStep;
            float rad = Mathf.DegToRad(snappedAngDeg);
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

            float distSnap = shiftPressed ? 0.05f : _roomManager.Layout.GridSnapMeters;
            float dist = Mathf.Max(0f, delta.Dot(dir));
            dist = Mathf.Round(dist / distSnap) * distSnap;

            // Clamp maximum distance along this straight ray so the wall stays cleanly inside the room
            float maxRayDist = MaxDistanceToRoomBounds(_drawStartWorld, dir, hw, hd);
            float wallSnapDist = shiftPressed ? 0.12f : 0.28f;
            _drawEndSnappedWall = false;
            _drawEndSnappedEndpoint = false;

            if (dist >= maxRayDist - wallSnapDist)
            {
                dist = maxRayDist;
                _drawEndSnappedWall = true;
            }
            else if (dist > maxRayDist)
            {
                dist = maxRayDist;
                _drawEndSnappedWall = true;
            }

            Vector2 end = _drawStartWorld + dir * dist;

            // Check if snapping to an existing partition endpoint lies right along this straight ray
            if (TrySnapToPartitionEndpoint(end, 0.28f, out Vector2 ep))
            {
                Vector2 toEp = ep - _drawStartWorld;
                float proj = toEp.Dot(dir);
                float perp = Mathf.Abs(toEp.X * (-dir.Y) + toEp.Y * dir.X);
                if (proj >= 0.30f && proj <= maxRayDist + 0.01f && perp <= 0.12f)
                {
                    end = _drawStartWorld + dir * Mathf.Min(proj, maxRayDist);
                    _drawEndSnappedEndpoint = true;
                }
            }

            _drawPreviewEnd = end;
            _drawPreviewLength = _drawStartWorld.DistanceTo(end);
            _drawPreviewYaw = Obb2D.NormalizeYaw(Mathf.RadToDeg(Mathf.Atan2(-dir.Y, -dir.X)));
            _drawPreviewLineAngleDeg = Obb2D.NormalizeYaw(snappedAngDeg);
        }

        private Vector2 SnapDrawPoint(Vector2 rawXZ, float hw, float hd, bool fineSnap, out bool snappedWall, out bool snappedEndpoint)
        {
            snappedWall = false;
            snappedEndpoint = false;

            if (TrySnapToPartitionEndpoint(rawXZ, 0.30f, out Vector2 ep))
            {
                snappedEndpoint = true;
                snappedWall = Mathf.Abs(Mathf.Abs(ep.X) - hw) < 0.06f || Mathf.Abs(Mathf.Abs(ep.Y) - hd) < 0.06f;
                return new Vector2(Mathf.Clamp(ep.X, -hw, hw), Mathf.Clamp(ep.Y, -hd, hd));
            }

            float snap = fineSnap ? 0.05f : _roomManager.Layout.GridSnapMeters;
            float x = Mathf.Clamp(Mathf.Round(rawXZ.X / snap) * snap, -hw, hw);
            float z = Mathf.Clamp(Mathf.Round(rawXZ.Y / snap) * snap, -hd, hd);

            float wallThresh = fineSnap ? 0.12f : 0.28f;
            if (x - (-hw) <= wallThresh) { x = -hw; snappedWall = true; }
            else if (hw - x <= wallThresh) { x = hw; snappedWall = true; }
            if (z - (-hd) <= wallThresh) { z = -hd; snappedWall = true; }
            else if (hd - z <= wallThresh) { z = hd; snappedWall = true; }

            return new Vector2(x, z);
        }

        private bool TrySnapToPartitionEndpoint(Vector2 pt, float radius, out Vector2 best)
        {
            best = pt;
            if (_roomManager?.Layout == null) return false;
            float bestDistSq = radius * radius;
            bool found = false;
            var segs = new System.Collections.Generic.List<Obb2D>(4);

            foreach (var rec in _roomManager.Layout.Devices)
            {
                var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                if (entry.Category != DeviceCategory.Partition) continue;
                entry.GetWorldObbs(rec.PosX, rec.PosZ, rec.YawDegrees, segs, rec.CustomLengthMeters);
                for (int s = 0; s < segs.Count; s++)
                {
                    var obb = segs[s];
                    Vector2 c = new Vector2(obb.CenterX, obb.CenterZ);
                    Vector2 r = Obb2D.GetLocalRightXZ(obb.YawDegrees) * (obb.Width * 0.5f);
                    Vector2 p1 = c - r;
                    Vector2 p2 = c + r;
                    float d1 = pt.DistanceSquaredTo(p1);
                    if (d1 < bestDistSq) { bestDistSq = d1; best = p1; found = true; }
                    float d2 = pt.DistanceSquaredTo(p2);
                    if (d2 < bestDistSq) { bestDistSq = d2; best = p2; found = true; }
                }
            }
            return found;
        }

        private static float MaxDistanceToRoomBounds(Vector2 start, Vector2 dir, float hw, float hd)
        {
            float maxT = 100f;
            const float eps = 0.0001f;
            if (dir.X > eps) maxT = Mathf.Min(maxT, (hw - start.X) / dir.X);
            else if (dir.X < -eps) maxT = Mathf.Min(maxT, (-hw - start.X) / dir.X);
            if (dir.Y > eps) maxT = Mathf.Min(maxT, (hd - start.Y) / dir.Y);
            else if (dir.Y < -eps) maxT = Mathf.Min(maxT, (-hd - start.Y) / dir.Y);
            return Mathf.Max(0f, maxT);
        }

        private void DrawWallToolPreview(Font font, float hw, float hd, Rect2 roomRect, float scale)
        {
            if (!_hasDrawStart)
            {
                if (!roomRect.HasPoint(_lastMouseLocal)) return;
                Vector2 ptMap = WorldToMap(_drawPreviewEnd, hw, hd, roomRect);
                Color dotCol = _drawStartSnappedEndpoint
                    ? new Color(1.0f, 0.85f, 0.22f)
                    : (_drawStartSnappedWall ? new Color(0.25f, 1.0f, 0.72f) : new Color(0.35f, 0.90f, 1.0f));
                DrawCircle(ptMap, 6.5f, dotCol);
                DrawArc(ptMap, 10.5f, 0f, Mathf.Tau, 20, dotCol, 1.5f);
                string tag = _drawStartSnappedEndpoint ? "CORNER" : (_drawStartSnappedWall ? "WALL" : "START");
                DrawString(font, new Vector2(ptMap.X - 30f, ptMap.Y - 14f), tag, HorizontalAlignment.Center, 60f, 10, dotCol);
                return;
            }

            Vector2 startMap = WorldToMap(_drawStartWorld, hw, hd, roomRect);
            Vector2 endMap = WorldToMap(_drawPreviewEnd, hw, hd, roomRect);

            if (_drawPreviewLength >= 0.15f)
            {
                var wallEntry = DeviceCatalog.GetOrDefault(DrawWallModelKey);
                Vector2 mid = (_drawStartWorld + _drawPreviewEnd) * 0.5f;
                float cx = mid.X;
                float cz = mid.Y;
                Obb2D.ClampInsideRoom(ref cx, ref cz, _drawPreviewLength, wallEntry.DepthMeters, _drawPreviewYaw, hw, hd, 0.0f);

                bool tooShort = _drawPreviewLength < 0.30f;
                bool blocked = !tooShort && _roomManager.WouldOverlapAny("", wallEntry, cx, cz, _drawPreviewYaw, _drawPreviewLength);
                Color fill = (blocked || tooShort) ? new Color(0.95f, 0.22f, 0.22f, 0.60f) : new Color(0.22f, 0.95f, 0.72f, 0.65f);
                Color edge = (blocked || tooShort) ? new Color(1.0f, 0.38f, 0.38f, 1.0f) : new Color(0.35f, 1.0f, 0.88f, 1.0f);

                var obb = new Obb2D(cx, cz, _drawPreviewLength, wallEntry.DepthMeters, _drawPreviewYaw);
                Span<Vector2> cornersW = stackalloc Vector2[4];
                obb.GetCorners(cornersW);
                var poly = new Vector2[4];
                for (int i = 0; i < 4; i++) poly[i] = WorldToMap(cornersW[i], hw, hd, roomRect);
                DrawColoredPolygon(poly, fill);
                for (int i = 0; i < 4; i++) DrawLine(poly[i], poly[(i + 1) % 4], edge, 2.0f);

                // Dimension & angle badge at midpoint
                Vector2 midMap = (startMap + endMap) * 0.5f;
                string badge = $"{_drawPreviewLength:0.00}m • {_drawPreviewLineAngleDeg:0.#}°";
                if (_drawEndSnappedWall) badge += " [WALL]";
                else if (_drawEndSnappedEndpoint) badge += " [CORNER]";
                var badgeRect = new Rect2(midMap.X - 66f, midMap.Y - 26f, 132f, 18f);
                DrawRect(badgeRect, new Color(0.05f, 0.12f, 0.22f, 0.92f));
                DrawRect(badgeRect, edge, filled: false, width: 1.2f);
                DrawString(font, new Vector2(badgeRect.Position.X, badgeRect.Position.Y + 13f), badge, HorizontalAlignment.Center, badgeRect.Size.X, 10, Colors.White);
            }

            // Start & End anchor nodes
            DrawCircle(startMap, 5.5f, new Color(1.0f, 0.82f, 0.22f));
            DrawArc(startMap, 5.5f, 0f, Mathf.Tau, 16, Colors.Black, 1.5f);
            Color endCol = _drawEndSnappedEndpoint
                ? new Color(1.0f, 0.85f, 0.22f)
                : (_drawEndSnappedWall ? new Color(0.25f, 1.0f, 0.72f) : new Color(0.35f, 0.90f, 1.0f));
            DrawCircle(endMap, 5.5f, endCol);
            DrawArc(endMap, 9.0f, 0f, Mathf.Tau, 16, endCol, 1.5f);
        }

        private bool IsPointOnRotateHandle(Vector2 mouseLocal, Rect2 roomRect, float scale, float hw, float hd)
        {
            if (string.IsNullOrEmpty(SelectedId)) return false;
            var rec = _roomManager?.FindRecord(SelectedId);
            if (rec == null) return false;
            var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);

            Vector2 centerMap = WorldToMap(new Vector2(rec.PosX, rec.PosZ), hw, hd, roomRect);
            Vector2 fwd = Obb2D.GetForwardXZ(rec.YawDegrees);
            float effW = rec.EffectiveWidth(entry);
            float handleRadiusPx = Mathf.Max(32f, Mathf.Max(effW, entry.DepthMeters) * 0.5f * scale + 18f);
            Vector2 handlePos = centerMap + fwd * handleRadiusPx;
            return mouseLocal.DistanceTo(handlePos) <= 13f;
        }

        private string HitTestDevice(Vector2 worldXZ)
        {
            if (_roomManager?.Layout == null) return "";
            var segs = new System.Collections.Generic.List<Obb2D>(4);

            // Pass 1: Non-partition devices first so equipment inside cubicles is always easy to pick
            for (int i = _roomManager.Layout.Devices.Count - 1; i >= 0; i--)
            {
                var rec = _roomManager.Layout.Devices[i];
                var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                if (entry.Category == DeviceCategory.Partition) continue;
                var obb = new Obb2D(rec.PosX, rec.PosZ, rec.EffectiveWidth(entry), entry.DepthMeters, rec.YawDegrees);
                if (obb.ContainsPoint(worldXZ, hitPadding: 0.06f))
                    return rec.Id;
            }

            // Pass 2: Cubicle partition walls with generous hit padding so thin walls are easy to click
            for (int i = _roomManager.Layout.Devices.Count - 1; i >= 0; i--)
            {
                var rec = _roomManager.Layout.Devices[i];
                var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                if (entry.Category != DeviceCategory.Partition) continue;
                entry.GetWorldObbs(rec.PosX, rec.PosZ, rec.YawDegrees, segs, rec.CustomLengthMeters);
                for (int s = 0; s < segs.Count; s++)
                {
                    if (segs[s].ContainsPoint(worldXZ, hitPadding: 0.22f))
                        return rec.Id;
                }
            }

            // Pass 3: Empty interior of hollow cubicles (CubicleBay / CubicleCorner) so clicking empty floor inside selects the cubicle
            for (int i = _roomManager.Layout.Devices.Count - 1; i >= 0; i--)
            {
                var rec = _roomManager.Layout.Devices[i];
                var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                if (entry.Category != DeviceCategory.Partition || entry.FootprintParts == null || entry.FootprintParts.Length == 0)
                    continue;
                var outerObb = new Obb2D(rec.PosX, rec.PosZ, entry.WidthMeters, entry.DepthMeters, rec.YawDegrees);
                if (outerObb.ContainsPoint(worldXZ, hitPadding: 0.05f))
                    return rec.Id;
            }
            return "";
        }

        private void ComputeGeometry(out Rect2 canvasOuter, out Rect2 roomRect, out float scale)
        {
            canvasOuter = new Rect2(Vector2.Zero, Size);
            float roomW = _roomManager?.Layout?.WidthMeters ?? 18f;
            float roomD = _roomManager?.Layout?.DepthMeters ?? 14f;

            const float pad = 32f;
            float availW = Mathf.Max(80f, Size.X - pad * 2f);
            float availH = Mathf.Max(80f, Size.Y - pad * 2f);
            scale = Mathf.Min(availW / roomW, availH / roomD);

            float mapW = roomW * scale;
            float mapH = roomD * scale;
            float mapX = (Size.X - mapW) * 0.5f;
            float mapY = (Size.Y - mapH) * 0.5f;
            roomRect = new Rect2(mapX, mapY, mapW, mapH);
        }

        private static float WorldToMapX(float wx, float hw, Rect2 roomRect)
        {
            float t = Mathf.Clamp((wx + hw) / (hw * 2f), 0f, 1f);
            return roomRect.Position.X + t * roomRect.Size.X;
        }

        private static float WorldToMapY(float wz, float hd, Rect2 roomRect)
        {
            // North (-Z) is top of map, South (+Z) is bottom of map
            float t = Mathf.Clamp((wz + hd) / (hd * 2f), 0f, 1f);
            return roomRect.Position.Y + t * roomRect.Size.Y;
        }

        private static Vector2 WorldToMap(Vector2 worldXZ, float hw, float hd, Rect2 roomRect)
        {
            return new Vector2(WorldToMapX(worldXZ.X, hw, roomRect), WorldToMapY(worldXZ.Y, hd, roomRect));
        }

        private static Vector2 MapToWorld(Vector2 mapPt, float hw, float hd, Rect2 roomRect)
        {
            float tx = Mathf.Clamp((mapPt.X - roomRect.Position.X) / Mathf.Max(1f, roomRect.Size.X), 0f, 1f);
            float ty = Mathf.Clamp((mapPt.Y - roomRect.Position.Y) / Mathf.Max(1f, roomRect.Size.Y), 0f, 1f);
            return new Vector2(-hw + tx * (hw * 2f), -hd + ty * (hd * 2f));
        }
    }
}
