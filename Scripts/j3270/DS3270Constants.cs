// Ported from j3270 / lib3270j (haus.nightmare.lib3270j.protocol.*)
// Original work released into the public domain under the Unlicense (see LICENSE).

namespace j3270
{
    /// <summary>
    /// Telnet, TN3270E, and 3270 Data Stream protocol constants ported from j3270 / lib3270j.
    /// </summary>
    public static class DS3270Constants
    {
        // ========== Telnet Commands (TelnetConstants) ==========
        public const byte IAC = 255;
        public const byte DONT = 254;
        public const byte DO = 253;
        public const byte WONT = 252;
        public const byte WILL = 251;
        public const byte SB = 250;
        public const byte SE = 240;
        public const byte EOR = 239;

        // Telnet Options
        public const byte TELOPT_BINARY = 0;
        public const byte TELOPT_TTYPE = 24;
        public const byte TELOPT_EOR = 25;
        public const byte TELOPT_TN3270E = 40;

        public const byte TELQUAL_IS = 0;
        public const byte TELQUAL_SEND = 1;

        // ========== TN3270E Constants (TN3270EConstants) ==========
        public const byte TN3270E_OP_ASSOCIATE = 0;
        public const byte TN3270E_OP_CONNECT = 1;
        public const byte TN3270E_OP_DEVICE_TYPE = 2;
        public const byte TN3270E_OP_FUNCTIONS = 3;
        public const byte TN3270E_OP_IS = 4;
        public const byte TN3270E_OP_REASON = 5;
        public const byte TN3270E_OP_REJECT = 6;
        public const byte TN3270E_OP_REQUEST = 7;
        public const byte TN3270E_OP_SEND = 8;

        public const byte TN3270E_DT_3270_DATA = 0x00;
        public const byte TN3270E_DT_SCS_DATA = 0x01;
        public const byte TN3270E_DT_RESPONSE = 0x02;
        public const byte TN3270E_DT_BIND_IMAGE = 0x03;
        public const byte TN3270E_DT_UNBIND = 0x04;
        public const byte TN3270E_DT_NVT_DATA = 0x05;
        public const byte TN3270E_DT_SSCP_LU_DATA = 0x07;
        public const int TN3270E_HEADER_SIZE = 5;

        // ========== 3270 Commands ==========
        public const byte CMD_W = 0x01;
        public const byte CMD_RB = 0x02;
        public const byte CMD_NOP = 0x03;
        public const byte CMD_EW = 0x05;
        public const byte CMD_RM = 0x06;
        public const byte CMD_EWA = 0x0D;
        public const byte CMD_RMA = 0x0E;
        public const byte CMD_EAU = 0x0F;
        public const byte CMD_WSF = 0x11;

        // SNA 3270 Command Aliases
        public const byte SNA_CMD_RMA = 0x6E;
        public const byte SNA_CMD_EAU = 0x6F;
        public const byte SNA_CMD_EWA = 0x7E;
        public const byte SNA_CMD_W = 0xF1;
        public const byte SNA_CMD_RB = 0xF2;
        public const byte SNA_CMD_WSF = 0xF3;
        public const byte SNA_CMD_EW = 0xF5;
        public const byte SNA_CMD_RM = 0xF6;

        // ========== WCC (Write Control Character) Bits ==========
        public const byte WCC_RESET_MDT = 0x01;
        public const byte WCC_KEYBOARD_RESTORE = 0x02;
        public const byte WCC_SOUND_ALARM = 0x04;

        // ========== 3270 Orders ==========
        public const byte ORDER_PT = 0x05;
        public const byte ORDER_GE = 0x08;
        public const byte ORDER_SBA = 0x11;
        public const byte ORDER_EUA = 0x12;
        public const byte ORDER_IC = 0x13;
        public const byte ORDER_SF = 0x1D;
        public const byte ORDER_SA = 0x28;
        public const byte ORDER_SFE = 0x29;
        public const byte ORDER_MF = 0x2C;
        public const byte ORDER_RA = 0x3C;

        // ========== Field Attributes ==========
        public const byte FA_PROTECT = 0x20;
        public const byte FA_NUMERIC = 0x10;
        public const byte FA_INTENSITY = 0x0C;
        public const byte FA_INT_HIGH_SEL = 0x08;
        public const byte FA_INT_ZERO_NSEL = 0x0C;
        public const byte FA_MODIFY = 0x01;

        public static bool FaIsProtected(byte fa) => (fa & FA_PROTECT) != 0;
        public static bool FaIsNumeric(byte fa) => (fa & FA_NUMERIC) != 0;
        public static bool FaIsHigh(byte fa) => (fa & FA_INTENSITY) == FA_INT_HIGH_SEL;
        public static bool FaIsZero(byte fa) => (fa & FA_INTENSITY) == FA_INT_ZERO_NSEL;
        public static bool FaIsModified(byte fa) => (fa & FA_MODIFY) != 0;

