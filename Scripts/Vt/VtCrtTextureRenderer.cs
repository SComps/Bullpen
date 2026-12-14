using System;
using System.Collections.Generic;
using System.Text;
using Godot;

namespace BullPen.Vt
{
    public enum VtPhosphorMode
    {
        WhiteP4,
        GreenP31,
        AmberP3,
        AnsiColor
    }

    /// <summary>
    /// Hi-DPI CRT texture renderer for DEC VT100 and VT220 terminals (80-col & 132-col).
    /// Supports P4 White, P31 Green, P3 Amber, and ANSI Color modes, DEC line-drawing
    /// characters, bold/dim/underline/reverse/blink, and mipmapped textures for sharp 3D display.
    /// </summary>
    public sealed class VtCrtTextureRenderer : IDisposable
    {
        public const int CellW80 = 16;
        public const int CellW132 = 12;
        public const int CellH = 40;

        public ImageTexture Texture { get; private set; }
        public VtPhosphorMode Phosphor { get; set; } = VtPhosphorMode.WhiteP4;

        private int _rows = 24;
        private int _cols = 80;
        private int _cellW = CellW80;
        private int _texW;
        private int _texH;
        private byte[] _rgba;
        private byte[] _bloomBright;
        private byte[] _bloomH;
        private byte[] _bloomOut;
        private Image _image;
        private VtCell[] _snap;
        private byte[] _lineAttrs;
        private byte[] _rowScratch;

        private static readonly Dictionary<int, Dictionary<char, byte[]>> _glyphCache = new();

        private readonly struct Rgb32
        {
            public readonly byte R, G, B;
            public Rgb32(byte r, byte g, byte b) { R = r; G = g; B = b; }
        }

        private static readonly Rgb32 BgDark = new Rgb32(7, 10, 9);

        public VtCrtTextureRenderer(VtPhosphorMode phosphor)
        {
            Phosphor = phosphor;
            EnsureDimensions(24, 80);
            RenderBlankStandby();
        }

        private void EnsureDimensions(int rows, int cols)
        {
            rows = Math.Max(24, rows);
            cols = cols == 132 ? 132 : 80;
            int cw = cols == 132 ? CellW132 : CellW80;
            if (Texture != null && _rows == rows && _cols == cols && _cellW == cw)
                return;

            _rows = rows;
            _cols = cols;
            _cellW = cw;
            _texW = _cols * _cellW;
            _texH = _rows * CellH;
            _rgba = new byte[_texW * _texH * 4];
            ClearBuffer(BgDark);

            _image = Image.CreateFromData(_texW, _texH, false, Image.Format.Rgba8, _rgba);
            Texture = ImageTexture.CreateFromImage(_image);
        }

        public void RenderBlankStandby()
        {
            EnsureDimensions(24, 80);
            for (int y = 0; y < _texH; y++)
            {
                float ny = ((float)y / _texH) * 2f - 1f;
                int rowOff = y * _texW * 4;
                float scan = (y & 1) == 0 ? 0.90f : 1.0f;
                for (int x = 0; x < _texW; x++)
                {
                    float nx = ((float)x / _texW) * 2f - 1f;
                    float vig = Mathf.Clamp(1.0f - (nx * nx * 0.25f + ny * ny * 0.25f), 0.55f, 1.0f);
                    float m = vig * scan;
                    int off = rowOff + x * 4;
                    _rgba[off] = (byte)Mathf.RoundToInt(11f * m);
                    _rgba[off + 1] = (byte)Mathf.RoundToInt(16f * m);
                    _rgba[off + 2] = (byte)Mathf.RoundToInt(15f * m);
                    _rgba[off + 3] = 255;
                }
            }
            Upload();
        }

