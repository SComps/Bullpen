using System.Collections.Generic;
using Godot;

namespace BullPen.Devices
{
    public sealed class DeviceMaterialPalette
    {
        public StandardMaterial3D IbmBlue { get; private set; }
        public StandardMaterial3D OffWhite { get; private set; }
        public StandardMaterial3D PebbleGrey { get; private set; }
        public StandardMaterial3D Charcoal { get; private set; }
        public StandardMaterial3D MatteBlack { get; private set; }
        public StandardMaterial3D Aluminum { get; private set; }
        public StandardMaterial3D SteelFrame { get; private set; }
        public StandardMaterial3D ClearAcrylic { get; private set; }
        public StandardMaterial3D Desk { get; private set; }
        public StandardMaterial3D Greenbar { get; private set; }
        public StandardMaterial3D ManilaCard { get; private set; }
        public StandardMaterial3D Led { get; private set; }
        public StandardMaterial3D Screen3279 { get; private set; }
        public StandardMaterial3D KeyboardTop { get; private set; }
        public StandardMaterial3D ModelM122Top { get; private set; }
        public StandardMaterial3D Ctrl1403 { get; private set; }
        public StandardMaterial3D Pod3287 { get; private set; }
        public StandardMaterial3D Chart3287 { get; private set; }
        public StandardMaterial3D Status3278 { get; private set; }
        public StandardMaterial3D ButtonBlue { get; private set; }
        public StandardMaterial3D ButtonRed { get; private set; }
        public StandardMaterial3D ButtonGreen { get; private set; }
        public StandardMaterial3D ButtonGrey { get; private set; }
        public StandardMaterial3D Badge1403 { get; private set; }
        public StandardMaterial3D Badge3287 { get; private set; }
        public StandardMaterial3D Badge029 { get; private set; }
        public StandardMaterial3D Switch029 { get; private set; }
        public StandardMaterial3D Badge3505 { get; private set; }
        public StandardMaterial3D Ctrl3505 { get; private set; }
        public StandardMaterial3D PunchCardFaceManila { get; private set; }
        public StandardMaterial3D PunchCardFaceBlue { get; private set; }
        public StandardMaterial3D BadgeVt100 { get; private set; }
        public StandardMaterial3D BadgeVt220 { get; private set; }
        public StandardMaterial3D BadgeDecwriter { get; private set; }
        public StandardMaterial3D DecwriterLegendCard { get; private set; }
        public StandardMaterial3D FanfoldPaper { get; private set; }
        public StandardMaterial3D Asr33FrontTrim { get; private set; }
        public StandardMaterial3D Asr33HoodLogo { get; private set; }

        public StandardMaterial3D SelectionOutline { get; private set; }
        public StandardMaterial3D HoverOutline { get; private set; }

        private readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>();

        public static DeviceMaterialPalette CreateDefault()
        {
            var p = new DeviceMaterialPalette();
            p.Initialize();
            return p;
        }

