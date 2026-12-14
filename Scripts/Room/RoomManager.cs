using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BullPen.Core;
using BullPen.Devices;
using Godot;

namespace BullPen.Room
{
    public sealed class RoomManager
    {
        public RoomLayoutData Layout { get; private set; }
        public DynamicRoomArchitecture Architecture { get; }
        public DeviceMaterialPalette Palette { get; }
        public Node3D DevicesRoot { get; }

        private readonly Dictionary<string, PlacedDeviceNode> _nodesById =
            new Dictionary<string, PlacedDeviceNode>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyDictionary<string, PlacedDeviceNode> NodesById => _nodesById;

        public event Action LayoutChanged;

        public RoomManager(DynamicRoomArchitecture architecture, Node3D devicesRoot, DeviceMaterialPalette palette)
        {
            Architecture = architecture;
            DevicesRoot = devicesRoot;
            Palette = palette;
        }

        public void LoadLayout(RoomLayoutData layout, bool saveAsActive = true)
        {
            Layout = layout?.DeepClone() ?? RoomLayoutData.CreateStarterLayout();
            RoomLayoutStorage.Sanitize(Layout);
            // Merge saved_hosts.json from profile directory with layout's SavedTerminalConnections
            var dirHosts = ProfileManager.LoadSavedHosts();
            foreach (string h in dirHosts)
            {
                if (!string.IsNullOrWhiteSpace(h) &&
                    !Layout.SavedTerminalConnections.Exists(s => string.Equals(s, h.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    Layout.SavedTerminalConnections.Add(h.Trim());
                }
            }
            Architecture.RebuildDimensions(Layout.WidthMeters, Layout.DepthMeters, Layout.CeilingHeightMeters);
            ClampAllDevicesInsideRoom();
            RebuildAllDeviceNodes();
            SyncLightingFixturesAndSwitches();
            if (saveAsActive)
            {
                RoomLayoutStorage.SaveActive(Layout);
                ProfileManager.SaveSavedHosts(Layout.SavedTerminalConnections);
            }
            LayoutChanged?.Invoke();
        }

        public bool IsDiscoBallActive { get; private set; }
        public bool AreWallSconcesActive { get; private set; } = true;

        public bool HasDiscoBallInstalled()
        {
            foreach (var node in _nodesById.Values)
            {
                if (node?.CatalogEntry?.ModelType == DeviceModelType.DiscoBall)
                    return true;
            }
            return false;
        }

        public void SetDiscoBallsActive(bool active)
        {
            IsDiscoBallActive = active;
            foreach (var node in _nodesById.Values)
            {
                if (node?.Lighting != null && node.Lighting.IsDiscoBall)
                    node.Lighting.SetActive(active);
            }
            Architecture?.SetDiscoSwitchState(HasDiscoBallInstalled(), IsDiscoBallActive);
        }

        public void ToggleDiscoBalls() => SetDiscoBallsActive(!IsDiscoBallActive);

        public void SetWallSconcesActive(bool active)
        {
            AreWallSconcesActive = active;
            foreach (var node in _nodesById.Values)
            {
                if (node?.Lighting != null && !node.Lighting.IsDiscoBall)
                    node.Lighting.SetActive(active);
            }
        }

        public void ToggleWallSconces() => SetWallSconcesActive(!AreWallSconcesActive);

        public void SyncLightingFixturesAndSwitches()
        {
            float ceilH = Layout?.CeilingHeightMeters ?? 3.4f;
            bool hasDisco = false;
            foreach (var node in _nodesById.Values)
            {
                if (node?.Lighting == null) continue;
                if (node.Lighting.IsDiscoBall)
                {
                    hasDisco = true;
                    node.Lighting.SetCeilingHeight(ceilH);
                    node.Lighting.SetActive(IsDiscoBallActive);
                }
                else
                {
                    node.Lighting.SetActive(AreWallSconcesActive);
                }
            }
            if (!hasDisco) IsDiscoBallActive = false;
            Architecture?.SetDiscoSwitchState(hasDisco, IsDiscoBallActive);
        }

        public void SaveActiveLayout()
        {
            if (Layout != null)
                RoomLayoutStorage.SaveActive(Layout);
        }

        public bool ApplyRoomSize(float widthMeters, float depthMeters, float ceilingHeightMeters, bool save = true)
        {
            return ApplyRoomSize(widthMeters, depthMeters, ceilingHeightMeters, save, out _);
        }

        public bool ApplyRoomSize(float widthMeters, float depthMeters, float ceilingHeightMeters, bool save, out string failureReason)
        {
            failureReason = "";
            if (Layout == null) return false;

            float oldW = Layout.WidthMeters;
            float oldD = Layout.DepthMeters;
            float newW = Mathf.Clamp(widthMeters, 8f, 44f);
            float newD = Mathf.Clamp(depthMeters, 8f, 38f);
            float newH = Mathf.Clamp(ceilingHeightMeters, 2.8f, 4.6f);

            float oldHW = oldW * 0.5f;
            float oldHD = oldD * 0.5f;
            float newHW = newW * 0.5f;
            float newHD = newD * 0.5f;
            float dHalfW = newHW - oldHW;
            float dHalfD = newHD - oldHD;

            bool shrinkingW = newW < oldW - 0.001f;
            bool shrinkingD = newD < oldD - 0.001f;
            bool isReducing = shrinkingW || shrinkingD;

            int count = Layout.Devices.Count;
            var newXs = new float[count];
            var newZs = new float[count];
            var entries = new DeviceCatalogEntry[count];
            var extXs = new float[count];
            var extZs = new float[count];

            for (int i = 0; i < count; i++)
            {
                var rec = Layout.Devices[i];
                var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                entries[i] = entry;
                float effW = rec.EffectiveWidth(entry);
                float effD = entry.DepthMeters;
                float margin = entry.WallMarginMeters;

                var sizeObb = new Obb2D(0f, 0f, effW, effD, rec.YawDegrees);
                sizeObb.GetWorldAabbHalfExtents(out float extX, out float extZ);
                extXs[i] = extX;
                extZs[i] = extZ;

                float nx = rec.PosX;
                float nz = rec.PosZ;

                if (entry.ModelType == DeviceModelType.WallSconce)
                {
                    // Keep each wall sconce flush to its mounted wall while proportionally spacing it along that wall
                    float distW = Mathf.Abs(rec.PosX - (-oldHW));
                    float distE = Mathf.Abs(oldHW - rec.PosX);
                    float distN = Mathf.Abs(rec.PosZ - (-oldHD));
                    float distS = Mathf.Abs(oldHD - rec.PosZ);

                    if (Mathf.Min(distW, distE) <= Mathf.Min(distN, distS))
                    {
                        nx = distW <= distE ? (rec.PosX - dHalfW) : (rec.PosX + dHalfW);
                        nz = oldD > 0.1f ? rec.PosZ * (newD / oldD) : rec.PosZ;
                    }
                    else
                    {
                        nz = distN <= distS ? (rec.PosZ - dHalfD) : (rec.PosZ + dHalfD);
                        nx = oldW > 0.1f ? rec.PosX * (newW / oldW) : rec.PosX;
                    }
                    Obb2D.ClampInsideRoom(ref nx, ref nz, effW, effD, rec.YawDegrees, newHW, newHD, 0.0f);
                }
                else if (entry.ModelType == DeviceModelType.DiscoBall)
                {
                    nx = oldW > 0.1f ? rec.PosX * (newW / oldW) : rec.PosX;
                    nz = oldD > 0.1f ? rec.PosZ * (newD / oldD) : rec.PosZ;
                    Obb2D.ClampInsideRoom(ref nx, ref nz, effW, effD, rec.YawDegrees, newHW, newHD, margin);
                }
                else
                {
                    // Anchor equipment & partitions to their nearest perimeter wall so free space is added/removed from the center outward
                    if (rec.PosX < -0.01f) nx = rec.PosX - dHalfW;
                    else if (rec.PosX > 0.01f) nx = rec.PosX + dHalfW;

                    if (rec.PosZ < -0.01f) nz = rec.PosZ - dHalfD;
                    else if (rec.PosZ > 0.01f) nz = rec.PosZ + dHalfD;

                    float minX = -newHW + extX + margin;
                    float maxX = newHW - extX - margin;
                    float minZ = -newHD + extZ + margin;
                    float maxZ = newHD - extZ - margin;

                    if (isReducing)
                    {
                        if (minX > maxX + 0.005f || minZ > maxZ + 0.005f)
                        {
                            failureReason = $"Cannot reduce room size — [{rec.Label}] will not fit.";
                            return false;
                        }
                        if ((shrinkingW && (nx < minX - 0.02f || nx > maxX + 0.02f)) ||
                            (shrinkingD && (nz < minZ - 0.02f || nz > maxZ + 0.02f)))
                        {
                            failureReason = $"Cannot reduce room size — [{rec.Label}] would be pushed out of bounds.";
                            return false;
                        }
                    }

                    nx = minX <= maxX ? Mathf.Clamp(nx, minX, maxX) : 0f;
                    nz = minZ <= maxZ ? Mathf.Clamp(nz, minZ, maxZ) : 0f;
                }

                newXs[i] = nx;
                newZs[i] = nz;
            }

            // When reducing room dimensions, reject if any devices would overlap or pass through each other
            if (isReducing && count > 1)
            {
                var obbsA = new List<Obb2D>(4);
                var obbsB = new List<Obb2D>(4);
                for (int i = 0; i < count; i++)
                {
                    var recA = Layout.Devices[i];
                    var entA = entries[i];
                    if (entA.ModelType == DeviceModelType.DiscoBall) continue;
                    bool aPart = entA.Category == DeviceCategory.Partition;
                    bool aLight = entA.Category == DeviceCategory.Lighting;
                    entA.GetWorldObbs(newXs[i], newZs[i], recA.YawDegrees, obbsA, recA.CustomLengthMeters);

                    for (int j = i + 1; j < count; j++)
                    {
                        var recB = Layout.Devices[j];
                        var entB = entries[j];
                        if (entB.ModelType == DeviceModelType.DiscoBall) continue;
                        bool bPart = entB.Category == DeviceCategory.Partition;
                        bool bLight = entB.Category == DeviceCategory.Lighting;
                        if (aLight != bLight) continue;

                        // Check if opposite-side devices passed through each other during a large single-step reduction
                        if (shrinkingW && !aLight)
                        {
                            bool zOverlap = Mathf.Abs(newZs[i] - newZs[j]) < (extZs[i] + extZs[j] + 0.04f);
                            if (zOverlap &&
                                ((recA.PosX < -0.01f && recB.PosX > 0.01f && newXs[i] >= newXs[j] - 0.05f) ||
                                 (recB.PosX < -0.01f && recA.PosX > 0.01f && newXs[j] >= newXs[i] - 0.05f)))
                            {
                                failureReason = $"Cannot reduce room width — [{recA.Label}] and [{recB.Label}] would collide.";
                                return false;
                            }
                        }
                        if (shrinkingD && !aLight)
                        {
                            bool xOverlap = Mathf.Abs(newXs[i] - newXs[j]) < (extXs[i] + extXs[j] + 0.04f);
                            if (xOverlap &&
                                ((recA.PosZ < -0.01f && recB.PosZ > 0.01f && newZs[i] >= newZs[j] - 0.05f) ||
                                 (recB.PosZ < -0.01f && recA.PosZ > 0.01f && newZs[j] >= newZs[i] - 0.05f)))
                            {
                                failureReason = $"Cannot reduce room depth — [{recA.Label}] and [{recB.Label}] would collide.";
                                return false;
                            }
                        }

                        entB.GetWorldObbs(newXs[j], newZs[j], recB.YawDegrees, obbsB, recB.CustomLengthMeters);
                        if (aPart && bPart)
                        {
                            for (int a = 0; a < obbsA.Count; a++)
                            {
                                for (int b = 0; b < obbsB.Count; b++)
                                {
                                    float angleDiff = Mathf.Abs(Mathf.Wrap(obbsA[a].YawDegrees - obbsB[b].YawDegrees, -90f, 90f));
                                    if (angleDiff < 12f && Obb2D.Overlaps(obbsA[a], obbsB[b], padding: -0.02f))
                                    {
                                        failureReason = $"Cannot reduce room size — partitions [{recA.Label}] and [{recB.Label}] would overlap.";
                                        return false;
                                    }
                                }
                            }
                            continue;
                        }

                        for (int a = 0; a < obbsA.Count; a++)
                        {
                            for (int b = 0; b < obbsB.Count; b++)
                            {
                                if (Obb2D.Overlaps(obbsA[a], obbsB[b], padding: 0.03f))
                                {
                                    failureReason = $"Cannot reduce room size — [{recA.Label}] and [{recB.Label}] would overlap.";
                                    return false;
                                }
                            }
                        }
                    }
                }
            }

            Layout.WidthMeters = newW;
            Layout.DepthMeters = newD;
            Layout.CeilingHeightMeters = newH;

            for (int i = 0; i < count; i++)
            {
                Layout.Devices[i].PosX = newXs[i];
                Layout.Devices[i].PosZ = newZs[i];
            }

            Architecture.RebuildDimensions(Layout.WidthMeters, Layout.DepthMeters, Layout.CeilingHeightMeters);
            SyncAllDeviceTransforms();
            SyncLightingFixturesAndSwitches();

            if (save) SaveActiveLayout();
            LayoutChanged?.Invoke();
            return true;
        }

        public void SetRoomDefaults(string roomName, string defaultHost, int defaultTn3270Port, int defaultLinePrinterPort, bool save = true)
        {
            if (Layout == null) return;
            if (!string.IsNullOrWhiteSpace(roomName)) Layout.RoomName = roomName.Trim();
            if (!string.IsNullOrWhiteSpace(defaultHost)) Layout.DefaultHost = defaultHost.Trim();
            Layout.DefaultTn3270Port = Mathf.Clamp(defaultTn3270Port, 1, 65535);
            Layout.DefaultLinePrinterPort = Mathf.Clamp(defaultLinePrinterPort, 1, 65535);
            if (save) SaveActiveLayout();
            LayoutChanged?.Invoke();
        }

        public void ApplyDefaultsToAllDevices(string host, int tn3270Port, int linePrinterPort)
        {
            if (Layout == null) return;
            SetRoomDefaults(Layout.RoomName, host, tn3270Port, linePrinterPort, save: false);
            foreach (var rec in Layout.Devices)
                RoomLayoutData.ApplyConnectionDefaults(rec, Layout);
            SaveActiveLayout();
            LayoutChanged?.Invoke();
        }

        public void SetGridAndRotationStep(float gridSnapMeters, float rotationStepDegrees, bool? snapToGridLines = null, bool save = true)
        {
            if (Layout == null) return;
            Layout.GridSnapMeters = Mathf.Clamp(gridSnapMeters, 0.05f, 2.0f);
            Layout.RotationStepDegrees = Mathf.Clamp(rotationStepDegrees, 0.1f, 90.0f);
            if (snapToGridLines.HasValue)
                Layout.SnapToGridLines = snapToGridLines.Value;
            if (save) SaveActiveLayout();
            LayoutChanged?.Invoke();
        }

        public static float StepSnapAngle(float currentYaw, float direction, float stepDegrees, bool snapToMultiples)
        {
            float step = Mathf.Clamp(stepDegrees, 0.1f, 90.0f);
            float norm = Obb2D.NormalizeYaw(currentYaw);
            if (!snapToMultiples)
                return Obb2D.NormalizeYaw(Mathf.Round((norm + direction * step) * 10f) * 0.1f);

            const float eps = 0.05f;
            float div = norm / step;
            float target;
            if (direction > 0f)
                target = (Mathf.Floor(div + eps) + 1f) * step;
            else
                target = (Mathf.Ceil(div - eps) - 1f) * step;

            return Obb2D.NormalizeYaw(Mathf.Round(target * 10f) * 0.1f);
        }

        public static float NearestCardinalAngle(float yawDeg)
        {
            float norm = Obb2D.NormalizeYaw(yawDeg);
            return Obb2D.NormalizeYaw(Mathf.Round(norm / 90f) * 90f);
        }

        public bool SnapDeviceToGridLines(string id, bool snapAngleToCardinal = true, bool save = true)
        {
            var rec = FindRecord(id);
            if (rec == null || Layout == null) return false;
            var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);

            float posSnap = Layout.GridSnapMeters >= 0.1f ? Layout.GridSnapMeters : 0.5f;
            float targetX = Mathf.Round(rec.PosX / posSnap) * posSnap;
            float targetZ = Mathf.Round(rec.PosZ / posSnap) * posSnap;
            float targetYaw = snapAngleToCardinal ? NearestCardinalAngle(rec.YawDegrees) : rec.YawDegrees;

            float effW = rec.EffectiveWidth(entry);
            float margin = entry.WallMarginMeters;
            Obb2D.ClampInsideRoom(ref targetX, ref targetZ, effW, entry.DepthMeters, targetYaw, Layout.WidthMeters * 0.5f, Layout.DepthMeters * 0.5f, margin);
            if (WouldOverlapAny(rec.Id, entry, targetX, targetZ, targetYaw, rec.CustomLengthMeters))
            {
                // Fallback: try snapping angle only at current position
                float keepX = rec.PosX;
                float keepZ = rec.PosZ;
                Obb2D.ClampInsideRoom(ref keepX, ref keepZ, effW, entry.DepthMeters, targetYaw, Layout.WidthMeters * 0.5f, Layout.DepthMeters * 0.5f, margin);
                if (WouldOverlapAny(rec.Id, entry, keepX, keepZ, targetYaw, rec.CustomLengthMeters))
                    return false;
                targetX = keepX;
                targetZ = keepZ;
            }

            rec.PosX = targetX;
            rec.PosZ = targetZ;
            rec.YawDegrees = targetYaw;
            if (_nodesById.TryGetValue(rec.Id, out var node))
                node.ApplyRecord(rec, Palette);

            if (save) SaveActiveLayout();
            LayoutChanged?.Invoke();
            return true;
        }

        public int AlignAllDevicesToGridLines(bool snapAnglesToCardinal = true)
        {
            if (Layout == null) return 0;
            int aligned = 0;
            foreach (var rec in Layout.Devices)
            {
                if (SnapDeviceToGridLines(rec.Id, snapAnglesToCardinal, save: false))
                    aligned++;
            }
            SaveActiveLayout();
            LayoutChanged?.Invoke();
            return aligned;
        }

        public bool WouldOverlapAny(string excludeId, float candX, float candZ, float width, float depth, float yawDeg)
        {
            var candObb = new Obb2D(candX, candZ, width, depth, yawDeg);
            var otherObbs = new List<Obb2D>(4);
            foreach (var rec in Layout.Devices)
            {
                if (string.Equals(rec.Id, excludeId, StringComparison.OrdinalIgnoreCase))
                    continue;
                var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                entry.GetWorldObbs(rec.PosX, rec.PosZ, rec.YawDegrees, otherObbs, rec.CustomLengthMeters);
                for (int j = 0; j < otherObbs.Count; j++)
                {
                    if (Obb2D.Overlaps(candObb, otherObbs[j], padding: 0.04f))
                        return true;
                }
            }
            return false;
        }

        public bool WouldOverlapAny(string excludeId, DeviceCatalogEntry candEntry, float candX, float candZ, float yawDeg, float customLengthMeters = 0f)
        {
            // Ceiling-mounted disco balls hang overhead and never collide with floor equipment
            if (candEntry.ModelType == DeviceModelType.DiscoBall)
                return false;

            var candObbs = new List<Obb2D>(4);
            var otherObbs = new List<Obb2D>(4);
            candEntry.GetWorldObbs(candX, candZ, yawDeg, candObbs, customLengthMeters);

            bool candIsPart = candEntry.Category == DeviceCategory.Partition;
            bool candIsLighting = candEntry.Category == DeviceCategory.Lighting;
            foreach (var rec in Layout.Devices)
            {
                if (string.Equals(rec.Id, excludeId, StringComparison.OrdinalIgnoreCase))
                    continue;
                var otherEntry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                if (otherEntry.ModelType == DeviceModelType.DiscoBall)
                    continue;
                // Allow wall sconces to mount cleanly on/near partitions or desks without blocking placement
                if (candIsLighting && otherEntry.Category != DeviceCategory.Lighting)
                    continue;
                if (!candIsLighting && otherEntry.Category == DeviceCategory.Lighting)
                    continue;
                otherEntry.GetWorldObbs(rec.PosX, rec.PosZ, rec.YawDegrees, otherObbs, rec.CustomLengthMeters);
                // Allow cubicle partition walls to meet cleanly at L/T/45-deg corners without false overlap blocks
                if (candIsPart && otherEntry.Category == DeviceCategory.Partition)
                {
                    for (int i = 0; i < candObbs.Count; i++)
                    {
                        for (int j = 0; j < otherObbs.Count; j++)
                        {
                            // Only block if two partitions are nearly parallel AND stacked on top of each other
                            float angleDiff = Mathf.Abs(Mathf.Wrap(candObbs[i].YawDegrees - otherObbs[j].YawDegrees, -90f, 90f));
                            if (angleDiff < 12f && Obb2D.Overlaps(candObbs[i], otherObbs[j], padding: -0.02f))
                                return true;
                        }
                    }
                    continue;
                }
                for (int i = 0; i < candObbs.Count; i++)
                {
                    for (int j = 0; j < otherObbs.Count; j++)
                    {
                        if (Obb2D.Overlaps(candObbs[i], otherObbs[j], padding: 0.04f))
                            return true;
                    }
                }
            }
            return false;
        }

        public Vector2 FindNearestClearSpot(float desiredX, float desiredZ, DeviceCatalogEntry entry, float yawDeg, string excludeId = "", float customLengthMeters = 0f)
        {
            float hw = Layout.WidthMeters * 0.5f;
            float hd = Layout.DepthMeters * 0.5f;
            float effW = (customLengthMeters > 0.15f && entry.Category == DeviceCategory.Partition) ? customLengthMeters : entry.WidthMeters;
            float margin = entry.WallMarginMeters;

            float cx = desiredX;
            float cz = desiredZ;
            Obb2D.ClampInsideRoom(ref cx, ref cz, effW, entry.DepthMeters, yawDeg, hw, hd, margin);
            if (!WouldOverlapAny(excludeId, entry, cx, cz, yawDeg, customLengthMeters))
                return new Vector2(cx, cz);

            for (float rad = 0.75f; rad <= 14.0f; rad += 0.5f)
            {
                for (int i = 0; i < 16; i++)
                {
                    float ang = i * (Mathf.Tau / 16f);
                    float tx = cx + Mathf.Cos(ang) * rad;
                    float tz = cz + Mathf.Sin(ang) * rad;
                    Obb2D.ClampInsideRoom(ref tx, ref tz, effW, entry.DepthMeters, yawDeg, hw, hd, margin);
                    if (!WouldOverlapAny(excludeId, entry, tx, tz, yawDeg, customLengthMeters))
                        return new Vector2(tx, tz);
                }
            }
            return new Vector2(cx, cz);
        }

        public PlacedDeviceRecord AddDevice(
            string modelKey,
            float? desiredX = null,
            float? desiredZ = null,
            float yawDeg = 180f,
            string customLabel = null,
            bool findClearIfBlocked = true,
            float customLengthMeters = 0f)
        {
            var entry = DeviceCatalog.GetOrDefault(modelKey);
            // Restrict Mirror Disco Ball to a single installed unit per room
            if (entry.ModelType == DeviceModelType.DiscoBall && HasDiscoBallInstalled())
                return null;
            float normYaw = Obb2D.NormalizeYaw(yawDeg);
            float hw = Layout.WidthMeters * 0.5f;
            float hd = Layout.DepthMeters * 0.5f;
            float customLen = (customLengthMeters > 0.15f && entry.Category == DeviceCategory.Partition &&
                               (entry.FootprintParts == null || entry.FootprintParts.Length == 0))
                ? Mathf.Clamp(customLengthMeters, 0.30f, 36.0f)
                : 0f;
            float effW = customLen > 0.15f ? customLen : entry.WidthMeters;
            float margin = entry.WallMarginMeters;

            float tx = desiredX ?? 0f;
            float tz = desiredZ ?? 0f;
            Obb2D.ClampInsideRoom(ref tx, ref tz, effW, entry.DepthMeters, normYaw, hw, hd, margin);

            if (WouldOverlapAny("", entry, tx, tz, normYaw, customLen))
            {
                if (!findClearIfBlocked)
                    return null;
                Vector2 clear = FindNearestClearSpot(tx, tz, entry, normYaw, "", customLen);
                tx = clear.X;
                tz = clear.Y;
            }

            string autoLabel = customLen > 0.15f
                ? (entry.ModelType == DeviceModelType.PartitionWall180Glass ? $"Glass {customLen:0.0}m" : $"Wall {customLen:0.0}m")
                : GenerateNextLabel(entry);

            var rec = new PlacedDeviceRecord
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                ModelKey = entry.Key,
                Label = string.IsNullOrWhiteSpace(customLabel) ? autoLabel : customLabel.Trim(),
                PosX = tx,
                PosZ = tz,
                YawDegrees = normYaw,
                CustomLengthMeters = customLen
            };
            RoomLayoutData.ApplyConnectionDefaults(rec, Layout);

            Layout.Devices.Add(rec);
            SpawnDeviceNode(rec);
            SaveActiveLayout();
            LayoutChanged?.Invoke();
            return rec;
        }

