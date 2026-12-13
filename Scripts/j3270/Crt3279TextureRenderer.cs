// Part of the j3270 C#/.NET port for BullPen (adapted from E:\ComputerRoom).
// Released into the public domain under the Unlicense (see LICENSE).

using System;
using System.Collections.Generic;
using System.Text;
using BullPen.Core;
using Godot;

namespace j3270
{
    /// <summary>
    /// Renders an IBM 3278 / 3279 / 3472 ScreenBuffer3270 onto a high-DPI (18x32 cell, 9:16 ratio)
    /// Godot ImageTexture using IBM 3270 TrueType glyphs (3270-Medium.ttf) with 5x7 fallback,
    /// supporting 16 host colors or monochrome green phosphor, extended highlighting,
    /// GOCA vector graphics, Program Symbols, and OIA status line.
    /// </summary>
    public sealed class Crt3279TextureRenderer : IDisposable
    {
        public const int CellW = 20;
        public const int CellH = 40;
        private const int FontPixelSize = 36;
        private const int BaselineRow = 31;

        public ImageTexture Texture { get; private set; }
        public bool MonochromeGreen { get; set; }

        private int _screenRows;
        private int _screenCols;
        private int _texW;
        private int _texH;
        private byte[] _rgba;
        private byte[] _bloomBright;
        private byte[] _bloomH;
        private byte[] _bloomOut;
        private Image _image;
        private Cell3270[] _cellSnapshot;
        private string _cachedModelStr = "IBM-3279 (24x80)";
        private readonly StringBuilder _oiaSb = new StringBuilder(128);

        private readonly struct Rgb32
        {
            public readonly byte R, G, B, A;
            public Rgb32(byte r, byte g, byte b, byte a = 255) { R = r; G = g; B = b; A = a; }
        }

        private static readonly Rgb32 BgColor = new Rgb32(6, 10, 8, 255);
        private static readonly Rgb32 OiaBarColor = new Rgb32(28, 75, 130, 255);

        private static bool _glyphsBaked;
        private static readonly Dictionary<char, byte[]> _bakedGlyphs = new Dictionary<char, byte[]>(256);

        public Crt3279TextureRenderer(bool monochromeGreen = false)
        {
            MonochromeGreen = monochromeGreen;
            EnsureDimensions(24, 80);
        }

        private void EnsureDimensions(int rows, int cols)
        {
            rows = Math.Max(24, rows);
            cols = Math.Max(80, cols);
            if (Texture != null && _screenRows == rows && _screenCols == cols)
                return;

            _screenRows = rows;
            _screenCols = cols;
            _cachedModelStr = MonochromeGreen ? $"IBM-3278 ({rows}x{cols})" : $"IBM-3279 ({rows}x{cols})";
            _texW = cols * CellW;
            _texH = (rows + 1) * CellH; // +1 row for OIA status bar
            _rgba = new byte[_texW * _texH * 4];
            ClearBuffer();

            _image = Image.CreateFromData(_texW, _texH, false, Image.Format.Rgba8, _rgba);
            _image.GenerateMipmaps();
            Texture = ImageTexture.CreateFromImage(_image);
        }

        private void ClearBuffer()
        {
            for (int i = 0; i < _rgba.Length; i += 4)
            {
                _rgba[i] = BgColor.R;
                _rgba[i + 1] = BgColor.G;
                _rgba[i + 2] = BgColor.B;
                _rgba[i + 3] = 255;
            }
        }

        private void UploadToTexture()
        {
            if (_image == null || Texture == null) return;
            _image.SetData(_texW, _texH, false, Image.Format.Rgba8, _rgba);
            _image.GenerateMipmaps();
            Texture.Update(_image);
        }

        public void RenderBlankStandbyScreen()
        {
            EnsureDimensions(24, 80);
            // Authentic dark charcoal-olive unlit CRT phosphor glass (matches ComputerRoom's dark blank screen)
            for (int y = 0; y < _texH; y++)
            {
                float ny = ((float)y / _texH) * 2f - 1f;
                int rowOff = y * _texW * 4;
                bool scanDark = (y & 1) == 0;
                for (int x = 0; x < _texW; x++)
                {
                    float nx = ((float)x / _texW) * 2f - 1f;
                    float vig = Mathf.Clamp(1.0f - (nx * nx * 0.25f + ny * ny * 0.25f), 0.55f, 1.0f);
                    float scan = scanDark ? 0.90f : 1.0f;
                    float m = vig * scan;
                    int off = rowOff + x * 4;
                    _rgba[off] = (byte)Mathf.RoundToInt(10f * m);
                    _rgba[off + 1] = (byte)Mathf.RoundToInt(17f * m);
                    _rgba[off + 2] = (byte)Mathf.RoundToInt(14f * m);
                    _rgba[off + 3] = 255;
                }
            }
            UploadToTexture();
        }