        private void Initialize()
        {
            IbmBlue = MakeLit(new Color(0.095f, 0.34f, 0.58f), null, 0.28f, 0.58f);
            OffWhite = MakeLit(new Color(0.82f, 0.80f, 0.74f), null, 0.08f, 0.38f);
            PebbleGrey = MakeLit(new Color(0.46f, 0.48f, 0.50f), null, 0.18f, 0.40f);
            Charcoal = MakeLit(new Color(0.12f, 0.13f, 0.15f), null, 0.38f, 0.45f);
            MatteBlack = MakeLit(new Color(0.10f, 0.105f, 0.115f), null, 0.14f, 0.24f);
            Aluminum = MakeLit(new Color(0.72f, 0.74f, 0.77f), null, 0.85f, 0.72f);
            SteelFrame = MakeLit(new Color(0.53f, 0.52f, 0.49f), null, 0.72f, 0.56f);
            ClearAcrylic = MakeTransparent(new Color(0.72f, 0.78f, 0.82f, 0.30f), 0.90f);
            Desk = MakeLit(new Color(0.55f, 0.50f, 0.42f), null, 0.05f, 0.30f);

            Greenbar = MakeLit(Colors.White, LoadTex("res://Assets/Textures/proc_greenbar_form.png"), 0.0f, 0.16f);
            ManilaCard = MakeLit(new Color(0.88f, 0.82f, 0.66f), null, 0.02f, 0.20f);
            Led = MakeEmissive(new Color(0.95f, 0.65f, 0.10f), new Color(1.0f, 0.70f, 0.15f), 1.6f);

            Screen3279 = MakeLit(Colors.White, LoadTex("res://Assets/Textures/proc_3279_blank.png"), 0.0f, 0.05f, emissive: true, emEnergy: 0.25f);
            KeyboardTop = MakeLit(Colors.White, LoadTex("res://Assets/Textures/proc_3278_kbd.png"), 0.05f, 0.34f);
            ModelM122Top = MakeLit(Colors.White, LoadTex("res://Assets/Textures/model_m_122_top.png"), 0.04f, 0.28f);

            Ctrl1403 = MakeLit(Colors.White, LoadTex("res://Assets/Textures/proc_1403_ctrl.png"), 0.12f, 0.46f, emissive: true, emEnergy: 0.15f);
            Pod3287 = MakeLit(Colors.White, LoadTex("res://Assets/Textures/proc_3287_pod.png"), 0.12f, 0.44f, emissive: true, emEnergy: 0.24f);
            Chart3287 = MakeLit(Colors.White, LoadTex("res://Assets/Textures/proc_3287_chart.png"), 0.04f, 0.32f);
            Status3278 = MakeLit(Colors.White, LoadTex("res://Assets/Textures/proc_3278_status.png"), 0.08f, 0.38f);

            ButtonBlue = MakeLit(new Color(0.18f, 0.62f, 0.88f), null, 0.05f, 0.45f);
            ButtonRed = MakeLit(new Color(0.84f, 0.22f, 0.18f), null, 0.05f, 0.45f);
            ButtonGreen = MakeLit(new Color(0.14f, 0.62f, 0.34f), null, 0.05f, 0.45f);
            ButtonGrey = MakeLit(new Color(0.68f, 0.70f, 0.72f), null, 0.05f, 0.40f);

            Badge1403 = MakeLit(Colors.White, LoadTex("res://Assets/Textures/proc_badge_1403.png"), 0.65f, 0.68f);
            Badge3287 = MakeLit(Colors.White, LoadTex("res://Assets/Textures/proc_badge_3287.png"), 0.65f, 0.68f);
            Badge029 = MakeLit(Colors.White, Build029BadgeTexture(), 0.55f, 0.65f);
            Switch029 = MakeLit(Colors.White, Build029SwitchPanelTexture(), 0.50f, 0.60f);
            Badge3505 = MakeLit(Colors.White, Build3505BadgeTexture(), 0.60f, 0.68f);
            Ctrl3505 = MakeLit(Colors.White, Build3505OperatorPanelTexture(), 0.15f, 0.48f, emissive: true, emEnergy: 0.28f);
            PunchCardFaceManila = MakeLit(Colors.White, BuildPunchCardFaceTexture(blueHeader: false), 0.02f, 0.16f);
            PunchCardFaceBlue = MakeLit(Colors.White, BuildPunchCardFaceTexture(blueHeader: true), 0.02f, 0.16f);
            BadgeVt100 = MakeLit(Colors.White, BuildDecBadgeTexture("VT100", darkBg: true, accentR: 214, accentG: 86, accentB: 52), 0.18f, 0.42f);
            BadgeVt220 = MakeLit(Colors.White, BuildDecBadgeTexture("VT220", darkBg: false, accentR: 48, accentG: 44, accentB: 38), 0.20f, 0.35f);
            BadgeDecwriter = MakeLit(Colors.White, BuildDecBadgeTexture("DECWRITER III", darkBg: true, accentR: 224, accentG: 94, accentB: 48), 0.12f, 0.36f);
            DecwriterLegendCard = MakeLit(Colors.White, BuildDecwriterLegendTexture(), 0.04f, 0.24f);
            FanfoldPaper = MakeLit(Colors.White, BuildFanfoldPaperTexture(), 0.0f, 0.12f, doubleSided: true);
            Asr33FrontTrim = MakeLit(Colors.White, BuildAsr33FrontTrimTexture(), 0.65f, 0.58f);
            Asr33HoodLogo = MakeLit(Colors.White, BuildAsr33HoodLogoTexture(), 0.04f, 0.32f);

            SelectionOutline = MakeEmissive(new Color(1.0f, 0.78f, 0.18f), new Color(1.0f, 0.78f, 0.18f), 1.4f);
            SelectionOutline.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            SelectionOutline.AlbedoColor = new Color(1.0f, 0.78f, 0.18f, 0.55f);

            HoverOutline = MakeEmissive(new Color(0.25f, 0.88f, 1.0f), new Color(0.25f, 0.88f, 1.0f), 1.1f);
            HoverOutline.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            HoverOutline.AlbedoColor = new Color(0.25f, 0.88f, 1.0f, 0.40f);
        }