        public void Render(VtSession session, bool cursorVisible)
        {
            if (session == null) return;
            session.Snapshot(ref _snap, out int rows, out int cols, out int curRow, out int curCol, out bool revScreen);
            session.SnapshotLineAttrs(ref _lineAttrs);
            EnsureDimensions(rows, cols);

            var glyphs = GetGlyphSet(_cellW);
            Rgb32 defFg = GetDefaultPhosphor(bold: false, dim: false);
            Rgb32 baseBg = revScreen ? defFg : BgDark;
            ClearBuffer(baseBg);

            for (int r = 0; r < rows; r++)
            {
                byte lineAttr = (_lineAttrs != null && r < _lineAttrs.Length) ? _lineAttrs[r] : VtSession.LineAttrNormal;
                int drawCols = lineAttr != VtSession.LineAttrNormal ? Math.Max(1, cols / 2) : cols;
                for (int c = 0; c < drawCols; c++)
                {
                    var cell = _snap[r * cols + c];
                    int x = c * _cellW;
                    int y = r * CellH;

                    bool bold = (cell.Attr & VtSession.AttrBold) != 0;
                    bool dim = (cell.Attr & VtSession.AttrDim) != 0;
                    bool underline = (cell.Attr & VtSession.AttrUnderline) != 0;
                    bool blink = (cell.Attr & VtSession.AttrBlink) != 0;
                    bool hidden = (cell.Attr & VtSession.AttrHidden) != 0;
                    bool rev = ((cell.Attr & VtSession.AttrReverse) != 0) ^ revScreen;

                    Rgb32 fg = ResolveFg(cell.FgColor, bold, dim);
                    Rgb32 bg = cell.BgColor > 0 && Phosphor == VtPhosphorMode.AnsiColor ? AnsiColor(cell.BgColor, false) : BgDark;

                    if (rev)
                    {
                        (fg, bg) = (bg, fg);
                        FillRect(x, y, _cellW, CellH, bg);
                    }
                    else if (cell.BgColor > 0 && Phosphor == VtPhosphorMode.AnsiColor)
                    {
                        FillRect(x, y, _cellW, CellH, bg);
                    }

                    bool isCursor = cursorVisible && r == curRow && c == curCol;
                    if (isCursor)
                    {
                        FillRect(x, y, _cellW, CellH - 2, fg);
                        fg = bg;
                    }

                    char ch = cell.Char;
                    if (!hidden && (!blink || cursorVisible) && ch > ' ')
                    {
                        if (!TryDrawBoxChar(ch, x, y, fg))
                            DrawGlyph(glyphs, ch, x, y, fg, bold);
                    }

                    if (!hidden && underline && (!blink || cursorVisible))
                        FillRect(x, y + CellH - 4, _cellW, 2, fg);
                }

                if (lineAttr != VtSession.LineAttrNormal)
                    ScaleDoubleSizeRow(r, lineAttr);
            }

            // CRT phosphor bloom (additive separable blur) — runs before scanlines
            ApplyCrtBloom();

            // Subtle CRT phosphor scanlines
            for (int y = 0; y < _texH; y += 2)
            {
                int rowOff = y * _texW * 4;
                for (int x = 0; x < _texW; x++)
                {
                    int off = rowOff + x * 4;
                    _rgba[off] = (byte)((_rgba[off] * 238) >> 8);
                    _rgba[off + 1] = (byte)((_rgba[off + 1] * 238) >> 8);
                    _rgba[off + 2] = (byte)((_rgba[off + 2] * 238) >> 8);
                }
            }

            Upload();
        }

        private Rgb32 GetDefaultPhosphor(bool bold, bool dim)
        {
            float m = bold ? 1.18f : (dim ? 0.62f : 1.0f);
            Rgb32 b = Phosphor switch
            {
                VtPhosphorMode.GreenP31 => new Rgb32(62, 238, 108),
                VtPhosphorMode.AmberP3 => new Rgb32(246, 176, 44),
                VtPhosphorMode.AnsiColor => new Rgb32(226, 232, 238),
                _ => new Rgb32(212, 228, 236) // Classic VT100 P4 cool white-blue phosphor
            };
            return new Rgb32(
                (byte)Math.Clamp((int)(b.R * m), 0, 255),
                (byte)Math.Clamp((int)(b.G * m), 0, 255),
                (byte)Math.Clamp((int)(b.B * m), 0, 255));
        }

        private Rgb32 ResolveFg(byte ansiIdx, bool bold, bool dim)
        {
            if (Phosphor != VtPhosphorMode.AnsiColor || ansiIdx == 0)
                return GetDefaultPhosphor(bold, dim);
            return AnsiColor(ansiIdx, bold);
        }

