// Ported from j3270 / lib3270j (haus.nightmare.lib3270j.graphics.*)
// Original work released into the public domain under the Unlicense (see LICENSE).

using System;
using System.Collections.Generic;
using BullPen.Core;

namespace j3270
{
    public static class GocaConstants
    {
        // Procedure Orders (SF 0x0F sub 0x11)
        public const int P_NOP1 = 0x00;
        public const int P_COMT = 0x01;
        public const int P_ATTCUR = 0x08;
        public const int P_DETCUR = 0x09;
        public const int P_ERASE = 0x0A;
        public const int P_STOPDR = 0x0F;
        public const int P_SCUDEF = 0x21;
        public const int P_BEGPROC = 0x30;
        public const int P_SETCUR = 0x31;

        // GOCA Drawing Orders
        public const int G_NOP1 = 0x00;
        public const int G_COMT = 0x01;
        public const int G_GSMC = 0x07;
        public const int G_GSPS = 0x08;
        public const int G_GSCOL = 0x0A;
        public const int G_GSMX = 0x0C;
        public const int G_GSBMX = 0x0D;
        public const int G_GSFLW = 0x11;
        public const int G_GSLT = 0x18;
        public const int G_GSLW = 0x19;
        public const int G_GSMS = 0x1B;
        public const int G_GSCP = 0x21;
        public const int G_GSAP = 0x22;
        public const int G_GSVW_DEF = 0x23;
        public const int G_GSECOL = 0x26;
        public const int G_GSVW = 0x27;
        public const int G_GSPT = 0x28;
        public const int G_GSMT = 0x29;
        public const int G_GCALL = 0x2A;
        public const int G_GSCH = 0x33;
        public const int G_GSCA = 0x34;
        public const int G_GSCR = 0x35;
        public const int G_GSMCEL = 0x37;
        public const int G_GSCS = 0x38;
        public const int G_GSCC = 0x39;
        public const int G_GSCD = 0x3A;
        public const int G_GSMP = 0x3B;
        public const int G_GSMS_SET = 0x3C;
        public const int G_ENDPROLOGUE = 0x3E;
        public const int G_GPOP = 0x3F;
        public const int G_GEAR = 0x60;
        public const int G_GBAR = 0x68;
        public const int G_BEGSEGM = 0x70;
        public const int G_ENDSEGM = 0x71;
        public const int G_GERASE = 0x7E;
        public const int G_GCLINE = 0x81;
        public const int G_GCMRK = 0x82;
        public const int G_GCCHST = 0x83;
        public const int G_GCFLT = 0x85;
        public const int G_GCARC = 0x86;
        public const int G_GCFARC = 0x87;
        public const int G_GBIMGC = 0x91;
        public const int G_GIMD = 0x92;
        public const int G_GEIMG = 0x93;
        public const int G_GCRLIN = 0xA1;
        public const int G_GLINE = 0xC1;
        public const int G_GMRK = 0xC2;
        public const int G_GCHST = 0xC3;
        public const int G_GFLT = 0xC5;
        public const int G_GARC = 0xC6;
        public const int G_GFARC = 0xC7;
        public const int G_GBIMG = 0xD1;
        public const int G_GRLINE = 0xE1;

        public const int GCURSOR_SHAPE_CROSSHAIR = 1;
        public const int GCURSOR_SHAPE_BOX = 2;

        // Line Types
        public const int LT_DEFAULT = 0;
        public const int LT_DOT = 1;
        public const int LT_SHORTDASH = 2;
        public const int LT_DASHDOT = 3;
        public const int LT_DOUBLEDOT = 4;
        public const int LT_LONGDASH = 5;
        public const int LT_DASHDOUBLEDOT = 6;
        public const int LT_SOLID = 7;

        // Line Widths
        public const int LW_DEFAULT = 0;
        public const int LW_NORMAL = 1;
        public const int LW_THICK = 2;

        // Character Precision
        public const int CP_DEFAULT = 0;
        public const int CP_STRING = 1;
        public const int CP_CHAR = 2;
        public const int CP_STROKE = 3;

        // Fill Patterns
        public const int PT_DEFAULT = 0;
        public const int PT_EMPTY = 15;
        public const int PT_SOLID = 16;

        // Marker Symbols
        public const int MK_DEFAULT = 0;
        public const int MK_CROSS = 1;
        public const int MK_PLUS = 2;
        public const int MK_DIAMOND = 3;
        public const int MK_SQUARE = 4;
        public const int MK_6STAR = 5;
        public const int MK_8STAR = 6;
        public const int MK_SDIAMOND = 7;
        public const int MK_SSQUARE = 8;
        public const int MK_DOT = 9;
        public const int MK_CIRCLE = 10;

        // Character Direction
        public const int CD_DEFAULT = 0;
        public const int CD_LR = 1;
        public const int CD_TB = 2;
        public const int CD_RL = 3;
        public const int CD_BT = 4;

        // Foreground & Background Mix
        public const int MIX_DEFAULT = 0;
        public const int MIX_OR = 1;
        public const int MIX_OVER = 2;
        public const int MIX_LEAVE = 3;
        public const int MIX_XOR = 4;
        public const int MIX_UNDER = 5;

        public const int BMX_DEFAULT = 0;
        public const int BMX_OPAQUE = 1;
        public const int BMX_TRANSPARENT = 2;

        public const int FILL_RULE_EVEN_ODD = 0;
        public const int FILL_RULE_WINDING = 1;

        public const int IMG_UNCOMPRESSED = 0;
        public const int IMG_RLE = 1;
        public const int BPP_1 = 1;
        public const int BPP_2 = 2;
        public const int BPP_4 = 4;
        public const int BPP_8 = 8;

        public static uint GetGocaColorArgb(int colorIndex)
        {
            var table = ProgramSymbolSet.SymbolSlot.GocaColors;
            if (colorIndex == 0xFF)
                return table[7];
            if (colorIndex >= 0 && colorIndex < table.Length)
                return table[colorIndex];
            return table[0];
        }
    }

    /// <summary>
    /// Conjugate semi-axis ellipse & rational quadratic fillet generator (ported from HODEllipse & FilletPts).
    /// </summary>
    public class HodEllipseAndFillet
    {
        private static readonly double[] DXgxdq =
        {
            1.0, 0.999847695, 0.999390827, 0.998629534, 0.99756405, 0.996194698,
            0.994521895, 0.992546151, 0.990268068, 0.98768834, 0.984807753, 0.981627183,
            0.9781476, 0.974370064, 0.970295726, 0.965925826, 0.961261695, 0.956304756,
            0.951056516, 0.945518575, 0.93969262, 0.933580426, 0.927183854, 0.920504853,
            0.913545457, 0.906307787, 0.898794046, 0.891006524, 0.882947592, 0.874619707,
            0.866025403, 0.8571673, 0.848048096, 0.838670567, 0.829037572, 0.819152044,
            0.809016994, 0.79863551, 0.788010753, 0.777145961, 0.766044443, 0.75470958,
            0.743144825, 0.731353701, 0.7193398, 0.707106781
        };

        private static readonly double[] DXgydq =
        {
            0.0, 0.017452406, 0.034899496, 0.052335956, 0.069756473, 0.087155742,
            0.104528463, 0.121869343, 0.139173101, 0.156434465, 0.173648177, 0.190808995,
            0.20791169, 0.224951054, 0.241921895, 0.258819045, 0.275637355, 0.292371704,
            0.309016994, 0.325568154, 0.342020143, 0.358367949, 0.374606593, 0.390731128,
            0.406736643, 0.422618261, 0.438371146, 0.453990499, 0.469471562, 0.48480962,
            0.5, 0.515038074, 0.529919264, 0.544639035, 0.559192903, 0.573576436,
            0.587785252, 0.601815023, 0.615661475, 0.629320391, 0.642787609, 0.656059029,
            0.669130606, 0.68199836, 0.69465837, 0.707106781
        };

        private double _dP, _dQ, _dR, _dS;
        private readonly int _iP, _iQ, _iR, _iS;
        private double _dRad, _dCenterX, _dCenterY;
        private readonly double[] _dXq = new double[9];
        private readonly double[] _dYq = new double[9];

        public HodEllipseAndFillet(double p = 0, double q = 0, double r = 0, double s = 0)
        {
            _dP = p; _dQ = q; _dR = r; _dS = s;
            _iP = (int)Math.Round(p);
            _iQ = (int)Math.Round(q);
            _iR = (int)Math.Round(r);
            _iS = (int)Math.Round(s);
        }

        private int Bres(double rad)
        {
            for (int i = 0; i < 9; i++)
            {
                _dXq[i] = rad * DXgxdq[i * 5 + 2];
                _dYq[i] = rad * DXgydq[i * 5 + 2];
            }
            return 8;
        }

        private void Seg1(int[] outX, int[] outY, int idx, double d, double d2)
        {
            outX[idx] = (int)Math.Round(_dP * d / _dRad + _dR * d2 / _dRad + _dCenterX);
            outY[idx] = (int)Math.Round(-(_dS * d / _dRad + _dQ * d2 / _dRad) + _dCenterY);
        }

        private void Seg2(int[] outX, int[] outY, int idx, double d, double d2)
        {
            outX[idx] = (int)Math.Round(_dP * d / _dRad + _dR * d2 / _dRad + _dCenterX);
            outY[idx] = (int)Math.Round(_dS * d / _dRad + _dQ * d2 / _dRad + _dCenterY);
        }

        public static int GetHodEllipse(double p, double q, double r, double s, int[] outX, int[] outY, int centerX, int centerY)
        {
            var e = new HodEllipseAndFillet(p, q, r, s);
            if (outX == null || outY == null || outX.Length < 128 || outY.Length < 128)
                return 0;

            int ptIdx = 0;
            int n5 = Math.Max(Math.Abs(e._iP) + Math.Abs(e._iS), Math.Abs(e._iR) + Math.Abs(e._iQ));
            e._dRad = n5;
            e._dCenterX = centerX;
            e._dCenterY = centerY;
            if (n5 == 0)
            {
                outX[0] = centerX;
                outY[0] = centerY;
                return 1;
            }

            int n6 = e.Bres(e._dRad);
            int lastX = e._iP + centerX;
            int lastY = e._iS + centerY;

            void Emit(double a, double b)
            {
                e.Seg1(outX, outY, ptIdx, a, b);
                if (lastX != outX[ptIdx] || lastY != outY[ptIdx])
                {
                    lastX = outX[ptIdx];
                    lastY = outY[ptIdx++];
                }
            }

            for (int i = 0; i <= n6; i++) Emit(e._dXq[i], e._dYq[i]);
            for (int i = n6; i >= 0; i--) Emit(e._dYq[i], e._dXq[i]);
            for (int i = 0; i <= n6; i++) Emit(-e._dYq[i], e._dXq[i]);
            for (int i = n6; i >= 0; i--) Emit(-e._dXq[i], e._dYq[i]);
            for (int i = 0; i <= n6; i++) Emit(-e._dXq[i], -e._dYq[i]);
            for (int i = n6; i >= 0; i--) Emit(-e._dYq[i], -e._dXq[i]);
            for (int i = 0; i <= n6; i++) Emit(e._dYq[i], -e._dXq[i]);
            for (int i = n6; i >= 0; i--) Emit(e._dXq[i], -e._dYq[i]);

            outX[ptIdx] = outX[0];
            outY[ptIdx++] = outY[0];
            return ptIdx;
        }

