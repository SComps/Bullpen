using System;
using System.Collections.Generic;
using Godot;

namespace BullPen.Core
{
    public enum DeviceCategory
    {
        Terminal,
        HardcopyTerminal,
        Printer,
        CardEquipment,
        Partition,
        Lighting,
        OfficeProp
    }

    public enum DeviceModelType
    {
        Terminal3278,
        Terminal3279,
        Terminal3472,
        TerminalVt100,
        TerminalVt220,
        TerminalDasherD2,
        DecwriterIII,
        TeletypeAsr33,
        Printer1403,
        Printer3211,
        Printer3287,
        PrinterProprinterXl,
        Keypunch029,
        CardReader3505,
        PartitionWall120,
        PartitionWall180,
        PartitionWall240,
        PartitionWall300,
        PartitionWall180Glass,
        CubicleBay3Wall,
        CubicleBayLarge,
        CubicleBayXL,
        CubicleCorner2Wall,
        CubicleCornerLarge,
        WallSconce,
        DiscoBall,
        WaterCooler,
        FilingCabinet,
        Whiteboard,
        PaperBoxes,
        CoffeeStation,
        Bookshelf,
        ConferenceTable,
        NjeRjeStation
    }

    /// <summary>
    /// Local-space sub-box (in meters) for hollow/composite structures such as 2-wall or 3-wall cubicles.
    /// Local +X is right, Local +Z is front.
    /// </summary>
    public readonly struct FootprintPart
    {
        public readonly float LocalX;
        public readonly float LocalZ;
        public readonly float Width;
        public readonly float Depth;

        public FootprintPart(float localX, float localZ, float width, float depth)
        {
            LocalX = localX;
            LocalZ = localZ;
            Width = width;
            Depth = depth;
        }
    }

    public sealed class DeviceCatalogEntry
    {
        public DeviceModelType ModelType { get; init; }
        public string Key { get; init; } = "";
        public string DisplayName { get; init; } = "";
        public string ShortLabel { get; init; } = "";
        public DeviceCategory Category { get; init; }
        public float WidthMeters { get; init; }
        public float DepthMeters { get; init; }
        public float HeightMeters { get; init; }
        public float TeleportStandOffMeters { get; init; }
        public Color MapColor { get; init; }
        public string DefaultCuuPrefix { get; init; } = "";
        public string Description { get; init; } = "";
        /// <summary>
        /// Optional composite wall segments for hollow enclosures (e.g., 3-wall cubicle bays).
        /// When set, overlap checks, 3D colliders, and blueprint hit-testing use ONLY these wall segments,
        /// leaving the interior completely open for placing terminals, desks, and printers.
        /// </summary>
        public FootprintPart[] FootprintParts { get; init; }

        /// <summary>
        /// Clearance from perimeter room walls. Cubicle partitions and wall sconces attach flush (0m),
        /// while floor equipment keeps a 0.16m baseboard/cable clearance.
        /// </summary>
        public float WallMarginMeters =>
            (Category == DeviceCategory.Partition ||
             ModelType == DeviceModelType.WallSconce ||
             ModelType == DeviceModelType.Whiteboard ||
             ModelType == DeviceModelType.FilingCabinet ||
             ModelType == DeviceModelType.Bookshelf) ? 0.0f : 0.16f;

        public void GetWorldObbs(float cx, float cz, float yawDeg, List<Obb2D> dest, float customWidthMeters = 0f)
        {
            dest.Clear();
            if (FootprintParts == null || FootprintParts.Length == 0)
            {
                float w = (customWidthMeters > 0.15f && Category == DeviceCategory.Partition) ? customWidthMeters : WidthMeters;
                dest.Add(new Obb2D(cx, cz, w, DepthMeters, yawDeg));
                return;
            }
            Vector2 center = new Vector2(cx, cz);
            Vector2 right = Obb2D.GetLocalRightXZ(yawDeg);
            Vector2 fwd = Obb2D.GetForwardXZ(yawDeg);
            for (int i = 0; i < FootprintParts.Length; i++)
            {
                var p = FootprintParts[i];
                Vector2 wc = center + right * p.LocalX + fwd * p.LocalZ;
                dest.Add(new Obb2D(wc.X, wc.Y, p.Width, p.Depth, yawDeg));
            }
        }
    }

