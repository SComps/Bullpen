using BullPen.Core;
using Godot;

namespace BullPen.Devices
{
    /// <summary>
    /// Faithful Godot 4.7 C# port of the sculpted 3D terminal and printer models from
    /// E:\ComputerRoom\Assets\Scripts\Devices\DeviceModelBuilder.cs.
    /// Every device's local front faces +Z, +Y is up, +X is right.
    /// </summary>
    public static class DeviceModelBuilder
    {
        public static void BuildDeviceModel(DeviceModelType modelType, Node3D visualRoot, DeviceMaterialPalette p, float customLengthMeters = 0f)
        {
            ClearChildren(visualRoot);
            float partLen(float def) => customLengthMeters > 0.15f ? customLengthMeters : def;

            switch (modelType)
            {
                case DeviceModelType.Terminal3278:
                    BuildTerminal3278(visualRoot, p);
                    break;
                case DeviceModelType.Terminal3279:
                    BuildTerminal3279(visualRoot, p);
                    break;
                case DeviceModelType.Terminal3472:
                    BuildTerminal3472(visualRoot, p);
                    break;
                case DeviceModelType.TerminalVt100:
                    BuildTerminalVt100(visualRoot, p);
                    break;
                case DeviceModelType.TerminalVt220:
                    BuildTerminalVt220(visualRoot, p);
                    break;
                case DeviceModelType.TerminalDasherD2:
                    BuildTerminalDasherD2(visualRoot, p);
                    break;
                case DeviceModelType.DecwriterIII:
                    BuildDecwriterIII(visualRoot, p);
                    break;
                case DeviceModelType.TeletypeAsr33:
                    BuildTeletypeAsr33(visualRoot, p);
                    break;
                case DeviceModelType.Printer1403:
                    BuildPrinter1403(visualRoot, p);
                    break;
                case DeviceModelType.Printer3211:
                    BuildPrinter3211(visualRoot, p);
                    break;
                case DeviceModelType.Printer3287:
                    BuildPrinter3287(visualRoot, p);
                    break;
                case DeviceModelType.PrinterProprinterXl:
                    BuildPrinterProprinterXl(visualRoot, p);
                    break;
                case DeviceModelType.Keypunch029:
                    BuildKeypunch029(visualRoot, p);
                    break;
                case DeviceModelType.CardReader3505:
                    BuildCardReader3505(visualRoot, p);
                    break;
                case DeviceModelType.PartitionWall120:
                    BuildPartitionSegment(visualRoot, p, Vector3.Zero, 0f, partLen(1.20f), 1.55f, withGlassTop: false);
                    break;
                case DeviceModelType.PartitionWall180:
                    BuildPartitionSegment(visualRoot, p, Vector3.Zero, 0f, partLen(1.80f), 1.55f, withGlassTop: false);
                    break;
                case DeviceModelType.PartitionWall240:
                    BuildPartitionSegment(visualRoot, p, Vector3.Zero, 0f, partLen(2.40f), 1.55f, withGlassTop: false);
                    break;
                case DeviceModelType.PartitionWall300:
                    BuildPartitionSegment(visualRoot, p, Vector3.Zero, 0f, partLen(3.00f), 1.55f, withGlassTop: false);
                    break;
                case DeviceModelType.PartitionWall180Glass:
                    BuildPartitionSegment(visualRoot, p, Vector3.Zero, 0f, partLen(1.80f), 1.75f, withGlassTop: true);
                    break;
                case DeviceModelType.CubicleBay3Wall:
                    BuildCubicleBay(visualRoot, p, 2.40f, 2.20f);
                    break;
                case DeviceModelType.CubicleBayLarge:
                    BuildCubicleBay(visualRoot, p, 3.00f, 2.60f);
                    break;
                case DeviceModelType.CubicleBayXL:
                    BuildCubicleBay(visualRoot, p, 3.60f, 3.00f);
                    break;
                case DeviceModelType.CubicleCorner2Wall:
                    BuildCubicleCorner(visualRoot, p, 2.00f, 2.00f);
                    break;
                case DeviceModelType.CubicleCornerLarge:
                    BuildCubicleCorner(visualRoot, p, 2.80f, 2.60f);
                    break;
                case DeviceModelType.WallSconce:
                    BuildWallSconce(visualRoot, p);
                    break;
                case DeviceModelType.DiscoBall:
                    BuildDiscoBall(visualRoot, p);
                    break;
                case DeviceModelType.WaterCooler:
                    BuildWaterCooler(visualRoot, p);
                    break;
                case DeviceModelType.FilingCabinet:
                    BuildFilingCabinet(visualRoot, p);
                    break;
                case DeviceModelType.Whiteboard:
                    BuildWhiteboard(visualRoot, p);
                    break;
                case DeviceModelType.PaperBoxes:
                    BuildPaperBoxes(visualRoot, p);
                    break;
                case DeviceModelType.CoffeeStation:
                    BuildCoffeeStation(visualRoot, p);
                    break;
                case DeviceModelType.Bookshelf:
                    BuildBookshelf(visualRoot, p);
                    break;
                case DeviceModelType.ConferenceTable:
                    BuildConferenceTable(visualRoot, p);
                    break;
                case DeviceModelType.NjeRjeStation:
                    BuildNjeRjeStation(visualRoot, p);
                    break;
                default:
                    BuildTerminal3279(visualRoot, p);
                    break;
            }
        }

        private static void ClearChildren(Node3D root)
        {
            for (int i = root.GetChildCount() - 1; i >= 0; i--)
            {
                var child = root.GetChild(i);
                root.RemoveChild(child);
                child.QueueFree();
            }
        }