        public int GetFilletPoints(int[] inX, int[] inY, int n, int[] outX, int[] outY)
        {
            if (inX == null || inY == null || n <= 0 || outX == null || outY == null)
                return 0;

            // Remove consecutive duplicates
            var cx = new List<int>(n) { inX[0] };
            var cy = new List<int>(n) { inY[0] };
            for (int i = 1; i < n; i++)
            {
                if (inX[i] != cx[cx.Count - 1] || inY[i] != cy[cy.Count - 1])
                {
                    cx.Add(inX[i]);
                    cy.Add(inY[i]);
                }
            }

            n = cx.Count;
            int outIdx = 0;
            outX[outIdx] = cx[0];
            outY[outIdx] = cy[0];
            int lastX = cx[0];
            int lastY = cy[0];
            outIdx++;

            if (n == 1)
            {
                outX[outIdx] = outX[0];
                outY[outIdx++] = outY[0];
                return outIdx;
            }
            if (n == 2)
            {
                outX[outIdx] = cx[1];
                outY[outIdx++] = cy[1];
                return outIdx;
            }

            int srcIdx = 0;
            int[] wx = new int[3];
            int[] wy = new int[3];
            wx[0] = cx[srcIdx]; wy[0] = cy[srcIdx++]; n--;
            wx[1] = cx[srcIdx]; wy[1] = cy[srcIdx++]; n--;

            while (true)
            {
                if (n == 0)
                {
                    if (outIdx < outX.Length)
                    {
                        outX[outIdx] = wx[1];
                        outY[outIdx++] = wy[1];
                    }
                    return outIdx;
                }

                wx[2] = cx[srcIdx];
                wy[2] = cy[srcIdx];
                if (n > 1)
                {
                    wx[2] = (wx[2] + wx[1]) / 2;
                    wy[2] = (wy[2] + wy[1]) / 2;
                }
                n--;

                _dCenterX = wx[0] + wx[2] - wx[1];
                _dCenterY = wy[0] + wy[2] - wy[1];
                _dP = wx[0] - _dCenterX;
                _dQ = wy[2] - _dCenterY;
                _dR = wx[2] - _dCenterX;
                _dS = wy[0] - _dCenterY;

                int rad = Math.Max(Math.Abs((int)_dP) + Math.Abs((int)_dS), Math.Abs((int)_dR) + Math.Abs((int)_dQ));
                _dRad = rad;
                if (rad == 0)
                    return outIdx;

                int nSeg = Bres(_dRad);
                for (int i = 0; i <= nSeg && outIdx < outX.Length; i++)
                {
                    Seg2(outX, outY, outIdx, _dXq[i], _dYq[i]);
                    if (lastX != outX[outIdx] || lastY != outY[outIdx])
                    {
                        lastX = outX[outIdx];
                        lastY = outY[outIdx++];
                    }
                }
                for (int i = nSeg; i >= 0 && outIdx < outX.Length; i--)
                {
                    Seg2(outX, outY, outIdx, _dYq[i], _dXq[i]);
                    if (lastX != outX[outIdx] || lastY != outY[outIdx])
                    {
                        lastX = outX[outIdx];
                        lastY = outY[outIdx++];
                    }
                }
                if ((lastX != wx[2] || lastY != wy[2]) && outIdx < outX.Length)
                {
                    outX[outIdx] = wx[2];
                    outY[outIdx++] = wy[2];
                }
                if (n == 0)
                    return outIdx;

                wx[0] = lastX = wx[2];
                wy[0] = lastY = wy[2];
                wx[1] = cx[srcIdx];
                wy[1] = cy[srcIdx++];
            }
        }
    }

    /// <summary>
    /// Offscreen ARGB 32-bit rasterizer for 3179G GOCA vector graphics (720x384 for 80x24, 9x16 pitch).
    /// </summary>
    public sealed class GraphicsPlane
    {
        public static readonly sbyte[][] PatternData =
        {
            new sbyte[] { -1, -1, -1, -1, -1, -1, -1, -1 },
            new sbyte[] { -1, -1, -1, -18, -1, -1, -1, -18 },
            new sbyte[] { -1, -69, -1, -18, -1, -69, -1, -18 },
            new sbyte[] { 119, -35, -69, -18, 119, -35, -69, -18 },
            new sbyte[] { -69, -52, 51, -18, -69, -52, 51, -18 },
            new sbyte[] { 85, -86, 85, -86, 85, -86, 85, -86 },
            new sbyte[] { 68, 51, -52, 17, 68, 51, -52, 17 },
            new sbyte[] { -120, 34, 68, 17, -120, 34, 68, 17 },
            new sbyte[] { 0, 68, 0, 17, 0, 68, 0, 17 },
            new sbyte[] { -128, -128, -128, -128, -128, -128, -128, -128 },
            new sbyte[] { -1, 0, 0, 0, 0, 0, 0, 0 },
            new sbyte[] { 1, 2, 4, 8, 16, 32, 64, -128 },
            new sbyte[] { 3, 12, 48, -64, 3, 12, 48, -64 },
            new sbyte[] { -128, 64, 32, 16, 8, 4, 2, 1 },
            new sbyte[] { -64, 48, 12, 3, -64, 48, 12, 3 },
            new sbyte[] { 0, 0, 0, 0, 0, 0, 0, 0 },
            new sbyte[] { -1, -1, -1, -1, -1, -1, -1, -1 }
        };

        private readonly object _sync = new object();
        private uint[] _argbBuffer;

        public int ScreenCols { get; private set; } = 80;
        public int ScreenRows { get; private set; } = 24;
        public int CharWidth { get; private set; } = 9;
        public int CharHeight { get; private set; } = 16;
        public int CanvasWidth { get; private set; }
        public int CanvasHeight { get; private set; }
        public bool HasContent { get; private set; }
        public long UpdateCount { get; private set; }
        public ProgramSymbolManager ProgramSymbols { get; set; }

        public int MixMode { get; set; }
        public int LineWidth { get; set; } = GocaConstants.LW_NORMAL;
        public int HodCursorShape { get; set; } = GocaConstants.GCURSOR_SHAPE_CROSSHAIR;
        public bool IsGraphicCursorAttached { get; private set; }
        public int GraphicCursorX { get; private set; }
        public int GraphicCursorY { get; private set; }

        private bool _viewingWindowActive;
        private int _vwXMin, _vwYMin, _vwXMax, _vwYMax;
        private int _clipXMin, _clipYMin, _clipXMax, _clipYMax;

        public GraphicsPlane(int width = 720, int height = 384)
        {
            CanvasWidth = Math.Max(1, width);
            CanvasHeight = Math.Max(1, height);
            _argbBuffer = new uint[CanvasWidth * CanvasHeight];
        }

        public void SetScreenAndCharDimensions(int cols, int rows, int cw = 9, int ch = 16)
        {
            lock (_sync)
            {
                ScreenCols = cols > 0 ? cols : 80;
                ScreenRows = rows > 0 ? rows : 24;
                CharWidth = cw > 0 ? cw : 9;
                CharHeight = ch > 0 ? ch : 16;
                int targetW = ScreenCols * CharWidth;
                int targetH = ScreenRows * CharHeight;
                if (CanvasWidth != targetW || CanvasHeight != targetH)
                    Resize(targetW, targetH);
            }
        }

        public void Resize(int width, int height)
        {
            lock (_sync)
            {
                int w = Math.Max(1, width);
                int h = Math.Max(1, height);
                if (w == CanvasWidth && h == CanvasHeight && _argbBuffer != null)
                    return;

                var next = new uint[w * h];
                if (_argbBuffer != null && HasContent)
                {
                    for (int dy = 0; dy < h; dy++)
                    {
                        int sy = (dy * CanvasHeight) / h;
                        for (int dx = 0; dx < w; dx++)
                        {
                            int sx = (dx * CanvasWidth) / w;
                            next[dy * w + dx] = _argbBuffer[sy * CanvasWidth + sx];
                        }
                    }
                }
                CanvasWidth = w;
                CanvasHeight = h;
                _argbBuffer = next;
                UpdateViewingWindowPixels();
            }
        }

        public void Clear()
        {
            lock (_sync)
            {
                Array.Clear(_argbBuffer, 0, _argbBuffer.Length);
                MixMode = 0;
                HasContent = false;
                _viewingWindowActive = false;
                UpdateCount++;
            }
        }

        public uint[] SnapshotBuffer(out int width, out int height)
        {
            lock (_sync)
            {
                width = CanvasWidth;
                height = CanvasHeight;
                if (!HasContent || _argbBuffer == null)
                    return null;
                var copy = new uint[_argbBuffer.Length];
                Array.Copy(_argbBuffer, copy, _argbBuffer.Length);
                return copy;
            }
        }

        public void AttachGraphicCursor(int x, int y)
        {
            lock (_sync)
            {
                IsGraphicCursorAttached = true;
                GraphicCursorX = x;
                GraphicCursorY = y;
            }
        }

        public void DetachGraphicCursor()
        {
            lock (_sync) { IsGraphicCursorAttached = false; }
        }

        public void SetGraphicCursorPosition(int x, int y)
        {
            lock (_sync)
            {
                GraphicCursorX = x;
                GraphicCursorY = y;
            }
        }

        public void SetViewingWindow(int xMin, int yMin, int xMax, int yMax)
        {
            lock (_sync)
            {
                _vwXMin = xMin; _vwYMin = yMin; _vwXMax = xMax; _vwYMax = yMax;
                _viewingWindowActive = true;
                UpdateViewingWindowPixels();
            }
        }

        public void ClearViewingWindow()
        {
            lock (_sync) { _viewingWindowActive = false; }
        }

        private void UpdateViewingWindowPixels()
        {
            if (!_viewingWindowActive) return;
            int px1 = MapX(_vwXMin);
            int px2 = MapX(_vwXMax);
            int py1 = MapY(_vwYMin);
            int py2 = MapY(_vwYMax);
            _clipXMin = Math.Max(0, Math.Min(px1, px2));
            _clipXMax = Math.Min(CanvasWidth - 1, Math.Max(px1, px2));
            _clipYMin = Math.Max(0, Math.Min(py1, py2));
            _clipYMax = Math.Min(CanvasHeight - 1, Math.Max(py1, py2));
        }

        public int TotalWidth => ScreenCols * CharWidth;
        public int TotalHeight => ScreenRows * CharHeight;
        public int XMax { get { int tw = TotalWidth; return (tw - 1) / 2 + (tw - 1) % 2; } }
        public int YMax => (TotalHeight - 1) / 2;

        public double MapXDouble(double gocaX) => ((gocaX + XMax) * CanvasWidth) / (double)TotalWidth;
        public double MapYDouble(double gocaY) => ((YMax - gocaY) * CanvasHeight) / (double)TotalHeight;
        public int MapX(int gocaX) => (int)Math.Round(MapXDouble(gocaX));
        public int MapY(int gocaY) => (int)Math.Round(MapYDouble(gocaY));