        public Texture2D LoadTex(string resPath)
        {
            if (string.IsNullOrEmpty(resPath)) return null;
            if (_texCache.TryGetValue(resPath, out var cached)) return cached;
            if (!ResourceLoader.Exists(resPath))
            {
                GD.PushWarning($"[DeviceMaterialPalette] Texture not found: {resPath}");
                return null;
            }
            var tex = ResourceLoader.Load<Texture2D>(resPath);
            _texCache[resPath] = tex;
            return tex;
        }

        private static readonly Dictionary<long, StandardMaterial3D> _sharedLitCache = new Dictionary<long, StandardMaterial3D>(128);

        public static StandardMaterial3D MakeLit(
            Color baseCol,
            Texture2D tex,
            float metallic,
            float smoothness,
            bool emissive = false,
            float emEnergy = 0f,
            bool doubleSided = false)
        {
            if (tex == null && !emissive)
            {
                long key = ((long)(byte)Mathf.RoundToInt(baseCol.R * 255f) << 40)
                         | ((long)(byte)Mathf.RoundToInt(baseCol.G * 255f) << 32)
                         | ((long)(byte)Mathf.RoundToInt(baseCol.B * 255f) << 24)
                         | ((long)(byte)Mathf.RoundToInt(baseCol.A * 255f) << 16)
                         | ((long)(byte)Mathf.RoundToInt(metallic * 100f) << 8)
                         | ((long)(byte)Mathf.RoundToInt(smoothness * 100f) << 1)
                         | (doubleSided ? 1L : 0L);
                if (_sharedLitCache.TryGetValue(key, out var cached) && GodotObject.IsInstanceValid(cached))
                    return cached;

                var shared = new StandardMaterial3D
                {
                    AlbedoColor = baseCol,
                    Metallic = metallic,
                    Roughness = Mathf.Clamp(1.0f - smoothness, 0.04f, 1.0f),
                    CullMode = doubleSided ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back
                };
                _sharedLitCache[key] = shared;
                return shared;
            }

            var mat = new StandardMaterial3D
            {
                AlbedoColor = baseCol,
                Metallic = metallic,
                Roughness = Mathf.Clamp(1.0f - smoothness, 0.04f, 1.0f),
                CullMode = doubleSided ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back
            };
            if (tex != null)
            {
                mat.AlbedoTexture = tex;
                mat.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
                if (emissive && emEnergy > 0f)
                {
                    mat.EmissionEnabled = true;
                    mat.Emission = Colors.White;
                    mat.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply;
                    mat.EmissionTexture = tex;
                    mat.EmissionEnergyMultiplier = emEnergy;
                }
            }
            return mat;
        }

