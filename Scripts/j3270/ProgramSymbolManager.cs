// Ported from j3270 / lib3270j (haus.nightmare.lib3270j.graphics.ProgramSymbolSet & ProgramSymbolManager)
// Original work released into the public domain under the Unlicense (see LICENSE).

using System;

namespace j3270
{
    /// <summary>
    /// Represents a set of up to 191 custom bitmapped symbols (LCID 0x40 - 0xFE),
    /// supporting both Single-Plane (monochrome) and Triple-Plane (7-color RGB composite) GDDM symbols.
    /// </summary>
    public sealed class ProgramSymbolSet
    {
        public const int NumSlots = 191; // Code points 0x40..0xFE

        public int Lcid { get; set; }
        public bool IsTriplePlane { get; }

        private readonly SymbolSlot[] _slots = new SymbolSlot[NumSlots];

        public ProgramSymbolSet(bool isTriplePlane)
        {
            IsTriplePlane = isTriplePlane;
        }

        public void Clear()
        {
            Array.Clear(_slots, 0, _slots.Length);
        }

        public void ClearSlot(int index)
        {
            if (index >= 0 && index < NumSlots)
                _slots[index] = null;
        }

        public void SetSlot(int index, SymbolSlot slot)
        {
            if (index >= 0 && index < NumSlots)
                _slots[index] = slot;
        }

        public SymbolSlot GetSlot(int index)
        {
            return (index >= 0 && index < NumSlots) ? _slots[index] : null;
        }

        public sealed class SymbolSlot
        {
            public int Width { get; }
            public int Height { get; }
            public byte[] PixelData { get; }
            public bool IsTriplePlane { get; }
            public bool AllPlanesLoaded { get; }

            // Standard IBM 3179G / HoD GOCA 17-entry ARGB palette
            public static readonly uint[] GocaColors =
            {
                0xFF00FF00u, // 0: Default (Green)
                0xFF7890F0u, // 1: Blue
                0xFFFF0000u, // 2: Red
                0xFFFF00FFu, // 3: Pink / Magenta
                0xFF00FF00u, // 4: Green
                0xFF00FFFFu, // 5: Turquoise / Cyan
                0xFFFFFF00u, // 6: Yellow
                0xFFFFFFFFu, // 7: Neutral White
                0xFF000000u, // 8: Black
                0xFF000080u, // 9: Deep Blue
                0xFFFFA200u, // 10: Orange
                0xFF800080u, // 11: Purple
                0xFF008000u, // 12: Pale Green
                0xFF008080u, // 13: Pale Cyan
                0xFFA0A000u, // 14: Mustard
                0xFFC0C0C0u, // 15: Grey
                0xFF492400u  // 16: Brown
            };

            private uint[] _cachedScaled;
            private int _cachedW;
            private int _cachedH;
            private uint _cachedFg = 0xDEADBEEFu;
            private uint _cachedBg = 0xDEADBEEFu;

            public SymbolSlot(int width, int height, byte[] pixelData, bool isTriplePlane, bool allPlanesLoaded = false)
            {
                Width = width > 0 ? width : 9;
                Height = height > 0 ? height : 16;
                PixelData = pixelData;
                IsTriplePlane = isTriplePlane;
                AllPlanesLoaded = allPlanesLoaded;
            }

            public bool IsLoaded => PixelData != null && PixelData.Length > 0;

            /// <summary>
            /// Returns ARGB pixels scaled cleanly to targetW x targetH (e.g. 18x32 for 9x16 symbols).
            /// </summary>
            public uint[] GetScaledArgbPixels(int targetW, int targetH, uint fgArgb, uint bgArgb)
            {
                lock (this)
                {
                    if (_cachedScaled != null &&
                        _cachedW == targetW && _cachedH == targetH &&
                        _cachedFg == fgArgb && _cachedBg == bgArgb)
                    {
                        return _cachedScaled;
                    }

                    uint[] src = BuildNativeArgb(fgArgb, bgArgb);
                    if (targetW <= 0 || targetH <= 0 || (targetW == Width && targetH == Height))
                    {
                        _cachedScaled = src;
                    }
                    else
                    {
                        var dst = new uint[targetW * targetH];
                        for (int dy = 0; dy < targetH; dy++)
                        {
                            int sy = dy * Height / targetH;
                            int srcRow = sy * Width;
                            int dstRow = dy * targetW;
                            for (int dx = 0; dx < targetW; dx++)
                            {
                                int sx = dx * Width / targetW;
                                dst[dstRow + dx] = src[srcRow + sx];
                            }
                        }
                        _cachedScaled = dst;
                    }

                    _cachedW = targetW;
                    _cachedH = targetH;
                    _cachedFg = fgArgb;
                    _cachedBg = bgArgb;
                    return _cachedScaled;
                }
            }

