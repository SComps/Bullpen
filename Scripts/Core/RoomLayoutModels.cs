using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace BullPen.Core
{
    public sealed class PlacedDeviceRecord
    {
        public string Id { get; set; } = "";
        public string ModelKey { get; set; } = "3279";
        public string Label { get; set; } = "";
        public float PosX { get; set; }
        public float PosZ { get; set; }
        public float YawDegrees { get; set; }

        /// <summary>
        /// Optional custom wall length in meters for free-form straight drawn cubicle partitions.
        /// Zero means use the catalog entry's default WidthMeters.
        /// </summary>
        public float CustomLengthMeters { get; set; } = 0f;

        public float EffectiveWidth(DeviceCatalogEntry entry) =>
            (CustomLengthMeters > 0.15f && entry != null && entry.Category == DeviceCategory.Partition &&
             (entry.FootprintParts == null || entry.FootprintParts.Length == 0))
                ? CustomLengthMeters
                : (entry?.WidthMeters ?? 1.0f);

        // TCP/IP connection configuration
        public string Host { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 3270;
        public string LuName { get; set; } = "";
        public string PrinterProtocol { get; set; } = "RawTcp"; // "RawTcp", "Tn3270E", "NjeTcp", or "RjeBsc3780"
        public string PrintFont { get; set; } = "Auto";         // "Auto", "IBMPlexMono", "TractorFeedSans", "TractorFeedSerif", "DOTwriter", "Courier"
        public string TerminalModel { get; set; } = "Mod2";     // "Mod2", "Mod3", "Mod4", "Mod5"
        public string NjeLocalNode { get; set; } = "BULLPEN";   // Local NJE node name or RJE REMOTE# ID
        public string NjeRemoteNode { get; set; } = "MVS38J";   // Partner NJE node name
        public string NjePassword { get; set; } = "";           // Optional NJE/RJE sign-on password
        public bool UseSsh { get; set; } = false;               // SSH transport for non-3270 terminals (VT100/VT220/Dasher D2/DECwriter III/ASR-33)
        public string SshUsername { get; set; } = "";           // Saved SSH username (password is kept in memory only)
        public string SshKeyPath { get; set; } = "";            // Optional SSH private key path
        public bool AutoConnect { get; set; } = false;
    }

    public sealed class RoomLayoutData
    {
        public string RoomName { get; set; } = "Custom Computer Room";
        public float WidthMeters { get; set; } = 18.0f;
        public float DepthMeters { get; set; } = 14.0f;
        public float CeilingHeightMeters { get; set; } = 3.4f;
        public float GridSnapMeters { get; set; } = 0.5f;
        public float RotationStepDegrees { get; set; } = 15.0f;
        public bool SnapToGridLines { get; set; } = true;

        // Room-level TCP/IP defaults for newly placed devices
        public string DefaultHost { get; set; } = "127.0.0.1";
        public int DefaultTn3270Port { get; set; } = 3270;
        public int DefaultLinePrinterPort { get; set; } = 1403;
        public bool FirstRunDialogShown { get; set; } = false;

        public List<string> SavedTerminalConnections { get; set; } = new List<string>();
        public List<PlacedDeviceRecord> Devices { get; set; } = new List<PlacedDeviceRecord>();

        public static void GetTerminalDimensions(string terminalModel, out int rows, out int cols)
        {
            switch ((terminalModel ?? "Mod2").Trim())
            {
                case "Mod3": rows = 32; cols = 80; break;
                case "Mod4": rows = 43; cols = 80; break;
                case "Mod5": rows = 27; cols = 132; break;
                default: rows = 24; cols = 80; break;
            }
        }

        public static void ApplyConnectionDefaults(PlacedDeviceRecord rec, RoomLayoutData layout)
        {
            if (rec == null) return;
            var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
            string defHost = string.IsNullOrWhiteSpace(layout?.DefaultHost) ? "127.0.0.1" : layout.DefaultHost.Trim();
            int tnPort = (layout != null && layout.DefaultTn3270Port > 0) ? layout.DefaultTn3270Port : 3270;
            int lpPort = (layout != null && layout.DefaultLinePrinterPort > 0) ? layout.DefaultLinePrinterPort : 1403;

            rec.Host = defHost;
            if (entry.ModelType == DeviceModelType.TerminalVt100 ||
                entry.ModelType == DeviceModelType.TerminalVt220 ||
                entry.ModelType == DeviceModelType.TerminalDasherD2 ||
                entry.ModelType == DeviceModelType.DecwriterIII ||
                entry.ModelType == DeviceModelType.TeletypeAsr33)
            {
                rec.Port = 23;
            }
            else if (entry.Category == DeviceCategory.Terminal)
            {
                rec.Port = tnPort;
                rec.TerminalModel = string.IsNullOrWhiteSpace(rec.TerminalModel) ? "Mod2" : rec.TerminalModel;
            }
            else if (entry.ModelType == DeviceModelType.Printer3287 || entry.ModelType == DeviceModelType.PrinterProprinterXl)
            {
                rec.PrinterProtocol = "Tn3270E";
                rec.Port = tnPort;
                if (string.IsNullOrWhiteSpace(rec.LuName) && !string.IsNullOrWhiteSpace(rec.Label))
                {
                    string lbl = rec.Label.Trim().ToUpperInvariant();
                    rec.LuName = (lbl.Length == 4 && lbl.StartsWith("0")) ? lbl.Substring(1) : lbl;
                }
            }
            else if (entry.ModelType == DeviceModelType.CardReader3505)
            {
                rec.PrinterProtocol = "RawTcp";
                rec.Port = 3505;
                rec.AutoConnect = false;
            }
            else if (entry.ModelType == DeviceModelType.Keypunch029)
            {
                rec.Port = 0;
                rec.AutoConnect = false;
            }
            else if (entry.ModelType == DeviceModelType.NjeRjeStation)
            {
                rec.PrinterProtocol = "NjeTcp";
                rec.Port = 175;
                rec.NjeLocalNode = "BULLPEN";
                rec.NjeRemoteNode = "MVS38J";
                rec.NjePassword = "";
                rec.AutoConnect = false;
            }
            else
            {
                rec.PrinterProtocol = "RawTcp";
                rec.Port = lpPort;
            }
        }

        public static RoomLayoutData CreateStarterLayout() =>
            CreateLogicalLayout("BullPen Mainframe Room", 18.0f, 14.0f, 3.4f);

        /// <summary>
        /// Generates a clean, logical, grid-aligned IBM computer room layout scaled to the
        /// requested room dimensions:
        /// - North Printer Bay (1403-N1 & 3211/3811) facing South (180°) toward the center aisle
        /// - West 3270 Operator Console Row (3278, 3279, 3472) facing East (90°)
        /// - East Cluster Printer Row (3287, Proprinter XL) facing West (270°)
        /// - Clear central walkway from the South entrance/observation wall
        /// </summary>
        public static RoomLayoutData CreateLogicalLayout(
            string roomName = "BullPen Mainframe Room",
            float widthMeters = 18.0f,
            float depthMeters = 14.0f,
            float ceilingHeightMeters = 3.4f,
            string defaultHost = "127.0.0.1",
            int defaultTn3270Port = 3270,
            int defaultLinePrinterPort = 1403)
        {
            float w = Mathf.Clamp(widthMeters, 8f, 44f);
            float d = Mathf.Clamp(depthMeters, 8f, 38f);
            float h = Mathf.Clamp(ceilingHeightMeters, 2.8f, 4.6f);
            float hw = w * 0.5f;
            float hd = d * 0.5f;

            static float SnapHalf(float v) => Mathf.Round(v * 2f) * 0.5f;

            // North line-printer bay (back wall, facing South 180°)
            float northZ = SnapHalf(Mathf.Clamp(-hd + 2.2f, -hd + 1.5f, -1.5f));
            float prtOffX = SnapHalf(Mathf.Clamp(hw * 0.34f, 1.5f, 4.0f));

            // West terminal console row (facing East 90°)
            float westX = SnapHalf(Mathf.Clamp(-hw + 2.2f, -hw + 1.4f, -2.0f));
            float termStepZ = SnapHalf(Mathf.Clamp((d - 5.5f) * 0.28f, 1.5f, 2.5f));
            float termMidZ = SnapHalf(Mathf.Clamp(0.5f, -hd + 3.5f, hd - 3.5f));

            // East cluster printer row (facing West 270°)
            float eastX = SnapHalf(Mathf.Clamp(hw - 2.2f, 2.0f, hw - 1.4f));
            float clusterStepZ = SnapHalf(Mathf.Clamp(termStepZ * 0.85f, 1.5f, 2.5f));

            string host = string.IsNullOrWhiteSpace(defaultHost) ? "127.0.0.1" : defaultHost.Trim();
            int tnPort = defaultTn3270Port > 0 ? defaultTn3270Port : 3270;
            int lpPort = defaultLinePrinterPort > 0 ? defaultLinePrinterPort : 1403;

            var layout = new RoomLayoutData
            {
                RoomName = string.IsNullOrWhiteSpace(roomName) ? "BullPen Mainframe Room" : roomName.Trim(),
                WidthMeters = w,
                DepthMeters = d,
                CeilingHeightMeters = h,
                GridSnapMeters = 0.5f,
                RotationStepDegrees = 15.0f,
                SnapToGridLines = true,
                DefaultHost = host,
                DefaultTn3270Port = tnPort,
                DefaultLinePrinterPort = lpPort,
                FirstRunDialogShown = false,
                Devices = new List<PlacedDeviceRecord>
                {
                    // North Printer Bay
                    new PlacedDeviceRecord
                    {
                        Id = "prt000e",
                        ModelKey = "1403",
                        Label = "000E",
                        PosX = -prtOffX,
                        PosZ = northZ,
                        YawDegrees = 180.0f,
                        Host = host,
                        Port = lpPort,
                        LuName = "",
                        PrinterProtocol = "RawTcp",
                        AutoConnect = false
                    },
                    new PlacedDeviceRecord
                    {
                        Id = "prt000f",
                        ModelKey = "3211",
                        Label = "000F",
                        PosX = prtOffX,
                        PosZ = northZ,
                        YawDegrees = 180.0f,
                        Host = host,
                        Port = lpPort + 1,
                        LuName = "",
                        PrinterProtocol = "RawTcp",
                        AutoConnect = false
                    },
                    // West 3270 Operator Terminal Row
                    new PlacedDeviceRecord
                    {
                        Id = "term_3278",
                        ModelKey = "3278",
                        Label = "IBM 3278",
                        PosX = westX,
                        PosZ = termMidZ - termStepZ,
                        YawDegrees = 90.0f,
                        Host = host,
                        Port = tnPort,
                        LuName = "",
                        TerminalModel = "Mod2",
                        AutoConnect = false
                    },
                    new PlacedDeviceRecord
                    {
                        Id = "term_3279",
                        ModelKey = "3279",
                        Label = "IBM 3279",
                        PosX = westX,
                        PosZ = termMidZ,
                        YawDegrees = 90.0f,
                        Host = host,
                        Port = tnPort,
                        LuName = "",
                        TerminalModel = "Mod2",
                        AutoConnect = false
                    },
                    new PlacedDeviceRecord
                    {
                        Id = "term_3472",
                        ModelKey = "3472",
                        Label = "IBM 3472",
                        PosX = westX,
                        PosZ = termMidZ + termStepZ,
                        YawDegrees = 90.0f,
                        Host = host,
                        Port = tnPort,
                        LuName = "",
                        TerminalModel = "Mod2",
                        AutoConnect = false
                    },
                    // East Cluster Printer Row
                    new PlacedDeviceRecord
                    {
                        Id = "prt00c7",
                        ModelKey = "3287",
                        Label = "00C7",
                        PosX = eastX,
                        PosZ = termMidZ - clusterStepZ * 0.7f,
                        YawDegrees = 270.0f,
                        Host = host,
                        Port = tnPort,
                        LuName = "0C7",
                        PrinterProtocol = "Tn3270E",
                        AutoConnect = false
                    },
                    new PlacedDeviceRecord
                    {
                        Id = "prt00c8",
                        ModelKey = "proprinter",
                        Label = "00C8",
                        PosX = eastX,
                        PosZ = termMidZ + clusterStepZ * 0.7f,
                        YawDegrees = 270.0f,
                        Host = host,
                        Port = tnPort,
                        LuName = "0C8",
                        PrinterProtocol = "Tn3270E",
                        AutoConnect = false
                    },
                    // South-East Card Preparation Station (IBM 029 Keypunch)
                    new PlacedDeviceRecord
                    {
                        Id = "kp_029",
                        ModelKey = "029",
                        Label = "IBM 029",
                        PosX = SnapHalf(Mathf.Clamp(hw * 0.45f, 2.0f, eastX)),
                        PosZ = SnapHalf(Mathf.Clamp(hd - 2.2f, 2.5f, hd - 1.5f)),
                        YawDegrees = 0.0f,
                        Host = host,
                        Port = 0,
                        LuName = "",
                        AutoConnect = false
                    },
                    // North-Center Card Reader Station (IBM 3505 — connects on-demand only when sending)
                    new PlacedDeviceRecord
                    {
                        Id = "rdr000c",
                        ModelKey = "3505",
                        Label = "000C",
                        PosX = 0.0f,
                        PosZ = northZ,
                        YawDegrees = 180.0f,
                        Host = host,
                        Port = 3505,
                        LuName = "",
                        PrinterProtocol = "RawTcp",
                        AutoConnect = false
                    }
                }
            };

            // Clamp every generated device cleanly inside room walls
            foreach (var dev in layout.Devices)
            {
                var entry = DeviceCatalog.GetOrDefault(dev.ModelKey);
                float x = dev.PosX;
                float z = dev.PosZ;
                Obb2D.ClampInsideRoom(ref x, ref z, entry.WidthMeters, entry.DepthMeters, dev.YawDegrees, hw, hd, entry.WallMarginMeters);
                dev.PosX = x;
                dev.PosZ = z;
            }
            return layout;
        }

        public static readonly (string Key, string Label)[] RoomPresets =
        {
            ("MainframeBullpen", "Mainframe BullPen (Default)"),
            ("CubicleFarm", "Open Cubicle Farm (20m × 16m)"),
            ("PrintAndCardCenter", "Print & Card Ops Center (18m × 14m)"),
            ("CompactOps", "Compact Ops Bullpen (12m × 10m)")
        };

        /// <summary>
        /// Generates a curated, non-overlapping floor-plan room preset complete with office props,
        /// cubicle layouts, and properly oriented mainframe equipment.
        /// </summary>
        public static RoomLayoutData CreatePresetLayout(
            string presetKey,
            string defaultHost = "127.0.0.1",
            int defaultTn3270Port = 3270,
            int defaultLinePrinterPort = 1403)
        {
            string host = string.IsNullOrWhiteSpace(defaultHost) ? "127.0.0.1" : defaultHost.Trim();
            int tnPort = defaultTn3270Port > 0 ? defaultTn3270Port : 3270;
            int lpPort = defaultLinePrinterPort > 0 ? defaultLinePrinterPort : 1403;

            RoomLayoutData MakeBase(string name, float w, float d, float h) => new RoomLayoutData
            {
                RoomName = name,
                WidthMeters = w,
                DepthMeters = d,
                CeilingHeightMeters = h,
                GridSnapMeters = 0.5f,
                RotationStepDegrees = 15.0f,
                SnapToGridLines = true,
                DefaultHost = host,
                DefaultTn3270Port = tnPort,
                DefaultLinePrinterPort = lpPort,
                Devices = new List<PlacedDeviceRecord>()
            };

            void Add(RoomLayoutData l, string id, string modelKey, string label, float x, float z, float yaw, string lu = "")
            {
                var rec = new PlacedDeviceRecord
                {
                    Id = id,
                    ModelKey = modelKey,
                    Label = label,
                    PosX = x,
                    PosZ = z,
                    YawDegrees = yaw,
                    LuName = lu
                };
                ApplyConnectionDefaults(rec, l);
                if (!string.IsNullOrEmpty(lu)) rec.LuName = lu;
                var entry = DeviceCatalog.GetOrDefault(rec.ModelKey);
                float cx = rec.PosX, cz = rec.PosZ;
                Obb2D.ClampInsideRoom(ref cx, ref cz, entry.WidthMeters, entry.DepthMeters, rec.YawDegrees, l.WidthMeters * 0.5f, l.DepthMeters * 0.5f, entry.WallMarginMeters);
                rec.PosX = cx; rec.PosZ = cz;
                l.Devices.Add(rec);
            }

            switch ((presetKey ?? "").Trim())
            {
                case "CubicleFarm":
                {
                    var l = MakeBase("Open Cubicle Farm", 20.0f, 16.0f, 3.4f);
                    // 4 Workstation Cubicle Bays (2x2 on West & Center-West) with terminals inside
                    Add(l, "cub_nw", "CubicleBay", "BAY-1", -6.5f, -3.5f, 90f);
                    Add(l, "t_nw", "3278", "IBM 3278", -6.7f, -3.5f, 90f);

                    Add(l, "cub_sw", "CubicleBay", "BAY-2", -6.5f, 1.5f, 90f);
                    Add(l, "t_sw", "3279", "IBM 3279", -6.7f, 1.5f, 90f);

                    Add(l, "cub_nc", "CubicleBay", "BAY-3", -1.5f, -3.5f, 270f);
                    Add(l, "t_nc", "3472", "IBM 3472", -1.3f, -3.5f, 270f);

                    Add(l, "cub_sc", "CubicleBay", "BAY-4", -1.5f, 1.5f, 270f);
                    Add(l, "t_sc", "VT220", "DEC VT220", -1.3f, 1.5f, 270f);

                    // East Print & Ops Corner
                    Add(l, "p_1403", "1403", "000E", 6.0f, -5.5f, 180f);
                    Add(l, "p_3287", "3287", "00C7", 8.0f, -1.0f, 270f, "0C7");
                    Add(l, "p_boxes", "PaperBoxes", "PAPER", 8.5f, -5.5f, 270f);

                    // Break & Office Props along North/East walls
                    Add(l, "prop_coffee", "CoffeeStation", "COFFEE", 6.0f, 5.8f, 0f);
                    Add(l, "prop_water", "WaterCooler", "WATER", 8.4f, 5.8f, 0f);
                    Add(l, "prop_files1", "FilingCabinet", "FILES", 9.68f, 2.0f, 270f);
                    Add(l, "prop_files2", "FilingCabinet", "FILES", 9.68f, 2.6f, 270f);
                    Add(l, "prop_books", "Bookshelf", "DOCS", 2.5f, -7.80f, 180f);
                    Add(l, "prop_board", "Whiteboard", "BOARD", -4.0f, -7.95f, 180f);
                    Add(l, "sconce_w", "WallSconce", "SCONCE", -9.88f, -1.0f, 90f);
                    Add(l, "sconce_e", "WallSconce", "SCONCE", 9.88f, -1.0f, 270f);
                    return l;
                }
                case "PrintAndCardCenter":
                {
                    var l = MakeBase("Print & Card Ops Center", 18.0f, 14.0f, 3.4f);
                    // North high-speed line printer & card reader row
                    Add(l, "p_1403", "1403", "000E", -4.5f, -4.8f, 180f);
                    Add(l, "r_3505", "3505", "000C", 0.0f, -4.8f, 180f);
                    Add(l, "p_3211", "3211", "000F", 4.5f, -4.8f, 180f);
                    Add(l, "bx_nw", "PaperBoxes", "PAPER", -7.5f, -5.5f, 90f);
                    Add(l, "bx_ne", "PaperBoxes", "PAPER", 7.5f, -5.5f, 270f);

                    // West keypunch & operator stations
                    Add(l, "kp_1", "029", "IBM 029-1", -6.5f, -1.5f, 90f);
                    Add(l, "kp_2", "029", "IBM 029-2", -6.5f, 1.5f, 90f);
                    Add(l, "t_ops", "3279", "OPS-3279", -6.5f, 4.5f, 90f);

                    // East cluster printers & hardcopy log
                    Add(l, "p_3287", "3287", "00C7", 6.5f, -1.5f, 270f, "0C7");
                    Add(l, "p_propr", "Proprinter", "00C8", 6.5f, 1.0f, 270f, "0C8");
                    Add(l, "t_la120", "DECwriter3", "LA120", 6.5f, 3.5f, 270f);

                    // Office props
                    Add(l, "prop_board", "Whiteboard", "BOARD", 0.0f, -6.95f, 180f);
                    Add(l, "prop_water", "WaterCooler", "WATER", 8.2f, 5.5f, 270f);
                    Add(l, "prop_files", "FilingCabinet", "FILES", -8.68f, -3.5f, 90f);
                    return l;
                }
                case "CompactOps":
                {
                    var l = MakeBase("Compact Ops Bullpen", 12.0f, 10.0f, 3.2f);
                    Add(l, "p_1403", "1403", "000E", -2.5f, -3.2f, 180f);
                    Add(l, "p_3287", "3287", "00C7", 2.5f, -3.2f, 180f, "0C7");
                    Add(l, "t_3278", "3278", "IBM 3278", -4.2f, 0.0f, 90f);
                    Add(l, "t_3279", "3279", "IBM 3279", -4.2f, 2.2f, 90f);
                    Add(l, "t_vt100", "VT100", "DEC VT100", 4.2f, 0.5f, 270f);
                    Add(l, "prop_water", "WaterCooler", "WATER", 5.2f, 3.6f, 270f);
                    Add(l, "prop_files", "FilingCabinet", "FILES", 5.68f, -1.5f, 270f);
                    Add(l, "prop_board", "Whiteboard", "BOARD", 0.0f, -4.95f, 180f);
                    Add(l, "sconce_w", "WallSconce", "SCONCE", -5.88f, -1.5f, 90f);
                    Add(l, "sconce_e", "WallSconce", "SCONCE", 5.88f, 2.0f, 270f);
                    return l;
                }
                default:
                {
                    var l = CreateLogicalLayout("BullPen Mainframe Room", 18.0f, 14.0f, 3.4f, host, tnPort, lpPort);
                    Add(l, "prop_board", "Whiteboard", "BOARD", -5.0f, -6.95f, 180f);
                    Add(l, "prop_books", "Bookshelf", "DOCS", -8.80f, -5.2f, 90f);
                    Add(l, "prop_water", "WaterCooler", "WATER", 8.2f, -5.5f, 270f);
                    Add(l, "prop_coffee", "CoffeeStation", "COFFEE", -7.5f, 5.4f, 90f);
                    Add(l, "prop_files", "FilingCabinet", "FILES", 8.68f, -3.2f, 270f);
                    Add(l, "prop_boxes", "PaperBoxes", "PAPER", 7.4f, -5.8f, 180f);
                    return l;
                }
            }
        }

        public RoomLayoutData DeepClone()
        {
            var json = JsonSerializer.Serialize(this);
            return JsonSerializer.Deserialize<RoomLayoutData>(json) ?? CreateStarterLayout();
        }
    }

    public static class RoomLayoutStorage
    {
        private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never
        };

        public static string ActiveLayoutPath => ProfileManager.ActiveLayoutPath;

        public static RoomLayoutData LoadActiveOrStarter()
        {
            string full = ActiveLayoutPath;
            if (File.Exists(full))
            {
                try
                {
                    string json = File.ReadAllText(full);
                    var data = JsonSerializer.Deserialize<RoomLayoutData>(json, JsonOpts);
                    if (data != null)
                    {
                        Sanitize(data);
                        return data;
                    }
                }
                catch (Exception ex)
                {
                    GD.PushWarning($"[RoomLayoutStorage] Failed to load '{full}': {ex.Message}");
                }
            }
            var starter = RoomLayoutData.CreateStarterLayout();
            SaveToPath(full, starter);
            return starter;
        }

        public static bool SaveActive(RoomLayoutData data)
        {
            if (data == null) return false;
            Sanitize(data);
            bool ok = SaveToPath(ActiveLayoutPath, data);
            if (ok) ProfileManager.TouchActiveProfile();
            return ok;
        }

        public static bool SaveNamed(string profileName, RoomLayoutData data)
        {
            if (data == null || string.IsNullOrWhiteSpace(profileName)) return false;
            Sanitize(data);
            string dir = ProfileManager.GetProfileDirectory(profileName);
            Directory.CreateDirectory(dir);
            return SaveToPath(Path.Combine(dir, "layout.json"), data);
        }

        public static RoomLayoutData LoadNamed(string profileName)
        {
            if (string.IsNullOrWhiteSpace(profileName)) return null;
            string path = Path.Combine(ProfileManager.GetProfileDirectory(profileName), "layout.json");
            if (!File.Exists(path)) return null;
            try
            {
                var data = JsonSerializer.Deserialize<RoomLayoutData>(File.ReadAllText(path), JsonOpts);
                if (data != null) Sanitize(data);
                return data;
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[RoomLayoutStorage] Failed to load profile layout '{path}': {ex.Message}");
                return null;
            }
        }

        public static bool DeleteNamed(string profileName) => ProfileManager.DeleteProfile(profileName);

        public static List<string> ListNamedLayouts() => ProfileManager.ListProfiles();

        public static string SerializeToJson(RoomLayoutData data) => JsonSerializer.Serialize(data, JsonOpts);

        public static RoomLayoutData DeserializeFromJson(string json)
        {
            var d = JsonSerializer.Deserialize<RoomLayoutData>(json, JsonOpts);
            if (d != null) Sanitize(d);
            return d;
        }

        private static bool SaveToPath(string fullPath, RoomLayoutData data)
        {
            try
            {
                string dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(fullPath, JsonSerializer.Serialize(data, JsonOpts));
                return true;
            }
            catch (Exception ex)
            {
                GD.PushError($"[RoomLayoutStorage] Failed to save '{fullPath}': {ex.Message}");
                return false;
            }
        }

        public static void Sanitize(RoomLayoutData data)
        {
            data.WidthMeters = Mathf.Clamp(data.WidthMeters, 8f, 44f);
            data.DepthMeters = Mathf.Clamp(data.DepthMeters, 8f, 38f);
            data.CeilingHeightMeters = Mathf.Clamp(data.CeilingHeightMeters, 2.8f, 4.6f);
            data.GridSnapMeters = Mathf.Clamp(data.GridSnapMeters, 0.05f, 2.0f);
            data.RotationStepDegrees = Mathf.Clamp(data.RotationStepDegrees, 0.1f, 90.0f);
            if (string.IsNullOrWhiteSpace(data.DefaultHost)) data.DefaultHost = "127.0.0.1";
            if (data.DefaultTn3270Port <= 0 || data.DefaultTn3270Port > 65535) data.DefaultTn3270Port = 3270;
            if (data.DefaultLinePrinterPort <= 0 || data.DefaultLinePrinterPort > 65535) data.DefaultLinePrinterPort = 1403;

            data.SavedTerminalConnections ??= new List<string>();
            data.Devices ??= new List<PlacedDeviceRecord>();
            foreach (var d in data.Devices)
            {
                if (string.IsNullOrWhiteSpace(d.Id))
                    d.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
                if (!DeviceCatalog.TryGet(d.ModelKey, out var entry))
                    entry = DeviceCatalog.GetOrDefault("3279");
                d.ModelKey = entry.Key;
                d.YawDegrees = Obb2D.NormalizeYaw(d.YawDegrees);
                if (d.CustomLengthMeters > 0.15f && entry.Category == DeviceCategory.Partition &&
                    (entry.FootprintParts == null || entry.FootprintParts.Length == 0))
                    d.CustomLengthMeters = Mathf.Clamp(d.CustomLengthMeters, 0.30f, 36.0f);
                else
                    d.CustomLengthMeters = 0f;
                if (string.IsNullOrWhiteSpace(d.Host))
                    d.Host = data.DefaultHost;
                if (d.Port <= 0 || d.Port > 65535)
                {
                    if (entry.ModelType == DeviceModelType.CardReader3505)
                        d.Port = 3505;
                    else if (entry.ModelType == DeviceModelType.Keypunch029)
                        d.Port = 0;
                    else if (entry.ModelType == DeviceModelType.TerminalVt100 ||
                             entry.ModelType == DeviceModelType.TerminalVt220 ||
                             entry.ModelType == DeviceModelType.TerminalDasherD2 ||
                             entry.ModelType == DeviceModelType.DecwriterIII ||
                             entry.ModelType == DeviceModelType.TeletypeAsr33)
                        d.Port = 23;
                    else
                        d.Port = (entry.Category == DeviceCategory.Printer &&
                                  (entry.ModelType == DeviceModelType.Printer1403 || entry.ModelType == DeviceModelType.Printer3211))
                            ? data.DefaultLinePrinterPort
                            : data.DefaultTn3270Port;
                }
                if (entry.ModelType == DeviceModelType.CardReader3505 || entry.ModelType == DeviceModelType.Keypunch029)
                    d.AutoConnect = false;
                if (entry.ModelType == DeviceModelType.NjeRjeStation)
                {
                    if (d.PrinterProtocol != "NjeTcp" && d.PrinterProtocol != "RjeBsc3780")
                        d.PrinterProtocol = "NjeTcp";
                }
                else if (d.PrinterProtocol != "RawTcp" && d.PrinterProtocol != "Tn3270E")
                {
                    d.PrinterProtocol = (entry.ModelType == DeviceModelType.Printer3287 || entry.ModelType == DeviceModelType.PrinterProprinterXl)
                        ? "Tn3270E"
                        : "RawTcp";
                }
                if (d.TerminalModel != "Mod2" && d.TerminalModel != "Mod3" && d.TerminalModel != "Mod4" && d.TerminalModel != "Mod5")
                    d.TerminalModel = "Mod2";
                d.PrintFont = PrinterFontCatalog.NormalizeKey(d.PrintFont);
                d.SshUsername ??= "";
                d.SshKeyPath ??= "";
                d.LuName ??= "";
            }
        }

        private static string SanitizeFileName(string raw)
        {
            string s = raw.Trim();
            foreach (char c in Path.GetInvalidFileNameChars())
                s = s.Replace(c, '_');
            return string.IsNullOrWhiteSpace(s) ? "Layout" : s;
        }
    }
}
