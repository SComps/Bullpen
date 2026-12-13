// Ported from j3270 / lib3270j (haus.nightmare.lib3270j.datastream.QueryReplyBuilder)
// Original work released into the public domain under the Unlicense (see LICENSE).

using System;
using System.Collections.Generic;

namespace j3270
{
    /// <summary>
    /// Builds IBM 3279 / 3179G Query Reply structured fields in response to host Read Partition queries,
    /// advertising 7/16-color, Extended Highlighting, Field Outlining, Programmed Symbols (PSS 0x40-0x45),
    /// Distributed Data Management (DDM 4096 for IND$FILE DFT), Implicit Partition alternate sizes,
    /// and 3179G GOCA Vector Graphics (0xB0-0xB6).
    /// </summary>
    public sealed class QueryReplyBuilder3270
    {
        public const int CharWidth = 9;
        public const int CharHeight = 16;

        private const int XrHod = 0x00010060; // 96 DPI in inches
        private const int YrHod = 0x00010060;

        private static readonly byte[] StaticQrColor =
        {
            0x00, 0x08, 0x00, 0xF4,
            0xF1, 0xF1, // Blue
            0xF2, 0xF2, // Red
            0xF3, 0xF3, // Pink
            0xF4, 0xF4, // Green
            0xF5, 0xF5, // Turquoise
            0xF6, 0xF6, // Yellow
            0xF7, 0xF7  // Neutral/White
        };

        private static readonly byte[] StaticQrHighlighting =
        {
            0x05, 0x00, 0xF0,
            0xF1, 0xF1, // Blink
            0xF2, 0xF2, // Reverse
            0xF4, 0xF4, // Underscore
            0xF8, 0xF8  // Intensify
        };

        private static readonly byte[] StaticQrReplyModes =
        {
            DS3270Constants.SF_SRM_FIELD,
            DS3270Constants.SF_SRM_XFIELD,
            DS3270Constants.SF_SRM_CHAR
        };