        // =====================================================================
        // 1. IBM 3278 DISPLAY STATION
        // =====================================================================
        private static void BuildTerminal3278(Node3D vis, DeviceMaterialPalette p)
        {
            StandardMaterial3D matKnobRed = p.ButtonRed ?? p.Led;

            // Workstation Desk & Steel Frame Legs
            CreateBox("DeskTop", vis, new Vector3(0f, 0.74f, 0f), new Vector3(1.25f, 0.048f, 0.76f), p.Desk);
            CreateBox("LegLeft", vis, new Vector3(-0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal);
            CreateBox("LegRight", vis, new Vector3(0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal);
            CreateBox("ModestyPanel", vis, new Vector3(0f, 0.54f, -0.30f), new Vector3(1.10f, 0.34f, 0.025f), p.Charcoal);

            // Beige Pedestal Base
            CreateBox("PedestalFoot", vis, new Vector3(0f, 0.774f, -0.09f), new Vector3(0.39f, 0.022f, 0.34f), p.Charcoal);
            CreateBox("PedestalBody", vis, new Vector3(0f, 0.848f, -0.09f), new Vector3(0.38f, 0.135f, 0.31f), p.OffWhite);
            CreateBox("PedestalCheekL", vis, new Vector3(-0.188f, 0.848f, 0.064f), new Vector3(0.016f, 0.132f, 0.020f), p.OffWhite);
            CreateBox("PedestalCheekR", vis, new Vector3(0.188f, 0.848f, 0.064f), new Vector3(0.016f, 0.132f, 0.020f), p.OffWhite);
            CreateBox("PedestalRefCard", vis, new Vector3(0f, 0.842f, 0.068f), new Vector3(0.24f, 0.088f, 0.008f), p.PebbleGrey);

            // Tapered Rear CRT Neck + Rounded-Corner Outer Monitor Cowling
            float crtCy = 1.120f;
            CreateRoundedExtrusion("CrtRearNeck", vis, new Vector3(0f, crtCy, -0.21f), 0.44f, 0.34f, 0.20f, 0.040f, p.OffWhite);
            CreateRoundedExtrusion("CrtOuterShell", vis, new Vector3(0f, crtCy, -0.02f), 0.57f, 0.43f, 0.30f, 0.048f, p.OffWhite);
            CreateRoundedExtrusion("CrtFrontLip", vis, new Vector3(0f, crtCy, 0.140f), 0.57f, 0.43f, 0.055f, 0.048f, p.OffWhite);

            // Deeply Recessed Dark-Charcoal Inner CRT Bezel
            CreateRoundedExtrusion("CrtInnerBezel", vis, new Vector3(0f, crtCy, 0.152f), 0.505f, 0.365f, 0.036f, 0.038f, p.Charcoal);
            CreateBox("BezelTopBadge", vis, new Vector3(0f, 1.282f, 0.172f), new Vector3(0.052f, 0.014f, 0.006f), p.Aluminum);

            // CRT Screen (QuadMesh gives full 0..1 x 0..1 UVs instead of BoxMesh's 3x2 face atlas)
            CreateQuad("CrtScreen", vis, new Vector3(-0.015f, crtCy - 0.004f, 0.175f), Vector3.Zero, new Vector2(0.410f, 0.295f), p.Screen3279);

            // Right-side vertical status legend strip
            CreateQuad("StatusLegendStrip", vis, new Vector3(0.222f, crtCy - 0.010f, 0.172f), Vector3.Zero, new Vector2(0.044f, 0.165f), p.Status3278);

            // Lower-right bezel brightness/contrast knob (mounted cleanly on the right bezel below StatusLegendStrip, clear of CrtScreen)
            CreateCylinder("ContrastKnobBarrel", vis, new Vector3(0.222f, 0.978f, 0.178f), new Vector3(90f, 0f, 0f), new Vector3(0.022f, 0.016f, 0.022f), p.OffWhite);
            CreateCylinder("ContrastKnobRedRing", vis, new Vector3(0.222f, 0.978f, 0.193f), new Vector3(90f, 0f, 0f), new Vector3(0.019f, 0.003f, 0.019f), matKnobRed);
            CreateCylinder("ContrastKnobCore", vis, new Vector3(0.222f, 0.978f, 0.196f), new Vector3(90f, 0f, 0f), new Vector3(0.012f, 0.002f, 0.012f), p.Charcoal);

            CreateBox("PowerLed", vis, new Vector3(0.222f, 1.215f, 0.173f), new Vector3(0.026f, 0.012f, 0.008f), p.Led);

            // Beam-Spring Keyboard + Left Curved Cord
            BuildBeamSpringKeyboard(vis, new Vector3(0f, 0.772f, 0.235f), p);

            // Operator Swivel Chair (tucked in front of desk on +Z side)
            BuildOperatorChair(vis, new Vector3(0f, 0f, 0.66f), p.Charcoal, p.OffWhite);
        }

        // =====================================================================
        // 2. IBM 3279 COLOR DISPLAY STATION
        // =====================================================================
        private static void BuildTerminal3279(Node3D vis, DeviceMaterialPalette p)
        {
            CreateBox("DeskTop", vis, new Vector3(0f, 0.74f, 0f), new Vector3(1.25f, 0.048f, 0.76f), p.Desk);
            CreateBox("LegLeft", vis, new Vector3(-0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal);
            CreateBox("LegRight", vis, new Vector3(0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal);
            CreateBox("ModestyPanel", vis, new Vector3(0f, 0.54f, -0.30f), new Vector3(1.10f, 0.34f, 0.025f), p.Charcoal);

            // Pedestal Base with notch
            CreateBox("Base3279Body", vis, new Vector3(0f, 0.806f, -0.08f), new Vector3(0.42f, 0.082f, 0.38f), p.OffWhite);
            CreateBox("Base3279Notch", vis, new Vector3(0f, 0.806f, 0.112f), new Vector3(0.085f, 0.044f, 0.012f), p.MatteBlack);

            // Chunky off-white CRT cabinet with side seams & louvers
            float crtCy = 1.075f;
            CreateRoundedExtrusion("Crt3279RearBody", vis, new Vector3(0f, crtCy, -0.10f), 0.575f, 0.435f, 0.38f, 0.036f, p.OffWhite);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBox($"SideSeam_{side}", vis, new Vector3(side * 0.289f, crtCy - 0.04f, -0.09f), new Vector3(0.005f, 0.005f, 0.36f), p.Charcoal);
                for (int v = 0; v < 8; v++)
                    CreateBox($"SideVent_{side}_{v}", vis, new Vector3(side * 0.289f, crtCy + 0.155f, -0.23f + v * 0.018f), new Vector3(0.005f, 0.048f, 0.006f), p.PebbleGrey);
            }

            // Full-Width Matte-Black Front Faceplate
            CreateRoundedExtrusion("Faceplate3279Black", vis, new Vector3(0f, crtCy, 0.105f), 0.570f, 0.425f, 0.052f, 0.034f, p.MatteBlack);
            CreateBox("IbmTopBadge3279", vis, new Vector3(0f, crtCy + 0.178f, 0.133f), new Vector3(0.056f, 0.018f, 0.005f), p.Aluminum);
            CreateBox("ModelPlate3279Bot", vis, new Vector3(0f, crtCy - 0.176f, 0.133f), new Vector3(0.044f, 0.022f, 0.005f), p.Aluminum);

            // Red power rocker + 3 red status LEDs
            CreateBox("PowerRocker3279Bezel", vis, new Vector3(-0.235f, crtCy - 0.115f, 0.133f), new Vector3(0.022f, 0.046f, 0.008f), p.Charcoal);
            CreateBox("PowerRocker3279Red", vis, new Vector3(-0.235f, crtCy - 0.115f, 0.138f), new Vector3(0.016f, 0.036f, 0.010f), p.ButtonRed);
            for (int i = 0; i < 3; i++)
                CreateBox($"StatusRedLed_{i}", vis, new Vector3(-0.242f, crtCy + 0.145f - i * 0.018f, 0.133f), new Vector3(0.010f, 0.008f, 0.006f), p.ButtonRed);

            // 3 IBM-blue switches + twin brightness/contrast knobs
            for (int i = 0; i < 3; i++)
                CreateBox($"BlueSwitch3279_{i}", vis, new Vector3(0.238f, crtCy + 0.135f - i * 0.032f, 0.134f), new Vector3(0.018f, 0.016f, 0.010f), p.ButtonBlue);
            CreateCylinder("BrightnessKnob3279", vis, new Vector3(0.236f, crtCy - 0.088f, 0.140f), new Vector3(90f, 0f, 0f), new Vector3(0.022f, 0.014f, 0.022f), p.Charcoal);
            CreateCylinder("ContrastKnob3279", vis, new Vector3(0.236f, crtCy - 0.136f, 0.140f), new Vector3(90f, 0f, 0f), new Vector3(0.022f, 0.014f, 0.022f), p.Charcoal);

            CreateQuad("CrtScreen", vis, new Vector3(0f, crtCy + 0.004f, 0.139f), Vector3.Zero, new Vector2(0.390f, 0.282f), p.Screen3279);
            CreateBox("PowerLed", vis, new Vector3(-0.242f, crtCy + 0.145f, 0.136f), new Vector3(0.012f, 0.010f, 0.006f), p.Led);

            // Sloped 3279 beam-spring keyboard (from ibm3279-front.jpg & ibm3279-side.jpg)
            var kbRoot = new Node3D
            {
                Name = "Keyboard3279_Detailed",
                Position = new Vector3(0f, 0.764f, 0.242f)
            };
            vis.AddChild(kbRoot);

            var kb3279Prof = new[]
            {
                new Vector2(-0.120f, 0.000f),
                new Vector2( 0.125f, 0.000f),
                new Vector2( 0.125f, 0.016f),
                new Vector2( 0.062f, 0.026f),
                new Vector2(-0.112f, 0.056f),
                new Vector2(-0.120f, 0.052f)
            };
            CreateProfileExtrusionX("KbShell3279", kbRoot, Vector3.Zero, kb3279Prof, 0.548f, p.OffWhite);

            // Signature 3-piece vertical seam grooves on the front palm rest (visible in ibm3279-front.jpg)
            CreateBox("PalmSeamL", kbRoot, new Vector3(-0.158f, 0.021f, 0.094f), new Vector3(0.003f, 0.003f, 0.064f), p.PebbleGrey);
            CreateBox("PalmSeamR", kbRoot, new Vector3( 0.158f, 0.021f, 0.094f), new Vector3(0.003f, 0.003f, 0.064f), p.PebbleGrey);

            var kDeck = new Node3D
            {
                Name = "KbDeck3279",
                Position = new Vector3(0f, 0.041f, -0.022f),
                RotationDegrees = new Vector3(9.8f, 0f, 0f)
            };
            kbRoot.AddChild(kDeck);

            // Full-width matte-black header bar (IBM logo left, status legends middle, 1 grey + 2 IBM-blue keys right)
            CreateBox("KbHeaderBar", kDeck, new Vector3(0f, 0.005f, -0.068f), new Vector3(0.490f, 0.012f, 0.036f), p.MatteBlack);
            CreateBox("KbIbmBadge",  kDeck, new Vector3(-0.198f, 0.012f, -0.068f), new Vector3(0.048f, 0.003f, 0.016f), p.Aluminum);
            CreateBox("KbTopGrey",   kDeck, new Vector3( 0.112f, 0.013f, -0.068f), new Vector3(0.020f, 0.007f, 0.018f), p.PebbleGrey);
            CreateBox("KbTopBlue1",  kDeck, new Vector3( 0.155f, 0.013f, -0.068f), new Vector3(0.022f, 0.008f, 0.018f), p.ButtonBlue);
            CreateBox("KbTopBlue2",  kDeck, new Vector3( 0.192f, 0.013f, -0.068f), new Vector3(0.022f, 0.008f, 0.018f), p.ButtonBlue);

            // Recessed black keywells (left 2x4, center QWERTY, right 2x4)
            CreateBox("KbWellL", kDeck, new Vector3(-0.200f, 0.002f, 0.004f), new Vector3(0.052f, 0.005f, 0.098f), p.MatteBlack);
            CreateBox("KbWellM", kDeck, new Vector3(-0.006f, 0.002f, 0.006f), new Vector3(0.312f, 0.005f, 0.106f), p.MatteBlack);
            CreateBox("KbWellR", kDeck, new Vector3( 0.196f, 0.002f, 0.004f), new Vector3(0.056f, 0.005f, 0.098f), p.MatteBlack);

            var matWhiteKey  = DeviceMaterialPalette.MakeLit(new Color(0.92f, 0.91f, 0.88f), null, 0.04f, 0.36f);
            var matWhiteTop  = DeviceMaterialPalette.MakeLit(new Color(0.97f, 0.96f, 0.94f), null, 0.03f, 0.42f);
            var matBlkKey    = DeviceMaterialPalette.MakeLit(new Color(0.11f, 0.11f, 0.12f), null, 0.06f, 0.34f);
            var matBlkTop    = DeviceMaterialPalette.MakeLit(new Color(0.18f, 0.18f, 0.19f), null, 0.05f, 0.40f);

            var whiteKeys = new KeycapBatch();
            var blackKeys = new KeycapBatch();
            const float u3279 = 0.0190f;
            const float kw79  = 0.0170f;
            const float kd79  = 0.0170f;
            const float kh79  = 0.0115f;
            const float ky79  = 0.004f;

            // Left 2x4 black cluster
            for (int r = 0; r < 4; r++)
            {
                float kz = -0.032f + r * 0.0205f;
                blackKeys.AddKey(new Vector3(-0.210f, ky79, kz), kw79, kd79, kh79);
                blackKeys.AddKey(new Vector3(-0.190f, ky79, kz), kw79, kd79, kh79);
            }

            // Center QWERTY: bright white alpha keys flanked by matte-black modifiers + black spacebar
            float ml = -0.146f;
            // Row 0: 12 white number/symbol keys + 2 black right keys
            for (int c = 0; c < 12; c++)
                whiteKeys.AddKey(new Vector3(ml + (0.6f + c) * u3279, ky79, -0.032f), kw79, kd79, kh79);
            blackKeys.AddKey(new Vector3(ml + 13.0f * u3279, ky79, -0.032f), kw79 * 1.45f, kd79, kh79);
            blackKeys.AddKey(new Vector3(ml + 14.3f * u3279, ky79, -0.032f), kw79, kd79, kh79);

            // Row 1: black Tab + 12 white QWERTY + black Return
            blackKeys.AddKey(new Vector3(ml + 0.35f * u3279, ky79, -0.0115f), kw79 * 1.55f, kd79, kh79);
            for (int c = 0; c < 12; c++)
                whiteKeys.AddKey(new Vector3(ml + (1.65f + c) * u3279, ky79, -0.0115f), kw79, kd79, kh79);
            blackKeys.AddKey(new Vector3(ml + 14.1f * u3279, ky79, -0.0115f), kw79 * 1.55f, kd79, kh79);

            // Row 2: black Lock + 11 white ASDF + black Enter
            blackKeys.AddKey(new Vector3(ml + 0.50f * u3279, ky79, 0.009f), kw79 * 1.85f, kd79, kh79);
            for (int c = 0; c < 11; c++)
                whiteKeys.AddKey(new Vector3(ml + (2.00f + c) * u3279, ky79, 0.009f), kw79, kd79, kh79);
            blackKeys.AddKey(new Vector3(ml + 13.85f * u3279, ky79, 0.009f), kw79 * 2.05f, kd79, kh79);

            // Row 3: black Shift + 10 white ZXCV + black Shift
            blackKeys.AddKey(new Vector3(ml + 0.70f * u3279, ky79, 0.0295f), kw79 * 2.20f, kd79, kh79);
            for (int c = 0; c < 10; c++)
                whiteKeys.AddKey(new Vector3(ml + (2.40f + c) * u3279, ky79, 0.0295f), kw79, kd79, kh79);
            blackKeys.AddKey(new Vector3(ml + 13.65f * u3279, ky79, 0.0295f), kw79 * 2.40f, kd79, kh79);

            // Row 4: black Reset + wide black Spacebar + black Enter/Alt
            blackKeys.AddKey(new Vector3(ml + 0.90f * u3279, ky79, 0.050f), kw79 * 1.80f, kd79 * 0.90f, kh79 * 0.90f);
            blackKeys.AddKey(new Vector3(ml + 7.40f * u3279, ky79, 0.050f), u3279 * 9.2f, kd79 * 0.95f, kh79 * 0.92f);
            blackKeys.AddKey(new Vector3(ml + 13.70f * u3279, ky79, 0.050f), kw79 * 2.10f, kd79 * 0.90f, kh79 * 0.90f);

            // Right 2x4 cluster: bright GREEN top-left, bright RED top-right, black below (exact from ibm3279-front.jpg!)
            CreateBox("Key3279Green", kDeck, new Vector3(0.184f, ky79 + kh79 * 0.5f, -0.032f), new Vector3(kw79, kh79, kd79), p.ButtonGreen);
            CreateBox("Key3279Red",   kDeck, new Vector3(0.207f, ky79 + kh79 * 0.5f, -0.032f), new Vector3(kw79, kh79, kd79), p.ButtonRed);
            for (int r = 1; r < 4; r++)
            {
                float kz = -0.032f + r * 0.0205f;
                blackKeys.AddKey(new Vector3(0.184f, ky79, kz), kw79, kd79, kh79);
                blackKeys.AddKey(new Vector3(0.207f, ky79, kz), kw79, kd79, kh79);
            }

            whiteKeys.Commit("Kbd3279White", kDeck, matWhiteKey, matWhiteTop);
            blackKeys.Commit("Kbd3279Black", kDeck, matBlkKey,   matBlkTop);

            BuildOperatorChair(vis, new Vector3(0f, 0f, 0.66f), p.Charcoal, p.OffWhite);
        }

        // =====================================================================
        // 3. IBM 3472 INFOWINDOW DISPLAY STATION
        // =====================================================================
        private static void BuildTerminal3472(Node3D vis, DeviceMaterialPalette p)
        {
            CreateBox("DeskTop", vis, new Vector3(0f, 0.74f, 0f), new Vector3(1.25f, 0.048f, 0.76f), p.Desk);
            CreateBox("LegLeft", vis, new Vector3(-0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal);
            CreateBox("LegRight", vis, new Vector3(0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal);
            CreateBox("ModestyPanel", vis, new Vector3(0f, 0.54f, -0.30f), new Vector3(1.10f, 0.34f, 0.025f), p.Charcoal);

            // Logic base with side louvers + rear BNC & DB-25 ports
            CreateBox("LogicBase3472", vis, new Vector3(0f, 0.790f, -0.10f), new Vector3(0.38f, 0.052f, 0.35f), p.PebbleGrey);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int v = 0; v < 10; v++)
                    CreateBox($"BaseVent_{side}_{v}", vis, new Vector3(side * 0.191f, 0.790f, -0.23f + v * 0.020f), new Vector3(0.004f, 0.032f, 0.006f), p.Charcoal);
            }
            CreateCylinder("RearBncCoax", vis, new Vector3(-0.075f, 0.790f, -0.285f), new Vector3(90f, 0f, 0f), new Vector3(0.018f, 0.022f, 0.018f), p.Aluminum);
            CreateBox("RearDb25Port", vis, new Vector3(0.020f, 0.790f, -0.278f), new Vector3(0.068f, 0.020f, 0.010f), p.Charcoal);

            // Circular tilt-swivel pedestal
            CreateCylinder("SwivelDisc3472", vis, new Vector3(0f, 0.828f, -0.09f), Vector3.Zero, new Vector3(0.30f, 0.014f, 0.30f), p.PebbleGrey);
            CreateBox("SwivelNeck3472", vis, new Vector3(0f, 0.862f, -0.09f), new Vector3(0.22f, 0.056f, 0.20f), p.OffWhite);
            CreateBox("PowerBtn3472Blue", vis, new Vector3(0.125f, 0.858f, 0.062f), new Vector3(0.016f, 0.012f, 0.016f), p.ButtonBlue);

            // Tapered CRT housing
            float crtCy = 1.078f;
            CreateRoundedExtrusion("Crt3472RearTaper", vis, new Vector3(0f, crtCy, -0.20f), 0.37f, 0.29f, 0.18f, 0.026f, p.OffWhite);
            CreateRoundedExtrusion("Crt3472MainShell", vis, new Vector3(0f, crtCy, -0.03f), 0.49f, 0.39f, 0.24f, 0.030f, p.OffWhite);
            CreateRoundedExtrusion("Bezel3472Taupe", vis, new Vector3(0f, crtCy, 0.095f), 0.455f, 0.355f, 0.036f, 0.024f, p.PebbleGrey);
            CreateBox("InfoWindowBadge", vis, new Vector3(-0.155f, crtCy + 0.152f, 0.115f), new Vector3(0.072f, 0.018f, 0.005f), p.ButtonBlue);

            CreateQuad("CrtScreen", vis, new Vector3(0f, crtCy - 0.004f, 0.123f), Vector3.Zero, new Vector2(0.375f, 0.272f), p.Screen3279);
            CreateBox("PowerLed", vis, new Vector3(0.185f, crtCy - 0.156f, 0.116f), new Vector3(0.018f, 0.008f, 0.006f), p.Led);

            // IBM Model M 122-key "Battleship" Keyboard (sculpted 3D layout from infowindow-kb.jpg & 3472-front.jpg)
            var kbRoot = new Node3D
            {
                Name = "KeyboardModelM122",
                Position = new Vector3(0f, 0.764f, 0.236f)
            };
            vis.AddChild(kbRoot);

            var m122Prof = new[]
            {
                new Vector2(-0.118f, 0.000f),
                new Vector2( 0.118f, 0.000f),
                new Vector2( 0.118f, 0.016f),
                new Vector2( 0.106f, 0.022f),
                new Vector2(-0.048f, 0.042f),
                new Vector2(-0.056f, 0.048f),   // raised rear PF1-PF24 step
                new Vector2(-0.110f, 0.054f),
                new Vector2(-0.118f, 0.048f)
            };
            CreateProfileExtrusionX("ModelMCase", kbRoot, Vector3.Zero, m122Prof, 0.566f, p.OffWhite);

            // Sloped key deck aligned to the Model M typing angle (~7.5°)
            var mDeck = new Node3D
            {
                Name = "ModelMDeck",
                Position = new Vector3(0f, 0.036f, 0.000f),
                RotationDegrees = new Vector3(7.5f, 0f, 0f)
            };
            kbRoot.AddChild(mDeck);

            // Round IBM oval badge on top-left + recessed template pad on top-right
            CreateCylinder("IbmOvalBadge", mDeck, new Vector3(-0.228f, 0.010f, -0.076f), Vector3.Zero,
                new Vector3(0.024f, 0.002f, 0.016f), p.Aluminum);
            CreateBox("ModelMPadR", mDeck, new Vector3(0.188f, 0.009f, -0.074f), new Vector3(0.132f, 0.002f, 0.042f), p.PebbleGrey);

            // Dark inner keywell recesses
            CreateBox("WellPF",   mDeck, new Vector3(-0.036f, 0.006f, -0.074f), new Vector3(0.244f, 0.004f, 0.040f), p.Charcoal);
            CreateBox("WellMain", mDeck, new Vector3(-0.002f, 0.001f,  0.030f), new Vector3(0.526f, 0.004f, 0.106f), p.Charcoal);

            var matPearl   = DeviceMaterialPalette.MakeLit(new Color(0.88f, 0.87f, 0.83f), null, 0.03f, 0.30f);
            var matPearlT  = DeviceMaterialPalette.MakeLit(new Color(0.94f, 0.93f, 0.89f), null, 0.03f, 0.35f);
            var matPebble  = DeviceMaterialPalette.MakeLit(new Color(0.64f, 0.63f, 0.59f), null, 0.04f, 0.28f);
            var matPebbleT = DeviceMaterialPalette.MakeLit(new Color(0.72f, 0.71f, 0.67f), null, 0.04f, 0.32f);

            var pearlKeys  = new KeycapBatch();
            var pebbleKeys = new KeycapBatch();

            const float um = 0.0182f;
            const float kwm = 0.0164f;
            const float kdm = 0.0164f;
            const float khm = 0.0105f;
            const float kym = 0.003f;

            // 1. Upper 2 rows x 12 columns of PF1-PF24 keys (alternating pearl/pebble groups of 4 like infowindow-kb.jpg!)
            for (int r = 0; r < 2; r++)
            {
                float kz = -0.084f + r * 0.0185f;
                for (int c = 0; c < 12; c++)
                {
                    var batch = ((c / 4) % 2 == 1) ? pearlKeys : pebbleKeys;
                    batch.AddKey(new Vector3(-0.146f + c * um, kym + 0.005f, kz), kwm, kdm * 0.92f, khm * 0.95f);
                }
            }

            // 2. Left 2x5 terminal function block (pebble-grey)
            float[] mainZ = { -0.010f, 0.010f, 0.030f, 0.050f, 0.070f };
            for (int r = 0; r < 5; r++)
            {
                pebbleKeys.AddKey(new Vector3(-0.250f, kym, mainZ[r]), kwm, kdm, khm);
                pebbleKeys.AddKey(new Vector3(-0.231f, kym, mainZ[r]), kwm, kdm, khm);
            }

            // 3. Main QWERTY block (5 staggered rows: pearl alpha + pebble modifiers + wide Spacebar)
            float qLeft = -0.198f;
            // Row 0: ~ 1..0 - = (13 pearl) + Backspace (2u pebble)
            for (int c = 0; c < 13; c++)
                pearlKeys.AddKey(new Vector3(qLeft + c * um, kym, mainZ[0]), kwm, kdm, khm);
            pebbleKeys.AddKey(new Vector3(qLeft + 13.5f * um, kym, mainZ[0]), um * 1.92f, kdm, khm);
            // Row 1: Tab (1.5u pebble) + 12 pearl (Q..P [ ]) + ISO Enter top (1.5u pebble)
            pebbleKeys.AddKey(new Vector3(qLeft + 0.25f * um, kym, mainZ[1]), kwm * 1.48f, kdm, khm);
            for (int c = 0; c < 12; c++)
                pearlKeys.AddKey(new Vector3(qLeft + (1.50f + c) * um, kym, mainZ[1]), kwm, kdm, khm);
            pebbleKeys.AddKey(new Vector3(qLeft + 13.75f * um, kym, mainZ[1]), kwm * 1.45f, kdm, khm);
            // Row 2: Caps (1.75u pebble) + 11 pearl (A..') + Enter (1.9u pebble)
            pebbleKeys.AddKey(new Vector3(qLeft + 0.38f * um, kym, mainZ[2]), kwm * 1.72f, kdm, khm);
            for (int c = 0; c < 11; c++)
                pearlKeys.AddKey(new Vector3(qLeft + (1.75f + c) * um, kym, mainZ[2]), kwm, kdm, khm);
            pebbleKeys.AddKey(new Vector3(qLeft + 13.55f * um, kym, mainZ[2]), kwm * 1.90f, kdm, khm);
            // Row 3: Shift (1.3u pebble) + 11 pearl (Z../) + Shift (2.2u pebble)
            pebbleKeys.AddKey(new Vector3(qLeft + 0.15f * um, kym, mainZ[3]), kwm * 1.30f, kdm, khm);
            for (int c = 0; c < 11; c++)
                pearlKeys.AddKey(new Vector3(qLeft + (1.35f + c) * um, kym, mainZ[3]), kwm, kdm, khm);
            pebbleKeys.AddKey(new Vector3(qLeft + 13.40f * um, kym, mainZ[3]), kwm * 2.20f, kdm, khm);
            // Row 4: Reset + Alt (pebble) + Spacebar (pearl) + Alt + Enter (pebble)
            pebbleKeys.AddKey(new Vector3(qLeft + 0.25f * um, kym, mainZ[4]), kwm * 1.45f, kdm, khm);
            pebbleKeys.AddKey(new Vector3(qLeft + 2.10f * um, kym, mainZ[4]), kwm * 1.45f, kdm, khm);
            pearlKeys.AddKey(new Vector3(qLeft + 6.90f * um, kym, mainZ[4]), um * 7.4f, kdm, khm);
            pebbleKeys.AddKey(new Vector3(qLeft + 11.65f * um, kym, mainZ[4]), kwm * 1.45f, kdm, khm);
            pebbleKeys.AddKey(new Vector3(qLeft + 13.65f * um, kym, mainZ[4]), kwm * 1.65f, kdm, khm);

            // 4. Middle Navigation Cluster (2x3 editing + iconic Model M cross-shaped cursor keys in pebble)
            float navX = 0.088f;
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 3; c++)
                    pebbleKeys.AddKey(new Vector3(navX + c * um, kym, mainZ[r]), kwm, kdm, khm);
            pebbleKeys.AddKey(new Vector3(navX + 1 * um, kym, mainZ[2]), kwm, kdm, khm); // Up
            pebbleKeys.AddKey(new Vector3(navX + 0 * um, kym, mainZ[3]), kwm, kdm, khm); // Left
            pebbleKeys.AddKey(new Vector3(navX + 1 * um, kym, mainZ[3]), kwm, kdm, khm); // Center Rule
            pebbleKeys.AddKey(new Vector3(navX + 2 * um, kym, mainZ[3]), kwm, kdm, khm); // Right
            pebbleKeys.AddKey(new Vector3(navX + 1 * um, kym, mainZ[4]), kwm, kdm, khm); // Down

            // 5. Right 4x5 Numeric Keypad (pearl digits + pebble top/right operators)
            float numX = 0.160f;
            for (int c = 0; c < 4; c++)
                pebbleKeys.AddKey(new Vector3(numX + c * um, kym, mainZ[0]), kwm, kdm, khm);
            for (int r = 1; r < 4; r++)
            {
                for (int c = 0; c < 3; c++)
                    pearlKeys.AddKey(new Vector3(numX + c * um, kym, mainZ[r]), kwm, kdm, khm);
                pebbleKeys.AddKey(new Vector3(numX + 3 * um, kym, mainZ[r]), kwm, kdm, khm);
            }
            pearlKeys.AddKey(new Vector3(numX + 0.5f * um, kym, mainZ[4]), um * 1.92f, kdm, khm); // 0
            pearlKeys.AddKey(new Vector3(numX + 2.0f * um, kym, mainZ[4]), kwm, kdm, khm);        // .
            pebbleKeys.AddKey(new Vector3(numX + 3.0f * um, kym, mainZ[4]), kwm, kdm, khm);       // Field+

            pearlKeys.Commit("ModelMPearlKeys",   mDeck, matPearl,  matPearlT);
            pebbleKeys.Commit("ModelMPebbleKeys", mDeck, matPebble, matPebbleT);

            CreateCylinder("ModelMCable", kbRoot, new Vector3(0.18f, 0.016f, -0.145f), new Vector3(90f, 22f, 0f), new Vector3(0.012f, 0.055f, 0.012f), p.Charcoal);

            BuildOperatorChair(vis, new Vector3(0f, 0f, 0.66f), p.Charcoal, p.OffWhite);
        }

        // =====================================================================
        // 4. IBM 1403 MODEL N1 LINE PRINTER
        // =====================================================================
        private static void BuildPrinter1403(Node3D vis, DeviceMaterialPalette p)
        {
            StandardMaterial3D matBody = p.Charcoal;
            StandardMaterial3D matBlueEnd = p.IbmBlue;
            StandardMaterial3D matCanopy = p.OffWhite;
            StandardMaterial3D matLensDim = p.ManilaCard;
            StandardMaterial3D matCarton = p.Desk;

            // 1. Recessed Matte-Black Floor Plinth
            CreateBox("Plinth1403", vis, new Vector3(0f, 0.042f, 0f), new Vector3(1.36f, 0.084f, 0.72f), p.MatteBlack);

            // 2. Main Cabinet Body + IBM Classic Blue side end panels
            CreateBox("MainCabinetCore", vis, new Vector3(0f, 0.565f, -0.04f), new Vector3(1.36f, 0.96f, 0.68f), matBody);
            CreateBox("EndPanelLeft", vis, new Vector3(-0.705f, 0.565f, 0f), new Vector3(0.032f, 0.965f, 0.765f), matBlueEnd);
            CreateBox("EndPanelRight", vis, new Vector3(0.705f, 0.565f, 0f), new Vector3(0.032f, 0.965f, 0.765f), matBlueEnd);

            // Front Split Fascia
            CreateBox("FrontLeftColumn", vis, new Vector3(-0.545f, 0.565f, 0.365f), new Vector3(0.285f, 0.960f, 0.045f), matBody);
            CreateBox("FrontUpperDoor", vis, new Vector3(0.145f, 0.805f, 0.365f), new Vector3(1.080f, 0.475f, 0.045f), matBody);
            CreateBox("FrontLowerLeft", vis, new Vector3(-0.270f, 0.320f, 0.365f), new Vector3(0.250f, 0.475f, 0.045f), matBody);
            CreateBox("FrontLowerRight", vis, new Vector3(0.520f, 0.320f, 0.365f), new Vector3(0.330f, 0.475f, 0.045f), matBody);

            // Seams + Badge
            CreateBox("SeamHorizontal", vis, new Vector3(0.145f, 0.562f, 0.389f), new Vector3(1.080f, 0.006f, 0.004f), p.MatteBlack);
            CreateBox("SeamVerticalL", vis, new Vector3(-0.398f, 0.565f, 0.389f), new Vector3(0.006f, 0.960f, 0.004f), p.MatteBlack);
            CreateQuad("ModelBadge1403", vis, new Vector3(0.56f, 0.985f, 0.390f), Vector3.Zero, new Vector2(0.14f, 0.028f), p.Badge1403);

            // 3. Recessed Paper Input Alcove
            CreateBox("AlcoveBackWall", vis, new Vector3(0.105f, 0.315f, 0.10f), new Vector3(0.49f, 0.46f, 0.02f), p.MatteBlack);
            CreateBox("AlcoveFloor", vis, new Vector3(0.105f, 0.095f, 0.24f), new Vector3(0.49f, 0.02f, 0.28f), p.MatteBlack);
            CreateBox("AlcoveFrameTop", vis, new Vector3(0.105f, 0.550f, 0.378f), new Vector3(0.51f, 0.022f, 0.032f), p.Aluminum);
            CreateBox("AlcoveFrameBot", vis, new Vector3(0.105f, 0.095f, 0.378f), new Vector3(0.51f, 0.022f, 0.032f), p.Aluminum);
            CreateBox("AlcoveFrameL", vis, new Vector3(-0.140f, 0.322f, 0.378f), new Vector3(0.022f, 0.470f, 0.032f), p.Aluminum);
            CreateBox("AlcoveFrameR", vis, new Vector3(0.350f, 0.322f, 0.378f), new Vector3(0.022f, 0.470f, 0.032f), p.Aluminum);

            CreateBox("PaperCartonBox", vis, new Vector3(0.105f, 0.175f, 0.25f), new Vector3(0.41f, 0.14f, 0.26f), matCarton);
            var feedWeb = CreateBox("AlcovePaperWeb", vis, new Vector3(0.105f, 0.385f, 0.22f), new Vector3(0.36f, 0.32f, 0.008f), p.Greenbar);
            feedWeb.RotationDegrees = new Vector3(-14f, 0f, 0f);

            CreateBox("BeltlineTrim", vis, new Vector3(0f, 1.055f, 0f), new Vector3(1.44f, 0.014f, 0.78f), p.Aluminum);

            // 4. Motorized Off-White Acoustic Hood Canopy
            CreateBox("CanopyLeftSection", vis, new Vector3(-0.495f, 1.205f, 0f), new Vector3(0.44f, 0.285f, 0.76f), matCanopy);
            CreateBox("CanopyRightSection", vis, new Vector3(0.495f, 1.205f, 0f), new Vector3(0.44f, 0.285f, 0.76f), matCanopy);
            CreateBox("CanopyRearBridge", vis, new Vector3(0.000f, 1.205f, -0.22f), new Vector3(0.56f, 0.285f, 0.32f), matCanopy);
            CreateBox("CanopyTopRoof", vis, new Vector3(0.000f, 1.345f, -0.02f), new Vector3(1.43f, 0.018f, 0.74f), matCanopy);

            // 5. Center Acoustic Viewing Window + 1416 Print Train
            CreateBox("CarriageInteriorWell", vis, new Vector3(0f, 1.195f, 0.06f), new Vector3(0.56f, 0.25f, 0.44f), p.MatteBlack);
            CreateCylinder("UpperTractorShaft", vis, new Vector3(0f, 1.275f, 0.14f), new Vector3(0f, 0f, 90f), new Vector3(0.022f, 0.26f, 0.022f), p.Aluminum);
            CreateCylinder("LowerTractorShaft", vis, new Vector3(0f, 1.145f, 0.18f), new Vector3(0f, 0f, 90f), new Vector3(0.026f, 0.26f, 0.026f), p.Aluminum);
            CreateBox("PrintTrainCartridge1416", vis, new Vector3(0f, 1.195f, 0.22f), new Vector3(0.50f, 0.044f, 0.036f), p.SteelFrame);

            var greenbarSheet = CreateBox("GreenbarStack", vis, new Vector3(0f, 1.220f, 0.12f), new Vector3(0.44f, 0.22f, 0.014f), p.Greenbar);
            greenbarSheet.RotationDegrees = new Vector3(-22f, 0f, 0f);

            CreateBox("WinFrameL", vis, new Vector3(-0.275f, 1.205f, 0.376f), new Vector3(0.018f, 0.275f, 0.020f), p.Aluminum);
            CreateBox("WinFrameR", vis, new Vector3(0.275f, 1.205f, 0.376f), new Vector3(0.018f, 0.275f, 0.020f), p.Aluminum);
            CreateBox("WinFrameTop", vis, new Vector3(0f, 1.338f, 0.376f), new Vector3(0.568f, 0.018f, 0.020f), p.Aluminum);
            CreateBox("WinFrameBot", vis, new Vector3(0f, 1.072f, 0.376f), new Vector3(0.568f, 0.018f, 0.020f), p.Aluminum);
            CreateBox("ClearWindowFront", vis, new Vector3(0f, 1.205f, 0.368f), new Vector3(0.54f, 0.255f, 0.010f), p.ClearAcrylic);

            // 6. Recessed 4x4 Backlit Operator Control Panel
            var panelPivot = new Node3D
            {
                Name = "OperatorPanel1403N1",
                Position = new Vector3(-0.525f, 1.210f, 0.378f),
                RotationDegrees = new Vector3(-8f, 0f, 0f)
            };
            vis.AddChild(panelPivot);

            CreateBox("PanelBezel1403", panelPivot, Vector3.Zero, new Vector3(0.285f, 0.235f, 0.014f), p.PebbleGrey);
            CreateBox("PanelPlate1403", panelPivot, new Vector3(0f, 0f, 0.008f), new Vector3(0.268f, 0.218f, 0.006f), p.Aluminum);

            for (int row = 0; row < 4; row++)
            {
                float py = 0.070f - row * 0.048f;
                for (int k = 0; k < 4; k++)
                {
                    float px = -0.090f + k * 0.060f;
                    StandardMaterial3D lensMat;
                    if (k <= 1)
                    {
                        lensMat = (row == 0) ? p.Led : matLensDim;
                    }
                    else
                    {
                        if (row == 3 && (k == 2 || k == 3)) lensMat = p.Led;
                        else if (row == 2 && k == 3) lensMat = p.ButtonRed;
                        else lensMat = p.ButtonBlue;
                    }
                    CreateBox($"N1Key_{row}_{k}", panelPivot, new Vector3(px, py, 0.015f), new Vector3(0.048f, 0.038f, 0.012f), lensMat);
                }
            }

            CreateBox("HighlightBar", vis, new Vector3(0f, 1.358f, 0.375f), new Vector3(1.40f, 0.018f, 0.016f), p.Aluminum);
        }

        // =====================================================================
        // 5. IBM 3211 HIGH-SPEED LINE PRINTER + ATTACHED 3811 CONTROL UNIT
        // =====================================================================
        private static void BuildPrinter3211(Node3D vis, DeviceMaterialPalette p)
        {
            StandardMaterial3D matPlinth = p.MatteBlack;
            StandardMaterial3D matBodyBlue = p.IbmBlue;
            StandardMaterial3D matSideWhite = p.OffWhite;
            StandardMaterial3D matHood = p.OffWhite;
            StandardMaterial3D matLensDim = p.PebbleGrey;

            // 1. Plinth
            CreateBox("Plinth3211_3811", vis, new Vector3(0f, 0.042f, -0.01f), new Vector3(1.82f, 0.084f, 0.68f), matPlinth);

            // 2. 3211 Lower Cabinet
            CreateBox("Body3211Rear", vis, new Vector3(-0.28f, 0.56f, -0.14f), new Vector3(1.30f, 0.96f, 0.48f), p.PebbleGrey);
            CreateBox("Body3211LeftWhite", vis, new Vector3(-0.935f, 0.56f, 0.0f), new Vector3(0.022f, 0.96f, 0.74f), matSideWhite);
            CreateBox("Body3211LeftTrim", vis, new Vector3(-0.922f, 0.56f, 0.365f), new Vector3(0.014f, 0.96f, 0.024f), matPlinth);

            CreateBox("Door3211UpperFront", vis, new Vector3(-0.28f, 0.84f, 0.368f), new Vector3(1.30f, 0.40f, 0.024f), matBodyBlue);
            CreateBox("Door3211HorizSeam", vis, new Vector3(-0.28f, 0.638f, 0.376f), new Vector3(1.30f, 0.008f, 0.012f), matPlinth);
            CreateBox("Badge3211Plate", vis, new Vector3(-0.78f, 0.985f, 0.382f), new Vector3(0.11f, 0.024f, 0.008f), p.Aluminum);

            CreateBox("Door3211LowerLeft", vis, new Vector3(-0.73f, 0.357f, 0.368f), new Vector3(0.38f, 0.554f, 0.024f), matBodyBlue);
            CreateBox("Door3211LowerRight", vis, new Vector3(0.17f, 0.357f, 0.368f), new Vector3(0.38f, 0.554f, 0.024f), matBodyBlue);
            CreateBox("Deck3211Top", vis, new Vector3(-0.28f, 1.045f, 0.0f), new Vector3(1.32f, 0.020f, 0.76f), matPlinth);

            // 3. Paper Stacker Alcove
            CreateBox("AlcoveBack3211", vis, new Vector3(-0.28f, 0.355f, 0.14f), new Vector3(0.50f, 0.53f, 0.02f), matPlinth);
            CreateBox("AlcoveSideL3211", vis, new Vector3(-0.53f, 0.355f, 0.25f), new Vector3(0.02f, 0.53f, 0.24f), matPlinth);
            CreateBox("AlcoveSideR3211", vis, new Vector3(-0.03f, 0.355f, 0.25f), new Vector3(0.02f, 0.53f, 0.24f), matPlinth);
            CreateBox("AlcoveFloor3211", vis, new Vector3(-0.28f, 0.095f, 0.25f), new Vector3(0.50f, 0.024f, 0.24f), p.Charcoal);
            CreateBox("AlcoveFrameTop3211", vis, new Vector3(-0.28f, 0.625f, 0.376f), new Vector3(0.54f, 0.020f, 0.018f), p.Aluminum);
            CreateBox("AlcoveFrameBot3211", vis, new Vector3(-0.28f, 0.090f, 0.376f), new Vector3(0.54f, 0.020f, 0.018f), p.Aluminum);
            CreateBox("AlcoveFrameL3211", vis, new Vector3(-0.54f, 0.357f, 0.376f), new Vector3(0.020f, 0.554f, 0.018f), p.Aluminum);
            CreateBox("AlcoveFrameR3211", vis, new Vector3(-0.02f, 0.357f, 0.376f), new Vector3(0.020f, 0.554f, 0.018f), p.Aluminum);

            CreateBox("GreenbarStack", vis, new Vector3(-0.32f, 0.140f, 0.26f), new Vector3(0.32f, 0.075f, 0.20f), p.Greenbar);
            var webCascade = CreateBox("GreenbarCascade3211", vis, new Vector3(-0.32f, 0.385f, 0.24f), new Vector3(0.31f, 0.44f, 0.008f), p.Greenbar);
            webCascade.RotationDegrees = new Vector3(-8f, 0f, 0f);

            // 4. Acoustic Hood
            CreateBox("Hood3211Rear", vis, new Vector3(-0.28f, 1.175f, -0.06f), new Vector3(1.28f, 0.235f, 0.60f), matHood);
            CreateBox("Hood3211LeftFront", vis, new Vector3(-0.74f, 1.175f, 0.28f), new Vector3(0.36f, 0.235f, 0.16f), matHood);
            CreateBox("Hood3211RightFront", vis, new Vector3(0.16f, 1.175f, 0.28f), new Vector3(0.40f, 0.235f, 0.16f), matHood);
            CreateBox("Hood3211TopCap", vis, new Vector3(-0.28f, 1.292f, 0.02f), new Vector3(1.28f, 0.020f, 0.69f), matHood);
            CreateBox("Hood3211IbmLogo", vis, new Vector3(0.285f, 1.255f, 0.364f), new Vector3(0.068f, 0.024f, 0.008f), matPlinth);

            // 5. Viewing Window
            CreateBox("WindowWell3211", vis, new Vector3(-0.26f, 1.175f, 0.23f), new Vector3(0.50f, 0.20f, 0.22f), matPlinth);
            CreateBox("TractorBar3211", vis, new Vector3(-0.26f, 1.205f, 0.24f), new Vector3(0.44f, 0.028f, 0.028f), p.Aluminum);
            var hoodPaper = CreateBox("HoodGreenbar3211", vis, new Vector3(-0.30f, 1.160f, 0.26f), new Vector3(0.34f, 0.165f, 0.008f), p.Greenbar);
            hoodPaper.RotationDegrees = new Vector3(22f, 0f, 0f);
            CreateBox("WinFrameTop3211", vis, new Vector3(-0.26f, 1.278f, 0.358f), new Vector3(0.54f, 0.016f, 0.016f), p.Aluminum);
            CreateBox("WinFrameBot3211", vis, new Vector3(-0.26f, 1.070f, 0.358f), new Vector3(0.54f, 0.016f, 0.016f), p.Aluminum);
            CreateBox("WinFrameL3211", vis, new Vector3(-0.522f, 1.174f, 0.358f), new Vector3(0.016f, 0.220f, 0.016f), p.Aluminum);
            CreateBox("WinFrameR3211", vis, new Vector3(0.002f, 1.174f, 0.358f), new Vector3(0.016f, 0.220f, 0.016f), p.Aluminum);
            CreateBox("ClearWindow3211", vis, new Vector3(-0.26f, 1.174f, 0.356f), new Vector3(0.50f, 0.195f, 0.010f), p.ClearAcrylic);

            // 6. 4x4 Operator Panel
            var panelPivot = new Node3D
            {
                Name = "OperatorPanel3211",
                Position = new Vector3(-0.74f, 1.178f, 0.365f),
                RotationDegrees = new Vector3(-8f, 0f, 0f)
            };
            vis.AddChild(panelPivot);

            CreateBox("PanelBezel3211", panelPivot, Vector3.Zero, new Vector3(0.245f, 0.210f, 0.014f), p.Aluminum);
            CreateBox("PanelPlate3211", panelPivot, new Vector3(0f, 0f, 0.008f), new Vector3(0.230f, 0.195f, 0.006f), matPlinth);

            for (int row = 0; row < 4; row++)
            {
                float py = 0.064f - row * 0.043f;
                for (int k = 0; k < 4; k++)
                {
                    float px = -0.078f + k * 0.052f;
                    StandardMaterial3D lensMat;
                    if (k <= 1)
                        lensMat = (row == 0) ? p.Led : matLensDim;
                    else if (row == 3 && (k == 2 || k == 3))
                        lensMat = p.Led;
                    else if (row == 2 && k == 3)
                        lensMat = p.ButtonRed;
                    else
                        lensMat = p.ButtonBlue;
                    CreateBox($"Key3211_{row}_{k}", panelPivot, new Vector3(px, py, 0.015f), new Vector3(0.040f, 0.032f, 0.012f), lensMat);
                }
            }

            // 7. Attached IBM 3811 Control Unit on Right
            CreateBox("Seam3211_3811", vis, new Vector3(0.376f, 0.56f, 0.0f), new Vector3(0.014f, 0.96f, 0.76f), matPlinth);
            CreateBox("Body3811Core", vis, new Vector3(0.66f, 0.56f, -0.01f), new Vector3(0.55f, 0.96f, 0.72f), p.PebbleGrey);
            CreateBox("Door3811Front", vis, new Vector3(0.66f, 0.56f, 0.368f), new Vector3(0.55f, 0.96f, 0.024f), matBodyBlue);
            CreateBox("Badge3811Plate", vis, new Vector3(0.47f, 0.985f, 0.382f), new Vector3(0.11f, 0.024f, 0.008f), p.Aluminum);
            CreateBox("Top3811Deck", vis, new Vector3(0.66f, 1.048f, 0.0f), new Vector3(0.56f, 0.024f, 0.76f), matSideWhite);
            CreateBox("Right3811White", vis, new Vector3(0.935f, 0.56f, 0.0f), new Vector3(0.022f, 0.96f, 0.74f), matSideWhite);
            CreateBox("HighlightBar", vis, new Vector3(-0.28f, 1.304f, 0.362f), new Vector3(1.26f, 0.018f, 0.016f), p.Aluminum);
        }

        // =====================================================================
        // 6. IBM 3287 TABLETOP CLUSTER PRINTER
        // =====================================================================
        private static void BuildPrinter3287(Node3D vis, DeviceMaterialPalette p)
        {
            StandardMaterial3D matIvoryArm = p.ManilaCard;
            StandardMaterial3D matOrangeSwitch = p.ButtonRed;
            StandardMaterial3D matRedWindow = p.MatteBlack;
            StandardMaterial3D matPaper = p.Greenbar;

            // Stand
            CreateBox("StandTop", vis, new Vector3(0f, 0.74f, 0f), new Vector3(0.94f, 0.045f, 0.68f), p.Desk);
            CreateBox("StandLegL", vis, new Vector3(-0.42f, 0.36f, 0f), new Vector3(0.05f, 0.72f, 0.60f), p.Charcoal);
            CreateBox("StandLegR", vis, new Vector3(0.42f, 0.36f, 0f), new Vector3(0.05f, 0.72f, 0.60f), p.Charcoal);
            CreateBox("LowerPaperShelf", vis, new Vector3(0f, 0.22f, -0.02f), new Vector3(0.80f, 0.028f, 0.46f), p.SteelFrame);
            CreateBox("FanfoldSupplyBox", vis, new Vector3(0f, 0.31f, -0.02f), new Vector3(0.44f, 0.14f, 0.32f), matPaper);

            CreateBox("ChassisSubFrame", vis, new Vector3(0f, 0.774f, 0.0f), new Vector3(0.64f, 0.022f, 0.46f), p.Charcoal);

            // Off-white enclosure
            CreateBox("ChassisFrontSkirt", vis, new Vector3(0f, 0.818f, 0.195f), new Vector3(0.68f, 0.072f, 0.11f), p.OffWhite);
            CreateBox("ChassisLeftPillar", vis, new Vector3(-0.295f, 0.892f, 0.0f), new Vector3(0.090f, 0.215f, 0.50f), p.OffWhite);
            CreateBox("ChassisRightPillar", vis, new Vector3(0.295f, 0.892f, 0.0f), new Vector3(0.090f, 0.215f, 0.50f), p.OffWhite);
            CreateBox("ChassisFrontBridge", vis, new Vector3(0f, 0.968f, 0.190f), new Vector3(0.50f, 0.062f, 0.12f), p.OffWhite);
            CreateBox("ChassisRearBody", vis, new Vector3(0f, 0.892f, -0.145f), new Vector3(0.50f, 0.215f, 0.21f), p.OffWhite);
            CreateBox("ChassisMidFloor", vis, new Vector3(0f, 0.825f, 0.045f), new Vector3(0.50f, 0.080f, 0.22f), p.Charcoal);

            for (int side = -1; side <= 1; side += 2)
            {
                for (int s = 0; s < 9; s++)
                {
                    float lz = -0.22f + s * 0.017f;
                    CreateBox($"SideLouver_{side}_{s}", vis, new Vector3(side * 0.342f, 0.935f, lz), new Vector3(0.006f, 0.088f, 0.007f), p.Charcoal);
                }
            }

            // Right-side platen hand-knob
            CreateCylinder("PlatenKnobAxle", vis, new Vector3(0.354f, 0.925f, -0.025f), new Vector3(0f, 0f, 90f), new Vector3(0.022f, 0.024f, 0.022f), p.Aluminum);
            CreateCylinder("PlatenKnobCore", vis, new Vector3(0.376f, 0.925f, -0.025f), new Vector3(0f, 0f, 90f), new Vector3(0.072f, 0.026f, 0.072f), p.Charcoal);
            for (int r = 0; r < 10; r++)
            {
                float ang = r * Mathf.DegToRad(36f);
                CreateBox($"KnobRib_{r}", vis, new Vector3(0.376f, 0.925f + Mathf.Sin(ang) * 0.036f, -0.025f + Mathf.Cos(ang) * 0.036f), new Vector3(0.046f, 0.006f, 0.006f), p.MatteBlack);
            }
            CreateBox("RightSideLatchSlot", vis, new Vector3(0.342f, 0.865f, 0.115f), new Vector3(0.008f, 0.016f, 0.034f), p.Charcoal);

            CreateQuad("ModelBadge3287", vis, new Vector3(0.285f, 1.002f, 0.165f), new Vector3(-90f, 0f, 0f), new Vector2(0.056f, 0.044f), p.Badge3287);

            // Sloped Front Operator Control Panel
            var panelPivot = new Node3D
            {
                Name = "ControlPanel3287Pivot",
                Position = new Vector3(0f, 0.896f, 0.214f),
                RotationDegrees = new Vector3(-16f, 0f, 0f)
            };
            vis.AddChild(panelPivot);

            CreateBox("ControlPanelBacking", panelPivot, Vector3.Zero, new Vector3(0.50f, 0.094f, 0.014f), p.MatteBlack);
            CreateBox("PowerRockerBezel", panelPivot, new Vector3(-0.228f, 0.006f, 0.009f), new Vector3(0.020f, 0.032f, 0.008f), p.Charcoal);
            CreateBox("PowerRockerSwitch", panelPivot, new Vector3(-0.228f, 0.006f, 0.014f), new Vector3(0.013f, 0.024f, 0.010f), matOrangeSwitch);
            CreateBox("StatusLedWindow", panelPivot, new Vector3(-0.148f, 0.006f, 0.009f), new Vector3(0.118f, 0.068f, 0.006f), matRedWindow);
            CreateBox("ReadyLed", panelPivot, new Vector3(-0.184f, 0.024f, 0.015f), new Vector3(0.028f, 0.014f, 0.006f), p.Led);
            CreateBox("StatusLed2", panelPivot, new Vector3(-0.144f, 0.024f, 0.014f), new Vector3(0.016f, 0.010f, 0.004f), matOrangeSwitch);

            for (int k = 0; k < 6; k++)
            {
                float bx = -0.056f + k * 0.026f;
                CreateBox($"BlueKeyTop_{k}", panelPivot, new Vector3(bx, 0.010f, 0.013f), new Vector3(0.018f, 0.016f, 0.012f), p.ButtonBlue);
                CreateBox($"BlueKeyBot_{k}", panelPivot, new Vector3(bx, -0.016f, 0.013f), new Vector3(0.018f, 0.016f, 0.012f), p.ButtonBlue);
            }
            CreateBox("BlueKeyFn1", panelPivot, new Vector3(0.118f, 0.006f, 0.013f), new Vector3(0.019f, 0.016f, 0.012f), p.ButtonBlue);
            CreateBox("BlueKeyFn2", panelPivot, new Vector3(0.118f, -0.018f, 0.013f), new Vector3(0.019f, 0.016f, 0.012f), p.ButtonBlue);
            CreateBox("BlueKeyFn3", panelPivot, new Vector3(0.156f, 0.004f, 0.013f), new Vector3(0.019f, 0.016f, 0.012f), p.ButtonBlue);

            for (int w = 0; w < 2; w++)
            {
                float wx = 0.204f + w * 0.022f;
                CreateBox($"ThumbwheelFrame_{w}", panelPivot, new Vector3(wx, -0.014f, 0.010f), new Vector3(0.018f, 0.032f, 0.008f), p.Charcoal);
                CreateBox($"ThumbwheelDigit_{w}", panelPivot, new Vector3(wx, -0.014f, 0.015f), new Vector3(0.009f, 0.014f, 0.004f), p.OffWhite);
            }

            // Platen Well & Ballistic Printhead
            CreateBox("PlatenWell", vis, new Vector3(0f, 0.915f, 0.045f), new Vector3(0.49f, 0.095f, 0.19f), p.MatteBlack);
            CreateCylinder("PlatenRoller", vis, new Vector3(0f, 0.940f, -0.005f), new Vector3(0f, 0f, 90f), new Vector3(0.044f, 0.235f, 0.044f), p.Charcoal);
            CreateCylinder("CarriageShaft", vis, new Vector3(0f, 0.952f, 0.068f), new Vector3(0f, 0f, 90f), new Vector3(0.018f, 0.24f, 0.018f), p.Aluminum);

            var headRoot = new Node3D { Name = "DotMatrixPrintHead", Position = new Vector3(0f, 0.962f, 0.056f) };
            vis.AddChild(headRoot);
            CreateBox("HeadChassis", headRoot, Vector3.Zero, new Vector3(0.064f, 0.044f, 0.058f), p.Charcoal);
            CreateBox("HeadFinTop", headRoot, new Vector3(0f, 0.024f, 0.004f), new Vector3(0.054f, 0.010f, 0.048f), p.Aluminum);
            CreateBox("HeadNose", headRoot, new Vector3(0f, -0.004f, -0.034f), new Vector3(0.024f, 0.026f, 0.016f), p.SteelFrame);

            CreateBox("PlatenAcousticShield", vis, new Vector3(0f, 0.978f, 0.088f), new Vector3(0.485f, 0.012f, 0.072f), p.ClearAcrylic);

            for (int side = -1; side <= 1; side += 2)
            {
                float ax = side * 0.250f;
                CreateBox($"TractorArmBase_{side}", vis, new Vector3(ax, 1.032f, 0.005f), new Vector3(0.054f, 0.082f, 0.21f), matIvoryArm);
                CreateBox($"TractorArmCap_{side}", vis, new Vector3(ax, 1.078f, -0.010f), new Vector3(0.048f, 0.026f, 0.18f), matIvoryArm);
            }

            CreateCylinder("TractorRodFront", vis, new Vector3(0f, 1.045f, 0.045f), new Vector3(0f, 0f, 90f), new Vector3(0.013f, 0.24f, 0.013f), p.Aluminum);
            CreateCylinder("TractorRodRear", vis, new Vector3(0f, 1.072f, -0.015f), new Vector3(0f, 0f, 90f), new Vector3(0.012f, 0.24f, 0.012f), p.Aluminum);
            CreateCylinder("PinchRollerRod", vis, new Vector3(0f, 1.105f, -0.095f), new Vector3(0f, 0f, 90f), new Vector3(0.010f, 0.24f, 0.010f), p.Aluminum);
            for (int w = 0; w < 4; w++)
                CreateCylinder($"PinchWheel_{w}", vis, new Vector3(-0.15f + w * 0.10f, 1.105f, -0.095f), new Vector3(0f, 0f, 90f), new Vector3(0.032f, 0.008f, 0.032f), p.MatteBlack);

            for (int side = -1; side <= 1; side += 2)
            {
                float tx = side * 0.145f;
                CreateBox($"TractorClamp_{side}", vis, new Vector3(tx, 1.056f, 0.028f), new Vector3(0.030f, 0.078f, 0.076f), p.Charcoal);
                CreateBox($"TractorLatch_{side}", vis, new Vector3(tx + side * 0.014f, 1.072f, 0.056f), new Vector3(0.012f, 0.044f, 0.022f), p.Aluminum);
            }

            CreateCylinder("AntiStaticTinselBar", vis, new Vector3(0f, 1.148f, -0.068f), new Vector3(0f, 0f, 90f), new Vector3(0.018f, 0.235f, 0.018f), p.Aluminum);

            for (int wire = 0; wire < 7; wire++)
            {
                float wx = -0.21f + wire * 0.070f;
                CreateCylinder($"WireRackRail_{wire}", vis, new Vector3(wx, 1.192f, -0.115f), new Vector3(72f, 0f, 0f), new Vector3(0.0045f, 0.165f, 0.0045f), p.Aluminum);
                CreateCylinder($"WireRackLeg_{wire}", vis, new Vector3(wx, 1.115f, -0.245f), new Vector3(-16f, 0f, 0f), new Vector3(0.0045f, 0.095f, 0.0045f), p.Aluminum);
            }
            CreateCylinder("WireRackCrossFront", vis, new Vector3(0f, 1.238f, 0.032f), new Vector3(0f, 0f, 90f), new Vector3(0.0055f, 0.22f, 0.0055f), p.Aluminum);
            CreateCylinder("WireRackCrossMid", vis, new Vector3(0f, 1.202f, -0.095f), new Vector3(0f, 0f, 90f), new Vector3(0.0055f, 0.22f, 0.0055f), p.Aluminum);
            CreateCylinder("WireRackCrossRear", vis, new Vector3(0f, 1.160f, -0.235f), new Vector3(0f, 0f, 90f), new Vector3(0.0055f, 0.22f, 0.0055f), p.Aluminum);

            // Continuous Greenbar Paper
            var paperRoot = new Node3D { Name = "GreenbarStack", Position = new Vector3(0f, 1.075f, 0.005f) };
            vis.AddChild(paperRoot);
            var sheetRise = CreateBox("PaperRise", paperRoot, new Vector3(0f, 0.025f, 0.015f), new Vector3(0.285f, 0.22f, 0.004f), matPaper);
            sheetRise.RotationDegrees = new Vector3(-14f, 0f, 0f);
            var sheetDrape = CreateBox("PaperDrape", paperRoot, new Vector3(0f, 0.140f, -0.105f), new Vector3(0.285f, 0.004f, 0.26f), matPaper);
            sheetDrape.RotationDegrees = new Vector3(18f, 0f, 0f);

            CreateBox("HighlightBar", vis, new Vector3(0f, 0.996f, 0.246f), new Vector3(0.66f, 0.014f, 0.012f), p.Aluminum);
        }

        // =====================================================================
        // 7. IBM PROPRINTER XL
        // =====================================================================
        private static void BuildPrinterProprinterXl(Node3D vis, DeviceMaterialPalette p)
        {
            CreateBox("StandTop", vis, new Vector3(0f, 0.74f, 0f), new Vector3(0.94f, 0.045f, 0.68f), p.Desk);
            CreateBox("StandLegL", vis, new Vector3(-0.42f, 0.36f, 0f), new Vector3(0.05f, 0.72f, 0.60f), p.Charcoal);
            CreateBox("StandLegR", vis, new Vector3(0.42f, 0.36f, 0f), new Vector3(0.05f, 0.72f, 0.60f), p.Charcoal);
            CreateBox("LowerPaperShelf", vis, new Vector3(0f, 0.22f, -0.02f), new Vector3(0.80f, 0.028f, 0.46f), p.SteelFrame);
            CreateBox("FanfoldSupplyBox", vis, new Vector3(0f, 0.31f, -0.02f), new Vector3(0.44f, 0.14f, 0.32f), p.Greenbar);

            var unit = new Node3D { Name = "ProprinterXlUnit", Position = Vector3.Zero };
            vis.AddChild(unit);
            BuildProprinterXlUnit(unit, p);
        }

        private static void BuildProprinterXlUnit(Node3D vis, DeviceMaterialPalette p)
        {
            CreateBox("ChassisLowerBase", vis, new Vector3(0f, 0.785f, 0.0f), new Vector3(0.66f, 0.045f, 0.42f), p.Charcoal);
            CreateBox("ChassisRearDeck", vis, new Vector3(0.06f, 0.855f, -0.10f), new Vector3(0.54f, 0.13f, 0.22f), p.OffWhite);
            CreateBox("ChassisFrontSlope", vis, new Vector3(0.075f, 0.835f, 0.11f), new Vector3(0.51f, 0.095f, 0.20f), p.OffWhite);
            CreateBox("ChassisLeftBay", vis, new Vector3(-0.255f, 0.848f, 0.0f), new Vector3(0.15f, 0.125f, 0.42f), p.OffWhite);
            CreateBox("ChassisRightCheek", vis, new Vector3(0.315f, 0.848f, 0.0f), new Vector3(0.04f, 0.125f, 0.42f), p.OffWhite);

            CreateQuad("ModelBadgeProprinter", vis, new Vector3(-0.255f, 0.912f, 0.04f), new Vector3(-90f, 0f, 0f), new Vector2(0.10f, 0.024f), p.Badge3287);
            CreateQuad("StatusChartDecal", vis, new Vector3(-0.255f, 0.912f, 0.135f), new Vector3(-90f, 0f, 0f), new Vector2(0.115f, 0.095f), p.Chart3287);
            for (int s = 0; s < 7; s++)
                CreateBox($"VentSlot_{s}", vis, new Vector3(-0.332f, 0.855f, 0.04f + s * 0.022f), new Vector3(0.008f, 0.055f, 0.008f), p.PebbleGrey);

            var podPivot = new Node3D
            {
                Name = "ControlPodProprinterPivot",
                Position = new Vector3(-0.24f, 0.812f, 0.222f),
                RotationDegrees = new Vector3(-32f, 0f, 0f)
            };
            vis.AddChild(podPivot);
            CreateBox("ControlPodProprinter", podPivot, Vector3.Zero, new Vector3(0.135f, 0.085f, 0.055f), p.Charcoal);
            CreateQuad("ControlPodFace", podPivot, new Vector3(0f, 0f, 0.030f), Vector3.Zero, new Vector2(0.122f, 0.075f), p.Pod3287);
            CreateBox("ReadyLed", podPivot, new Vector3(-0.032f, 0.024f, 0.032f), new Vector3(0.018f, 0.010f, 0.006f), p.Led);

            CreateBox("FrontPaperApron", vis, new Vector3(0.075f, 0.782f, 0.225f), new Vector3(0.49f, 0.026f, 0.065f), p.Charcoal);
            CreateBox("PlatenWell", vis, new Vector3(0.065f, 0.865f, 0.005f), new Vector3(0.46f, 0.055f, 0.14f), p.Charcoal);
            CreateCylinder("CarriageShaft", vis, new Vector3(0.065f, 0.875f, 0.015f), new Vector3(0f, 0f, 90f), new Vector3(0.016f, 0.22f, 0.016f), p.Aluminum);
            CreateBox("DotMatrixPrintHead", vis, new Vector3(0.065f, 0.882f, 0.025f), new Vector3(0.058f, 0.036f, 0.048f), p.Charcoal);
            CreateBox("PaperBailLever", vis, new Vector3(-0.165f, 0.895f, 0.015f), new Vector3(0.014f, 0.052f, 0.08f), p.Charcoal);

            var greenbarSheet = CreateBox("GreenbarStack", vis, new Vector3(0.065f, 0.905f, -0.055f), new Vector3(0.38f, 0.14f, 0.010f), p.Greenbar);
            greenbarSheet.RotationDegrees = new Vector3(48f, 0f, 0f);

            var cover = CreateBox("SmokedPlatenCover", vis, new Vector3(0.065f, 0.912f, 0.012f), new Vector3(0.465f, 0.014f, 0.155f), p.ClearAcrylic);
            cover.RotationDegrees = new Vector3(8f, 0f, 0f);
            for (int r = 0; r < 9; r++)
            {
                float rx = -0.18f + r * 0.045f;
                CreateBox($"AcrylicRib_{r}", cover, new Vector3(rx, 0.008f, 0f), new Vector3(0.004f, 0.005f, 0.15f), p.Aluminum);
            }

            CreateBox("HighlightBar", vis, new Vector3(0.075f, 0.886f, 0.212f), new Vector3(0.49f, 0.016f, 0.014f), p.Aluminum);
        }

        // =====================================================================
        // SHARED SUB-ASSEMBLIES & PRIMITIVE HELPERS
        // =====================================================================
        private static void BuildBeamSpringKeyboard(Node3D parent, Vector3 localPos, DeviceMaterialPalette p)
        {
            // Faithful to Terminal IBM 3278.jpg:
            // Chunky sloped off-white beam-spring wedge with wide smooth upper forehead,
            // left 1x3 black key cluster (ERASE EOF / ERASE INPUT / TEST),
            // center 5-row staggered QWERTY (slate-grey alphas + matte-black modifiers + black spacebar),
            // and right 2x4 black cluster (PA1/PA2/INS/DEL + 4 arrow keys).
            var kbRoot = new Node3D
            {
                Name = "Keyboard3270_Detailed",
                Position = new Vector3(localPos.X, 0.764f, localPos.Z)
            };
            parent.AddChild(kbRoot);

            var kbProf = new[]
            {
                new Vector2(-0.138f, 0.000f),
                new Vector2( 0.136f, 0.000f),
                new Vector2( 0.136f, 0.024f),
                new Vector2( 0.118f, 0.034f),
                new Vector2(-0.125f, 0.072f),
                new Vector2(-0.138f, 0.066f)
            };
            CreateProfileExtrusionX("KbdBody", kbRoot, Vector3.Zero, kbProf, 0.566f, p.OffWhite);

            var kDeck = new Node3D
            {
                Name = "Kbd3278Deck",
                Position = new Vector3(0f, 0.052f, 0.008f),
                RotationDegrees = new Vector3(9.0f, 0f, 0f)
            };
            kbRoot.AddChild(kDeck);

            // Three separated dark recessed keywells matching Terminal IBM 3278.jpg
            CreateBox("WellLeft",   kDeck, new Vector3(-0.228f, 0.001f,  0.006f), new Vector3(0.034f, 0.005f, 0.094f), p.MatteBlack);
            CreateBox("WellCenter", kDeck, new Vector3(-0.020f, 0.001f,  0.012f), new Vector3(0.354f, 0.005f, 0.116f), p.MatteBlack);
            CreateBox("WellRight",  kDeck, new Vector3( 0.214f, 0.001f,  0.014f), new Vector3(0.062f, 0.005f, 0.104f), p.MatteBlack);

            var matAlpha    = DeviceMaterialPalette.MakeLit(new Color(0.42f, 0.43f, 0.44f), null, 0.05f, 0.34f);
            var matAlphaTop = DeviceMaterialPalette.MakeLit(new Color(0.52f, 0.53f, 0.54f), null, 0.04f, 0.40f);
            var matMod      = DeviceMaterialPalette.MakeLit(new Color(0.11f, 0.11f, 0.12f), null, 0.06f, 0.34f);
            var matModTop   = DeviceMaterialPalette.MakeLit(new Color(0.18f, 0.18f, 0.19f), null, 0.05f, 0.40f);

            var alphaKeys = new KeycapBatch();
            var modKeys   = new KeycapBatch();

            const float u  = 0.0202f;
            const float kw = 0.0180f;
            const float kd = 0.0180f;
            const float kh = 0.0130f; // chunky high-profile beam-spring keycaps!
            const float ky = 0.003f;

            // Left 1x3 black cluster (ERASE EOF, ERASE INPUT, TEST)
            for (int r = 0; r < 3; r++)
                modKeys.AddKey(new Vector3(-0.228f, ky, -0.022f + r * 0.027f), kw * 1.15f, kd * 1.05f, kh);

            // Center 5-row staggered QWERTY block
            float ml = -0.178f;
            float[] rz = { -0.032f, -0.010f, 0.012f, 0.034f, 0.056f };
            // Row 0: 12 slate-grey numbers/symbols + 3 black PF/func keys
            for (int c = 0; c < 12; c++)
                alphaKeys.AddKey(new Vector3(ml + (0.6f + c) * u, ky, rz[0]), kw, kd, kh);
            for (int c = 12; c < 15; c++)
                modKeys.AddKey(new Vector3(ml + (0.7f + c) * u, ky, rz[0]), kw, kd, kh);

            // Row 1: black Tab + 12 slate-grey QWERTY + 2 black keys
            modKeys.AddKey(new Vector3(ml + 0.35f * u, ky, rz[1]), kw * 1.50f, kd, kh);
            for (int c = 0; c < 12; c++)
                alphaKeys.AddKey(new Vector3(ml + (1.65f + c) * u, ky, rz[1]), kw, kd, kh);
            modKeys.AddKey(new Vector3(ml + 14.0f * u, ky, rz[1]), kw, kd, kh);
            modKeys.AddKey(new Vector3(ml + 15.1f * u, ky, rz[1]), kw * 1.15f, kd, kh);

            // Row 2: black Lock + 11 slate-grey ASDF + 2 black keys
            modKeys.AddKey(new Vector3(ml + 0.45f * u, ky, rz[2]), kw * 1.75f, kd, kh);
            for (int c = 0; c < 11; c++)
                alphaKeys.AddKey(new Vector3(ml + (1.90f + c) * u, ky, rz[2]), kw, kd, kh);
            modKeys.AddKey(new Vector3(ml + 13.5f * u, ky, rz[2]), kw * 1.45f, kd, kh);
            modKeys.AddKey(new Vector3(ml + 15.0f * u, ky, rz[2]), kw * 1.35f, kd, kh);

            // Row 3: black Shift + 10 slate-grey ZXCV + black Shift + ALPHA
            modKeys.AddKey(new Vector3(ml + 0.65f * u, ky, rz[3]), kw * 2.10f, kd, kh);
            for (int c = 0; c < 10; c++)
                alphaKeys.AddKey(new Vector3(ml + (2.30f + c) * u, ky, rz[3]), kw, kd, kh);
            modKeys.AddKey(new Vector3(ml + 13.35f * u, ky, rz[3]), kw * 1.75f, kd, kh);
            modKeys.AddKey(new Vector3(ml + 15.05f * u, ky, rz[3]), kw * 1.45f, kd, kh);

            // Row 4: black RESET + black Spacebar + black ENTER
            modKeys.AddKey(new Vector3(ml + 0.85f * u, ky, rz[4]), kw * 1.95f, kd * 0.90f, kh * 0.92f);
            modKeys.AddKey(new Vector3(ml + 7.45f * u, ky, rz[4]), u * 8.6f, kd * 0.95f, kh * 0.92f);
            modKeys.AddKey(new Vector3(ml + 14.45f * u, ky, rz[4]), kw * 2.25f, kd * 0.95f, kh * 0.95f);

            // Right 2x4 black cluster (PA1/PA2, INS/DEL, 4 cursor arrows)
            for (int r = 0; r < 4; r++)
            {
                float kz = -0.022f + r * 0.024f;
                modKeys.AddKey(new Vector3(0.201f, ky, kz), kw * 1.05f, kd, kh);
                modKeys.AddKey(new Vector3(0.226f, ky, kz), kw * 1.05f, kd, kh);
            }

            alphaKeys.Commit("Kbd3278Alpha", kDeck, matAlpha, matAlphaTop);
            modKeys.Commit("Kbd3278Mod",     kDeck, matMod,   matModTop);

            // Signature coiled off-white cable looping out left rear (visible in Terminal IBM 3278.jpg)
            Vector3[] cablePts =
            {
                new Vector3(-0.295f, 0.024f, -0.05f),
                new Vector3(-0.355f, 0.020f, -0.09f),
                new Vector3(-0.385f, 0.018f, -0.15f),
                new Vector3(-0.350f, 0.018f, -0.21f),
                new Vector3(-0.265f, 0.020f, -0.26f),
                new Vector3(-0.165f, 0.024f, -0.29f)
            };
            for (int c = 0; c < cablePts.Length; c++)
                CreateCylinder($"KbdCableSeg_{c}", kbRoot, cablePts[c], new Vector3(0f, c * 28f, 90f), new Vector3(0.013f, 0.032f, 0.013f), p.OffWhite);
        }

        // =====================================================================
        // 8. IBM 029 CARD PUNCH (KEYPUNCH) — faithful port from E:\ComputerRoom
        // =====================================================================
        private static void BuildKeypunch029(Node3D vis, DeviceMaterialPalette p)
        {
            StandardMaterial3D matBlk = p.MatteBlack ?? p.Charcoal;
            StandardMaterial3D matSky = p.ButtonBlue ?? p.IbmBlue;
            StandardMaterial3D matRed = p.ButtonRed ?? p.Led;
            StandardMaterial3D matKeyGrey = p.ButtonGrey ?? p.OffWhite;
            StandardMaterial3D matCardManila = p.PunchCardFaceManila ?? p.ManilaCard;
            StandardMaterial3D matCardBlue = p.PunchCardFaceBlue ?? matSky;

            // 1. Brushed-Steel Tubular Desk Frame & Side H-Bars (y = 0..0.72m)
            float[] lx = { -0.56f, 0.56f };
            float[] lz = { -0.34f, 0.34f };
            foreach (float x in lx)
            {
                foreach (float z in lz)
                    CreateBox($"Leg_{x:F2}_{z:F2}", vis, new Vector3(x, 0.36f, z), new Vector3(0.034f, 0.72f, 0.034f), p.Aluminum);
                CreateBox($"SideBar_{x:F2}", vis, new Vector3(x, 0.18f, 0f), new Vector3(0.028f, 0.028f, 0.68f), p.Aluminum);
            }

            // 2. Under-Desk Dark Slate/Charcoal Electronics & Chip-Box Cabinet + Red Breaker Switch
            CreateBox("UnderDeskCabinet", vis, new Vector3(0f, 0.45f, -0.02f), new Vector3(1.06f, 0.50f, 0.62f), matBlk);
            CreateBox("ChipBoxDoor", vis, new Vector3(0.10f, 0.40f, 0.294f), new Vector3(0.32f, 0.22f, 0.012f), p.Charcoal);
            CreateBox("ChipBoxHandle", vis, new Vector3(0.10f, 0.47f, 0.302f), new Vector3(0.11f, 0.020f, 0.010f), matBlk);
            CreateBox("MainPowerSwitchPlate", vis, new Vector3(0.42f, 0.55f, 0.295f), new Vector3(0.044f, 0.054f, 0.012f), matRed);
            CreateBox("MainPowerToggle", vis, new Vector3(0.42f, 0.555f, 0.306f), new Vector3(0.022f, 0.024f, 0.018f), p.OffWhite);

            // Coiled grey power cord resting on floor underneath
            for (int c = 0; c < 8; c++)
            {
                float ang = Mathf.DegToRad(c * 45f);
                CreateCylinder($"PowerCordCoil_{c}", vis,
                    new Vector3(0.12f + Mathf.Cos(ang) * 0.14f, 0.012f, 0.08f + Mathf.Sin(ang) * 0.10f),
                    new Vector3(0f, -c * 45f, 90f), new Vector3(0.015f, 0.055f, 0.015f), p.PebbleGrey);
            }

            // 3. Wide Off-White / Light-Grey Laminate Tabletop (y = 0.725m)
            CreateBox("DeskTop029", vis, new Vector3(0f, 0.725f, 0f), new Vector3(1.26f, 0.038f, 0.80f), p.OffWhite);
            CreateBox("DeskEdgeTrim", vis, new Vector3(0f, 0.725f, 0.402f), new Vector3(1.26f, 0.036f, 0.008f), p.PebbleGrey);

            // 4. Sloped Pebble-Grey Upper Punch/Read/Program-Drum/Hopper Mechanism
            var mech = new Node3D { Name = "Mechanism029", Position = new Vector3(0f, 0.744f, -0.15f) };
            vis.AddChild(mech);

            CreateBox("MechBasePlinth", mech, new Vector3(0f, 0.028f, 0f), new Vector3(1.06f, 0.056f, 0.40f), p.PebbleGrey);
            CreateBox("MechRearWall", mech, new Vector3(0f, 0.165f, -0.165f), new Vector3(1.06f, 0.31f, 0.08f), p.PebbleGrey);
            CreateBox("MechLeftCheek", mech, new Vector3(-0.50f, 0.155f, -0.02f), new Vector3(0.07f, 0.29f, 0.35f), p.PebbleGrey);
            CreateBox("MechRightCheek", mech, new Vector3(0.50f, 0.155f, -0.02f), new Vector3(0.07f, 0.29f, 0.35f), p.PebbleGrey);
            CreateBox("FrontStainlessSill", mech, new Vector3(0f, 0.052f, 0.175f), new Vector3(0.94f, 0.022f, 0.055f), p.Aluminum);
            CreateBox("BackSpaceTab", mech, new Vector3(-0.08f, 0.066f, 0.185f), new Vector3(0.034f, 0.012f, 0.024f), p.OffWhite);

            // Left Third: Angled Brushed-Aluminum Output Card Stacker
            var stackerBed = CreateBox("OutputStackerBed", mech, new Vector3(-0.30f, 0.185f, -0.02f), new Vector3(0.28f, 0.018f, 0.26f), p.Aluminum);
            stackerBed.RotationDegrees = new Vector3(52f, 0f, 0f);
            CreateBox("OutputStackerApron", mech, new Vector3(-0.30f, 0.088f, 0.085f), new Vector3(0.28f, 0.035f, 0.14f), p.Aluminum);
            CreateBox("OutputStackerDeck", mech, new Vector3(-0.30f, 0.125f, 0.055f), new Vector3(0.22f, 0.048f, 0.10f), p.ManilaCard);

            // Middle Third: Program Drum Hood + Vertical Program Drum Window + Read Station
            CreateBox("ProgramDrumHood", mech, new Vector3(-0.01f, 0.235f, -0.03f), new Vector3(0.24f, 0.165f, 0.28f), p.PebbleGrey);
            CreateBox("ProgramDrumWindowRecess", mech, new Vector3(0.02f, 0.235f, 0.112f), new Vector3(0.058f, 0.135f, 0.016f), matBlk);
            CreateCylinder("ProgramDrumCyl", mech, new Vector3(0.02f, 0.235f, 0.095f), Vector3.Zero, new Vector3(0.046f, 0.060f, 0.046f), p.ManilaCard);
            CreateBox("ColumnIndicatorRed", mech, new Vector3(0.02f, 0.195f, 0.118f), new Vector3(0.016f, 0.008f, 0.010f), matRed);
            CreateBox("ReadStationTrack", mech, new Vector3(-0.01f, 0.092f, 0.06f), new Vector3(0.26f, 0.078f, 0.18f), matBlk);
            CreateCylinder("ReadGuideRod", mech, new Vector3(0.10f, 0.105f, 0.11f), new Vector3(14f, 0f, 0f), new Vector3(0.016f, 0.062f, 0.016f), p.Aluminum);

            // Right Third: Card Input Hopper with Twin Grey Pusher Ears + Punch Station
            CreateBox("PunchStationBlock", mech, new Vector3(0.14f, 0.215f, 0.04f), new Vector3(0.11f, 0.145f, 0.22f), p.PebbleGrey);
            CreateBox("InputHopperHood", mech, new Vector3(0.32f, 0.245f, 0.04f), new Vector3(0.28f, 0.120f, 0.20f), p.PebbleGrey);
            CreateBox("HopperWell", mech, new Vector3(0.32f, 0.295f, -0.05f), new Vector3(0.22f, 0.060f, 0.14f), matBlk);
            CreateBox("HopperCardDeck", mech, new Vector3(0.32f, 0.315f, -0.05f), new Vector3(0.19f, 0.075f, 0.09f), p.ManilaCard);
            CreateBox("HopperEarL", mech, new Vector3(0.265f, 0.345f, -0.02f), new Vector3(0.048f, 0.055f, 0.040f), p.PebbleGrey);
            CreateBox("HopperEarR", mech, new Vector3(0.375f, 0.345f, -0.02f), new Vector3(0.048f, 0.055f, 0.040f), p.PebbleGrey);
            CreateQuad("ModelBadge029", mech, new Vector3(0.34f, 0.255f, 0.142f), Vector3.Zero, new Vector2(0.13f, 0.026f), p.Badge029 ?? p.Aluminum);

            // Open Punch Station Bed + animated card in punch track
            CreateBox("PunchStationBed", mech, new Vector3(0.30f, 0.088f, 0.07f), new Vector3(0.26f, 0.045f, 0.16f), p.Aluminum);
            CreateBox("CardInPunchTrack", mech, new Vector3(0.29f, 0.116f, 0.08f), new Vector3(0.185f, 0.004f, 0.082f), p.ManilaCard);

            // 5. Movable Off-White 029 Keypunch Keyboard Unit on Right Side of Desk (from ibm_029-2.jpg)
            var kbd = new Node3D
            {
                Name = "KeypunchKeyboard029",
                Position = new Vector3(0.20f, 0.744f, 0.18f),
                RotationDegrees = new Vector3(0f, -4f, 0f)
            };
            vis.AddChild(kbd);

            // Sculpted off-white trapezoid wedge housing matching ibm_029-2.jpg
            var kbd029Prof = new[]
            {
                new Vector2(-0.125f, 0.000f),
                new Vector2( 0.145f, 0.000f),
                new Vector2( 0.145f, 0.016f),
                new Vector2( 0.006f, 0.056f),   // top of sloped keywell
                new Vector2(-0.012f, 0.132f),   // top front edge of switch panel hood
                new Vector2(-0.112f, 0.132f),   // flat top of rear hood
                new Vector2(-0.125f, 0.118f)    // rear bevel
            };
            CreateProfileExtrusionX("Kbd029Shell", kbd, Vector3.Zero, kbd029Prof, 0.402f, p.OffWhite);
            CreateQuad("SwitchPanel029", kbd, new Vector3(0f, 0.094f, -0.001f), new Vector3(-13.5f, 0f, 0f), new Vector2(0.368f, 0.074f), p.Switch029 ?? p.Aluminum);

            // 6 physical 3D toggle switches across the brushed-aluminum bezel (1 left, 4 center, 1 right)
            float[] swX = { -0.135f, -0.058f, -0.022f, 0.014f, 0.050f, 0.138f };
            for (int s = 0; s < swX.Length; s++)
            {
                CreateCylinder($"ToggleNut_{s}", kbd, new Vector3(swX[s], 0.096f, 0.002f), new Vector3(76f, 0f, 0f), new Vector3(0.011f, 0.007f, 0.011f), p.Aluminum);
                CreateCylinder($"ToggleBat_{s}", kbd, new Vector3(swX[s], 0.100f, 0.011f), new Vector3(56f, 0f, 0f), new Vector3(0.005f, 0.014f, 0.005f), matBlk);
            }

            // Matte-black sloped keywell + authentic sculpted IBM 029 sky-blue & light-grey keycap layout
            var keyWell = new Node3D
            {
                Name = "Kbd029KeywellPivot",
                Position = new Vector3(0f, 0.036f, 0.072f),
                RotationDegrees = new Vector3(16.0f, 0f, 0f)
            };
            kbd.AddChild(keyWell);
            CreateBox("Kbd029Keywell", keyWell, Vector3.Zero, new Vector3(0.376f, 0.008f, 0.138f), matBlk);

            var mat029Blue    = DeviceMaterialPalette.MakeLit(new Color(0.24f, 0.56f, 0.88f), null, 0.04f, 0.36f);
            var mat029BlueTop = DeviceMaterialPalette.MakeLit(new Color(0.34f, 0.66f, 0.96f), null, 0.03f, 0.42f);
            var mat029Grey    = DeviceMaterialPalette.MakeLit(new Color(0.76f, 0.77f, 0.75f), null, 0.04f, 0.34f);
            var mat029GreyTop = DeviceMaterialPalette.MakeLit(new Color(0.84f, 0.85f, 0.83f), null, 0.03f, 0.40f);

            var blueKeys = new KeycapBatch();
            var greyKeys = new KeycapBatch();
            const float u29  = 0.0242f;
            const float kw29 = 0.0216f;
            const float kd29 = 0.0212f;
            const float kh29 = 0.0135f;
            const float ky29 = 0.004f;

            // Row 0 (top): MULT PCH (blue) + 4 grey + 2 blue (DUP) + 2 grey + 3 blue (PROG/REL/FEED)
            float r0 = -0.048f;
            blueKeys.AddKey(new Vector3(-0.132f, ky29, r0), kw29, kd29, kh29);
            for (int c = 0; c < 4; c++)
                greyKeys.AddKey(new Vector3(-0.106f + c * u29, ky29, r0), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.106f + 4.1f * u29, ky29, r0), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.106f + 5.1f * u29, ky29, r0), kw29, kd29, kh29);
            greyKeys.AddKey(new Vector3(-0.106f + 6.2f * u29, ky29, r0), kw29, kd29, kh29);
            greyKeys.AddKey(new Vector3(-0.106f + 7.2f * u29, ky29, r0), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.106f + 8.3f * u29, ky29, r0), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.106f + 9.3f * u29, ky29, r0), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.106f + 10.3f * u29, ky29, r0), kw29, kd29, kh29);

            // Row 1: ERROR RESET (wide blue) + Q..P (10 grey) + FEED (blue)
            float r1 = -0.024f;
            blueKeys.AddKey(new Vector3(-0.148f, ky29, r1), kw29 * 1.45f, kd29, kh29);
            for (int c = 0; c < 10; c++)
                greyKeys.AddKey(new Vector3(-0.114f + c * u29, ky29, r1), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.114f + 10.1f * u29, ky29, r1), kw29, kd29, kh29);

            // Row 2: NUMERIC (wide blue) + A..L (9 grey) + REG + AUX DUP (blue) + tall LEFT ZERO (blue spanning r1-r2)
            float r2 = 0.000f;
            blueKeys.AddKey(new Vector3(-0.152f, ky29, r2), kw29 * 1.75f, kd29, kh29);
            for (int c = 0; c < 9; c++)
                greyKeys.AddKey(new Vector3(-0.108f + c * u29, ky29, r2), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.108f + 9.1f * u29, ky29, r2), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.108f + 10.1f * u29, ky29, r2), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3( 0.158f, ky29, (r1 + r2) * 0.5f), kw29 * 1.15f, u29 * 1.95f, kh29); // LEFT ZERO

            // Row 3: Z../ (9 grey) + ALPHA (wide blue on right)
            float r3 = 0.024f;
            for (int c = 0; c < 9; c++)
                greyKeys.AddKey(new Vector3(-0.102f + c * u29, ky29, r3), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(0.136f, ky29, r3), kw29 * 1.85f, kd29, kh29); // ALPHA

            // Row 4: Iconic wide sky-blue Spacebar
            blueKeys.AddKey(new Vector3(-0.015f, ky29, 0.048f), 0.228f, kd29 * 0.95f, kh29 * 0.92f);

            blueKeys.Commit("Kbd029BlueKeys", keyWell, mat029Blue, mat029BlueTop);
            greyKeys.Commit("Kbd029GreyKeys", keyWell, mat029Grey, mat029GreyTop);

            // 6. 80-Column Punch Cards on the Left Side of the Desk (neat JCL deck + fanned cards!)
            CreateBox("DeskCardDeckStack", vis, new Vector3(-0.44f, 0.785f, 0.18f), new Vector3(0.090f, 0.082f, 0.195f), p.ManilaCard);
            CreateQuad("DeskCardDeckTop", vis, new Vector3(-0.44f, 0.827f, 0.18f), new Vector3(-90f, 90f, 0f), new Vector2(0.195f, 0.090f), matCardManila);
            var stripe = CreateBox("DeckMarkerStripe", vis, new Vector3(-0.394f, 0.785f, 0.18f), new Vector3(0.003f, 0.095f, 0.014f), matBlk);
            stripe.RotationDegrees = new Vector3(28f, 0f, 0f);

            CreateQuad("FannedCard_Blue", vis, new Vector3(-0.22f, 0.746f, 0.21f), new Vector3(-90f, 8f, 0f), new Vector2(0.187f, 0.083f), matCardBlue);
            CreateQuad("FannedCard_Manila1", vis, new Vector3(-0.20f, 0.748f, 0.18f), new Vector3(-90f, -5f, 0f), new Vector2(0.187f, 0.083f), matCardManila);
            CreateQuad("FannedCard_Manila2", vis, new Vector3(-0.24f, 0.750f, 0.15f), new Vector3(-90f, 24f, 0f), new Vector2(0.187f, 0.083f), matCardManila);
            CreateQuad("FannedCard_Manila3", vis, new Vector3(-0.18f, 0.752f, 0.14f), new Vector3(-90f, -19f, 0f), new Vector2(0.187f, 0.083f), matCardManila);

            // 7. Operator Swivel Chair tucked in front of the 029 keypunch
            BuildOperatorChair(vis, new Vector3(0.12f, 0f, 0.64f), p.Charcoal, p.Aluminum);
        }

        // =====================================================================
        // 9. IBM 3505 PUNCHED CARD READER — faithful port from E:\ComputerRoom
        // =====================================================================
        private static void BuildCardReader3505(Node3D vis, DeviceMaterialPalette p)
        {
            // Casters + recessed dark plinth
            CreateBox("Plinth3505", vis, new Vector3(0f, 0.055f, 0f), new Vector3(1.18f, 0.09f, 0.74f), p.Charcoal);
            CreateCylinder("CasterFL", vis, new Vector3(-0.50f, 0.032f, 0.30f), new Vector3(0f, 0f, 90f), new Vector3(0.064f, 0.018f, 0.064f), p.Aluminum);
            CreateCylinder("CasterFR", vis, new Vector3(0.50f, 0.032f, 0.30f), new Vector3(0f, 0f, 90f), new Vector3(0.064f, 0.018f, 0.064f), p.Aluminum);

            // Lower Cabinet (System/370 IBM Crimson-Red 2-door front matching IBM_3505_Punched_Card_Reader.jpg + pebble grey sides)
            var matS370Red = DeviceMaterialPalette.MakeLit(new Color(0.84f, 0.24f, 0.23f), null, 0.18f, 0.50f);
            CreateBox("LowerCabinetCore", vis, new Vector3(0f, 0.415f, 0f), new Vector3(1.24f, 0.65f, 0.78f), p.PebbleGrey);
            CreateBox("DoorLeft", vis, new Vector3(-0.308f, 0.415f, 0.388f), new Vector3(0.602f, 0.64f, 0.024f), matS370Red);
            CreateBox("DoorRight", vis, new Vector3(0.308f, 0.415f, 0.388f), new Vector3(0.602f, 0.64f, 0.024f), matS370Red);
            CreateBox("DoorFingerPull", vis, new Vector3(0.065f, 0.56f, 0.402f), new Vector3(0.022f, 0.09f, 0.010f), p.Charcoal);
            CreateQuad("ModelBadge3505", vis, new Vector3(0.49f, 0.675f, 0.403f), Vector3.Zero, new Vector2(0.14f, 0.028f), p.Badge3505 ?? p.Aluminum);

            // Off-white / cream countertop deck (y = 0.76m)
            CreateBox("CounterTop3505", vis, new Vector3(0f, 0.76f, 0.01f), new Vector3(1.27f, 0.038f, 0.81f), p.OffWhite);

            // Left Half: Horizontal transport hood + dual angled output card stackers
            CreateBox("TransportBridge", vis, new Vector3(-0.31f, 0.99f, -0.11f), new Vector3(0.60f, 0.15f, 0.52f), p.PebbleGrey);
            CreateBox("TransportOverhang", vis, new Vector3(-0.31f, 1.03f, 0.22f), new Vector3(0.60f, 0.09f, 0.18f), p.PebbleGrey);
            CreateBox("StackerBedBase", vis, new Vector3(-0.31f, 0.80f, 0.14f), new Vector3(0.58f, 0.045f, 0.46f), p.Charcoal);

            float[] railX = { -0.58f, -0.39f, -0.22f, -0.04f };
            foreach (float rx in railX)
                CreateBox($"StackerRail_{rx:F2}", vis, new Vector3(rx, 0.845f, 0.15f), new Vector3(0.026f, 0.055f, 0.44f), p.Aluminum);

            CreateBox("OutDeck1", vis, new Vector3(-0.485f, 0.845f, 0.08f), new Vector3(0.14f, 0.042f, 0.22f), p.ManilaCard);
            CreateBox("OutDeck2", vis, new Vector3(-0.130f, 0.845f, 0.10f), new Vector3(0.14f, 0.032f, 0.20f), p.ManilaCard);
            CreateBox("StackerPusher1", vis, new Vector3(-0.305f, 0.855f, 0.22f), new Vector3(0.13f, 0.05f, 0.04f), p.Charcoal);

            // Right Half: Operator Control Console + 3 incandescent bulbs (Ready, Feed, Power)
            CreateBox("ControlTower3505", vis, new Vector3(0.17f, 0.985f, 0.02f), new Vector3(0.34f, 0.41f, 0.70f), p.PebbleGrey);
            CreateBox("ControlTopCap", vis, new Vector3(0.17f, 1.205f, 0.02f), new Vector3(0.345f, 0.035f, 0.705f), p.OffWhite);
            CreateQuad("OperatorPanel3505", vis, new Vector3(0.17f, 1.035f, 0.373f), Vector3.Zero, new Vector2(0.31f, 0.19f), p.Ctrl3505 ?? p.Charcoal);
            CreateBox("ReadyLamp3505", vis, new Vector3(0.055f, 1.098f, 0.376f), new Vector3(0.020f, 0.011f, 0.008f), p.Led);
            CreateBox("FeedLamp3505", vis, new Vector3(0.082f, 1.098f, 0.376f), new Vector3(0.020f, 0.011f, 0.008f), p.Led);
            CreateBox("PowerLamp3505", vis, new Vector3(0.109f, 1.098f, 0.376f), new Vector3(0.020f, 0.011f, 0.008f), p.Led);

            // Far-Right: Iconic Tall Vertical Brushed-Aluminum Card Input Hopper Magazine (y = 1.56m)
            CreateBox("HopperBaseThroat", vis, new Vector3(0.45f, 0.91f, 0.04f), new Vector3(0.20f, 0.26f, 0.66f), p.PebbleGrey);
            CreateBox("HopperTowerBack", vis, new Vector3(0.44f, 1.29f, -0.02f), new Vector3(0.17f, 0.54f, 0.025f), p.Aluminum);
            CreateBox("HopperTowerLeft", vis, new Vector3(0.365f, 1.29f, 0.07f), new Vector3(0.022f, 0.54f, 0.19f), p.Aluminum);
            CreateBox("HopperTowerRight", vis, new Vector3(0.515f, 1.29f, 0.07f), new Vector3(0.022f, 0.54f, 0.19f), p.Aluminum);
            CreateBox("HopperFrontShield", vis, new Vector3(0.44f, 1.31f, 0.155f), new Vector3(0.15f, 0.50f, 0.016f), p.Aluminum);
            CreateBox("HopperRibL", vis, new Vector3(0.405f, 1.31f, 0.166f), new Vector3(0.010f, 0.49f, 0.010f), p.SteelFrame);
            CreateBox("HopperRibR", vis, new Vector3(0.475f, 1.31f, 0.166f), new Vector3(0.010f, 0.49f, 0.010f), p.SteelFrame);
            CreateBox("HopperCardStack", vis, new Vector3(0.44f, 1.18f, 0.07f), new Vector3(0.125f, 0.28f, 0.14f), p.ManilaCard);
            CreateBox("RightCheekCover", vis, new Vector3(0.575f, 0.96f, 0.02f), new Vector3(0.07f, 0.36f, 0.66f), p.PebbleGrey);
        }

        // =====================================================================
        // 10. DEC VT100 VIDEO TERMINAL (from Images/DEC-VT102-a.JPG)
        // =====================================================================
        private static void BuildTerminalVt100(Node3D vis, DeviceMaterialPalette p)
        {
            // Faithful to Images/DEC-VT102-a.JPG:
            // - Warm cream/off-white wide cabinet with smoothly rounded top corners & lower horizontal seam
            // - Recessed warm-taupe rectangular lower base pedestal underneath the cream body
            // - Asymmetric dark charcoal/black CRT hood wrapping ONLY the left ~65% over the rounded top edge
            // - Smooth cream right cheek (~35% width) with ONLY the "digital VT100" badge at lower-right
            // - Detached trapezoid-wedge cream keyboard with thick rounded front lip, single recessed dark
            //   charcoal keyplate, SET-UP + LED strip (ON LINE = PowerLed) + 4 arrow keys on top row,
            //   authentic staggered QWERTY + L-shaped RETURN + Spacebar, and 4x5 PF1-PF4 numeric keypad.

            var matCream    = DeviceMaterialPalette.MakeLit(new Color(0.875f, 0.858f, 0.798f), null, 0.04f, 0.28f);
            var matBaseTan  = DeviceMaterialPalette.MakeLit(new Color(0.665f, 0.618f, 0.525f), null, 0.05f, 0.24f);
            var matHoodDark = DeviceMaterialPalette.MakeLit(new Color(0.145f, 0.142f, 0.138f), null, 0.08f, 0.30f);
            var matKeyPlate = DeviceMaterialPalette.MakeLit(new Color(0.195f, 0.192f, 0.188f), null, 0.06f, 0.22f);
            var matKeyDark  = DeviceMaterialPalette.MakeLit(new Color(0.115f, 0.112f, 0.110f), null, 0.08f, 0.34f);
            var matKeyTop   = DeviceMaterialPalette.MakeLit(new Color(0.175f, 0.172f, 0.168f), null, 0.06f, 0.38f);
            var matSeam     = DeviceMaterialPalette.MakeLit(new Color(0.320f, 0.305f, 0.280f), null, 0.05f, 0.18f);

            // ── Workstation Desk ──────────────────────────────────────────────
            CreateBox("DeskTop",  vis, new Vector3(0f,     0.740f,  0f),    new Vector3(1.25f, 0.048f, 0.76f), p.Desk);
            CreateBox("LegLeft",  vis, new Vector3(-0.56f, 0.360f,  0f),    new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal);
            CreateBox("LegRight", vis, new Vector3( 0.56f, 0.360f,  0f),    new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal);
            CreateBox("Modesty",  vis, new Vector3(0f,     0.500f, -0.28f), new Vector3(1.10f, 0.44f, 0.025f), p.Charcoal);

            float deskY = 0.764f;

            // ── Recessed Lower Base Pedestal (visible under cream shell in photo) ──
            float baseH = 0.044f;
            float monCz = -0.055f;
            CreateBox("Vt100BasePed", vis, new Vector3(0f, deskY + baseH * 0.5f, monCz - 0.008f),
                new Vector3(0.442f, baseH, 0.298f), matBaseTan);

            // ── Main Cream Cabinet (rounded top-front and top-left/right edges) ──
            float cabBottom = deskY + baseH;      // 0.808
            float cabH      = 0.348f;             // top at 1.156
            float cabW      = 0.490f;
            float cabD      = 0.330f;
            float cabCy     = cabBottom + cabH * 0.5f;

            // Rounded outer cream body (4 corners rounded gently in X-Y plane, radius 28mm)
            CreateRoundedExtrusion("MonBody", vis, new Vector3(0f, cabCy, monCz), cabW, cabH, cabD, 0.028f, matCream);

            // Subtle lower horizontal seam line across front face (~15mm above bottom of cream shell)
            float frontZ = monCz + cabD * 0.5f;   // +0.110
            CreateBox("LowerSeam", vis, new Vector3(0f, cabBottom + 0.014f, frontZ + 0.001f),
                new Vector3(cabW - 0.012f, 0.003f, 0.003f), matSeam);

            // Tapered rear CRT neck housing behind the main body
            CreateTaperedBox("MonRearNeck", vis,
                new Vector3(0f, cabCy - 0.008f, monCz - cabD * 0.5f - 0.068f),
                new Vector2(0.430f, 0.296f),
                new Vector2(0.320f, 0.220f),
                0.136f, matCream);

            // ── Asymmetric Dark Charcoal CRT Hood (Left ~65% ONLY, wraps over top) ──
            // Spans X from -0.222 to +0.096 (width = 0.318, center = -0.063)
            float hoodCx = -0.063f;
            float hoodW  = 0.318f;
            float hoodBottom = cabBottom + 0.048f; // 48mm cream chin below the dark bezel
            float hoodTop    = cabBottom + cabH + 0.003f;
            float hoodH      = hoodTop - hoodBottom;
            float hoodCy     = (hoodBottom + hoodTop) * 0.5f;

            // Main dark front surround + top wrap (protrudes slightly proud of the cream shell like the photo)
            CreateRoundedExtrusion("CrtDarkHood", vis,
                new Vector3(hoodCx, hoodCy - 0.004f, frontZ - 0.008f),
                hoodW, hoodH - 0.006f, 0.032f, 0.024f, matHoodDark);
            // Dark cap wrapping over the top surface above the CRT section
            CreateBox("CrtHoodTopWrap", vis,
                new Vector3(hoodCx, hoodTop - 0.006f, monCz + 0.025f),
                new Vector3(hoodW - 0.020f, 0.016f, cabD * 0.82f), matHoodDark);

            // Deeply recessed CRT opening inside the dark hood
            float scrCx = hoodCx;
            float scrCy = hoodCy - 0.012f;
            CreateRoundedExtrusion("CrtInnerRecess", vis,
                new Vector3(scrCx, scrCy, frontZ + 0.006f),
                0.282f, 0.214f, 0.012f, 0.018f, p.MatteBlack);

            // Live CRT Screen Quad (+Z facing for VtTerminalRuntime & 3D Focus)
            CreateQuad("CrtScreen", vis,
                new Vector3(scrCx, scrCy, frontZ + 0.015f),
                Vector3.Zero, new Vector2(0.264f, 0.194f), p.Screen3279);

            // ── Right Cream Cheek: ONLY the "digital VT100" badge at lower-right ──
            CreateBox("BadgeBack", vis, new Vector3(0.168f, cabBottom + 0.086f, frontZ + 0.002f),
                new Vector3(0.082f, 0.020f, 0.005f), matHoodDark);
            CreateQuad("Vt100Badge", vis, new Vector3(0.168f, cabBottom + 0.086f, frontZ + 0.0055f),
                Vector3.Zero, new Vector2(0.080f, 0.018f), p.BadgeVt100);

            // ── Detached VT100 Keyboard (exact trapezoid wedge & key layout from photo) ──
            var kb = new Node3D { Name = "Vt100Kb", Position = new Vector3(0f, deskY, 0.245f) };
            vis.AddChild(kb);

            // Sculpted cream wedge shell (Z from -0.105 rear to +0.115 front, rising from 20mm front lip to 54mm rear)
            var kbProfile = new[]
            {
                new Vector2(-0.105f, 0.000f),
                new Vector2( 0.115f, 0.000f),
                new Vector2( 0.115f, 0.016f),
                new Vector2( 0.104f, 0.024f),
                new Vector2( 0.072f, 0.026f),
                new Vector2(-0.095f, 0.054f),
                new Vector2(-0.105f, 0.050f)
            };
            CreateProfileExtrusionX("KbShell", kb, Vector3.Zero, kbProfile, 0.510f, matCream);

            // Sloped keyplate container aligned to the ~9.5° top deck of the wedge
            var deck = new Node3D
            {
                Name = "KbDeck",
                Position = new Vector3(0f, 0.039f, -0.010f),
                RotationDegrees = new Vector3(9.5f, 0f, 0f)
            };
            kb.AddChild(deck);

            // Recessed dark charcoal keyplate spanning both main block & numpad
            CreateBox("KeyPlate", deck, new Vector3(0f, 0.001f, 0.002f), new Vector3(0.468f, 0.004f, 0.156f), matKeyPlate);

            // Status LED strip above the number row (ON LINE, LOCAL, KBD LOCKED, L1-L4)
            CreateBox("LedBar", deck, new Vector3(-0.068f, 0.004f, -0.062f), new Vector3(0.185f, 0.004f, 0.016f), matKeyDark);
            // ON LINE PowerLed (bound by VtTerminalRuntime!)
            CreateBox("PowerLed", deck, new Vector3(-0.132f, 0.0068f, -0.062f), new Vector3(0.007f, 0.003f, 0.005f), p.Led);
            for (int i = 1; i < 7; i++)
            {
                CreateBox($"StatusLed_{i}", deck,
                    new Vector3(-0.132f + i * 0.021f, 0.0065f, -0.062f),
                    new Vector3(0.006f, 0.0025f, 0.004f), matSeam);
            }

            // Build all sculpted 3D keycaps in two batched meshes (key body + slightly lighter top cap face)
            var keys = new KeycapBatch();
            const float u = 0.0192f;     // standard 19.2mm key pitch
            const float kw = 0.0172f;    // 1u key base width
            const float kd = 0.0172f;    // 1u key base depth
            const float kh = 0.0115f;    // sculpted keycap height
            const float ky = 0.003f;     // deck top Y

            float mainLeft = -0.214f;
            float row0Z = -0.062f;       // Top row: SET-UP + 4 arrows
            float row1Z = -0.039f;       // ESC + 1..0 - = ~ BS BREAK
            float row2Z = -0.019f;       // TAB + QWERTY + [ ] + DELETE
            float row3Z =  0.001f;       // CTRL + CAPS + ASDF + ; ' + RETURN + \
            float row4Z =  0.021f;       // NO SCROLL + SHIFT + ZXCV + SHIFT + LINE FEED
            float row5Z =  0.044f;       // Spacebar

            // Row 0: SET-UP on left, 4 arrow keys on right of main block
            keys.AddKey(new Vector3(mainLeft + 1.0f * u, ky, row0Z), kw * 1.45f, kd * 0.85f, kh);
            for (int a = 0; a < 4; a++)
                keys.AddKey(new Vector3(mainLeft + (10.5f + a) * u, ky, row0Z), kw, kd * 0.90f, kh);

            // Row 1: 16 keys (ESC, 1..0, -, =, ~, BS, BREAK)
            for (int c = 0; c < 16; c++)
                keys.AddKey(new Vector3(mainLeft + (0.6f + c) * u, ky, row1Z), kw, kd, kh);

            // Row 2: TAB (1.5u) + 12 keys (Q..P [ ]) + RETURN upper + DELETE
            keys.AddKey(new Vector3(mainLeft + 0.85f * u, ky, row2Z), kw * 1.50f, kd, kh);
            for (int c = 0; c < 12; c++)
                keys.AddKey(new Vector3(mainLeft + (2.10f + c) * u, ky, row2Z), kw, kd, kh);
            keys.AddKey(new Vector3(mainLeft + 15.15f * u, ky, row2Z), kw * 1.15f, kd, kh); // DELETE

            // Row 3: CTRL + CAPS + 11 keys (A..') + RETURN (wide) + \
            keys.AddKey(new Vector3(mainLeft + 0.25f * u, ky, row3Z), kw * 1.05f, kd, kh);
            keys.AddKey(new Vector3(mainLeft + 1.35f * u, ky, row3Z), kw * 1.15f, kd, kh);
            for (int c = 0; c < 11; c++)
                keys.AddKey(new Vector3(mainLeft + (2.45f + c) * u, ky, row3Z), kw, kd, kh);
            keys.AddKey(new Vector3(mainLeft + 13.95f * u, ky, row3Z), kw * 1.95f, kd, kh); // RETURN
            keys.AddKey(new Vector3(mainLeft + 15.35f * u, ky, row3Z), kw, kd, kh);        // \

            // Row 4: NO SCROLL + SHIFT (1.5u) + 10 keys (Z../) + SHIFT (1.5u) + LINE FEED
            keys.AddKey(new Vector3(mainLeft + 0.05f * u, ky, row4Z), kw * 1.05f, kd, kh);
            keys.AddKey(new Vector3(mainLeft + 1.40f * u, ky, row4Z), kw * 1.65f, kd, kh);
            for (int c = 0; c < 10; c++)
                keys.AddKey(new Vector3(mainLeft + (2.75f + c) * u, ky, row4Z), kw, kd, kh);
            keys.AddKey(new Vector3(mainLeft + 13.45f * u, ky, row4Z), kw * 1.75f, kd, kh);
            keys.AddKey(new Vector3(mainLeft + 14.95f * u, ky, row4Z), kw, kd, kh);

            // Row 5: Spacebar
            keys.AddKey(new Vector3(mainLeft + 7.55f * u, ky, row5Z), u * 8.4f, kd * 1.02f, kh * 0.95f);

            // Numeric Keypad (right side, 4 cols x 5 rows: PF1-PF4, 789-, 456,, 123+tall ENTER, 00 + .)
            float npLeft = 0.145f;
            float[] npZ = { -0.056f, -0.036f, -0.016f, 0.004f, 0.024f };
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 4; c++)
                    keys.AddKey(new Vector3(npLeft + c * u, ky, npZ[r]), kw, kd, kh);
            }
            // Row 3: 1, 2, 3
            for (int c = 0; c < 3; c++)
                keys.AddKey(new Vector3(npLeft + c * u, ky, npZ[3]), kw, kd, kh);
            // Row 4: double-wide 0 + .
            keys.AddKey(new Vector3(npLeft + 0.5f * u, ky, npZ[4]), u * 1.92f, kd, kh);
            keys.AddKey(new Vector3(npLeft + 2.0f * u, ky, npZ[4]), kw, kd, kh);
            // Tall double-height ENTER spanning rows 3 & 4 on col 3
            keys.AddKey(new Vector3(npLeft + 3.0f * u, ky, (npZ[3] + npZ[4]) * 0.5f), kw, u * 1.92f, kh);

            keys.Commit("Vt100Keys", deck, matKeyDark, matKeyTop);

            // Coiled cord exiting right-rear toward monitor
            CreateCylinder("KbCord", kb, new Vector3(0.225f, 0.016f, -0.145f), new Vector3(90f, 18f, 0f),
                new Vector3(0.011f, 0.048f, 0.011f), matKeyDark);

            BuildOperatorChair(vis, new Vector3(0f, 0f, 0.66f), p.Charcoal, p.Aluminum);
        }

        // =====================================================================
        // 11. DEC VT220 VIDEO TERMINAL (from Images/DEC_VT220-a.jpg)
        // =====================================================================
        private static void BuildTerminalVt220(Node3D vis, DeviceMaterialPalette p)
        {
            // Faithful to Images/DEC_VT220-a.jpg:
            // - Compact, low-sitting warm sandy-tan monitor bezel (NOT black!) with smoothly rounded corners
            //   and recessed dark CRT opening directly inside the warm-tan bezel
            // - Lighter warm-cream/beige rear shell tapering smoothly narrower and shorter toward the back
            // - Small "digital VT220" badge at bottom-left of front bezel + tiny green PowerLed bottom-right
            // - Ultra-low-profile sleek LK201 keyboard with exact 4-cluster layout:
            //     Top F-key row (4 groups) + Main QWERTY (cream alpha, taupe modifiers, wide Spacebar)
            //     + Middle 2x3 editing block & inverted-T arrows (taupe) + Right 4x5 numpad (PF1-PF4 + digits)
            // - Thin cord exiting left-rear of keyboard.

            var matBezelTan = DeviceMaterialPalette.MakeLit(new Color(0.735f, 0.655f, 0.515f), null, 0.04f, 0.28f);
            var matRearCream= DeviceMaterialPalette.MakeLit(new Color(0.848f, 0.822f, 0.742f), null, 0.04f, 0.30f);
            var matKbBody   = DeviceMaterialPalette.MakeLit(new Color(0.760f, 0.695f, 0.565f), null, 0.04f, 0.28f);
            var matKbWell   = DeviceMaterialPalette.MakeLit(new Color(0.640f, 0.578f, 0.465f), null, 0.05f, 0.22f);
            var matKeyCream = DeviceMaterialPalette.MakeLit(new Color(0.895f, 0.875f, 0.818f), null, 0.03f, 0.32f);
            var matKeyCreamT= DeviceMaterialPalette.MakeLit(new Color(0.945f, 0.928f, 0.878f), null, 0.03f, 0.36f);
            var matKeyTaupe = DeviceMaterialPalette.MakeLit(new Color(0.555f, 0.515f, 0.445f), null, 0.04f, 0.28f);
            var matKeyTaupeT= DeviceMaterialPalette.MakeLit(new Color(0.625f, 0.585f, 0.510f), null, 0.04f, 0.32f);
            var matCrtDark  = DeviceMaterialPalette.MakeLit(new Color(0.085f, 0.095f, 0.088f), null, 0.10f, 0.40f);

            // ── Workstation Desk ──────────────────────────────────────────────
            CreateBox("DeskTop",  vis, new Vector3(0f,     0.740f,  0f),    new Vector3(1.25f, 0.048f, 0.76f), p.Desk);
            CreateBox("LegLeft",  vis, new Vector3(-0.56f, 0.360f,  0f),    new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal);
            CreateBox("LegRight", vis, new Vector3( 0.56f, 0.360f,  0f),    new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal);
            CreateBox("Modesty",  vis, new Vector3(0f,     0.500f, -0.28f), new Vector3(1.10f, 0.44f, 0.025f), p.Charcoal);

            float deskY = 0.764f;

            // ── Compact low-profile underside foot (monitor sits low on desk in photo) ──
            CreateBox("LowFoot", vis, new Vector3(0f, deskY + 0.009f, -0.058f),
                new Vector3(0.240f, 0.018f, 0.210f), matBezelTan);

            // ── Monitor Assembly (compact, gently tilted back ~6°) ────────────
            var mon = new Node3D
            {
                Name = "Mon220",
                Position = new Vector3(0f, deskY + 0.165f, -0.048f),
                RotationDegrees = new Vector3(-6f, 0f, 0f)
            };
            vis.AddChild(mon);

            // Warm sandy-tan rounded front bezel shell (368 x 296 x 66mm)
            CreateRoundedExtrusion("FrontBezel", mon, new Vector3(0f, 0f, 0.058f), 0.368f, 0.296f, 0.066f, 0.024f, matBezelTan);

            // Lighter cream mid-cabinet seamlessly behind front bezel
            CreateRoundedExtrusion("MidCab", mon, new Vector3(0f, 0.002f, -0.024f), 0.354f, 0.284f, 0.104f, 0.020f, matRearCream);

            // Tapered rear CRT neck housing (distinctive VT220 angled back)
            CreateTaperedBox("RearTaper", mon,
                new Vector3(0f, -0.008f, -0.148f),
                new Vector2(0.342f, 0.270f),
                new Vector2(0.238f, 0.188f),
                0.150f, matRearCream,
                backOffsetXY: new Vector2(0f, -0.014f));

            // Recessed dark CRT cavity & screen inside the warm-tan bezel
            float bzFront = 0.091f;
            CreateRoundedExtrusion("CrtRecess", mon, new Vector3(0f, 0.010f, bzFront - 0.002f),
                0.286f, 0.214f, 0.010f, 0.016f, matCrtDark);
            CreateQuad("CrtScreen", mon, new Vector3(0f, 0.010f, bzFront + 0.005f),
                Vector3.Zero, new Vector2(0.268f, 0.196f), p.Screen3279);

            // Bottom-left "digital VT220" badge + bottom-right green PowerLed (exact from photo)
            CreateQuad("Vt220Badge", mon, new Vector3(-0.104f, -0.118f, bzFront + 0.003f),
                Vector3.Zero, new Vector2(0.072f, 0.015f), p.BadgeVt220);
            CreateBox("PowerLed", mon, new Vector3(0.132f, -0.118f, bzFront + 0.002f),
                new Vector3(0.009f, 0.006f, 0.004f), p.Led);

            // ── Ultra-Low-Profile LK201 Keyboard (exact 4-cluster layout from photo) ──
            var kb = new Node3D { Name = "Lk201", Position = new Vector3(0f, deskY, 0.232f) };
            vis.AddChild(kb);

            // Sleek low-profile wedge shell (532mm wide x 178mm deep, 12mm front to 30mm rear)
            var lkProfile = new[]
            {
                new Vector2(-0.089f, 0.000f),
                new Vector2( 0.089f, 0.000f),
                new Vector2( 0.089f, 0.011f),
                new Vector2( 0.080f, 0.014f),
                new Vector2(-0.082f, 0.030f),
                new Vector2(-0.089f, 0.027f)
            };
            CreateProfileExtrusionX("KbShell", kb, Vector3.Zero, lkProfile, 0.532f, matKbBody);

            // Sloped key deck aligned to ~5.6° wedge angle
            var deck = new Node3D
            {
                Name = "LkDeck",
                Position = new Vector3(0f, 0.022f, 0.000f),
                RotationDegrees = new Vector3(5.6f, 0f, 0f)
            };
            kb.AddChild(deck);

            // Subtle recessed tan-grey keywell backing strips
            CreateBox("WellMain", deck, new Vector3(-0.098f, 0.0005f,  0.010f), new Vector3(0.304f, 0.002f, 0.116f), matKbWell);
            CreateBox("WellFn",   deck, new Vector3(-0.002f, 0.0005f, -0.068f), new Vector3(0.496f, 0.002f, 0.024f), matKbWell);
            CreateBox("WellNav",  deck, new Vector3( 0.096f, 0.0005f,  0.010f), new Vector3(0.064f, 0.002f, 0.116f), matKbWell);
            CreateBox("WellNum",  deck, new Vector3( 0.194f, 0.0005f,  0.010f), new Vector3(0.086f, 0.002f, 0.116f), matKbWell);

            // LED indicator bar above middle cluster (Hold Screen / Lock / Compose / Wait)
            CreateBox("LkLedBar", deck, new Vector3(0.096f, 0.002f, -0.044f), new Vector3(0.056f, 0.003f, 0.008f), p.Charcoal);
            CreateBox("LkLed0",   deck, new Vector3(0.078f, 0.004f, -0.044f), new Vector3(0.005f, 0.002f, 0.004f), p.ButtonGreen);

            var creamKeys = new KeycapBatch();
            var taupeKeys = new KeycapBatch();

            const float u  = 0.0188f;
            const float kw = 0.0168f;
            const float kd = 0.0166f;
            const float kh = 0.0088f;   // sleek low-profile LK201 keycaps
            const float ky = 0.0015f;

            // 1. Top Function Key Row (1 row in 4 distinct groups: F1-F5, F6-F10, F11-F14, Help/Do, F17-F20)
            float fnZ = -0.068f;
            for (int i = 0; i < 5; i++)
                taupeKeys.AddKey(new Vector3(-0.242f + i * u, ky, fnZ), kw, kd * 0.82f, kh * 0.90f);
            for (int i = 0; i < 5; i++)
                taupeKeys.AddKey(new Vector3(-0.136f + i * u, ky, fnZ), kw, kd * 0.82f, kh * 0.90f);
            for (int i = 0; i < 4; i++)
                taupeKeys.AddKey(new Vector3(-0.030f + i * u, ky, fnZ), kw, kd * 0.82f, kh * 0.90f);
            // Help / Do above editing cluster
            taupeKeys.AddKey(new Vector3(0.078f, ky, fnZ), kw * 1.15f, kd * 0.82f, kh * 0.90f);
            taupeKeys.AddKey(new Vector3(0.104f, ky, fnZ), kw * 1.15f, kd * 0.82f, kh * 0.90f);
            // F17-F20 above numpad
            for (int i = 0; i < 4; i++)
                taupeKeys.AddKey(new Vector3(0.162f + i * u, ky, fnZ), kw, kd * 0.82f, kh * 0.90f);

            // 2. Main QWERTY Block (light cream alpha + taupe modifiers)
            float mLeft = -0.242f;
            float r1Z = -0.036f;
            float r2Z = -0.016f;
            float r3Z =  0.004f;
            float r4Z =  0.024f;
            float r5Z =  0.046f;

            // Row 1: ~ 1..0 - = + <X (taupe)
            for (int c = 0; c < 13; c++)
                creamKeys.AddKey(new Vector3(mLeft + c * u, ky, r1Z), kw, kd, kh);
            taupeKeys.AddKey(new Vector3(mLeft + 13.45f * u, ky, r1Z), kw * 1.80f, kd, kh);

            // Row 2: Tab (taupe) + Q..P [ ] (cream) + Return top (taupe)
            taupeKeys.AddKey(new Vector3(mLeft + 0.25f * u, ky, r2Z), kw * 1.48f, kd, kh);
            for (int c = 0; c < 12; c++)
                creamKeys.AddKey(new Vector3(mLeft + (1.50f + c) * u, ky, r2Z), kw, kd, kh);
            taupeKeys.AddKey(new Vector3(mLeft + 13.75f * u, ky, r2Z), kw * 1.35f, kd, kh);

            // Row 3: Ctrl + Lock (taupe) + A..; ' (cream) + Return (taupe)
            taupeKeys.AddKey(new Vector3(mLeft + 0.35f * u, ky, r3Z), kw * 1.65f, kd, kh);
            for (int c = 0; c < 11; c++)
                creamKeys.AddKey(new Vector3(mLeft + (1.75f + c) * u, ky, r3Z), kw, kd, kh);
            taupeKeys.AddKey(new Vector3(mLeft + 13.40f * u, ky, r3Z), kw * 1.90f, kd, kh);

            // Row 4: Shift (taupe) + < Z../ (cream) + Shift (taupe)
            taupeKeys.AddKey(new Vector3(mLeft + 0.55f * u, ky, r4Z), kw * 2.05f, kd, kh);
            for (int c = 0; c < 11; c++)
                creamKeys.AddKey(new Vector3(mLeft + (2.10f + c) * u, ky, r4Z), kw, kd, kh);
            taupeKeys.AddKey(new Vector3(mLeft + 13.60f * u, ky, r4Z), kw * 1.75f, kd, kh);

            // Row 5: Compose (taupe) + wide Spacebar (cream)
            taupeKeys.AddKey(new Vector3(mLeft + 1.50f * u, ky, r5Z), kw * 1.45f, kd, kh);
            creamKeys.AddKey(new Vector3(mLeft + 7.20f * u, ky, r5Z), u * 8.2f, kd * 1.02f, kh * 0.95f);

            // 3. Middle Navigation Cluster (2x3 editing block + inverted-T arrow keys in taupe)
            float navLeft = 0.076f;
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 3; c++)
                    taupeKeys.AddKey(new Vector3(navLeft + c * u, ky, r1Z + r * 0.020f), kw, kd, kh);
            }
            // Iconic LK201 inverted-T arrow keys
            taupeKeys.AddKey(new Vector3(navLeft + 1.0f * u, ky, r4Z), kw, kd, kh); // Up
            taupeKeys.AddKey(new Vector3(navLeft + 0.0f * u, ky, r5Z), kw, kd, kh); // Left
            taupeKeys.AddKey(new Vector3(navLeft + 1.0f * u, ky, r5Z), kw, kd, kh); // Down
            taupeKeys.AddKey(new Vector3(navLeft + 2.0f * u, ky, r5Z), kw, kd, kh); // Right

            // 4. Right Numeric Keypad (PF1-PF4 taupe, digits cream, -, , Enter taupe)
            float npLeft = 0.162f;
            for (int c = 0; c < 4; c++)
                taupeKeys.AddKey(new Vector3(npLeft + c * u, ky, r1Z), kw, kd, kh); // PF1-PF4
            for (int c = 0; c < 3; c++)
                creamKeys.AddKey(new Vector3(npLeft + c * u, ky, r2Z), kw, kd, kh); // 7 8 9
            taupeKeys.AddKey(new Vector3(npLeft + 3 * u, ky, r2Z), kw, kd, kh);     // -
            for (int c = 0; c < 3; c++)
                creamKeys.AddKey(new Vector3(npLeft + c * u, ky, r3Z), kw, kd, kh); // 4 5 6
            taupeKeys.AddKey(new Vector3(npLeft + 3 * u, ky, r3Z), kw, kd, kh);     // ,
            for (int c = 0; c < 3; c++)
                creamKeys.AddKey(new Vector3(npLeft + c * u, ky, r4Z), kw, kd, kh); // 1 2 3
            // Row 5: double-wide 0 + .
            creamKeys.AddKey(new Vector3(npLeft + 0.5f * u, ky, r5Z), u * 1.92f, kd, kh);
            creamKeys.AddKey(new Vector3(npLeft + 2.0f * u, ky, r5Z), kw, kd, kh);
            // Tall Enter spanning rows 4-5
            taupeKeys.AddKey(new Vector3(npLeft + 3.0f * u, ky, (r4Z + r5Z) * 0.5f), kw, u * 1.92f, kh);

            creamKeys.Commit("Lk201CreamKeys", deck, matKeyCream, matKeyCreamT);
            taupeKeys.Commit("Lk201TaupeKeys", deck, matKeyTaupe, matKeyTaupeT);

            // Thin light-tan cord exiting left-rear (visible in DEC_VT220-a.jpg)
            CreateCylinder("KbCord", kb, new Vector3(-0.245f, 0.010f, -0.118f), new Vector3(90f, -24f, 0f),
                new Vector3(0.008f, 0.042f, 0.008f), matRearCream);

            BuildOperatorChair(vis, new Vector3(0f, 0f, 0.66f), p.Charcoal, p.Aluminum);
        }

        // =====================================================================
        // 11b. DATA GENERAL DASHER D2 (MODEL 6053) DISPLAY TERMINAL
        //      (from Images/dasher-d2-1.jpg, dasher-d2-2.jpg, dasher-d2-3.jpg)
        // =====================================================================
        private static void BuildTerminalDasherD2(Node3D vis, DeviceMaterialPalette p)
        {
            var matCream     = DeviceMaterialPalette.MakeLit(new Color(0.875f, 0.855f, 0.785f), null, 0.04f, 0.28f);
            var matCreamShade= DeviceMaterialPalette.MakeLit(new Color(0.795f, 0.775f, 0.705f), null, 0.04f, 0.26f);
            var matSeamDark  = DeviceMaterialPalette.MakeLit(new Color(0.240f, 0.235f, 0.220f), null, 0.02f, 0.15f);
            var matNavy      = DeviceMaterialPalette.MakeLit(new Color(0.115f, 0.215f, 0.395f), null, 0.06f, 0.32f);
            var matNavyDeep  = DeviceMaterialPalette.MakeLit(new Color(0.075f, 0.145f, 0.280f), null, 0.06f, 0.28f);
            var matCrtDark   = DeviceMaterialPalette.MakeLit(new Color(0.085f, 0.105f, 0.095f), null, 0.10f, 0.42f);
            var matKnobBlack = DeviceMaterialPalette.MakeLit(new Color(0.105f, 0.108f, 0.115f), null, 0.08f, 0.34f);
            var matBadgeWht  = DeviceMaterialPalette.MakeLit(new Color(0.920f, 0.925f, 0.935f), null, 0.05f, 0.35f);
            var matKeyBlue   = DeviceMaterialPalette.MakeLit(new Color(0.115f, 0.435f, 0.675f), null, 0.05f, 0.34f);
            var matKeyBlueT  = DeviceMaterialPalette.MakeLit(new Color(0.175f, 0.520f, 0.755f), null, 0.05f, 0.38f);
            var matKeyCyan   = DeviceMaterialPalette.MakeLit(new Color(0.125f, 0.710f, 0.795f), null, 0.05f, 0.36f);
            var matKeyCyanT  = DeviceMaterialPalette.MakeLit(new Color(0.215f, 0.805f, 0.875f), null, 0.05f, 0.40f);

            // ── Workstation Desk ──────────────────────────────────────────────
            CreateBox("DeskTop",  vis, new Vector3(0f,     0.740f,  0f),    new Vector3(1.25f, 0.048f, 0.76f), p.Desk);
            CreateBox("LegLeft",  vis, new Vector3(-0.56f, 0.360f,  0f),    new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal);
            CreateBox("LegRight", vis, new Vector3( 0.56f, 0.360f,  0f),    new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal);
            CreateBox("Modesty",  vis, new Vector3(0f,     0.500f, -0.28f), new Vector3(1.10f, 0.44f, 0.025f), p.Charcoal);

            float deskY = 0.764f;

            // ── Wide Swivel-Tilt Pedestal Base + Sculpted Side Yoke Arms (dasher-d2-1.jpg) ──
            CreateRoundedExtrusion("BasePlate", vis, new Vector3(0f, deskY + 0.010f, -0.080f),
                0.430f, 0.020f, 0.260f, 0.006f, matCream);
            CreateBox("SwivelCollar", vis, new Vector3(0f, deskY + 0.032f, -0.085f),
                new Vector3(0.320f, 0.028f, 0.140f), matCreamShade);

            // Twin angled yoke cradle arms rising to the left & right tilt-lock knobs
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                var arm = new Node3D
                {
                    Name = $"YokeArm{tag}",
                    Position = new Vector3(side * 0.252f, deskY + 0.125f, -0.070f),
                    RotationDegrees = new Vector3(8f, 0f, -side * 7f)
                };
                vis.AddChild(arm);
                CreateBox($"YokeStrut{tag}", arm, Vector3.Zero, new Vector3(0.024f, 0.195f, 0.095f), matCream);
                CreateBox($"YokeFoot{tag}",  vis, new Vector3(side * 0.212f, deskY + 0.034f, -0.072f),
                    new Vector3(0.090f, 0.026f, 0.105f), matCream);

                // Iconic large circular black tilt-lock knob on outer side of yoke arm
                CreateCylinder($"TiltCollar{tag}", vis,
                    new Vector3(side * 0.268f, deskY + 0.212f, -0.056f),
                    new Vector3(0f, 0f, 90f),
                    new Vector3(0.078f, 0.016f, 0.078f), matCreamShade);
                CreateCylinder($"TiltKnob{tag}", vis,
                    new Vector3(side * 0.285f, deskY + 0.212f, -0.056f),
                    new Vector3(0f, 0f, 90f),
                    new Vector3(0.068f, 0.024f, 0.068f), matKnobBlack);
                CreateCylinder($"TiltKnobCap{tag}", vis,
                    new Vector3(side * 0.298f, deskY + 0.212f, -0.056f),
                    new Vector3(0f, 0f, 90f),
                    new Vector3(0.046f, 0.004f, 0.046f), p.Charcoal);
            }

            // ── Sculpted Two-Piece Cream Monitor Housing (gently tilted back ~5°) ──
            var mon = new Node3D
            {
                Name = "MonDasherD2",
                Position = new Vector3(0f, deskY + 0.215f, -0.058f),
                RotationDegrees = new Vector3(-5f, 0f, 0f)
            };
            vis.AddChild(mon);

            // Outer rounded warm-cream cabinet (480 x 334 x 165mm) with signature midline seam
            CreateRoundedExtrusion("ShellFront", mon, new Vector3(0f, 0f, 0.036f),
                0.480f, 0.334f, 0.128f, 0.026f, matCream);
            CreateBox("MidSeamGroove", mon, new Vector3(0f, -0.004f, 0.036f),
                new Vector3(0.483f, 0.005f, 0.126f), matSeamDark);

            // Tapered rear CRT neck housing
            CreateTaperedBox("RearHousing", mon,
                new Vector3(0f, -0.004f, -0.105f),
                new Vector2(0.456f, 0.312f),
                new Vector2(0.320f, 0.218f),
                0.175f, matCream,
                backOffsetXY: new Vector2(0f, -0.012f));

            // Rear cooling vent louvers
            for (int i = 0; i < 6; i++)
                CreateBox($"Vent{i}", mon, new Vector3(-0.08f + i * 0.032f, 0.055f, -0.194f),
                    new Vector3(0.016f, 0.055f, 0.006f), matSeamDark);

            // ── Iconic Deep Navy-Blue Asymmetric Front Faceplate (dasher-d2-2.jpg) ──
            float bzFront = 0.100f;
            CreateRoundedExtrusion("NavyBezel", mon, new Vector3(0f, 0f, bzFront - 0.004f),
                0.448f, 0.302f, 0.014f, 0.020f, matNavy);
            CreateRoundedExtrusion("NavyRimInner", mon, new Vector3(0f, 0f, bzFront + 0.001f),
                0.434f, 0.288f, 0.006f, 0.018f, matNavyDeep);

            // Asymmetric left-offset recessed CRT opening (left ~62% of navy faceplate)
            float crtX = -0.068f;
            float crtY =  0.004f;
            CreateRoundedExtrusion("CrtRecess", mon, new Vector3(crtX, crtY, bzFront + 0.003f),
                0.282f, 0.220f, 0.010f, 0.022f, matCrtDark);
            CreateQuad("CrtScreen", mon, new Vector3(crtX, crtY, bzFront + 0.010f),
                Vector3.Zero, new Vector2(0.262f, 0.198f), p.Screen3279);

            // Right side of navy faceplate: upper-right cream/silver DATA GENERAL badge + lower-right ON-BRIGHT knob
            CreateBox("DgBadgePlate", mon, new Vector3(0.146f, 0.106f, bzFront + 0.006f),
                new Vector3(0.068f, 0.016f, 0.004f), matBadgeWht);
            CreateBox("DgBadgeAccent", mon, new Vector3(0.128f, 0.106f, bzFront + 0.0085f),
                new Vector3(0.022f, 0.009f, 0.002f), matNavy);

            // ON-BRIGHT rotary knob + PowerLed (exact position from dasher-d2-2.jpg)
            CreateCylinder("OnBrightKnob", mon,
                new Vector3(0.114f, -0.098f, bzFront + 0.013f),
                new Vector3(90f, 0f, 0f),
                new Vector3(0.022f, 0.018f, 0.022f), matKnobBlack);
            CreateCylinder("OnBrightCap", mon,
                new Vector3(0.114f, -0.098f, bzFront + 0.023f),
                new Vector3(90f, 0f, 0f),
                new Vector3(0.013f, 0.003f, 0.013f), p.Aluminum);
            CreateBox("PowerLed", mon, new Vector3(0.144f, -0.098f, bzFront + 0.006f),
                new Vector3(0.008f, 0.006f, 0.004f), p.Led);

            // ── Iconic Data General Dasher Detached Keyboard (Navy Deck + Cyan/Blue Keys) ──
            var kb = new Node3D { Name = "DasherKb", Position = new Vector3(0f, deskY, 0.228f) };
            vis.AddChild(kb);

            var kbProfile = new[]
            {
                new Vector2(-0.104f, 0.000f),
                new Vector2( 0.104f, 0.000f),
                new Vector2( 0.104f, 0.016f),
                new Vector2( 0.095f, 0.020f),
                new Vector2(-0.096f, 0.048f),
                new Vector2(-0.104f, 0.044f)
            };
            CreateProfileExtrusionX("KbShell", kb, Vector3.Zero, kbProfile, 0.548f, matCream);

            // Sloped deep navy-blue top faceplate deck (~8.2° tilt)
            var deck = new Node3D
            {
                Name = "DasherDeck",
                Position = new Vector3(0f, 0.034f, 0.000f),
                RotationDegrees = new Vector3(8.2f, 0f, 0f)
            };
            kb.AddChild(deck);

            CreateBox("NavyKeyDeck", deck, new Vector3(0f, 0.0005f, 0.000f),
                new Vector3(0.520f, 0.003f, 0.184f), matNavy);

            // White "DATA GENERAL DASHER" nameplate at upper-right of keyboard deck
            CreateBox("KbBadge", deck, new Vector3(0.142f, 0.0025f, -0.072f),
                new Vector3(0.132f, 0.002f, 0.013f), matBadgeWht);
            CreateBox("KbBadgeInk", deck, new Vector3(0.142f, 0.0037f, -0.072f),
                new Vector3(0.118f, 0.001f, 0.005f), matNavy);

            var blueKeys = new KeycapBatch();
            var cyanKeys = new KeycapBatch();

            const float u  = 0.0190f;
            const float kw = 0.0166f;
            const float kd = 0.0164f;
            const float kh = 0.0108f; // tall sculpted spherical Dasher keycaps!
            const float ky = 0.0022f;

            float fnZ = -0.046f;
            float r1Z = -0.018f;
            float r2Z =  0.002f;
            float r3Z =  0.022f;
            float r4Z =  0.042f;
            float r5Z =  0.062f;

            // 1. Top row of 10 bright-cyan Function keys (F1..F10) above main block
            float fnLeft = -0.142f;
            for (int c = 0; c < 10; c++)
                cyanKeys.AddKey(new Vector3(fnLeft + c * u, ky, fnZ), kw, kd * 0.90f, kh * 0.95f);

            // 2. Main QWERTY block (medium-blue alphas flanked by bright-cyan modifiers)
            float mLeft = -0.228f;
            // Row 1: ESC (cyan) + 1..0 - ^ \ (blue) + BREAK/DEL (cyan)
            cyanKeys.AddKey(new Vector3(mLeft + 0.0f * u, ky, r1Z), kw, kd, kh);
            for (int c = 1; c <= 12; c++)
                blueKeys.AddKey(new Vector3(mLeft + c * u, ky, r1Z), kw, kd, kh);
            cyanKeys.AddKey(new Vector3(mLeft + 13.0f * u, ky, r1Z), kw, kd, kh);
            cyanKeys.AddKey(new Vector3(mLeft + 14.0f * u, ky, r1Z), kw, kd, kh);

            // Row 2: TAB (cyan) + Q..P @ [ (blue) + CR / NEW LINE (cyan)
            cyanKeys.AddKey(new Vector3(mLeft + 0.25f * u, ky, r2Z), kw * 1.45f, kd, kh);
            for (int c = 0; c < 12; c++)
                blueKeys.AddKey(new Vector3(mLeft + (1.50f + c) * u, ky, r2Z), kw, kd, kh);
            cyanKeys.AddKey(new Vector3(mLeft + 13.75f * u, ky, r2Z), kw * 1.45f, kd, kh);

            // Row 3: CTRL + LOCK (cyan) + A..L ; : (blue) + NEW LINE (cyan)
            cyanKeys.AddKey(new Vector3(mLeft + 0.0f * u, ky, r3Z), kw, kd, kh);
            cyanKeys.AddKey(new Vector3(mLeft + 1.0f * u, ky, r3Z), kw, kd, kh);
            for (int c = 0; c < 11; c++)
                blueKeys.AddKey(new Vector3(mLeft + (2.0f + c) * u, ky, r3Z), kw, kd, kh);
            cyanKeys.AddKey(new Vector3(mLeft + 13.55f * u, ky, r3Z), kw * 1.85f, kd, kh);

            // Row 4: SHIFT (cyan) + Z../ (blue) + SHIFT (cyan)
            cyanKeys.AddKey(new Vector3(mLeft + 0.55f * u, ky, r4Z), kw * 2.00f, kd, kh);
            for (int c = 0; c < 10; c++)
                blueKeys.AddKey(new Vector3(mLeft + (2.10f + c) * u, ky, r4Z), kw, kd, kh);
            cyanKeys.AddKey(new Vector3(mLeft + 12.65f * u, ky, r4Z), kw * 1.95f, kd, kh);

            // Row 5: Wide medium-blue Dasher Spacebar
            blueKeys.AddKey(new Vector3(mLeft + 7.20f * u, ky, r5Z), u * 9.0f, kd * 1.05f, kh * 0.95f);

            // 3. Middle 3x4 bright-cyan Cursor / Editing Cluster (exact from dasher-d2-2.jpg)
            float navLeft = 0.072f;
            float[] navRows = { r1Z, r2Z, r3Z, r4Z };
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 3; c++)
                    cyanKeys.AddKey(new Vector3(navLeft + c * u, ky, navRows[r]), kw, kd, kh);

            // 4. Right Numeric Keypad: 3 bright-cyan top keys + 4x4 medium-blue keypad
            float npLeft = 0.148f;
            for (int c = 0; c < 3; c++)
                cyanKeys.AddKey(new Vector3(npLeft + c * u, ky, fnZ), kw, kd * 0.90f, kh * 0.95f);
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 4; c++)
                    blueKeys.AddKey(new Vector3(npLeft + c * u, ky, navRows[r]), kw, kd, kh);

            blueKeys.Commit("DasherBlueKeys", deck, matKeyBlue, matKeyBlueT);
            cyanKeys.Commit("DasherCyanKeys", deck, matKeyCyan, matKeyCyanT);

            // Black keyboard cord curving back under the pedestal
            CreateCylinder("KbCord", kb, new Vector3(0.085f, 0.012f, -0.135f), new Vector3(90f, 18f, 0f),
                new Vector3(0.009f, 0.075f, 0.009f), matKnobBlack);

            BuildOperatorChair(vis, new Vector3(0f, 0f, 0.66f), p.Charcoal, p.Aluminum);
        }

        // =====================================================================
        // 12. DECWRITER III (LA120) PRINTING TERMINAL
        //     (from Images/DECWRITER-III-a.jpg + Images/DECWRITE-III-keyboard.webp)
        // =====================================================================
        private static void BuildDecwriterIII(Node3D vis, DeviceMaterialPalette p)
        {
            // Faithful to DECWRITER-III-a.jpg & DECWRITE-III-keyboard.webp:
            // - Slim dark charcoal-black sheet-metal stand (left/right side panels, recessed back panel,
            //   forward-projecting black ski feet on floor)
            // - Single cantilevered warm cream-white upper console wedge overhanging the stand on all sides,
            //   with an ~18° sloped front keyboard deck
            // - Raised rear platen housing with two compact white/silver pin-feed tractors flanking the paper,
            //   clear acrylic viewing window across the print bay, animated HardcopyPrintHead inside,
            //   and a chunky black fluted platen knob on the LEFT side (NO tall vertical bail arms!)
            // - Continuous fanfold paper draping smoothly down the front with gentle accordion folds
            //   to a folded fanfold paper stack resting on the floor between the legs
            // - Wide recessed dark-charcoal keyboard bezel with left quick-reference legend card,
            //   SET-UP + red LED strip + 4 printer keys, staggered QWERTY + L-shaped RETURN + Spacebar,
            //   "digital DECWRITER III" badge above the right 4x5 numeric keypad.

            var matCream    = DeviceMaterialPalette.MakeLit(new Color(0.892f, 0.875f, 0.822f), null, 0.04f, 0.28f);
            var matStandBlk = DeviceMaterialPalette.MakeLit(new Color(0.095f, 0.095f, 0.098f), null, 0.22f, 0.30f);
            var matBezel    = DeviceMaterialPalette.MakeLit(new Color(0.165f, 0.165f, 0.168f), null, 0.06f, 0.22f);
            var matKeyBody  = DeviceMaterialPalette.MakeLit(new Color(0.105f, 0.105f, 0.108f), null, 0.08f, 0.36f);
            var matKeyTop   = DeviceMaterialPalette.MakeLit(new Color(0.165f, 0.165f, 0.168f), null, 0.06f, 0.42f);
            var matTractor  = DeviceMaterialPalette.MakeLit(new Color(0.935f, 0.928f, 0.905f), null, 0.05f, 0.32f);
            var matPaperEdge= DeviceMaterialPalette.MakeLit(new Color(0.920f, 0.910f, 0.875f), null, 0.02f, 0.10f);

            // ── Dark Sheet-Metal Stand (slim side panels, recessed back, forward ski feet) ──
            float standH = 0.675f;
            float sideX  = 0.345f;
            CreateBox("StandSideL", vis, new Vector3(-sideX, standH * 0.5f + 0.012f, -0.025f), new Vector3(0.032f, standH, 0.450f), matStandBlk);
            CreateBox("StandSideR", vis, new Vector3( sideX, standH * 0.5f + 0.012f, -0.025f), new Vector3(0.032f, standH, 0.450f), matStandBlk);
            CreateBox("StandBack",  vis, new Vector3(0f,     standH * 0.54f,         -0.175f), new Vector3(0.675f, standH * 0.72f, 0.024f), matStandBlk);
            // Forward-projecting ski feet along floor
            CreateBox("SkiFootL",   vis, new Vector3(-sideX, 0.014f, 0.035f), new Vector3(0.038f, 0.028f, 0.580f), matStandBlk);
            CreateBox("SkiFootR",   vis, new Vector3( sideX, 0.014f, 0.035f), new Vector3(0.038f, 0.028f, 0.580f), matStandBlk);

            // ── Cantilevered Cream-White Upper Console Wedge (Profile Extrusion along X) ──
            // Base sits at y = 0.687; overhangs stand front, left, and right cleanly
            float baseY = 0.687f;
            var consoleProfile = new[]
            {
                new Vector2(-0.275f, 0.000f),   // rear bottom
                new Vector2( 0.275f, 0.000f),   // front bottom
                new Vector2( 0.282f, 0.032f),   // front lower vertical lip
                new Vector2( 0.270f, 0.046f),   // front bevel corner
                new Vector2( 0.020f, 0.128f),   // top of 18° sloped keyboard deck
                new Vector2(-0.268f, 0.128f),   // flat rear top deck
                new Vector2(-0.278f, 0.116f)    // rear top bevel
            };
            CreateProfileExtrusionX("ConsoleWedge", vis, new Vector3(0f, baseY, 0f), consoleProfile, 0.880f, matCream);

            // ── Raised Rear Platen Bridge, Tractor Guides & Left Platen Knob ──
            float deckTopY = baseY + 0.128f;    // 0.815
            float platZ    = -0.125f;

            // Left & right raised cream cheek housings flanking the print carriage
            var cheekProfile = new[]
            {
                new Vector2(-0.110f, 0.000f),
                new Vector2( 0.095f, 0.000f),
                new Vector2( 0.072f, 0.072f),
                new Vector2(-0.095f, 0.072f),
                new Vector2(-0.110f, 0.056f)
            };
            CreateProfileExtrusionX("PlatenCheekL", vis, new Vector3(-0.335f, deckTopY, platZ), cheekProfile, 0.130f, matCream);
            CreateProfileExtrusionX("PlatenCheekR", vis, new Vector3( 0.335f, deckTopY, platZ), cheekProfile, 0.130f, matCream);
            // Rear hood bridge connecting cheeks behind the platen
            CreateBox("PlatenRearBridge", vis, new Vector3(0f, deckTopY + 0.034f, platZ - 0.088f),
                new Vector3(0.550f, 0.068f, 0.036f), matCream);

            // Dark interior carriage well + platen roller + steel guide rail + animated print head
            CreateBox("PrintWellFloor", vis, new Vector3(0f, deckTopY + 0.004f, platZ + 0.010f),
                new Vector3(0.540f, 0.008f, 0.165f), p.MatteBlack);
            CreateCylinder("PlatenRoller", vis, new Vector3(0f, deckTopY + 0.044f, platZ - 0.015f),
                new Vector3(0f, 0f, 90f), new Vector3(0.052f, 0.265f, 0.052f), p.Charcoal);
            CreateCylinder("CarriageRod", vis, new Vector3(0f, deckTopY + 0.034f, platZ + 0.036f),
                new Vector3(0f, 0f, 90f), new Vector3(0.010f, 0.265f, 0.010f), p.Aluminum);

            var printHead = new Node3D { Name = "HardcopyPrintHead", Position = new Vector3(0f, deckTopY + 0.036f, platZ + 0.022f) };
            vis.AddChild(printHead);
            CreateBox("HeadBody", printHead, Vector3.Zero, new Vector3(0.042f, 0.034f, 0.044f), p.Charcoal);
            CreateBox("HeadCap",  printHead, new Vector3(0f, 0.019f, 0f), new Vector3(0.034f, 0.008f, 0.036f), p.Aluminum);

            // Two compact white pin-feed tractor guides flanking the 132-col paper (exact from DECWRITER-III-a.jpg)
            foreach (int side in new[] { -1, 1 })
            {
                float tx = side * 0.212f;
                CreateBox($"TractorBase_{side}", vis, new Vector3(tx, deckTopY + 0.044f, platZ + 0.012f),
                    new Vector3(0.038f, 0.068f, 0.056f), matTractor);
                CreateBox($"TractorSlot_{side}", vis, new Vector3(tx, deckTopY + 0.048f, platZ + 0.041f),
                    new Vector3(0.010f, 0.046f, 0.005f), p.MatteBlack);
                CreateBox($"TractorClip_{side}", vis, new Vector3(tx, deckTopY + 0.078f, platZ + 0.008f),
                    new Vector3(0.034f, 0.012f, 0.044f), p.Aluminum);
            }

            // Clear acrylic viewing window along the front of the platen recess (visible in keyboard photo)
            var acrylicWin = CreateBox("PlatenAcrylic", vis, new Vector3(0f, deckTopY + 0.054f, platZ + 0.074f),
                new Vector3(0.535f, 0.006f, 0.054f), p.ClearAcrylic);
            acrylicWin.RotationDegrees = new Vector3(24f, 0f, 0f);

            // Prominent chunky black fluted platen knob on LEFT side (exact from DECWRITER-III-a.jpg)
            float knobX = -0.432f;
            float knobY = deckTopY + 0.042f;
            float knobZ = platZ - 0.010f;
            CreateCylinder("KnobAxle", vis, new Vector3(knobX + 0.024f, knobY, knobZ),
                new Vector3(0f, 0f, 90f), new Vector3(0.022f, 0.022f, 0.022f), p.Aluminum);
            CreateCylinder("KnobDrum", vis, new Vector3(knobX, knobY, knobZ),
                new Vector3(0f, 0f, 90f), new Vector3(0.066f, 0.024f, 0.066f), matStandBlk);
            for (int r = 0; r < 8; r++)
            {
                float ang = Mathf.DegToRad(r * 45f);
                CreateBox($"KnobFlute_{r}", vis,
                    new Vector3(knobX - 0.002f, knobY + Mathf.Sin(ang) * 0.030f, knobZ + Mathf.Cos(ang) * 0.030f),
                    new Vector3(0.042f, 0.007f, 0.007f), p.Charcoal);
            }

            // ── Continuous Fanfold Paper Cascade (matching DECWRITER-III-a.jpg!) ──
            // Paper curving over the platen between the two tractor guides
            CreateCylinder("PaperPlatenWrap", vis, new Vector3(0f, deckTopY + 0.050f, platZ - 0.012f),
                new Vector3(0f, 0f, 90f), new Vector3(0.058f, 0.194f, 0.058f), p.FanfoldPaper);

            // Accordion-folded continuous paper hanging cleanly down front of stand to floor stack
            var pSeg1 = CreateQuad("PaperCascade1", vis, new Vector3(0f, 0.560f, 0.200f),
                new Vector3(6f, 0f, 0f), new Vector2(0.388f, 0.240f), p.FanfoldPaper);
            var pSeg2 = CreateQuad("PaperCascade2", vis, new Vector3(0f, 0.340f, 0.204f),
                new Vector3(-5f, 0f, 0f), new Vector2(0.388f, 0.235f), p.FanfoldPaper);
            var pSeg3 = CreateQuad("PaperCascade3", vis, new Vector3(0f, 0.135f, 0.215f),
                new Vector3(-28f, 0f, 0f), new Vector2(0.388f, 0.215f), p.FanfoldPaper);
            // Neat folded fanfold stack resting on floor between the black legs
            CreateBox("PaperFloorStack", vis, new Vector3(0f, 0.024f, 0.125f),
                new Vector3(0.392f, 0.048f, 0.320f), matPaperEdge);
            CreateQuad("PaperFloorTop", vis, new Vector3(0f, 0.049f, 0.125f),
                new Vector3(-90f, 0f, 0f), new Vector2(0.388f, 0.316f), p.FanfoldPaper);

            // ── Recessed Sloped Keyboard Panel (exact from DECWRITE-III-keyboard.webp) ──
            var kbd = new Node3D
            {
                Name = "DwKbd",
                Position = new Vector3(0f, baseY + 0.088f, 0.146f),
                RotationDegrees = new Vector3(18.2f, 0f, 0f)
            };
            vis.AddChild(kbd);

            // Single wide dark charcoal bezel recessed into the cream sloped deck
            CreateBox("KbdBezel", kbd, new Vector3(0f, 0.001f, 0f), new Vector3(0.776f, 0.006f, 0.188f), matBezel);

            // Left: Quick-Reference Setup Legend Card (exact position from DECWRITE-III-keyboard.webp)
            CreateQuad("LegendCard", kbd, new Vector3(-0.312f, 0.0052f, 0.002f),
                new Vector3(-90f, 0f, 0f), new Vector2(0.098f, 0.148f), p.DecwriterLegendCard);

            // Top-right above numpad: crisp "digital DECWRITER III" badge
            CreateQuad("DwBadge", kbd, new Vector3(0.285f, 0.0052f, -0.078f),
                new Vector3(-90f, 0f, 0f), new Vector2(0.118f, 0.020f), p.BadgeDecwriter);

            // Status LED strip above main number row (red indicators)
            CreateBox("LedStrip", kbd, new Vector3(-0.072f, 0.0045f, -0.066f), new Vector3(0.165f, 0.003f, 0.018f), matKeyBody);
            CreateBox("LedA",     kbd, new Vector3(-0.125f, 0.0068f, -0.066f), new Vector3(0.022f, 0.0025f, 0.005f), p.ButtonRed);
            CreateBox("LedB",     kbd, new Vector3(-0.090f, 0.0068f, -0.066f), new Vector3(0.007f, 0.0025f, 0.005f), p.ButtonRed);

            // Sculpted 3D DECwriter III keycaps (batched for crisp silhouettes & fast rendering)
            var keys = new KeycapBatch();
            const float u  = 0.0195f;
            const float kw = 0.0174f;
            const float kd = 0.0172f;
            const float kh = 0.0110f;
            const float ky = 0.004f;

            float mLeft = -0.215f;
            float r0Z = -0.066f;   // SET-UP + 4 printer control keys
            float r1Z = -0.044f;   // ESC + 1..0 - = ~ BS BREAK
            float r2Z = -0.023f;   // TAB + QWERTY + [ ] + DELETE
            float r3Z = -0.002f;   // CTRL + CAPS + ASDF + ; ' + RETURN + \
            float r4Z =  0.019f;   // SHIFT + ZXCV + SHIFT + LF
            float r5Z =  0.042f;   // Spacebar

            // Top function/setup row
            keys.AddKey(new Vector3(mLeft + 0.8f * u, ky, r0Z), kw * 1.45f, kd * 0.90f, kh); // SET-UP
            for (int c = 0; c < 4; c++)
                keys.AddKey(new Vector3(mLeft + (11.2f + c) * u, ky, r0Z), kw, kd * 0.90f, kh); // LOCAL / HERE IS / PAPER / FORM

            // Row 1: 16 keys (ESC, 1..0, -, =, ~, BS, BREAK)
            for (int c = 0; c < 16; c++)
                keys.AddKey(new Vector3(mLeft + (0.6f + c) * u, ky, r1Z), kw, kd, kh);

            // Row 2: TAB + 12 alpha/punct + DELETE
            keys.AddKey(new Vector3(mLeft + 0.85f * u, ky, r2Z), kw * 1.50f, kd, kh);
            for (int c = 0; c < 12; c++)
                keys.AddKey(new Vector3(mLeft + (2.10f + c) * u, ky, r2Z), kw, kd, kh);
            keys.AddKey(new Vector3(mLeft + 15.10f * u, ky, r2Z), kw * 1.18f, kd, kh);

            // Row 3: CTRL + CAPS + 11 alpha/punct + RETURN + \
            keys.AddKey(new Vector3(mLeft + 0.25f * u, ky, r3Z), kw * 1.05f, kd, kh);
            keys.AddKey(new Vector3(mLeft + 1.35f * u, ky, r3Z), kw * 1.15f, kd, kh);
            for (int c = 0; c < 11; c++)
                keys.AddKey(new Vector3(mLeft + (2.45f + c) * u, ky, r3Z), kw, kd, kh);
            keys.AddKey(new Vector3(mLeft + 13.95f * u, ky, r3Z), kw * 1.95f, kd, kh);
            keys.AddKey(new Vector3(mLeft + 15.30f * u, ky, r3Z), kw, kd, kh);

            // Row 4: SHIFT + 10 alpha/punct + SHIFT + LF
            keys.AddKey(new Vector3(mLeft + 1.25f * u, ky, r4Z), kw * 1.85f, kd, kh);
            for (int c = 0; c < 10; c++)
                keys.AddKey(new Vector3(mLeft + (2.75f + c) * u, ky, r4Z), kw, kd, kh);
            keys.AddKey(new Vector3(mLeft + 13.50f * u, ky, r4Z), kw * 1.75f, kd, kh);
            keys.AddKey(new Vector3(mLeft + 14.95f * u, ky, r4Z), kw, kd, kh);

            // Row 5: Spacebar
            keys.AddKey(new Vector3(mLeft + 7.50f * u, ky, r5Z), u * 8.4f, kd * 1.02f, kh * 0.95f);

            // Right Numeric Keypad: 4 cols x 5 rows (PF1-PF4, 789-, 456,, 123+tall ENTER, 00 + .)
            float npLeft = 0.236f;
            float[] npZ = { -0.056f, -0.035f, -0.014f, 0.007f, 0.028f };
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 4; c++)
                    keys.AddKey(new Vector3(npLeft + c * u, ky, npZ[r]), kw, kd, kh);
            }
            for (int c = 0; c < 3; c++)
                keys.AddKey(new Vector3(npLeft + c * u, ky, npZ[3]), kw, kd, kh);
            keys.AddKey(new Vector3(npLeft + 0.5f * u, ky, npZ[4]), u * 1.92f, kd, kh);
            keys.AddKey(new Vector3(npLeft + 2.0f * u, ky, npZ[4]), kw, kd, kh);
            keys.AddKey(new Vector3(npLeft + 3.0f * u, ky, (npZ[3] + npZ[4]) * 0.5f), kw, u * 1.92f, kh);

            keys.Commit("DecwriterKeys", kbd, matKeyBody, matKeyTop);
        }

        // =====================================================================
        // 13. TELETYPE ASR-33
        //     (from Images/Teletype-IMG_7287.jpg, ASR33_teletype1 800x400.jpg, TTY33ASR.jpg)
        // =====================================================================
        private static void BuildTeletypeAsr33(Node3D vis, DeviceMaterialPalette p)
        {
            // Faithful to all 3 ASR-33 reference photos:
            // - Tall solid putty-beige rectangular pedestal with two front-to-back brushed-aluminum
            //   ski/sled feet along the left & right edges, and translucent chad box hanging on left side
            // - Iconic curved-back, sloped-front putty-beige main chassis with flat inset right cover plate
            // - Brushed aluminum front trim strip ("T  E  L  E  T  Y  P  E") + chrome rotary LINE/OFF/LOCAL dial on right
            // - Cream-yellow sloped print-head hood tucked center-left with TELETYPE winged emblem on lower-left,
            //   recessed sloped clear viewing window, roll paper curving over platen, animated HardcopyPrintHead,
            //   and ribbed light-grey/white platen hand-knob on the LEFT side
            // - Rear nearly-vertical (~8° back) grey-putty copyholder easel on two upright arms with chrome paper bar
            // - Sloped recessed keyboard well with 4 staggered rows of ROUND grey cylindrical keycaps
            //   (including round SHIFT, CTRL, RETURN, LINE FEED, RUB OUT, REPT, BREAK, HERE IS) + short stubby Spacebar
            // - Flush left-side Paper Tape Punch & Reader unit: rear slotted roll holder with yellow/cream tape roll,
            //   middle angled deck with 4 small metallic plungers in a 2x2 grid, front stepped reader with clear
            //   acrylic cover, left START/STOP slide switch, and paper tape strip emerging out the front.

            var matPutty    = DeviceMaterialPalette.MakeLit(new Color(0.688f, 0.652f, 0.562f), null, 0.06f, 0.28f);
            var matPuttyDk  = DeviceMaterialPalette.MakeLit(new Color(0.585f, 0.555f, 0.482f), null, 0.08f, 0.24f);
            var matCream    = DeviceMaterialPalette.MakeLit(new Color(0.910f, 0.862f, 0.720f), null, 0.04f, 0.34f);
            var matTapeRoll = DeviceMaterialPalette.MakeLit(new Color(0.925f, 0.855f, 0.445f), null, 0.02f, 0.16f);
            var matPaper    = DeviceMaterialPalette.MakeLit(new Color(0.938f, 0.918f, 0.855f), null, 0.02f, 0.12f);
            var matKeyCyl   = DeviceMaterialPalette.MakeLit(new Color(0.505f, 0.508f, 0.502f), null, 0.06f, 0.34f);
            var matKeyTop   = DeviceMaterialPalette.MakeLit(new Color(0.585f, 0.588f, 0.580f), null, 0.05f, 0.38f);
            var matKnobWht  = DeviceMaterialPalette.MakeLit(new Color(0.840f, 0.845f, 0.832f), null, 0.05f, 0.36f);
            var matChadBox  = DeviceMaterialPalette.MakeTransparent(new Color(0.80f, 0.76f, 0.64f, 0.72f), 0.50f);

            // ── Pedestal Stand + Front-to-Back Aluminum Sled Feet (exact from Teletype-IMG_7287.jpg) ──
            float pedH = 0.640f;
            float pedW = 0.440f;
            float pedD = 0.375f;
            float pedCx = 0.030f;

            CreateBox("Pedestal", vis, new Vector3(pedCx, pedH * 0.5f + 0.024f, -0.025f),
                new Vector3(pedW, pedH, pedD), matPutty);

            // Two front-to-back brushed-aluminum sled runner feet extending forward under left & right sides
            CreateBox("SledFootL", vis, new Vector3(pedCx - pedW * 0.5f + 0.014f, 0.013f, 0.045f),
                new Vector3(0.038f, 0.026f, 0.580f), p.Aluminum);
            CreateBox("SledFootR", vis, new Vector3(pedCx + pedW * 0.5f - 0.014f, 0.013f, 0.045f),
                new Vector3(0.038f, 0.026f, 0.580f), p.Aluminum);

            // Translucent putty chad box hanging neatly on the upper-left side of the pedestal
            CreateBox("ChadBox", vis, new Vector3(pedCx - pedW * 0.5f - 0.042f, pedH - 0.085f, 0.035f),
                new Vector3(0.082f, 0.185f, 0.125f), matChadBox);

            // ── Sculpted Putty-Beige Main Chassis (curved back, sloped keyboard front) ──
            float by = pedH + 0.024f; // 0.664
            var bodyProfile = new[]
            {
                new Vector2(-0.235f, 0.000f),   // rear bottom
                new Vector2( 0.258f, 0.000f),   // front bottom
                new Vector2( 0.262f, 0.044f),   // front vertical trim lip
                new Vector2( 0.068f, 0.104f),   // rear of sloped keyboard deck (~16°)
                new Vector2(-0.105f, 0.228f),   // upper sloped side cowl
                new Vector2(-0.185f, 0.234f),   // rounded rear top crown
                new Vector2(-0.226f, 0.198f),   // upper rear curve
                new Vector2(-0.242f, 0.115f)    // lower rear curve
            };
            CreateProfileExtrusionX("ChassisMain", vis, new Vector3(pedCx, by, 0f), bodyProfile, 0.556f, matPutty);

            // Right-side flat inset putty-grey cover plate (clearly visible in ASR33_teletype1 & IMG_7287)
            var rightPlate = CreateBox("RightCoverPlate", vis, new Vector3(pedCx + 0.214f, by + 0.126f, 0.060f),
                new Vector3(0.112f, 0.006f, 0.340f), matPuttyDk);
            rightPlate.RotationDegrees = new Vector3(26f, 0f, 0f);

            // Front brushed-aluminum trim strip ("T  E  L  E  T  Y  P  E") + chrome rotary mode dial on right
            CreateQuad("FrontTrimFace", vis, new Vector3(pedCx, by + 0.022f, 0.263f),
                Vector3.Zero, new Vector2(0.550f, 0.038f), p.Asr33FrontTrim);
            CreateCylinder("ModeDial", vis, new Vector3(pedCx + 0.196f, by + 0.022f, 0.273f),
                new Vector3(90f, 0f, 0f), new Vector3(0.028f, 0.010f, 0.028f), p.Aluminum);
            CreateBox("ModeDialFin", vis, new Vector3(pedCx + 0.196f, by + 0.022f, 0.281f),
                new Vector3(0.005f, 0.022f, 0.007f), p.Charcoal);

            // ── Cream-Yellow Print-Head Hood (center-left of chassis, sloped front + viewing window) ──
            float hoodCx = pedCx - 0.056f; // -0.026
            float hoodW  = 0.382f;
            var hoodProfile = new[]
            {
                new Vector2(-0.190f, 0.000f),   // rear base
                new Vector2( 0.088f, 0.000f),   // front base
                new Vector2( 0.062f, 0.106f),   // sloped front hood face
                new Vector2( 0.044f, 0.122f),   // rounded front top edge
                new Vector2(-0.155f, 0.132f),   // top hood surface
                new Vector2(-0.190f, 0.102f)    // rear hood curve
            };
            CreateProfileExtrusionX("PrintHood", vis, new Vector3(hoodCx, by + 0.102f, -0.010f), hoodProfile, hoodW, matCream);

            // TELETYPE winged emblem decal on lower-left of sloped front hood face
            var logoQuad = CreateQuad("TeletypeLogo", vis, new Vector3(hoodCx - 0.125f, by + 0.162f, 0.068f),
                new Vector3(-14f, 0f, 0f), new Vector2(0.072f, 0.036f), p.Asr33HoodLogo);

            // Recessed dark interior + clear acrylic viewing window on top-front of hood
            var winRecess = CreateBox("HoodWinRecess", vis, new Vector3(hoodCx, by + 0.228f, -0.042f),
                new Vector3(0.280f, 0.008f, 0.155f), p.MatteBlack);
            winRecess.RotationDegrees = new Vector3(3.5f, 0f, 0f);
            var winGlass = CreateBox("HoodWinGlass", vis, new Vector3(hoodCx, by + 0.233f, -0.042f),
                new Vector3(0.274f, 0.003f, 0.148f), p.ClearAcrylic);
            winGlass.RotationDegrees = new Vector3(3.5f, 0f, 0f);

            // Platen roller, roll paper curving up over platen, and animated HardcopyPrintHead
            CreateCylinder("Platen", vis, new Vector3(hoodCx, by + 0.226f, -0.105f),
                new Vector3(0f, 0f, 90f), new Vector3(0.056f, 0.132f, 0.056f), p.Charcoal);
            CreateCylinder("RollPaperArch", vis, new Vector3(hoodCx, by + 0.232f, -0.105f),
                new Vector3(0f, 0f, 90f), new Vector3(0.064f, 0.118f, 0.064f), matPaper);

            var printHead = new Node3D { Name = "HardcopyPrintHead", Position = new Vector3(hoodCx, by + 0.212f, -0.050f) };
            vis.AddChild(printHead);
            CreateBox("TypeCyl", printHead, Vector3.Zero, new Vector3(0.028f, 0.024f, 0.028f), p.Aluminum);

            // Ribbed white/light-grey platen hand-knob on the LEFT side of the hood (exact from all 3 photos!)
            float knobX = hoodCx - hoodW * 0.5f - 0.022f;
            float knobY = by + 0.195f;
            float knobZ = -0.045f;
            CreateCylinder("PlatenKnobAxle", vis, new Vector3(knobX + 0.016f, knobY, knobZ),
                new Vector3(0f, 0f, 90f), new Vector3(0.018f, 0.018f, 0.018f), p.Aluminum);
            CreateCylinder("PlatenKnob", vis, new Vector3(knobX, knobY, knobZ),
                new Vector3(0f, 0f, 90f), new Vector3(0.056f, 0.016f, 0.056f), matKnobWht);

            // ── Rear Vertical Metal Copyholder / Paper Easel (exact from IMG_7287 & ASR33_teletype1) ──
            var easel = new Node3D
            {
                Name = "CopyholderEasel",
                Position = new Vector3(hoodCx, by + 0.232f, -0.175f),
                RotationDegrees = new Vector3(-8f, 0f, 0f)
            };
            vis.AddChild(easel);
            // Two vertical flat sheet-metal arms
            CreateBox("EaselArmL", easel, new Vector3(-0.098f, 0.155f, 0f), new Vector3(0.024f, 0.310f, 0.010f), matPuttyDk);
            CreateBox("EaselArmR", easel, new Vector3( 0.098f, 0.155f, 0f), new Vector3(0.024f, 0.310f, 0.010f), matPuttyDk);
            // Rectangular flat metal easel plate across upper portion
            CreateBox("EaselPlate", easel, new Vector3(0f, 0.215f, -0.002f), new Vector3(0.220f, 0.225f, 0.007f), matPuttyDk);
            // Horizontal chrome paper-retaining bar across lower third of easel
            CreateBox("EaselBar", easel, new Vector3(0f, 0.125f, 0.008f), new Vector3(0.228f, 0.012f, 0.010f), p.Aluminum);
            // Slim vertical guide rod on right edge of easel (visible in ASR33_teletype1)
            CreateCylinder("EaselRodR", easel, new Vector3(0.114f, 0.215f, 0.006f), Vector3.Zero,
                new Vector3(0.006f, 0.110f, 0.006f), p.Aluminum);

            // ── Sloped Recessed Keyboard Well with Round Cylindrical Keycaps (exact from TTY33ASR.jpg) ──
            var kb = new Node3D
            {
                Name = "AsrKb",
                Position = new Vector3(hoodCx, by + 0.075f, 0.158f),
                RotationDegrees = new Vector3(16.5f, 0f, 0f)
            };
            vis.AddChild(kb);

            // Recessed putty keywell plate
            CreateBox("WellPlate", kb, new Vector3(0f, 0.000f, 0f), new Vector3(0.376f, 0.006f, 0.156f), matPuttyDk);

            // 4 staggered rows of round grey cylindrical keycaps (including SHIFT, CTRL, RETURN, BREAK, etc.)
            var cylKeys = new KeycapBatch();
            const float kp = 0.0245f; // pitch
            const float kr = 0.0092f; // 18.4mm diameter round keycap
            const float kh = 0.0155f; // tall classic Teletype cylindrical keycap
            const float ky = 0.003f;

            // Row 0: 1 2 3 4 5 6 7 8 9 0 : - (12 keys)
            float r0Z = -0.048f;
            for (int c = 0; c < 12; c++)
                cylKeys.AddCylinderKey(new Vector3(-0.148f + c * kp, ky, r0Z), kr, kh);
            // HERE IS on far right of Row 0/1
            cylKeys.AddCylinderKey(new Vector3(-0.148f + 12.2f * kp, ky, r0Z + 0.008f), kr, kh);

            // Row 1: ALT MODE, Q W E R T Y U I O P @ LINE FEED RETURN (13 keys)
            float r1Z = -0.023f;
            for (int c = 0; c < 13; c++)
                cylKeys.AddCylinderKey(new Vector3(-0.156f + c * kp, ky, r1Z), kr, kh);

            // Row 2: CTRL, A S D F G H J K L ; RUB OUT, REPT, BREAK (14 keys)
            float r2Z = 0.002f;
            for (int c = 0; c < 14; c++)
                cylKeys.AddCylinderKey(new Vector3(-0.160f + c * kp, ky, r2Z), kr, kh);

            // Row 3: SHIFT, Z X C V B N M , . / SHIFT (12 keys)
            float r3Z = 0.027f;
            for (int c = 0; c < 12; c++)
                cylKeys.AddCylinderKey(new Vector3(-0.152f + c * kp, ky, r3Z), kr, kh);

            cylKeys.Commit("AsrCylKeys", kb, matKeyCyl, matKeyTop);

            // Short, stubby rounded-rectangle Spacebar centered below Row 3 (exact from TTY33ASR.jpg!)
            CreateRoundedExtrusion("Spacebar", kb, new Vector3(-0.012f, ky + 0.009f, 0.056f),
                0.094f, 0.013f, 0.020f, 0.004f, matKeyTop);

            // ── Left-Side Paper Tape Punch & Reader Unit (exact from all 3 photos) ──
            var tape = new Node3D { Name = "TapeUnit", Position = new Vector3(pedCx - 0.338f, by, 0.015f) };
            vis.AddChild(tape);

            // Rear vertical slotted roll housing holding the yellow/cream paper tape roll
            var tapeRearProfile = new[]
            {
                new Vector2(-0.220f, 0.000f),
                new Vector2(-0.020f, 0.000f),
                new Vector2(-0.020f, 0.145f),
                new Vector2(-0.075f, 0.195f),
                new Vector2(-0.175f, 0.195f),
                new Vector2(-0.220f, 0.140f)
            };
            // Left and right side walls of the roll slot so the tape roll is clearly visible inside
            CreateProfileExtrusionX("TapeRollWallL", tape, new Vector3(-0.036f, 0f, 0f), tapeRearProfile, 0.026f, matPutty);
            CreateProfileExtrusionX("TapeRollWallR", tape, new Vector3( 0.036f, 0f, 0f), tapeRearProfile, 0.026f, matPutty);
            CreateBox("TapeRollBack", tape, new Vector3(0f, 0.072f, -0.205f), new Vector3(0.098f, 0.144f, 0.022f), matPutty);
            // Yellow/cream paper tape supply roll visible in slot
            CreateCylinder("TapeRoll", tape, new Vector3(0f, 0.128f, -0.118f),
                new Vector3(0f, 0f, 90f), new Vector3(0.118f, 0.016f, 0.118f), matTapeRoll);
            CreateCylinder("TapeCore", tape, new Vector3(0f, 0.128f, -0.118f),
                new Vector3(0f, 0f, 90f), new Vector3(0.028f, 0.019f, 0.028f), p.Charcoal);

            // Middle punch control block with 4 small cylindrical metallic plungers in a 2x2 grid (REL, B.SP, ON, OFF)
            var punchDeck = new Node3D { Name = "PunchDeck", Position = new Vector3(0f, 0.068f, 0.042f) };
            tape.AddChild(punchDeck);
            CreateBox("PunchBox", punchDeck, Vector3.Zero, new Vector3(0.106f, 0.136f, 0.125f), matPutty);
            var punchTop = new Node3D { Name = "PunchTop", Position = new Vector3(0f, 0.070f, 0.005f), RotationDegrees = new Vector3(14f, 0f, 0f) };
            punchDeck.AddChild(punchTop);
            CreateBox("PunchPlate", punchTop, Vector3.Zero, new Vector3(0.096f, 0.008f, 0.105f), matCream);
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 2; c++)
                {
                    CreateCylinder($"PunchPlunger_{r}_{c}", punchTop,
                        new Vector3(-0.022f + c * 0.044f, 0.014f, -0.020f + r * 0.040f),
                        Vector3.Zero, new Vector3(0.012f, 0.012f, 0.012f), p.Aluminum);
                }
            }

            // Front stepped tape reader module (clear flip cover + START/STOP slide switch + tape strip)
            CreateBox("ReaderHousing", tape, new Vector3(0f, 0.044f, 0.178f), new Vector3(0.108f, 0.088f, 0.155f), matCream);
            // Clear acrylic reader flip cover
            CreateBox("ReaderCover", tape, new Vector3(0.008f, 0.092f, 0.168f), new Vector3(0.056f, 0.012f, 0.058f), p.ClearAcrylic);
            // Small START / STOP / FREE slide switch on far left of reader
            CreateBox("StartStopSlot",  tape, new Vector3(-0.036f, 0.089f, 0.195f), new Vector3(0.012f, 0.004f, 0.034f), p.MatteBlack);
            CreateBox("StartStopLever", tape, new Vector3(-0.036f, 0.095f, 0.190f), new Vector3(0.010f, 0.012f, 0.012f), p.Charcoal);
            // Short strip of punched paper tape draping neatly out the front of the reader (visible in IMG_7287)
            var tapeOut = CreateBox("TapeStripOut", tape, new Vector3(0.008f, 0.064f, 0.264f),
                new Vector3(0.026f, 0.002f, 0.088f), matTapeRoll);
            tapeOut.RotationDegrees = new Vector3(52f, 0f, 0f);
        }

        private static void BuildOperatorChair(Node3D parent, Vector3 localPos, StandardMaterial3D matVinyl, StandardMaterial3D matFrame)
        {
            var chair = new Node3D { Name = "OperatorChair", Position = localPos };
            parent.AddChild(chair);
            CreateBox("ChairBaseX", chair, new Vector3(0f, 0.04f, 0f), new Vector3(0.48f, 0.04f, 0.06f), matFrame);
            CreateBox("ChairBaseZ", chair, new Vector3(0f, 0.04f, 0f), new Vector3(0.06f, 0.04f, 0.48f), matFrame);
            CreateBox("ChairPost", chair, new Vector3(0f, 0.24f, 0f), new Vector3(0.06f, 0.38f, 0.06f), matFrame);
            CreateBox("ChairSeat", chair, new Vector3(0f, 0.46f, 0f), new Vector3(0.46f, 0.07f, 0.44f), matVinyl);
            CreateBox("ChairBack", chair, new Vector3(0f, 0.72f, 0.20f), new Vector3(0.44f, 0.42f, 0.06f), matVinyl);
        }

        private static void CreateRoundedExtrusion(
            string name, Node3D parent, Vector3 center,
            float width, float height, float depth, float radius, StandardMaterial3D mat)
        {
            var grp = new Node3D { Name = name, Position = center };
            parent.AddChild(grp);

            float r = Mathf.Min(radius, Mathf.Min(width * 0.45f, height * 0.45f));
            float innerW = Mathf.Max(0.01f, width - 2f * r);
            float innerH = Mathf.Max(0.01f, height - 2f * r);

            CreateBox("CoreH", grp, Vector3.Zero, new Vector3(width, innerH, depth), mat);
            CreateBox("CoreV", grp, Vector3.Zero, new Vector3(innerW, height, depth), mat);

            float hx = innerW * 0.5f;
            float hy = innerH * 0.5f;
            Vector3 cylScale = new Vector3(r * 2f, depth * 0.5f, r * 2f);
            CreateCylinder("CornerTL", grp, new Vector3(-hx, hy, 0f), new Vector3(90f, 0f, 0f), cylScale, mat);
            CreateCylinder("CornerTR", grp, new Vector3(hx, hy, 0f), new Vector3(90f, 0f, 0f), cylScale, mat);
            CreateCylinder("CornerBL", grp, new Vector3(-hx, -hy, 0f), new Vector3(90f, 0f, 0f), cylScale, mat);
            CreateCylinder("CornerBR", grp, new Vector3(hx, -hy, 0f), new Vector3(90f, 0f, 0f), cylScale, mat);
        }

        /// <summary>
        /// Creates a sculpted keycap: a dark lower stem sitting in the well, topped by a
        /// slightly wider, slightly lighter cap surface. The position is the centre of the
        /// key base (sitting on the keywell plate). stemH = height of stem above well,
        /// capH = thickness of the cap top. capW/capD are the visible top face dimensions.
        /// </summary>
        private static void CreateKey(
            string name, Node3D parent, Vector3 basePos,
            float capW, float capD,
            StandardMaterial3D stemMat, StandardMaterial3D capMat)
        {
            const float StemH = 0.014f;  // stem rises 14 mm above the well surface
            const float CapH  = 0.005f;  // cap top slab is 5 mm thick
            const float StemW = 0.78f;   // stem is 78% of cap width (gap visible around base)
            float sw = capW * StemW;
            float sd = capD * StemW;
            // Stem: narrower than the cap, same colour as well
            CreateBox($"{name}_s", parent,
                new Vector3(basePos.X, basePos.Y + StemH * 0.5f, basePos.Z),
                new Vector3(sw, StemH, sd), stemMat);
            // Cap: full keycap width, slightly rounded look via being wider than stem
            CreateBox($"{name}_c", parent,
                new Vector3(basePos.X, basePos.Y + StemH + CapH * 0.5f, basePos.Z),
                new Vector3(capW, CapH, capD), capMat);
        }

        private static void AddOrientedTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 desiredNormal)
        {
            Vector3 n = (c - a).Cross(b - a);
            if (n.LengthSquared() < 1e-12f) return;
            if (n.Dot(desiredNormal) < 0f)
            {
                (b, c) = (c, b);
                n = -n;
            }
            n = n.Normalized();
            st.SetNormal(n); st.AddVertex(a);
            st.SetNormal(n); st.AddVertex(b);
            st.SetNormal(n); st.AddVertex(c);
        }

        private static void AddOrientedQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 desiredNormal)
        {
            AddOrientedTri(st, a, b, c, desiredNormal);
            AddOrientedTri(st, a, c, d, desiredNormal);
        }

        /// <summary>
        /// Extrudes a closed 2D convex/star-convex polygon defined in the (Z, Y) plane along the X axis
        /// from -widthX/2 to +widthX/2 with guaranteed outward-facing normals.
        /// </summary>
        private static MeshInstance3D CreateProfileExtrusionX(
            string name, Node3D parent, Vector3 localPos,
            Vector2[] profileZY, float widthX, StandardMaterial3D mat)
        {
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);

            float xL = -widthX * 0.5f;
            float xR =  widthX * 0.5f;
            Vector2 centroid = Vector2.Zero;
            for (int i = 0; i < profileZY.Length; i++) centroid += profileZY[i];
            centroid /= profileZY.Length;

            Vector3 cL = new Vector3(xL, centroid.Y, centroid.X);
            Vector3 cR = new Vector3(xR, centroid.Y, centroid.X);

            for (int i = 0; i < profileZY.Length; i++)
            {
                Vector2 p0 = profileZY[i];
                Vector2 p1 = profileZY[(i + 1) % profileZY.Length];

                Vector3 v0L = new Vector3(xL, p0.Y, p0.X);
                Vector3 v1L = new Vector3(xL, p1.Y, p1.X);
                Vector3 v0R = new Vector3(xR, p0.Y, p0.X);
                Vector3 v1R = new Vector3(xR, p1.Y, p1.X);

                // Left & right end caps
                AddOrientedTri(st, cL, v0L, v1L, Vector3.Left);
                AddOrientedTri(st, cR, v0R, v1R, Vector3.Right);

                // Side wall normal pointing away from centroid in YZ plane
                Vector2 edge = p1 - p0;
                Vector2 perp = new Vector2(-edge.Y, edge.X);
                Vector2 mid = (p0 + p1) * 0.5f;
                if (perp.Dot(mid - centroid) < 0f) perp = -perp;
                Vector3 sideNorm = new Vector3(0f, perp.Y, perp.X);

                AddOrientedQuad(st, v0L, v0R, v1R, v1L, sideNorm);
            }

            var mi = new MeshInstance3D
            {
                Name = name,
                Mesh = st.Commit(),
                Position = localPos,
                MaterialOverride = mat
            };
            parent.AddChild(mi);
            return mi;
        }

        /// <summary>
        /// Creates a watertight tapered rectangular frustum extending along Z from -depthZ/2 (back) to +depthZ/2 (front).
        /// </summary>
        private static MeshInstance3D CreateTaperedBox(
            string name, Node3D parent, Vector3 localPos,
            Vector2 frontSizeXY, Vector2 backSizeXY, float depthZ,
            StandardMaterial3D mat, Vector2? backOffsetXY = null)
        {
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);

            float fhx = frontSizeXY.X * 0.5f, fhy = frontSizeXY.Y * 0.5f;
            float bhx = backSizeXY.X * 0.5f,  bhy = backSizeXY.Y * 0.5f;
            float hz  = depthZ * 0.5f;
            Vector2 bo = backOffsetXY ?? Vector2.Zero;

            Vector3 fTL = new Vector3(-fhx,  fhy,  hz);
            Vector3 fTR = new Vector3( fhx,  fhy,  hz);
            Vector3 fBR = new Vector3( fhx, -fhy,  hz);
            Vector3 fBL = new Vector3(-fhx, -fhy,  hz);

            Vector3 bTL = new Vector3(bo.X - bhx, bo.Y + bhy, -hz);
            Vector3 bTR = new Vector3(bo.X + bhx, bo.Y + bhy, -hz);
            Vector3 bBR = new Vector3(bo.X + bhx, bo.Y - bhy, -hz);
            Vector3 bBL = new Vector3(bo.X - bhx, bo.Y - bhy, -hz);

            AddOrientedQuad(st, fTL, fTR, fBR, fBL, Vector3.Back);    // +Z front
            AddOrientedQuad(st, bTR, bTL, bBL, bBR, Vector3.Forward); // -Z back
            AddOrientedQuad(st, bTL, bTR, fTR, fTL, Vector3.Up);      // +Y top
            AddOrientedQuad(st, fBL, fBR, bBR, bBL, Vector3.Down);    // -Y bottom
            AddOrientedQuad(st, bTL, fTL, fBL, bBL, Vector3.Left);    // -X left
            AddOrientedQuad(st, fTR, bTR, bBR, fBR, Vector3.Right);   // +X right

            var mi = new MeshInstance3D
            {
                Name = name,
                Mesh = st.Commit(),
                Position = localPos,
                MaterialOverride = mat
            };
            parent.AddChild(mi);
            return mi;
        }

        /// <summary>
        /// Batches dozens of sculpted tapered rectangular or cylindrical keycaps into just two
        /// lightweight ArrayMeshes (keycap walls + slightly contrasting top cap faces).
        /// </summary>
        private sealed class KeycapBatch
        {
            private readonly SurfaceTool _bodySt = new SurfaceTool();
            private readonly SurfaceTool _topSt  = new SurfaceTool();
            private bool _started;

            private void EnsureStarted()
            {
                if (_started) return;
                _bodySt.Begin(Mesh.PrimitiveType.Triangles);
                _topSt.Begin(Mesh.PrimitiveType.Triangles);
                _started = true;
            }

            public void AddKey(Vector3 basePos, float w, float d, float h)
            {
                EnsureStarted();
                float bhw = w * 0.5f;
                float bhd = d * 0.5f;
                float thw = w * 0.37f;
                float thd = d * 0.37f;
                float y0 = basePos.Y;
                float yFront = basePos.Y + h * 0.90f;
                float yBack  = basePos.Y + h;

                Vector3 bTL = new Vector3(basePos.X - bhw, y0, basePos.Z - bhd);
                Vector3 bTR = new Vector3(basePos.X + bhw, y0, basePos.Z - bhd);
                Vector3 bBR = new Vector3(basePos.X + bhw, y0, basePos.Z + bhd);
                Vector3 bBL = new Vector3(basePos.X - bhw, y0, basePos.Z + bhd);

                Vector3 tTL = new Vector3(basePos.X - thw, yBack,  basePos.Z - thd);
                Vector3 tTR = new Vector3(basePos.X + thw, yBack,  basePos.Z - thd);
                Vector3 tBR = new Vector3(basePos.X + thw, yFront, basePos.Z + thd);
                Vector3 tBL = new Vector3(basePos.X - thw, yFront, basePos.Z + thd);

                AddOrientedQuad(_bodySt, bBL, bBR, tBR, tBL, new Vector3(0f, 0.3f,  1f));
                AddOrientedQuad(_bodySt, bTR, bTL, tTL, tTR, new Vector3(0f, 0.3f, -1f));
                AddOrientedQuad(_bodySt, bTL, bBL, tBL, tTL, new Vector3(-1f, 0.3f, 0f));
                AddOrientedQuad(_bodySt, bBR, bTR, tTR, tBR, new Vector3( 1f, 0.3f, 0f));
                AddOrientedQuad(_topSt,  tTL, tTR, tBR, tBL, Vector3.Up);
            }

            public void AddCylinderKey(Vector3 basePos, float radius, float h, int segs = 12)
            {
                EnsureStarted();
                float rBot = radius * 1.04f;
                float rTop = radius * 0.92f;
                float y0 = basePos.Y;
                float y1 = basePos.Y + h;
                Vector3 topCenter = new Vector3(basePos.X, y1 - 0.0008f, basePos.Z); // subtle concave dish

                for (int i = 0; i < segs; i++)
                {
                    float a0 = Mathf.Tau * i / segs;
                    float a1 = Mathf.Tau * (i + 1) / segs;
                    float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                    float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                    Vector3 b0 = new Vector3(basePos.X + c0 * rBot, y0, basePos.Z + s0 * rBot);
                    Vector3 b1 = new Vector3(basePos.X + c1 * rBot, y0, basePos.Z + s1 * rBot);
                    Vector3 t0 = new Vector3(basePos.X + c0 * rTop, y1, basePos.Z + s0 * rTop);
                    Vector3 t1 = new Vector3(basePos.X + c1 * rTop, y1, basePos.Z + s1 * rTop);

                    Vector3 outNorm = new Vector3((c0 + c1) * 0.5f, 0.1f, (s0 + s1) * 0.5f);
                    AddOrientedQuad(_bodySt, b0, b1, t1, t0, outNorm);
                    AddOrientedTri(_topSt, topCenter, t0, t1, Vector3.Up);
                }
            }

            public void Commit(string name, Node3D parent, StandardMaterial3D bodyMat, StandardMaterial3D topMat)
            {
                if (!_started) return;
                parent.AddChild(new MeshInstance3D { Name = $"{name}_Body", Mesh = _bodySt.Commit(), MaterialOverride = bodyMat });
                parent.AddChild(new MeshInstance3D { Name = $"{name}_Tops", Mesh = _topSt.Commit(),  MaterialOverride = topMat });
            }
        }

        private static MeshInstance3D CreateBox(string name, Node3D parent, Vector3 localPos, Vector3 size, StandardMaterial3D mat)
        {
            var mesh = new BoxMesh { Size = size };
            var mi = new MeshInstance3D
            {
                Name = name,
                Mesh = mesh,
                Position = localPos,
                MaterialOverride = mat
            };
            parent.AddChild(mi);
            return mi;
        }

        /// <summary>
        /// Unity Cylinder primitive has diameter 1.0, height 2.0, aligned along local Y.
        /// Unity scale (dx, hy, dz) => Godot CylinderMesh(Radius = dx * 0.5, Height = hy * 2.0), scaled on Z if dz != dx.
        /// </summary>
        private static MeshInstance3D CreateCylinder(
            string name, Node3D parent, Vector3 localPos, Vector3 localEuler, Vector3 unityScale, StandardMaterial3D mat)
        {
            float r = Mathf.Max(0.001f, unityScale.X * 0.5f);
            float h = Mathf.Max(0.001f, unityScale.Y * 2.0f);
            var mesh = new CylinderMesh
            {
                TopRadius = r,
                BottomRadius = r,
                Height = h,
                RadialSegments = 14,
                Rings = 1
            };
            var mi = new MeshInstance3D
            {
                Name = name,
                Mesh = mesh,
                Position = localPos,
                RotationDegrees = localEuler,
                MaterialOverride = mat
            };
            if (Mathf.Abs(unityScale.Z - unityScale.X) > 0.0005f && unityScale.X > 0.0001f)
            {
                mi.Scale = new Vector3(1f, 1f, unityScale.Z / unityScale.X);
            }
            parent.AddChild(mi);
            return mi;
        }

        private static MeshInstance3D CreateQuad(
            string name, Node3D parent, Vector3 localPos, Vector3 localEuler, Vector2 size, StandardMaterial3D mat)
        {
            var mesh = new QuadMesh { Size = size };
            var mi = new MeshInstance3D
            {
                Name = name,
                Mesh = mesh,
                Position = localPos,
                RotationDegrees = localEuler,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            parent.AddChild(mi);
            return mi;
        }

        // =====================================================================
        // 14. CUBICLE PARTITIONS & WORKSTATION BAYS
        // =====================================================================
        private static void BuildPartitionSegment(
            Node3D parent,
            DeviceMaterialPalette p,
            Vector3 localPos,
            float rotYDeg,
            float width,
            float height,
            bool withGlassTop,
            string prefix = "Part")
        {
            var seg = new Node3D
            {
                Name = $"{prefix}_Seg",
                Position = localPos,
                RotationDegrees = new Vector3(0f, rotYDeg, 0f)
            };
            parent.AddChild(seg);

            var matFabric = DeviceMaterialPalette.MakeLit(new Color(0.42f, 0.48f, 0.54f), null, 0.02f, 0.92f);
            var matTrim = DeviceMaterialPalette.MakeLit(new Color(0.56f, 0.55f, 0.52f), null, 0.25f, 0.42f);
            var matBase = p.Charcoal;

            float thick = 0.068f;
            float baseH = 0.13f;
            float postW = 0.042f;
            float topRailH = 0.036f;
            float glassH = withGlassTop ? 0.36f : 0f;
            float fabricH = height - baseH - topRailH - glassH;
            float innerW = Mathf.Max(0.10f, width - postW * 2f);

            // Baseboard raceway kickplate
            CreateBox($"{prefix}_Base", seg, new Vector3(0f, baseH * 0.5f, 0f), new Vector3(width, baseH, thick + 0.012f), matBase);
            // Subtle power/data raceway channel groove on both faces
            CreateBox($"{prefix}_RacewayF", seg, new Vector3(0f, 0.065f, (thick + 0.014f) * 0.5f), new Vector3(innerW * 0.85f, 0.022f, 0.004f), p.MatteBlack);
            CreateBox($"{prefix}_RacewayB", seg, new Vector3(0f, 0.065f, -(thick + 0.014f) * 0.5f), new Vector3(innerW * 0.85f, 0.022f, 0.004f), p.MatteBlack);

            // Acoustic fabric core
            float fabCenterY = baseH + fabricH * 0.5f;
            CreateBox($"{prefix}_Fabric", seg, new Vector3(0f, fabCenterY, 0f), new Vector3(innerW, fabricH, thick), matFabric);

            // Horizontal mid-rail trim seam
            CreateBox($"{prefix}_MidRail", seg, new Vector3(0f, baseH + fabricH * 0.52f, 0f), new Vector3(innerW, 0.018f, thick + 0.008f), matTrim);

            // Optional smoked-glass upper transom
            if (withGlassTop)
            {
                float transomY = baseH + fabricH;
                CreateBox($"{prefix}_TransomBot", seg, new Vector3(0f, transomY + 0.012f, 0f), new Vector3(innerW, 0.024f, thick + 0.008f), matTrim);
                var matGlass = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.72f, 0.84f, 0.90f, 0.32f),
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    Roughness = 0.08f,
                    Metallic = 0.12f
                };
                CreateBox($"{prefix}_Glass", seg, new Vector3(0f, transomY + glassH * 0.5f, 0f), new Vector3(innerW - 0.02f, glassH - 0.03f, 0.012f), matGlass);
            }

            // Left & right vertical aluminum end-posts
            float halfSpan = width * 0.5f - postW * 0.5f;
            CreateBox($"{prefix}_PostL", seg, new Vector3(-halfSpan, height * 0.5f, 0f), new Vector3(postW, height, thick + 0.014f), matTrim);
            CreateBox($"{prefix}_PostR", seg, new Vector3(halfSpan, height * 0.5f, 0f), new Vector3(postW, height, thick + 0.014f), matTrim);

            // Intermediate vertical aluminum seam posts for long custom-drawn walls (> 2.4m)
            if (width > 2.4f)
            {
                int panels = Mathf.Max(2, Mathf.RoundToInt(width / 1.8f));
                for (int i = 1; i < panels; i++)
                {
                    float px = -width * 0.5f + (width * i) / panels;
                    CreateBox($"{prefix}_MidPost_{i}", seg, new Vector3(px, height * 0.5f, 0f), new Vector3(postW * 0.85f, height - 0.01f, thick + 0.012f), matTrim);
                }
            }

            // Top cap rail
            CreateBox($"{prefix}_TopCap", seg, new Vector3(0f, height - topRailH * 0.5f, 0f), new Vector3(width + 0.004f, topRailH, thick + 0.018f), matTrim);
        }

        private static void BuildCubicleBay(Node3D vis, DeviceMaterialPalette p, float width, float depth)
        {
            const float h = 1.55f;
            const float wallThick = 0.08f;
            float halfW = width * 0.5f;
            float halfD = depth * 0.5f;
            float sideLen = depth - wallThick;
            // Matches DeviceCatalog FootprintParts: Back (-Z), Left (-X), Right (+X); open +Z entrance
            BuildPartitionSegment(vis, p, new Vector3(0f, 0f, -halfD + wallThick * 0.5f), 0f, width, h, false, "Back");
            BuildPartitionSegment(vis, p, new Vector3(-halfW + wallThick * 0.5f, 0f, wallThick * 0.5f), 90f, sideLen, h, false, "Left");
            BuildPartitionSegment(vis, p, new Vector3(halfW - wallThick * 0.5f, 0f, wallThick * 0.5f), 90f, sideLen, h, false, "Right");
        }

        private static void BuildCubicleCorner(Node3D vis, DeviceMaterialPalette p, float width, float depth)
        {
            const float h = 1.55f;
            const float wallThick = 0.08f;
            float halfW = width * 0.5f;
            float halfD = depth * 0.5f;
            float sideLen = depth - wallThick;
            // Matches DeviceCatalog FootprintParts: Back (-Z) and Left (-X); open interior
            BuildPartitionSegment(vis, p, new Vector3(0f, 0f, -halfD + wallThick * 0.5f), 0f, width, h, false, "Back");
            BuildPartitionSegment(vis, p, new Vector3(-halfW + wallThick * 0.5f, 0f, wallThick * 0.5f), 90f, sideLen, h, false, "Left");
        }

        // =====================================================================
        // 15. ARCHITECTURAL WALL SCONCE & CEILING MIRROR DISCO BALL
        // =====================================================================
        private static void BuildWallSconce(Node3D vis, DeviceMaterialPalette p)
        {
            var matBrass = DeviceMaterialPalette.MakeLit(new Color(0.76f, 0.62f, 0.34f), null, 0.82f, 0.68f);
            var matBronze = DeviceMaterialPalette.MakeLit(new Color(0.24f, 0.20f, 0.16f), null, 0.65f, 0.45f);
            var matGlassGlow = DeviceMaterialPalette.MakeEmissive(
                new Color(1.0f, 0.92f, 0.74f),
                new Color(1.0f, 0.82f, 0.48f),
                1.05f);

            // Mounted at upper wall-sconce height (y = 2.38m) so it clears whiteboards (top ~2.02m) and stays below min 2.8m ceiling
            var sconce = new Node3D { Name = "WallSconceRoot", Position = new Vector3(0f, 2.38f, 0f) };
            vis.AddChild(sconce);

            // Wall backplate + brass bezel
            CreateBox("Backplate", sconce, new Vector3(0f, 0f, -0.105f), new Vector3(0.13f, 0.24f, 0.022f), matBronze);
            CreateBox("BackplateRim", sconce, new Vector3(0f, 0f, -0.092f), new Vector3(0.11f, 0.21f, 0.010f), matBrass);

            // Horizontal mounting arm + lower decorative cup
            CreateCylinder("MountArm", sconce, new Vector3(0f, -0.04f, -0.035f), new Vector3(90f, 0f, 0f), new Vector3(0.024f, 0.062f, 0.024f), matBrass);
            CreateCylinder("ShadeCupBot", sconce, new Vector3(0f, -0.065f, 0.025f), Vector3.Zero, new Vector3(0.088f, 0.020f, 0.088f), matBrass);
            CreateCylinder("ShadeFinial", sconce, new Vector3(0f, -0.105f, 0.025f), Vector3.Zero, new Vector3(0.024f, 0.022f, 0.024f), matBrass);

            // Frosted warm glass diffuser cylinder + brass top ring
            var shade = new MeshInstance3D
            {
                Name = "SconceShade",
                Mesh = new CylinderMesh
                {
                    TopRadius = 0.072f,
                    BottomRadius = 0.046f,
                    Height = 0.21f,
                    RadialSegments = 18
                },
                Position = new Vector3(0f, 0.055f, 0.025f),
                MaterialOverride = matGlassGlow
            };
            sconce.AddChild(shade);
            CreateCylinder("ShadeRingTop", sconce, new Vector3(0f, 0.162f, 0.025f), Vector3.Zero, new Vector3(0.148f, 0.006f, 0.148f), matBrass);

            // Warm real-time OmniLight3D illuminating nearby wall, ceiling, and desks
            var light = new OmniLight3D
            {
                Name = "SconceLight",
                Position = new Vector3(0f, 0.08f, 0.09f),
                LightColor = new Color(1.0f, 0.80f, 0.50f),
                LightEnergy = 0.72f,
                OmniRange = 5.4f,
                OmniAttenuation = 1.45f,
                DistanceFadeEnabled = true,
                DistanceFadeBegin = 16.0f,
                DistanceFadeLength = 6.0f,
                ShadowEnabled = false
            };
            sconce.AddChild(light);
        }

        private static void BuildDiscoBall(Node3D vis, DeviceMaterialPalette p)
        {
            var matChrome = DeviceMaterialPalette.MakeLit(new Color(0.88f, 0.90f, 0.94f), null, 0.96f, 0.92f);
            var matMirror = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.95f, 0.97f, 1.0f),
                Metallic = 0.98f,
                Roughness = 0.06f,
                EmissionEnabled = true,
                Emission = new Color(0.35f, 0.40f, 0.50f),
                EmissionEnergyMultiplier = 0.25f
            };

            // Root anchored at ceiling height (default 3.4m; DiscoBallRuntime snaps Y to room's actual ceiling height)
            var mount = new Node3D { Name = "DiscoCeilingMount", Position = new Vector3(0f, 3.40f, 0f) };
            vis.AddChild(mount);

            // Ceiling motor canopy & recessed hatch ring (stays fixed at ceiling)
            CreateCylinder("MotorCanopy", mount, new Vector3(0f, -0.015f, 0f), Vector3.Zero, new Vector3(0.27f, 0.015f, 0.27f), p.Charcoal);
            CreateCylinder("MotorCollar", mount, new Vector3(0f, -0.032f, 0f), Vector3.Zero, new Vector3(0.23f, 0.012f, 0.23f), matChrome);

            // Retractable drop rig (tucked up into ceiling when OFF; lowers smoothly when ON)
            var retractRig = new Node3D { Name = "DiscoRetractRig", Position = Vector3.Zero };
            mount.AddChild(retractRig);

            CreateCylinder("DropRod", retractRig, new Vector3(0f, -0.26f, 0f), Vector3.Zero, new Vector3(0.016f, 0.24f, 0.016f), matChrome);

            // Spinning mirror sphere pivot
            var pivot = new Node3D { Name = "DiscoSpherePivot", Position = new Vector3(0f, -0.58f, 0f) };
            retractRig.AddChild(pivot);

            // Faceted mirror ball built via flat-shaded geodesic/lat-lon quads so every tile glints independently
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            const float radius = 0.22f;
            const int rings = 10;
            const int sectors = 20;
            for (int r = 0; r < rings; r++)
            {
                float phi0 = Mathf.Pi * r / rings;
                float phi1 = Mathf.Pi * (r + 1) / rings;
                for (int s = 0; s < sectors; s++)
                {
                    float th0 = Mathf.Tau * s / sectors;
                    float th1 = Mathf.Tau * (s + 1) / sectors;

                    Vector3 p00 = new Vector3(Mathf.Sin(phi0) * Mathf.Cos(th0), Mathf.Cos(phi0), Mathf.Sin(phi0) * Mathf.Sin(th0)) * radius;
                    Vector3 p10 = new Vector3(Mathf.Sin(phi1) * Mathf.Cos(th0), Mathf.Cos(phi1), Mathf.Sin(phi1) * Mathf.Sin(th0)) * radius;
                    Vector3 p11 = new Vector3(Mathf.Sin(phi1) * Mathf.Cos(th1), Mathf.Cos(phi1), Mathf.Sin(phi1) * Mathf.Sin(th1)) * radius;
                    Vector3 p01 = new Vector3(Mathf.Sin(phi0) * Mathf.Cos(th1), Mathf.Cos(phi0), Mathf.Sin(phi0) * Mathf.Sin(th1)) * radius;

                    Vector3 faceNorm = (p00 + p10 + p11 + p01).Normalized();
                    AddOrientedQuad(st, p00, p01, p11, p10, faceNorm);
                }
            }
            var ballMesh = new MeshInstance3D
            {
                Name = "DiscoMirrorSphere",
                Mesh = st.Commit(),
                MaterialOverride = matMirror
            };
            pivot.AddChild(ballMesh);

            // Rotating multicolor spotlight rig (10 vivid lower/wall reflection beams + 6 counter-rotating upper/mid beams)
            var beamRig = new Node3D { Name = "DiscoBeamRig" };
            pivot.AddChild(beamRig);

            Color[] beamColors =
            {
                new Color(1.00f, 0.14f, 0.24f), // Vivid Red
                new Color(0.10f, 0.94f, 1.00f), // Electric Cyan
                new Color(0.98f, 0.18f, 0.94f), // Neon Magenta
                new Color(0.26f, 1.00f, 0.34f), // Disco Lime
                new Color(1.00f, 0.82f, 0.10f), // Warm Gold
                new Color(0.24f, 0.44f, 1.00f), // Royal Blue
                new Color(1.00f, 0.45f, 0.10f), // Tangerine
                new Color(0.58f, 0.22f, 1.00f), // Ultraviolet
                new Color(0.18f, 1.00f, 0.74f), // Aqua Mint
                new Color(1.00f, 0.28f, 0.64f)  // Hot Pink
            };
            float[] pitchDegs = { -22f, -42f, -16f, -54f, -30f, -46f, -20f, -36f, -58f, -26f };

            for (int i = 0; i < beamColors.Length; i++)
            {
                float yaw = i * (360f / beamColors.Length);
                var spot = new SpotLight3D
                {
                    Name = $"DiscoBeam_{i}",
                    Position = Vector3.Zero,
                    RotationDegrees = new Vector3(pitchDegs[i], yaw, 0f),
                    LightColor = beamColors[i],
                    LightEnergy = 11.5f,
                    SpotRange = 19.0f,
                    SpotAngle = 11.5f,
                    SpotAngleAttenuation = 0.48f,
                    DistanceFadeEnabled = true,
                    DistanceFadeBegin = 22.0f,
                    DistanceFadeLength = 8.0f,
                    ShadowEnabled = false,
                    Visible = false // Controlled by DiscoBallRuntime / wall switch
                };
                beamRig.AddChild(spot);
            }

            // Secondary counter-rotating ring of 6 upper/mid reflection beams for ceiling & wall sweeps
            var upperRig = new Node3D { Name = "DiscoUpperBeamRig" };
            pivot.AddChild(upperRig);
            Color[] upperColors =
            {
                new Color(1.00f, 0.30f, 0.86f),
                new Color(0.16f, 1.00f, 0.88f),
                new Color(1.00f, 0.76f, 0.16f),
                new Color(0.32f, 0.56f, 1.00f),
                new Color(1.00f, 0.20f, 0.30f),
                new Color(0.36f, 1.00f, 0.38f)
            };
            float[] upperPitches = { 16f, -8f, 22f, -12f, 10f, 4f };
            for (int i = 0; i < upperColors.Length; i++)
            {
                var spot = new SpotLight3D
                {
                    Name = $"DiscoUpperBeam_{i}",
                    Position = Vector3.Zero,
                    RotationDegrees = new Vector3(upperPitches[i], i * (360f / upperColors.Length) + 18f, 0f),
                    LightColor = upperColors[i],
                    LightEnergy = 9.0f,
                    SpotRange = 17.0f,
                    SpotAngle = 13.0f,
                    SpotAngleAttenuation = 0.50f,
                    DistanceFadeEnabled = true,
                    DistanceFadeBegin = 22.0f,
                    DistanceFadeLength = 8.0f,
                    ShadowEnabled = false,
                    Visible = false
                };
                upperRig.AddChild(spot);
            }

            // Subtle central glow aura when active
            var centerGlow = new OmniLight3D
            {
                Name = "DiscoCenterGlow",
                Position = Vector3.Zero,
                LightColor = new Color(0.85f, 0.70f, 1.0f),
                LightEnergy = 2.1f,
                OmniRange = 5.2f,
                ShadowEnabled = false,
                Visible = false
            };
            pivot.AddChild(centerGlow);
        }

        // =====================================================================
        // 16. CLASSIC OFFICE PROPS (Water Cooler, Filing Cabinet, Whiteboard,
        //     Greenbar Paper Boxes, Office Coffee Station)
        // =====================================================================
        private static void BuildWaterCooler(Node3D vis, DeviceMaterialPalette p)
        {
            var matBody = DeviceMaterialPalette.MakeLit(new Color(0.84f, 0.81f, 0.74f), null, 0.08f, 0.55f);
            var matFrontInset = DeviceMaterialPalette.MakeLit(new Color(0.76f, 0.73f, 0.66f), null, 0.10f, 0.45f);
            var matCupTube = DeviceMaterialPalette.MakeLit(new Color(0.92f, 0.92f, 0.90f), null, 0.05f, 0.65f);
            var matRed = DeviceMaterialPalette.MakeLit(new Color(0.82f, 0.16f, 0.14f), null, 0.05f, 0.70f);
            var matBlue = DeviceMaterialPalette.MakeLit(new Color(0.16f, 0.46f, 0.88f), null, 0.05f, 0.70f);
            var matWaterJug = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.45f, 0.78f, 0.96f, 0.46f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.08f,
                Metallic = 0.06f
            };
            var matWaterFill = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.28f, 0.68f, 0.92f, 0.62f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.12f,
                Metallic = 0.02f
            };

            // Lower cabinet & rubber feet
            CreateBox("CoolerBase", vis, new Vector3(0f, 0.03f, 0f), new Vector3(0.36f, 0.06f, 0.36f), p.Charcoal);
            CreateBox("CoolerCabinet", vis, new Vector3(0f, 0.52f, 0f), new Vector3(0.34f, 0.92f, 0.34f), matBody);
            // Front upper dispenser alcove
            CreateBox("DispenserRecess", vis, new Vector3(0f, 0.78f, 0.155f), new Vector3(0.24f, 0.24f, 0.04f), matFrontInset);
            CreateBox("DripTray", vis, new Vector3(0f, 0.66f, 0.18f), new Vector3(0.24f, 0.028f, 0.07f), p.Charcoal);
            CreateBox("DripGrate", vis, new Vector3(0f, 0.676f, 0.18f), new Vector3(0.21f, 0.008f, 0.05f), p.Aluminum);
            // Hot (red) & Cold (blue) spigots
            CreateBox("HotSpigot", vis, new Vector3(-0.055f, 0.84f, 0.185f), new Vector3(0.028f, 0.042f, 0.045f), matRed);
            CreateBox("ColdSpigot", vis, new Vector3(0.055f, 0.84f, 0.185f), new Vector3(0.028f, 0.042f, 0.045f), matBlue);
            // Side paper cup dispenser tube
            CreateCyl("CupTube", vis, new Vector3(0.20f, 0.72f, 0.02f), 0.034f, 0.38f, matCupTube);
            CreateCyl("CupCap", vis, new Vector3(0.20f, 0.915f, 0.02f), 0.038f, 0.018f, p.Charcoal);
            // Collar & 5-gallon translucent water bottle
            CreateCyl("BottleCollar", vis, new Vector3(0f, 1.00f, 0f), 0.11f, 0.05f, p.Aluminum);
            CreateCyl("BottleNeck", vis, new Vector3(0f, 1.045f, 0f), 0.055f, 0.06f, matWaterJug);
            CreateCyl("WaterInside", vis, new Vector3(0f, 1.20f, 0f), 0.122f, 0.24f, matWaterFill);
            CreateCyl("BottleBody", vis, new Vector3(0f, 1.26f, 0f), 0.132f, 0.38f, matWaterJug);
            CreateCyl("BottleRim", vis, new Vector3(0f, 1.455f, 0f), 0.124f, 0.018f, matWaterJug);
        }

        private static void BuildFilingCabinet(Node3D vis, DeviceMaterialPalette p)
        {
            var matSteel = DeviceMaterialPalette.MakeLit(new Color(0.52f, 0.54f, 0.50f), null, 0.28f, 0.42f);
            var matDrawer = DeviceMaterialPalette.MakeLit(new Color(0.56f, 0.58f, 0.54f), null, 0.25f, 0.45f);
            var matBrass = DeviceMaterialPalette.MakeLit(new Color(0.78f, 0.66f, 0.34f), null, 0.70f, 0.68f);
            var matPaper = DeviceMaterialPalette.MakeLit(new Color(0.94f, 0.93f, 0.88f), null, 0.02f, 0.25f);

            // Outer heavy steel body
            CreateBox("CabinetBody", vis, new Vector3(0f, 0.67f, -0.01f), new Vector3(0.46f, 1.34f, 0.60f), matSteel);
            CreateBox("CabinetKick", vis, new Vector3(0f, 0.025f, 0.005f), new Vector3(0.45f, 0.05f, 0.58f), p.Charcoal);

            // 4 stacked vertical drawers with chrome pulls & brass index holders
            for (int i = 0; i < 4; i++)
            {
                float cy = 0.20f + i * 0.31f;
                CreateBox($"Drawer_{i}", vis, new Vector3(0f, cy, 0.295f), new Vector3(0.42f, 0.285f, 0.024f), matDrawer);
                // Label frame + white index card
                CreateBox($"LabelFrame_{i}", vis, new Vector3(0f, cy + 0.065f, 0.310f), new Vector3(0.11f, 0.052f, 0.008f), matBrass);
                CreateBox($"LabelCard_{i}", vis, new Vector3(0f, cy + 0.065f, 0.314f), new Vector3(0.092f, 0.036f, 0.004f), matPaper);
                // Chrome handle pull
                CreateBox($"HandleL_{i}", vis, new Vector3(-0.055f, cy - 0.025f, 0.318f), new Vector3(0.014f, 0.018f, 0.024f), p.Aluminum);
                CreateBox($"HandleR_{i}", vis, new Vector3(0.055f, cy - 0.025f, 0.318f), new Vector3(0.014f, 0.018f, 0.024f), p.Aluminum);
                CreateBox($"HandleBar_{i}", vis, new Vector3(0f, cy - 0.025f, 0.328f), new Vector3(0.124f, 0.016f, 0.012f), p.Aluminum);
            }
            // Top-right cylinder lock
            CreateCyl("TopLock", vis, new Vector3(0.175f, 1.295f, 0.305f), 0.012f, 0.016f, p.Aluminum, new Vector3(90f, 0f, 0f));
        }

        private static void BuildWhiteboard(Node3D vis, DeviceMaterialPalette p)
        {
            var matBoard = DeviceMaterialPalette.MakeLit(new Color(0.94f, 0.95f, 0.96f), null, 0.04f, 0.82f);
            var matBlueInk = DeviceMaterialPalette.MakeLit(new Color(0.14f, 0.36f, 0.82f), null, 0.0f, 0.40f);
            var matRedInk = DeviceMaterialPalette.MakeLit(new Color(0.82f, 0.18f, 0.18f), null, 0.0f, 0.40f);
            var matGreenInk = DeviceMaterialPalette.MakeLit(new Color(0.14f, 0.62f, 0.28f), null, 0.0f, 0.40f);

            const float cy = 1.48f;
            const float bw = 1.56f;
            const float bh = 1.04f;
            // Backing & aluminum perimeter frame (mounted at eye height, back flush at Z=-0.045)
            CreateBox("BoardBack", vis, new Vector3(0f, cy, -0.022f), new Vector3(bw, bh, 0.030f), matBoard);
            CreateBox("FrameTop", vis, new Vector3(0f, cy + bh * 0.5f, -0.016f), new Vector3(bw + 0.04f, 0.032f, 0.042f), p.Aluminum);
            CreateBox("FrameBot", vis, new Vector3(0f, cy - bh * 0.5f, -0.016f), new Vector3(bw + 0.04f, 0.032f, 0.042f), p.Aluminum);
            CreateBox("FrameL", vis, new Vector3(-bw * 0.5f, cy, -0.016f), new Vector3(0.032f, bh + 0.032f, 0.042f), p.Aluminum);
            CreateBox("FrameR", vis, new Vector3(bw * 0.5f, cy, -0.016f), new Vector3(0.032f, bh + 0.032f, 0.042f), p.Aluminum);
            // Marker tray + 3 markers + felt eraser
            CreateBox("MarkerTray", vis, new Vector3(0f, cy - bh * 0.5f - 0.018f, 0.028f), new Vector3(0.86f, 0.016f, 0.068f), p.Aluminum);
            CreateCyl("MarkerBlue", vis, new Vector3(-0.24f, cy - bh * 0.5f - 0.002f, 0.032f), 0.008f, 0.12f, matBlueInk, new Vector3(0f, 0f, 90f));
            CreateCyl("MarkerRed", vis, new Vector3(-0.08f, cy - bh * 0.5f - 0.002f, 0.032f), 0.008f, 0.12f, matRedInk, new Vector3(0f, 0f, 90f));
            CreateCyl("MarkerGreen", vis, new Vector3(0.08f, cy - bh * 0.5f - 0.002f, 0.032f), 0.008f, 0.12f, matGreenInk, new Vector3(0f, 0f, 90f));
            CreateBox("Eraser", vis, new Vector3(0.28f, cy - bh * 0.5f + 0.006f, 0.032f), new Vector3(0.11f, 0.032f, 0.042f), p.Charcoal);

            // Stylized dry-erase mainframe diagram strokes on board face
            CreateBox("DiagramTitle", vis, new Vector3(-0.32f, cy + 0.34f, -0.005f), new Vector3(0.62f, 0.016f, 0.002f), matBlueInk);
            CreateBox("DiagramBox1", vis, new Vector3(-0.36f, cy + 0.08f, -0.005f), new Vector3(0.32f, 0.18f, 0.002f), matBlueInk);
            CreateBox("DiagramBox1In", vis, new Vector3(-0.36f, cy + 0.08f, -0.004f), new Vector3(0.29f, 0.15f, 0.002f), matBoard);
            CreateBox("DiagramArrow", vis, new Vector3(-0.05f, cy + 0.08f, -0.005f), new Vector3(0.26f, 0.014f, 0.002f), matRedInk);
            CreateBox("DiagramBox2", vis, new Vector3(0.28f, cy + 0.08f, -0.005f), new Vector3(0.34f, 0.18f, 0.002f), matGreenInk);
            CreateBox("DiagramBox2In", vis, new Vector3(0.28f, cy + 0.08f, -0.004f), new Vector3(0.31f, 0.15f, 0.002f), matBoard);
            CreateBox("DiagramNotes1", vis, new Vector3(-0.18f, cy - 0.18f, -0.005f), new Vector3(0.84f, 0.012f, 0.002f), p.Charcoal);
            CreateBox("DiagramNotes2", vis, new Vector3(-0.26f, cy - 0.28f, -0.005f), new Vector3(0.68f, 0.012f, 0.002f), matRedInk);
        }

        private static void BuildPaperBoxes(Node3D vis, DeviceMaterialPalette p)
        {
            var matCardboard = DeviceMaterialPalette.MakeLit(new Color(0.70f, 0.56f, 0.39f), null, 0.02f, 0.18f);
            var matCardboardDark = DeviceMaterialPalette.MakeLit(new Color(0.58f, 0.45f, 0.30f), null, 0.02f, 0.16f);
            var matLabel = DeviceMaterialPalette.MakeLit(new Color(0.92f, 0.94f, 0.96f), null, 0.02f, 0.30f);
            var matStripe = DeviceMaterialPalette.MakeLit(new Color(0.16f, 0.42f, 0.72f), null, 0.05f, 0.35f);
            var matGreenbar = DeviceMaterialPalette.MakeLit(new Color(0.86f, 0.94f, 0.86f), null, 0.02f, 0.25f);

            void AddCarton(string name, Vector3 pos, float yawDeg, bool openTop)
            {
                var box = new Node3D { Name = name, Position = pos, RotationDegrees = new Vector3(0f, yawDeg, 0f) };
                vis.AddChild(box);
                CreateBox("Body", box, Vector3.Zero, new Vector3(0.40f, 0.28f, 0.30f), matCardboard);
                CreateBox("Tape", box, new Vector3(0f, 0.141f, 0f), new Vector3(0.402f, 0.004f, 0.05f), matCardboardDark);
                CreateBox("Label", box, new Vector3(0f, 0.02f, 0.152f), new Vector3(0.20f, 0.11f, 0.004f), matLabel);
                CreateBox("LabelBar", box, new Vector3(0f, 0.055f, 0.155f), new Vector3(0.18f, 0.025f, 0.003f), matStripe);
                if (openTop)
                {
                    CreateBox("PaperStack", box, new Vector3(0f, 0.155f, 0f), new Vector3(0.36f, 0.045f, 0.26f), matGreenbar);
                    CreateBox("FlapL", box, new Vector3(-0.21f, 0.17f, 0f), new Vector3(0.014f, 0.11f, 0.29f), matCardboardDark, new Vector3(0f, 0f, 22f));
                    CreateBox("FlapR", box, new Vector3(0.21f, 0.17f, 0f), new Vector3(0.014f, 0.11f, 0.29f), matCardboardDark, new Vector3(0f, 0f, -22f));
                }
            }

            // Bottom row (4 boxes), middle stack (2 boxes), top open supply box
            AddCarton("Box_BL", new Vector3(-0.22f, 0.14f, -0.15f), 2f, false);
            AddCarton("Box_BR", new Vector3(0.22f, 0.14f, -0.15f), -3f, false);
            AddCarton("Box_FL", new Vector3(-0.22f, 0.14f, 0.17f), -1f, false);
            AddCarton("Box_FR", new Vector3(0.22f, 0.14f, 0.17f), 4f, false);
            AddCarton("Box_ML", new Vector3(-0.21f, 0.42f, -0.02f), 3f, false);
            AddCarton("Box_MR", new Vector3(0.22f, 0.42f, 0.01f), -2f, false);
            AddCarton("Box_Top", new Vector3(-0.18f, 0.70f, 0.0f), -5f, openTop: true);
        }

        private static void BuildCoffeeStation(Node3D vis, DeviceMaterialPalette p)
        {
            var matWood = DeviceMaterialPalette.MakeLit(new Color(0.46f, 0.30f, 0.19f), null, 0.06f, 0.45f);
            var matCounter = DeviceMaterialPalette.MakeLit(new Color(0.84f, 0.82f, 0.78f), null, 0.05f, 0.65f);
            var matSteel = DeviceMaterialPalette.MakeLit(new Color(0.76f, 0.78f, 0.80f), null, 0.72f, 0.68f);
            var matCoffee = DeviceMaterialPalette.MakeLit(new Color(0.10f, 0.05f, 0.02f), null, 0.05f, 0.85f);
            var matGlass = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.82f, 0.88f, 0.90f, 0.35f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.08f,
                Metallic = 0.10f
            };
            var matMugWhite = DeviceMaterialPalette.MakeLit(new Color(0.94f, 0.93f, 0.90f), null, 0.04f, 0.75f);
            var matMugBlue = DeviceMaterialPalette.MakeLit(new Color(0.18f, 0.42f, 0.76f), null, 0.04f, 0.75f);
            var matRedCan = DeviceMaterialPalette.MakeLit(new Color(0.76f, 0.18f, 0.16f), null, 0.12f, 0.55f);

            // Breakroom credenza cabinet & countertop
            CreateBox("CredenzaBase", vis, new Vector3(0f, 0.41f, 0f), new Vector3(1.20f, 0.82f, 0.56f), matWood);
            CreateBox("CredenzaKick", vis, new Vector3(0f, 0.03f, 0.01f), new Vector3(1.16f, 0.06f, 0.52f), p.Charcoal);
            CreateBox("CredenzaDoorL", vis, new Vector3(-0.29f, 0.44f, 0.285f), new Vector3(0.55f, 0.68f, 0.016f), matWood);
            CreateBox("CredenzaDoorR", vis, new Vector3(0.29f, 0.44f, 0.285f), new Vector3(0.55f, 0.68f, 0.016f), matWood);
            CreateBox("DoorPullL", vis, new Vector3(-0.05f, 0.56f, 0.302f), new Vector3(0.016f, 0.09f, 0.018f), p.Aluminum);
            CreateBox("DoorPullR", vis, new Vector3(0.05f, 0.56f, 0.302f), new Vector3(0.016f, 0.09f, 0.018f), p.Aluminum);
            CreateBox("CounterTop", vis, new Vector3(0f, 0.84f, 0.01f), new Vector3(1.26f, 0.042f, 0.62f), matCounter);

            // Commercial Bunn-style dual-burner coffee brewer on left
            CreateBox("BrewerBase", vis, new Vector3(-0.34f, 0.89f, -0.02f), new Vector3(0.36f, 0.055f, 0.34f), p.Charcoal);
            CreateBox("BrewerBack", vis, new Vector3(-0.34f, 1.07f, -0.14f), new Vector3(0.22f, 0.34f, 0.12f), matSteel);
            CreateBox("BrewerHead", vis, new Vector3(-0.34f, 1.22f, -0.01f), new Vector3(0.22f, 0.085f, 0.28f), p.Charcoal);
            CreateCyl("FilterBasket", vis, new Vector3(-0.34f, 1.145f, 0.05f), 0.068f, 0.065f, p.Charcoal);
            // Glass carafe with brewed coffee
            CreateCyl("CoffeeLiquid", vis, new Vector3(-0.34f, 0.965f, 0.05f), 0.068f, 0.09f, matCoffee);
            CreateCyl("CarafeGlass", vis, new Vector3(-0.34f, 0.995f, 0.05f), 0.074f, 0.155f, matGlass);
            CreateCyl("CarafeLid", vis, new Vector3(-0.34f, 1.078f, 0.05f), 0.058f, 0.018f, p.Charcoal);
            // Power indicator LED
            CreateBox("BrewerSwitchLed", vis, new Vector3(-0.26f, 0.90f, 0.152f), new Vector3(0.022f, 0.014f, 0.006f), DeviceMaterialPalette.MakeEmissive(new Color(0.95f, 0.45f, 0.12f), new Color(1.0f, 0.52f, 0.15f), 1.8f));

            // Coffee tin, sugar/creamer canisters, & ceramic mugs on right
            CreateCyl("CoffeeCan", vis, new Vector3(0.06f, 0.945f, -0.10f), 0.065f, 0.17f, matRedCan);
            CreateCyl("CoffeeCanLid", vis, new Vector3(0.06f, 1.032f, -0.10f), 0.068f, 0.012f, p.Charcoal);
            CreateCyl("SugarCan", vis, new Vector3(0.22f, 0.925f, -0.12f), 0.045f, 0.13f, matMugWhite);
            CreateCyl("CreamerCan", vis, new Vector3(0.34f, 0.925f, -0.12f), 0.045f, 0.13f, matMugBlue);
            CreateCyl("Mug1", vis, new Vector3(0.18f, 0.908f, 0.12f), 0.038f, 0.092f, matMugWhite);
            CreateCyl("Mug2", vis, new Vector3(0.30f, 0.908f, 0.14f), 0.038f, 0.092f, matMugBlue);
            CreateCyl("Mug3", vis, new Vector3(0.42f, 0.908f, 0.10f), 0.038f, 0.092f, matMugWhite);
            CreateBox("NapkinStack", vis, new Vector3(0.46f, 0.89f, -0.08f), new Vector3(0.12f, 0.055f, 0.12f), matMugWhite);
        }

        private static void BuildBookshelf(Node3D vis, DeviceMaterialPalette p)
        {
            var matBlue = DeviceMaterialPalette.MakeLit(new Color(0.14f, 0.36f, 0.68f), null, 0.04f, 0.38f);
            var matYellow = DeviceMaterialPalette.MakeLit(new Color(0.84f, 0.68f, 0.18f), null, 0.04f, 0.38f);
            var matCream = DeviceMaterialPalette.MakeLit(new Color(0.90f, 0.88f, 0.80f), null, 0.02f, 0.32f);
            var matRed = DeviceMaterialPalette.MakeLit(new Color(0.72f, 0.14f, 0.16f), null, 0.04f, 0.40f);
            var matGreen = DeviceMaterialPalette.MakeLit(new Color(0.18f, 0.50f, 0.30f), null, 0.04f, 0.38f);

            // Tall 3-tier steel IBM reference manual binder rack (back flush at Z = -0.19)
            CreateBox("RackPostL", vis, new Vector3(-0.62f, 0.78f, 0f), new Vector3(0.04f, 1.56f, 0.36f), p.Charcoal);
            CreateBox("RackPostR", vis, new Vector3(0.62f, 0.78f, 0f), new Vector3(0.04f, 1.56f, 0.36f), p.Charcoal);
            CreateBox("RackBack", vis, new Vector3(0f, 0.78f, -0.17f), new Vector3(1.24f, 1.54f, 0.02f), p.Charcoal);
            CreateBox("RackTopCap", vis, new Vector3(0f, 1.555f, 0f), new Vector3(1.28f, 0.025f, 0.38f), p.Charcoal);

            StandardMaterial3D[] binderColors = { matBlue, matYellow, matCream, matBlue, matGreen, matRed, matBlue };
            for (int shelf = 0; shelf < 3; shelf++)
            {
                float sy = 0.24f + shelf * 0.44f;
                CreateBox($"ManualShelf_{shelf}", vis, new Vector3(0f, sy, 0f), new Vector3(1.22f, 0.025f, 0.34f), p.Aluminum);
                for (int b = 0; b < 14; b++)
                {
                    float bx = -0.54f + b * 0.082f;
                    float bh = 0.28f + ((b + shelf) % 3) * 0.025f;
                    var mat = binderColors[(shelf * 5 + b) % binderColors.Length];
                    CreateBox($"ManualBinder_{shelf}_{b}", vis, new Vector3(bx, sy + bh * 0.5f + 0.012f, 0.01f), new Vector3(0.058f, bh, 0.25f), mat);
                    CreateBox($"BinderLabel_{shelf}_{b}", vis, new Vector3(bx, sy + bh * 0.72f, 0.138f), new Vector3(0.036f, 0.055f, 0.004f), matCream);
                }
            }
        }

        private static void BuildConferenceTable(Node3D vis, DeviceMaterialPalette p)
        {
            var matWalnut = DeviceMaterialPalette.MakeLit(new Color(0.36f, 0.21f, 0.12f), null, 0.08f, 0.68f);
            var matWalnutEdge = DeviceMaterialPalette.MakeLit(new Color(0.24f, 0.13f, 0.07f), null, 0.06f, 0.52f);
            var matLeather = DeviceMaterialPalette.MakeLit(new Color(0.34f, 0.13f, 0.12f), null, 0.06f, 0.56f); // Executive oxblood leather
            var matLeatherHi = DeviceMaterialPalette.MakeLit(new Color(0.40f, 0.16f, 0.15f), null, 0.05f, 0.62f);
            var matChrome = DeviceMaterialPalette.MakeLit(new Color(0.84f, 0.86f, 0.90f), null, 0.92f, 0.88f);
            var matPaper = DeviceMaterialPalette.MakeLit(new Color(0.95f, 0.94f, 0.86f), null, 0.02f, 0.25f);
            var matYellowPad = DeviceMaterialPalette.MakeLit(new Color(0.96f, 0.90f, 0.52f), null, 0.02f, 0.25f);

            // Large walnut conference tabletop (2.76m x 1.12m) with chamfered edge trim
            CreateBox("TableTop", vis, new Vector3(0f, 0.745f, 0f), new Vector3(2.76f, 0.052f, 1.12f), matWalnut);
            CreateBox("TableApron", vis, new Vector3(0f, 0.708f, 0f), new Vector3(2.68f, 0.028f, 1.04f), matWalnutEdge);

            // Twin architectural pedestal bases + brushed chrome stretcher bar
            foreach (float px in new[] { -0.88f, 0.88f })
            {
                CreateBox($"PedestalCol_{px:0.0}", vis, new Vector3(px, 0.36f, 0f), new Vector3(0.24f, 0.66f, 0.54f), matWalnutEdge);
                CreateBox($"PedestalFoot_{px:0.0}", vis, new Vector3(px, 0.025f, 0f), new Vector3(0.32f, 0.05f, 0.76f), p.Charcoal);
                CreateBox($"PedestalTrim_{px:0.0}", vis, new Vector3(px, 0.052f, 0f), new Vector3(0.28f, 0.012f, 0.72f), matChrome);
            }
            CreateBox("StretcherBar", vis, new Vector3(0f, 0.22f, 0f), new Vector3(1.66f, 0.045f, 0.06f), matChrome);

            // Center tabletop conference speakerphone, brass power grommet, and legal pads
            CreateBox("PowerGrommet", vis, new Vector3(0f, 0.774f, 0f), new Vector3(0.30f, 0.008f, 0.12f), p.Charcoal);
            CreateBox("SpeakerPhoneBase", vis, new Vector3(0.24f, 0.786f, 0f), new Vector3(0.20f, 0.026f, 0.18f), p.Charcoal);
            CreateBox("SpeakerPhoneGrille", vis, new Vector3(0.24f, 0.801f, -0.02f), new Vector3(0.14f, 0.006f, 0.09f), p.Aluminum);
            CreateBox("LegalPad1", vis, new Vector3(-0.76f, 0.775f, 0.32f), new Vector3(0.22f, 0.008f, 0.28f), matYellowPad, new Vector3(0f, 6f, 0f));
            CreateBox("LegalPad2", vis, new Vector3(0.72f, 0.775f, -0.32f), new Vector3(0.22f, 0.008f, 0.28f), matPaper, new Vector3(0f, -8f, 0f));
            CreateCyl("ConfMug1", vis, new Vector3(-0.54f, 0.815f, 0.28f), 0.036f, 0.088f, matPaper);
            CreateCyl("ConfMug2", vis, new Vector3(0.95f, 0.815f, -0.26f), 0.036f, 0.088f, p.IbmBlue);

            // Helper to build a plush executive swivel armchair (local +Z faces the table)
            void AddComfyChair(string name, Vector3 pos, float yawDeg)
            {
                var ch = new Node3D { Name = name, Position = pos, RotationDegrees = new Vector3(0f, yawDeg, 0f) };
                vis.AddChild(ch);

                // 5-star chrome caster base & pneumatic cylinder
                CreateCyl("LiftCol", ch, new Vector3(0f, 0.25f, 0f), 0.028f, 0.34f, matChrome);
                for (int leg = 0; leg < 5; leg++)
                {
                    float ang = leg * 72f;
                    var arm = new Node3D { Position = new Vector3(0f, 0.065f, 0f), RotationDegrees = new Vector3(0f, ang, 0f) };
                    ch.AddChild(arm);
                    CreateBox($"Leg_{leg}", arm, new Vector3(0f, 0f, 0.14f), new Vector3(0.034f, 0.024f, 0.28f), matChrome);
                    CreateCyl($"Caster_{leg}", arm, new Vector3(0f, -0.032f, 0.26f), 0.026f, 0.032f, p.Charcoal, new Vector3(0f, 0f, 90f));
                }

                // Thick plush seat cushion + rounded front waterfall bolster
                CreateBox("SeatBase", ch, new Vector3(0f, 0.43f, 0.01f), new Vector3(0.50f, 0.04f, 0.48f), p.Charcoal);
                CreateBox("SeatCushion", ch, new Vector3(0f, 0.485f, 0.02f), new Vector3(0.52f, 0.095f, 0.50f), matLeather);
                CreateCyl("SeatFrontBolster", ch, new Vector3(0f, 0.485f, 0.265f), 0.048f, 0.50f, matLeatherHi, new Vector3(0f, 0f, 90f));

                // High-back ergonomic cushioned backrest + lumbar & headrest bolsters
                CreateBox("BackSpine", ch, new Vector3(0f, 0.72f, -0.23f), new Vector3(0.10f, 0.48f, 0.04f), p.Charcoal, new Vector3(-8f, 0f, 0f));
                CreateBox("BackCushion", ch, new Vector3(0f, 0.79f, -0.20f), new Vector3(0.49f, 0.54f, 0.10f), matLeather, new Vector3(-8f, 0f, 0f));
                CreateCyl("LumbarPad", ch, new Vector3(0f, 0.62f, -0.155f), 0.045f, 0.46f, matLeatherHi, new Vector3(0f, 0f, 90f));
                CreateCyl("HeadrestPad", ch, new Vector3(0f, 1.045f, -0.235f), 0.052f, 0.44f, matLeatherHi, new Vector3(0f, 0f, 90f));

                // Brushed chrome armrest loops + padded leather arm caps
                foreach (float sx in new[] { -0.275f, 0.275f })
                {
                    CreateBox($"ArmPostF_{sx:0.0}", ch, new Vector3(sx, 0.565f, 0.11f), new Vector3(0.024f, 0.20f, 0.028f), matChrome);
                    CreateBox($"ArmPostB_{sx:0.0}", ch, new Vector3(sx, 0.565f, -0.14f), new Vector3(0.024f, 0.20f, 0.028f), matChrome);
                    CreateBox($"ArmPad_{sx:0.0}", ch, new Vector3(sx, 0.675f, -0.01f), new Vector3(0.068f, 0.042f, 0.36f), matLeatherHi);
                }
            }

            // 3 chairs along North side (facing +Z), 3 along South side (facing -Z), 2 head chairs (East/West)
            AddComfyChair("Chair_N1", new Vector3(-0.84f, 0f, -0.68f), 4f);
            AddComfyChair("Chair_N2", new Vector3(0.00f, 0f, -0.70f), -2f);
            AddComfyChair("Chair_N3", new Vector3(0.84f, 0f, -0.68f), -6f);

            AddComfyChair("Chair_S1", new Vector3(-0.84f, 0f, 0.68f), 176f);
            AddComfyChair("Chair_S2", new Vector3(0.00f, 0f, 0.70f), 183f);
            AddComfyChair("Chair_S3", new Vector3(0.84f, 0f, 0.68f), 174f);

            AddComfyChair("Chair_W", new Vector3(-1.46f, 0f, 0.0f), 92f);
            AddComfyChair("Chair_E", new Vector3(1.46f, 0f, 0.0f), -88f);
        }

        // =====================================================================
        // 17. IBM NJE/RJE COMMUNICATIONS CONSOLE STATION (HIGH-DETAIL)
        //     Sculpted CRT + KeycapBatch keyboard + IBM 3865 Modem Controller +
        //     Desktop JCL Card Hopper + Detailed Tabletop Greenbar Printer + Chair
        // =====================================================================
        private static void BuildNjeRjeStation(Node3D vis, DeviceMaterialPalette p)
        {
            var matDeskTop  = DeviceMaterialPalette.MakeLit(new Color(0.76f, 0.72f, 0.65f), null, 0.08f, 0.44f);
            var matDeskTrim = DeviceMaterialPalette.MakeLit(new Color(0.16f, 0.17f, 0.19f), null, 0.15f, 0.35f);
            var matSteel    = DeviceMaterialPalette.MakeLit(new Color(0.24f, 0.27f, 0.31f), null, 0.55f, 0.48f);
            var matChrome   = DeviceMaterialPalette.MakeLit(new Color(0.84f, 0.87f, 0.90f), null, 0.94f, 0.88f);
            var matIbmBlue  = DeviceMaterialPalette.MakeLit(new Color(0.12f, 0.36f, 0.64f), null, 0.22f, 0.56f);
            var matRubber   = DeviceMaterialPalette.MakeLit(new Color(0.10f, 0.10f, 0.11f), null, 0.04f, 0.22f);
            var matCrtGlass = DeviceMaterialPalette.MakeEmissive(
                new Color(0.02f, 0.09f, 0.05f),
                new Color(0.06f, 0.26f, 0.14f),
                0.55f);

            // --- 1. WIDENED TELECOM OPERATOR DESK (2.06m x 0.84m, top at y = 0.74m) ---
            CreateBox("DeskTop", vis, new Vector3(0f, 0.725f, 0f), new Vector3(2.06f, 0.034f, 0.84f), matDeskTop);
            // Dark rubber T-molding edge trim around desktop
            CreateBox("DeskTrimF", vis, new Vector3(0f, 0.725f,  0.422f), new Vector3(2.066f, 0.036f, 0.008f), matDeskTrim);
            CreateBox("DeskTrimB", vis, new Vector3(0f, 0.725f, -0.422f), new Vector3(2.066f, 0.036f, 0.008f), matDeskTrim);
            CreateBox("DeskTrimL", vis, new Vector3(-1.032f, 0.725f, 0f), new Vector3(0.008f, 0.036f, 0.844f), matDeskTrim);
            CreateBox("DeskTrimR", vis, new Vector3( 1.032f, 0.725f, 0f), new Vector3(0.008f, 0.036f, 0.844f), matDeskTrim);
            // Steel frame, modesty panel, legs & chrome leveling glides
            CreateBox("DeskModesty", vis, new Vector3(0f, 0.46f, -0.365f), new Vector3(1.94f, 0.48f, 0.026f), matSteel);
            foreach (float lx in new[] { -0.97f, 0.97f })
            {
                CreateBox($"DeskLeg_{lx:0.0}", vis, new Vector3(lx, 0.36f, 0f), new Vector3(0.044f, 0.70f, 0.76f), matSteel);
                foreach (float lz in new[] { -0.33f, 0.33f })
                    CreateCyl($"DeskGlide_{lx:0.0}_{lz:0.0}", vis, new Vector3(lx, 0.010f, lz), 0.020f, 0.020f, matChrome);
            }
            // Left 2-drawer steel pedestal with brushed aluminum pulls & lock cylinder
            CreateBox("DeskPedestal", vis, new Vector3(-0.74f, 0.38f, 0.01f), new Vector3(0.38f, 0.64f, 0.68f), matSteel);
            CreateBox("DeskDrawer1", vis, new Vector3(-0.74f, 0.56f, 0.354f), new Vector3(0.34f, 0.145f, 0.016f), p.OffWhite);
            CreateBox("DeskDrawer2", vis, new Vector3(-0.74f, 0.34f, 0.354f), new Vector3(0.34f, 0.255f, 0.016f), p.OffWhite);
            CreateBox("DrawerPull1", vis, new Vector3(-0.74f, 0.575f, 0.368f), new Vector3(0.11f, 0.014f, 0.016f), matChrome);
            CreateBox("DrawerPull2", vis, new Vector3(-0.74f, 0.395f, 0.368f), new Vector3(0.11f, 0.014f, 0.016f), matChrome);
            CreateCyl("DrawerLock",  vis, new Vector3(-0.60f, 0.61f, 0.365f), 0.008f, 0.010f, matChrome, new Vector3(90f, 0f, 0f));
            // Under-desk greenbar fanfold paper supply shelf beneath the right-hand Proprinter XL
            CreateBox("PrtPaperShelf", vis, new Vector3(0.62f, 0.20f, -0.02f), new Vector3(0.64f, 0.026f, 0.44f), matSteel);
            CreateBox("PrtSupplyBox",  vis, new Vector3(0.62f, 0.29f, -0.02f), new Vector3(0.44f, 0.14f, 0.32f), p.Greenbar);
            // Rear desktop cable grommets
            CreateCyl("GrommetL", vis, new Vector3(-0.68f, 0.743f, -0.35f), 0.028f, 0.005f, matRubber);
            CreateCyl("GrommetR", vis, new Vector3( 0.56f, 0.743f, -0.35f), 0.028f, 0.005f, matRubber);

            // --- 2. LEFT: IBM 3865 / 3780 TELECOM MODEM & LINE CONTROLLER (x = -0.72m) ---
            var modem = new Node3D { Name = "ModemUnit", Position = new Vector3(-0.72f, 0.742f, -0.14f) };
            vis.AddChild(modem);
            // Rubber feet + stepped enclosure
            foreach (float fx in new[] { -0.19f, 0.19f })
                foreach (float fz in new[] { -0.16f, 0.16f })
                    CreateCyl($"ModemFoot_{fx:0.0}_{fz:0.0}", modem, new Vector3(fx, 0.006f, fz), 0.014f, 0.012f, matRubber);
            CreateBox("ModemBody",      modem, new Vector3(0f, 0.100f, 0f),      new Vector3(0.44f, 0.175f, 0.38f), p.OffWhite);
            CreateBox("ModemTopLid",    modem, new Vector3(0f, 0.192f, -0.01f),  new Vector3(0.42f, 0.016f, 0.35f), p.PebbleGrey);
            CreateBox("ModemBlueBand",  modem, new Vector3(0f, 0.170f, 0.191f),  new Vector3(0.435f, 0.032f, 0.008f), matIbmBlue);
            CreateBox("ModemFaceRecess",modem, new Vector3(0f, 0.088f, 0.189f),  new Vector3(0.405f, 0.125f, 0.010f), p.Charcoal);
            // Top cooling louvers
            for (int v = 0; v < 7; v++)
                CreateBox($"ModemVent_{v}", modem, new Vector3(-0.14f + v * 0.046f, 0.201f, -0.06f), new Vector3(0.022f, 0.003f, 0.14f), p.MatteBlack);
            // Slanted chrome-bezeled LED status bar (CARRIER / SYNC / TX / RX)
            string[] ledNames  = { "LedCarrier", "LedSync", "LedTx", "LedRx" };
            string[] ledLabels = { "CAR", "SYN", "TX", "RX" };
            for (int i = 0; i < 4; i++)
            {
                float lx = -0.145f + i * 0.056f;
                CreateBox($"LedBezel_{i}", modem, new Vector3(lx, 0.118f, 0.195f), new Vector3(0.032f, 0.024f, 0.006f), matChrome);
                CreateBox(ledNames[i],     modem, new Vector3(lx, 0.118f, 0.199f), new Vector3(0.024f, 0.017f, 0.005f), p.Charcoal);
                var lbl = new Label3D
                {
                    Name = $"LedLbl_{i}",
                    Text = ledLabels[i],
                    FontSize = 16,
                    PixelSize = 0.00036f,
                    Modulate = new Color(0.84f, 0.88f, 0.92f),
                    Position = new Vector3(lx, 0.096f, 0.197f)
                };
                modem.AddChild(lbl);
            }
            // Rotary baud-rate selector knob (2400 / 4800 / 9600 BPS) + toggle switches + power rocker
            CreateCyl("BaudDialBase", modem, new Vector3(0.088f, 0.108f, 0.198f), 0.020f, 0.010f, matChrome, new Vector3(90f, 0f, 0f));
            CreateCyl("BaudDialKnob", modem, new Vector3(0.088f, 0.108f, 0.208f), 0.015f, 0.016f, p.MatteBlack, new Vector3(90f, 0f, 0f));
            CreateBox("BaudPointer",  modem, new Vector3(0.088f, 0.116f, 0.217f), new Vector3(0.003f, 0.012f, 0.003f), p.OffWhite);
            CreateBox("SwTest",       modem, new Vector3(0.145f, 0.112f, 0.198f), new Vector3(0.016f, 0.024f, 0.014f), p.ButtonBlue);
            CreateBox("SwPower",      modem, new Vector3(0.178f, 0.112f, 0.198f), new Vector3(0.018f, 0.028f, 0.014f), p.ButtonRed);
            var modemBadge = new Label3D
            {
                Text = "IBM 3865  NJE/RJE MODEM",
                FontSize = 16,
                PixelSize = 0.00038f,
                Modulate = new Color(0.95f, 0.97f, 1.0f),
                Position = new Vector3(0f, 0.170f, 0.197f)
            };
            modem.AddChild(modemBadge);
            // Rear RS-232 telecom cable curving into grommet
            CreateCyl("ModemCable", modem, new Vector3(0.06f, 0.055f, -0.205f), 0.007f, 0.09f, matRubber, new Vector3(72f, 0f, 0f));

            // --- 3. FRONT-LEFT: DESKTOP JCL CARD READER / HOPPER (x = -0.72m, z = +0.23m) ---
            var hopper = new Node3D { Name = "DesktopCardHopper", Position = new Vector3(-0.72f, 0.742f, 0.23f) };
            vis.AddChild(hopper);
            CreateBox("HopperHousing",  hopper, new Vector3(0f, 0.038f, 0f),      new Vector3(0.32f, 0.072f, 0.19f), p.OffWhite);
            CreateBox("HopperBlueTrim", hopper, new Vector3(0f, 0.068f, 0.096f),  new Vector3(0.31f, 0.014f, 0.006f), matIbmBlue);
            CreateBox("HopperThroat",   hopper, new Vector3(-0.02f, 0.078f, -0.01f), new Vector3(0.21f, 0.028f, 0.115f), matChrome);
            CreateBox("HopperWell",     hopper, new Vector3(-0.02f, 0.082f, -0.01f), new Vector3(0.196f, 0.024f, 0.098f), p.MatteBlack);
            // Printed manila JCL punch-card deck + weighted stainless pressure plate
            CreateBox("JclCardDeck",    hopper, new Vector3(-0.02f, 0.106f, -0.01f), new Vector3(0.186f, 0.048f, 0.086f), p.PunchCardFaceManila);
            CreateBox("CardWeight",     hopper, new Vector3(-0.02f, 0.134f, -0.01f), new Vector3(0.165f, 0.008f, 0.065f), matChrome);
            // START (green) / STOP (red) / NPRO (blue) illuminated buttons
            CreateBox("BtnStart", hopper, new Vector3(0.122f, 0.080f, -0.045f), new Vector3(0.024f, 0.014f, 0.022f), p.ButtonGreen);
            CreateBox("BtnStop",  hopper, new Vector3(0.122f, 0.080f, -0.010f), new Vector3(0.024f, 0.014f, 0.022f), p.ButtonRed);
            CreateBox("BtnNpro",  hopper, new Vector3(0.122f, 0.080f,  0.025f), new Vector3(0.024f, 0.014f, 0.022f), p.ButtonBlue);

            // --- 4. CENTER: SCULPTED OPERATOR CRT CONSOLE & KEYCAPBATCH KEYBOARD (x = -0.14m) ---
            var crt = new Node3D { Name = "OperatorCrt", Position = new Vector3(-0.14f, 0.742f, -0.10f) };
            vis.AddChild(crt);
            // Swivel pedestal base
            CreateBox("CrtPedestal",    crt, new Vector3(0f, 0.018f, 0.01f),  new Vector3(0.32f, 0.032f, 0.30f), p.PebbleGrey);
            CreateCyl("CrtSwivelNeck",  crt, new Vector3(0f, 0.052f, 0.00f),  0.095f, 0.040f, p.Charcoal);
            // Main sculpted CRT front shell + tapered rear yoke housing + cooling vents
            CreateBox("CrtFrontShell",  crt, new Vector3(0f, 0.255f, 0.035f), new Vector3(0.43f, 0.365f, 0.24f), p.OffWhite);
            CreateBox("CrtRearTaper",   crt, new Vector3(0f, 0.250f, -0.125f),new Vector3(0.31f, 0.275f, 0.16f), p.OffWhite);
            CreateBox("CrtRearCap",     crt, new Vector3(0f, 0.245f, -0.215f),new Vector3(0.22f, 0.195f, 0.05f), p.PebbleGrey);
            for (int v = 0; v < 8; v++)
                CreateBox($"CrtVent_{v}", crt, new Vector3(-0.14f + v * 0.040f, 0.439f, -0.03f), new Vector3(0.018f, 0.004f, 0.14f), p.Charcoal);
            // Deep 4-sided charcoal bezel framing recessed phosphor glass screen
            CreateBox("CrtBezelTop",    crt, new Vector3(0f, 0.405f, 0.160f), new Vector3(0.40f, 0.042f, 0.024f), p.Charcoal);
            CreateBox("CrtBezelBot",    crt, new Vector3(0f, 0.102f, 0.160f), new Vector3(0.40f, 0.052f, 0.024f), p.Charcoal);
            CreateBox("CrtBezelL",      crt, new Vector3(-0.184f, 0.255f, 0.160f), new Vector3(0.032f, 0.265f, 0.024f), p.Charcoal);
            CreateBox("CrtBezelR",      crt, new Vector3( 0.184f, 0.255f, 0.160f), new Vector3(0.032f, 0.265f, 0.024f), p.Charcoal);
            CreateBox("CrtScreenBack",  crt, new Vector3(0f, 0.256f, 0.157f), new Vector3(0.342f, 0.264f, 0.004f), p.MatteBlack);
            // Real 80x24 Hi-DPI CRT QuadMesh (same shader & 3D direct-focus system as IBM 3278/3279 & DEC VT220)
            var crtQuad = new MeshInstance3D
            {
                Name = "CrtScreen",
                Mesh = new QuadMesh { Size = new Vector2(0.336f, 0.258f) },
                MaterialOverride = matCrtGlass,
                Position = new Vector3(0f, 0.256f, 0.161f)
            };
            crt.AddChild(crtQuad);
            // Lower bezel IBM badge + brightness/contrast rotary dials + power LED
            CreateBox("CrtBadge",       crt, new Vector3(-0.135f, 0.102f, 0.174f), new Vector3(0.068f, 0.022f, 0.004f), matIbmBlue);
            CreateCyl("CrtKnobBright",  crt, new Vector3( 0.115f, 0.102f, 0.176f), 0.011f, 0.012f, p.MatteBlack, new Vector3(90f, 0f, 0f));
            CreateCyl("CrtKnobContrast",crt, new Vector3( 0.146f, 0.102f, 0.176f), 0.011f, 0.012f, p.MatteBlack, new Vector3(90f, 0f, 0f));
            CreateBox("CrtPowerLed",    crt, new Vector3( 0.172f, 0.102f, 0.174f), new Vector3(0.010f, 0.010f, 0.004f), p.ButtonGreen);

            // Full sculpted KeycapBatch keyboard in front of CRT
            var kbd = new Node3D { Name = "ConsoleKeyboard", Position = new Vector3(-0.14f, 0.742f, 0.235f) };
            vis.AddChild(kbd);
            CreateBox("KbdCase",  kbd, new Vector3(0f, 0.020f, 0f),     new Vector3(0.455f, 0.036f, 0.178f), p.OffWhite);
            CreateBox("KbdSlope", kbd, new Vector3(0f, 0.036f, -0.005f),new Vector3(0.440f, 0.016f, 0.155f), p.PebbleGrey, new Vector3(8f, 0f, 0f));
            var kDeck = new Node3D { Position = new Vector3(0f, 0.044f, -0.004f), RotationDegrees = new Vector3(8f, 0f, 0f) };
            kbd.AddChild(kDeck);
            CreateBox("KbdWell", kDeck, new Vector3(0f, 0.001f, 0f), new Vector3(0.415f, 0.004f, 0.128f), p.MatteBlack);

            var matPearlKey = DeviceMaterialPalette.MakeLit(new Color(0.92f, 0.91f, 0.87f), null, 0.04f, 0.38f);
            var matPearlTop = DeviceMaterialPalette.MakeLit(new Color(0.97f, 0.96f, 0.93f), null, 0.03f, 0.44f);
            var matGreyKey  = DeviceMaterialPalette.MakeLit(new Color(0.62f, 0.61f, 0.58f), null, 0.05f, 0.36f);
            var matGreyTop  = DeviceMaterialPalette.MakeLit(new Color(0.72f, 0.71f, 0.68f), null, 0.04f, 0.42f);
            var pearlKeys = new KeycapBatch();
            var greyKeys  = new KeycapBatch();
            const float u = 0.0184f, kw = 0.0162f, kd = 0.0162f, kh = 0.0108f, ky = 0.003f;
            float kl = -0.192f;
            // Left 2x4 PF cluster
            for (int r = 0; r < 4; r++)
            {
                float kz = -0.040f + r * 0.020f;
                greyKeys.AddKey(new Vector3(kl, ky, kz), kw, kd, kh);
                greyKeys.AddKey(new Vector3(kl + u, ky, kz), kw, kd, kh);
            }
            // Center QWERTY + modifiers + spacebar
            float ql = kl + 2.65f * u;
            for (int c = 0; c < 13; c++)
                pearlKeys.AddKey(new Vector3(ql + c * u, ky, -0.040f), kw, kd, kh);
            greyKeys.AddKey(new Vector3(ql + 13.3f * u, ky, -0.040f), kw * 1.45f, kd, kh);

            greyKeys.AddKey(new Vector3(ql + 0.25f * u, ky, -0.020f), kw * 1.45f, kd, kh);
            for (int c = 0; c < 12; c++)
                pearlKeys.AddKey(new Vector3(ql + (1.50f + c) * u, ky, -0.020f), kw, kd, kh);
            greyKeys.AddKey(new Vector3(ql + 13.6f * u, ky, -0.020f), kw * 1.35f, kd, kh);

            greyKeys.AddKey(new Vector3(ql + 0.38f * u, ky, 0.000f), kw * 1.70f, kd, kh);
            for (int c = 0; c < 11; c++)
                pearlKeys.AddKey(new Vector3(ql + (1.80f + c) * u, ky, 0.000f), kw, kd, kh);
            greyKeys.AddKey(new Vector3(ql + 13.4f * u, ky, 0.000f), kw * 1.85f, kd, kh);

            greyKeys.AddKey(new Vector3(ql + 0.55f * u, ky, 0.020f), kw * 2.05f, kd, kh);
            for (int c = 0; c < 10; c++)
                pearlKeys.AddKey(new Vector3(ql + (2.15f + c) * u, ky, 0.020f), kw, kd, kh);
            greyKeys.AddKey(new Vector3(ql + 13.2f * u, ky, 0.020f), kw * 2.15f, kd, kh);

            greyKeys.AddKey(new Vector3(ql + 0.60f * u, ky, 0.040f), kw * 1.65f, kd, kh);
            pearlKeys.AddKey(new Vector3(ql + 6.90f * u, ky, 0.040f), u * 8.4f, kd * 0.95f, kh * 0.92f);
            greyKeys.AddKey(new Vector3(ql + 13.2f * u, ky, 0.040f), kw * 1.80f, kd, kh);

            // Right 3x4 numeric/command pad
            float nl = ql + 15.1f * u;
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 3; c++)
                    greyKeys.AddKey(new Vector3(nl + c * u, ky, -0.040f + r * 0.020f), kw, kd, kh);

            pearlKeys.Commit("NjeKbdPearl", kDeck, matPearlKey, matPearlTop);
            greyKeys.Commit("NjeKbdGrey",   kDeck, matGreyKey,  matGreyTop);
            // Coiled keyboard cord running to CRT
            for (int c = 0; c < 6; c++)
                CreateCyl($"KbdCoil_{c}", kbd, new Vector3(-0.12f, 0.018f, -0.105f - c * 0.014f), 0.009f, 0.009f, matRubber, new Vector3(90f, 0f, 0f));

            // --- 5. RIGHT: WIDE-CARRIAGE IBM PROPRINTER XL GREENBAR SYSOUT PRINTER (x = +0.62m) ---
            // Reuses the full high-detail 132-column IBM Proprinter XL unit (with animated DotMatrixPrintHead & GreenbarStack)
            var prtMount = new Node3D { Name = "TabletopProprinterXl", Position = new Vector3(0.62f, -0.020f, 0.02f) };
            vis.AddChild(prtMount);
            BuildProprinterXlUnit(prtMount, p);

            // --- 6. MATCHING OPERATOR SWIVEL CHAIR ---
            BuildOperatorChair(vis, new Vector3(-0.14f, 0f, 0.66f), p.Charcoal, p.OffWhite);
        }

        private static MeshInstance3D CreateBox(string name, Node3D parent, Vector3 pos, Vector3 size, StandardMaterial3D mat, Vector3 rotDeg)
        {
            var mi = CreateBox(name, parent, pos, size, mat);
            mi.RotationDegrees = rotDeg;
            return mi;
        }

        private static MeshInstance3D CreateCyl(string name, Node3D parent, Vector3 pos, float radius, float height, Material mat, Vector3? rotDeg = null)
        {
            var mi = new MeshInstance3D
            {
                Name = name,
                Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height, RadialSegments = 18 },
                MaterialOverride = mat,
                Position = pos
            };
            if (rotDeg.HasValue)
                mi.RotationDegrees = rotDeg.Value;
            parent.AddChild(mi);
            return mi;
        }
    }
}