        public bool MoveDevice(string id, float rawX, float rawZ, bool checkOverlap = true, bool save = true)
        {
            var rec = FindRecord(id);
            if (rec == null) return false;
            var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);

            float nx = rawX;
            float nz = rawZ;
            float effW = rec.EffectiveWidth(entry);
            Obb2D.ClampInsideRoom(ref nx, ref nz, effW, entry.DepthMeters, rec.YawDegrees, Layout.WidthMeters * 0.5f, Layout.DepthMeters * 0.5f, entry.WallMarginMeters);

            if (checkOverlap && WouldOverlapAny(rec.Id, entry, nx, nz, rec.YawDegrees, rec.CustomLengthMeters))
                return false;

            rec.PosX = nx;
            rec.PosZ = nz;
            if (_nodesById.TryGetValue(rec.Id, out var node))
                node.ApplyRecord(rec, Palette);

            if (save) SaveActiveLayout();
            LayoutChanged?.Invoke();
            return true;
        }

        public bool RotateDevice(string id, float newYawDeg, bool checkOverlap = true, bool save = true)
        {
            var rec = FindRecord(id);
            if (rec == null) return false;
            var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);

            float normYaw = Obb2D.NormalizeYaw(newYawDeg);
            float nx = rec.PosX;
            float nz = rec.PosZ;
            float effW = rec.EffectiveWidth(entry);
            Obb2D.ClampInsideRoom(ref nx, ref nz, effW, entry.DepthMeters, normYaw, Layout.WidthMeters * 0.5f, Layout.DepthMeters * 0.5f, entry.WallMarginMeters);

