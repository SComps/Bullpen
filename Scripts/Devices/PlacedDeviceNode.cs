using System;
using System.Threading.Tasks;
using BullPen.Core;
using Godot;

namespace BullPen.Devices
{
    public partial class PlacedDeviceNode : Node3D
    {
        public PlacedDeviceRecord Data { get; private set; }
        public DeviceCatalogEntry CatalogEntry { get; private set; }
        public Node3D VisualRoot { get; private set; }
        public StaticBody3D ColliderBody { get; private set; }
        public Label3D DymoLabel { get; private set; }
        public MeshInstance3D SelectionRing { get; private set; }
        public MeshInstance3D FrontChevron { get; private set; }

        public TerminalRuntime Terminal { get; private set; }
        public VtTerminalRuntime VtTerminal { get; private set; }
        public HardcopyTerminalRuntime Hardcopy { get; private set; }
        public PrinterRuntime Printer { get; private set; }
        public Keypunch029Runtime Keypunch { get; private set; }
        public CardReader3505Runtime CardReader { get; private set; }
        public NjeRjeRuntime NjeRje { get; private set; }
        public LightingFixtureRuntime Lighting { get; private set; }

        private string _builtModelKey = "";
        private float _builtCustomLength = -1f;
        private DeviceMaterialPalette _palette;
        private bool _autoConnectTriggered;

        public new bool IsConnected =>
            (Terminal != null && Terminal.IsConnected) ||
            (VtTerminal != null && VtTerminal.IsConnected) ||
            (Hardcopy != null && Hardcopy.IsConnected) ||
            (Printer != null && Printer.IsConnected) ||
            (NjeRje != null && NjeRje.IsConnected);

        public bool IsConnecting =>
            (Terminal != null && Terminal.IsConnecting) ||
            (VtTerminal != null && VtTerminal.IsConnecting) ||
            (Hardcopy != null && Hardcopy.IsConnecting) ||
            (Printer != null && Printer.IsConnecting) ||
            (NjeRje != null && NjeRje.IsConnecting) ||
            (CardReader != null && CardReader.IsSending);

        public string ConnectionStatusText =>
            CatalogEntry?.Category == DeviceCategory.Partition ? "Partition"
            : (CatalogEntry?.Category == DeviceCategory.OfficeProp ? "Office Prop"
            : (Lighting != null ? Lighting.StatusText
            : (Terminal != null ? Terminal.StatusText
            : (VtTerminal != null ? VtTerminal.StatusText
            : (Hardcopy != null ? Hardcopy.StatusText
            : (Printer != null ? Printer.StatusText
            : (NjeRje != null ? NjeRje.StatusText
            : (CardReader != null ? CardReader.StatusText
            : (Keypunch != null ? Keypunch.StatusText : "Ready")))))))));

        public void Initialize(PlacedDeviceRecord record, DeviceMaterialPalette palette)
        {
            Data = record;
            _palette = palette;
            Name = $"Device_{record.Id}";

            if (VisualRoot == null)
            {
                VisualRoot = new Node3D { Name = "VisualRoot" };
                AddChild(VisualRoot);
            }

            if (ColliderBody == null)
            {
                ColliderBody = new StaticBody3D { Name = "ColliderBody" };
                ColliderBody.SetMeta("device_id", record.Id);
                AddChild(ColliderBody);
            }

            ApplyRecord(record, palette, forceRebuildModel: true);
        }

        public void ApplyRecord(PlacedDeviceRecord record, DeviceMaterialPalette palette, bool forceRebuildModel = false)
        {
            Data = record;
            _palette = palette;
            CatalogEntry = DeviceCatalog.GetOrDefault(record.ModelKey);

            Position = new Vector3(record.PosX, 0f, record.PosZ);
            RotationDegrees = new Vector3(0f, Obb2D.YawToGodotRotationY(record.YawDegrees), 0f);

            if (forceRebuildModel ||
                !string.Equals(_builtModelKey, CatalogEntry.Key, StringComparison.OrdinalIgnoreCase) ||
                Mathf.Abs(_builtCustomLength - record.CustomLengthMeters) > 0.005f)
            {
                _builtModelKey = CatalogEntry.Key;
                _builtCustomLength = record.CustomLengthMeters;
                EnsureRuntimeForCategory();
                DeviceModelBuilder.BuildDeviceModel(CatalogEntry.ModelType, VisualRoot, palette, record.CustomLengthMeters);
                UpdateColliderBox();
                EnsureSelectionIndicators(palette);
                BindRuntimeVisuals();
                // Disable per-frame _Process on static partitions, office props, and non-animated wall sconces
                bool needsTick = CatalogEntry.Category != DeviceCategory.Partition &&
                                 CatalogEntry.Category != DeviceCategory.OfficeProp &&
                                 CatalogEntry.ModelType != DeviceModelType.WallSconce;
                SetProcess(needsTick);
            }

            // Note: 3505 Card Reader, 029 Keypunch, Partitions, Lighting, and Office Props never auto-connect
            if (!_autoConnectTriggered && Data.AutoConnect && !MainBootstrap.IsSelfTestMode &&
                CatalogEntry.Category != DeviceCategory.Partition &&
                CatalogEntry.Category != DeviceCategory.Lighting &&
                CatalogEntry.Category != DeviceCategory.OfficeProp &&
                CardReader == null && Keypunch == null)
            {
                _autoConnectTriggered = true;
                _ = ConnectAsync();
            }
        }