        private static Rgb32 AnsiColor(byte idx, bool bold)
        {
            int c = idx - 1;
            if (bold && c < 8) c += 8;
            return c switch
            {
                0 => new Rgb32(20, 22, 24),
                1 => new Rgb32(210, 62, 62),
                2 => new Rgb32(58, 208, 86),
                3 => new Rgb32(220, 188, 56),
                4 => new Rgb32(72, 134, 232),
                5 => new Rgb32(204, 86, 212),
                6 => new Rgb32(64, 208, 224),
                7 => new Rgb32(215, 220, 226),
                8 => new Rgb32(115, 122, 130),
                9 => new Rgb32(255, 92, 92),
                10 => new Rgb32(92, 252, 120),
                11 => new Rgb32(255, 238, 92),
                12 => new Rgb32(115, 174, 255),
                13 => new Rgb32(246, 126, 255),
                14 => new Rgb32(102, 245, 255),
                _ => new Rgb32(248, 250, 255)
            };
        }

        private void ClearBuffer(Rgb32 bg)
        {
            for (int i = 0; i < _rgba.Length; i += 4)
            {
                _rgba[i] = bg.R; _rgba[i + 1] = bg.G; _rgba[i + 2] = bg.B; _rgba[i + 3] = 255;
            }
        }

        /// <summary>
        /// Additive separable box-blur bloom pass for subtle CRT phosphor glow.
        /// Reuses pre-allocated scratch buffers (zero LOH allocations per blink/render)
        /// and uses a cache-friendly row-major vertical pass.
        /// </summary>
        private void ApplyCrtBloom()
        {
            const float Strength = 0.20f;
            const int W0 = 1, W1 = 3, W2 = 5;

            int w = _texW;
            int h = _texH;
            int pixels = w * h;
            if (_bloomBright == null || _bloomBright.Length != pixels)
            {
                _bloomBright = new byte[pixels];
                _bloomH = new byte[pixels];
                _bloomOut = new byte[pixels];
            }
            var bright = _bloomBright;
            var hBlur = _bloomH;
            var bloom = _bloomOut;

            // Extract max(R,G,B) brightness
            for (int i = 0; i < pixels; i++)
            {
                int o = i * 4;
                byte m = _rgba[o] > _rgba[o + 1] ? _rgba[o] : _rgba[o + 1];
                if (_rgba[o + 2] > m) m = _rgba[o + 2];
                bright[i] = m;
            }

            // Horizontal pass (row-major)
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    int b0 = bright[row + Math.Max(x - 2, 0)];
                    int b1 = bright[row + Math.Max(x - 1, 0)];
                    int b2 = bright[row + x];
                    int b3 = bright[row + Math.Min(x + 1, w - 1)];
                    int b4 = bright[row + Math.Min(x + 2, w - 1)];
                    hBlur[row + x] = (byte)((b0 * W0 + b1 * W1 + b2 * W2 + b3 * W1 + b4 * W0) / 13);
                }
            }

            // Vertical pass (row-major for L1 cache locality)
            for (int y = 0; y < h; y++)
            {
                int r0 = Math.Max(y - 2, 0) * w;
                int r1 = Math.Max(y - 1, 0) * w;
                int r2 = y * w;
                int r3 = Math.Min(y + 1, h - 1) * w;
                int r4 = Math.Min(y + 2, h - 1) * w;
                for (int x = 0; x < w; x++)
                {
                    int v = (hBlur[r0 + x] * W0 + hBlur[r1 + x] * W1 + hBlur[r2 + x] * W2 +
                             hBlur[r3 + x] * W1 + hBlur[r4 + x] * W0) / 13;
                    bloom[r2 + x] = (byte)v;
                }
            }