    /// <summary>
    /// Catalog of terminals and printers ported from E:\ComputerRoom.
    /// Only terminals and printers are included in this initial phase.
    /// </summary>
    public static class DeviceCatalog
    {
        public static readonly DeviceCatalogEntry[] Entries =
        {
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.Terminal3278,
                Key = "3278",
                DisplayName = "IBM 3278 Display Station",
                ShortLabel = "3278",
                Category = DeviceCategory.Terminal,
                WidthMeters = 1.25f,
                DepthMeters = 0.85f,
                HeightMeters = 1.38f,
                TeleportStandOffMeters = 1.45f,
                MapColor = new Color(0.16f, 0.58f, 0.34f, 0.95f),
                DefaultCuuPrefix = "04",
                Description = "Classic 1977 monochrome CRT terminal with desk, beam-spring keyboard, and swivel chair."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.Terminal3279,
                Key = "3279",
                DisplayName = "IBM 3279 Color Display",
                ShortLabel = "3279",
                Category = DeviceCategory.Terminal,
                WidthMeters = 1.25f,
                DepthMeters = 0.85f,
                HeightMeters = 1.38f,
                TeleportStandOffMeters = 1.45f,
                MapColor = new Color(0.18f, 0.68f, 0.40f, 0.95f),
                DefaultCuuPrefix = "04",
                Description = "1979 7-color CRT station with matte-black faceplate, rocker switches, and sloped keyboard."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.Terminal3472,
                Key = "3472",
                DisplayName = "IBM 3472 InfoWindow",
                ShortLabel = "3472",
                Category = DeviceCategory.Terminal,
                WidthMeters = 1.25f,
                DepthMeters = 0.85f,
                HeightMeters = 1.38f,
                TeleportStandOffMeters = 1.45f,
                MapColor = new Color(0.14f, 0.68f, 0.62f, 0.95f),
                DefaultCuuPrefix = "05",
                Description = "Tapered InfoWindow CRT on swivel logic base with IBM Model M 122-key battleship keyboard."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.TerminalVt100,
                Key = "VT100",
                DisplayName = "DEC VT100 Video Terminal",
                ShortLabel = "VT100",
                Category = DeviceCategory.Terminal,
                WidthMeters = 1.25f,
                DepthMeters = 0.85f,
                HeightMeters = 1.32f,
                TeleportStandOffMeters = 1.45f,
                MapColor = new Color(0.28f, 0.72f, 0.78f, 0.95f),
                DefaultCuuPrefix = "VT",
                Description = "Classic 1978 DEC VT100 ANSI video terminal (80/132-col, P4 white/green/amber phosphor, PF1-PF4, DEC line graphics) over Telnet/TCP."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.TerminalVt220,
                Key = "VT220",
                DisplayName = "DEC VT220 Video Terminal",
                ShortLabel = "VT220",
                Category = DeviceCategory.Terminal,
                WidthMeters = 1.25f,
                DepthMeters = 0.85f,
                HeightMeters = 1.26f,
                TeleportStandOffMeters = 1.45f,
                MapColor = new Color(0.22f, 0.76f, 0.56f, 0.95f),
                DefaultCuuPrefix = "VT",
                Description = "1983 DEC VT220 ANSI/VT220 terminal with LK201 keyboard (80/132-col, F6-F20, P31 green/amber/white phosphor) over Telnet/TCP."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.TerminalDasherD2,
                Key = "DasherD2",
                DisplayName = "Data General Dasher D2 (6053)",
                ShortLabel = "Dasher D2",
                Category = DeviceCategory.Terminal,
                WidthMeters = 1.25f,
                DepthMeters = 0.85f,
                HeightMeters = 1.26f,
                TeleportStandOffMeters = 1.45f,
                MapColor = new Color(0.18f, 0.56f, 0.86f, 0.95f),
                DefaultCuuPrefix = "DG",
                Description = "1977 Data General Dasher D2 (Model 6053) display terminal with iconic navy/cyan keyboard and native single-byte Dasher control codes over Telnet/TCP."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.DecwriterIII,
                Key = "DECwriter3",
                DisplayName = "DECwriter III (LA120) Printing Terminal",
                ShortLabel = "LA120",
                Category = DeviceCategory.HardcopyTerminal,
                WidthMeters = 1.02f,
                DepthMeters = 0.78f,
                HeightMeters = 1.06f,
                TeleportStandOffMeters = 1.38f,
                MapColor = new Color(0.68f, 0.74f, 0.62f, 0.95f),
                DefaultCuuPrefix = "TT",
                Description = "132-column continuous-form fanfold printing terminal (DECwriter III / LA120) with interactive keyboard over Telnet/TCP."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.TeletypeAsr33,
                Key = "ASR33",
                DisplayName = "Teletype ASR-33 Terminal",
                ShortLabel = "ASR33",
                Category = DeviceCategory.HardcopyTerminal,
                WidthMeters = 0.86f,
                DepthMeters = 0.74f,
                HeightMeters = 1.34f,
                TeleportStandOffMeters = 1.35f,
                MapColor = new Color(0.76f, 0.70f, 0.54f, 0.95f),
                DefaultCuuPrefix = "TT",
                Description = "Classic 80-column Teletype ASR-33 roll-paper printing terminal with 8-channel Paper Tape Punch & Reader over Telnet/TCP."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.Printer1403,
                Key = "1403",
                DisplayName = "IBM 1403-N1 Line Printer",
                ShortLabel = "1403",
                Category = DeviceCategory.Printer,
                WidthMeters = 1.46f,
                DepthMeters = 0.86f,
                HeightMeters = 1.38f,
                TeleportStandOffMeters = 1.50f,
                MapColor = new Color(0.76f, 0.80f, 0.86f, 0.95f),
                DefaultCuuPrefix = "00E",
                Description = "Classic high-speed chain/train line printer with acoustic canopy, paper alcove, and 4x4 operator panel."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.Printer3211,
                Key = "3211",
                DisplayName = "IBM 3211 / 3811 Line Printer",
                ShortLabel = "3211",
                Category = DeviceCategory.Printer,
                WidthMeters = 1.92f,
                DepthMeters = 0.86f,
                HeightMeters = 1.34f,
                TeleportStandOffMeters = 1.60f,
                MapColor = new Color(0.64f, 0.74f, 0.88f, 0.95f),
                DefaultCuuPrefix = "00F",
                Description = "2,000 LPM S/370 line printer with attached IBM 3811 printer control unit."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.Printer3287,
                Key = "3287",
                DisplayName = "IBM 3287 Cluster Printer",
                ShortLabel = "3287",
                Category = DeviceCategory.Printer,
                WidthMeters = 0.98f,
                DepthMeters = 0.74f,
                HeightMeters = 1.26f,
                TeleportStandOffMeters = 1.35f,
                MapColor = new Color(0.54f, 0.68f, 0.84f, 0.95f),
                DefaultCuuPrefix = "0C",
                Description = "Tabletop matrix cluster printer on supply stand with wire paper basket and tractor feed."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.PrinterProprinterXl,
                Key = "Proprinter",
                DisplayName = "IBM Proprinter XL",
                ShortLabel = "PROPR",
                Category = DeviceCategory.Printer,
                WidthMeters = 0.98f,
                DepthMeters = 0.74f,
                HeightMeters = 1.04f,
                TeleportStandOffMeters = 1.35f,
                MapColor = new Color(0.62f, 0.70f, 0.78f, 0.95f),
                DefaultCuuPrefix = "0D",
                Description = "Wide-carriage 9-pin dot-matrix printer on stand with smoked acrylic platen cover."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.Keypunch029,
                Key = "029",
                DisplayName = "IBM 029 Card Punch (Keypunch)",
                ShortLabel = "029",
                Category = DeviceCategory.CardEquipment,
                WidthMeters = 1.26f,
                DepthMeters = 0.85f,
                HeightMeters = 1.12f,
                TeleportStandOffMeters = 1.45f,
                MapColor = new Color(0.84f, 0.68f, 0.34f, 0.95f),
                DefaultCuuPrefix = "KP",
                Description = "Classic 80-column IBM 029 Card Punch with program drum, Hollerith punch bed, output stacker, and deck-to-text file export."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.CardReader3505,
                Key = "3505",
                DisplayName = "IBM 3505 Card Reader",
                ShortLabel = "3505",
                Category = DeviceCategory.CardEquipment,
                WidthMeters = 1.30f,
                DepthMeters = 0.86f,
                HeightMeters = 1.56f,
                TeleportStandOffMeters = 1.50f,
                MapColor = new Color(0.24f, 0.56f, 0.82f, 0.95f),
                DefaultCuuPrefix = "000C",
                Description = "High-speed 1,200 CPM optical card reader. Connects on-demand via TCP/IP only while submitting a card deck, then disconnects."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.PartitionWall120,
                Key = "Part120",
                DisplayName = "Cubicle Wall (1.2m)",
                ShortLabel = "W1.2",
                Category = DeviceCategory.Partition,
                WidthMeters = 1.20f,
                DepthMeters = 0.08f,
                HeightMeters = 1.55f,
                TeleportStandOffMeters = 1.0f,
                MapColor = new Color(0.46f, 0.54f, 0.64f, 0.95f),
                DefaultCuuPrefix = "P",
                Description = "1.2m acoustic fabric cubicle partition panel with steel raceway base and aluminum trim."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.PartitionWall180,
                Key = "Part180",
                DisplayName = "Cubicle Wall (1.8m)",
                ShortLabel = "W1.8",
                Category = DeviceCategory.Partition,
                WidthMeters = 1.80f,
                DepthMeters = 0.08f,
                HeightMeters = 1.55f,
                TeleportStandOffMeters = 1.0f,
                MapColor = new Color(0.46f, 0.54f, 0.64f, 0.95f),
                DefaultCuuPrefix = "P",
                Description = "1.8m acoustic fabric cubicle partition panel for building custom workstation bays."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.PartitionWall240,
                Key = "Part240",
                DisplayName = "Cubicle Wall (2.4m)",
                ShortLabel = "W2.4",
                Category = DeviceCategory.Partition,
                WidthMeters = 2.40f,
                DepthMeters = 0.08f,
                HeightMeters = 1.55f,
                TeleportStandOffMeters = 1.0f,
                MapColor = new Color(0.46f, 0.54f, 0.64f, 0.95f),
                DefaultCuuPrefix = "P",
                Description = "2.4m full-span acoustic fabric cubicle partition wall."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.PartitionWall300,
                Key = "Part300",
                DisplayName = "Cubicle Wall (3.0m)",
                ShortLabel = "W3.0",
                Category = DeviceCategory.Partition,
                WidthMeters = 3.00f,
                DepthMeters = 0.08f,
                HeightMeters = 1.55f,
                TeleportStandOffMeters = 1.0f,
                MapColor = new Color(0.46f, 0.54f, 0.64f, 0.95f),
                DefaultCuuPrefix = "P",
                Description = "3.0m wide acoustic fabric cubicle partition wall."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.PartitionWall180Glass,
                Key = "Part180Glass",
                DisplayName = "Cubicle Wall (1.8m Glass Top)",
                ShortLabel = "WG1.8",
                Category = DeviceCategory.Partition,
                WidthMeters = 1.80f,
                DepthMeters = 0.08f,
                HeightMeters = 1.75f,
                TeleportStandOffMeters = 1.0f,
                MapColor = new Color(0.42f, 0.64f, 0.76f, 0.95f),
                DefaultCuuPrefix = "P",
                Description = "1.8m acoustic cubicle partition with upper tempered-glass observation transom."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.CubicleBay3Wall,
                Key = "CubicleBay",
                DisplayName = "Cubicle Bay (3-Wall 2.4m × 2.2m)",
                ShortLabel = "BAY",
                Category = DeviceCategory.Partition,
                WidthMeters = 2.40f,
                DepthMeters = 2.20f,
                HeightMeters = 1.55f,
                TeleportStandOffMeters = 1.4f,
                MapColor = new Color(0.44f, 0.56f, 0.68f, 0.95f),
                DefaultCuuPrefix = "CUB",
                Description = "Compact 3-wall U-shaped cubicle bay (2.4m × 2.2m) with open interior.",
                FootprintParts = new[]
                {
                    new FootprintPart(0f, -1.06f, 2.40f, 0.08f),
                    new FootprintPart(-1.16f, 0.04f, 0.08f, 2.12f),
                    new FootprintPart(1.16f, 0.04f, 0.08f, 2.12f)
                }
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.CubicleBayLarge,
                Key = "CubicleBayLarge",
                DisplayName = "Cubicle Bay Large (3-Wall 3.0m × 2.6m)",
                ShortLabel = "BAY-L",
                Category = DeviceCategory.Partition,
                WidthMeters = 3.00f,
                DepthMeters = 2.60f,
                HeightMeters = 1.55f,
                TeleportStandOffMeters = 1.5f,
                MapColor = new Color(0.44f, 0.56f, 0.68f, 0.95f),
                DefaultCuuPrefix = "CUB",
                Description = "Spacious 3-wall cubicle bay (3.0m × 2.6m) with roomy interior for terminals, desks, or printers.",
                FootprintParts = new[]
                {
                    new FootprintPart(0f, -1.26f, 3.00f, 0.08f),
                    new FootprintPart(-1.46f, 0.04f, 0.08f, 2.52f),
                    new FootprintPart(1.46f, 0.04f, 0.08f, 2.52f)
                }
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.CubicleBayXL,
                Key = "CubicleBayXL",
                DisplayName = "Cubicle Bay XL (3-Wall 3.6m × 3.0m)",
                ShortLabel = "BAY-XL",
                Category = DeviceCategory.Partition,
                WidthMeters = 3.60f,
                DepthMeters = 3.00f,
                HeightMeters = 1.55f,
                TeleportStandOffMeters = 1.6f,
                MapColor = new Color(0.44f, 0.56f, 0.68f, 0.95f),
                DefaultCuuPrefix = "CUB",
                Description = "Extra-large 3-wall cubicle bay (3.6m × 3.0m) for multi-terminal workstations or wide printers.",
                FootprintParts = new[]
                {
                    new FootprintPart(0f, -1.46f, 3.60f, 0.08f),
                    new FootprintPart(-1.76f, 0.04f, 0.08f, 2.92f),
                    new FootprintPart(1.76f, 0.04f, 0.08f, 2.92f)
                }
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.CubicleCorner2Wall,
                Key = "CubicleCorner",
                DisplayName = "Cubicle L-Corner (2-Wall 2.0m × 2.0m)",
                ShortLabel = "CORN",
                Category = DeviceCategory.Partition,
                WidthMeters = 2.00f,
                DepthMeters = 2.00f,
                HeightMeters = 1.55f,
                TeleportStandOffMeters = 1.3f,
                MapColor = new Color(0.44f, 0.56f, 0.68f, 0.95f),
                DefaultCuuPrefix = "COR",
                Description = "2-wall L-shaped cubicle corner (2.0m × 2.0m) with open interior.",
                FootprintParts = new[]
                {
                    new FootprintPart(0f, -0.96f, 2.00f, 0.08f),
                    new FootprintPart(-0.96f, 0.04f, 0.08f, 1.92f)
                }
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.CubicleCornerLarge,
                Key = "CubicleCornerLarge",
                DisplayName = "Cubicle L-Corner Large (2-Wall 2.8m × 2.6m)",
                ShortLabel = "CORN-L",
                Category = DeviceCategory.Partition,
                WidthMeters = 2.80f,
                DepthMeters = 2.60f,
                HeightMeters = 1.55f,
                TeleportStandOffMeters = 1.4f,
                MapColor = new Color(0.44f, 0.56f, 0.68f, 0.95f),
                DefaultCuuPrefix = "COR",
                Description = "Large 2-wall L-shaped cubicle corner (2.8m × 2.6m) with spacious open interior.",
                FootprintParts = new[]
                {
                    new FootprintPart(0f, -1.26f, 2.80f, 0.08f),
                    new FootprintPart(-1.36f, 0.04f, 0.08f, 2.52f)
                }
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.WallSconce,
                Key = "WallSconce",
                DisplayName = "Architectural Wall Sconce",
                ShortLabel = "SCONCE",
                Category = DeviceCategory.Lighting,
                WidthMeters = 0.28f,
                DepthMeters = 0.24f,
                HeightMeters = 2.60f,
                TeleportStandOffMeters = 1.3f,
                MapColor = new Color(0.95f, 0.76f, 0.30f, 0.95f),
                DefaultCuuPrefix = "LT",
                Description = "Warm architectural wall sconce light fixture (mount against any perimeter wall or cubicle partition; press E to toggle)."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.DiscoBall,
                Key = "DiscoBall",
                DisplayName = "Mirror Disco Ball",
                ShortLabel = "DISCO",
                Category = DeviceCategory.Lighting,
                WidthMeters = 0.56f,
                DepthMeters = 0.56f,
                HeightMeters = 3.40f,
                TeleportStandOffMeters = 1.6f,
                MapColor = new Color(0.86f, 0.34f, 0.92f, 0.95f),
                DefaultCuuPrefix = "DS",
                Description = "Ceiling-mounted spinning mirror disco ball with multicolor sweeping light beams (controlled from the wall switch beside the entry door)."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.WaterCooler,
                Key = "WaterCooler",
                DisplayName = "Office Water Cooler",
                ShortLabel = "WATER",
                Category = DeviceCategory.OfficeProp,
                WidthMeters = 0.44f,
                DepthMeters = 0.44f,
                HeightMeters = 1.48f,
                TeleportStandOffMeters = 1.25f,
                MapColor = new Color(0.28f, 0.72f, 0.94f, 0.95f),
                DefaultCuuPrefix = "WC",
                Description = "Classic 1980s floor-standing office water cooler with 5-gallon jug, hot/cold spigots, drip tray, and paper cup dispenser."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.FilingCabinet,
                Key = "FilingCabinet",
                DisplayName = "4-Drawer Filing Cabinet",
                ShortLabel = "FILES",
                Category = DeviceCategory.OfficeProp,
                WidthMeters = 0.48f,
                DepthMeters = 0.64f,
                HeightMeters = 1.34f,
                TeleportStandOffMeters = 1.25f,
                MapColor = new Color(0.56f, 0.58f, 0.52f, 0.95f),
                DefaultCuuPrefix = "FC",
                Description = "Heavy steel 4-drawer vertical filing cabinet with chrome pulls and brass index card holders (attaches flush to walls)."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.Whiteboard,
                Key = "Whiteboard",
                DisplayName = "Dry-Erase Whiteboard",
                ShortLabel = "BOARD",
                Category = DeviceCategory.OfficeProp,
                WidthMeters = 1.60f,
                DepthMeters = 0.10f,
                HeightMeters = 2.05f,
                TeleportStandOffMeters = 1.50f,
                MapColor = new Color(0.90f, 0.92f, 0.95f, 0.95f),
                DefaultCuuPrefix = "WB",
                Description = "Wall-mounted aluminum-framed dry-erase whiteboard with marker tray, colored markers, and JCL architecture notes (attaches flush to walls)."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.PaperBoxes,
                Key = "PaperBoxes",
                DisplayName = "Greenbar Paper Boxes",
                ShortLabel = "PAPER",
                Category = DeviceCategory.OfficeProp,
                WidthMeters = 0.88f,
                DepthMeters = 0.66f,
                HeightMeters = 0.92f,
                TeleportStandOffMeters = 1.30f,
                MapColor = new Color(0.72f, 0.58f, 0.40f, 0.95f),
                DefaultCuuPrefix = "BX",
                Description = "Stacked cartons of 14-7/8\" IBM continuous-form greenbar fanfold printer paper with an open top supply box."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.CoffeeStation,
                Key = "CoffeeStation",
                DisplayName = "Office Coffee Station",
                ShortLabel = "COFFEE",
                Category = DeviceCategory.OfficeProp,
                WidthMeters = 1.26f,
                DepthMeters = 0.62f,
                HeightMeters = 1.30f,
                TeleportStandOffMeters = 1.35f,
                MapColor = new Color(0.54f, 0.36f, 0.24f, 0.95f),
                DefaultCuuPrefix = "CF",
                Description = "Break-area credenza with dual-burner drip coffee brewer, glass carafe, ceramic mugs, and creamer/sugar canisters."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.Bookshelf,
                Key = "Bookshelf",
                DisplayName = "IBM Reference Manuals Bookshelf",
                ShortLabel = "DOCS",
                Category = DeviceCategory.OfficeProp,
                WidthMeters = 1.28f,
                DepthMeters = 0.40f,
                HeightMeters = 1.56f,
                TeleportStandOffMeters = 1.45f,
                MapColor = new Color(0.24f, 0.48f, 0.78f, 0.95f),
                DefaultCuuPrefix = "DOC",
                Description = "3-tier steel reference manual rack filled with IBM binders. Click or press E to browse & open local PDF/TXT/MD manuals in the Documents folder."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.ConferenceTable,
                Key = "ConferenceTable",
                DisplayName = "Executive Conference Table & Chairs",
                ShortLabel = "CONF",
                Category = DeviceCategory.OfficeProp,
                WidthMeters = 3.40f,
                DepthMeters = 1.85f,
                HeightMeters = 1.08f,
                TeleportStandOffMeters = 2.0f,
                MapColor = new Color(0.50f, 0.30f, 0.20f, 0.95f),
                DefaultCuuPrefix = "CF",
                Description = "Large polished walnut conference table surrounded by 8 plush executive leather swivel armchairs, speakerphone, and meeting pads."
            },
            new DeviceCatalogEntry
            {
                ModelType = DeviceModelType.NjeRjeStation,
                Key = "NjeRje",
                DisplayName = "IBM NJE/RJE Communications Station",
                ShortLabel = "NJE/RJE",
                Category = DeviceCategory.CardEquipment,
                WidthMeters = 2.10f,
                DepthMeters = 0.88f,
                HeightMeters = 1.24f,
                TeleportStandOffMeters = 1.65f,
                MapColor = new Color(0.16f, 0.72f, 0.82f, 0.96f),
                DefaultCuuPrefix = "NJE",
                Description = "Remote Job Entry & NJE telecom operator desk with live 80x24 CRT console, IBM 3865 modem controller (TX/RX/Carrier LEDs), desktop card hopper, and wide-carriage IBM Proprinter XL greenbar SYSOUT printer. Supports TCP/IP NJE (VMNET:175) & BSC 3780 RJE (Hercules 2703)."
            }
        };

        private static readonly Dictionary<string, DeviceCatalogEntry> ByKey;

        static DeviceCatalog()
        {
            ByKey = new Dictionary<string, DeviceCatalogEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Entries)
                ByKey[e.Key] = e;
        }

        public static bool TryGet(string key, out DeviceCatalogEntry entry)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                entry = Entries[0];
                return false;
            }
            return ByKey.TryGetValue(key.Trim(), out entry);
        }

        public static DeviceCatalogEntry GetOrDefault(string key)
        {
            return TryGet(key, out var e) ? e : Entries[0];
        }

        public static IEnumerable<DeviceCatalogEntry> GetByCategory(DeviceCategory cat)
        {
            foreach (var e in Entries)
            {
                if (e.Category == cat)
                    yield return e;
            }
        }
    }
}