        private void EnsureRuntimeForCategory()
        {
            void ClearAllExcept(string keep)
            {
                if (keep != "3270") { Terminal?.Dispose(); Terminal = null; }
                if (keep != "vt") { VtTerminal?.Dispose(); VtTerminal = null; }
                if (keep != "hardcopy") { Hardcopy?.Dispose(); Hardcopy = null; }
                if (keep != "printer") { Printer?.Dispose(); Printer = null; }
                if (keep != "keypunch") { Keypunch?.Dispose(); Keypunch = null; }
                if (keep != "reader") { CardReader?.Dispose(); CardReader = null; }
                if (keep != "njerje") { NjeRje?.Dispose(); NjeRje = null; }
                if (keep != "lighting") { Lighting?.Dispose(); Lighting = null; }
            }

            if (CatalogEntry.Category == DeviceCategory.Partition || CatalogEntry.Category == DeviceCategory.OfficeProp)
            {
                ClearAllExcept("none");
            }
            else if (CatalogEntry.Category == DeviceCategory.Lighting)
            {
                ClearAllExcept("lighting");
                bool isDisco = CatalogEntry.ModelType == DeviceModelType.DiscoBall;
                if (Lighting == null || Lighting.IsDiscoBall != isDisco)
                {
                    Lighting?.Dispose();
                    Lighting = new LightingFixtureRuntime(isDisco);
                }
            }
            else if (CatalogEntry.ModelType == DeviceModelType.TerminalVt100 ||
                     CatalogEntry.ModelType == DeviceModelType.TerminalVt220 ||
                     CatalogEntry.ModelType == DeviceModelType.TerminalDasherD2)
            {
                ClearAllExcept("vt");
                string expectedType = CatalogEntry.ModelType switch
                {
                    DeviceModelType.TerminalVt220 => "VT220",
                    DeviceModelType.TerminalDasherD2 => "D2",
                    _ => "VT100"
                };
                if (VtTerminal == null || !string.Equals(VtTerminal.Session.TerminalType, expectedType, StringComparison.OrdinalIgnoreCase))
                {
                    VtTerminal?.Dispose();
                    VtTerminal = new VtTerminalRuntime(expectedType);
                }
            }
            else if (CatalogEntry.Category == DeviceCategory.Terminal)
            {
                ClearAllExcept("3270");
                if (Terminal == null)
                    Terminal = new TerminalRuntime(CatalogEntry.Key);
                else
                    Terminal.CrtRenderer.MonochromeGreen = false;
            }
            else if (CatalogEntry.ModelType == DeviceModelType.DecwriterIII || CatalogEntry.ModelType == DeviceModelType.TeletypeAsr33)
            {
                ClearAllExcept("hardcopy");
                bool isAsr = CatalogEntry.ModelType == DeviceModelType.TeletypeAsr33;
                int cols = isAsr ? 80 : 132;
                if (Hardcopy == null || Hardcopy.ColumnWidth != cols || Hardcopy.HasPaperTape != isAsr)
                {
                    Hardcopy?.Dispose();
                    Hardcopy = new HardcopyTerminalRuntime(cols, hasPaperTape: isAsr);
                }
            }
            else if (CatalogEntry.ModelType == DeviceModelType.Keypunch029)
            {
                ClearAllExcept("keypunch");
                Keypunch ??= new Keypunch029Runtime();
            }
            else if (CatalogEntry.ModelType == DeviceModelType.CardReader3505)
            {
                ClearAllExcept("reader");
                CardReader ??= new CardReader3505Runtime();
            }
            else if (CatalogEntry.ModelType == DeviceModelType.NjeRjeStation)
            {
                ClearAllExcept("njerje");
                NjeRje ??= new NjeRjeRuntime();
            }
            else
            {
                ClearAllExcept("printer");
                Printer ??= new PrinterRuntime();
            }
        }

        private void BindRuntimeVisuals()
        {
            if (Terminal != null) Terminal.BindVisuals(VisualRoot, Data, CatalogEntry);
            else if (VtTerminal != null) VtTerminal.BindVisuals(VisualRoot);
            else if (Hardcopy != null) Hardcopy.BindVisuals(VisualRoot);
            else if (Printer != null) Printer.BindVisuals(VisualRoot, Data, CatalogEntry);
            else if (Keypunch != null) Keypunch.BindVisuals(VisualRoot);
            else if (CardReader != null) CardReader.BindVisuals(VisualRoot);
            else if (NjeRje != null) NjeRje.BindVisuals(VisualRoot, Data);
            else if (Lighting != null) Lighting.BindVisuals(VisualRoot);
        }