        public void RenderDisconnectedBanner(string modelName, string label, string hostPort, string statusMsg)
        {
            EnsureFontBaked();
            EnsureDimensions(24, 80);
            ClearBuffer();

            var green = new Rgb32(72, 235, 112);
            var cyan = new Rgb32(95, 205, 255);
            var amber = new Rgb32(255, 205, 75);
            var white = new Rgb32(235, 244, 252);

            DrawString($"  {modelName}   STATION: {label}", 2 * CellW, 3 * CellH, cyan, true);
            DrawString("  ------------------------------------------------------------------------", 2 * CellW, 4 * CellH, cyan, false);
            DrawString($"  TCP/IP TARGET : {hostPort}", 2 * CellW, 7 * CellH, white, false);
            DrawString($"  STATUS        : {statusMsg}", 2 * CellW, 9 * CellH, amber, false);
            DrawString("  PRESS 'E' OR CLICK SCREEN TO CONFIGURE & CONNECT", 2 * CellW, 13 * CellH, green, true);

            int oiaY = 24 * CellH;
            FillRect(0, oiaY, _texW, 2, OiaBarColor);
            DrawString($" 4A  {_cachedModelStr}  OFFLINE  {hostPort}", 0, oiaY + 2, cyan, false);

            ApplyCrtBloom();
            ApplySubtleCrtScanlines();
            UploadToTexture();
        }