            private uint[] BuildNativeArgb(uint fgArgb, uint bgArgb)
            {
                var rgb = new uint[Width * Height];
                for (int y = 0; y < Height; y++)
                {
                    for (int x = 0; x < Width; x++)
                    {
                        int idx = y * Width + x;
                        int val = (PixelData != null && idx < PixelData.Length) ? PixelData[idx] : 0;
                        if (val == 0)
                        {
                            rgb[idx] = bgArgb;
                        }
                        else if (!IsTriplePlane)
                        {
                            rgb[idx] = fgArgb;
                        }
                        else
                        {
                            switch (val & 0x07)
                            {
                                case 1: rgb[idx] = GocaColors[2]; break; // Red
                                case 2: rgb[idx] = GocaColors[4]; break; // Green
                                case 3: rgb[idx] = GocaColors[6]; break; // Yellow
                                case 4: rgb[idx] = GocaColors[1]; break; // Blue
                                case 5: rgb[idx] = GocaColors[3]; break; // Pink
                                case 6: rgb[idx] = GocaColors[5]; break; // Turquoise
                                case 7: rgb[idx] = GocaColors[7]; break; // White
                                default: rgb[idx] = bgArgb; break;
                            }
                        }
                    }
                }
                return rgb;
            }
        }
    }

    /// <summary>
    /// Manages IBM 3279 / 3179G Programmed Symbols (PS) character sets loaded by GDDM via
    /// Structured Field 0x06 or 0x0F:0x06 (Load Programmed Symbols, Format 1 & Format 3).
    /// </summary>
    public sealed class ProgramSymbolManager
    {
        public const int NumberSymbolSets = 10;
        public const int NumberSinglePlaneSets = 2; // RWS 2..3 (0x40..0x41)
        public const int NumberTriplePlaneSets = 4; // RWS 4..7 (0x42..0x45)

        private readonly object _sync = new object();
        private readonly ProgramSymbolSet[] _sets = new ProgramSymbolSet[NumberSymbolSets];
        private readonly ProgramSymbolSet[] _lcidMap = new ProgramSymbolSet[256];
        private int _defaultCellWidth = 9;
        private int _defaultCellHeight = 16;

        public ProgramSymbolManager(int defaultWidth = 9, int defaultHeight = 16)
        {
            _defaultCellWidth = defaultWidth > 0 ? defaultWidth : 9;
            _defaultCellHeight = defaultHeight > 0 ? defaultHeight : 16;
            for (int i = 0; i < NumberSymbolSets; i++)
            {
                bool isTriple = i >= NumberSinglePlaneSets && i < (NumberSinglePlaneSets + NumberTriplePlaneSets);
                _sets[i] = new ProgramSymbolSet(isTriple);
            }
        }

        public void ClearAll()
        {
            lock (_sync)
            {
                Array.Clear(_lcidMap, 0, _lcidMap.Length);
                for (int i = 0; i < NumberSymbolSets; i++)
                {
                    _sets[i].Clear();
                    _sets[i].Lcid = 0;
                }
            }
        }

        public ProgramSymbolSet GetSymbolSet(int lcid)
        {
            if (lcid <= 0 || lcid >= 256)
                return null;
            lock (_sync)
            {
                var set = _lcidMap[lcid];
                if (set != null)
                    return set;
                for (int i = 0; i < NumberSymbolSets; i++)
                {
                    if (_sets[i].Lcid == lcid)
                        return _sets[i];
                }
                return null;
            }
        }

        public ProgramSymbolSet.SymbolSlot GetSymbol(int lcid, int codePoint)
        {
            var set = GetSymbolSet(lcid);
            if (set == null)
                return null;
            int index = codePoint >= 0x40 ? (codePoint - 0x40) : codePoint;
            return set.GetSlot(index);
        }

