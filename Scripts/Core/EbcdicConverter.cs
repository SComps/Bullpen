using System;
using System.Text;

namespace BullPen.Core
{
    /// <summary>
    /// IBM EBCDIC CP037 <-> ASCII converter and 80-column punch-card formatter.
    /// </summary>
    public static class EbcdicConverter
    {
        // Standard IBM CP037 (US/Canada) EBCDIC to ASCII mapping
        private static readonly byte[] EbcdicToAsciiTable = new byte[256]
        {
            0x00,0x01,0x02,0x03,0x9C,0x09,0x86,0x7F,0x97,0x8D,0x8E,0x0B,0x0C,0x0D,0x0E,0x0F,
            0x10,0x11,0x12,0x13,0x9D,0x85,0x08,0x87,0x18,0x19,0x92,0x8F,0x1C,0x1D,0x1E,0x1F,
            0x80,0x81,0x82,0x83,0x84,0x0A,0x17,0x1B,0x88,0x89,0x8A,0x8B,0x8C,0x05,0x06,0x07,
            0x90,0x91,0x16,0x93,0x94,0x95,0x96,0x04,0x98,0x99,0x9A,0x9B,0x14,0x15,0x9E,0x1A,
            0x20,0xA0,0xE2,0xE4,0xE0,0xE1,0xE3,0xE5,0xE7,0xF1,0xA2,0x2E,0x3C,0x28,0x2B,0x7C,
            0x26,0xE9,0xEA,0xEB,0xE8,0xED,0xEE,0xEF,0xEC,0xDF,0x21,0x24,0x2A,0x29,0x3B,0xAC,
            0x2D,0x2F,0xC2,0xC4,0xC0,0xC1,0xC3,0xC5,0xC7,0xD1,0xA6,0x2C,0x25,0x5F,0x3E,0x3F,
            0xF8,0xC9,0xCA,0xCB,0xC8,0xCD,0xCE,0xCF,0xCC,0x60,0x3A,0x23,0x40,0x27,0x3D,0x22,
            0xD8,0x61,0x62,0x63,0x64,0x65,0x66,0x67,0x68,0x69,0xAB,0xBB,0xF0,0xFD,0xFE,0xB1,
            0xB0,0x6A,0x6B,0x6C,0x6D,0x6E,0x6F,0x70,0x71,0x72,0xAA,0xBA,0xE6,0xB8,0xC6,0xA4,
            0xB5,0x7E,0x73,0x74,0x75,0x76,0x77,0x78,0x79,0x7A,0xA1,0xBF,0xD0,0xDD,0xDE,0xAE,
            0x5E,0xA3,0xA5,0xB7,0xA9,0xA7,0xB6,0xBC,0xBD,0xBE,0x5B,0x5D,0xAF,0xA8,0xB4,0xD7,
            0x7B,0x41,0x42,0x43,0x44,0x45,0x46,0x47,0x48,0x49,0xAD,0xF4,0xF6,0xF2,0xF3,0xF5,
            0x7D,0x4A,0x4B,0x4C,0x4D,0x4E,0x4F,0x50,0x51,0x52,0xB9,0xFB,0xFC,0xF9,0xFA,0xFF,
            0x5C,0xF7,0x53,0x54,0x55,0x56,0x57,0x58,0x59,0x5A,0xB2,0xD4,0xD6,0xD2,0xD3,0xD5,
            0x30,0x31,0x32,0x33,0x34,0x35,0x36,0x37,0x38,0x39,0xB3,0xDB,0xDC,0xD9,0xDA,0x9F
        };

        private static readonly byte[] AsciiToEbcdicTable = BuildReverseTable();
        private static readonly short[] Latin1ToEbcdicTable = BuildFullReverseTable();

        private static byte[] BuildReverseTable()
        {
            var table = new byte[256];
            for (int i = 0; i < 256; i++)
                table[i] = 0x40; // EBCDIC space fallback

            for (int e = 0; e < 256; e++)
            {
                var a = EbcdicToAsciiTable[e];
                if (a < 128)
                    table[a] = (byte)e;
            }
            return table;
        }

        private static short[] BuildFullReverseTable()
        {
            var table = new short[256];
            for (int i = 0; i < 256; i++)
                table[i] = -1;
            for (int e = 0; e < 256; e++)
                table[EbcdicToAsciiTable[e]] = (short)e;
            return table;
        }