        // ========== Extended Attributes ==========
        public const byte XA_ALL = 0x00;
        public const byte XA_3270 = 0xC0;
        public const byte XA_VALIDATION = 0xC1;
        public const byte XA_OUTLINING = 0xC2;
        public const byte XA_HIGHLIGHTING = 0x41;
        public const byte XA_FOREGROUND = 0x42;
        public const byte XA_CHARSET = 0x43;
        public const byte XA_BACKGROUND = 0x45;
        public const byte XA_TRANSPARENCY = 0x46;

        // Extended Highlighting Values
        public const byte XAH_DEFAULT = 0x00;
        public const byte XAH_NORMAL = 0xF0;
        public const byte XAH_BLINK = 0xF1;
        public const byte XAH_REVERSE = 0xF2;
        public const byte XAH_UNDERSCORE = 0xF4;
        public const byte XAH_INTENSIFY = 0xF8;

        // Internal Highlighting Bitflags
        public const byte GR_BLINK = 0x01;
        public const byte GR_REVERSE = 0x02;
        public const byte GR_UNDERLINE = 0x04;
        public const byte GR_INTENSIFY = 0x08;

        // Outlining Attribute Bits (XA_OUTLINING 0xC2)
        public const byte OL_NONE = 0x00;
        public const byte OL_UNDERLINE = 0x01;
        public const byte OL_RIGHT = 0x02;
        public const byte OL_OVERLINE = 0x04;
        public const byte OL_LEFT = 0x08;

        // Transparency Attribute Values (XA_TRANSPARENCY 0x46)
        public const byte XAT_DEFAULT = 0x00;
        public const byte XAT_OR = 0xF0;
        public const byte XAT_OPAQUE = 0xFF;

        // Character Set IDs
        public const byte CS_BASE = 0x00;
        public const byte CS_APL_GE = 0xF1;

        // IBM 3279 / 3179G 16 Host Colors
        public const byte COLOR_DEFAULT = 0x00;
        public const byte COLOR_NEUTRAL_BLACK = 0xF0;
        public const byte COLOR_BLUE = 0xF1;
        public const byte COLOR_RED = 0xF2;
        public const byte COLOR_PINK = 0xF3;
        public const byte COLOR_GREEN = 0xF4;
        public const byte COLOR_TURQUOISE = 0xF5;
        public const byte COLOR_YELLOW = 0xF6;
        public const byte COLOR_WHITE = 0xF7;
        public const byte COLOR_BLACK = 0xF8;
        public const byte COLOR_DEEP_BLUE = 0xF9;
        public const byte COLOR_ORANGE = 0xFA;
        public const byte COLOR_PURPLE = 0xFB;
        public const byte COLOR_PALE_GREEN = 0xFC;
        public const byte COLOR_PALE_TURQUOISE = 0xFD;
        public const byte COLOR_GREY = 0xFE;
        public const byte COLOR_MUSTARD = 0xFF;

        // ========== Structured Fields ==========
        public const byte SFID_QREPLY = 0x81;
        public const byte SF_READ_PARTITION = 0x01;
        public const byte SF_RP_QUERY = 0x02;
        public const byte SF_RP_QCodeList = 0x03;
        public const byte SF_RP_QLIST = 0x03;
        public const byte SF_RPQ_LIST = 0x00;
        public const byte SF_RPQ_EQUIV = 0x40;
        public const byte SF_RPQ_ALL = 0x80;

        public const byte SF_ERASE_RESET = 0x03;
        public const byte SF_ER_DEFAULT = 0x00;
        public const byte SF_ER_ALT = 0x80;

        public const byte SF_LOADPS_DIRECT = 0x06;

        public const byte SF_SET_REPLY_MODE = 0x09;
        public const byte SF_SRM_FIELD = 0x00;
        public const byte SF_SRM_XFIELD = 0x01;
        public const byte SF_SRM_CHAR = 0x02;

        public const byte SF_CREATE_PART = 0x0C;
        public const byte SF_DESTROY_PART = 0x0D;
        public const byte SF_ACTIVATE_PART = 0x0E;
        public const byte SF_SET_WINDOW = 0x0F;
        public const byte SF_LOADPS_SUB = 0x06;
        public const byte SF_LOADLT_SUB = 0x07;
        public const byte SF_OBJDATA_SUB = 0x0F;
        public const byte SF_OBJPICT_SUB = 0x10;
        public const byte SF_OBJCNTL_SUB = 0x11;

        public const byte SF_3270_GRAPHICS = 0x20;
        public const byte SF_DOCUMENT_DATA = 0x24;
        public const byte SF_OUTBOUND_DS = 0x40;
        public const byte SF_OBJDATA = 0x85;
        public const byte SF_TRANSFER_DATA = 0xD0;