        public void LoadPs(byte[] data, int offset, int length)
        {
            if (data == null || length < 4 || offset < 0 || offset + length > data.Length)
                return;

            lock (_sync)
            {
                int flags = data[offset];
                int loadFormat = flags & 0x1F;
                bool clearAll = (flags & 0x40) != 0;
                bool hasExtHeader = (flags & 0x80) != 0;

                int lcid = data[offset + 1];
                int startCodePoint = data[offset + 2];
                int rws = data[offset + 3];

                int normRws = rws;
                if (normRws >= 0x40 && normRws <= 0x49)
                    normRws = normRws - 0x40 + 2;
                else if ((normRws < 2 || normRws > 11) && (lcid >= 0x40 && lcid <= 0x49))
                    normRws = lcid - 0x40 + 2;

                int setIndex;
                if (normRws >= 2 && normRws <= 11)
                    setIndex = normRws - 2;
                else if (lcid >= 0x40 && lcid < 256)
                    setIndex = (lcid - 0x40) % NumberSymbolSets;
                else
                    return;

                var set = _sets[setIndex];
                bool isTriplePlane = set.IsTriplePlane || (normRws >= 4 && normRws <= 7);

                if (clearAll)
                    set.Clear();

                int extHeaderLen = 0;
                int cellWidth = (loadFormat == 1) ? 9 : _defaultCellWidth;
                int cellHeight = (loadFormat == 1) ? 16 : _defaultCellHeight;
                int colorPlane = 0; // 0 = all planes, 1 = Red, 2 = Green, 4 = Blue

                if (hasExtHeader && length > 4)
                {
                    extHeaderLen = data[offset + 4];
                    if (extHeaderLen > 3 && length > 6)
                    {
                        int lw = data[offset + 6];
                        if (lw > 0 && loadFormat != 1) cellWidth = lw;
                    }
                    if (extHeaderLen > 4 && length > 7)
                    {
                        int lh = data[offset + 7];
                        if (lh > 0 && loadFormat != 1) cellHeight = lh;
                    }
                    if (extHeaderLen >= 6 && length > 9)
                    {
                        colorPlane = data[offset + 9];
                    }
                }

                set.Lcid = lcid;
                if (lcid > 0 && lcid < 256)
                    _lcidMap[lcid] = set;

                int pos = offset + 4 + (hasExtHeader ? extHeaderLen : 0);
                int end = offset + length;
                int codeIndex = startCodePoint >= 0x40 ? (startCodePoint - 0x40) : startCodePoint;

                int bytesPerSymbol = (loadFormat == 1) ? 18 : ((cellWidth * cellHeight + 7) / 8);
                if (bytesPerSymbol <= 0) bytesPerSymbol = 18;

                while (pos + bytesPerSymbol <= end && codeIndex < ProgramSymbolSet.NumSlots)
                {
                    var pixelData = new byte[cellWidth * cellHeight];
                    var existing = set.GetSlot(codeIndex);

                    if (isTriplePlane && colorPlane != 0 && existing != null && !existing.AllPlanesLoaded &&
                        existing.Width == cellWidth && existing.Height == cellHeight)
                    {
                        Array.Copy(existing.PixelData, 0, pixelData, 0, Math.Min(existing.PixelData.Length, pixelData.Length));
                    }

                    if (loadFormat == 1)
                        UnpackFormat1(data, pos, pixelData, cellWidth, cellHeight, isTriplePlane, colorPlane);
                    else
                        UnpackFormat3(data, pos, pixelData, cellWidth, cellHeight, isTriplePlane, colorPlane);

                    set.SetSlot(codeIndex, new ProgramSymbolSet.SymbolSlot(cellWidth, cellHeight, pixelData, isTriplePlane, colorPlane == 0));
                    codeIndex++;
                    pos += bytesPerSymbol;
                }
            }
        }

        private static void UnpackFormat1(byte[] src, int srcOff, byte[] dst, int width, int height, bool isTriplePlane, int colorPlane)
        {
            for (int row = 0; row < 16 && row < height; row++)
            {
                int b0 = (row < 8) ? src[srcOff] : src[srcOff + 1];
                int bitShift0 = 7 - (row % 8);
                bool bit0 = ((b0 >> bitShift0) & 1) != 0;

                int dstIdx0 = row * width;
                if (dstIdx0 < dst.Length)
                    WritePlaneBit(dst, dstIdx0, bit0, isTriplePlane, colorPlane);

                if (srcOff + 2 + row < src.Length)
                {
                    int rowByte = src[srcOff + 2 + row];
                    for (int col = 1; col < 9 && col < width; col++)
                    {
                        int dstIdx = row * width + col;
                        if (dstIdx < dst.Length)
                        {
                            bool bit = ((rowByte >> (8 - col)) & 1) != 0;
                            WritePlaneBit(dst, dstIdx, bit, isTriplePlane, colorPlane);
                        }
                    }
                }
            }
        }

        private static void UnpackFormat3(byte[] src, int srcOff, byte[] dst, int width, int height, bool isTriplePlane, int colorPlane)
        {
            int totalPixels = width * height;
            for (int i = 0; i < totalPixels; i++)
            {
                int byteIndex = srcOff + (i / 8);
                if (byteIndex >= src.Length) break;
                int bitIndex = 7 - (i % 8);
                bool bit = ((src[byteIndex] >> bitIndex) & 1) != 0;
                WritePlaneBit(dst, i, bit, isTriplePlane, colorPlane);
            }
        }

        private static void WritePlaneBit(byte[] dst, int idx, bool bit, bool isTriplePlane, int colorPlane)
        {
            if (!isTriplePlane)
            {
                dst[idx] = bit ? (byte)1 : (byte)0;
            }
            else if (colorPlane == 0)
            {
                dst[idx] = bit ? (byte)7 : (byte)0;
            }
            else
            {
                if (bit)
                    dst[idx] |= (byte)colorPlane;
                else
                    dst[idx] &= (byte)~colorPlane;
            }
        }
    }
}