        public static int UnicodeCharToEbcdic(char ch) =>
            ch < 256 ? Latin1ToEbcdicTable[ch] : -1;

        public static string EbcdicToAscii(byte[] ebcdicBytes)
        {
            if (ebcdicBytes == null || ebcdicBytes.Length == 0)
                return string.Empty;

            var sb = new StringBuilder(ebcdicBytes.Length);
            for (int i = 0; i < ebcdicBytes.Length; i++)
            {
                var a = EbcdicToAsciiTable[ebcdicBytes[i]];
                if (a >= 0x20 && a <= 0x7E)
                    sb.Append((char)a);
                else if (a == 0x0A || a == 0x0D || a == 0x09)
                    sb.Append((char)a);
                else
                    sb.Append(' ');
            }
            return sb.ToString();
        }

        /// <summary>
        /// Translates a single CP037 EBCDIC byte to its full Unicode/Latin-1 character
        /// (including IBM 3270 specials such as ¢, ¬, ¦, ±, °, accented characters).
        /// </summary>
        public static char EbcdicByteToUnicode(byte ebcdic)
        {
            if (ebcdic == 0x00 || ebcdic == 0xFF)
                return ' ';
            byte u = EbcdicToAsciiTable[ebcdic];
            if ((u >= 0x20 && u <= 0x7E) || u >= 0xA0)
                return u == 0xA0 ? ' ' : (char)u;
            return ' ';
        }

        /// <summary>
        /// Translates a 3270 Graphic Escape (ORDER_GE / CS_APL_GE, GA23-0059 / CP310) EBCDIC code
        /// to its Unicode box-drawing, mathematical, or APL character (ported from lib3270j EbcdicTranslator).
        /// </summary>
        public static char MapAplGraphicEscape(byte ebcdic)
        {
            switch (ebcdic)
            {
                // Standard 3270 Box-Drawing Lines, Corners, T-Junctions, and Crosses
                case 0xA2: return '\u2500'; // ─ Horizontal Line
                case 0x85: return '\u2502'; // │ Vertical Line
                case 0xC5: return '\u250C'; // ┌ Top Left
                case 0xD5: return '\u2510'; // ┐ Top Right
                case 0xC4: return '\u2514'; // └ Bottom Left
                case 0xD4: return '\u2518'; // ┘ Bottom Right
                case 0xC6: return '\u251C'; // ├ T-Junction Left
                case 0xD6: return '\u2524'; // ┤ T-Junction Right
                case 0xC7: return '\u252C'; // ┬ T-Junction Top
                case 0xD7: return '\u2534'; // ┴ T-Junction Bottom
                case 0xCB: return '\u253C'; // ┼ Cross

                // Mathematical Relations and Punctuation
                case 0x8C: return '\u2264'; // ≤
                case 0xAE: return '\u2265'; // ≥
                case 0xBE: return '\u2260'; // ≠
                case 0xAD: return '[';
                case 0xBD: return ']';
                case 0x8D: return '{';
                case 0x9D: return '}';
                case 0xB0: return '\u00B0'; // °
                case 0xB1: return '\u00B1'; // ±
                case 0xB2: return '\u00B2'; // ²
                case 0xB3: return '\u00B3'; // ³
                case 0xAF: return '\u00AF'; // ¯
                case 0xBA: return '\u03A9'; // Ω
                case 0xBF: return '\u00B5'; // µ
                case 0x5F: return '\u00AC'; // ¬

                // 3270 APL Operational & Structural Glyphs
                case 0x80: return '\u22C4'; // ⋄
                case 0x81: return '\u237A'; // ⍺
                case 0x82: return '\u22A5'; // ⊥
                case 0x83: return '\u2229'; // ∩
                case 0x84: return '\u230A'; // ⌊
                case 0x86: return '\u2286'; // ⊆
                case 0x87: return '\u2207'; // ∇
                case 0x88: return '\u2206'; // ∆
                case 0x89: return '\u2373'; // ⍳
                case 0x8A: return '\u2192'; // →
                case 0x8B: return '\u235E'; // ⍞
                case 0x8E: return '\u00D7'; // ×
                case 0x8F: return '\u00F7'; // ÷
                case 0x90: return '\u235F'; // ⍟
                case 0x91: return '\u2339'; // ⌹
                case 0x92: return '\u22A4'; // ⊤
                case 0x93: return '\u222A'; // ∪
                case 0x94: return '\u2308'; // ⌈
                case 0x95: return '\u2374'; // ⍴
                case 0x96: return '\u2375'; // ⍵
                case 0x97: return '\u2260'; // ≠
                case 0x98: return '\u2377'; // ⍷
                case 0x99: return '\u25CB'; // ○
                case 0x9A: return '\u2190'; // ←
                case 0x9B: return '\u2359'; // ⍙
                case 0x9C: return '\u234B'; // ⍋
                case 0x9E: return '\u2352'; // ⍒
                case 0x9F: return '\u235D'; // ⍝
                case 0xA1: return '\u00A8'; // ¨
                case 0xA4: return '\u2336'; // ⌶
                case 0xA5: return '\u2355'; // ⍕
                case 0xA6: return '\u2282'; // ⊂
                case 0xA7: return '\u2283'; // ⊃
                case 0xA8: return '\u2191'; // ↑
                case 0xA9: return '\u2193'; // ↓
                case 0xAA: return '\u2395'; // ⎕
                case 0xAB: return '\u234E'; // ⍎
                case 0xAC: return '\u2349'; // ⍉
                case 0xB4: return '\u2296'; // ⊖
                case 0xB5: return '\u236A'; // ⍪
                case 0xB6: return '\u236B'; // ⍫
                case 0xB7: return '\u236C'; // ⍬
                case 0xB9: return '\u233F'; // ⌿
                case 0xBB: return '\u2340'; // ⍀
                case 0xBC: return '\u2338'; // ⌸

                default: return EbcdicByteToUnicode(ebcdic);
            }
        }