        public static StandardMaterial3D MakeEmissive(Color baseCol, Color emissionCol, float energy)
        {
            return new StandardMaterial3D
            {
                AlbedoColor = baseCol,
                Roughness = 0.25f,
                EmissionEnabled = true,
                Emission = emissionCol,
                EmissionEnergyMultiplier = energy
            };
        }

        private static ImageTexture Build3505BadgeTexture()
        {
            const int w = 256, h = 64;
            var px = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
            {
                int grain = ((y * 13) & 7) - 3;
                for (int x = 0; x < w; x++)
                {
                    bool border = x < 4 || x >= w - 4 || y < 4 || y >= h - 4;
                    bool blueStrip = !border && x < 84;
                    int off = (y * w + x) * 4;
                    if (border)
                    {
                        px[off] = 42; px[off + 1] = 46; px[off + 2] = 52; px[off + 3] = 255;
                    }
                    else if (blueStrip)
                    {
                        px[off] = 22; px[off + 1] = 88; px[off + 2] = 156; px[off + 3] = 255;
                    }
                    else
                    {
                        byte v = (byte)Mathf.Clamp(212 + grain, 0, 255);
                        px[off] = v; px[off + 1] = (byte)Mathf.Clamp(v + 3, 0, 255); px[off + 2] = (byte)Mathf.Clamp(v + 6, 0, 255); px[off + 3] = 255;
                    }
                }
            }
            FillTexRect(px, w, h, 18, 20, 48, 24, 240, 244, 250);
            // Stylized "3505" bars on silver plate
            FillTexRect(px, w, h, 100, 18, 24, 28, 28, 32, 38);
            FillTexRect(px, w, h, 134, 18, 24, 28, 28, 32, 38);
            FillTexRect(px, w, h, 168, 18, 24, 28, 28, 32, 38);
            FillTexRect(px, w, h, 174, 24, 12, 16, 212, 215, 218);
            FillTexRect(px, w, h, 202, 18, 24, 28, 28, 32, 38);
            var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        private static ImageTexture Build3505OperatorPanelTexture()
        {
            const int w = 512, h = 256;
            var px = new byte[w * h * 4];
            FillTexRect(px, w, h, 0, 0, w, h, 26, 29, 34);
            FillTexRect(px, w, h, 4, 4, w - 8, h - 8, 36, 40, 46);
            // Top dark status window strip
            FillTexRect(px, w, h, 20, 18, w - 40, 52, 14, 18, 16);
            // Green status readout glow bars
            FillTexRect(px, w, h, 195, 34, 240, 18, 45, 195, 90);
            // 2 rows of classic IBM 3505 pushbuttons (Start/Green, Stop/Red, NPRO/Blue, End-of-File/Amber, Check Reset/White)
            byte[][] row1 = { new byte[]{42,165,80}, new byte[]{205,52,44}, new byte[]{52,132,210}, new byte[]{215,155,40}, new byte[]{215,218,222} };
            for (int i = 0; i < 5; i++)
            {
                int bx = 34 + i * 90;
                FillTexRect(px, w, h, bx, 96, 68, 52, 18, 20, 24);
                FillTexRect(px, w, h, bx + 4, 100, 60, 44, row1[i][0], row1[i][1], row1[i][2]);
                FillTexRect(px, w, h, bx, 170, 68, 52, 18, 20, 24);
                FillTexRect(px, w, h, bx + 4, 174, 60, 44, 68, 118, 172);
            }
            var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        private static ImageTexture Build029BadgeTexture()
        {
            const int w = 256, h = 64;
            var px = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
            {
                int grain = ((y * 13) & 7) - 3;
                for (int x = 0; x < w; x++)
                {
                    bool border = x < 4 || x >= w - 4 || y < 4 || y >= h - 4;
                    bool blueStrip = !border && x < 88;
                    int off = (y * w + x) * 4;
                    if (border)
                    {
                        px[off] = 42; px[off + 1] = 46; px[off + 2] = 52; px[off + 3] = 255;
                    }
                    else if (blueStrip)
                    {
                        px[off] = 22; px[off + 1] = 88; px[off + 2] = 156; px[off + 3] = 255;
                    }
                    else
                    {
                        byte v = (byte)Mathf.Clamp(212 + grain, 0, 255);
                        px[off] = v; px[off + 1] = (byte)Mathf.Clamp(v + 3, 0, 255); px[off + 2] = (byte)Mathf.Clamp(v + 6, 0, 255); px[off + 3] = 255;
                    }
                }
            }
            // Simple blocky "IBM" and "029" bars
            FillTexRect(px, w, h, 20, 20, 48, 24, 240, 244, 250);
            FillTexRect(px, w, h, 108, 18, 28, 28, 28, 32, 38);
            FillTexRect(px, w, h, 114, 24, 16, 16, 212, 215, 218);
            FillTexRect(px, w, h, 148, 18, 28, 28, 28, 32, 38);
            FillTexRect(px, w, h, 148, 24, 22, 6, 212, 215, 218);
            FillTexRect(px, w, h, 154, 34, 22, 6, 212, 215, 218);
            FillTexRect(px, w, h, 188, 18, 28, 28, 28, 32, 38);
            FillTexRect(px, w, h, 194, 24, 16, 8, 212, 215, 218);
            FillTexRect(px, w, h, 188, 36, 22, 6, 212, 215, 218);

            var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        private static ImageTexture Build029SwitchPanelTexture()
        {
            const int w = 512, h = 160;
            var px = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
            {
                int grain = ((y * 19) & 7) - 3;
                for (int x = 0; x < w; x++)
                {
                    int off = (y * w + x) * 4;
                    px[off] = (byte)Mathf.Clamp(204 + grain, 0, 255);
                    px[off + 1] = (byte)Mathf.Clamp(208 + grain, 0, 255);
                    px[off + 2] = (byte)Mathf.Clamp(212 + grain, 0, 255);
                    px[off + 3] = 255;
                }
            }
            FillTexRect(px, w, h, 118, 0, 3, h, 82, 86, 92);
            FillTexRect(px, w, h, 388, 0, 3, h, 82, 86, 92);
            FillTexRect(px, w, h, 0, 0, w, 4, 235, 238, 240);
            FillTexRect(px, w, h, 0, h - 4, w, 4, 82, 86, 92);
            // Switch legend tick marks
            int[] swCols = { 62, 160, 218, 276, 334, 446 };
            foreach (int sx in swCols)
            {
                FillTexRect(px, w, h, sx - 12, 26, 24, 8, 32, 34, 38);
                FillTexRect(px, w, h, sx - 16, 126, 32, 8, 32, 34, 38);
            }
            var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        private static ImageTexture BuildPunchCardFaceTexture(bool blueHeader)
        {
            const int w = 512, h = 224;
            var px = new byte[w * h * 4];
            byte bgR = blueHeader ? (byte)174 : (byte)228;
            byte bgG = blueHeader ? (byte)204 : (byte)214;
            byte bgB = blueHeader ? (byte)224 : (byte)178;
            byte stR = blueHeader ? (byte)102 : (byte)204;
            byte stG = blueHeader ? (byte)152 : (byte)188;
            byte stB = blueHeader ? (byte)192 : (byte)148;

            FillTexRect(px, w, h, 0, 0, w, h, bgR, bgG, bgB);
            FillTexRect(px, w, h, 0, 8, w, 16, stR, stG, stB);
            // Clipped top-left corner
            for (int y = 0; y < 22; y++)
                for (int x = 0; x < 22 - y; x++)
                    FillTexRect(px, w, h, x, y, 1, 1, 142, 138, 128);
            // Printed micro-grid rows & realistic rectangular Hollerith holes
            for (int row = 0; row < 10; row++)
            {
                int ry = 42 + row * 17;
                for (int col = 0; col < 76; col++)
                {
                    int cx = 18 + col * 6;
                    FillTexRect(px, w, h, cx, ry, 2, 3, 125, 118, 102);
                    if (((col * 17 + row * 31) & 15) == 0 && col < 48)
                        FillTexRect(px, w, h, cx, ry - 2, 3, 9, 34, 32, 30);
                }
            }
            var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        private static ImageTexture BuildDecBadgeTexture(string modelText, bool darkBg, byte accentR, byte accentG, byte accentB)
        {
            const int w = 512, h = 96;
            var px = new byte[w * h * 4];
            byte bgR = darkBg ? (byte)28 : (byte)196;
            byte bgG = darkBg ? (byte)27 : (byte)184;
            byte bgB = darkBg ? (byte)26 : (byte)156;
            byte blkR = darkBg ? (byte)230 : (byte)64;
            byte blkG = darkBg ? (byte)228 : (byte)60;
            byte blkB = darkBg ? (byte)220 : (byte)54;
            byte chR = darkBg ? (byte)26 : (byte)214;
            byte chG = darkBg ? (byte)26 : (byte)204;
            byte chB = darkBg ? (byte)26 : (byte)182;

            FillTexRect(px, w, h, 0, 0, w, h, bgR, bgG, bgB);
            // Subtle border
            byte br = darkBg ? (byte)54 : (byte)138;
            byte bg = darkBg ? (byte)52 : (byte)128;
            byte bb = darkBg ? (byte)48 : (byte)108;
            FillTexRect(px, w, h, 0, 0, w, 4, br, bg, bb);
            FillTexRect(px, w, h, 0, h - 4, w, 4, br, bg, bb);
            FillTexRect(px, w, h, 0, 0, 4, h, br, bg, bb);
            FillTexRect(px, w, h, w - 4, 0, 4, h, br, bg, bb);

            // Classic 7-block "digital" logo on left
            string dig = "DIGITAL";
            int bx = 18;
            for (int i = 0; i < dig.Length; i++)
            {
                FillTexRect(px, w, h, bx, 20, 26, 56, blkR, blkG, blkB);
                DrawTinyChar(px, w, h, dig[i], bx + 5, 32, 3, chR, chG, chB);
                bx += 30;
            }

            // Model string on right
            int tx = bx + 16;
            int scale = modelText.Length > 7 ? 3 : 5;
            int ty = modelText.Length > 7 ? 36 : 28;
            DrawTinyString(px, w, h, modelText, tx, ty, scale, accentR, accentG, accentB);

            var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        private static ImageTexture BuildDecwriterLegendTexture()
        {
            const int w = 256, h = 384;
            var px = new byte[w * h * 4];
            FillTexRect(px, w, h, 0, 0, w, h, 44, 46, 50);
            // White border frame
            FillTexRect(px, w, h, 6, 6, w - 12, 2, 180, 184, 190);
            FillTexRect(px, w, h, 6, h - 8, w - 12, 2, 180, 184, 190);
            FillTexRect(px, w, h, 6, 6, 2, h - 12, 180, 184, 190);
            FillTexRect(px, w, h, w - 8, 6, 2, h - 12, 180, 184, 190);

            // Header bar
            FillTexRect(px, w, h, 14, 14, w - 28, 12, 195, 198, 204);
            // Multi-column feature setup lines matching DECWRITE-III-keyboard.webp
            for (int row = 0; row < 28; row++)
            {
                int y = 34 + row * 12;
                if (y >= h - 16) break;
                // Left index number
                FillTexRect(px, w, h, 14, y, 14, 5, 220, 224, 230);
                // Middle feature description bar (varied length)
                int len1 = 68 + ((row * 29) % 34);
                FillTexRect(px, w, h, 36, y, len1, 4, 192, 196, 202);
                // Right column option bar
                int len2 = 44 + ((row * 17) % 36);
                FillTexRect(px, w, h, 148, y, len2, 4, 178, 182, 188);
            }

            var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        private static ImageTexture BuildFanfoldPaperTexture()
        {
            const int w = 512, h = 512;
            var px = new byte[w * h * 4];
            // Clean off-white continuous form paper with faint horizontal lines and tractor pinholes on left/right
            for (int y = 0; y < h; y++)
            {
                bool greenBand = ((y / 24) & 1) == 0;
                bool foldLine = (y == 170 || y == 340);
                for (int x = 0; x < w; x++)
                {
                    int off = (y * w + x) * 4;
                    byte r = greenBand ? (byte)242 : (byte)235;
                    byte g = greenBand ? (byte)241 : (byte)237;
                    byte b = greenBand ? (byte)234 : (byte)228;
                    if (foldLine) { r -= 16; g -= 16; b -= 14; }
                    // Vertical perf tear lines near margins
                    if ((x == 28 || x == w - 29) && ((y & 7) < 4))
                    {
                        r = 180; g = 178; b = 172;
                    }
                    px[off] = r; px[off + 1] = g; px[off + 2] = b; px[off + 3] = 255;
                }
            }
            // Tractor pinholes along left and right edges
            for (int y = 10; y < h; y += 22)
            {
                DrawCircle(px, w, h, 14, y, 5, 42, 40, 38);
                DrawCircle(px, w, h, w - 15, y, 5, 42, 40, 38);
            }
            var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        private static ImageTexture BuildAsr33FrontTrimTexture()
        {
            const int w = 1024, h = 96;
            var px = new byte[w * h * 4];
            // Brushed aluminum grain
            for (int y = 0; y < h; y++)
            {
                int grain = ((y * 17) & 7) - 3;
                for (int x = 0; x < w; x++)
                {
                    int off = (y * w + x) * 4;
                    byte v = (byte)Mathf.Clamp(182 + grain, 0, 255);
                    px[off] = v; px[off + 1] = (byte)Mathf.Clamp(v + 2, 0, 255); px[off + 2] = (byte)Mathf.Clamp(v + 3, 0, 255); px[off + 3] = 255;
                }
            }
            // Top and bottom bevel shadow
            FillTexRect(px, w, h, 0, 0, w, 4, 218, 220, 222);
            FillTexRect(px, w, h, 0, h - 5, w, 5, 92, 94, 96);

            // Classic widely-spaced "T  E  L  E  T  Y  P  E" lettering across left-to-center
            string tty = "TELETYPE";
            for (int i = 0; i < tty.Length; i++)
                DrawTinyChar(px, w, h, tty[i], 68 + i * 74, 34, 4, 38, 38, 40);

            // Mode dial labels on right side
            DrawTinyString(px, w, h, "OFF", 842, 10, 2, 42, 42, 44);
            DrawTinyString(px, w, h, "LINE", 772, 42, 2, 42, 42, 44);
            DrawTinyString(px, w, h, "LOCAL", 902, 42, 2, 42, 42, 44);

            var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        private static ImageTexture BuildAsr33HoodLogoTexture()
        {
            const int w = 256, h = 128;
            var px = new byte[w * h * 4];
            // Cream background matching ASR-33 hood
            FillTexRect(px, w, h, 0, 0, w, h, 232, 220, 184);
            // "TELETYPE" micro text above emblem
            DrawTinyString(px, w, h, "TELETYPE", 44, 18, 3, 36, 34, 32);
            // Iconic winged-T Teletype emblem
            FillTexRect(px, w, h, 40, 48, 176, 12, 34, 32, 30);
            FillTexRect(px, w, h, 80, 56, 96, 44, 34, 32, 30);
            DrawCircle(px, w, h, 128, 78, 18, 232, 220, 184);
            DrawCircle(px, w, h, 128, 78, 10, 34, 32, 30);
            FillTexRect(px, w, h, 40, 96, 48, 8, 34, 32, 30);
            FillTexRect(px, w, h, 168, 96, 48, 8, 34, 32, 30);

            var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        private static void DrawCircle(byte[] px, int w, int h, int cx, int cy, int rad, byte r, byte g, byte b)
        {
            int r2 = rad * rad;
            for (int dy = -rad; dy <= rad; dy++)
            {
                int y = cy + dy;
                if (y < 0 || y >= h) continue;
                for (int dx = -rad; dx <= rad; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    int x = cx + dx;
                    if (x < 0 || x >= w) continue;
                    int off = (y * w + x) * 4;
                    px[off] = r; px[off + 1] = g; px[off + 2] = b; px[off + 3] = 255;
                }
            }
        }

        private static void DrawTinyString(byte[] px, int w, int h, string text, int x, int y, int scale, byte r, byte g, byte b)
        {
            int cx = x;
            for (int i = 0; i < text.Length; i++)
            {
                DrawTinyChar(px, w, h, text[i], cx, y, scale, r, g, b);
                cx += 6 * scale;
            }
        }

        private static void DrawTinyChar(byte[] px, int w, int h, char ch, int x, int y, int scale, byte r, byte g, byte b)
        {
            string[] glyph = char.ToUpperInvariant(ch) switch
            {
                'A' => new[] { ".###.", "#...#", "#####", "#...#", "#...#" },
                'C' => new[] { ".####", "#....", "#....", "#....", ".####" },
                'D' => new[] { "####.", "#...#", "#...#", "#...#", "####." },
                'E' => new[] { "#####", "#....", "####.", "#....", "#####" },
                'F' => new[] { "#####", "#....", "####.", "#....", "#...." },
                'G' => new[] { ".####", "#....", "#..##", "#...#", ".####" },
                'I' => new[] { ".###.", "..#..", "..#..", "..#..", ".###." },
                'L' => new[] { "#....", "#....", "#....", "#....", "#####" },
                'N' => new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#" },
                'O' => new[] { ".###.", "#...#", "#...#", "#...#", ".###." },
                'P' => new[] { "####.", "#...#", "####.", "#....", "#...." },
                'R' => new[] { "####.", "#...#", "####.", "#..#.", "#...#" },
                'T' => new[] { "#####", "..#..", "..#..", "..#..", "..#.." },
                'V' => new[] { "#...#", "#...#", "#...#", ".#.#.", "..#.." },
                'W' => new[] { "#...#", "#...#", "#.#.#", "##.##", "#...#" },
                'Y' => new[] { "#...#", ".#.#.", "..#..", "..#..", "..#.." },
                '0' => new[] { ".###.", "#..##", "#.#.#", "##..#", ".###." },
                '1' => new[] { "..#..", ".##..", "..#..", "..#..", ".###." },
                '2' => new[] { ".###.", "#...#", "..##.", ".#...", "#####" },
                _   => new[] { ".....", ".....", ".....", ".....", "....." }
            };
            for (int row = 0; row < 5; row++)
            {
                for (int col = 0; col < 5; col++)
                {
                    if (glyph[row][col] == '#')
                        FillTexRect(px, w, h, x + col * scale, y + row * scale, scale, scale, r, g, b);
                }
            }
        }

        private static void FillTexRect(byte[] px, int w, int h, int x0, int y0, int rw, int rh, byte r, byte g, byte b)
        {
            for (int dy = 0; dy < rh; dy++)
            {
                int y = y0 + dy;
                if (y < 0 || y >= h) continue;
                int row = y * w * 4;
                for (int dx = 0; dx < rw; dx++)
                {
                    int x = x0 + dx;
                    if (x < 0 || x >= w) continue;
                    int off = row + x * 4;
                    px[off] = r; px[off + 1] = g; px[off + 2] = b; px[off + 3] = 255;
                }
            }
        }

        public static StandardMaterial3D MakeTransparent(Color tint, float smoothness)
        {
            return new StandardMaterial3D
            {
                AlbedoColor = tint,
                Roughness = Mathf.Clamp(1.0f - smoothness, 0.05f, 1.0f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.OpaqueOnly,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled
            };
        }
    }
}