        public int UnmapX(int px)
        {
            int nx = (int)Math.Round((double)px * TotalWidth / Math.Max(1, CanvasWidth));
            return nx - XMax;
        }

        public int UnmapY(int py)
        {
            int ny = (int)Math.Round((double)py * TotalHeight / Math.Max(1, CanvasHeight));
            return YMax - ny;
        }

        public uint GetPixel(int x, int y)
        {
            if (x >= 0 && x < CanvasWidth && y >= 0 && y < CanvasHeight)
                return _argbBuffer[y * CanvasWidth + x];
            return 0u;
        }

        public void SetPixelDirect(int x, int y, uint colorArgb)
        {
            if (_viewingWindowActive && (x < _clipXMin || x > _clipXMax || y < _clipYMin || y > _clipYMax))
                return;
            if (x >= 0 && x < CanvasWidth && y >= 0 && y < CanvasHeight)
            {
                _argbBuffer[y * CanvasWidth + x] = colorArgb;
                HasContent = true;
                UpdateCount++;
            }
        }

        public void SetPixel(int x, int y, uint colorArgb)
        {
            if (_viewingWindowActive && (x < _clipXMin || x > _clipXMax || y < _clipYMin || y > _clipYMax))
                return;
            if (x < 0 || x >= CanvasWidth || y < 0 || y >= CanvasHeight)
                return;
            if (MixMode == GocaConstants.MIX_LEAVE)
                return;

            int idx = y * CanvasWidth + x;
            uint dst = _argbBuffer[idx];
            uint dstA = (dst >> 24) & 0xFFu;
            if (MixMode == GocaConstants.MIX_UNDER && dstA != 0)
                return;
            if (MixMode == GocaConstants.MIX_XOR)
            {
                _argbBuffer[idx] = 0xFF000000u | (dst ^ colorArgb);
                HasContent = true;
                UpdateCount++;
                return;
            }

            uint srcA = (colorArgb >> 24) & 0xFFu;
            if (srcA == 0) return;
            if (srcA == 255 || dstA == 0)
            {
                _argbBuffer[idx] = colorArgb;
            }
            else
            {
                uint srcR = (colorArgb >> 16) & 0xFFu;
                uint srcG = (colorArgb >> 8) & 0xFFu;
                uint srcB = colorArgb & 0xFFu;
                uint dstR = (dst >> 16) & 0xFFu;
                uint dstG = (dst >> 8) & 0xFFu;
                uint dstB = dst & 0xFFu;

                uint inv = 255u - srcA;
                uint outA = Math.Min(255u, srcA + (dstA * inv + 127u) / 255u);
                uint outR = (srcR * srcA + dstR * inv + 127u) / 255u;
                uint outG = (srcG * srcA + dstG * inv + 127u) / 255u;
                uint outB = (srcB * srcA + dstB * inv + 127u) / 255u;
                _argbBuffer[idx] = (outA << 24) | (outR << 16) | (outG << 8) | outB;
            }
            HasContent = true;
            UpdateCount++;
        }

        public void DrawLineBresenham(int x0, int y0, int x1, int y1, uint color)
        {
            int dx = Math.Abs(x1 - x0);
            int dy = Math.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int err = dx - dy;
            int curX = x0, curY = y0;

            while (true)
            {
                SetPixel(curX, curY, color);
                if (curX == x1 && curY == y1) break;
                int e2 = 2 * err;
                if (e2 > -dy) { err -= dy; curX += sx; }
                if (e2 < dx) { err += dx; curY += sy; }
            }
        }

        public void DrawLine(double x0, double y0, double x1, double y1, uint colorArgb, int lineType, int lineWidth)
        {
            lock (_sync)
            {
                uint rgb = (colorArgb != 0 ? colorArgb : GocaConstants.GetGocaColorArgb(0)) & 0x00FFFFFFu;
                uint full = 0xFF000000u | rgb;
                int ix0 = (int)Math.Round(x0);
                int iy0 = (int)Math.Round(y0);
                int ix1 = (int)Math.Round(x1);
                int iy1 = (int)Math.Round(y1);
                int thickness = (lineWidth == GocaConstants.LW_THICK) ? 2 : 1;

                if (thickness <= 1)
                {
                    if (lineType != GocaConstants.LT_SOLID && lineType != GocaConstants.LT_DEFAULT)
                        DrawStyledLine(ix0, iy0, ix1, iy1, full, lineType, 1);
                    else
                        DrawLineBresenham(ix0, iy0, ix1, iy1, full);
                }
                else
                {
                    DrawStyledLine(ix0, iy0, ix1, iy1, full, lineType, thickness);
                }
                HasContent = true;
                UpdateCount++;
            }
        }

        private void DrawStyledLine(int x1, int y1, int x2, int y2, uint color, int lineType, int thickness)
        {
            int dx = Math.Abs(x2 - x1);
            int dy = Math.Abs(y2 - y1);
            int sx = x1 < x2 ? 1 : -1;
            int sy = y1 < y2 ? 1 : -1;
            int err = dx - dy;
            int curX = x1, curY = y1, step = 0;

            while (true)
            {
                if (ShouldPlotStep(step, lineType))
                {
                    SetPixel(curX, curY, color);
                    if (thickness >= 2)
                    {
                        SetPixel(curX + 1, curY, color);
                        SetPixel(curX, curY + 1, color);
                        SetPixel(curX + 1, curY + 1, color);
                    }
                }
                step++;
                if (curX == x2 && curY == y2) break;
                int e2 = 2 * err;
                if (e2 > -dy) { err -= dy; curX += sx; }
                if (e2 < dx) { err += dx; curY += sy; }
            }
        }

        private static bool ShouldPlotStep(int step, int lineType)
        {
            switch (lineType)
            {
                case GocaConstants.LT_DOT: return (step % 4) < 2;
                case GocaConstants.LT_SHORTDASH: return (step % 6) < 4;
                case GocaConstants.LT_DASHDOT: { int m = step % 12; return m < 6 || (m >= 8 && m < 10); }
                case GocaConstants.LT_DOUBLEDOT: { int m = step % 10; return m < 2 || (m >= 4 && m < 6); }
                case GocaConstants.LT_LONGDASH: return (step % 11) < 8;
                case GocaConstants.LT_DASHDOUBLEDOT: { int m = step % 18; return m < 8 || (m >= 10 && m < 12) || (m >= 14 && m < 16); }
                default: return true;
            }
        }

        public void DrawArc(double cx, double cy, double rx, double ry, double startAngleDeg, double sweepAngleDeg,
            uint colorArgb, int lineType, int lineWidth, bool isFull)
        {
            if (rx <= 0) rx = 1.0;
            if (ry <= 0) ry = 1.0;
            int numSteps = (int)Math.Max(36, Math.Max(rx, ry) * 6);
            double startRad = startAngleDeg * Math.PI / 180.0;
            double sweepRad = isFull ? (2.0 * Math.PI) : (sweepAngleDeg * Math.PI / 180.0);
            double stepRad = sweepRad / numSteps;

            double prevX = cx + rx * Math.Cos(startRad);
            double prevY = cy - ry * Math.Sin(startRad);
            for (int i = 1; i <= numSteps; i++)
            {
                double a = startRad + i * stepRad;
                double nextX = cx + rx * Math.Cos(a);
                double nextY = cy - ry * Math.Sin(a);
                DrawLine(prevX, prevY, nextX, nextY, colorArgb, lineType, lineWidth);
                prevX = nextX;
                prevY = nextY;
            }
        }

        private struct NodeInter : IComparable<NodeInter>
        {
            public readonly int X;
            public readonly int Dir;
            public NodeInter(int x, int dir) { X = x; Dir = dir; }
            public int CompareTo(NodeInter other) => X.CompareTo(other.X);
        }

        private void PlotFillPixel(int x, int y, uint colorArgb, bool isMixOr)
        {
            if (!isMixOr)
            {
                SetPixel(x, y, colorArgb);
                return;
            }
            uint dst = GetPixel(x, y);
            uint outR = Math.Min(255u, ((dst >> 16) & 0xFFu) | ((colorArgb >> 16) & 0xFFu));
            uint outG = Math.Min(255u, ((dst >> 8) & 0xFFu) | ((colorArgb >> 8) & 0xFFu));
            uint outB = Math.Min(255u, (dst & 0xFFu) | (colorArgb & 0xFFu));
            uint outA = Math.Max((dst >> 24) & 0xFFu, (colorArgb >> 24) & 0xFFu);
            if (outA == 0 && (outR != 0 || outG != 0 || outB != 0)) outA = 255u;
            SetPixelDirect(x, y, (outA << 24) | (outR << 16) | (outG << 8) | outB);
        }