        public void Render(J3270Session session, bool cursorVisible)
        {
            if (session == null) return;
            EnsureFontBaked();

            int cellCount = session.Screen.SnapshotCells(ref _cellSnapshot, out int rows, out int cols, out int cursorPos, out bool locked, out bool insertMode);
            var cells = _cellSnapshot;
            if (cells == null || rows < 24 || cols < 80 || cellCount != rows * cols)
                return;

            EnsureDimensions(rows, cols);
            ClearBuffer();

            // Layer 1: 3179G GOCA Vector Graphics Plane underneath text
            if (session.GraphicsPlane != null && session.GraphicsPlane.HasContent)
            {
                var gBuf = session.GraphicsPlane.SnapshotBuffer(out int gw, out int gh);
                if (gBuf != null && gw > 0 && gh > 0)
                {
                    int gridW = cols * CellW;
                    int gridH = rows * CellH;
                    for (int dy = 0; dy < gridH; dy++)
                    {
                        int sy = (dy * gh) / gridH;
                        if (dy < 0 || dy >= _texH) continue;
                        int dstRow = dy * _texW * 4;
                        int srcRow = sy * gw;
                        for (int dx = 0; dx < gridW; dx++)
                        {
                            int sx = (dx * gw) / gridW;
                            uint argb = gBuf[srcRow + sx];
                            byte a = (byte)((argb >> 24) & 0xFF);
                            if (a == 0) continue;
                            byte sr = (byte)((argb >> 16) & 0xFF);
                            byte sg = (byte)((argb >> 8) & 0xFF);
                            byte sb = (byte)(argb & 0xFF);
                            int off = dstRow + dx * 4;
                            if (a == 255)
                            {
                                _rgba[off] = sr;
                                _rgba[off + 1] = sg;
                                _rgba[off + 2] = sb;
                                _rgba[off + 3] = 255;
                            }
                            else
                            {
                                int inv = 255 - a;
                                _rgba[off] = (byte)((sr * a + _rgba[off] * inv) >> 8);
                                _rgba[off + 1] = (byte)((sg * a + _rgba[off + 1] * inv) >> 8);
                                _rgba[off + 2] = (byte)((sb * a + _rgba[off + 2] * inv) >> 8);
                                _rgba[off + 3] = 255;
                            }
                        }
                    }
                }
            }

            byte activeFa = 0;
            Cell3270 activeFieldCell = default;
            bool hasActiveField = false;

            for (int i = cellCount - 1; i >= 0; i--)
            {
                if (cells[i].IsFieldStart)
                {
                    activeFa = cells[i].FieldAttribute;
                    activeFieldCell = cells[i];
                    hasActiveField = true;
                    break;
                }
            }

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    var cell = cells[idx];
                    int x = c * CellW;
                    int y = r * CellH;

                    if (cell.IsFieldStart)
                    {
                        activeFa = cell.FieldAttribute;
                        activeFieldCell = cell;
                        hasActiveField = true;
                        if (cursorVisible && idx == cursorPos)
                            FillRect(x, y + CellH - 4, CellW, 3, new Rgb32(220, 240, 255));
                        continue;
                    }

                    bool isNonDisplay = DS3270Constants.FaIsZero(activeFa);
                    byte fgCode = cell.ForegroundColor != 0
                        ? cell.ForegroundColor
                        : (hasActiveField ? activeFieldCell.ForegroundColor : (byte)0);
                    byte bgCode = cell.BackgroundColor != 0
                        ? cell.BackgroundColor
                        : (hasActiveField ? activeFieldCell.BackgroundColor : (byte)0);
                    byte hl = cell.Highlighting != 0
                        ? cell.Highlighting
                        : (hasActiveField ? activeFieldCell.Highlighting : (byte)0);
                    byte cs = cell.CharSet != 0
                        ? cell.CharSet
                        : (hasActiveField ? activeFieldCell.CharSet : (byte)0);
                    byte tr = cell.Transparency != 0
                        ? cell.Transparency
                        : (hasActiveField ? activeFieldCell.Transparency : (byte)0);

                    Rgb32 fg = ResolveColor(fgCode, activeFa);
                    Rgb32 bg = ResolveBackground(bgCode, out bool bgExplicit);

                    bool reverse = (hl & DS3270Constants.GR_REVERSE) != 0;
                    bool underline = (hl & DS3270Constants.GR_UNDERLINE) != 0;
                    bool blink = (hl & DS3270Constants.GR_BLINK) != 0;
                    bool bold = (hl & DS3270Constants.GR_INTENSIFY) != 0 || DS3270Constants.FaIsHigh(activeFa);
                    bool opaque = tr == DS3270Constants.XAT_OPAQUE;

                    if (isNonDisplay)
                    {
                        DrawOutlining(cells, rows, cols, idx, r, c, x, y, cell, hasActiveField ? activeFieldCell : default, fg);
                        if (cursorVisible && idx == cursorPos)
                            FillRect(x, y, CellW, CellH - 1, fg);
                        continue;
                    }

                    Rgb32 drawFg = fg;
                    Rgb32 drawBg = bg;
                    bool paintBg = bgExplicit || opaque;

                    if (reverse)
                    {
                        drawFg = bgExplicit ? bg : BgColor;
                        drawBg = fg;
                        paintBg = true;
                    }

                    bool isCursor = cursorVisible && idx == cursorPos;
                    if (isCursor)
                    {
                        FillRect(x, y, CellW, CellH - 1, fg);
                        drawFg = BgColor;
                    }
                    else if (paintBg)
                    {
                        FillRect(x, y, CellW, CellH, drawBg);
                    }

                    bool suppressGlyph = blink && !cursorVisible;
                    if (!suppressGlyph && cell.EbcdicChar != 0x00)
                    {
                        bool drawnAsPs = false;
                        if (cs >= 0x40 && cs != DS3270Constants.CS_APL_GE && session.ProgramSymbols != null)
                        {
                            var slot = session.ProgramSymbols.GetSymbol(cs, cell.EbcdicChar);
                            if (slot != null && slot.IsLoaded)
                            {
                                uint fgArgb = PackArgb(drawFg);
                                uint bgArgb = (paintBg || isCursor) ? PackArgb(isCursor ? fg : drawBg) : 0x00000000u;
                                DrawProgramSymbolSlot(slot, x, y, fgArgb, bgArgb);
                                drawnAsPs = true;
                            }
                        }

                        if (!drawnAsPs)
                        {
                            char ch = (cs == DS3270Constants.CS_APL_GE)
                                ? EbcdicConverter.MapAplGraphicEscape(cell.EbcdicChar)
                                : EbcdicConverter.EbcdicByteToUnicode(cell.EbcdicChar);

                            if (ch > ' ')
                            {
                                if (!TryDrawBoxDrawingChar(ch, x, y, drawFg))
                                    DrawGlyph(ch, x, y, drawFg, bold);
                            }
                        }
                    }

                    if (underline && !suppressGlyph)
                        FillRect(x, y + CellH - 3, CellW, 2, drawFg);

                    DrawOutlining(cells, rows, cols, idx, r, c, x, y, cell, hasActiveField ? activeFieldCell : default, fg);
                }
            }

            // OIA status line separator (row = rows)
            int oiaY = rows * CellH;
            FillRect(0, oiaY, _texW, 2, OiaBarColor);
            int curRow = (cursorPos / cols) + 1;
            int curCol = (cursorPos % cols) + 1;
            _oiaSb.Clear();
            _oiaSb.Append(" 4A  ");
            _oiaSb.Append(_cachedModelStr);
            _oiaSb.Append(session.IsTn3270E ? "  TN3270E  " : "  TN3270   ");
            _oiaSb.Append(locked ? "X SYSTEM  " : "READY     ");
            _oiaSb.Append(session.ConnectedHost);
            _oiaSb.Append(':');
            _oiaSb.Append(session.ConnectedPort);
            _oiaSb.Append("   ");
            if (curRow < 10) _oiaSb.Append('0');
            _oiaSb.Append(curRow);
            _oiaSb.Append('/');
            if (curCol < 10) _oiaSb.Append('0');
            _oiaSb.Append(curCol);
            DrawStringBuilder(_oiaSb, 0, oiaY + 2, MonochromeGreen ? new Rgb32(95, 250, 128) : new Rgb32(100, 210, 255), false);
            if (insertMode)
            {
                int insX = Math.Max(0, _texW - 6 * CellW);
                DrawString("^ INS", insX, oiaY + 2, new Rgb32(255, 215, 72), true);
            }