        public static byte[] AsciiToEbcdic(string asciiText)
        {
            if (string.IsNullOrEmpty(asciiText))
                return Array.Empty<byte>();

            var result = new byte[asciiText.Length];
            for (int i = 0; i < asciiText.Length; i++)
            {
                var ch = asciiText[i];
                result[i] = ch < 128 ? AsciiToEbcdicTable[ch] : (byte)0x40;
            }
            return result;
        }

        public static bool AutoDetectIsEbcdic(byte[] data)
        {
            if (data == null || data.Length == 0)
                return false;

            int sample = Math.Min(data.Length, 400);
            int ebcdicHits = 0;
            int asciiHits = 0;

            for (int i = 0; i < sample; i++)
            {
                byte b = data[i];
                if (b == 0x40 || (b >= 0xC1 && b <= 0xC9) || (b >= 0xD1 && b <= 0xD9) ||
                    (b >= 0xE2 && b <= 0xE9) || (b >= 0xF0 && b <= 0xF9))
                    ebcdicHits++;

                if (b == 0x20 || (b >= 0x41 && b <= 0x5A) || (b >= 0x61 && b <= 0x7A) ||
                    (b >= 0x30 && b <= 0x39) || b == 0x0A || b == 0x0D)
                    asciiHits++;
            }

            return ebcdicHits > asciiHits * 1.3;
        }

        public static string FormatCardDeckPreview(byte[] data, bool interpretAsEbcdic, int maxCards = 100)
        {
            if (data == null || data.Length == 0)
                return "(empty card deck)";

            var sb = new StringBuilder();
            if (interpretAsEbcdic)
            {
                var decoded = EbcdicToAscii(data);
                int totalCards = (decoded.Length + 79) / 80;
                int count = Math.Min(totalCards, maxCards);
                for (int i = 0; i < count; i++)
                {
                    int start = i * 80;
                    int len = Math.Min(80, decoded.Length - start);
                    sb.Append($"{i + 1:0000}: ");
                    sb.AppendLine(decoded.Substring(start, len).TrimEnd());
                }
                if (totalCards > maxCards)
                    sb.AppendLine($"... ({totalCards - maxCards} more cards)");
            }
            else
            {
                var text = Encoding.ASCII.GetString(data);
                var lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                int count = Math.Min(lines.Length, maxCards);
                for (int i = 0; i < count; i++)
                {
                    var card = lines[i].Length > 80 ? lines[i].Substring(0, 80) : lines[i];
                    sb.AppendLine($"{i + 1:0000}: {card}");
                }
                if (lines.Length > maxCards)
                    sb.AppendLine($"... ({lines.Length - maxCards} more cards)");
            }

            return sb.ToString();
        }
    }
}