        // ========== Query Reply Codes ==========
        public const byte QR_SUMMARY = 0x80;
        public const byte QR_USABLE_AREA = 0x81;
        public const byte QR_ALPHA_PART = 0x84;
        public const byte QR_CHARSETS = 0x85;
        public const byte QR_COLOR = 0x86;
        public const byte QR_HIGHLIGHTING = 0x87;
        public const byte QR_REPLY_MODES = 0x88;
        public const byte QR_OUTLINING = 0x8C;
        public const byte QR_DBCS_ASIA = 0x91;
        public const byte QR_DDM = 0x95;
        public const byte QR_AUXDA = 0x99;
        public const byte QR_IMP_PART = 0xA6;
        public const byte QR_TRANSPARENCY = 0xA8;
        public const byte QR_SEGMENT = 0xB0;
        public const byte QR_PROCEDURE = 0xB1;
        public const byte QR_LINETYPE = 0xB2;
        public const byte QR_PORT = 0xB3;
        public const byte QR_GRCOLOR = 0xB4;
        public const byte QR_GRSYMBOLSET = 0xB6;
        public const byte QR_NULL = 0xFF;

        // ========== Attention Identifiers (AIDs) ==========
        public const byte AID_NO = 0x60;
        public const byte AID_QREPLY_RM = 0x61;
        public const byte AID_QREPLY = 0x88;
        public const byte AID_SF = 0x88;
        public const byte AID_ENTER = 0x7D;
        public const byte AID_PF1 = 0xF1;
        public const byte AID_PF2 = 0xF2;
        public const byte AID_PF3 = 0xF3;
        public const byte AID_PF4 = 0xF4;
        public const byte AID_PF5 = 0xF5;
        public const byte AID_PF6 = 0xF6;
        public const byte AID_PF7 = 0xF7;
        public const byte AID_PF8 = 0xF8;
        public const byte AID_PF9 = 0xF9;
        public const byte AID_PF10 = 0x7A;
        public const byte AID_PF11 = 0x7B;
        public const byte AID_PF12 = 0x7C;
        public const byte AID_PF13 = 0xC1;
        public const byte AID_PF14 = 0xC2;
        public const byte AID_PF15 = 0xC3;
        public const byte AID_PF16 = 0xC4;
        public const byte AID_PF17 = 0xC5;
        public const byte AID_PF18 = 0xC6;
        public const byte AID_PF19 = 0xC7;
        public const byte AID_PF20 = 0xC8;
        public const byte AID_PF21 = 0xC9;
        public const byte AID_PF22 = 0x4A;
        public const byte AID_PF23 = 0x4B;
        public const byte AID_PF24 = 0x4C;
        public const byte AID_PA1 = 0x6C;
        public const byte AID_PA2 = 0x6E;
        public const byte AID_PA3 = 0x6B;
        public const byte AID_CLEAR = 0x6D;
        public const byte AID_SYSREQ = 0xF0;

        public static readonly byte[] PfAids =
        {
            AID_PF1, AID_PF2, AID_PF3, AID_PF4, AID_PF5, AID_PF6,
            AID_PF7, AID_PF8, AID_PF9, AID_PF10, AID_PF11, AID_PF12,
            AID_PF13, AID_PF14, AID_PF15, AID_PF16, AID_PF17, AID_PF18,
            AID_PF19, AID_PF20, AID_PF21, AID_PF22, AID_PF23, AID_PF24
        };

        // 6-bit to EBCDIC 12-bit buffer address translation table (IBM 3270 standard)
        private static readonly byte[] CodeTable =
        {
            0x40,0xC1,0xC2,0xC3,0xC4,0xC5,0xC6,0xC7,0xC8,0xC9,0x4A,0x4B,0x4C,0x4D,0x4E,0x4F,
            0x50,0xD1,0xD2,0xD3,0xD4,0xD5,0xD6,0xD7,0xD8,0xD9,0x5A,0x5B,0x5C,0x5D,0x5E,0x5F,
            0x60,0x61,0xE2,0xE3,0xE4,0xE5,0xE6,0xE7,0xE8,0xE9,0x6A,0x6B,0x6C,0x6D,0x6E,0x6F,
            0xF0,0xF1,0xF2,0xF3,0xF4,0xF5,0xF6,0xF7,0xF8,0xF9,0x7A,0x7B,0x7C,0x7D,0x7E,0x7F
        };

        public static int DecodeBufferAddress(byte b1, byte b2, int bufferSize)
        {
            int addr;
            if ((b1 & 0xC0) == 0x00)
                addr = ((b1 & 0x3F) << 8) | b2; // 14-bit address
            else
                addr = ((b1 & 0x3F) << 6) | (b2 & 0x3F); // 12-bit address

            return bufferSize > 0 ? (addr % bufferSize) : addr;
        }

        public static void EncodeBufferAddress12(int addr, out byte b1, out byte b2)
        {
            b1 = CodeTable[(addr >> 6) & 0x3F];
            b2 = CodeTable[addr & 0x3F];
        }

        public static void EncodeBufferAddress(int addr, int bufferSize, out byte b1, out byte b2)
        {
            if (bufferSize > 0x1000)
            {
                b1 = (byte)((addr >> 8) & 0x3F);
                b2 = (byte)(addr & 0xFF);
            }
            else
            {
                EncodeBufferAddress12(addr, out b1, out b2);
            }
        }
    }
}