            ApplyCrtBloom();
            ApplySubtleCrtScanlines();
            UploadToTexture();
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

        private void ApplySubtleCrtScanlines()
        {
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
        }

        private Rgb32 ResolveColor(byte colorCode, byte fa)
        {
            if (MonochromeGreen)
            {
                bool highMono = DS3270Constants.FaIsHigh(fa) || colorCode == DS3270Constants.COLOR_WHITE || colorCode == DS3270Constants.COLOR_RED;
                return highMono ? new Rgb32(145, 255, 165) : new Rgb32(64, 240, 102);
            }

            switch (colorCode)
            {
                case DS3270Constants.COLOR_NEUTRAL_BLACK:
                case DS3270Constants.COLOR_BLACK: return new Rgb32(24, 28, 26);
                case DS3270Constants.COLOR_BLUE: return new Rgb32(95, 165, 255);
                case DS3270Constants.COLOR_RED: return new Rgb32(255, 68, 68);
                case DS3270Constants.COLOR_PINK: return new Rgb32(255, 110, 235);
                case DS3270Constants.COLOR_GREEN: return new Rgb32(52, 248, 96);
                case DS3270Constants.COLOR_TURQUOISE: return new Rgb32(56, 236, 248);
                case DS3270Constants.COLOR_YELLOW: return new Rgb32(255, 242, 75);
                case DS3270Constants.COLOR_WHITE: return new Rgb32(246, 250, 255);
                case DS3270Constants.COLOR_DEEP_BLUE: return new Rgb32(45, 85, 210);
                case DS3270Constants.COLOR_ORANGE: return new Rgb32(255, 162, 0);
                case DS3270Constants.COLOR_PURPLE: return new Rgb32(180, 90, 235);
                case DS3270Constants.COLOR_PALE_GREEN: return new Rgb32(140, 245, 165);
                case DS3270Constants.COLOR_PALE_TURQUOISE: return new Rgb32(150, 245, 250);
                case DS3270Constants.COLOR_GREY: return new Rgb32(192, 196, 200);
                case DS3270Constants.COLOR_MUSTARD: return new Rgb32(195, 185, 50);
            }

            bool prot = DS3270Constants.FaIsProtected(fa);
            bool high = DS3270Constants.FaIsHigh(fa);
            if (prot && high) return new Rgb32(245, 250, 255);
            if (prot) return new Rgb32(95, 175, 255);
            if (high) return new Rgb32(255, 84, 84);
            return new Rgb32(64, 248, 108);
        }

        private Rgb32 ResolveBackground(byte bgCode, out bool isExplicit)
        {
            if (bgCode >= 0xF0 && bgCode != DS3270Constants.COLOR_NEUTRAL_BLACK && bgCode != DS3270Constants.COLOR_BLACK)
            {
                isExplicit = true;
                return ResolveColor(bgCode, 0);
            }
            isExplicit = false;
            return BgColor;
        }

        private void DrawOutlining(
            Cell3270[] cells, int rows, int cols, int baddr, int row, int col,
            int x, int y, Cell3270 cell, Cell3270 fieldCell, Rgb32 fg)
        {
            byte outline = cell.Outlining;
            if (outline == 0 && fieldCell.Outlining != 0)
            {
                byte fol = fieldCell.Outlining;
                if ((fol & DS3270Constants.OL_UNDERLINE) != 0) outline |= DS3270Constants.OL_UNDERLINE;
                if ((fol & DS3270Constants.OL_OVERLINE) != 0) outline |= DS3270Constants.OL_OVERLINE;

                int size = rows * cols;
                int prev = (baddr - 1 + size) % size;
                if (cells[prev].IsFieldStart || col == 0)
                {
                    if ((fol & DS3270Constants.OL_LEFT) != 0) outline |= DS3270Constants.OL_LEFT;
                }
                int next = (baddr + 1) % size;
                if (cells[next].IsFieldStart || col == cols - 1)
                {
                    if ((fol & DS3270Constants.OL_RIGHT) != 0) outline |= DS3270Constants.OL_RIGHT;
                }
            }

            if (outline == 0) return;
            if ((outline & DS3270Constants.OL_UNDERLINE) != 0) FillRect(x, y + CellH - 1, CellW, 1, fg);
            if ((outline & DS3270Constants.OL_OVERLINE) != 0) FillRect(x, y, CellW, 1, fg);
            if ((outline & DS3270Constants.OL_LEFT) != 0) FillRect(x, y, 1, CellH, fg);
            if ((outline & DS3270Constants.OL_RIGHT) != 0) FillRect(x + CellW - 1, y, 1, CellH, fg);
        }