        private static readonly byte[] StaticQrOutlining = { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
        private static readonly byte[] StaticQrAuxDa = { 0x00, 0x00 };
        private static readonly byte[] StaticQrTransparency = { 0x02, 0x00, 0xF0, 0xFF, 0xFF };
        private static readonly byte[] StaticQrSegment = { 0x80, 0x02, 0x00, 0x00, 0x00, 0xFC, 0x00 };
        private static readonly byte[] StaticQrProcedure =
        {
            0x00, 0x01, 0x00, 0x00, 0x00, 0xFC, 0x00,
            0x06, 0x40, 0x06, 0x40, 0x06, 0x01,
            0xFF, 0xFF, 0xFF, 0xF0
        };
        private static readonly byte[] StaticQrLineType =
        {
            0x00, 0x09, 0x00, 0x07,
            0x01, 0x01, 0x02, 0x02, 0x03, 0x03, 0x04, 0x04,
            0x05, 0x05, 0x06, 0x06, 0x07, 0x07, 0x08, 0x08
        };

        private static readonly byte[][] StaticPortEntries =
        {
            new byte[] { 0x00, 0x03, 0x02, 0x90, 0x09, 0x01, 0x00, 0x03, 0x02, 0x80, 0x00, 0x7F, 0xFF },
            new byte[] { 0x00, 0x04, 0x08, 0x40, 0x07, 0x03, 0x00, 0x03, 0x80, 0x00, 0x02 },
            new byte[] { 0x00, 0x05, 0x02, 0x80, 0x09, 0x01, 0x00, 0x01, 0x02, 0x80, 0x00, 0x7F, 0xFF },
            new byte[] { 0x00, 0x07, 0x08, 0x40, 0x07, 0x03, 0x00, 0x01, 0x00, 0x00, 0x1C }
        };

        private static readonly byte[] StaticQrGrColor = BuildGrColorTable();

        private static readonly byte[] SupportedVectorSummary =
        {
            DS3270Constants.QR_SUMMARY,
            DS3270Constants.QR_USABLE_AREA,
            DS3270Constants.QR_ALPHA_PART,
            DS3270Constants.QR_CHARSETS,
            DS3270Constants.QR_COLOR,
            DS3270Constants.QR_HIGHLIGHTING,
            DS3270Constants.QR_REPLY_MODES,
            DS3270Constants.QR_OUTLINING,
            DS3270Constants.QR_DDM,
            DS3270Constants.QR_AUXDA,
            DS3270Constants.QR_IMP_PART,
            DS3270Constants.QR_TRANSPARENCY,
            DS3270Constants.QR_SEGMENT,
            DS3270Constants.QR_PROCEDURE,
            DS3270Constants.QR_LINETYPE,
            DS3270Constants.QR_PORT,
            DS3270Constants.QR_GRCOLOR,
            DS3270Constants.QR_GRSYMBOLSET
        };

        private readonly ScreenBuffer3270 _screen;

        public QueryReplyBuilder3270(ScreenBuffer3270 screen)
        {
            _screen = screen;
        }

        private int MaxCols => _screen != null ? _screen.AlternateCols : 80;
        private int MaxRows => _screen != null ? _screen.AlternateRows : 24;

        /// <summary>
        /// Builds base Query Replies for Read Partition Query (0x02) and Equivalent (0x40),
        /// while listing full PSS + GOCA capabilities in Summary (0x80) so GDDM queries them via QLIST.
        /// </summary>
        public byte[] BuildAllQueryReplies()
        {
            int cols = MaxCols;
            int rows = MaxRows;
            var outBytes = new List<byte>(512) { DS3270Constants.AID_SF };

            AppendReply(outBytes, DS3270Constants.QR_SUMMARY, SupportedVectorSummary);
            AppendReply(outBytes, DS3270Constants.QR_USABLE_AREA, BuildUsableArea(cols, rows));
            AppendReply(outBytes, DS3270Constants.QR_ALPHA_PART, BuildAlphaPartitions(cols, rows));
            AppendReply(outBytes, DS3270Constants.QR_CHARSETS, BuildCharsets());
            AppendReply(outBytes, DS3270Constants.QR_COLOR, StaticQrColor);
            AppendReply(outBytes, DS3270Constants.QR_HIGHLIGHTING, StaticQrHighlighting);
            AppendReply(outBytes, DS3270Constants.QR_REPLY_MODES, StaticQrReplyModes);
            AppendReply(outBytes, DS3270Constants.QR_DDM, BuildDdm(4096));
            AppendReply(outBytes, DS3270Constants.QR_AUXDA, StaticQrAuxDa);
            AppendReply(outBytes, DS3270Constants.QR_IMP_PART, BuildImplicitPartition(cols, rows));
            AppendReply(outBytes, DS3270Constants.QR_TRANSPARENCY, StaticQrTransparency);

            return outBytes.ToArray();
        }

        /// <summary>
        /// Builds complete Query Replies including GOCA Vector Graphics (0xB0-0xB6) for SF_RPQ_ALL (0x80).
        /// </summary>
        public byte[] BuildCompleteQueryReplies()
        {
            int cols = MaxCols;
            int rows = MaxRows;
            var outBytes = new List<byte>(768) { DS3270Constants.AID_SF };

            AppendReply(outBytes, DS3270Constants.QR_SUMMARY, SupportedVectorSummary);
            AppendReply(outBytes, DS3270Constants.QR_USABLE_AREA, BuildUsableArea(cols, rows));
            AppendReply(outBytes, DS3270Constants.QR_ALPHA_PART, BuildAlphaPartitions(cols, rows));
            AppendReply(outBytes, DS3270Constants.QR_CHARSETS, BuildCharsets());
            AppendReply(outBytes, DS3270Constants.QR_COLOR, StaticQrColor);
            AppendReply(outBytes, DS3270Constants.QR_HIGHLIGHTING, StaticQrHighlighting);
            AppendReply(outBytes, DS3270Constants.QR_REPLY_MODES, StaticQrReplyModes);
            AppendReply(outBytes, DS3270Constants.QR_OUTLINING, StaticQrOutlining);
            AppendReply(outBytes, DS3270Constants.QR_DDM, BuildDdm(4096));
            AppendReply(outBytes, DS3270Constants.QR_AUXDA, StaticQrAuxDa);
            AppendReply(outBytes, DS3270Constants.QR_IMP_PART, BuildImplicitPartition(cols, rows));
            AppendReply(outBytes, DS3270Constants.QR_TRANSPARENCY, StaticQrTransparency);
            AppendReply(outBytes, DS3270Constants.QR_SEGMENT, StaticQrSegment);
            AppendReply(outBytes, DS3270Constants.QR_PROCEDURE, StaticQrProcedure);
            AppendReply(outBytes, DS3270Constants.QR_LINETYPE, StaticQrLineType);
            AppendPortBlocks(outBytes);
            AppendReply(outBytes, DS3270Constants.QR_GRCOLOR, StaticQrGrColor);
            AppendReply(outBytes, DS3270Constants.QR_GRSYMBOLSET, BuildGrSymbolSet());

            return outBytes.ToArray();
        }

        /// <summary>
        /// Builds specific Query Replies for SF_RPQ_LIST (0x00), emitting QR_NULL (0xFF) for unsupported codes.
        /// </summary>
        public byte[] BuildQueryReplies(byte[] requestedCodes)
        {
            if (requestedCodes == null || requestedCodes.Length == 0)
                return BuildAllQueryReplies();

            int cols = MaxCols;
            int rows = MaxRows;
            var outBytes = new List<byte>(512) { DS3270Constants.AID_SF };

            foreach (byte code in requestedCodes)
            {
                switch (code)
                {
                    case DS3270Constants.QR_SUMMARY:
                        AppendReply(outBytes, DS3270Constants.QR_SUMMARY, SupportedVectorSummary);
                        break;
                    case DS3270Constants.QR_USABLE_AREA:
                        AppendReply(outBytes, DS3270Constants.QR_USABLE_AREA, BuildUsableArea(cols, rows));
                        break;
                    case DS3270Constants.QR_ALPHA_PART:
                        AppendReply(outBytes, DS3270Constants.QR_ALPHA_PART, BuildAlphaPartitions(cols, rows));
                        break;
                    case DS3270Constants.QR_CHARSETS:
                        AppendReply(outBytes, DS3270Constants.QR_CHARSETS, BuildCharsets());
                        break;
                    case DS3270Constants.QR_COLOR:
                        AppendReply(outBytes, DS3270Constants.QR_COLOR, StaticQrColor);
                        break;
                    case DS3270Constants.QR_HIGHLIGHTING:
                        AppendReply(outBytes, DS3270Constants.QR_HIGHLIGHTING, StaticQrHighlighting);
                        break;
                    case DS3270Constants.QR_REPLY_MODES:
                        AppendReply(outBytes, DS3270Constants.QR_REPLY_MODES, StaticQrReplyModes);
                        break;
                    case DS3270Constants.QR_OUTLINING:
                        AppendReply(outBytes, DS3270Constants.QR_OUTLINING, StaticQrOutlining);
                        break;
                    case DS3270Constants.QR_DDM:
                        AppendReply(outBytes, DS3270Constants.QR_DDM, BuildDdm(4096));
                        break;
                    case DS3270Constants.QR_AUXDA:
                        AppendReply(outBytes, DS3270Constants.QR_AUXDA, StaticQrAuxDa);
                        break;
                    case DS3270Constants.QR_IMP_PART:
                        AppendReply(outBytes, DS3270Constants.QR_IMP_PART, BuildImplicitPartition(cols, rows));
                        break;
                    case DS3270Constants.QR_TRANSPARENCY:
                        AppendReply(outBytes, DS3270Constants.QR_TRANSPARENCY, StaticQrTransparency);
                        break;
                    case DS3270Constants.QR_SEGMENT:
                        AppendReply(outBytes, DS3270Constants.QR_SEGMENT, StaticQrSegment);
                        break;
                    case DS3270Constants.QR_PROCEDURE:
                        AppendReply(outBytes, DS3270Constants.QR_PROCEDURE, StaticQrProcedure);
                        break;
                    case DS3270Constants.QR_LINETYPE:
                        AppendReply(outBytes, DS3270Constants.QR_LINETYPE, StaticQrLineType);
                        break;
                    case DS3270Constants.QR_PORT:
                        AppendPortBlocks(outBytes);
                        break;
                    case DS3270Constants.QR_GRCOLOR:
                        AppendReply(outBytes, DS3270Constants.QR_GRCOLOR, StaticQrGrColor);
                        break;
                    case DS3270Constants.QR_GRSYMBOLSET:
                        AppendReply(outBytes, DS3270Constants.QR_GRSYMBOLSET, BuildGrSymbolSet());
                        break;
                    default:
                        AppendReply(outBytes, DS3270Constants.QR_NULL, Array.Empty<byte>());
                        break;
                }
            }

            return outBytes.ToArray();
        }

        private static void AppendReply(List<byte> outBytes, byte code, byte[] data)
        {
            int len = 4 + data.Length;
            outBytes.Add((byte)((len >> 8) & 0xFF));
            outBytes.Add((byte)(len & 0xFF));
            outBytes.Add(DS3270Constants.SFID_QREPLY);
            outBytes.Add(code);
            outBytes.AddRange(data);
        }

        private static void AppendPortBlocks(List<byte> outBytes)
        {
            foreach (var entry in StaticPortEntries)
                AppendReply(outBytes, DS3270Constants.QR_PORT, entry);
        }

        private static byte[] BuildUsableArea(int maxCols, int maxRows)
        {
            int buf = maxCols * maxRows;
            return new byte[]
            {
                0x03, // 12/14-bit addressing + graphics flag (matching HoD DS3270)
                0x00,
                (byte)((maxCols >> 8) & 0xFF), (byte)(maxCols & 0xFF),
                (byte)((maxRows >> 8) & 0xFF), (byte)(maxRows & 0xFF),
                0x00, // inches
                (byte)((XrHod >> 24) & 0xFF), (byte)((XrHod >> 16) & 0xFF), (byte)((XrHod >> 8) & 0xFF), (byte)(XrHod & 0xFF),
                (byte)((YrHod >> 24) & 0xFF), (byte)((YrHod >> 16) & 0xFF), (byte)((YrHod >> 8) & 0xFF), (byte)(YrHod & 0xFF),
                CharWidth,
                CharHeight,
                (byte)((buf >> 8) & 0xFF), (byte)(buf & 0xFF)
            };
        }

        private static byte[] BuildAlphaPartitions(int maxCols, int maxRows)
        {
            int buf = maxCols * maxRows;
            return new byte[]
            {
                0x00, // 1 partition
                (byte)((buf >> 8) & 0xFF),
                (byte)(buf & 0xFF),
                0x00
            };
        }

        private static byte[] BuildCharsets()
        {
            const int cgcsgid = 0x02B9; // US English 697
            const int cpgid = 0x0025;   // CP037 (37)

            return new byte[]
            {
                0xA2, // GE (0x80) | Loadable PS (0x20) | CGCSGID (0x02)
                0x00,
                CharWidth,
                CharHeight,
                0x0A, // Load PS Format 1 & Format 3 supported
                0x00, 0x00, 0x00,
                0x07, // DL = 7 bytes per descriptor
                // Set 0: Default EBCDIC CP037
                0x00, 0x10, 0x00, (byte)((cgcsgid >> 8) & 0xFF), (byte)(cgcsgid & 0xFF), (byte)((cpgid >> 8) & 0xFF), (byte)(cpgid & 0xFF),
                // Set 1: APL / Graphic Escape (LCID 0xF1, CGCSGID 963, CPGID 310)
                0x01, 0x00, 0xF1, 0x03, 0xC3, 0x01, 0x36,
                // Single-Plane Loadable PS Sets (PSA 0x40, PSB 0x41)
                0x02, 0x80, 0x40, 0x00, 0x00, 0x00, 0x00,
                0x03, 0x80, 0x41, 0x00, 0x00, 0x00, 0x00,
                // Triple-Plane RGB Loadable PS Sets (PSC 0x42 .. PSF 0x45)
                0x04, 0xC0, 0x42, 0x00, 0x00, 0x00, 0x00,
                0x05, 0xC0, 0x43, 0x00, 0x00, 0x00, 0x00,
                0x06, 0xC0, 0x44, 0x00, 0x00, 0x00, 0x00,
                0x07, 0xC0, 0x45, 0x00, 0x00, 0x00, 0x00
            };
        }

        private static byte[] BuildDdm(int bufferSize)
        {
            return new byte[]
            {
                0x00, 0x00,
                (byte)((bufferSize >> 8) & 0xFF), (byte)(bufferSize & 0xFF),
                (byte)((bufferSize >> 8) & 0xFF), (byte)(bufferSize & 0xFF),
                0x01, 0x01
            };
        }

        private static byte[] BuildImplicitPartition(int maxCols, int maxRows)
        {
            return new byte[]
            {
                0x00, 0x00,
                0x0B, 0x01, 0x00,
                0x00, 80, 0x00, 24,
                (byte)((maxCols >> 8) & 0xFF), (byte)(maxCols & 0xFF),
                (byte)((maxRows >> 8) & 0xFF), (byte)(maxRows & 0xFF)
            };
        }

        private static byte[] BuildGrColorTable()
        {
            var g = new List<byte>(110)
            {
                0x00, 0x04, 0x00, 0xFF, 0xFF,
                0x00, 0x10, 0x00, 0x10
            };
            for (int i = 0; i < 16; i++)
            {
                g.Add(0x00);
                g.Add((byte)i);
                uint argb = ProgramSymbolSet.SymbolSlot.GocaColors[i];
                g.Add((byte)((argb >> 16) & 0xFF));
                g.Add((byte)((argb >> 8) & 0xFF));
                g.Add((byte)(argb & 0xFF));
                g.Add(0x00);
            }
            return g.ToArray();
        }

        private static byte[] BuildGrSymbolSet()
        {
            return new byte[]
            {
                0x00, 0x00, CharWidth, CharHeight, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x12,
                0x01, 0x00, 0x00, 0xF0, 0xC1, 0xC1, 0x00, 0x00,
                CharWidth, CharHeight, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
            };
        }
    }
}