        public async Task<bool> ConnectAsync()
        {
            if (Terminal != null) return await Terminal.ConnectAsync(Data, CatalogEntry);
            if (VtTerminal != null) return await VtTerminal.ConnectAsync(Data);
            if (Hardcopy != null) return await Hardcopy.ConnectAsync(Data);
            if (Printer != null) return await Printer.ConnectAsync(Data);
            if (NjeRje != null) return await NjeRje.ConnectAsync(Data);
            return false;
        }

        public void Disconnect()
        {
            Terminal?.Disconnect(Data, CatalogEntry);
            VtTerminal?.Disconnect();
            Hardcopy?.Disconnect();
            Printer?.Disconnect();
            NjeRje?.Disconnect();
        }

        public override void _Process(double delta)
        {
            if (Terminal != null) Terminal.Tick(delta, Data, CatalogEntry);
            else if (VtTerminal != null) VtTerminal.Tick(delta);
            else if (Hardcopy != null) Hardcopy.Tick(delta);
            else if (Printer != null) Printer.Tick(delta);
            else if (Keypunch != null) Keypunch.Tick(delta);
            else if (CardReader != null) CardReader.Tick(delta);
            else if (NjeRje != null) NjeRje.Tick(delta);
            else if (Lighting != null) Lighting.Tick(delta);
        }

        public override void _ExitTree()
        {
            Terminal?.Dispose(); Terminal = null;
            NjeRje?.Dispose(); NjeRje = null;
            VtTerminal?.Dispose(); VtTerminal = null;
            Hardcopy?.Dispose(); Hardcopy = null;
            Printer?.Dispose(); Printer = null;
            Keypunch?.Dispose(); Keypunch = null;
            CardReader?.Dispose(); CardReader = null;
            Lighting?.Dispose(); Lighting = null;
        }

        private void UpdateColliderBox()
        {
            foreach (Node child in ColliderBody.GetChildren())
                child.QueueFree();

            float h = CatalogEntry.HeightMeters;
            if (CatalogEntry.FootprintParts != null && CatalogEntry.FootprintParts.Length > 0)
            {
                for (int i = 0; i < CatalogEntry.FootprintParts.Length; i++)
                {
                    var part = CatalogEntry.FootprintParts[i];
                    var colShape = new CollisionShape3D
                    {
                        Name = $"WallBox_{i}",
                        Position = new Vector3(part.LocalX, h * 0.5f, part.LocalZ),
                        Shape = new BoxShape3D { Size = new Vector3(part.Width, h, part.Depth) }
                    };
                    ColliderBody.AddChild(colShape);
                }
                return;
            }

            float w = Data != null ? Data.EffectiveWidth(CatalogEntry) : CatalogEntry.WidthMeters;
            float d = CatalogEntry.DepthMeters;

            // Lighting fixtures mount high on walls/ceiling so players walk freely underneath
            if (CatalogEntry.ModelType == DeviceModelType.WallSconce)
            {
                ColliderBody.AddChild(new CollisionShape3D
                {
                    Name = "SconceHitBox",
                    Position = new Vector3(0f, 2.38f, 0f),
                    Shape = new BoxShape3D { Size = new Vector3(0.24f, 0.34f, 0.24f) }
                });
                return;
            }
            if (CatalogEntry.ModelType == DeviceModelType.DiscoBall)
            {
                ColliderBody.AddChild(new CollisionShape3D
                {
                    Name = "DiscoHitBox",
                    Position = new Vector3(0f, Mathf.Max(2.2f, h - 0.58f), 0f),
                    Shape = new SphereShape3D { Radius = 0.28f }
                });
                return;
            }

            var boxShape = new CollisionShape3D
            {
                Name = "HitBox",
                Position = new Vector3(0f, h * 0.5f, 0f),
                Shape = new BoxShape3D { Size = new Vector3(w, h, d) }
            };
            ColliderBody.AddChild(boxShape);
        }

        private void EnsureSelectionIndicators(DeviceMaterialPalette palette)
        {
            SelectionRing?.QueueFree();
            FrontChevron?.QueueFree();

            float w = (Data != null ? Data.EffectiveWidth(CatalogEntry) : CatalogEntry.WidthMeters) + 0.14f;
            float d = CatalogEntry.DepthMeters + 0.14f;

            SelectionRing = new MeshInstance3D
            {
                Name = "SelectionOutline",
                Mesh = new BoxMesh { Size = new Vector3(w, 0.025f, d) },
                MaterialOverride = palette.SelectionOutline,
                Position = new Vector3(0f, 0.015f, 0f),
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(SelectionRing);

            FrontChevron = new MeshInstance3D
            {
                Name = "FrontIndicator",
                Mesh = new BoxMesh { Size = new Vector3(w * 0.6f, 0.03f, 0.08f) },
                MaterialOverride = palette.HoverOutline,
                Position = new Vector3(0f, 0.02f, d * 0.5f + 0.06f),
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(FrontChevron);
        }

        public void SetHighlight(bool selected, bool hovered, DeviceMaterialPalette palette)
        {
            if (SelectionRing != null)
            {
                SelectionRing.Visible = selected || hovered;
                SelectionRing.MaterialOverride = selected ? palette.SelectionOutline : palette.HoverOutline;
            }
            if (FrontChevron != null)
            {
                FrontChevron.Visible = selected;
            }
        }
    }
}