        private void DrawString(string text, int startX, int startY, Rgb32 color, bool bold)
        {
            if (string.IsNullOrEmpty(text)) return;
            int x = startX;
            foreach (char ch in text)
            {
                if (x + CellW > _texW) break;
                if (ch > ' ')
                {
                    if (!TryDrawBoxDrawingChar(ch, x, startY, color))
                        DrawGlyph(ch, x, startY, color, bold);
                }
                x += CellW;
            }
        }

        private void DrawStringBuilder(StringBuilder sb, int startX, int startY, Rgb32 color, bool bold)
        {
            int x = startX;
            int len = sb.Length;
            for (int i = 0; i < len; i++)
            {
                if (x + CellW > _texW) break;
                char ch = sb[i];
                if (ch > ' ')
                {
                    if (!TryDrawBoxDrawingChar(ch, x, startY, color))
                        DrawGlyph(ch, x, startY, color, bold);
                }
                x += CellW;
            }
        }

        private bool TryDrawBoxDrawingChar(char ch, int x, int y, Rgb32 color)
        {
            if (ch < '\u2500' || ch > '\u253C') return false;
            int cx = x + CellW / 2 - 1;
            int cy = y + CellH / 2 - 1;
            int rightW = CellW - (CellW / 2 - 1);
            int botH = CellH - (CellH / 2 - 1);

            switch (ch)
            {
                case '\u2500': FillRect(x, cy, CellW, 2, color); return true;
                case '\u2502': FillRect(cx, y, 2, CellH, color); return true;
                case '\u250C': FillRect(cx, cy, rightW, 2, color); FillRect(cx, cy, 2, botH, color); return true;
                case '\u2510': FillRect(x, cy, CellW / 2 + 1, 2, color); FillRect(cx, cy, 2, botH, color); return true;
                case '\u2514': FillRect(cx, cy, rightW, 2, color); FillRect(cx, y, 2, CellH / 2 + 1, color); return true;
                case '\u2518': FillRect(x, cy, CellW / 2 + 1, 2, color); FillRect(cx, y, 2, CellH / 2 + 1, color); return true;
                case '\u251C': FillRect(cx, y, 2, CellH, color); FillRect(cx, cy, rightW, 2, color); return true;
                case '\u2524': FillRect(cx, y, 2, CellH, color); FillRect(x, cy, CellW / 2 + 1, 2, color); return true;
                case '\u252C': FillRect(x, cy, CellW, 2, color); FillRect(cx, cy, 2, botH, color); return true;
                case '\u2534': FillRect(x, cy, CellW, 2, color); FillRect(cx, y, 2, CellH / 2 + 1, color); return true;
                case '\u253C': FillRect(x, cy, CellW, 2, color); FillRect(cx, y, 2, CellH, color); return true;
            }
            return false;
        }

