using System;
using Godot;

namespace BullPen.Core
{
    /// <summary>
    /// 2D Oriented Bounding Box in the horizontal XZ plane supporting arbitrary yaw angles.
    /// Compass yaw convention:
    ///   0 deg   = Facing North (-Z)
    ///   90 deg  = Facing East  (+X)
    ///   180 deg = Facing South (+Z)
    ///   270 deg = Facing West  (-X)
    /// </summary>
    public readonly struct Obb2D
    {
        public readonly float CenterX;
        public readonly float CenterZ;
        public readonly float Width;
        public readonly float Depth;
        public readonly float YawDegrees;

        public Obb2D(float centerX, float centerZ, float width, float depth, float yawDegrees)
        {
            CenterX = centerX;
            CenterZ = centerZ;
            Width = width;
            Depth = depth;
            YawDegrees = NormalizeYaw(yawDegrees);
        }

        public static float NormalizeYaw(float yawDeg)
        {
            float y = yawDeg % 360f;
            if (y < 0f) y += 360f;
            return y;
        }

        /// <summary>
        /// Forward unit vector in world (X, Z) corresponding to compass heading yawDeg.
        /// Local front of every device is +Z; rotating node by RotationDegrees.Y = 180 - yawDeg
        /// maps local +Z to (sin(yaw), 0, -cos(yaw)).
        /// </summary>
        public static Vector2 GetForwardXZ(float yawDeg)
        {
            float rad = Mathf.DegToRad(yawDeg);
            return new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
        }

        /// <summary>
        /// Local +X (right side of device when looking from behind toward its front? Wait:
        /// Rotating local +X by Ry = 180 - yaw maps (1,0,0) to (cos(Ry), 0, -sin(Ry))
        /// = (-cos(yaw), 0, -sin(yaw)).)
        /// </summary>
        public static Vector2 GetLocalRightXZ(float yawDeg)
        {
            float rad = Mathf.DegToRad(yawDeg);
            return new Vector2(-Mathf.Cos(rad), -Mathf.Sin(rad));
        }

        /// <summary>
        /// Converts compass heading yawDeg to Godot Node3D RotationDegrees.Y (where device local front is +Z).
        /// </summary>
        public static float YawToGodotRotationY(float yawDeg) => 180f - NormalizeYaw(yawDeg);

        /// <summary>
        /// Returns 4 corners in world (X, Z) ordered: FrontLeft, FrontRight, BackRight, BackLeft (device local frame).
        /// </summary>
        public void GetCorners(Span<Vector2> corners)
        {
            Vector2 fwd = GetForwardXZ(YawDegrees);
            Vector2 right = GetLocalRightXZ(YawDegrees);
            Vector2 center = new Vector2(CenterX, CenterZ);
            float hw = Width * 0.5f;
            float hd = Depth * 0.5f;

            corners[0] = center + fwd * hd - right * hw;
            corners[1] = center + fwd * hd + right * hw;
            corners[2] = center - fwd * hd + right * hw;
            corners[3] = center - fwd * hd - right * hw;
        }

        public void GetWorldAabbHalfExtents(out float extX, out float extZ)
        {
            float rad = Mathf.DegToRad(YawDegrees);
            float c = Mathf.Abs(Mathf.Cos(rad));
            float s = Mathf.Abs(Mathf.Sin(rad));
            extX = 0.5f * (Width * c + Depth * s);
            extZ = 0.5f * (Width * s + Depth * c);
        }

        public static void ClampInsideRoom(
            ref float cx,
            ref float cz,
            float width,
            float depth,
            float yawDeg,
            float halfRoomW,
            float halfRoomD,
            float wallMargin = 0.16f)
        {
            var obb = new Obb2D(cx, cz, width, depth, yawDeg);
            obb.GetWorldAabbHalfExtents(out float extX, out float extZ);
            float minX = -halfRoomW + extX + wallMargin;
            float maxX = halfRoomW - extX - wallMargin;
            float minZ = -halfRoomD + extZ + wallMargin;
            float maxZ = halfRoomD - extZ - wallMargin;

            cx = minX <= maxX ? Mathf.Clamp(cx, minX, maxX) : 0f;
            cz = minZ <= maxZ ? Mathf.Clamp(cz, minZ, maxZ) : 0f;
        }

        /// <summary>
        /// Clamps inside the room with zero wall margin and magnetically attaches the OBB flush
        /// against any perimeter wall it approaches within <paramref name="snapThreshold"/> meters.
        /// </summary>
        public static bool SnapFlushToRoomWalls(
            ref float cx,
            ref float cz,
            float width,
            float depth,
            float yawDeg,
            float halfRoomW,
            float halfRoomD,
            float snapThreshold = 0.28f)
        {
            var obb = new Obb2D(cx, cz, width, depth, yawDeg);
            obb.GetWorldAabbHalfExtents(out float extX, out float extZ);
            float minX = -halfRoomW + extX;
            float maxX = halfRoomW - extX;
            float minZ = -halfRoomD + extZ;
            float maxZ = halfRoomD - extZ;

            cx = minX <= maxX ? Mathf.Clamp(cx, minX, maxX) : 0f;
            cz = minZ <= maxZ ? Mathf.Clamp(cz, minZ, maxZ) : 0f;

            bool snapped = false;
            if (snapThreshold > 0f)
            {
                if (minX <= maxX)
                {
                    if (cx - minX <= snapThreshold) { cx = minX; snapped = true; }
                    else if (maxX - cx <= snapThreshold) { cx = maxX; snapped = true; }
                }
                if (minZ <= maxZ)
                {
                    if (cz - minZ <= snapThreshold) { cz = minZ; snapped = true; }
                    else if (maxZ - cz <= snapThreshold) { cz = maxZ; snapped = true; }
                }
            }
            return snapped;
        }

        public bool ContainsPoint(Vector2 worldXZ, float hitPadding = 0.04f)
        {
            Vector2 delta = worldXZ - new Vector2(CenterX, CenterZ);
            Vector2 right = GetLocalRightXZ(YawDegrees);
            Vector2 fwd = GetForwardXZ(YawDegrees);

            float projRight = Mathf.Abs(delta.Dot(right));
            float projFwd = Mathf.Abs(delta.Dot(fwd));
            return projRight <= (Width * 0.5f + hitPadding) &&
                   projFwd <= (Depth * 0.5f + hitPadding);
        }

        /// <summary>
        /// Exact 2D Separating Axis Theorem (SAT) overlap test between two arbitrarily rotated OBBs.
        /// </summary>
        public static bool Overlaps(in Obb2D a, in Obb2D b, float padding = 0.04f)
        {
            Span<Vector2> axes = stackalloc Vector2[4];
            axes[0] = GetLocalRightXZ(a.YawDegrees);
            axes[1] = GetForwardXZ(a.YawDegrees);
            axes[2] = GetLocalRightXZ(b.YawDegrees);
            axes[3] = GetForwardXZ(b.YawDegrees);

            Vector2 d = new Vector2(b.CenterX - a.CenterX, b.CenterZ - a.CenterZ);
            float aHw = a.Width * 0.5f + padding * 0.5f;
            float aHd = a.Depth * 0.5f + padding * 0.5f;
            float bHw = b.Width * 0.5f + padding * 0.5f;
            float bHd = b.Depth * 0.5f + padding * 0.5f;

            for (int i = 0; i < 4; i++)
            {
                Vector2 axis = axes[i];
                float dist = Mathf.Abs(d.Dot(axis));
                float rA = aHw * Mathf.Abs(axes[0].Dot(axis)) + aHd * Mathf.Abs(axes[1].Dot(axis));
                float rB = bHw * Mathf.Abs(axes[2].Dot(axis)) + bHd * Mathf.Abs(axes[3].Dot(axis));
                if (dist >= rA + rB)
                    return false;
            }
            return true;
        }
    }
}