            // Additive blend
            for (int i = 0; i < pixels; i++)
            {
                int b = (int)(bloom[i] * Strength);
                if (b == 0) continue;
                int o = i * 4;
                _rgba[o]     = (byte)Math.Min(_rgba[o]     + b, 255);
                _rgba[o + 1] = (byte)Math.Min(_rgba[o + 1] + b, 255);
                _rgba[o + 2] = (byte)Math.Min(_rgba[o + 2] + b, 255);
            }
        }

        private void Upload()
        {
            if (_image == null || Texture == null) return;
            _image.SetData(_texW, _texH, false, Image.Format.Rgba8, _rgba);
            Texture.Update(_image);
        }

        private void FillRect(int x, int yTop, int w, int h, Rgb32 col)
        {
            for (int dy = 0; dy < h; dy++)
            {
                int py = yTop + dy;
                if (py < 0 || py >= _texH) continue;
                int rowOff = py * _texW * 4;
                for (int dx = 0; dx < w; dx++)
                {
                    int px = x + dx;
                    if (px < 0 || px >= _texW) continue;
                    int off = rowOff + px * 4;
                    _rgba[off] = col.R; _rgba[off + 1] = col.G; _rgba[off + 2] = col.B; _rgba[off + 3] = 255;
                }
            }
        }

        private void ScaleDoubleSizeRow(int row, byte lineAttr)
        {
            int yTop = row * CellH;
            int rowBytes = _texW * CellH * 4;
            if (_rowScratch == null || _rowScratch.Length < rowBytes)
                _rowScratch = new byte[rowBytes];

            Buffer.BlockCopy(_rgba, yTop * _texW * 4, _rowScratch, 0, rowBytes);
            int halfW = _texW / 2;

            for (int dy = 0; dy < CellH; dy++)
            {
                int sy = lineAttr switch
                {
                    VtSession.LineAttrDoubleTop => dy / 2,
                    VtSession.LineAttrDoubleBottom => (CellH / 2) + (dy / 2),
                    _ => dy
                };
                int srcRowOff = sy * _texW * 4;
                int dstRowOff = (yTop + dy) * _texW * 4;
                for (int dx = 0; dx < _texW; dx++)
                {
                    int sx = Math.Min(halfW - 1, dx / 2);
                    int s = srcRowOff + sx * 4;
                    int d = dstRowOff + dx * 4;
                    _rgba[d] = _rowScratch[s];
                    _rgba[d + 1] = _rowScratch[s + 1];
                    _rgba[d + 2] = _rowScratch[s + 2];
                    _rgba[d + 3] = 255;
                }
            }
        }

        private bool TryDrawBoxChar(char ch, int x, int y, Rgb32 col)
        {
            int cx = x + _cellW / 2 - 1;
            int cy = y + CellH / 2 - 1;
            int rightW = _cellW - (_cellW / 2 - 1);
            int botH = CellH - (CellH / 2 - 1);
            switch (ch)
            {
                case '\u2500': FillRect(x, cy, _cellW, 2, col); return true;
                case '\u2502': FillRect(cx, y, 2, CellH, col); return true;
                case '\u250C': FillRect(cx, cy, rightW, 2, col); FillRect(cx, cy, 2, botH, col); return true;
                case '\u2510': FillRect(x, cy, _cellW / 2 + 1, 2, col); FillRect(cx, cy, 2, botH, col); return true;
                case '\u2514': FillRect(cx, cy, rightW, 2, col); FillRect(cx, y, 2, CellH / 2 + 1, col); return true;
                case '\u2518': FillRect(x, cy, _cellW / 2 + 1, 2, col); FillRect(cx, y, 2, CellH / 2 + 1, col); return true;
                case '\u251C': FillRect(cx, y, 2, CellH, col); FillRect(cx, cy, rightW, 2, col); return true;
                case '\u2524': FillRect(cx, y, 2, CellH, col); FillRect(x, cy, _cellW / 2 + 1, 2, col); return true;
                case '\u252C': FillRect(x, cy, _cellW, 2, col); FillRect(cx, cy, 2, botH, col); return true;
                case '\u2534': FillRect(x, cy, _cellW, 2, col); FillRect(cx, y, 2, CellH / 2 + 1, col); return true;
                case '\u253C': FillRect(x, cy, _cellW, 2, col); FillRect(cx, y, 2, CellH, col); return true;
                case '\u23BA': FillRect(x, y + 3, _cellW, 2, col); return true;
                case '\u23BB': FillRect(x, y + CellH / 4, _cellW, 2, col); return true;
                case '\u23BC': FillRect(x, y + (CellH * 3) / 4, _cellW, 2, col); return true;
                case '\u23BD': FillRect(x, y + CellH - 4, _cellW, 2, col); return true;
                case '\u2588': FillRect(x, y, _cellW, CellH, col); return true;
                case '\u00B7': FillRect(cx, cy, 3, 3, col); return true;
                case '\u2592':
                    for (int gy = 0; gy < CellH; gy += 2)
                        for (int gx = (gy & 2); gx < _cellW; gx += 4)
                            FillRect(x + gx, y + gy, 2, 2, col);
                    return true;
                case '\u25C6':
                {
                    int half = Math.Min(_cellW, CellH) / 2 - 2;
                    for (int dy = -half; dy <= half; dy++)
                    {
                        int span = half - Math.Abs(dy);
                        FillRect(cx - span, cy + dy, span * 2 + 2, 1, col);
                    }
                    return true;
                }
            }
            return false;
        }

        private void DrawGlyph(Dictionary<char, byte[]> glyphs, char ch, int x, int yTop, Rgb32 col, bool bold)
        {
            if (glyphs != null && glyphs.TryGetValue(ch, out byte[] mask))
            {
                for (int gy = 0; gy < CellH; gy++)
                {
                    int py = yTop + gy;
                    if (py < 0 || py >= _texH) continue;
                    int rowOff = py * _texW * 4;
                    int mRow = gy * _cellW;
                    for (int gx = 0; gx < _cellW; gx++)
                    {
                        int a = mask[mRow + gx];
                        if (bold && gx > 0) a = Math.Max(a, (mask[mRow + gx - 1] * 185) >> 8);
                        if (a <= 6) continue;
                        int px = x + gx;
                        if (px < 0 || px >= _texW) continue;
                        int off = rowOff + px * 4;
                        if (a >= 248)
                        {
                            _rgba[off] = col.R; _rgba[off + 1] = col.G; _rgba[off + 2] = col.B; _rgba[off + 3] = 255;
                        }
                        else
                        {
                            int inv = 255 - a;
                            _rgba[off] = (byte)((col.R * a + _rgba[off] * inv) >> 8);
                            _rgba[off + 1] = (byte)((col.G * a + _rgba[off + 1] * inv) >> 8);
                            _rgba[off + 2] = (byte)((col.B * a + _rgba[off + 2] * inv) >> 8);
                            _rgba[off + 3] = 255;
                        }
                    }
                }
            }
        }

        private static Dictionary<char, byte[]> GetGlyphSet(int cellW)
        {
            if (_glyphCache.TryGetValue(cellW, out var cached)) return cached;
            var dict = new Dictionary<char, byte[]>(128);
            _glyphCache[cellW] = dict;

            try
            {
                // Use a single complete, high-quality vector monospace font (IBM Plex Mono, fallback 3270)
                // and scale it cleanly for both 80-column (4:3) and 132-column (compressed) line widths.
                // This avoids both overly wide 80-col glyphs and missing/dropped glyphs in 132-col bitmap fonts.
                string fontPath = ResourceLoader.Exists("res://Assets/Fonts/ibmplexmono.ttf")
                    ? "res://Assets/Fonts/ibmplexmono.ttf"
                    : "res://Assets/Fonts/3270-Medium.ttf";
                if (!ResourceLoader.Exists(fontPath)) return dict;
                var fontFile = ResourceLoader.Load<FontFile>(fontPath);
                var rids = fontFile?.GetRids();
                if (rids == null || rids.Count == 0) return dict;

                Rid fontRid = rids[0];
                var ts = TextServerManager.GetPrimaryInterface();
                if (ts == null) return dict;

                int fontPx = cellW == CellW132 ? 28 : 30;
                int baseline = cellW == CellW132 ? 29 : 30;
                var sizeVec = new Vector2I(fontPx, 0);

                // Measure nominal monospace advance from 'M' so all glyphs share one uniform horizontal scale
                long refGlyph = ts.FontGetGlyphIndex(fontRid, fontPx, 'M', 0);
                float refAdv = refGlyph > 0 ? ts.FontGetGlyphAdvance(fontRid, fontPx, refGlyph).X : fontPx * 0.6f;
                if (refAdv < 4f) refAdv = fontPx * 0.6f;

                float targetAdv = cellW == CellW132 ? (cellW - 1.0f) : (cellW - 2.0f);
                float scaleX = Mathf.Clamp(targetAdv / refAdv, 0.45f, 1.0f);

                for (int c = 33; c <= 126; c++)
                {
                    char ch = (char)c;
                    long glyph = ts.FontGetGlyphIndex(fontRid, fontPx, ch, 0);
                    if (glyph <= 0) continue;
                    ts.FontRenderGlyph(fontRid, sizeVec, glyph);
                    int texIdx = (int)ts.FontGetGlyphTextureIdx(fontRid, sizeVec, glyph);
                    if (texIdx < 0) continue;
                    Image atlas = ts.FontGetTextureImage(fontRid, sizeVec, texIdx);
                    if (atlas == null || atlas.IsEmpty()) continue;

                    Rect2 uvRect = ts.FontGetGlyphUVRect(fontRid, sizeVec, glyph);
                    Vector2 gOffset = ts.FontGetGlyphOffset(fontRid, sizeVec, glyph);
                    Vector2 gSize = ts.FontGetGlyphSize(fontRid, sizeVec, glyph);
                    int gw = Mathf.RoundToInt(gSize.X);
                    int gh = Mathf.RoundToInt(gSize.Y);
                    if (gw <= 0 || gh <= 0) continue;

                    int atlasW = atlas.GetWidth();
                    int atlasH = atlas.GetHeight();
                    Image.Format fmt = atlas.GetFormat();
                    bool singleCh = fmt == Image.Format.R8 || fmt == Image.Format.L8 || fmt == Image.Format.Rf || fmt == Image.Format.Rh;
                    bool normUv = uvRect.Size.X <= 1.0f && uvRect.Size.Y <= 1.0f && atlasW > 4;

                    int srcX = normUv ? Mathf.RoundToInt(uvRect.Position.X * atlasW) : Mathf.RoundToInt(uvRect.Position.X);
                    int srcY = normUv ? Mathf.RoundToInt(uvRect.Position.Y * atlasH) : Mathf.RoundToInt(uvRect.Position.Y);
                    int srcW = normUv ? Mathf.RoundToInt(uvRect.Size.X * atlasW) : Mathf.RoundToInt(uvRect.Size.X);
                    int srcH = normUv ? Mathf.RoundToInt(uvRect.Size.Y * atlasH) : Mathf.RoundToInt(uvRect.Size.Y);
                    if (srcW <= 0 || srcH <= 0) continue;

                    var mask = new byte[cellW * CellH];
                    float adv = ts.FontGetGlyphAdvance(fontRid, fontPx, glyph).X;
                    if (adv <= 0f) adv = gw;

                    int dstW = Math.Max(1, Mathf.RoundToInt(gw * scaleX));
                    float scaledAdv = adv * scaleX;
                    int dstLeft = Mathf.RoundToInt((cellW - scaledAdv) * 0.5f + gOffset.X * scaleX);
                    int dstTop = baseline + Mathf.RoundToInt(gOffset.Y);

                    for (int gy = 0; gy < gh; gy++)
                    {
                        int cy = dstTop + gy;
                        if (cy < 0 || cy >= CellH) continue;
                        int sy = Mathf.Clamp(srcY + (gy * srcH) / gh, 0, atlasH - 1);
                        for (int gx = 0; gx < dstW; gx++)
                        {
                            int cx = dstLeft + gx;
                            if (cx < 0 || cx >= cellW) continue;

                            // Box/area-averaged horizontal sampling preserves thin 1px stems cleanly at 132-col
                            float fx0 = (float)gx * srcW / dstW;
                            float fx1 = (float)(gx + 1) * srcW / dstW;
                            int ix0 = Mathf.Clamp(srcX + Mathf.FloorToInt(fx0), 0, atlasW - 1);
                            int ix1 = Mathf.Clamp(srcX + Math.Max(Mathf.FloorToInt(fx0), Mathf.CeilToInt(fx1) - 1), 0, atlasW - 1);

                            float sum = 0f;
                            float peak = 0f;
                            int count = 0;
                            for (int sx = ix0; sx <= ix1; sx++)
                            {
                                Color px = atlas.GetPixel(sx, sy);
                                float val = singleCh ? px.R : ((px.R + px.G + px.B) * (1f / 3f) * px.A);
                                sum += val;
                                if (val > peak) peak = val;
                                count++;
                            }
                            float v = count > 0 ? Mathf.Lerp(sum / count, peak, 0.35f) : 0f;
                            v = Mathf.Clamp(Mathf.Pow(v, 0.80f) * 1.12f, 0f, 1f);
                            mask[cy * cellW + cx] = (byte)Mathf.RoundToInt(v * 255f);
                        }
                    }
                    dict[ch] = mask;
                }
            }
            catch { }
            return dict;
        }

        public void Dispose()
        {
            Texture = null;
            _image = null;
        }
    }
}