        public void FillArea(int[] px, int[] py, int numPoints, int[] polyCounts, int numPolys,
            uint fillColorArgb, int patternSet, int pattern,
            bool drawBoundary, uint boundaryColorArgb, int lineType, int lineWidth,
            int bgMix, uint bgColorArgb, int fillRule)
        {
            lock (_sync)
            {
                if (px == null || py == null || numPoints < 3) return;
                uint fill = fillColorArgb != 0 ? fillColorArgb : GocaConstants.GetGocaColorArgb(0);
                bool isOpaqueBg = bgMix == GocaConstants.BMX_OPAQUE;

                int minY = py[0], maxY = py[0], minX = px[0], maxX = px[0];
                for (int i = 1; i < numPoints; i++)
                {
                    if (py[i] < minY) minY = py[i];
                    if (py[i] > maxY) maxY = py[i];
                    if (px[i] < minX) minX = px[i];
                    if (px[i] > maxX) maxX = px[i];
                }
                int bW = maxX - minX + 1;
                int bH = maxY - minY + 1;
                bool isMixOr = MixMode == GocaConstants.MIX_OR && bW >= 5 && bH >= 5 && (bW * bH >= 100);

                if (pattern != GocaConstants.PT_EMPTY)
                {
                    minY = Math.Max(0, minY);
                    maxY = Math.Min(CanvasHeight - 1, maxY);

                    var nodes = new List<NodeInter>(32);
                    sbyte[] patRows = (pattern >= 0 && pattern < PatternData.Length) ? PatternData[pattern] : PatternData[0];
                    ProgramSymbolSet.SymbolSlot psSlot = (patternSet >= 0x40 && ProgramSymbols != null)
                        ? ProgramSymbols.GetSymbol(patternSet, pattern)
                        : null;
                    uint[] psArgb = psSlot != null ? psSlot.GetScaledArgbPixels(psSlot.Width, psSlot.Height, fill, bgColorArgb) : null;

                    for (int y = minY; y <= maxY; y++)
                    {
                        nodes.Clear();
                        int offset = 0;
                        int polyCount = (polyCounts != null && numPolys > 0) ? numPolys : 1;
                        for (int p = 0; p < polyCount; p++)
                        {
                            int pLen = (polyCounts != null && p < polyCounts.Length) ? polyCounts[p] : numPoints;
                            if (pLen >= 3)
                            {
                                int j = pLen - 1;
                                for (int i = 0; i < pLen; i++)
                                {
                                    int yi = py[offset + i], yj = py[offset + j];
                                    int xi = px[offset + i], xj = px[offset + j];
                                    if ((yi < y && yj >= y) || (yj < y && yi >= y))
                                    {
                                        int ix = xi + (int)Math.Round((double)(y - yi) / (yj - yi) * (xj - xi));
                                        nodes.Add(new NodeInter(ix, yj > yi ? 1 : -1));
                                    }
                                    j = i;
                                }
                            }
                            offset += pLen;
                        }

                        nodes.Sort();

                        void FillSpan(int leftX, int rightX)
                        {
                            leftX = Math.Max(0, leftX);
                            rightX = Math.Min(CanvasWidth - 1, rightX);
                            for (int x = leftX; x <= rightX; x++)
                            {
                                if (psSlot != null && psSlot.Width > 0 && psSlot.Height > 0)
                                {
                                    int pIdx = (y % psSlot.Height) * psSlot.Width + (x % psSlot.Width);
                                    bool bit = psSlot.PixelData != null && pIdx < psSlot.PixelData.Length && psSlot.PixelData[pIdx] != 0;
                                    if (bit)
                                    {
                                        uint c = (psSlot.IsTriplePlane && psArgb != null && pIdx < psArgb.Length) ? psArgb[pIdx] : fill;
                                        PlotFillPixel(x, y, c, isMixOr);
                                    }
                                    else if (isOpaqueBg)
                                    {
                                        PlotFillPixel(x, y, bgColorArgb, isMixOr);
                                    }
                                }
                                else if (pattern == GocaConstants.PT_SOLID || pattern == 16 || pattern == 0)
                                {
                                    PlotFillPixel(x, y, fill, isMixOr);
                                }
                                else
                                {
                                    int b = (byte)patRows[y & 7];
                                    if (((b >> (7 - (x & 7))) & 1) != 0)
                                        PlotFillPixel(x, y, fill, isMixOr);
                                    else if (isOpaqueBg)
                                        PlotFillPixel(x, y, bgColorArgb, isMixOr);
                                }
                            }
                        }

                        if (fillRule == GocaConstants.FILL_RULE_WINDING)
                        {
                            int winding = 0;
                            for (int i = 0; i < nodes.Count - 1; i++)
                            {
                                winding += nodes[i].Dir;
                                if (winding != 0)
                                    FillSpan(nodes[i].X, nodes[i + 1].X);
                            }
                        }
                        else
                        {
                            for (int i = 0; i + 1 < nodes.Count; i += 2)
                                FillSpan(nodes[i].X, nodes[i + 1].X);
                        }
                    }
                }

                if (drawBoundary && boundaryColorArgb != 0)
                {
                    int offset = 0;
                    int polyCount = (polyCounts != null && numPolys > 0) ? numPolys : 1;
                    for (int p = 0; p < polyCount; p++)
                    {
                        int pLen = (polyCounts != null && p < polyCounts.Length) ? polyCounts[p] : numPoints;
                        if (pLen >= 2)
                        {
                            for (int i = 0; i < pLen - 1; i++)
                                DrawLine(px[offset + i], py[offset + i], px[offset + i + 1], py[offset + i + 1], boundaryColorArgb, lineType, lineWidth);
                            if (pLen >= 3 && (px[offset] != px[offset + pLen - 1] || py[offset] != py[offset + pLen - 1]))
                                DrawLine(px[offset + pLen - 1], py[offset + pLen - 1], px[offset], py[offset], boundaryColorArgb, lineType, lineWidth);
                        }
                        offset += pLen;
                    }
                }
                HasContent = true;
                UpdateCount++;
            }
        }