            if (checkOverlap && WouldOverlapAny(rec.Id, entry, nx, nz, normYaw, rec.CustomLengthMeters))
                return false;

            rec.PosX = nx;
            rec.PosZ = nz;
            rec.YawDegrees = normYaw;
            if (_nodesById.TryGetValue(rec.Id, out var node))
                node.ApplyRecord(rec, Palette);

            if (save) SaveActiveLayout();
            LayoutChanged?.Invoke();
            return true;
        }

        public bool ChangeDeviceModel(string id, string newModelKey)
        {
            var rec = FindRecord(id);
            if (rec == null || !DeviceCatalog.TryGet(newModelKey, out var newEntry))
                return false;

            float nx = rec.PosX;
            float nz = rec.PosZ;
            float keepCustom = (newEntry.Category == DeviceCategory.Partition && (newEntry.FootprintParts == null || newEntry.FootprintParts.Length == 0))
                ? rec.CustomLengthMeters : 0f;
            float effW = keepCustom > 0.15f ? keepCustom : newEntry.WidthMeters;
            Obb2D.ClampInsideRoom(ref nx, ref nz, effW, newEntry.DepthMeters, rec.YawDegrees, Layout.WidthMeters * 0.5f, Layout.DepthMeters * 0.5f, newEntry.WallMarginMeters);
            if (WouldOverlapAny(rec.Id, newEntry, nx, nz, rec.YawDegrees, keepCustom))
                return false;

            rec.ModelKey = newEntry.Key;
            rec.CustomLengthMeters = keepCustom;
            rec.PosX = nx;
            rec.PosZ = nz;
            if (_nodesById.TryGetValue(rec.Id, out var node))
                node.ApplyRecord(rec, Palette, forceRebuildModel: true);

            SaveActiveLayout();
            LayoutChanged?.Invoke();
            return true;
        }

        public void UpdateDeviceConnection(
            string id,
            string host,
            int port,
            string luName,
            string protocolOrTerminalModel,
            bool autoConnect,
            bool save = true)
        {
            var rec = FindRecord(id);
            if (rec == null) return;
            var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);

            rec.Host = string.IsNullOrWhiteSpace(host) ? Layout.DefaultHost : host.Trim();
            rec.Port = Mathf.Clamp(port, 1, 65535);
            rec.LuName = (luName ?? "").Trim();
            rec.AutoConnect = autoConnect;

            if (entry.Category == DeviceCategory.Terminal)
            {
                if (!string.IsNullOrWhiteSpace(protocolOrTerminalModel))
                    rec.TerminalModel = protocolOrTerminalModel.Trim();
            }
            else
            {
                if (protocolOrTerminalModel == "RawTcp" || protocolOrTerminalModel == "Tn3270E")
                    rec.PrinterProtocol = protocolOrTerminalModel;
            }

            if (save) SaveActiveLayout();
            LayoutChanged?.Invoke();
        }

        public async Task ConnectAllDevicesAsync()
        {
            var tasks = new List<Task>();
            foreach (var kv in _nodesById)
            {
                // Skip 3505 Card Reader & 029 Keypunch: 3505 connects ONLY on-demand while sending a deck
                if (GodotObject.IsInstanceValid(kv.Value) &&
                    kv.Value.CardReader == null &&
                    kv.Value.Keypunch == null &&
                    !kv.Value.IsConnected)
                {
                    tasks.Add(kv.Value.ConnectAsync());
                }
            }
            if (tasks.Count > 0)
                await Task.WhenAll(tasks);
            LayoutChanged?.Invoke();
        }

        public void DisconnectAllDevices()
        {
            foreach (var kv in _nodesById)
            {
                if (GodotObject.IsInstanceValid(kv.Value))
                    kv.Value.Disconnect();
            }
            LayoutChanged?.Invoke();
        }

        public void RenameDevice(string id, string newLabel)
        {
            var rec = FindRecord(id);
            if (rec == null) return;
            rec.Label = (newLabel ?? "").Trim();
            if (_nodesById.TryGetValue(rec.Id, out var node))
                node.ApplyRecord(rec, Palette);
            SaveActiveLayout();
            LayoutChanged?.Invoke();
        }

        public PlacedDeviceRecord DuplicateDevice(string id)
        {
            var src = FindRecord(id);
            if (src == null) return null;
            var dup = AddDevice(src.ModelKey, src.PosX + 1.4f, src.PosZ, src.YawDegrees, null, findClearIfBlocked: true, customLengthMeters: src.CustomLengthMeters);
            if (dup != null)
            {
                dup.Host = src.Host;
                dup.Port = src.Port;
                dup.LuName = src.LuName;
                dup.PrinterProtocol = src.PrinterProtocol;
                dup.TerminalModel = src.TerminalModel;
                dup.AutoConnect = src.AutoConnect;
                SaveActiveLayout();
                LayoutChanged?.Invoke();
            }
            return dup;
        }

        public bool RemoveDevice(string id)
        {
            var rec = FindRecord(id);
            if (rec == null) return false;
            Layout.Devices.Remove(rec);
            if (_nodesById.TryGetValue(rec.Id, out var node))
            {
                _nodesById.Remove(rec.Id);
                node.QueueFree();
            }
            SaveActiveLayout();
            LayoutChanged?.Invoke();
            return true;
        }

        public void ClearAllDevices()
        {
            Layout.Devices.Clear();
            RebuildAllDeviceNodes();
            SaveActiveLayout();
            LayoutChanged?.Invoke();
        }

        public void ApplyRoomPreset(string presetKey, bool saveAsActive = true)
        {
            var preset = RoomLayoutData.CreatePresetLayout(
                presetKey,
                defaultHost: Layout?.DefaultHost ?? "127.0.0.1",
                defaultTn3270Port: Layout?.DefaultTn3270Port ?? 3270,
                defaultLinePrinterPort: Layout?.DefaultLinePrinterPort ?? 1403);
            LoadLayout(preset, saveAsActive: saveAsActive);
        }

        public void ResetToStarterLayout()
        {
            GenerateNewLogicalRoom(
                roomName: Layout?.RoomName,
                widthMeters: Layout?.WidthMeters ?? 18.0f,
                depthMeters: Layout?.DepthMeters ?? 14.0f,
                ceilingHeightMeters: Layout?.CeilingHeightMeters ?? 3.4f);
        }

        public void GenerateNewLogicalRoom(
            string roomName = null,
            float? widthMeters = null,
            float? depthMeters = null,
            float? ceilingHeightMeters = null,
            bool saveAsActive = true)
        {
            var fresh = RoomLayoutData.CreateLogicalLayout(
                roomName: string.IsNullOrWhiteSpace(roomName) ? "BullPen Mainframe Room" : roomName,
                widthMeters: widthMeters ?? (Layout?.WidthMeters ?? 18.0f),
                depthMeters: depthMeters ?? (Layout?.DepthMeters ?? 14.0f),
                ceilingHeightMeters: ceilingHeightMeters ?? (Layout?.CeilingHeightMeters ?? 3.4f),
                defaultHost: Layout?.DefaultHost ?? "127.0.0.1",
                defaultTn3270Port: Layout?.DefaultTn3270Port ?? 3270,
                defaultLinePrinterPort: Layout?.DefaultLinePrinterPort ?? 1403);
            LoadLayout(fresh, saveAsActive: saveAsActive);
        }

        public PlacedDeviceRecord FindRecord(string id)
        {
            if (Layout == null || string.IsNullOrEmpty(id)) return null;
            foreach (var r in Layout.Devices)
            {
                if (string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase))
                    return r;
            }
            return null;
        }

        public PlacedDeviceNode FindNode(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _nodesById.TryGetValue(id, out var n) ? n : null;
        }

        public void UpdateSelectionVisuals(string selectedId, string hoveredId)
        {
            foreach (var kv in _nodesById)
            {
                bool sel = string.Equals(kv.Key, selectedId, StringComparison.OrdinalIgnoreCase);
                bool hov = string.Equals(kv.Key, hoveredId, StringComparison.OrdinalIgnoreCase);
                kv.Value.SetHighlight(sel, hov, Palette);
            }
        }

        private void ClampAllDevicesInsideRoom()
        {
            float hw = Layout.WidthMeters * 0.5f;
            float hd = Layout.DepthMeters * 0.5f;
            foreach (var rec in Layout.Devices)
            {
                var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                float x = rec.PosX;
                float z = rec.PosZ;
                Obb2D.ClampInsideRoom(ref x, ref z, rec.EffectiveWidth(entry), entry.DepthMeters, rec.YawDegrees, hw, hd, entry.WallMarginMeters);
                rec.PosX = x;
                rec.PosZ = z;
            }
        }

        private void RebuildAllDeviceNodes()
        {
            foreach (var kv in _nodesById)
            {
                if (GodotObject.IsInstanceValid(kv.Value))
                    kv.Value.QueueFree();
            }
            _nodesById.Clear();

            foreach (var rec in Layout.Devices)
                SpawnDeviceNode(rec);
        }

        private void SyncAllDeviceTransforms()
        {
            foreach (var rec in Layout.Devices)
            {
                if (_nodesById.TryGetValue(rec.Id, out var node))
                    node.ApplyRecord(rec, Palette);
            }
        }

        private void SpawnDeviceNode(PlacedDeviceRecord rec)
        {
            var node = new PlacedDeviceNode();
            DevicesRoot.AddChild(node);
            node.Initialize(rec, Palette);
            _nodesById[rec.Id] = node;
            if (node.Lighting != null)
            {
                if (node.Lighting.IsDiscoBall)
                {
                    node.Lighting.SetCeilingHeight(Layout?.CeilingHeightMeters ?? 3.4f);
                    node.Lighting.SetActive(IsDiscoBallActive);
                }
                else
                {
                    node.Lighting.SetActive(AreWallSconcesActive);
                }
            }
        }

        public void AddSavedTerminalConnection(string canonical)
        {
            if (Layout == null || string.IsNullOrWhiteSpace(canonical)) return;
            Layout.SavedTerminalConnections ??= new List<string>();
            string c = canonical.Trim();
            if (!Layout.SavedTerminalConnections.Exists(s => string.Equals(s, c, StringComparison.OrdinalIgnoreCase)))
            {
                Layout.SavedTerminalConnections.Add(c);
                SaveActiveLayout();
                ProfileManager.SaveSavedHosts(Layout.SavedTerminalConnections);
            }
        }

        public bool RemoveSavedTerminalConnection(string canonical)
        {
            if (Layout?.SavedTerminalConnections == null || string.IsNullOrWhiteSpace(canonical)) return false;
            int removed = Layout.SavedTerminalConnections.RemoveAll(s => string.Equals(s, canonical.Trim(), StringComparison.OrdinalIgnoreCase));
            if (removed > 0)
            {
                SaveActiveLayout();
                ProfileManager.SaveSavedHosts(Layout.SavedTerminalConnections);
                return true;
            }
            return false;
        }

        private string GenerateNextLabel(DeviceCatalogEntry entry)
        {
            if (entry.Category == DeviceCategory.Partition ||
                entry.Category == DeviceCategory.Lighting ||
                entry.Category == DeviceCategory.OfficeProp)
                return entry.ShortLabel;

            if (entry.ModelType == DeviceModelType.TerminalVt100 ||
                entry.ModelType == DeviceModelType.TerminalVt220 ||
                entry.ModelType == DeviceModelType.TerminalDasherD2 ||
                entry.Category == DeviceCategory.HardcopyTerminal)
                return entry.DisplayName;

            if (entry.Category == DeviceCategory.Terminal || entry.ModelType == DeviceModelType.Keypunch029)
                return $"IBM {entry.ShortLabel}";

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in Layout.Devices)
                used.Add(d.Label ?? "");

            int baseNum = entry.ModelType == DeviceModelType.CardReader3505 ? 0x000C : 0x000E;
            for (int i = 0; i < 512; i++)
            {
                string cand = $"{(baseNum + i):X4}";
                if (!used.Contains(cand))
                    return cand;
            }
            return entry.ShortLabel;
        }
    }
}
