using System.Collections.Generic;
using BullPen.Devices;
using Godot;

namespace BullPen.Room
{
    /// <summary>
    /// Dynamically builds and resizes the raised-floor computer center:
    /// raised floor tiles + normal map, perimeter walls + IBM Blue stripe + baseboards,
    /// South observation glass wall + Exit door + outer corridor backdrop,
    /// acoustic ceiling + T-bar grid + fluorescent troffers + dynamic lights + WorldEnvironment.
    /// </summary>
    public partial class DynamicRoomArchitecture : Node3D
    {
        public float CurrentWidth { get; private set; } = 18.0f;
        public float CurrentDepth { get; private set; } = 14.0f;
        public float CurrentHeight { get; private set; } = 3.4f;

        public WorldEnvironment WorldEnvNode { get; private set; }
        public Godot.Environment RoomEnvironment { get; private set; }
        public IReadOnlyList<Light3D> ShadowKeyLights => _shadowKeyLights;
        public bool RoomLightsOn { get; private set; } = true;
        public bool DiscoSwitchVisible { get; private set; }
        public bool DiscoSwitchOn { get; private set; }

        private readonly List<Light3D> _shadowKeyLights = new List<Light3D>();
        private readonly List<Light3D> _allCeilingLights = new List<Light3D>();
        private Node3D _archRoot;

        // Wall switches beside the entry door
        private Node3D _roomLightLever;
        private StandardMaterial3D _roomLightLedMat;
        private Node3D _discoSwitchRoot;
        private CollisionShape3D _discoSwitchCol;
        private Node3D _discoLever;
        private StandardMaterial3D _discoLedMat;

        private StandardMaterial3D _matFloor;
        private StandardMaterial3D _matCeiling;
        private StandardMaterial3D _matWall;
        private StandardMaterial3D _matIbmBlue;
        private StandardMaterial3D _matCharcoal;
        private StandardMaterial3D _matAluminum;
        private StandardMaterial3D _matGlass;
        private StandardMaterial3D _matTroffer;
        private StandardMaterial3D _matExitSign;
        private StandardMaterial3D _matHallWalnut;
        private StandardMaterial3D _matHallCarpet;
        private StandardMaterial3D _matLed;

        // Live 3D analog wall clock hands (updated once per second to local system time)
        private Node3D _clockHourHand;
        private Node3D _clockMinHand;
        private Node3D _clockSecHand;
        private int _lastClockSecond = -1;

        public void Initialize(DeviceMaterialPalette palette)
        {
            BuildMaterials(palette);
            EnsureEnvironment();
            RebuildDimensions(CurrentWidth, CurrentDepth, CurrentHeight);
        }

        private void BuildMaterials(DeviceMaterialPalette p)
        {
            var ceilTex = p.LoadTex("res://Assets/Textures/acoustic_ceiling_tile.png");
            var exitTex = p.LoadTex("res://Assets/Textures/exit_sign.png");

            BuildIndustrialCarpetFloorTextures(out var carpetTex, out var carpetNorm);

            _matFloor = new StandardMaterial3D
            {
                AlbedoColor = Colors.White,
                AlbedoTexture = carpetTex,
                Metallic = 0.0f,
                Roughness = 0.94f,
                MetallicSpecular = 0.08f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic
            };
            if (carpetNorm != null)
            {
                _matFloor.NormalEnabled = true;
                _matFloor.NormalTexture = carpetNorm;
                _matFloor.NormalScale = 0.55f;
            }

            _matCeiling = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.86f, 0.85f, 0.82f),
                AlbedoTexture = ceilTex,
                Metallic = 0f,
                Roughness = 0.92f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic
            };