        public void DrawMarker(double x, double y, int markerType, int size, uint colorArgb)
        {
            uint color = colorArgb != 0 ? colorArgb : GocaConstants.GetGocaColorArgb(0);
            double s = Math.Max(3.0, size > 0 ? size : 5.0);

            switch (markerType)
            {
                case GocaConstants.MK_CROSS:
                    DrawLine(x - s, y - s, x + s, y + s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x - s, y + s, x + s, y - s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    break;
                case GocaConstants.MK_PLUS:
                case GocaConstants.MK_DEFAULT:
                    DrawLine(x - s, y, x + s, y, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x, y - s, x, y + s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    break;
                case GocaConstants.MK_DIAMOND:
                    DrawLine(x, y - s, x + s, y, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x + s, y, x, y + s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x, y + s, x - s, y, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x - s, y, x, y - s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    break;
                case GocaConstants.MK_SQUARE:
                    DrawLine(x - s, y - s, x + s, y - s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x + s, y - s, x + s, y + s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x + s, y + s, x - s, y + s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x - s, y + s, x - s, y - s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    break;
                case GocaConstants.MK_6STAR:
                    DrawLine(x - s, y, x + s, y, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x - s / 2.0, y - s, x + s / 2.0, y + s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x - s / 2.0, y + s, x + s / 2.0, y - s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    break;
                case GocaConstants.MK_8STAR:
                    DrawLine(x - s, y, x + s, y, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x, y - s, x, y + s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x - s, y - s, x + s, y + s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    DrawLine(x - s, y + s, x + s, y - s, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                    break;
                case GocaConstants.MK_SDIAMOND:
                    FillArea(new[] { (int)Math.Round(x), (int)Math.Round(x + s), (int)Math.Round(x), (int)Math.Round(x - s) },
                             new[] { (int)Math.Round(y - s), (int)Math.Round(y), (int)Math.Round(y + s), (int)Math.Round(y) },
                             4, null, 1, color, 0, GocaConstants.PT_SOLID, false, 0, 0, 0, 2, 0xFF000000u, GocaConstants.FILL_RULE_EVEN_ODD);
                    break;
                case GocaConstants.MK_SSQUARE:
                    FillArea(new[] { (int)Math.Round(x - s), (int)Math.Round(x + s), (int)Math.Round(x + s), (int)Math.Round(x - s) },
                             new[] { (int)Math.Round(y - s), (int)Math.Round(y - s), (int)Math.Round(y + s), (int)Math.Round(y + s) },
                             4, null, 1, color, 0, GocaConstants.PT_SOLID, false, 0, 0, 0, 2, 0xFF000000u, GocaConstants.FILL_RULE_EVEN_ODD);
                    break;
                case GocaConstants.MK_DOT:
                    DrawArc(x, y, 2.0, 2.0, 0.0, 360.0, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL, true);
                    break;
                default:
                    DrawArc(x, y, s, s, 0.0, 360.0, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL, true);
                    break;
            }
        }

        public void DrawVectorText(double x, double y, string text, uint colorArgb,
            double cellWidth, double cellHeight, int dir, double angle, double shearAngle)
        {
            if (string.IsNullOrEmpty(text)) return;
            uint color = colorArgb != 0 ? colorArgb : GocaConstants.GetGocaColorArgb(0);
            double cw = cellWidth > 0 ? cellWidth : 9.0;
            double ch = cellHeight > 0 ? cellHeight : 16.0;
            double curX = x, curY = y;

            double screenAngle = -angle;
            double radAngle = screenAngle * Math.PI / 180.0;
            double cosA = Math.Cos(radAngle);
            double sinA = Math.Sin(radAngle);

            if (angle == 0.0)
            {
                if (dir == GocaConstants.CD_TB) curY += ch;
                else if (dir == GocaConstants.CD_RL) curX -= cw;
            }

            for (int i = 0; i < text.Length; i++)
            {
                DrawVssChar(curX, curY, text[i], color, cw, ch, screenAngle, shearAngle);
                if (angle != 0.0)
                {
                    curX += cw * cosA;
                    curY += cw * sinA;
                }
                else
                {
                    switch (dir)
                    {
                        case GocaConstants.CD_TB: curY += ch; break;
                        case GocaConstants.CD_RL: curX -= cw; break;
                        case GocaConstants.CD_BT: curY -= ch; break;
                        default: curX += cw; break;
                    }
                }
            }
        }

        private void DrawVssChar(double x, double y, char c, uint color, double cw, double ch, double angle, double shearAngle)
        {
            int code = c;
            if (code < VectorSymbolData.VssSymbolStart || code >= 256)
                return;
            int offset = VectorSymbolData.VssOffsets[code];
            if (offset < 0)
                return;

            double radAngle = angle * Math.PI / 180.0;
            double cosA = Math.Cos(radAngle);
            double sinA = Math.Sin(radAngle);
            double tanShear = Math.Tan(shearAngle * Math.PI / 180.0);

            int ptr = offset;
            char[] vss = VectorSymbolData.VssData;
            while (ptr < vss.Length && vss[ptr] != VectorSymbolData.EndDefault)
            {
                int order = vss[ptr] & 0xFF;
                if (order == 0xC1 && ptr + 1 < vss.Length)
                {
                    int byteLen = vss[ptr + 1] & 0xFF;
                    int numPts = byteLen / 4;
                    int dataPtr = ptr + 2;
                    if (numPts >= 2 && dataPtr + byteLen <= vss.Length)
                    {
                        double prevX = 0, prevY = 0;
                        for (int p = 0; p < numPts; p++)
                        {
                            int vx = ((vss[dataPtr + p * 4] & 0xFF) << 8) | (vss[dataPtr + p * 4 + 1] & 0xFF);
                            int vy = ((vss[dataPtr + p * 4 + 2] & 0xFF) << 8) | (vss[dataPtr + p * 4 + 3] & 0xFF);
                            double nx = ((double)vx / VectorSymbolData.VssWidth) * cw;
                            double ny = -((double)vy / VectorSymbolData.VssHeight) * ch;
                            double sx = nx - ny * tanShear;
                            double sy = ny;
                            double rx = angle != 0.0 ? (sx * cosA - sy * sinA) : sx;
                            double ry = angle != 0.0 ? (sx * sinA + sy * cosA) : sy;
                            double px = x + rx;
                            double py = y + ry;
                            if (p > 0)
                                DrawLine(prevX, prevY, px, py, color, GocaConstants.LT_SOLID, GocaConstants.LW_NORMAL);
                            prevX = px;
                            prevY = py;
                        }
                    }
                    ptr += 2 + byteLen;
                }
                else
                {
                    ptr++;
                }
            }
        }

        public void DrawImage(int x, int y, int width, int height, byte[] imageData, uint fgColorArgb, int bitDepth, int compressionMode, int multiplier)
        {
            lock (_sync)
            {
                if (imageData == null || width <= 0 || height <= 0) return;
                uint fg = fgColorArgb != 0 ? fgColorArgb : GocaConstants.GetGocaColorArgb(0);
                int m = multiplier > 0 ? multiplier : 1;
                byte[] raw = compressionMode == GocaConstants.IMG_RLE
                    ? DecompressGocaRle(imageData, width, height, bitDepth)
                    : imageData;
                int depth = (bitDepth == 2 || bitDepth == 4 || bitDepth == 8) ? bitDepth : 1;

                void PlotScaled(int col, int row, uint c)
                {
                    if (m <= 1)
                    {
                        SetPixel(x + col, y + row, c);
                    }
                    else
                    {
                        for (int dy = 0; dy < m; dy++)
                            for (int dx = 0; dx < m; dx++)
                                SetPixel(x + col * m + dx, y + row * m + dy, c);
                    }
                }

                if (depth == 1)
                {
                    int bpr = (width + 7) / 8;
                    for (int row = 0; row < height; row++)
                    {
                        int ro = row * bpr;
                        for (int col = 0; col < width; col++)
                        {
                            int bi = ro + (col / 8);
                            if (bi < raw.Length && ((raw[bi] >> (7 - (col % 8))) & 1) != 0)
                                PlotScaled(col, row, fg);
                        }
                    }
                }
                else if (depth == 2)
                {
                    int bpr = (width + 3) / 4;
                    for (int row = 0; row < height; row++)
                    {
                        int ro = row * bpr;
                        for (int col = 0; col < width; col++)
                        {
                            int bi = ro + (col / 4);
                            if (bi < raw.Length)
                            {
                                int val = (raw[bi] >> ((3 - (col % 4)) * 2)) & 0x03;
                                if (val != 0)
                                {
                                    uint pc = val == 1 ? GocaConstants.GetGocaColorArgb(1)
                                            : val == 2 ? GocaConstants.GetGocaColorArgb(2)
                                            : GocaConstants.GetGocaColorArgb(4);
                                    PlotScaled(col, row, pc);
                                }
                            }
                        }
                    }
                }
                else if (depth == 4)
                {
                    int bpr = (width + 1) / 2;
                    for (int row = 0; row < height; row++)
                    {
                        int ro = row * bpr;
                        for (int col = 0; col < width; col++)
                        {
                            int bi = ro + (col / 2);
                            if (bi < raw.Length)
                            {
                                int val = (raw[bi] >> ((1 - (col % 2)) * 4)) & 0x0F;
                                if (val != 0) PlotScaled(col, row, GocaConstants.GetGocaColorArgb(val));
                            }
                        }
                    }
                }
                else
                {
                    for (int row = 0; row < height; row++)
                    {
                        int ro = row * width;
                        for (int col = 0; col < width; col++)
                        {
                            int bi = ro + col;
                            if (bi < raw.Length && raw[bi] != 0)
                                PlotScaled(col, row, GocaConstants.GetGocaColorArgb(raw[bi]));
                        }
                    }
                }
                HasContent = true;
                UpdateCount++;
            }
        }

        private static byte[] DecompressGocaRle(byte[] rleData, int width, int height, int bitDepth)
        {
            if (rleData == null || rleData.Length == 0) return Array.Empty<byte>();
            int depth = (bitDepth == 2 || bitDepth == 4 || bitDepth == 8) ? bitDepth : 1;
            int expected = ((width * depth + 7) / 8) * height;
            var outBuf = new byte[expected];
            int outIdx = 0, inIdx = 0;

            while (inIdx < rleData.Length && outIdx < expected)
            {
                int count = rleData[inIdx++];
                if (count == 0)
                {
                    if (inIdx < rleData.Length)
                    {
                        int litLen = rleData[inIdx++];
                        for (int k = 0; k < litLen && inIdx < rleData.Length && outIdx < expected; k++)
                            outBuf[outIdx++] = rleData[inIdx++];
                    }
                }
                else if (inIdx < rleData.Length)
                {
                    byte val = rleData[inIdx++];
                    for (int k = 0; k < count && outIdx < expected; k++)
                        outBuf[outIdx++] = val;
                }
            }
            return outBuf;
        }
    }

    /// <summary>
    /// Decodes IBM 3179G GOCA drawing & procedure order streams into GraphicsPlane.
    /// </summary>
    public sealed class GocaDecoder
    {
        private readonly object _sync = new object();
        public GraphicsPlane Plane { get; }
        public ProgramSymbolManager ProgramSymbols { get; set; }

        private int _curX, _curY;
        private uint _curColor = GocaConstants.GetGocaColorArgb(0);
        private int _fgMix = GocaConstants.MIX_DEFAULT;
        private int _bgMix = GocaConstants.BMX_DEFAULT;
        private uint _bgColor = GocaConstants.GetGocaColorArgb(8);
        private int _lineType = GocaConstants.LT_SOLID;
        private int _lineWidth = GocaConstants.LW_NORMAL;
        private int _markerType = GocaConstants.MK_PLUS;
        private int _markerSize = 5;
        private uint _markerColor = GocaConstants.GetGocaColorArgb(0);
        private int _pattern = GocaConstants.PT_SOLID;
        private int _patternSet;
        private uint _fillColor = GocaConstants.GetGocaColorArgb(0);
        private int _charDir = GocaConstants.CD_LR;
        private double _charAngle, _charShear;
        private double _charWidth = 9.0, _charHeight = 16.0;
        private int _charSet;
        private int _charPrecision = GocaConstants.CP_STRING;

        private int _arcP = 1, _arcQ = 1, _arcR = 0, _arcS = 0;

        private int _defColorIndex;
        private int _defFmix = GocaConstants.MIX_DEFAULT;
        private int _defLineType = GocaConstants.LT_SOLID;
        private int _defLineWidth = GocaConstants.LW_NORMAL;
        private int _defPattern = GocaConstants.PT_SOLID;
        private int _defPatternSet;

        private bool _inArea;
        private bool _areaDrawBoundary = true;
        private int _areaFillRule = GocaConstants.FILL_RULE_EVEN_ODD;
        private readonly List<int> _areaPtsX = new List<int>();
        private readonly List<int> _areaPtsY = new List<int>();
        private readonly List<int> _areaPolys = new List<int>();
        private int _currentPolyPts;

        private bool _inImage;
        private int _imgX, _imgY, _imgW, _imgH;
        private int _imgBitDepth = GocaConstants.BPP_1;
        private int _imgCompression = GocaConstants.IMG_UNCOMPRESSED;
        private int _imgMult = 1;
        private readonly List<byte> _imgBuf = new List<byte>();

        private readonly Dictionary<int, byte[]> _segmentStore = new Dictionary<int, byte[]>();
        private int _callDepth;
        private byte[] _partialOrderBuffer = Array.Empty<byte>();

        public bool IsGraphicsCursorActive { get; set; }
        public int GraphicCursorX { get; private set; }
        public int GraphicCursorY { get; private set; }

        public GocaDecoder(GraphicsPlane plane, ProgramSymbolManager psm = null)
        {
            Plane = plane;
            ProgramSymbols = psm;
            if (Plane != null)
                Plane.ProgramSymbols = psm;
        }

        public void SetGraphicCursorPosition(int gx, int gy)
        {
            lock (_sync)
            {
                GraphicCursorX = gx;
                GraphicCursorY = gy;
                Plane?.SetGraphicCursorPosition(gx, gy);
            }
        }

        public void ResetDefaults()
        {
            lock (_sync)
            {
                _curX = 0; _curY = 0;
                IsGraphicsCursorActive = false;
                GraphicCursorX = 0; GraphicCursorY = 0;
                _segmentStore.Clear();
                _partialOrderBuffer = Array.Empty<byte>();
                _defColorIndex = 0;
                _defFmix = GocaConstants.MIX_DEFAULT;
                _defLineType = GocaConstants.LT_SOLID;
                _defLineWidth = GocaConstants.LW_NORMAL;
                _defPattern = GocaConstants.PT_SOLID;
                _defPatternSet = 0;
                ResetAttributesUnsafe();
            }
        }

        private void ResetAttributesUnsafe()
        {
            _curColor = GocaConstants.GetGocaColorArgb(_defColorIndex);
            _fgMix = _defFmix;
            if (Plane != null) Plane.MixMode = _defFmix;
            _bgMix = GocaConstants.BMX_DEFAULT;
            _bgColor = GocaConstants.GetGocaColorArgb(8);
            _lineType = _defLineType;
            _lineWidth = _defLineWidth;
            _markerType = GocaConstants.MK_PLUS;
            _markerSize = 5;
            _markerColor = _curColor;
            _pattern = _defPattern;
            _patternSet = _defPatternSet;
            _fillColor = _curColor;
            _charDir = GocaConstants.CD_LR;
            _charAngle = 0.0;
            _charShear = 0.0;
            _charWidth = 9.0;
            _charHeight = 16.0;
            _charSet = 0;
            _charPrecision = GocaConstants.CP_STRING;
            _inArea = false;
            _areaPtsX.Clear(); _areaPtsY.Clear(); _areaPolys.Clear(); _currentPolyPts = 0;
            _inImage = false;
            _imgBuf.Clear();
            _arcP = 1; _arcQ = 1; _arcR = 0; _arcS = 0;
        }

        private static int GetOrderLength(byte[] data, int idx, int end)
        {
            int order = data[idx];
            if (order == GocaConstants.G_NOP1 || order == 0xFF || order == GocaConstants.G_COMT)
                return 1;
            if (order == GocaConstants.G_ENDPROLOGUE || order == GocaConstants.G_ENDSEGM ||
                order == GocaConstants.G_GEAR || order == GocaConstants.G_GERASE || order == GocaConstants.G_GPOP)
            {
                return (idx + 1 < end && data[idx + 1] == 0x00) ? 2 : 1;
            }
            if (order == GocaConstants.G_GEIMG)
                return (idx + 1 < end) ? (data[idx + 1] + 2) : 1;
            if (idx + 1 >= end)
                return -1;
            if (order == GocaConstants.G_GSFLW)
                return (idx + 3 == end) ? 3 : 2;
            if (order < 0x20)
                return 2;
            if (order == GocaConstants.G_GSCS && data[idx + 1] == 0x01 && idx + 2 < end)
                return 3;
            if (order == GocaConstants.G_GSPT || order == GocaConstants.G_GSMT ||
                order == GocaConstants.G_GSCS || order == GocaConstants.G_GSCD ||
                order == GocaConstants.G_GSCC || order == GocaConstants.G_GSMP ||
                order == GocaConstants.G_GSMS_SET || order == GocaConstants.G_GBAR)
            {
                return 2;
            }
            if (order == GocaConstants.G_GCALL)
                return (data[idx + 1] == 0x04 && idx + 5 < end) ? 6 : 5;

            return data[idx + 1] + 2;
        }

        public void DecodeStream(byte[] data, int offset, int length)
        {
            if (data == null || length <= 0 || offset < 0 || offset + length > data.Length)
                return;

            lock (_sync)
            {
                byte[] input;
                int idx, len;
                if (_partialOrderBuffer.Length > 0)
                {
                    input = new byte[_partialOrderBuffer.Length + length];
                    Array.Copy(_partialOrderBuffer, 0, input, 0, _partialOrderBuffer.Length);
                    Array.Copy(data, offset, input, _partialOrderBuffer.Length, length);
                    idx = 0;
                    len = input.Length;
                    _partialOrderBuffer = Array.Empty<byte>();
                }
                else
                {
                    input = data;
                    idx = offset;
                    len = length;
                }

                DecodeStreamDirect(input, idx, len);
            }
        }

        private void DecodeStreamDirect(byte[] input, int idx, int length)
        {
            int end = idx + length;
            while (idx < end)
            {
                int order = input[idx];
                int orderLen = GetOrderLength(input, idx, end);
                if (orderLen < 0 || idx + orderLen > end)
                {
                    int rem = end - idx;
                    _partialOrderBuffer = new byte[rem];
                    Array.Copy(input, idx, _partialOrderBuffer, 0, rem);
                    break;
                }

                int payloadLen = orderLen >= 2 ? input[idx + 1] : 0;

                switch (order)
                {
                    case GocaConstants.G_NOP1:
                    case 0xFF:
                        idx++;
                        break;

                    case GocaConstants.G_GERASE:
                        Plane?.Clear();
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GEAR:
                        EndArea();
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GEIMG:
                        EndImage();
                        idx += orderLen;
                        break;

                    case GocaConstants.G_BEGSEGM:
                        if (idx + 5 < end)
                        {
                            int segId = (input[idx + 2] << 24) | (input[idx + 3] << 16) | (input[idx + 4] << 8) | input[idx + 5];
                            if (segId != 0 && _callDepth == 0)
                            {
                                int segStart = idx;
                                int search = idx + orderLen;
                                while (search < end)
                                {
                                    int o = input[search];
                                    int oLen = GetOrderLength(input, search, end);
                                    if (oLen <= 0) break;
                                    search += oLen;
                                    if (o == GocaConstants.G_ENDSEGM) break;
                                }
                                int fullLen = search - segStart;
                                if (fullLen > 0 && segStart + fullLen <= end)
                                {
                                    var segBytes = new byte[fullLen];
                                    Array.Copy(input, segStart, segBytes, 0, fullLen);
                                    _segmentStore[segId] = segBytes;
                                }
                            }
                            if (idx + 7 < end && (input[idx + 7] & 0x06) == 0)
                                ResetAttributesUnsafe();
                        }
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GCALL:
                        if (_callDepth < 16)
                        {
                            int targetSeg = -1;
                            if (orderLen == 6 && idx + 5 < end)
                                targetSeg = (input[idx + 2] << 24) | (input[idx + 3] << 16) | (input[idx + 4] << 8) | input[idx + 5];
                            else if (idx + 4 < end)
                                targetSeg = (input[idx + 1] << 24) | (input[idx + 2] << 16) | (input[idx + 3] << 8) | input[idx + 4];

                            if (_segmentStore.TryGetValue(targetSeg, out byte[] segBytes))
                            {
                                _callDepth++;
                                DecodeStreamDirect(segBytes, 0, segBytes.Length);
                                _callDepth--;
                            }
                        }
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSCP:
                        if (payloadLen >= 4 && idx + 5 < end)
                        {
                            _curX = ReadCoord(input, idx + 2);
                            _curY = ReadCoord(input, idx + 4);
                        }
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSAP:
                        if (idx + 9 < end)
                        {
                            _arcP = ReadCoord(input, idx + 2);
                            _arcQ = ReadCoord(input, idx + 4);
                            _arcR = ReadCoord(input, idx + 6);
                            _arcS = ReadCoord(input, idx + 8);
                        }
                        else
                        {
                            _arcP = 1; _arcQ = 1; _arcR = 0; _arcS = 0;
                        }
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSVW_DEF:
                    case GocaConstants.G_GSVW:
                        if (payloadLen >= 8 && idx + 9 < end)
                        {
                            Plane?.SetViewingWindow(
                                ReadCoord(input, idx + 2), ReadCoord(input, idx + 4),
                                ReadCoord(input, idx + 6), ReadCoord(input, idx + 8));
                        }
                        else if (payloadLen == 0)
                        {
                            Plane?.ClearViewingWindow();
                        }
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSCA:
                        if (payloadLen >= 4 && idx + 5 < end)
                        {
                            int ax = ReadCoord(input, idx + 2);
                            int ay = ReadCoord(input, idx + 4);
                            if (ax != 0 || ay != 0)
                                _charAngle = Math.Atan2(ay, ax) * 180.0 / Math.PI;
                        }
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSCH:
                        if (payloadLen >= 8 && idx + 9 < end)
                        {
                            int wInt = ReadCoord(input, idx + 2);
                            int hInt = ReadCoord(input, idx + 4);
                            int wFrac = (input[idx + 6] << 8) | input[idx + 7];
                            int hFrac = (input[idx + 8] << 8) | input[idx + 9];
                            _charWidth = wInt + (wFrac / 65536.0);
                            _charHeight = hInt + (hFrac / 65536.0);
                        }
                        else if (payloadLen >= 4 && idx + 5 < end)
                        {
                            _charWidth = ReadCoord(input, idx + 2);
                            _charHeight = ReadCoord(input, idx + 4);
                        }
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSCR:
                        if (payloadLen >= 4 && idx + 5 < end)
                        {
                            int sx = ReadCoord(input, idx + 2);
                            int sy = ReadCoord(input, idx + 4);
                            if (sx != 0 || sy != 0)
                                _charShear = Math.Atan2(sx, sy) * 180.0 / Math.PI;
                        }
                        else if (payloadLen >= 2 && idx + 3 < end)
                        {
                            _charShear = ((sbyte)input[idx + 2] + input[idx + 3] / 256.0) * 45.0;
                        }
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSCOL:
                        _curColor = GocaConstants.GetGocaColorArgb(input[idx + 1]);
                        if (!_inArea) _fillColor = _curColor;
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSECOL:
                        if (payloadLen >= 2 && idx + 3 < end)
                        {
                            _curColor = GocaConstants.GetGocaColorArgb(input[idx + 3]);
                            if (!_inArea) _fillColor = _curColor;
                        }
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSLT:
                        _lineType = input[idx + 1];
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSLW:
                        _lineWidth = input[idx + 1];
                        if (_lineWidth == 0) _lineWidth = _defLineWidth;
                        if (Plane != null) Plane.LineWidth = _lineWidth;
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSMC:
                        _markerColor = GocaConstants.GetGocaColorArgb(input[idx + 1]);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSMS:
                        _markerSize = input[idx + 1];
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSMT:
                        _markerType = orderLen == 3 ? input[idx + 2] : input[idx + 1];
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSPS:
                        _patternSet = input[idx + 1];
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSPT:
                        _pattern = orderLen == 3 ? input[idx + 2] : input[idx + 1];
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSCD:
                        _charDir = orderLen == 3 ? input[idx + 2] : input[idx + 1];
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSCS:
                        {
                            int cs = orderLen == 3 ? input[idx + 2] : input[idx + 1];
                            _charSet = (cs == 0xF0) ? 0 : cs;
                            idx += orderLen;
                        }
                        break;

                    case GocaConstants.G_GSCC:
                        _charPrecision = orderLen == 3 ? input[idx + 2] : input[idx + 1];
                        if (_charPrecision == 0) _charPrecision = GocaConstants.CP_STRING;
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSMX:
                        _fgMix = input[idx + 1];
                        if (Plane != null) Plane.MixMode = _fgMix;
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GSBMX:
                        _bgMix = input[idx + 1];
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GBAR:
                        {
                            int flags = input[idx + 1];
                            bool drawBoundary = (flags & 0x40) != 0;
                            int fillRule = (flags & 0x20) != 0 ? GocaConstants.FILL_RULE_WINDING : GocaConstants.FILL_RULE_EVEN_ODD;
                            BeginArea(drawBoundary, fillRule);
                            idx += orderLen;
                        }
                        break;

                    case GocaConstants.G_GLINE:
                        if (payloadLen >= 4) ProcessLine(input, idx + 2, payloadLen, false);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GCLINE:
                        if (payloadLen >= 4) ProcessLine(input, idx + 2, payloadLen, true);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GRLINE:
                        if (payloadLen >= 4) ProcessRelativeLine(input, idx + 2, payloadLen, false);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GCRLIN:
                        if (payloadLen >= 2) ProcessRelativeLine(input, idx + 2, payloadLen, true);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GFARC:
                        if (payloadLen >= 4) ProcessArc(input, idx + 2, payloadLen, false, true);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GCFARC:
                        ProcessArc(input, idx + 2, payloadLen, true, true);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GARC:
                        if (payloadLen >= 4) ProcessArc(input, idx + 2, payloadLen, false, false);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GCARC:
                        ProcessArc(input, idx + 2, payloadLen, true, false);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GFLT:
                        if (payloadLen >= 4) ProcessFillet(input, idx + 2, payloadLen, false);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GCFLT:
                        if (payloadLen >= 4) ProcessFillet(input, idx + 2, payloadLen, true);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GMRK:
                        if (payloadLen >= 4) ProcessMarker(input, idx + 2, payloadLen, false);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GCMRK:
                        if (payloadLen >= 4) ProcessMarker(input, idx + 2, payloadLen, true);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GCHST:
                        if (payloadLen >= 4) ProcessText(input, idx + 2, payloadLen, false);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GCCHST:
                        ProcessText(input, idx + 2, payloadLen, true);
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GBIMGC:
                        if (_inImage) EndImage();
                        {
                            int w = 0, h = 0, bpp = GocaConstants.BPP_1, comp = GocaConstants.IMG_UNCOMPRESSED, mult = 1;
                            if (payloadLen >= 6 && idx + 2 + payloadLen <= end)
                            {
                                mult = Math.Max(1, ReadCoord(input, idx + 2));
                                w = ReadCoord(input, idx + 4);
                                h = ReadCoord(input, idx + 6);
                                if (payloadLen >= 7) bpp = NormalizeBpp(input[idx + 8]);
                                if (payloadLen >= 8) comp = input[idx + 9];
                            }
                            else if (payloadLen >= 4 && idx + 2 + payloadLen <= end)
                            {
                                w = ReadCoord(input, idx + 2);
                                h = ReadCoord(input, idx + 4);
                                if (payloadLen >= 5) bpp = NormalizeBpp(input[idx + 6]);
                                if (payloadLen >= 6) comp = input[idx + 7];
                            }
                            BeginImage(_curX, _curY, w, h, bpp, comp, mult);
                        }
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GBIMG:
                        if (_inImage) EndImage();
                        if (payloadLen >= 8 && idx + 2 + payloadLen <= end)
                        {
                            int x = ReadCoord(input, idx + 2);
                            int y = ReadCoord(input, idx + 4);
                            int w, h, bpp = GocaConstants.BPP_1, comp = GocaConstants.IMG_UNCOMPRESSED, mult = 1;
                            if (payloadLen >= 10)
                            {
                                mult = Math.Max(1, ReadCoord(input, idx + 6));
                                w = ReadCoord(input, idx + 8);
                                h = ReadCoord(input, idx + 10);
                                if (payloadLen >= 11) bpp = NormalizeBpp(input[idx + 12]);
                                if (payloadLen >= 12) comp = input[idx + 13];
                            }
                            else
                            {
                                w = ReadCoord(input, idx + 6);
                                h = ReadCoord(input, idx + 8);
                                if (payloadLen >= 9) bpp = NormalizeBpp(input[idx + 10]);
                                if (payloadLen >= 10) comp = input[idx + 11];
                            }
                            BeginImage(x, y, w, h, bpp, comp, mult);
                        }
                        idx += orderLen;
                        break;

                    case GocaConstants.G_GIMD:
                        if (_inImage)
                        {
                            for (int k = 0; k < payloadLen && idx + 2 + k < end; k++)
                                _imgBuf.Add(input[idx + 2 + k]);
                        }
                        idx += orderLen;
                        break;

                    default:
                        idx += orderLen;
                        break;
                }
            }
        }

        public void ProcessProcedureOrders(byte[] data, int offset, int length)
        {
            if (data == null || length <= 0 || offset < 0 || offset + length > data.Length)
                return;

            lock (_sync)
            {
                int idx = offset;
                int end = offset + length;
                while (idx < end)
                {
                    int order = data[idx];
                    switch (order)
                    {
                        case GocaConstants.P_NOP1:
                            idx += (idx + 1 < end && data[idx + 1] == 0) ? 2 : 1;
                            break;

                        case GocaConstants.P_ATTCUR:
                            IsGraphicsCursorActive = true;
                            SetGraphicCursorPosition(_curX, _curY);
                            Plane?.AttachGraphicCursor(_curX, _curY);
                            if (Plane != null) Plane.HodCursorShape = GocaConstants.GCURSOR_SHAPE_CROSSHAIR;
                            idx += 2;
                            break;

                        case GocaConstants.P_DETCUR:
                            IsGraphicsCursorActive = false;
                            Plane?.DetachGraphicCursor();
                            if (Plane != null) Plane.HodCursorShape = GocaConstants.GCURSOR_SHAPE_BOX;
                            idx += 2;
                            break;

                        case GocaConstants.P_STOPDR:
                            idx += 2;
                            break;

                        case GocaConstants.P_ERASE:
                            Plane?.Clear();
                            ResetAttributesUnsafe();
                            _curX = 0; _curY = 0;
                            _segmentStore.Clear();
                            idx += 2;
                            break;

                        case GocaConstants.P_BEGPROC:
                            idx += 12;
                            break;

                        case GocaConstants.P_SCUDEF:
                            if (idx + 1 < end)
                            {
                                int pLen = data[idx + 1];
                                ProcessCurrentDefaults(data, idx, pLen);
                                idx += pLen + 2;
                            }
                            else idx++;
                            break;

                        case GocaConstants.P_SETCUR:
                            if (idx + 1 < end)
                            {
                                int len = data[idx + 1];
                                if (len >= 4 && idx + 6 <= end)
                                {
                                    int gx = ReadCoord(data, idx + 2);
                                    int gy = ReadCoord(data, idx + 4);
                                    SetGraphicCursorPosition(gx, gy);
                                    _curX = gx; _curY = gy;
                                }
                                idx += 2 + len;
                            }
                            else idx++;
                            break;

                        default:
                            if (idx + 1 < end) idx += 2 + data[idx + 1];
                            else idx++;
                            break;
                    }
                }
            }
        }

        private void ProcessCurrentDefaults(byte[] data, int offset, int pLen)
        {
            if (pLen < 4 || offset + pLen + 2 > data.Length) return;
            int type = data[offset + 2];
            int mask = data[offset + 3];
            bool resetSys = (data[offset + 5] & 0x80) == 0;
            int n = 6;

            if (type == 0)
            {
                if ((mask & 0x80) != 0 && n + 1 < pLen + 2)
                {
                    _defColorIndex = resetSys ? 0 : data[offset + n + 1];
                    n += 2;
                }
                if ((mask & 0x20) != 0 && n < pLen + 2)
                    _defFmix = resetSys ? GocaConstants.MIX_DEFAULT : data[offset + n++];
            }
            else if (type == 1)
            {
                if ((mask & 0x80) != 0 && n < pLen + 2)
                    _defLineType = resetSys ? GocaConstants.LT_SOLID : data[offset + n++];
                if ((mask & 0x40) != 0 && n < pLen + 2)
                    _defLineWidth = resetSys ? GocaConstants.LW_NORMAL : data[offset + n++];
            }
            else if (type == 4)
            {
                if ((mask & 0x80) != 0 && n < pLen + 2)
                    _defPattern = resetSys ? GocaConstants.PT_SOLID : data[offset + n++];
                if ((mask & 0x40) != 0 && n < pLen + 2)
                    _defPatternSet = resetSys ? 0 : data[offset + n++];
            }
        }

        private void BeginArea(bool drawBoundary, int fillRule)
        {
            _inArea = true;
            _areaDrawBoundary = drawBoundary;
            _areaFillRule = fillRule;
            _fillColor = _curColor;
            _areaPtsX.Clear(); _areaPtsY.Clear(); _areaPolys.Clear();
            _currentPolyPts = 0;
        }

        private void EndArea()
        {
            if (!_inArea) return;
            if (_currentPolyPts > 0)
            {
                _areaPolys.Add(_currentPolyPts);
                _currentPolyPts = 0;
            }
            if (_areaPtsX.Count >= 3 && _areaPolys.Count > 0 && Plane != null)
            {
                int n = _areaPtsX.Count;
                var px = new int[n];
                var py = new int[n];
                for (int i = 0; i < n; i++)
                {
                    px[i] = Plane.MapX(_areaPtsX[i]);
                    py[i] = Plane.MapY(_areaPtsY[i]);
                }
                Plane.FillArea(px, py, n, _areaPolys.ToArray(), _areaPolys.Count,
                    _fillColor, _patternSet, _pattern, _areaDrawBoundary, _curColor,
                    _lineType, _lineWidth, _bgMix, _bgColor, _areaFillRule);
            }
            _inArea = false;
            _areaPtsX.Clear(); _areaPtsY.Clear(); _areaPolys.Clear();
        }

        private void AddAreaLineStart(int sx, int sy)
        {
            if (!_inArea) return;
            int sz = _areaPtsX.Count;
            if (sz > 0 && _currentPolyPts > 0 && (_areaPtsX[sz - 1] != sx || _areaPtsY[sz - 1] != sy))
            {
                _areaPolys.Add(_currentPolyPts);
                _currentPolyPts = 0;
            }
            if (_currentPolyPts == 0)
            {
                _areaPtsX.Add(sx);
                _areaPtsY.Add(sy);
                _currentPolyPts++;
            }
        }

        private void AddAreaPoint(int x, int y)
        {
            if (!_inArea) return;
            int sz = _areaPtsX.Count;
            if (sz > 0 && _currentPolyPts > 0 && _areaPtsX[sz - 1] == x && _areaPtsY[sz - 1] == y)
                return;
            _areaPtsX.Add(x);
            _areaPtsY.Add(y);
            _currentPolyPts++;
        }

        private void BeginImage(int x, int y, int w, int h, int bpp, int comp, int mult)
        {
            _inImage = true;
            _imgX = x; _imgY = y; _imgW = w; _imgH = h;
            _imgBitDepth = bpp; _imgCompression = comp; _imgMult = Math.Max(1, mult);
            _imgBuf.Clear();
        }

        private void EndImage()
        {
            if (_inImage && _imgW > 0 && _imgH > 0 && _imgBuf.Count > 0 && Plane != null)
            {
                Plane.DrawImage(Plane.MapX(_imgX), Plane.MapY(_imgY), _imgW, _imgH,
                    _imgBuf.ToArray(), _curColor, _imgBitDepth, _imgCompression, _imgMult);
            }
            _inImage = false;
            _imgBuf.Clear();
        }

        private void ProcessLine(byte[] data, int off, int len, bool fromCurPos)
        {
            int pos = off, end = off + len;
            int sx = _curX, sy = _curY;
            if (!fromCurPos && pos + 4 <= end)
            {
                sx = ReadCoord(data, pos);
                sy = ReadCoord(data, pos + 2);
                pos += 4;
            }
            if (_inArea) AddAreaLineStart(sx, sy);
            while (pos + 4 <= end)
            {
                int nx = ReadCoord(data, pos);
                int ny = ReadCoord(data, pos + 2);
                pos += 4;
                if (_inArea) AddAreaPoint(nx, ny);
                else Plane?.DrawLine(Plane.MapXDouble(sx), Plane.MapYDouble(sy), Plane.MapXDouble(nx), Plane.MapYDouble(ny), _curColor, _lineType, _lineWidth);
                sx = nx; sy = ny;
            }
            _curX = sx; _curY = sy;
        }

        private void ProcessRelativeLine(byte[] data, int off, int len, bool fromCurPos)
        {
            int pos = off, end = off + len;
            int sx = _curX, sy = _curY;
            if (!fromCurPos && pos + 4 <= end)
            {
                sx = ReadCoord(data, pos);
                sy = ReadCoord(data, pos + 2);
                pos += 4;
            }
            if (_inArea) AddAreaLineStart(sx, sy);
            while (pos + 2 <= end)
            {
                int nx = sx + (sbyte)data[pos];
                int ny = sy + (sbyte)data[pos + 1];
                pos += 2;
                if (_inArea) AddAreaPoint(nx, ny);
                else Plane?.DrawLine(Plane.MapXDouble(sx), Plane.MapYDouble(sy), Plane.MapXDouble(nx), Plane.MapYDouble(ny), _curColor, _lineType, _lineWidth);
                sx = nx; sy = ny;
            }
            _curX = sx; _curY = sy;
        }

        private void ProcessArc(byte[] data, int off, int len, bool fromCurPos, bool isFull)
        {
            if (Plane == null) return;
            int pos = off, end = off + len;

            if (isFull)
            {
                int cx = _curX, cy = _curY;
                if (!fromCurPos && pos + 4 <= end)
                {
                    cx = ReadCoord(data, pos);
                    cy = ReadCoord(data, pos + 2);
                    pos += 4;
                }
                double mult = 1.0;
                if (pos + 2 <= end)
                {
                    mult = (sbyte)data[pos] + data[pos + 1] / 256.0;
                    if (mult <= 0.0) mult = 1.0;
                }

                var arcX = new int[256];
                var arcY = new int[256];
                int nPts = HodEllipseAndFillet.GetHodEllipse(_arcP * mult, _arcQ * mult, _arcR * mult, _arcS * mult, arcX, arcY, cx, cy);
                if (_inArea)
                {
                    for (int i = 0; i < nPts; i++)
                    {
                        if (i == 0 && _currentPolyPts == 0) AddAreaLineStart(arcX[i], arcY[i]);
                        else AddAreaPoint(arcX[i], arcY[i]);
                    }
                }
                else
                {
                    for (int i = 0; i < nPts - 1; i++)
                        Plane.DrawLine(Plane.MapXDouble(arcX[i]), Plane.MapYDouble(arcY[i]), Plane.MapXDouble(arcX[i + 1]), Plane.MapYDouble(arcY[i + 1]), _curColor, _lineType, _lineWidth);
                }
                _curX = cx; _curY = cy;
                return;
            }

            // 3-point partial arc
            int x0 = _curX, y0 = _curY;
            int x1 = 0, y1 = 0, x2 = 0, y2 = 0;
            bool has3Pt = false;
            if (!fromCurPos && len >= 12 && pos + 12 <= end)
            {
                x0 = ReadCoord(data, pos); y0 = ReadCoord(data, pos + 2);
                x1 = ReadCoord(data, pos + 4); y1 = ReadCoord(data, pos + 6);
                x2 = ReadCoord(data, pos + 8); y2 = ReadCoord(data, pos + 10);
                has3Pt = true;
            }
            else if (len >= 8 && pos + 8 <= end)
            {
                x1 = ReadCoord(data, pos); y1 = ReadCoord(data, pos + 2);
                x2 = ReadCoord(data, pos + 4); y2 = ReadCoord(data, pos + 6);
                has3Pt = true;
            }

            if (has3Pt)
            {
                double d = 2.0 * ((double)x0 * (y1 - y2) + (double)x1 * (y2 - y0) + (double)x2 * (y0 - y1));
                if (Math.Abs(d) < 1e-6)
                {
                    if (_inArea)
                    {
                        if (_currentPolyPts == 0) AddAreaLineStart(x0, y0);
                        AddAreaPoint(x1, y1); AddAreaPoint(x2, y2);
                    }
                    else
                    {
                        Plane.DrawLine(Plane.MapXDouble(x0), Plane.MapYDouble(y0), Plane.MapXDouble(x1), Plane.MapYDouble(y1), _curColor, _lineType, _lineWidth);
                        Plane.DrawLine(Plane.MapXDouble(x1), Plane.MapYDouble(y1), Plane.MapXDouble(x2), Plane.MapYDouble(y2), _curColor, _lineType, _lineWidth);
                    }
                    _curX = x2; _curY = y2;
                    return;
                }

                double x0sq = (double)x0 * x0 + (double)y0 * y0;
                double x1sq = (double)x1 * x1 + (double)y1 * y1;
                double x2sq = (double)x2 * x2 + (double)y2 * y2;
                double ccx = (x0sq * (y1 - y2) + x1sq * (y2 - y0) + x2sq * (y0 - y1)) / d;
                double ccy = (x0sq * (x2 - x1) + x1sq * (x0 - x2) + x2sq * (x1 - x0)) / d;
                double rad = Math.Sqrt((x0 - ccx) * (x0 - ccx) + (y0 - ccy) * (y0 - ccy));

                double t0 = Math.Atan2(y0 - ccy, x0 - ccx); if (t0 < 0) t0 += 2 * Math.PI;
                double t1 = Math.Atan2(y1 - ccy, x1 - ccx); if (t1 < 0) t1 += 2 * Math.PI;
                double t2 = Math.Atan2(y2 - ccy, x2 - ccx); if (t2 < 0) t2 += 2 * Math.PI;
                double d01 = t1 - t0; while (d01 < 0) d01 += 2 * Math.PI;
                double d02 = t2 - t0; while (d02 < 0) d02 += 2 * Math.PI;
                double sweep = d01 < d02 ? d02 : (d02 - 2 * Math.PI);

                int steps = Math.Max(8, (int)Math.Round(Math.Abs(sweep * 180.0 / Math.PI) / 5.0));
                int prevX = x0, prevY = y0;
                if (_inArea && _currentPolyPts == 0) AddAreaLineStart(x0, y0);
                for (int s = 1; s <= steps; s++)
                {
                    double a = t0 + sweep * s / steps;
                    int px = s == steps ? x2 : (int)Math.Round(ccx + rad * Math.Cos(a));
                    int py = s == steps ? y2 : (int)Math.Round(ccy + rad * Math.Sin(a));
                    if (_inArea) AddAreaPoint(px, py);
                    else Plane.DrawLine(Plane.MapXDouble(prevX), Plane.MapYDouble(prevY), Plane.MapXDouble(px), Plane.MapYDouble(py), _curColor, _lineType, _lineWidth);
                    prevX = px; prevY = py;
                }
                _curX = x2; _curY = y2;
            }
        }

        private void ProcessFillet(byte[] data, int off, int len, bool fromCurPos)
        {
            if (Plane == null) return;
            int pos = off, end = off + len;
            var gx = new List<int>();
            var gy = new List<int>();
            if (fromCurPos) { gx.Add(_curX); gy.Add(_curY); }
            while (pos + 4 <= end)
            {
                gx.Add(ReadCoord(data, pos));
                gy.Add(ReadCoord(data, pos + 2));
                pos += 4;
            }
            int n = gx.Count;
            if (n < 2) return;

            var fillet = new HodEllipseAndFillet();
            int cap = Math.Max(64, n * 32);
            var outX = new int[cap];
            var outY = new int[cap];
            int nPts = fillet.GetFilletPoints(gx.ToArray(), gy.ToArray(), n, outX, outY);
            if (nPts > 0)
            {
                if (_inArea)
                {
                    for (int i = 0; i < nPts; i++)
                    {
                        if (i == 0 && _currentPolyPts == 0) AddAreaLineStart(outX[0], outY[0]);
                        else AddAreaPoint(outX[i], outY[i]);
                    }
                }
                else
                {
                    for (int i = 0; i < nPts - 1; i++)
                        Plane.DrawLine(Plane.MapXDouble(outX[i]), Plane.MapYDouble(outY[i]), Plane.MapXDouble(outX[i + 1]), Plane.MapYDouble(outY[i + 1]), _curColor, _lineType, _lineWidth);
                }
            }
            _curX = gx[n - 1];
            _curY = gy[n - 1];
        }

        private void ProcessMarker(byte[] data, int off, int len, bool fromCurPos)
        {
            if (Plane == null) return;
            int pos = off, end = off + len;
            if (fromCurPos)
                Plane.DrawMarker(Plane.MapXDouble(_curX), Plane.MapYDouble(_curY), _markerType, _markerSize, _markerColor);
            while (pos + 4 <= end)
            {
                int x = ReadCoord(data, pos);
                int y = ReadCoord(data, pos + 2);
                Plane.DrawMarker(Plane.MapXDouble(x), Plane.MapYDouble(y), _markerType, _markerSize, _markerColor);
                _curX = x; _curY = y;
                pos += 4;
            }
        }

        private void ProcessText(byte[] data, int off, int len, bool fromCurPos)
        {
            if (Plane == null) return;
            int pos = off, end = off + len;
            int sx = _curX, sy = _curY;
            if (!fromCurPos && pos + 4 <= end)
            {
                sx = ReadCoord(data, pos);
                sy = ReadCoord(data, pos + 2);
                pos += 4;
            }
            int textLen = end - pos;
            if (textLen <= 0) return;

            double cw = _charWidth > 0 ? (_charWidth * Plane.CanvasWidth / (Plane.ScreenCols * 9.0)) : 9.0;
            double ch = _charHeight > 0 ? (_charHeight * Plane.CanvasHeight / (Plane.ScreenRows * 16.0)) : 16.0;

            if (_charSet != 0 && _charSet != 0xF8 && _charPrecision != GocaConstants.CP_STROKE && ProgramSymbols != null)
            {
                int curGx = sx;
                for (int i = 0; i < textLen; i++)
                {
                    int code = data[pos + i];
                    var slot = ProgramSymbols.GetSymbol(_charSet, code);
                    if (slot != null && slot.IsLoaded)
                    {
                        int icw = Math.Max(1, (int)Math.Round(cw));
                        int ich = Math.Max(1, (int)Math.Round(ch));
                        uint[] scaled = slot.GetScaledArgbPixels(icw, ich, _curColor, 0u);
                        int ipx = (int)Math.Round(Plane.MapXDouble(curGx));
                        int ipy = (int)Math.Round(Plane.MapYDouble(sy) - ch);
                        for (int dy = 0; dy < ich; dy++)
                        {
                            for (int dx = 0; dx < icw; dx++)
                            {
                                uint p = scaled[dy * icw + dx];
                                if ((p >> 24) != 0)
                                    Plane.SetPixel(ipx + dx, ipy + dy, p);
                            }
                        }
                    }
                    curGx += (int)Math.Round(_charWidth > 0 ? _charWidth : 9.0);
                }
                _curX = curGx;
                _curY = sy;
                return;
            }

            var chars = new char[textLen];
            for (int i = 0; i < textLen; i++)
                chars[i] = EbcdicConverter.EbcdicByteToUnicode(data[pos + i]);

            Plane.DrawVectorText(Plane.MapXDouble(sx), Plane.MapYDouble(sy), new string(chars),
                _curColor, cw, ch, _charDir, _charAngle, _charShear);

            switch (_charDir)
            {
                case GocaConstants.CD_TB: _curX = sx; _curY = sy - (int)Math.Round(textLen * (_charHeight > 0 ? _charHeight : 16.0)); break;
                case GocaConstants.CD_RL: _curX = sx - (int)Math.Round(textLen * (_charWidth > 0 ? _charWidth : 9.0)); _curY = sy; break;
                case GocaConstants.CD_BT: _curX = sx; _curY = sy + (int)Math.Round(textLen * (_charHeight > 0 ? _charHeight : 16.0)); break;
                default: _curX = sx + (int)Math.Round(textLen * (_charWidth > 0 ? _charWidth : 9.0)); _curY = sy; break;
            }
        }

        private static int ReadCoord(byte[] data, int off) =>
            (short)((data[off] << 8) | data[off + 1]);

        private static int NormalizeBpp(byte fmt)
        {
            if (fmt == 2) return GocaConstants.BPP_2;
            if (fmt == 4) return GocaConstants.BPP_4;
            if (fmt == 8) return GocaConstants.BPP_8;
            return GocaConstants.BPP_1;
        }
    }

    /// <summary>
    /// Builds the 56-byte IBM 3179G Graphic Input Structured Field (ported from HODInput / GraphicInputBuilder).
    /// </summary>
    public static class GraphicInputBuilder
    {
        private static readonly byte[] Mask =
        {
            0x00, 0x34, 0x0F, 0x0F, 0x00, 0xC0, 0x00, 0x40,
            0x08, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x23, 0x00, 0x23, 0x00, 0x00, 0x00, 0x1F, 0x01,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x04,
            0x00, 0x04, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x80, 0x00
        };

        public static byte[] BuildGraphicInput(int gocaX, int gocaY, byte buttonOrAidCode, bool isMouseAction, bool isShift = false, bool isCtrl = false)
        {
            var sf = new byte[Mask.Length];
            Array.Copy(Mask, 0, sf, 0, Mask.Length);

            sf[24] = (byte)((gocaX >> 8) & 0xFF);
            sf[25] = (byte)(gocaX & 0xFF);
            sf[26] = (byte)((gocaY >> 8) & 0xFF);
            sf[27] = (byte)(gocaY & 0xFF);

            if (isMouseAction)
            {
                sf[28] = 0x00; sf[29] = 0x00; sf[30] = 0x00; sf[31] = 0x04;
                sf[32] = 0x00; sf[33] = 0x04;
                sf[34] = isShift ? (byte)0x80 : (isCtrl ? (byte)0x40 : (byte)0x00);
                sf[35] = buttonOrAidCode == 2 ? (byte)0x02 : (byte)0x01;
            }
            else
            {
                sf[28] = 0x00; sf[29] = 0x00; sf[30] = 0x00; sf[31] = 0x07;
                sf[32] = 0x00; sf[33] = 0x07;
                sf[34] = 0xFF;
                sf[35] = buttonOrAidCode;
            }

            return sf;
        }
    }
}