        private void FillRect(int x, int yTop, int w, int h, Rgb32 color)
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
                    _rgba[off] = color.R;
                    _rgba[off + 1] = color.G;
                    _rgba[off + 2] = color.B;
                    _rgba[off + 3] = 255;
                }
            }
        }

        private void DrawGlyph(char ch, int x, int yTop, Rgb32 color, bool bold)
        {
            if (_bakedGlyphs.TryGetValue(ch, out byte[] mask))
            {
                DrawAlphaMask(mask, x, yTop, color, bold);
                return;
            }

            int idx = (ch >= 32 && ch <= 126) ? (ch - 32) : ('?' - 32);
            byte[] cols = Font5x7[idx];
            int ox = x + 2;
            int oy = yTop + 6;
            for (int cx = 0; cx < 5; cx++)
            {
                byte bits = cols[cx];
                for (int cy = 0; cy < 7; cy++)
                {
                    if ((bits & (1 << cy)) == 0) continue;
                    FillRect(ox + cx * 3, oy + cy * 4, bold ? 3 : 3, 3, color);
                }
            }
        }

        private static uint PackArgb(Rgb32 c) =>
            ((uint)c.A << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;

        private void DrawProgramSymbolSlot(ProgramSymbolSet.SymbolSlot slot, int x, int yTop, uint fgArgb, uint bgArgb)
        {
            uint[] argb = slot.GetScaledArgbPixels(CellW, CellH, fgArgb, bgArgb);
            if (argb == null || argb.Length < CellW * CellH) return;

            for (int sy = 0; sy < CellH; sy++)
            {
                int py = yTop + sy;
                if (py < 0 || py >= _texH) continue;
                int dstRow = py * _texW * 4;
                int srcRow = sy * CellW;
                for (int sx = 0; sx < CellW; sx++)
                {
                    uint p = argb[srcRow + sx];
                    byte a = (byte)((p >> 24) & 0xFF);
                    if (a == 0) continue;
                    int px = x + sx;
                    if (px < 0 || px >= _texW) continue;
                    int off = dstRow + px * 4;
                    _rgba[off] = (byte)((p >> 16) & 0xFF);
                    _rgba[off + 1] = (byte)((p >> 8) & 0xFF);
                    _rgba[off + 2] = (byte)(p & 0xFF);
                    _rgba[off + 3] = 255;
                }
            }
        }

        private void DrawAlphaMask(byte[] mask, int x, int yTop, Rgb32 color, bool bold)
        {
            for (int gy = 0; gy < CellH; gy++)
            {
                int py = yTop + gy;
                if (py < 0 || py >= _texH) continue;
                int rowOff = py * _texW * 4;
                int maskRow = gy * CellW;

                for (int gx = 0; gx < CellW; gx++)
                {
                    int a = mask[maskRow + gx];
                    if (bold && gx > 0)
                    {
                        int aLeft = (mask[maskRow + gx - 1] * 185) >> 8;
                        if (aLeft > a) a = aLeft;
                    }
                    if (a <= 6) continue;

                    int px = x + gx;
                    if (px < 0 || px >= _texW) continue;
                    int off = rowOff + px * 4;

                    if (a >= 248)
                    {
                        _rgba[off] = color.R;
                        _rgba[off + 1] = color.G;
                        _rgba[off + 2] = color.B;
                        _rgba[off + 3] = 255;
                    }
                    else
                    {
                        int inv = 255 - a;
                        _rgba[off] = (byte)((color.R * a + _rgba[off] * inv) >> 8);
                        _rgba[off + 1] = (byte)((color.G * a + _rgba[off + 1] * inv) >> 8);
                        _rgba[off + 2] = (byte)((color.B * a + _rgba[off + 2] * inv) >> 8);
                        _rgba[off + 3] = 255;
                    }
                }
            }
        }

        private static void EnsureFontBaked()
        {
            if (_glyphsBaked) return;
            _glyphsBaked = true;

            try
            {
                if (!ResourceLoader.Exists("res://Assets/Fonts/3270-Medium.ttf")) return;
                var fontFile = ResourceLoader.Load<FontFile>("res://Assets/Fonts/3270-Medium.ttf");
                if (fontFile == null) return;
                var rids = fontFile.GetRids();
                if (rids == null || rids.Count == 0) return;

                Rid fontRid = rids[0];
                var ts = TextServerManager.GetPrimaryInterface();
                if (ts == null) return;

                var sizeVec = new Vector2I(FontPixelSize, 0);
                var sb = new StringBuilder(300);
                for (int c = 33; c <= 126; c++) sb.Append((char)c);
                for (int c = 0xA1; c <= 0xFF; c++) sb.Append((char)c);
                string allChars = sb.ToString();

                foreach (char ch in allChars)
                {
                    if (_bakedGlyphs.ContainsKey(ch)) continue;
                    long glyph = ts.FontGetGlyphIndex(fontRid, FontPixelSize, ch, 0);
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
                    Image.Format atlasFmt = atlas.GetFormat();
                    bool singleChannel = atlasFmt == Image.Format.R8 ||
                                         atlasFmt == Image.Format.L8 ||
                                         atlasFmt == Image.Format.Rf ||
                                         atlasFmt == Image.Format.Rh;
                    bool normalizedUv = uvRect.Size.X <= 1.0f && uvRect.Size.Y <= 1.0f && atlasW > 4;

                    int srcX = normalizedUv ? Mathf.RoundToInt(uvRect.Position.X * atlasW) : Mathf.RoundToInt(uvRect.Position.X);
                    int srcY = normalizedUv ? Mathf.RoundToInt(uvRect.Position.Y * atlasH) : Mathf.RoundToInt(uvRect.Position.Y);
                    int srcW = normalizedUv ? Mathf.RoundToInt(uvRect.Size.X * atlasW) : Mathf.RoundToInt(uvRect.Size.X);
                    int srcH = normalizedUv ? Mathf.RoundToInt(uvRect.Size.Y * atlasH) : Mathf.RoundToInt(uvRect.Size.Y);
                    if (srcW <= 0 || srcH <= 0) continue;

                    var mask = new byte[CellW * CellH];
                    int adv = Mathf.RoundToInt(ts.FontGetGlyphAdvance(fontRid, FontPixelSize, glyph).X);
                    if (adv <= 0) adv = gw;
                    int originX = (CellW - adv) / 2;
                    int dstLeft = originX + Mathf.RoundToInt(gOffset.X);
                    int dstTop = BaselineRow + Mathf.RoundToInt(gOffset.Y);

                    int opaqueCount = 0;
                    int totalSamples = 0;

                    for (int gy = 0; gy < gh; gy++)
                    {
                        int cy = dstTop + gy;
                        if (cy < 0 || cy >= CellH) continue;
                        int sy = Mathf.Clamp(srcY + (gy * srcH) / gh, 0, atlasH - 1);
                        for (int gx = 0; gx < gw; gx++)
                        {
                            int cx = dstLeft + gx;
                            if (cx < 0 || cx >= CellW) continue;
                            int sx = Mathf.Clamp(srcX + (gx * srcW) / gw, 0, atlasW - 1);
                            Color px = atlas.GetPixel(sx, sy);
                            float v;
                            if (singleChannel)
                            {
                                // R8 / L8 atlas stores glyph coverage in R while A is always 1.0
                                v = px.R;
                            }
                            else if (atlasFmt == Image.Format.La8)
                            {
                                v = px.R * px.A;
                            }
                            else
                            {
                                // RGBA8 atlas stores either white RGB + alpha coverage, or LCD subpixel RGB + A=1.0
                                float lum = (px.R + px.G + px.B) * (1.0f / 3.0f);
                                v = lum * px.A;
                            }
                            v = Mathf.Clamp(Mathf.Pow(v, 0.78f) * 1.12f, 0f, 1f);
                            byte alphaByte = (byte)Mathf.RoundToInt(v * 255f);
                            mask[cy * CellW + cx] = alphaByte;
                            totalSamples++;
                            if (alphaByte >= 240) opaqueCount++;
                        }
                    }

                    // Safety guard: reject solid-block artifacts on hollow glyphs so fallback 5x7 is used instead
                    if (ch == 'O' && totalSamples > 20 && opaqueCount > (totalSamples * 92) / 100)
                    {
                        _bakedGlyphs.Clear();
                        return;
                    }

                    _bakedGlyphs[ch] = mask;
                }
            }
            catch
            {
                // Headless or fallback uses Font5x7 cleanly
            }
        }

        public static bool VerifyGlyphReadability(out string detail)
        {
            EnsureFontBaked();
            if (!_bakedGlyphs.TryGetValue('O', out byte[] mask) || mask == null || mask.Length != CellW * CellH)
            {
                detail = "Using 5x7 bitmap fallback (no TTF glyphs baked in this environment).";
                return true;
            }
            int lit = 0;
            int dark = 0;
            for (int i = 0; i < mask.Length; i++)
            {
                if (mask[i] > 180) lit++;
                else if (mask[i] < 20) dark++;
            }
            // Center of 'O' must be hollow (dark), while stroke pixels are lit
            int centerIdx = (CellH / 2) * CellW + (CellW / 2);
            bool hollowCenter = mask[centerIdx] < 40;
            bool ok = lit >= 10 && dark >= (CellW * CellH) / 2 && hollowCenter;
            detail = $"Baked {_bakedGlyphs.Count} TTF glyphs; 'O' lit={lit}, dark={dark}, centerAlpha={mask[centerIdx]}";
            return ok;
        }

        public void Dispose()
        {
            Texture = null;
            _image = null;
        }

        private static readonly byte[][] Font5x7 =
        {
            new byte[]{0x00,0x00,0x00,0x00,0x00}, new byte[]{0x00,0x00,0x5F,0x00,0x00},
            new byte[]{0x00,0x07,0x00,0x07,0x00}, new byte[]{0x14,0x7F,0x14,0x7F,0x14},
            new byte[]{0x24,0x2A,0x7F,0x2A,0x12}, new byte[]{0x23,0x13,0x08,0x64,0x62},
            new byte[]{0x36,0x49,0x55,0x22,0x50}, new byte[]{0x00,0x05,0x03,0x00,0x00},
            new byte[]{0x00,0x1C,0x22,0x41,0x00}, new byte[]{0x00,0x41,0x22,0x1C,0x00},
            new byte[]{0x14,0x08,0x3E,0x08,0x14}, new byte[]{0x08,0x08,0x3E,0x08,0x08},
            new byte[]{0x00,0x50,0x30,0x00,0x00}, new byte[]{0x08,0x08,0x08,0x08,0x08},
            new byte[]{0x00,0x60,0x60,0x00,0x00}, new byte[]{0x20,0x10,0x08,0x04,0x02},
            new byte[]{0x3E,0x51,0x49,0x45,0x3E}, new byte[]{0x00,0x42,0x7F,0x40,0x00},
            new byte[]{0x42,0x61,0x51,0x49,0x46}, new byte[]{0x21,0x41,0x45,0x4B,0x31},
            new byte[]{0x18,0x14,0x12,0x7F,0x10}, new byte[]{0x27,0x45,0x45,0x45,0x39},
            new byte[]{0x3C,0x4A,0x49,0x49,0x30}, new byte[]{0x01,0x71,0x09,0x05,0x03},
            new byte[]{0x36,0x49,0x49,0x49,0x36}, new byte[]{0x06,0x49,0x49,0x29,0x1E},
            new byte[]{0x00,0x36,0x36,0x00,0x00}, new byte[]{0x00,0x56,0x36,0x00,0x00},
            new byte[]{0x08,0x14,0x22,0x41,0x00}, new byte[]{0x14,0x14,0x14,0x14,0x14},
            new byte[]{0x00,0x41,0x22,0x14,0x08}, new byte[]{0x02,0x01,0x51,0x09,0x06},
            new byte[]{0x32,0x49,0x79,0x41,0x3E}, new byte[]{0x7E,0x11,0x11,0x11,0x7E},
            new byte[]{0x7F,0x49,0x49,0x49,0x36}, new byte[]{0x3E,0x41,0x41,0x41,0x22},
            new byte[]{0x7F,0x41,0x41,0x22,0x1C}, new byte[]{0x7F,0x49,0x49,0x49,0x41},
            new byte[]{0x7F,0x09,0x09,0x09,0x01}, new byte[]{0x3E,0x41,0x49,0x49,0x7A},
            new byte[]{0x7F,0x08,0x08,0x08,0x7F}, new byte[]{0x00,0x41,0x7F,0x41,0x00},
            new byte[]{0x20,0x40,0x41,0x3F,0x01}, new byte[]{0x7F,0x08,0x14,0x22,0x41},
            new byte[]{0x7F,0x40,0x40,0x40,0x40}, new byte[]{0x7F,0x02,0x0C,0x02,0x7F},
            new byte[]{0x7F,0x04,0x08,0x10,0x7F}, new byte[]{0x3E,0x41,0x41,0x41,0x3E},
            new byte[]{0x7F,0x09,0x09,0x09,0x06}, new byte[]{0x3E,0x41,0x51,0x21,0x5E},
            new byte[]{0x7F,0x09,0x19,0x29,0x46}, new byte[]{0x46,0x49,0x49,0x49,0x31},
            new byte[]{0x01,0x01,0x7F,0x01,0x01}, new byte[]{0x3F,0x40,0x40,0x40,0x3F},
            new byte[]{0x1F,0x20,0x40,0x20,0x1F}, new byte[]{0x3F,0x40,0x38,0x40,0x3F},
            new byte[]{0x63,0x14,0x08,0x14,0x63}, new byte[]{0x07,0x08,0x70,0x08,0x07},
            new byte[]{0x61,0x51,0x49,0x45,0x43}, new byte[]{0x00,0x7F,0x41,0x41,0x00},
            new byte[]{0x02,0x04,0x08,0x10,0x20}, new byte[]{0x00,0x41,0x41,0x7F,0x00},
            new byte[]{0x04,0x02,0x01,0x02,0x04}, new byte[]{0x40,0x40,0x40,0x40,0x40},
            new byte[]{0x00,0x01,0x02,0x04,0x00}, new byte[]{0x20,0x54,0x54,0x54,0x78},
            new byte[]{0x7F,0x48,0x44,0x44,0x38}, new byte[]{0x38,0x44,0x44,0x44,0x20},
            new byte[]{0x38,0x44,0x44,0x48,0x7F}, new byte[]{0x38,0x54,0x54,0x54,0x18},
            new byte[]{0x08,0x7E,0x09,0x01,0x02}, new byte[]{0x0C,0x52,0x52,0x52,0x3E},
            new byte[]{0x7F,0x08,0x04,0x04,0x78}, new byte[]{0x00,0x44,0x7D,0x40,0x00},
            new byte[]{0x20,0x40,0x44,0x3D,0x00}, new byte[]{0x7F,0x10,0x28,0x44,0x00},
            new byte[]{0x00,0x41,0x7F,0x40,0x00}, new byte[]{0x7C,0x04,0x18,0x04,0x78},
            new byte[]{0x7C,0x08,0x04,0x04,0x78}, new byte[]{0x38,0x44,0x44,0x44,0x38},
            new byte[]{0x7C,0x14,0x14,0x14,0x08}, new byte[]{0x08,0x14,0x14,0x18,0x7C},
            new byte[]{0x7C,0x08,0x04,0x04,0x08}, new byte[]{0x48,0x54,0x54,0x54,0x20},
            new byte[]{0x04,0x3F,0x44,0x40,0x20}, new byte[]{0x3C,0x40,0x40,0x20,0x7C},
            new byte[]{0x1C,0x20,0x40,0x20,0x1C}, new byte[]{0x3C,0x40,0x30,0x40,0x3C},
            new byte[]{0x44,0x28,0x10,0x28,0x44}, new byte[]{0x0C,0x50,0x50,0x50,0x3C},
            new byte[]{0x44,0x64,0x54,0x4C,0x44}, new byte[]{0x00,0x08,0x36,0x41,0x00},
            new byte[]{0x00,0x00,0x7F,0x00,0x00}, new byte[]{0x00,0x41,0x36,0x08,0x00},
            new byte[]{0x10,0x08,0x08,0x10,0x08}
        };
    }
}