            _matWall = DeviceMaterialPalette.MakeLit(new Color(0.66f, 0.67f, 0.65f), null, 0f, 0.12f);
            _matIbmBlue = p.IbmBlue;
            _matCharcoal = p.Charcoal;
            _matAluminum = p.Aluminum;
            _matGlass = DeviceMaterialPalette.MakeTransparent(new Color(0.45f, 0.68f, 0.82f, 0.24f), 0.92f);
            _matTroffer = DeviceMaterialPalette.MakeEmissive(new Color(0.95f, 0.93f, 0.88f), new Color(0.95f, 0.92f, 0.86f), 0.95f);
            _matExitSign = DeviceMaterialPalette.MakeLit(Colors.White, exitTex, 0.05f, 0.65f, emissive: true, emEnergy: 0.72f, doubleSided: true);
            _matHallWalnut = DeviceMaterialPalette.MakeLit(new Color(0.30f, 0.20f, 0.13f), null, 0.06f, 0.34f);
            _matHallCarpet = DeviceMaterialPalette.MakeLit(new Color(0.20f, 0.22f, 0.21f), null, 0.0f, 0.08f);
            _matLed = p.Led;
        }

        /// <summary>
        /// Generates a seamless 256x256 industrial gray loop-pile carpet tile texture
        /// (2x2 raised-floor carpet modules with subtle alternating weave direction,
        /// speckled charcoal/slate fibers, recessed tile seams, and a matching normal map).
        /// </summary>
        private static void BuildIndustrialCarpetFloorTextures(out ImageTexture albedoTex, out ImageTexture normalTex)
        {
            const int size = 256;
            const int half = size / 2;
            var albedoBytes = new byte[size * size * 4];
            var height = new float[size * size];

            static uint Hash(uint x, uint y, uint seed)
            {
                uint h = x * 374761393u + y * 668265263u + seed * 1442695041u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }

            for (int y = 0; y < size; y++)
            {
                int tileY = y / half;
                int ly = y % half;
                for (int x = 0; x < size; x++)
                {
                    int tileX = x / half;
                    int lx = x % half;
                    bool altWeave = ((tileX + tileY) & 1) == 1;

                    // Subtle recessed raised-floor carpet tile seam
                    bool isSeam = lx == 0 || ly == 0 || lx == half - 1 || ly == half - 1;
                    bool isNearSeam = lx == 1 || ly == 1 || lx == half - 2 || ly == half - 2;

                    // Industrial loop-pile ribbed weave (alternating X/Y per tile like commercial carpet tiles)
                    int ribCoord = altWeave ? ly : lx;
                    int crossCoord = altWeave ? lx : ly;
                    float rib = ((ribCoord & 3) < 2) ? 0.032f : -0.028f;
                    float loopKnot = (((crossCoord + (ribCoord >> 1)) & 3) == 0) ? 0.022f : -0.012f;

                    // Fine heather fiber speckle (charcoal + medium gray + subtle light gray flecks)
                    float n1 = (Hash((uint)x, (uint)y, 11u) & 0xFF) / 255f - 0.5f;
                    float n2 = (Hash((uint)(x >> 1), (uint)(y >> 1), 37u) & 0xFF) / 255f - 0.5f;
                    float n3 = (Hash((uint)(x >> 2), (uint)(y >> 2), 73u) & 0xFF) / 255f - 0.5f;

                    // Slight per-tile shade variation for authentic modular carpet tile look
                    float tileShift = altWeave ? -0.015f : 0.015f;

                    float shade = 0.36f + tileShift + rib + loopKnot + n1 * 0.11f + n2 * 0.06f + n3 * 0.04f;
                    if (isSeam) shade *= 0.58f;
                    else if (isNearSeam) shade *= 0.84f;

                    shade = Mathf.Clamp(shade, 0.12f, 0.62f);
                    height[y * size + x] = shade;

                    // Cool-neutral industrial gray with very slight blue-slate undertone
                    byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(shade * 246f), 0, 255);
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(shade * 250f), 0, 255);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(shade * 255f), 0, 255);

                    int off = (y * size + x) * 4;
                    albedoBytes[off] = r;
                    albedoBytes[off + 1] = g;
                    albedoBytes[off + 2] = b;
                    albedoBytes[off + 3] = 255;
                }
            }

            var normBytes = new byte[size * size * 4];
            const float strength = 2.6f;
            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;
                    float dx = (height[y * size + xp] - height[y * size + xm]) * strength;
                    float dy = (height[yp * size + x] - height[ym * size + x]) * strength;
                    var n = new Vector3(-dx, -dy, 1.0f).Normalized();

                    int off = (y * size + x) * 4;
                    normBytes[off] = (byte)Mathf.Clamp(Mathf.RoundToInt((n.X * 0.5f + 0.5f) * 255f), 0, 255);
                    normBytes[off + 1] = (byte)Mathf.Clamp(Mathf.RoundToInt((n.Y * 0.5f + 0.5f) * 255f), 0, 255);
                    normBytes[off + 2] = (byte)Mathf.Clamp(Mathf.RoundToInt((n.Z * 0.5f + 0.5f) * 255f), 0, 255);
                    normBytes[off + 3] = 255;
                }
            }

            var albedoImg = Image.CreateFromData(size, size, false, Image.Format.Rgba8, albedoBytes);
            albedoImg.GenerateMipmaps();
            albedoTex = ImageTexture.CreateFromImage(albedoImg);

            var normImg = Image.CreateFromData(size, size, false, Image.Format.Rgba8, normBytes);
            normImg.GenerateMipmaps();
            normalTex = ImageTexture.CreateFromImage(normImg);
        }

        private void EnsureEnvironment()
        {
            if (WorldEnvNode != null) return;

            var skyMat = new ProceduralSkyMaterial
            {
                SkyTopColor = new Color(0.18f, 0.24f, 0.34f),
                SkyHorizonColor = new Color(0.28f, 0.33f, 0.40f),
                GroundBottomColor = new Color(0.08f, 0.09f, 0.11f),
                GroundHorizonColor = new Color(0.18f, 0.20f, 0.24f)
            };

            RoomEnvironment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky { SkyMaterial = skyMat },
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.30f, 0.31f, 0.33f),
                AmbientLightEnergy = 0.55f,
                TonemapMode = Godot.Environment.ToneMapper.Aces,
                SsaoEnabled = true,
                SsaoRadius = 1.0f,
                SsaoIntensity = 1.1f,
                GlowEnabled = true,
                GlowIntensity = 0.18f,
                GlowBloom = 0.06f,
                AdjustmentEnabled = true,
                AdjustmentBrightness = 1.0f
            };

            WorldEnvNode = new WorldEnvironment
            {
                Name = "WorldEnvironment",
                Environment = RoomEnvironment
            };
            AddChild(WorldEnvNode);
        }

        public void RebuildDimensions(float width, float depth, float height = 3.4f)
        {
            CurrentWidth = Mathf.Clamp(width, 8f, 44f);
            CurrentDepth = Mathf.Clamp(depth, 8f, 38f);
            CurrentHeight = Mathf.Clamp(height, 2.8f, 4.6f);

            if (_archRoot != null)
            {
                RemoveChild(_archRoot);
                _archRoot.QueueFree();
            }
            _shadowKeyLights.Clear();
            _allCeilingLights.Clear();

            _archRoot = new Node3D { Name = "ArchitectureGeometry" };
            AddChild(_archRoot);

            float w = CurrentWidth;
            float d = CurrentDepth;
            float h = CurrentHeight;
            float hw = w * 0.5f;
            float hd = d * 0.5f;

            // 1. Raised Floor Deck (PlaneMesh facing +Y, UV scaled so tiles remain 0.6m-ish regardless of room size)
            _matFloor.Uv1Scale = new Vector3(w * 0.5f, d * 0.5f, 1f);
            var floorMesh = new PlaneMesh { Size = new Vector2(w, d) };
            var floorMi = new MeshInstance3D
            {
                Name = "RaisedFloor",
                Mesh = floorMesh,
                MaterialOverride = _matFloor,
                Position = Vector3.Zero
            };
            _archRoot.AddChild(floorMi);
            AddStaticBoxCollider("FloorCollider", new Vector3(0f, -0.15f, 0f), new Vector3(w + 2f, 0.3f, d + 2f));

            // 2. Acoustic Ceiling Deck (PlaneMesh facing -Y)
            _matCeiling.Uv1Scale = new Vector3(w, d, 1f);
            var ceilMesh = new PlaneMesh { Size = new Vector2(w, d) };
            var ceilMi = new MeshInstance3D
            {
                Name = "AcousticCeiling",
                Mesh = ceilMesh,
                MaterialOverride = _matCeiling,
                Position = new Vector3(0f, h, 0f),
                RotationDegrees = new Vector3(180f, 0f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _archRoot.AddChild(ceilMi);

            // Suspended Ceiling Aluminum T-Bar Grid
            var gridRoot = new Node3D { Name = "CeilingTBarGrid" };
            _archRoot.AddChild(gridRoot);
            for (float gx = -hw + 1.2f; gx < hw - 0.4f; gx += 1.2f)
                AddStaticMeshBox($"TBarX_{gx:0.0}", gridRoot, new Vector3(gx, h - 0.005f, 0f), new Vector3(0.025f, 0.01f, d), _matAluminum, false);
            for (float gz = -hd + 1.2f; gz < hd - 0.4f; gz += 1.2f)
                AddStaticMeshBox($"TBarZ_{gz:0.0}", gridRoot, new Vector3(0f, h - 0.005f, gz), new Vector3(w, 0.01f, 0.025f), _matAluminum, false);

            // 3. Solid Perimeter Walls: North (-Z), East (+X), West (-X)
            AddStaticMeshBox("Wall_North", _archRoot, new Vector3(0f, h * 0.5f, -hd - 0.1f), new Vector3(w + 0.4f, h, 0.2f), _matWall, true);
            AddStaticMeshBox("Wall_East", _archRoot, new Vector3(hw + 0.1f, h * 0.5f, 0f), new Vector3(0.2f, h, d), _matWall, true);
            AddStaticMeshBox("Wall_West", _archRoot, new Vector3(-hw - 0.1f, h * 0.5f, 0f), new Vector3(0.2f, h, d), _matWall, true);

            // IBM Blue Wall Accent Stripes (y = 1.05m) & Charcoal Cove Baseboards
            AddStaticMeshBox("BlueStripe_North", _archRoot, new Vector3(0f, 1.05f, -hd + 0.01f), new Vector3(w, 0.12f, 0.02f), _matIbmBlue, false);
            AddStaticMeshBox("BlueStripe_East", _archRoot, new Vector3(hw - 0.01f, 1.05f, 0f), new Vector3(0.02f, 0.12f, d), _matIbmBlue, false);
            AddStaticMeshBox("BlueStripe_West", _archRoot, new Vector3(-hw + 0.01f, 1.05f, 0f), new Vector3(0.02f, 0.12f, d), _matIbmBlue, false);

            AddStaticMeshBox("Baseboard_North", _archRoot, new Vector3(0f, 0.07f, -hd + 0.015f), new Vector3(w, 0.14f, 0.03f), _matCharcoal, false);
            AddStaticMeshBox("Baseboard_East", _archRoot, new Vector3(hw - 0.015f, 0.07f, 0f), new Vector3(0.03f, 0.14f, d), _matCharcoal, false);
            AddStaticMeshBox("Baseboard_West", _archRoot, new Vector3(-hw + 0.015f, 0.07f, 0f), new Vector3(0.03f, 0.14f, d), _matCharcoal, false);

            // Overhead PA Intercom Speaker mounted high on the North wall
            var paRoot = new Node3D { Name = "OverheadPaSpeaker", Position = new Vector3(-1.4f, h - 0.52f, -hd + 0.035f) };
            _archRoot.AddChild(paRoot);
            AddStaticMeshBox("PaCabinet", paRoot, Vector3.Zero, new Vector3(0.32f, 0.24f, 0.07f), _matAluminum, false);
            AddStaticMeshBox("PaGrille", paRoot, new Vector3(0f, 0f, 0.038f), new Vector3(0.26f, 0.18f, 0.01f), _matCharcoal, false);
            for (int sl = -3; sl <= 3; sl++)
                AddStaticMeshBox($"PaSlat_{sl + 3}", paRoot, new Vector3(0f, sl * 0.022f, 0.044f), new Vector3(0.24f, 0.006f, 0.006f), _matAluminum, false);

            // Working 3D Analog Wall Clock mounted high on the North wall (real local time)
            BuildWallClock(new Vector3(1.4f, h - 0.52f, -hd + 0.03f));

            // 4. South Observation Glass Wall (+Z) + Security Exit Door + Outer Corridor
            BuildSouthObservationWall(w, d, h, hw, hd);

            // 5. Dynamic Fluorescent Troffers & Ceiling Lights
            BuildCeilingLighting(w, d, h, hw, hd);

            // Re-apply current room light & disco switch states after rebuild
            ApplyRoomLightsState();
            ApplyDiscoSwitchVisuals();
        }

        public void SetRoomLightsOn(bool on)
        {
            RoomLightsOn = on;
            ApplyRoomLightsState();
        }

        public void ToggleRoomLights() => SetRoomLightsOn(!RoomLightsOn);

        public void SetDiscoSwitchState(bool installed, bool active)
        {
            DiscoSwitchVisible = installed;
            DiscoSwitchOn = installed && active;
            ApplyDiscoSwitchVisuals();
        }

        private void ApplyRoomLightsState()
        {
            for (int i = 0; i < _allCeilingLights.Count; i++)
            {
                if (GodotObject.IsInstanceValid(_allCeilingLights[i]))
                    _allCeilingLights[i].Visible = RoomLightsOn;
            }
            if (_matTroffer != null)
            {
                _matTroffer.EmissionEnergyMultiplier = RoomLightsOn ? 0.95f : 0.0f;
                _matTroffer.AlbedoColor = RoomLightsOn
                    ? new Color(0.95f, 0.93f, 0.88f)
                    : new Color(0.46f, 0.46f, 0.44f);
            }
            if (RoomEnvironment != null)
            {
                RoomEnvironment.AmbientLightEnergy = RoomLightsOn ? 0.55f : 0.08f;
            }
            if (_roomLightLever != null && GodotObject.IsInstanceValid(_roomLightLever))
                _roomLightLever.RotationDegrees = new Vector3(RoomLightsOn ? -24f : 24f, 0f, 0f);
            if (_roomLightLedMat != null)
            {
                Color c = RoomLightsOn ? new Color(0.30f, 0.95f, 0.45f) : new Color(0.85f, 0.22f, 0.18f);
                _roomLightLedMat.AlbedoColor = c;
                _roomLightLedMat.Emission = c;
                _roomLightLedMat.EmissionEnergyMultiplier = RoomLightsOn ? 1.8f : 0.6f;
            }
        }

        private void ApplyDiscoSwitchVisuals()
        {
            if (_discoSwitchRoot != null && GodotObject.IsInstanceValid(_discoSwitchRoot))
                _discoSwitchRoot.Visible = DiscoSwitchVisible;
            if (_discoSwitchCol != null && GodotObject.IsInstanceValid(_discoSwitchCol))
                _discoSwitchCol.Disabled = !DiscoSwitchVisible;
            if (_discoLever != null && GodotObject.IsInstanceValid(_discoLever))
                _discoLever.RotationDegrees = new Vector3(DiscoSwitchOn ? -24f : 24f, 0f, 0f);
            if (_discoLedMat != null)
            {
                Color c = DiscoSwitchOn ? new Color(0.95f, 0.25f, 0.92f) : new Color(0.32f, 0.28f, 0.36f);
                _discoLedMat.AlbedoColor = c;
                _discoLedMat.Emission = c;
                _discoLedMat.EmissionEnergyMultiplier = DiscoSwitchOn ? 2.4f : 0.25f;
            }
        }

        private void BuildSouthObservationWall(float w, float d, float h, float hw, float hd)
        {
            var southRoot = new Node3D
            {
                Name = "SouthObservationWall",
                Position = new Vector3(0f, 0f, hd)
            };
            _archRoot.AddChild(southRoot);

            float headerH = Mathf.Max(0.35f, h - 2.90f);
            float glassH = Mathf.Max(1.0f, h - 1.0f - headerH);
            float glassCenterY = 1.0f + glassH * 0.5f;

            // Pony wall, windowsill, upper header, glass wall, collider
            AddStaticMeshBox("South_LowerWall", southRoot, new Vector3(0f, 0.5f, 0.1f), new Vector3(w + 0.4f, 1.0f, 0.2f), _matWall, false);
            AddStaticMeshBox("South_WindowSill", southRoot, new Vector3(0f, 1.01f, 0.08f), new Vector3(w, 0.04f, 0.26f), _matAluminum, false);
            AddStaticMeshBox("South_UpperHeader", southRoot, new Vector3(0f, h - headerH * 0.5f, 0.1f), new Vector3(w + 0.4f, headerH, 0.2f), _matWall, false);
            AddStaticMeshBox("South_GlassWindow", southRoot, new Vector3(0f, glassCenterY, 0.08f), new Vector3(w - 0.2f, glassH, 0.04f), _matGlass, false);
            AddStaticBoxCollider("South_WallCollider", new Vector3(0f, h * 0.5f, hd + 0.1f), new Vector3(w + 0.4f, h, 0.2f));

            // Door piers flanking centered Exit Door
            AddStaticMeshBox("South_DoorPierL", southRoot, new Vector3(-1.11f, glassCenterY, 0.06f), new Vector3(0.90f, glassH, 0.22f), _matWall, false);
            AddStaticMeshBox("South_DoorPierLTrim", southRoot, new Vector3(-1.56f, glassCenterY, 0.04f), new Vector3(0.05f, glassH + 0.02f, 0.24f), _matAluminum, false);
            AddStaticMeshBox("South_DoorPierR", southRoot, new Vector3(1.16f, glassCenterY, 0.06f), new Vector3(1.00f, glassH, 0.22f), _matWall, false);
            AddStaticMeshBox("South_DoorPierRTrim", southRoot, new Vector3(1.66f, glassCenterY, 0.04f), new Vector3(0.05f, glassH + 0.02f, 0.24f), _matAluminum, false);

            // Mullions every 2m across observation glass
            for (float mx = -Mathf.Floor((hw - 1f) / 2f) * 2f; mx <= hw - 1f; mx += 2f)
            {
                if (Mathf.Abs(mx) < 1.8f) continue;
                AddStaticMeshBox($"South_Mullion_{mx:0}", southRoot, new Vector3(mx, glassCenterY, 0.06f), new Vector3(0.06f, glassH + 0.04f, 0.08f), _matAluminum, false);
            }

            // Centered Security Exit Door + glowing EXIT sign
            var doorRoot = new Node3D { Name = "ExitDoor", Position = new Vector3(0f, 0f, -0.05f) };
            southRoot.AddChild(doorRoot);
            AddStaticMeshBox("DoorFrameLeft", doorRoot, new Vector3(-0.62f, 1.12f, 0f), new Vector3(0.09f, 2.24f, 0.14f), _matAluminum, false);
            AddStaticMeshBox("DoorFrameRight", doorRoot, new Vector3(0.62f, 1.12f, 0f), new Vector3(0.09f, 2.24f, 0.14f), _matAluminum, false);
            AddStaticMeshBox("DoorFrameTop", doorRoot, new Vector3(0f, 2.26f, 0f), new Vector3(1.33f, 0.10f, 0.14f), _matAluminum, false);
            AddStaticMeshBox("DoorLeaf", doorRoot, new Vector3(0f, 1.10f, 0.02f), new Vector3(1.14f, 2.18f, 0.06f), _matCharcoal, false);
            AddStaticMeshBox("DoorWindowPane", doorRoot, new Vector3(0f, 1.56f, -0.015f), new Vector3(0.72f, 0.82f, 0.02f), _matGlass, false);
            AddStaticMeshBox("PushBar", doorRoot, new Vector3(0f, 0.96f, -0.06f), new Vector3(0.92f, 0.08f, 0.06f), _matAluminum, false);
            AddStaticMeshBox("BadgeReader", doorRoot, new Vector3(0.84f, 1.18f, -0.04f), new Vector3(0.14f, 0.22f, 0.05f), _matCharcoal, false);
            AddStaticMeshBox("BadgeLed", doorRoot, new Vector3(0.84f, 1.24f, -0.07f), new Vector3(0.05f, 0.025f, 0.015f), _matLed, false);
            AddStaticMeshBox("ExitSignBox", doorRoot, new Vector3(0f, 2.52f, -0.04f), new Vector3(0.56f, 0.22f, 0.07f), _matCharcoal, false);
            // Use a QuadMesh (full 0..1 UVs) facing -Z into the room instead of BoxMesh (which maps 3x2 atlas UVs per face)
            var exitFace = new MeshInstance3D
            {
                Name = "ExitSignFace",
                Mesh = new QuadMesh { Size = new Vector2(0.52f, 0.19f) },
                MaterialOverride = _matExitSign,
                Position = new Vector3(0f, 2.52f, -0.078f),
                RotationDegrees = new Vector3(0f, 180f, 0f)
            };
            doorRoot.AddChild(exitFace);

            // Wall Switch Panel on left door pier beside the Entry/Exit Door (facing -Z into the room)
            BuildEntryWallSwitches(southRoot);

            // Outer Observation Corridor behind South Glass
            const float hallDepth = 3.2f;
            var hallRoot = new Node3D { Name = "OuterObservationHallway" };
            southRoot.AddChild(hallRoot);
            AddStaticMeshBox("Hall_Floor", hallRoot, new Vector3(0f, -0.05f, 0.2f + hallDepth * 0.5f), new Vector3(w + 0.4f, 0.1f, hallDepth), _matHallCarpet, false);
            AddStaticMeshBox("Hall_Ceiling", hallRoot, new Vector3(0f, h - 0.15f, 0.2f + hallDepth * 0.5f), new Vector3(w + 0.4f, 0.12f, hallDepth), _matWall, false);
            AddStaticMeshBox("Hall_BackWall", hallRoot, new Vector3(0f, h * 0.5f, 0.2f + hallDepth), new Vector3(w + 0.4f, h, 0.16f), _matHallWalnut, false);
            AddStaticMeshBox("Hall_EastEnd", hallRoot, new Vector3(hw + 0.1f, h * 0.5f, 0.2f + hallDepth * 0.5f), new Vector3(0.2f, h, hallDepth), _matWall, false);
            AddStaticMeshBox("Hall_WestEnd", hallRoot, new Vector3(-hw - 0.1f, h * 0.5f, 0.2f + hallDepth * 0.5f), new Vector3(0.2f, h, hallDepth), _matWall, false);

            var hallLight = new OmniLight3D
            {
                Name = "HallWarmLight",
                Position = new Vector3(0f, Mathf.Min(2.45f, h - 0.4f), 1.8f),
                LightColor = new Color(1.0f, 0.86f, 0.66f),
                LightEnergy = 1.6f,
                OmniRange = Mathf.Max(10f, w * 0.7f),
                ShadowEnabled = false
            };
            hallRoot.AddChild(hallLight);
        }

        private void BuildCeilingLighting(float w, float d, float h, float hw, float hd)
        {
            var lightsRoot = new Node3D { Name = "CeilingLighting" };
            _archRoot.AddChild(lightsRoot);

            int cols = Mathf.Clamp(Mathf.RoundToInt(w / 4.5f), 2, 7);
            int rows = Mathf.Clamp(Mathf.RoundToInt(d / 4.5f), 2, 6);

            float stepX = w / (cols + 0.35f);
            float stepZ = d / (rows + 0.35f);

            int shadowCount = 0;
            for (int ix = 0; ix < cols; ix++)
            {
                float lx = -((cols - 1) * 0.5f) * stepX + ix * stepX;
                for (int iz = 0; iz < rows; iz++)
                {
                    float lz = -((rows - 1) * 0.5f) * stepZ + iz * stepZ;

                    AddStaticMeshBox($"TrofferFrame_{ix}_{iz}", lightsRoot, new Vector3(lx, h - 0.01f, lz), new Vector3(1.28f, 0.03f, 0.68f), _matAluminum, false);
                    AddStaticMeshBox($"Troffer_{ix}_{iz}", lightsRoot, new Vector3(lx, h - 0.025f, lz), new Vector3(1.20f, 0.03f, 0.60f), _matTroffer, false);

                    bool makeShadowKey = ((ix + iz) % 2 == 0) && shadowCount < 4;
                    if (makeShadowKey)
                    {
                        shadowCount++;
                        var spot = new SpotLight3D
                        {
                            Name = $"KeySpot_{ix}_{iz}",
                            Position = new Vector3(lx, h - 0.18f, lz),
                            RotationDegrees = new Vector3(-90f, 0f, 0f),
                            LightColor = new Color(0.98f, 0.95f, 0.89f),
                            LightEnergy = 1.45f,
                            SpotRange = Mathf.Max(9.0f, h * 3.0f),
                            SpotAngle = 78f,
                            SpotAngleAttenuation = 0.85f,
                            ShadowEnabled = true,
                            ShadowBias = 0.08f,
                            ShadowNormalBias = 1.5f,
                            ShadowBlur = 1.5f
                        };
                        lightsRoot.AddChild(spot);
                        _shadowKeyLights.Add(spot);
                        _allCeilingLights.Add(spot);
                    }
                    else
                    {
                        var omni = new OmniLight3D
                        {
                            Name = $"FillLight_{ix}_{iz}",
                            Position = new Vector3(lx, h - 0.22f, lz),
                            LightColor = new Color(0.98f, 0.95f, 0.89f),
                            LightEnergy = 0.62f,
                            OmniRange = 9.0f,
                            OmniAttenuation = 1.35f,
                            ShadowEnabled = false
                        };
                        lightsRoot.AddChild(omni);
                        _allCeilingLights.Add(omni);
                    }
                }
            }
        }

        private void BuildEntryWallSwitches(Node3D southRoot)
        {
            // Mounted on the left entry door pier (South_DoorPierL, front face at z = -0.05) facing -Z into the room
            _roomLightLedMat = DeviceMaterialPalette.MakeEmissive(new Color(0.30f, 0.95f, 0.45f), new Color(0.30f, 0.95f, 0.45f), 1.8f);
            _discoLedMat = DeviceMaterialPalette.MakeEmissive(new Color(0.32f, 0.28f, 0.36f), new Color(0.32f, 0.28f, 0.36f), 0.25f);

            // 1. Room Lights Wall Switch (always present beside the entry door)
            var roomSw = CreateWallSwitchUnit(
                "RoomLightsSwitch", southRoot,
                new Vector3(-0.88f, 1.24f, -0.056f),
                "ROOM\nLIGHTS", "room_lights",
                _roomLightLedMat, out _roomLightLever, out _);

            // 2. Disco Ball Wall Switch (visible beside Room Lights switch whenever a Disco Ball is installed)
            _discoSwitchRoot = CreateWallSwitchUnit(
                "DiscoBallSwitch", southRoot,
                new Vector3(-1.06f, 1.24f, -0.056f),
                "DISCO\nBALL", "disco_ball",
                _discoLedMat, out _discoLever, out _discoSwitchCol);
            _discoSwitchRoot.Visible = DiscoSwitchVisible;
            if (_discoSwitchCol != null) _discoSwitchCol.Disabled = !DiscoSwitchVisible;
        }

        private Node3D CreateWallSwitchUnit(
            string name, Node3D parent, Vector3 pos,
            string caption, string switchId,
            StandardMaterial3D ledMat,
            out Node3D leverPivot,
            out CollisionShape3D colliderShape)
        {
            var root = new Node3D { Name = name, Position = pos };
            parent.AddChild(root);

            // Brushed aluminum wall plate + recessed charcoal switch frame
            AddStaticMeshBox("WallPlate", root, new Vector3(0f, 0f, 0f), new Vector3(0.13f, 0.18f, 0.014f), _matAluminum, false);
            AddStaticMeshBox("SwitchBezel", root, new Vector3(0f, -0.018f, -0.008f), new Vector3(0.052f, 0.076f, 0.010f), _matCharcoal, false);

            // Physical toggle lever pivoting around X
            leverPivot = new Node3D { Name = "ToggleLeverPivot", Position = new Vector3(0f, -0.018f, -0.013f) };
            root.AddChild(leverPivot);
            AddStaticMeshBox("ToggleBat", leverPivot, new Vector3(0f, 0f, -0.014f), new Vector3(0.024f, 0.016f, 0.032f), _matWall, false);

            // Pilot indicator LED above the switch
            AddStaticMeshBox("PilotLed", root, new Vector3(0f, 0.038f, -0.009f), new Vector3(0.022f, 0.010f, 0.006f), ledMat, false);

            // Crisp readable 3D label above the switch plate (facing -Z into the room)
            var lbl = new Label3D
            {
                Name = "SwitchLabel",
                Text = caption,
                FontSize = 24,
                PixelSize = 0.0012f,
                Position = new Vector3(0f, 0.118f, -0.008f),
                RotationDegrees = new Vector3(0f, 180f, 0f),
                Modulate = new Color(0.92f, 0.95f, 0.98f),
                OutlineSize = 6,
                OutlineModulate = new Color(0.08f, 0.10f, 0.12f)
            };
            root.AddChild(lbl);

            // Interactive StaticBody3D collider for crosshair raycast + E/Click toggle
            var sb = new StaticBody3D { Name = $"{name}_Collider" };
            sb.SetMeta("wall_switch", switchId);
            colliderShape = new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(0.15f, 0.22f, 0.08f) }
            };
            sb.AddChild(colliderShape);
            root.AddChild(sb);

            return root;
        }

        private void AddStaticMeshBox(string name, Node3D parent, Vector3 pos, Vector3 size, StandardMaterial3D mat, bool withCollision)
        {
            var mi = new MeshInstance3D
            {
                Name = name,
                Mesh = new BoxMesh { Size = size },
                MaterialOverride = mat,
                Position = pos
            };
            parent.AddChild(mi);

            if (withCollision)
            {
                var sb = new StaticBody3D { Name = name + "_Body", Position = pos };
                var cs = new CollisionShape3D { Shape = new BoxShape3D { Size = size } };
                sb.AddChild(cs);
                parent.AddChild(sb);
            }
        }

        private void BuildWallClock(Vector3 pos)
        {
            var clockRoot = new Node3D { Name = "WallClock", Position = pos };
            _archRoot.AddChild(clockRoot);

            var matFace = DeviceMaterialPalette.MakeLit(new Color(0.95f, 0.94f, 0.90f), null, 0.02f, 0.40f);
            var matHand = DeviceMaterialPalette.MakeLit(new Color(0.08f, 0.09f, 0.11f), null, 0.10f, 0.45f);
            var matSec = DeviceMaterialPalette.MakeLit(new Color(0.84f, 0.14f, 0.12f), null, 0.08f, 0.55f);

            // Outer cylindrical bezel + white clock dial facing +Z into the room
            var rim = new MeshInstance3D
            {
                Name = "ClockRim",
                Mesh = new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.22f, Height = 0.055f, RadialSegments = 28 },
                MaterialOverride = _matCharcoal,
                RotationDegrees = new Vector3(90f, 0f, 0f)
            };
            clockRoot.AddChild(rim);

            var face = new MeshInstance3D
            {
                Name = "ClockFace",
                Mesh = new CylinderMesh { TopRadius = 0.195f, BottomRadius = 0.195f, Height = 0.01f, RadialSegments = 28 },
                MaterialOverride = matFace,
                Position = new Vector3(0f, 0f, 0.026f),
                RotationDegrees = new Vector3(90f, 0f, 0f)
            };
            clockRoot.AddChild(face);

            // 12 hour tick marks
            for (int hIdx = 0; hIdx < 12; hIdx++)
            {
                float ang = hIdx * Mathf.Tau / 12f;
                bool major = (hIdx % 3) == 0;
                float r = 0.165f;
                var tick = new MeshInstance3D
                {
                    Name = $"ClockTick_{hIdx}",
                    Mesh = new BoxMesh { Size = new Vector3(major ? 0.012f : 0.007f, major ? 0.032f : 0.020f, 0.004f) },
                    MaterialOverride = matHand,
                    Position = new Vector3(Mathf.Sin(ang) * r, Mathf.Cos(ang) * r, 0.033f),
                    RotationDegrees = new Vector3(0f, 0f, -hIdx * 30f)
                };
                clockRoot.AddChild(tick);
            }

            // Hour, Minute, and Red Second hand pivots (clockwise = -Z rotation when facing +Z)
            _clockHourHand = new Node3D { Name = "HourHand", Position = new Vector3(0f, 0f, 0.036f) };
            clockRoot.AddChild(_clockHourHand);
            AddStaticMeshBox("HourBar", _clockHourHand, new Vector3(0f, 0.052f, 0f), new Vector3(0.014f, 0.105f, 0.004f), matHand, false);

            _clockMinHand = new Node3D { Name = "MinHand", Position = new Vector3(0f, 0f, 0.040f) };
            clockRoot.AddChild(_clockMinHand);
            AddStaticMeshBox("MinBar", _clockMinHand, new Vector3(0f, 0.072f, 0f), new Vector3(0.010f, 0.145f, 0.004f), matHand, false);

            _clockSecHand = new Node3D { Name = "SecHand", Position = new Vector3(0f, 0f, 0.044f) };
            clockRoot.AddChild(_clockSecHand);
            AddStaticMeshBox("SecBar", _clockSecHand, new Vector3(0f, 0.068f, 0f), new Vector3(0.005f, 0.160f, 0.003f), matSec, false);

            // Center pin cap
            var pin = new MeshInstance3D
            {
                Name = "ClockCenterPin",
                Mesh = new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.012f, Height = 0.016f, RadialSegments = 12 },
                MaterialOverride = _matAluminum,
                Position = new Vector3(0f, 0f, 0.042f),
                RotationDegrees = new Vector3(90f, 0f, 0f)
            };
            clockRoot.AddChild(pin);

            _lastClockSecond = -1;
            UpdateWallClockHands();
        }

        private void UpdateWallClockHands()
        {
            if (_clockHourHand == null || !GodotObject.IsInstanceValid(_clockHourHand)) return;
            var now = System.DateTime.Now;
            if (now.Second == _lastClockSecond) return;
            _lastClockSecond = now.Second;

            float secDeg = now.Second * 6f;
            float minDeg = (now.Minute + now.Second / 60f) * 6f;
            float hrDeg = ((now.Hour % 12) + now.Minute / 60f) * 30f;

            _clockSecHand.RotationDegrees = new Vector3(0f, 0f, -secDeg);
            _clockMinHand.RotationDegrees = new Vector3(0f, 0f, -minDeg);
            _clockHourHand.RotationDegrees = new Vector3(0f, 0f, -hrDeg);
        }

        public override void _Process(double delta)
        {
            UpdateWallClockHands();
        }

        private void AddStaticBoxCollider(string name, Vector3 pos, Vector3 size)
        {
            var sb = new StaticBody3D { Name = name, Position = pos };
            var cs = new CollisionShape3D { Shape = new BoxShape3D { Size = size } };
            sb.AddChild(cs);
            _archRoot.AddChild(sb);
        }
    }
}
