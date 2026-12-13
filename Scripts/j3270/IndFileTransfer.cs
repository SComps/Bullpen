// Ported from j3270 / lib3270j (haus.nightmare.lib3270j.ft.* & haus.nightmare.j3270.ft.FileTransfer)
// Original work released into the public domain under the Unlicense (see LICENSE).

using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using BullPen.Core;

namespace j3270
{
    public enum FTState
    {
        None,
        AwaitAck,
        Running,
        AbortWait,
        AbortSent
    }

    public enum FTMode
    {
        Unknown,
        Cut,
        Dft
    }

    /// <summary>
    /// Constants and encoding tables for IND$FILE CUT and DFT file transfer protocols.
    /// </summary>
    public static class FTConstants
    {
        // CUT Mode Frame Layout
        public const int O_SF = 1919;
        public const int O_FRAME_TYPE = 0;

        public const int FT_CONTROL_CODE = 0xC3;
        public const int O_CC_FRAME_SEQ = 1;
        public const int O_CC_STATUS_CODE = 2;
        public const int O_CC_MESSAGE = 4;

        public const int SC_HOST_ACK = 0x8181;
        public const int SC_XFER_COMPLETE = 0x8189;
        public const int SC_ABORT_FILE = 0x8194;
        public const int SC_ABORT_XMIT = 0x8198;

        public const int FT_DATA_REQUEST = 0xC2;
        public const int O_DR_SF = 1;
        public const int O_DR_DATA_CODE = 2;
        public const int O_DR_FRAME_SEQ = 3;

        public const int FT_RETRANSMIT = 0x4C;

        public const int FT_DATA = 0xC1;
        public const int O_DT_FRAME_SEQ = 1;
        public const int O_DT_CSUM = 2;
        public const int O_DT_LEN = 3;
        public const int O_DT_DATA = 5;

        public const int O_RESPONSE = O_SF - 5;
        public const int RO_FRAME_TYPE = O_RESPONSE + 1;
        public const int RO_FRAME_SEQ = O_RESPONSE + 2;
        public const int RO_REASON_CODE = O_RESPONSE + 3;

        public const int RFT_RETRANSMIT = 0x4C;
        public const int RFT_CONTROL_CODE = 0xC3;

        public const int EOF_DATA1 = 0x5C;
        public const int EOF_DATA2 = 0xA9;
        public const int EOF_CTRL_Z = 0x1A;
        public const int EOF_CTRL_D = 0x04;

        public const int DDM_HDR_LRECL = 0x01;
        public const int DDM_HDR_RECFM = 0x02;
        public const int DDM_HDR_BLKSIZE = 0x03;
        public const int DDM_HDR_FILESIZE = 0x04;

        public const int O_UP_DATA_CODE = 2;
        public const int O_UP_FRAME_SEQ = 3;
        public const int O_UP_CSUM = 4;
        public const int O_UP_LEN = 5;
        public const int O_UP_DATA = 7;
        public const int O_UP_MAX = O_SF - O_UP_DATA;

        public const byte ACK_OK = 0x7D;         // AID_ENTER
        public const byte ACK_RETRANSMIT = 0xF1; // AID_PF1
        public const byte ACK_ABORT = 0xF2;      // AID_PF2

        // DFT Mode Structured Field Codes
        public const byte SF_TRANSFER_DATA = 0xD0;
        public const int TR_OPEN_REQ = 0x0012;
        public const int TR_CLOSE_REQ = 0x4112;
        public const int TR_SET_CUR_REQ = 0x4511;
        public const int TR_GET_REQ = 0x4611;
        public const int TR_INSERT_REQ = 0x4711;
        public const int TR_DATA_INSERT = 0x4704;

        public const int TR_GET_REPLY = 0x4605;
        public const int TR_NORMAL_REPLY = 0x4705;
        public const int TR_ERROR_REPLY = 0x08;
        public const int TR_CLOSE_REPLY = 0x4109;

        public const int TR_RECNUM_HDR = 0x6306;
        public const int TR_ERROR_HDR = 0x6904;
        public const int TR_NOT_COMPRESSED = 0xC080;
        public const int TR_BEGIN_DATA = 0x61;

        public const int TR_ERR_EOF = 0x2200;
        public const int TR_ERR_CMDFAIL = 0x0100;
        public const int TR_ERR_OPEN_FAILED = 0x0100;
        public const int TR_ERR_SEQ_NOT_ALLOWED = 0x0200;
        public const int TR_ERR_NOT_AUTHORIZED = 0x3E00;
        public const int TR_ERR_SYNTAX_ERROR = 0x6000;
        public const int TR_ERR_GET_PAST_EOF = 0x2200;

        public const int DFT_MIN_BUF = 256;
        public const int DFT_MAX_BUF = 32768;
        public const int DFT_BUF = 2500;

        public static readonly byte[] StreamNameFtMsgAscii = { 0x46, 0x54, 0x3A, 0x4D, 0x53, 0x47, 0x20 };
        public static readonly byte[] StreamNameFtMsgEbcdic = { 0xC6, 0xE3, 0x7A, 0xD4, 0xE2, 0xC7, 0x40 };

        // Clean inbound 3270 SF payloads (Send3270Record appends IAC EOR)
        public static readonly byte[] RbOpenAck = { 0x88, 0x00, 0x05, 0xD0, 0x00, 0x09 };
        public static readonly byte[] RbCloseAck = { 0x88, 0x00, 0x05, 0xD0, 0x41, 0x09 };
        public static readonly byte[] RbOpenFailed = { 0x88, 0x00, 0x09, 0xD0, 0x00, 0x08, 0x69, 0x04, 0x01, 0x00 };
        public static readonly byte[] RbGetPastEof = { 0x88, 0x00, 0x09, 0xD0, 0x46, 0x08, 0x69, 0x04, 0x22, 0x00 };

        public static byte[] CreateDataAck(long recnum)
        {
            return new byte[]
            {
                0x88, 0x00, 0x0B, 0xD0, 0x47, 0x05, 0x63, 0x06,
                (byte)((recnum >> 24) & 0xFF),
                (byte)((recnum >> 16) & 0xFF),
                (byte)((recnum >> 8) & 0xFF),
                (byte)(recnum & 0xFF)
            };
        }

        public const string Table6 = "abcdefghijklmnopqrstuvwxyz&-.,:+ABCDEFGHIJKLMNOPQRSTUVWXYZ012345";

        public static readonly int[] Asc2Ft =
        {
            0x00,0x01,0x02,0x03,0x37,0x2d,0x2e,0x2f,0x16,0x05,0x0a,0x0b,0x0c,0x0d,0x0e,0x0f,
            0x10,0x11,0x12,0x13,0x3c,0x3d,0x32,0x26,0x18,0x19,0x3f,0x27,0x1c,0x1d,0x1e,0x1f,
            0x40,0x5a,0x7f,0x7b,0x5b,0x6c,0x50,0x7d,0x4d,0x5d,0x5c,0x4e,0x6b,0x60,0x4b,0x61,
            0xf0,0xf1,0xf2,0xf3,0xf4,0xf5,0xf6,0xf7,0xf8,0xf9,0x7a,0x5e,0x4c,0x7e,0x6e,0x6f,
            0x7c,0xc1,0xc2,0xc3,0xc4,0xc5,0xc6,0xc7,0xc8,0xc9,0xd1,0xd2,0xd3,0xd4,0xd5,0xd6,
            0xd7,0xd8,0xd9,0xe2,0xe3,0xe4,0xe5,0xe6,0xe7,0xe8,0xe9,0x4a,0xe0,0x4f,0x5f,0x6d,
            0x79,0x81,0x82,0x83,0x84,0x85,0x86,0x87,0x88,0x89,0x91,0x92,0x93,0x94,0x95,0x96,
            0x97,0x98,0x99,0xa2,0xa3,0xa4,0xa5,0xa6,0xa7,0xa8,0xa9,0xc0,0x6a,0xd0,0xa1,0x07,
            0x20,0x21,0x22,0x23,0x24,0x15,0x06,0x17,0x28,0x29,0x2a,0x2b,0x2c,0x09,0x0a,0x1b,
            0x30,0x31,0x1a,0x33,0x34,0x35,0x36,0x08,0x38,0x39,0x3a,0x3b,0x04,0x14,0x3e,0xe1,
            0x41,0x42,0x43,0x44,0x45,0x46,0x47,0x48,0x49,0x51,0x52,0x53,0x54,0x55,0x56,0x57,
            0x58,0x59,0x62,0x63,0x64,0x65,0x66,0x67,0x68,0x69,0x70,0x71,0x72,0x73,0x74,0x75,
            0x76,0x77,0x78,0x80,0x8a,0x8b,0x8c,0x8d,0x8e,0x8f,0x90,0x9a,0x9b,0x9c,0x9d,0x9e,
            0x9f,0xa0,0xaa,0xab,0xac,0xad,0xae,0xaf,0xb0,0xb1,0xb2,0xb3,0xb4,0xb5,0xb6,0xb7,
            0xb8,0xb9,0xba,0xbb,0xbc,0xbd,0xbe,0xbf,0xca,0xcb,0xcc,0xcd,0xce,0xcf,0xda,0xdb,
            0xdc,0xdd,0xde,0xdf,0xea,0xeb,0xec,0xed,0xee,0xef,0xfa,0xfb,0xfc,0xfd,0xfe,0xff
        };

        public static readonly int[] Ft2Asc =
        {
            0x00,0x01,0x02,0x03,0x9c,0x09,0x86,0x7f,0x97,0x8d,0x0a,0x0b,0x0c,0x0d,0x0e,0x0f,
            0x10,0x11,0x12,0x13,0x9d,0x85,0x08,0x87,0x18,0x19,0x92,0x8f,0x1c,0x1d,0x1e,0x1f,
            0x80,0x81,0x82,0x83,0x84,0x00,0x17,0x1b,0x88,0x89,0x8a,0x8b,0x8c,0x05,0x06,0x07,
            0x90,0x91,0x16,0x93,0x94,0x95,0x96,0x04,0x98,0x99,0x9a,0x9b,0x14,0x15,0x9e,0x1a,
            0x20,0xa0,0xa1,0xa2,0xa3,0xa4,0xa5,0xa6,0xa7,0xa8,0x5b,0x2e,0x3c,0x28,0x2b,0x5d,
            0x26,0xa9,0xaa,0xab,0xac,0xad,0xae,0xaf,0xb0,0xb1,0x21,0x24,0x2a,0x29,0x3b,0x5e,
            0x2d,0x2f,0xb2,0xb3,0xb4,0xb5,0xb6,0xb7,0xb8,0xb9,0x7c,0x2c,0x25,0x5f,0x3e,0x3f,
            0xba,0xbb,0xbc,0xbd,0xbe,0xbf,0xc0,0xc1,0xc2,0x60,0x3a,0x23,0x40,0x27,0x3d,0x22,
            0xc3,0x61,0x62,0x63,0x64,0x65,0x66,0x67,0x68,0x69,0xc4,0xc5,0xc6,0xc7,0xc8,0xc9,
            0xca,0x6a,0x6b,0x6c,0x6d,0x6e,0x6f,0x70,0x71,0x72,0xcb,0xcc,0xcd,0xce,0xcf,0xd0,
            0xd1,0x7e,0x73,0x74,0x75,0x76,0x77,0x78,0x79,0x7a,0xd2,0xd3,0xd4,0xd5,0xd6,0xd7,
            0xd8,0xd9,0xda,0xdb,0xdc,0xdd,0xde,0xdf,0xe0,0xe1,0xe2,0xe3,0xe4,0xe5,0xe6,0xe7,
            0x7b,0x41,0x42,0x43,0x44,0x45,0x46,0x47,0x48,0x49,0xe8,0xe9,0xea,0xeb,0xec,0xed,
            0x7d,0x4a,0x4b,0x4c,0x4d,0x4e,0x4f,0x50,0x51,0x52,0xee,0xef,0xf0,0xf1,0xf2,0xf3,
            0x5c,0x9f,0x53,0x54,0x55,0x56,0x57,0x58,0x59,0x5a,0xf4,0xf5,0xf6,0xf7,0xf8,0xf9,
            0x30,0x31,0x32,0x33,0x34,0x35,0x36,0x37,0x38,0x39,0xfa,0xfb,0xfc,0xfd,0xfe,0xff
        };

        public static int From6(byte ebcdicByte)
        {
            char ch = EbcdicConverter.EbcdicByteToUnicode(ebcdicByte);
            int idx = Table6.IndexOf(ch);
            return idx >= 0 ? idx : 0;
        }

        public static byte To6(int value)
        {
            char ch = Table6[value & 0x3F];
            int ebc = EbcdicConverter.UnicodeCharToEbcdic(ch);
            return (byte)(ebc >= 0 ? ebc : Asc2Ft[ch & 0xFF]);
        }
    }

    /// <summary>
    /// Configuration for an IND$FILE file transfer session (TSO, CMS, or CICS).
    /// </summary>
    public sealed class FTConfig
    {
        public enum HostSystem { Tso, Cms, Cics }
        public enum RecordFormat { Default, Fixed, Variable, Undefined }
        public enum AllocationUnit { Default, Tracks, Cylinders, Avblock }
        public enum TransferDirection { Receive, Send }
        public enum TransferMode { Ascii, Binary }
        public enum CrAction { Add, Remove, Keep }
        public enum ExistAction { Keep, Replace, Append }

        public string HostFilename { get; set; } = "";
        public string LocalFilename { get; set; } = "";
        public TransferDirection Direction { get; set; } = TransferDirection.Receive;
        public HostSystem HostType { get; set; } = HostSystem.Tso;
        public TransferMode Mode { get; set; } = TransferMode.Ascii;
        public CrAction CrHandling { get; set; } = CrAction.Remove;
        public bool RemapFlag { get; set; } = true;
        public ExistAction Exists { get; set; } = ExistAction.Replace;
        public RecordFormat Recfm { get; set; } = RecordFormat.Default;
        public AllocationUnit Units { get; set; } = AllocationUnit.Default;
        public int Lrecl { get; set; }
        public int Blksize { get; set; }
        public int PrimarySpace { get; set; }
        public int SecondarySpace { get; set; }
        public int DirectoryBlocks { get; set; }
        public int Avblock { get; set; }
        public int DftBufferSize { get; set; } = FTConstants.DFT_BUF;
        public string OtherOptions { get; set; } = "";
        public string ProgramName { get; set; } = "IND$FILE";
        public bool OptionNew { get; set; }

        public bool IsReceive => Direction == TransferDirection.Receive;
        public bool IsSend => Direction == TransferDirection.Send;
        public bool IsAscii => Mode == TransferMode.Ascii;
        public bool IsCrFlag => IsAscii && CrHandling != CrAction.Keep;
        public bool IsAppend => Exists == ExistAction.Append;
        public bool IsOverwrite => Exists == ExistAction.Replace;

        public void ParseOptions(string opts)
        {
            if (string.IsNullOrWhiteSpace(opts))
                return;

            var mRecfm = Regex.Match(opts, @"(?i)RECFM[\s\(]+([FVU]|FB|VB|FIXED|VARIABLE|UNDEFINED)\)?");
            if (mRecfm.Success)
            {
                string r = mRecfm.Groups[1].Value.ToUpperInvariant();
                Recfm = r.StartsWith("F") ? RecordFormat.Fixed : r.StartsWith("V") ? RecordFormat.Variable : RecordFormat.Undefined;
            }
            var mLrecl = Regex.Match(opts, @"(?i)LRECL[\s\(]+(\d+)\)?");
            if (mLrecl.Success && int.TryParse(mLrecl.Groups[1].Value, out int l)) Lrecl = l;
            var mBlk = Regex.Match(opts, @"(?i)(?:BLKSIZE|BLOCK)[\s\(]+(\d+)\)?");
            if (mBlk.Success && int.TryParse(mBlk.Groups[1].Value, out int b)) Blksize = b;
            var mSpace = Regex.Match(opts, @"(?i)SPACE[\s\(]+(\d+)(?:[\s,]+(\d+))?(?:[\s,]+(\d+))?\)?");
            if (mSpace.Success)
            {
                if (int.TryParse(mSpace.Groups[1].Value, out int p)) PrimarySpace = p;
                if (mSpace.Groups[2].Success && int.TryParse(mSpace.Groups[2].Value, out int s)) SecondarySpace = s;
                if (mSpace.Groups[3].Success && int.TryParse(mSpace.Groups[3].Value, out int d)) DirectoryBlocks = d;
                if (Units == AllocationUnit.Default) Units = AllocationUnit.Tracks;
            }
            string upper = opts.ToUpperInvariant();
            if (upper.Contains("TRACKS") || upper.Contains("TRK")) Units = AllocationUnit.Tracks;
            else if (upper.Contains("CYLINDERS") || upper.Contains("CYL")) Units = AllocationUnit.Cylinders;
            if (upper.Contains("BINARY")) Mode = TransferMode.Binary;
            else if (upper.Contains("ASCII")) Mode = TransferMode.Ascii;
            if (upper.Contains("NOCRLF")) CrHandling = CrAction.Keep;
            else if (upper.Contains("CRLF")) CrHandling = CrAction.Remove;
            if (upper.Contains("APPEND")) Exists = ExistAction.Append;
            else if (upper.Contains("NEW") && !upper.Contains("NONEW")) OptionNew = true;
            else if (upper.Contains("REPLACE")) Exists = ExistAction.Replace;
        }

        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(HostFilename))
                return "Host dataset / file name is required.";
            if (string.IsNullOrWhiteSpace(LocalFilename))
                return "Local file path is required.";
            if (IsSend && !File.Exists(LocalFilename))
                return $"Local file does not exist: {LocalFilename}";
            return null;
        }

        public string BuildCommand(bool includeTsoPrefix)
        {
            var cmd = new StringBuilder();
            string prog = string.IsNullOrWhiteSpace(ProgramName) ? "IND$FILE" : ProgramName.Trim();
            if (HostType == HostSystem.Tso && includeTsoPrefix && !prog.StartsWith("TSO ", StringComparison.OrdinalIgnoreCase))
                cmd.Append("TSO ");

            cmd.Append(prog).Append(' ');
            cmd.Append(IsReceive ? "GET " : "PUT ");
            cmd.Append(HostFilename.Trim());

            var opts = new StringBuilder();
            if (IsAscii)
                opts.Append("ASCII");
            else if (HostType == HostSystem.Cics)
                opts.Append("BINARY");

            if (IsAscii && IsCrFlag)
            {
                if (opts.Length > 0) opts.Append(' ');
                opts.Append("CRLF");
            }
            else if (HostType == HostSystem.Cics && !IsAscii)
            {
                if (opts.Length > 0) opts.Append(' ');
                opts.Append("NOCRLF");
            }

            if (IsSend)
            {
                if (IsAppend) { if (opts.Length > 0) opts.Append(' '); opts.Append("APPEND"); }
                else if (OptionNew) { if (opts.Length > 0) opts.Append(' '); opts.Append("NEW"); }
                else if (IsOverwrite && HostType != HostSystem.Tso) { if (opts.Length > 0) opts.Append(' '); opts.Append("REPLACE"); }

                if (HostType == HostSystem.Tso)
                {
                    if (Recfm != RecordFormat.Default)
                    {
                        if (opts.Length > 0) opts.Append(' ');
                        opts.Append("RECFM(").Append(Recfm == RecordFormat.Fixed ? "F" : Recfm == RecordFormat.Variable ? "V" : "U").Append(')');
                        if (Lrecl > 0) opts.Append(" LRECL(").Append(Lrecl).Append(')');
                        if (Blksize > 0) opts.Append(" BLKSIZE(").Append(Blksize).Append(')');
                    }
                    if (Units != AllocationUnit.Default || PrimarySpace > 0 || DirectoryBlocks > 0)
                    {
                        var eff = Units != AllocationUnit.Default ? Units : AllocationUnit.Tracks;
                        if (opts.Length > 0) opts.Append(' ');
                        opts.Append("SPACE(").Append(PrimarySpace);
                        if (SecondarySpace > 0 || DirectoryBlocks > 0) opts.Append(',').Append(SecondarySpace);
                        if (DirectoryBlocks > 0) opts.Append(',').Append(DirectoryBlocks);
                        opts.Append(')');
                        if (eff == AllocationUnit.Tracks) opts.Append(" TRACKS");
                        else if (eff == AllocationUnit.Cylinders) opts.Append(" CYLINDERS");
                        else if (eff == AllocationUnit.Avblock) opts.Append(" AVBLOCK(").Append(Avblock).Append(')');
                    }
                }
                else if (HostType == HostSystem.Cms && Recfm != RecordFormat.Default)
                {
                    if (opts.Length > 0) opts.Append(' ');
                    opts.Append("RECFM ").Append(Recfm == RecordFormat.Fixed ? "F" : "V");
                    if (Lrecl > 0) opts.Append(" LRECL ").Append(Lrecl);
                    if (Blksize > 0) opts.Append(" BLOCK ").Append(Blksize);
                }
            }

            if (!string.IsNullOrWhiteSpace(OtherOptions))
            {
                if (opts.Length > 0) opts.Append(' ');
                opts.Append(OtherOptions.Trim());
            }

            if (opts.Length > 0)
            {
                if (HostType != HostSystem.Tso)
                    cmd.Append(" (").Append(opts);
                else
                    cmd.Append(' ').Append(opts);
            }

            return cmd.ToString().Trim();
        }
    }

    internal interface IFtEngineCallbacks
    {
        FTState CurrentState { get; set; }
        FTConfig Config { get; }
        void OnModeRunning(FTMode mode);
        void OnBytesTransferred(long bytes);
        void OnComplete(string errorOrNull);
        void OnAborted(string error);
        void ScheduleCompletionFallback(string pendingErrorOrNull, int delayMs);
        void CancelCompletionFallback();
        void Send3270Record(byte[] record);
        void SendAidFromFt(byte aid);
    }

    /// <summary>
    /// CUT (Character Unit Transfer) mode IND$FILE handler (ported from FTCut.java).
    /// </summary>
    internal sealed class FTCutHandler
    {
        private const int MaxCutRetries = 5;
        private const string Alphas = " ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789%&_()<+,-./:>?";
        private static readonly int[] Selectors = { 0x5E, 0x7E, 0x5C, 0x7D };

        private static readonly int[][] Quads =
        {
            new[] {
                0x40,0xc1,0xc2,0xc3, 0xc4,0xc5,0xc6,0xc7, 0xc8,0xc9,0xd1,0xd2,
                0xd3,0xd4,0xd5,0xd6, 0xd7,0xd8,0xd9,0xe2, 0xe3,0xe4,0xe5,0xe6,
                0xe7,0xe8,0xe9,0x81, 0x82,0x83,0x84,0x85, 0x86,0x87,0x88,0x89,
                0x91,0x92,0x93,0x94, 0x95,0x96,0x97,0x98, 0x99,0xa2,0xa3,0xa4,
                0xa5,0xa6,0xa7,0xa8, 0xa9,0xf0,0xf1,0xf2, 0xf3,0xf4,0xf5,0xf6,
                0xf7,0xf8,0xf9,0x6c, 0x50,0x6d,0x4d,0x5d, 0x4c,0x4e,0x6b,0x60,
                0x4b,0x61,0x7a,0x6e, 0x6f
            },
            new[] {
                0x20,0x41,0x42,0x43, 0x44,0x45,0x46,0x47, 0x48,0x49,0x4a,0x4b,
                0x4c,0x4d,0x4e,0x4f, 0x50,0x51,0x52,0x53, 0x54,0x55,0x56,0x57,
                0x58,0x59,0x5a,0x61, 0x62,0x63,0x64,0x65, 0x66,0x67,0x68,0x69,
                0x6a,0x6b,0x6c,0x6d, 0x6e,0x6f,0x70,0x71, 0x72,0x73,0x74,0x75,
                0x76,0x77,0x78,0x79, 0x7a,0x30,0x31,0x32, 0x33,0x34,0x35,0x36,
                0x37,0x38,0x39,0x25, 0x26,0x27,0x28,0x29, 0x2a,0x2b,0x2c,0x2d,
                0x2e,0x2f,0x3a,0x3b, 0x3f
            },
            new[] {
                0x00,0x00,0x01,0x02, 0x03,0x04,0x05,0x06, 0x07,0x08,0x09,0x0a,
                0x0b,0x0c,0x0d,0x0e, 0x0f,0x10,0x11,0x12, 0x13,0x14,0x15,0x16,
                0x17,0x18,0x19,0x00, 0x00,0x00,0x00,0x00, 0x00,0x00,0x00,0x00,
                0x00,0x00,0x00,0x00, 0x00,0x00,0x00,0x00, 0x00,0x00,0x00,0x00,
                0x00,0x00,0x00,0x00, 0x00,0x3c,0x3d,0x3e, 0x00,0xfa,0xfb,0xfc,
                0xfd,0xfe,0xff,0x7b, 0x7c,0x7d,0x7e,0x7f, 0x1a,0x1b,0x1c,0x1d,
                0x1e,0x1f,0x00,0x00, 0x00
            },
            new[] {
                0x00,0xa0,0xa1,0xea, 0xeb,0xec,0xed,0xee, 0xef,0xe0,0xe1,0xaa,
                0xab,0xac,0xad,0xae, 0xaf,0xb0,0xb1,0xb2, 0xb3,0xb4,0xb5,0xb6,
                0xb7,0xb8,0xb9,0x80, 0x00,0xca,0xcb,0xcc, 0xcd,0xce,0xcf,0xc0,
                0x00,0x8a,0x8b,0x8c, 0x8d,0x8e,0x8f,0x90, 0x00,0xda,0xdb,0xdc,
                0xdd,0xde,0xdf,0xd0, 0x00,0x00,0x21,0x22, 0x23,0x24,0x5b,0x5c,
                0x00,0x5e,0x5f,0x00, 0x9c,0x9d,0x9e,0x9f, 0xba,0xbb,0xbc,0xbd,
                0xbe,0xbf,0x9a,0x9b, 0x00
            }
        };

        private readonly ScreenBuffer3270 _screen;
        private readonly IFtEngineCallbacks _cb;

        private bool _xferInProgress;
        private long _expandedLength;
        private int _quadrant = -1;
        private bool _cutEof;
        private int _retransmitRetries;
        private int _lastUploadCount;
        private byte _lastUploadSeq;
        private readonly byte[] _lastUploadData = new byte[FTConstants.O_UP_MAX + 10];
        private int _xlateBuffered;
        private int _xlateBufIx;
        private readonly int[] _xlateBuf = new int[32];
        private bool _lastCr;

        private Stream _input;
        private Stream _output;

        public FTCutHandler(ScreenBuffer3270 screen, IFtEngineCallbacks cb)
        {
            _screen = screen;
            _cb = cb;
        }

        public void InitTransfer(string localPath)
        {
            Cleanup();
            _xferInProgress = false;
            _expandedLength = 0;
            _quadrant = -1;
            _xlateBuffered = 0;
            _xlateBufIx = 0;
            _cutEof = false;
            _lastCr = false;
            _retransmitRetries = 0;
            _lastUploadCount = 0;

            var cfg = _cb.Config;
            if (cfg.IsReceive)
            {
                var dir = Path.GetDirectoryName(localPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                _output = new FileStream(localPath, cfg.IsAppend ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read);
            }
            else
            {
                _input = new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            }
        }

        public void Cleanup()
        {
            _xferInProgress = false;
            try { _input?.Dispose(); } catch { }
            try { _output?.Dispose(); } catch { }
            _input = null;
            _output = null;
        }

        public void ProcessScreenUpdate()
        {
            if (_cb.CurrentState == FTState.None)
                return;

            byte sfAttr = _screen.GetCellFieldAttr(FTConstants.O_SF);
            bool isSkip = (sfAttr & DS3270Constants.FA_PROTECT) != 0 && (sfAttr & DS3270Constants.FA_NUMERIC) != 0;
            if (sfAttr == 0 || !isSkip)
            {
                if (_xferInProgress)
                {
                    _xferInProgress = false;
                    string err = ScanScreenForErrors() ?? "Host aborted transfer.";
                    _cb.OnAborted(err);
                }
                else if (_cb.CurrentState == FTState.AwaitAck)
                {
                    string err = ScanScreenForErrors();
                    if (err != null)
                        _cb.OnAborted(err);
                }
                return;
            }

            byte frameType = _screen.GetCellEbcdic(FTConstants.O_FRAME_TYPE);
            switch (frameType)
            {
                case FTConstants.FT_CONTROL_CODE:
                    CutControlCode();
                    break;
                case FTConstants.FT_DATA_REQUEST:
                    CutDataRequest();
                    break;
                case FTConstants.FT_RETRANSMIT:
                    CutRetransmit();
                    break;
                case FTConstants.FT_DATA:
                    CutData();
                    break;
            }
        }

        private string ScanScreenForErrors()
        {
            string text = _screen.ExtractScreenText();
            var lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            string[] prefixes = { "IKJ", "DMS", "DFH", "TRANS", "NOT FOUND", "ERROR", "REJECTED", "INVALID", "COMMAND NOT FOUND", "FILE NOT FOUND" };
            foreach (var raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                // Ignore our own echoed IND$FILE command line
                if (line.IndexOf("IND$FILE", StringComparison.OrdinalIgnoreCase) >= 0 && line.IndexOf("IKJ", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                foreach (var p in prefixes)
                {
                    if (line.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0)
                        return line;
                }
            }
            return null;
        }

        private void CutControlCode()
        {
            int code = (_screen.GetCellEbcdic(FTConstants.O_CC_STATUS_CODE) << 8) |
                        _screen.GetCellEbcdic(FTConstants.O_CC_STATUS_CODE + 1);

            switch (code)
            {
                case FTConstants.SC_HOST_ACK:
                    _xferInProgress = true;
                    _expandedLength = 0;
                    _quadrant = -1;
                    _xlateBuffered = 0;
                    _xlateBufIx = 0;
                    _cutEof = false;
                    _cb.OnModeRunning(FTMode.Cut);
                    _cb.SendAidFromFt(DS3270Constants.AID_ENTER);
                    break;

                case FTConstants.SC_XFER_COMPLETE:
                    _xferInProgress = false;
                    _cb.SendAidFromFt(DS3270Constants.AID_ENTER);
                    _cb.OnComplete(null);
                    break;

                case FTConstants.SC_ABORT_FILE:
                case FTConstants.SC_ABORT_XMIT:
                    _xferInProgress = false;
                    _cb.SendAidFromFt(DS3270Constants.AID_ENTER);
                    string msg = ExtractHostMessage();
                    _cb.OnAborted(msg);
                    break;

                default:
                    CutAbort("Unknown CUT control code", FTConstants.SC_ABORT_XMIT);
                    break;
            }
        }

        private string ExtractHostMessage()
        {
            var sb = new StringBuilder(80);
            for (int i = 0; i < 80; i++)
            {
                byte ebc = _screen.GetCellEbcdic(FTConstants.O_CC_MESSAGE + i);
                if (ebc != 0)
                    sb.Append(EbcdicConverter.EbcdicByteToUnicode(ebc));
            }
            string msg = sb.ToString().TrimEnd();
            if (msg.EndsWith("$")) msg = msg.Substring(0, msg.Length - 1).TrimEnd();
            return string.IsNullOrEmpty(msg) ? (ScanScreenForErrors() ?? "Host cancelled transfer") : msg;
        }

        private void CutDataRequest()
        {
            byte seqEbc = _screen.GetCellEbcdic(FTConstants.O_DR_FRAME_SEQ);
            if (_cb.CurrentState == FTState.AbortWait)
            {
                CutAbort("Transfer cancelled by user", FTConstants.SC_ABORT_FILE);
                return;
            }

            var cfg = _cb.Config;
            int count = 0;
            try
            {
                while (count < FTConstants.O_UP_MAX && !_cutEof)
                {
                    int c = XlateGetc(cfg);
                    if (c == -1) { _cutEof = true; break; }
                    _screen.SetCellEbcdicRaw(FTConstants.O_UP_DATA + count, (byte)c);
                    count++;
                }
            }
            catch (Exception ex)
            {
                CutAbort("Read error: " + ex.Message, FTConstants.SC_ABORT_FILE);
                return;
            }

            if (count == 0 && _cutEof)
            {
                _screen.SetCellEbcdicRaw(FTConstants.O_UP_DATA, FTConstants.EOF_DATA1);
                _screen.SetCellEbcdicRaw(FTConstants.O_UP_DATA + 1, FTConstants.EOF_DATA2);
                count = 2;
            }

            _screen.SetCellEbcdicRaw(FTConstants.O_UP_FRAME_SEQ, seqEbc);
            int cs = 0;
            for (int i = 0; i < count; i++)
            {
                byte val = _screen.GetCellEbcdic(FTConstants.O_UP_DATA + i);
                cs ^= val;
                _lastUploadData[i] = val;
            }
            _lastUploadCount = count;
            _lastUploadSeq = seqEbc;

            _screen.SetCellEbcdicRaw(FTConstants.O_UP_CSUM, FTConstants.To6(cs & 0x3F));
            _screen.SetCellEbcdicRaw(FTConstants.O_UP_LEN, FTConstants.To6((count >> 6) & 0x3F));
            _screen.SetCellEbcdicRaw(FTConstants.O_UP_LEN + 1, FTConstants.To6(count & 0x3F));

            byte attr = _screen.GetCellFieldAttr(FTConstants.O_DR_SF);
            attr = (byte)((attr & ~DS3270Constants.FA_INTENSITY) | DS3270Constants.FA_INT_ZERO_NSEL | DS3270Constants.FA_MODIFY);
            _screen.SetCellFieldAttrRaw(FTConstants.O_DR_SF, attr);

            _expandedLength += count;
            _cb.OnBytesTransferred(_expandedLength);
            _cb.SendAidFromFt(DS3270Constants.AID_ENTER);
        }

        private void CutData()
        {
            if (_cb.CurrentState == FTState.AbortWait)
            {
                CutAbort("Transfer cancelled by user", FTConstants.SC_ABORT_FILE);
                return;
            }

            int rawLength = (FTConstants.From6(_screen.GetCellEbcdic(FTConstants.O_DT_LEN)) << 6) |
                             FTConstants.From6(_screen.GetCellEbcdic(FTConstants.O_DT_LEN + 1));

            if (rawLength > FTConstants.O_RESPONSE - FTConstants.O_DT_DATA)
            {
                CutAbort("Oversized CUT data frame", FTConstants.SC_ABORT_XMIT);
                return;
            }

            var rawData = new byte[rawLength];
            for (int i = 0; i < rawLength; i++)
                rawData[i] = _screen.GetCellEbcdic(FTConstants.O_DT_DATA + i);

            if (rawLength == 2 && rawData[0] == FTConstants.EOF_DATA1 && rawData[1] == FTConstants.EOF_DATA2)
            {
                _cb.SendAidFromFt(DS3270Constants.AID_ENTER);
                return;
            }

            try
            {
                byte[] converted = ConvertDownload(rawData, rawLength, _cb.Config);
                if (_output != null && converted.Length > 0)
                {
                    _output.Write(converted, 0, converted.Length);
                    _expandedLength += converted.Length;
                    _cb.OnBytesTransferred(_expandedLength);
                }
                _retransmitRetries = 0;
                _cb.SendAidFromFt(DS3270Constants.AID_ENTER);
            }
            catch (Exception ex)
            {
                CutAbort("Write error: " + ex.Message, FTConstants.SC_ABORT_FILE);
            }
        }

        private void CutRetransmit()
        {
            _retransmitRetries++;
            if (_retransmitRetries > MaxCutRetries)
            {
                CutAbort("Too many retransmission attempts", FTConstants.SC_ABORT_XMIT);
                return;
            }

            if (_cb.Config != null && _cb.Config.IsSend && _lastUploadCount > 0)
            {
                _screen.SetCellEbcdicRaw(FTConstants.O_UP_FRAME_SEQ, _lastUploadSeq);
                int cs = 0;
                for (int i = 0; i < _lastUploadCount; i++)
                {
                    _screen.SetCellEbcdicRaw(FTConstants.O_UP_DATA + i, _lastUploadData[i]);
                    cs ^= _lastUploadData[i];
                }
                _screen.SetCellEbcdicRaw(FTConstants.O_UP_CSUM, FTConstants.To6(cs & 0x3F));
                _screen.SetCellEbcdicRaw(FTConstants.O_UP_LEN, FTConstants.To6((_lastUploadCount >> 6) & 0x3F));
                _screen.SetCellEbcdicRaw(FTConstants.O_UP_LEN + 1, FTConstants.To6(_lastUploadCount & 0x3F));
                byte attr = _screen.GetCellFieldAttr(FTConstants.O_DR_SF);
                attr = (byte)((attr & ~DS3270Constants.FA_INTENSITY) | DS3270Constants.FA_INT_ZERO_NSEL | DS3270Constants.FA_MODIFY);
                _screen.SetCellFieldAttrRaw(FTConstants.O_DR_SF, attr);
                _cb.SendAidFromFt(DS3270Constants.AID_ENTER);
            }
            else
            {
                _cb.SendAidFromFt(FTConstants.ACK_RETRANSMIT);
            }
        }

        private void CutAbort(string message, int reason)
        {
            _screen.SetCellEbcdicRaw(FTConstants.RO_FRAME_TYPE, FTConstants.RFT_CONTROL_CODE);
            _screen.SetCellEbcdicRaw(FTConstants.RO_FRAME_SEQ, _screen.GetCellEbcdic(FTConstants.O_DT_FRAME_SEQ));
            _screen.SetCellEbcdicRaw(FTConstants.RO_REASON_CODE, (byte)((reason >> 8) & 0xFF));
            _screen.SetCellEbcdicRaw(FTConstants.RO_REASON_CODE + 1, (byte)(reason & 0xFF));
            _cb.SendAidFromFt(FTConstants.ACK_ABORT);
            _cb.OnAborted(message);
        }

        private byte[] ConvertDownload(byte[] rawData, int length, FTConfig cfg)
        {
            using var ms = new MemoryStream(length * 2);
            for (int i = 0; i < length; i++)
            {
                int c = rawData[i];
                while (true)
                {
                    if (_quadrant < 0)
                    {
                        for (_quadrant = 0; _quadrant < 4; _quadrant++)
                        {
                            if (c == Selectors[_quadrant]) break;
                        }
                        if (_quadrant >= 4)
                            throw new IOException("CUT quadrant selector not found.");
                        break;
                    }

                    if (c < 0x40 || c > 0xF9)
                        throw new IOException("CUT data byte out of range.");

                    char asciiChar = (char)FTConstants.Ft2Asc[c];
                    int ix = Alphas.IndexOf(asciiChar);
                    if (ix < 0 || (!(_quadrant == 2 && c == 0xC1) && Quads[_quadrant][ix] == 0))
                    {
                        _quadrant = -1;
                        continue;
                    }

                    int decoded = Quads[_quadrant][ix];
                    if (cfg.IsAscii && cfg.IsCrFlag && (decoded == 0x0D || decoded == 0x1A))
                        break;

                    if (!cfg.IsAscii || !cfg.RemapFlag)
                    {
                        ms.WriteByte((byte)decoded);
                        break;
                    }

                    if (decoded == 0x0A)
                    {
                        if (cfg.IsCrFlag) ms.WriteByte((byte)'\r');
                        ms.WriteByte((byte)'\n');
                    }
                    else if (decoded < 0x20 || (decoded >= 0x80 && decoded < 0xA0 && decoded != 0x9F))
                    {
                        ms.WriteByte((byte)decoded);
                    }
                    else
                    {
                        int ebc = FTConstants.Asc2Ft[decoded & 0xFF];
                        char u = EbcdicConverter.EbcdicByteToUnicode((byte)ebc);
                        var bytes = Encoding.UTF8.GetBytes(u.ToString());
                        ms.Write(bytes, 0, bytes.Length);
                    }
                    break;
                }
            }
            return ms.ToArray();
        }

        private int XlateGetc(FTConfig cfg)
        {
            if (_xlateBuffered > 0)
            {
                int r = _xlateBuf[_xlateBufIx++];
                _xlateBuffered--;
                return r;
            }
            if (_input == null) return -1;
            int c = _input.ReadByte();
            if (c == -1) return -1;

            int nc = 0;
            var cbuf = new int[4];
            if (cfg.IsAscii)
            {
                if (cfg.IsCrFlag && !_lastCr && c == '\n')
                    nc += UploadConvert('\r', cbuf, nc, cfg);
                _lastCr = (c == '\r');
            }
            nc += UploadConvert(c, cbuf, nc, cfg);
            if (nc > 1)
            {
                for (int i = 1; i < nc; i++)
                    _xlateBuf[_xlateBuffered++] = cbuf[i];
                _xlateBufIx = 0;
            }
            return cbuf[0];
        }

        private int UploadConvert(int localByte, int[] cbuf, int offset, FTConfig cfg)
        {
            if (localByte == 0)
            {
                if (_quadrant != 2)
                {
                    _quadrant = 2;
                    cbuf[offset] = Selectors[_quadrant];
                    cbuf[offset + 1] = 0xC1;
                    return 2;
                }
                cbuf[offset] = 0xC1;
                return 1;
            }

            int pseudo;
            if (!cfg.IsAscii || !cfg.RemapFlag || localByte < 0x20 || (localByte >= 0x80 && localByte < 0x9F))
            {
                pseudo = localByte & 0xFF;
            }
            else if (localByte == 0x9F)
            {
                pseudo = 0xFF;
            }
            else
            {
                int stdEbc = EbcdicConverter.UnicodeCharToEbcdic((char)localByte);
                if (stdEbc < 0) stdEbc = 0x40;
                pseudo = FTConstants.Ft2Asc[stdEbc & 0xFF];
            }

            return StoreUpload(pseudo, cbuf, offset);
        }

        private int StoreUpload(int pseudoByte, int[] obBuf, int offset)
        {
            if (_quadrant >= 0)
            {
                for (int i = 0; i < 77; i++)
                {
                    if (Quads[_quadrant][i] == pseudoByte)
                    {
                        int ebc = EbcdicConverter.UnicodeCharToEbcdic(Alphas[i]);
                        obBuf[offset] = ebc >= 0 ? ebc : 0x40;
                        return 1;
                    }
                }
            }
            int oq = _quadrant;
            for (_quadrant = 0; _quadrant < 4; _quadrant++)
            {
                if (_quadrant == oq) continue;
                for (int i = 0; i < 77; i++)
                {
                    if (Quads[_quadrant][i] == pseudoByte)
                    {
                        int ebc = EbcdicConverter.UnicodeCharToEbcdic(Alphas[i]);
                        obBuf[offset] = Selectors[_quadrant];
                        obBuf[offset + 1] = ebc >= 0 ? ebc : 0x40;
                        return 2;
                    }
                }
            }
            _quadrant = -1;
            obBuf[offset] = 0x6F;
            return 1;
        }
    }

    /// <summary>
    /// DFT (Distributed Function Terminal) Structured-Field 0xD0 IND$FILE handler (ported from FTDft.java).
    /// </summary>
    internal sealed class FTDftHandler
    {
        private readonly IFtEngineCallbacks _cb;

        private long _recnum = 1;
        private bool _dftEof;
        private bool _messageFlag;
        private string _pendingHostError;
        private long _bytesTransferred;
        private int _hostLrecl;
        private string _hostRecfm = "";
        private int _pendingByte = -1;
        private bool _lastCr;
        private byte[] _dftSaveBuf;
        private byte[] _pendingUploadRecord;
        private readonly MemoryStream _downloadRecordBuf = new MemoryStream();

        private Stream _input;
        private Stream _output;

        public FTDftHandler(IFtEngineCallbacks cb)
        {
            _cb = cb;
        }

        public void InitTransfer(string localPath)
        {
            Cleanup();
            _recnum = 1;
            _dftEof = false;
            _messageFlag = false;
            _pendingHostError = null;
            _bytesTransferred = 0;
            _hostLrecl = 0;
            _hostRecfm = "";
            _pendingByte = -1;
            _lastCr = false;
            _dftSaveBuf = null;
            _pendingUploadRecord = null;
            _downloadRecordBuf.SetLength(0);

            var cfg = _cb.Config;
            if (cfg.IsReceive)
            {
                var dir = Path.GetDirectoryName(localPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                _output = new FileStream(localPath, cfg.IsAppend ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read);
            }
            else
            {
                _input = new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            }
        }

        public void Cleanup()
        {
            try { _input?.Dispose(); } catch { }
            try { _output?.Dispose(); } catch { }
            _input = null;
            _output = null;
            _dftSaveBuf = null;
            _pendingUploadRecord = null;
            _downloadRecordBuf.SetLength(0);
        }

        public bool ReadModified()
        {
            if (_dftSaveBuf != null && _dftSaveBuf.Length > 0 && _cb.CurrentState != FTState.None)
            {
                _cb.Send3270Record(_dftSaveBuf);
                return true;
            }
            return false;
        }

        public void ProcessStructuredField(byte[] data, int offset, int length)
        {
            int payloadStart = offset + 3;
            if (payloadStart + 2 > offset + length)
                return;

            int requestCode = (data[payloadStart] << 8) | data[payloadStart + 1];
            int payloadLen = offset + length - payloadStart;

            if ((requestCode & 0xFF) == FTConstants.TR_ERROR_REPLY || IsErrorField(data, payloadStart, payloadLen))
            {
                HandleHostErrorReply(data, payloadStart, payloadLen);
                return;
            }

            switch (requestCode)
            {
                case FTConstants.TR_OPEN_REQ:
                    DftOpenRequest(data, offset, length);
                    break;
                case FTConstants.TR_INSERT_REQ:
                case FTConstants.TR_DATA_INSERT:
                    DftDataInsert(data, payloadStart, payloadLen);
                    break;
                case FTConstants.TR_SET_CUR_REQ:
                    break;
                case FTConstants.TR_GET_REQ:
                    DftGetRequest();
                    break;
                case FTConstants.TR_CLOSE_REQ:
                    DftCloseRequest();
                    break;
                default:
                    DftAbort($"Unknown DFT request 0x{requestCode:X4}", FTConstants.TR_DATA_INSERT);
                    break;
            }
        }

        private static bool IsErrorField(byte[] data, int start, int length)
        {
            int end = Math.Min(start + length, data.Length);
            for (int i = start; i + 3 < end; i++)
            {
                if (((data[i] << 8) | data[i + 1]) == FTConstants.TR_ERROR_HDR)
                    return true;
            }
            return false;
        }

        private void HandleHostErrorReply(byte[] data, int start, int length)
        {
            int end = Math.Min(start + length, data.Length);
            int errCode = 0;
            for (int i = start; i + 3 < end; i++)
            {
                if (((data[i] << 8) | data[i + 1]) == FTConstants.TR_ERROR_HDR)
                {
                    errCode = (data[i + 2] << 8) | data[i + 3];
                    break;
                }
            }

            if (errCode == FTConstants.TR_ERR_GET_PAST_EOF && _cb.CurrentState == FTState.Running)
            {
                _cb.OnComplete(null);
                return;
            }

            string msg = errCode switch
            {
                FTConstants.TR_ERR_OPEN_FAILED => "Host file open failed (dataset/file not found or cannot open).",
                FTConstants.TR_ERR_SEQ_NOT_ALLOWED => "Host transfer sequence violation.",
                FTConstants.TR_ERR_NOT_AUTHORIZED => "Host file access not authorized.",
                FTConstants.TR_ERR_SYNTAX_ERROR => "Host IND$FILE syntax error or invalid options.",
                _ => $"Host DFT transfer error (0x{errCode:X4})."
            };
            DftAbort(msg, FTConstants.TR_DATA_INSERT);
        }

        private static bool ContainsBytes(byte[] data, int start, int end, byte[] pattern)
        {
            int max = Math.Min(end, data.Length) - pattern.Length;
            for (int i = Math.Max(0, start); i <= max; i++)
            {
                bool match = true;
                for (int j = 0; j < pattern.Length; j++)
                {
                    if (data[i + j] != pattern[j]) { match = false; break; }
                }
                if (match) return true;
            }
            return false;
        }

        private void DftOpenRequest(byte[] data, int sfOffset, int sfLength)
        {
            int sfEnd = Math.Min(sfOffset + sfLength, data.Length);
            ParseDdmAttributes(data, sfOffset + 3, sfLength - 3);

            int sfLenVal = (data[sfOffset] << 8) | data[sfOffset + 1];
            string name = "";
            if (sfLenVal == 0x23 && sfOffset + 28 + 7 <= data.Length)
                name = ExtractName(data, sfOffset + 28, 7);
            else if (sfLenVal == 0x29 && sfOffset + 34 + 7 <= data.Length)
                name = ExtractName(data, sfOffset + 34, 7);

            if (ContainsBytes(data, sfOffset, sfEnd, FTConstants.StreamNameFtMsgAscii) ||
                ContainsBytes(data, sfOffset, sfEnd, FTConstants.StreamNameFtMsgEbcdic) ||
                name.IndexOf("MSG", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _messageFlag = true;
                _pendingHostError = null;
                _cb.CancelCompletionFallback();
            }
            else
            {
                _messageFlag = false;
                _pendingHostError = null;
                _cb.OnModeRunning(FTMode.Dft);
            }

            _dftEof = false;
            _recnum = 1;
            _cb.Send3270Record((byte[])FTConstants.RbOpenAck.Clone());
        }

        private void ParseDdmAttributes(byte[] data, int start, int length)
        {
            int end = Math.Min(start + length, data.Length);
            int pos = start + 2;
            while (pos + 3 <= end)
            {
                int attrType = data[pos];
                int attrLen = (data[pos + 1] << 8) | data[pos + 2];
                if (attrLen < 3 || pos + attrLen > end) { pos++; continue; }
                if (attrType == FTConstants.DDM_HDR_LRECL && attrLen >= 5)
                    _hostLrecl = (data[pos + 3] << 8) | data[pos + 4];
                else if (attrType == FTConstants.DDM_HDR_RECFM && attrLen >= 4)
                    _hostRecfm = data[pos + 3] == 1 ? "F" : data[pos + 3] == 2 ? "V" : "U";
                pos += attrLen;
            }
        }

        private static string ExtractName(byte[] data, int start, int maxLen)
        {
            var a = new StringBuilder(maxLen);
            var e = new StringBuilder(maxLen);
            for (int i = 0; i < maxLen && start + i < data.Length; i++)
            {
                byte b = data[start + i];
                if (b == 0) break;
                a.Append((char)b);
                e.Append(EbcdicConverter.EbcdicByteToUnicode(b));
            }
            string sa = a.ToString().Trim();
            string se = e.ToString().Trim();
            if (sa.IndexOf("FT:", StringComparison.OrdinalIgnoreCase) >= 0) return sa;
            if (se.IndexOf("FT:", StringComparison.OrdinalIgnoreCase) >= 0) return se;
            return sa;
        }

        private void DftDataInsert(byte[] data, int offset, int length)
        {
            var cfg = _cb.Config;
            if (!_messageFlag && _cb.CurrentState == FTState.AbortWait)
            {
                DftAbort("Transfer cancelled by user", FTConstants.TR_DATA_INSERT);
                return;
            }

            int pos = offset + 2;
            int end = offset + length;
            bool dataFound = false;

            while (pos < end)
            {
                byte hdr = data[pos];
                if (hdr == FTConstants.TR_BEGIN_DATA)
                {
                    if (pos + 3 > end) break;
                    int dataLen = (data[pos + 1] << 8) | data[pos + 2];
                    int actualLen = dataLen > 5 ? Math.Min(dataLen - 5, end - (pos + 3)) : (end - (pos + 3));
                    pos += 3;

                    if (actualLen > 0 && pos + actualLen <= end)
                    {
                        dataFound = true;
                        if (_messageFlag)
                        {
                            _cb.Send3270Record(FTConstants.CreateDataAck(_recnum++));
                            HandleHostMessage(data, pos, actualLen);
                            return;
                        }
                        try
                        {
                            WriteDownloadData(data, pos, actualLen, cfg);
                            _bytesTransferred += actualLen;
                            _cb.OnBytesTransferred(_bytesTransferred);
                        }
                        catch (Exception ex)
                        {
                            DftAbort("Write error: " + ex.Message, FTConstants.TR_DATA_INSERT);
                            return;
                        }
                    }
                    pos += Math.Max(0, actualLen);
                }
                else if (pos + 1 < end)
                {
                    int hdr16 = (data[pos] << 8) | data[pos + 1];
                    pos += (hdr16 == FTConstants.TR_RECNUM_HDR) ? 6 : 2;
                }
                else
                {
                    pos++;
                }
            }

            if (dataFound)
                _cb.Send3270Record(FTConstants.CreateDataAck(_recnum++));
        }

        private void HandleHostMessage(byte[] data, int offset, int length)
        {
            var a = new StringBuilder(length);
            var e = new StringBuilder(length);
            for (int i = 0; i < length; i++)
            {
                byte b = data[offset + i];
                if (b == 0 || b == (byte)'$') break;
                a.Append((char)b);
                e.Append(EbcdicConverter.EbcdicByteToUnicode(b));
            }
            string ascii = a.ToString().Trim();
            string ebcdic = e.ToString().Trim();
            string msg = (ascii.StartsWith("TRANS", StringComparison.OrdinalIgnoreCase) || ascii.IndexOf("file", StringComparison.OrdinalIgnoreCase) >= 0)
                ? ascii
                : (ebcdic.StartsWith("TRANS", StringComparison.OrdinalIgnoreCase) || ebcdic.IndexOf("file", StringComparison.OrdinalIgnoreCase) >= 0)
                    ? ebcdic
                    : ascii;

            string upper = msg.ToUpperInvariant();
            if (upper.StartsWith("TRANS03") || upper.Contains("COMPLETE") || upper.Contains("TRANSFERRED") || upper.Contains("SUCCESS") || upper.Contains("DFH0500"))
                _pendingHostError = null;
            else if (upper.StartsWith("TRANS") || upper.StartsWith("DFH") || upper.Contains("ERROR") || upper.Contains("FAILED") || upper.Contains("ABORT") || upper.Contains("NOT FOUND"))
                _pendingHostError = string.IsNullOrEmpty(msg) ? "Transfer aborted by host." : msg;
            else
                _pendingHostError = null;

            // Keep DFT active until the host's FT:MSG TR_CLOSE_REQ arrives and is acknowledged
            // with RbCloseAck, so IND$FILE exits cleanly back to READY without extra Enter keys.
            _cb.ScheduleCompletionFallback(_pendingHostError, 2000);
        }

        private void WriteDownloadData(byte[] data, int offset, int length, FTConfig cfg)
        {
            if (_output == null || length <= 0) return;
            if (cfg == null || !cfg.IsAscii)
            {
                _output.Write(data, offset, length);
                return;
            }

            bool isRecfmV = cfg.Recfm == FTConfig.RecordFormat.Variable || string.Equals(_hostRecfm, "V", StringComparison.OrdinalIgnoreCase);
            bool isRecfmF = cfg.Recfm == FTConfig.RecordFormat.Fixed || string.Equals(_hostRecfm, "F", StringComparison.OrdinalIgnoreCase);
            int lrecl = cfg.Lrecl > 0 ? cfg.Lrecl : _hostLrecl;

            if (isRecfmV)
            {
                _downloadRecordBuf.Write(data, offset, length);
                while (_downloadRecordBuf.Length >= 4)
                {
                    var buf = _downloadRecordBuf.ToArray();
                    int rdwLen = (buf[0] << 8) | buf[1];
                    if (rdwLen < 4)
                    {
                        _downloadRecordBuf.SetLength(0);
                        if (buf.Length > 1) _downloadRecordBuf.Write(buf, 1, buf.Length - 1);
                        continue;
                    }
                    if (buf.Length < rdwLen) break;
                    WriteConvertedChunk(buf, 4, rdwLen - 4, cfg);
                    var nl = Encoding.UTF8.GetBytes(Environment.NewLine);
                    _output.Write(nl, 0, nl.Length);
                    _downloadRecordBuf.SetLength(0);
                    if (buf.Length > rdwLen) _downloadRecordBuf.Write(buf, rdwLen, buf.Length - rdwLen);
                }
            }
            else if (isRecfmF && lrecl > 0)
            {
                _downloadRecordBuf.Write(data, offset, length);
                while (_downloadRecordBuf.Length >= lrecl)
                {
                    var buf = _downloadRecordBuf.ToArray();
                    int end = lrecl;
                    while (end > 0)
                    {
                        byte b = buf[end - 1];
                        if (b == 0x20 || b == 0x40 || (cfg.RemapFlag && b == FTConstants.Ft2Asc[0x40])) end--;
                        else break;
                    }
                    WriteConvertedChunk(buf, 0, end, cfg);
                    var nl = Encoding.UTF8.GetBytes(Environment.NewLine);
                    _output.Write(nl, 0, nl.Length);
                    _downloadRecordBuf.SetLength(0);
                    if (buf.Length > lrecl) _downloadRecordBuf.Write(buf, lrecl, buf.Length - lrecl);
                }
            }
            else
            {
                WriteConvertedChunk(data, offset, length, cfg);
            }
        }

        private void FlushRemainingDownload()
        {
            if (_output == null || _downloadRecordBuf.Length == 0) return;
            var rem = _downloadRecordBuf.ToArray();
            _downloadRecordBuf.SetLength(0);
            WriteConvertedChunk(rem, 0, rem.Length, _cb.Config);
            _output.Flush();
        }

        private void WriteConvertedChunk(byte[] data, int offset, int length, FTConfig cfg)
        {
            if (_output == null || length <= 0) return;
            for (int i = 0; i < length; i++)
            {
                int b = data[offset + i];
                if (b == FTConstants.EOF_CTRL_Z || b == FTConstants.EOF_CTRL_D) continue;
                if (cfg != null && cfg.IsCrFlag && b == '\r') continue;
                if (cfg == null || !cfg.RemapFlag)
                {
                    _output.WriteByte((byte)b);
                    continue;
                }

                if (b == '\n')
                {
                    if (cfg.IsCrFlag) _output.WriteByte((byte)'\r');
                    _output.WriteByte((byte)'\n');
                }
                else if (b < 0x20 || (b >= 0x80 && b < 0xA0 && b != 0x9F))
                {
                    _output.WriteByte((byte)b);
                }
                else
                {
                    int ebc = FTConstants.Asc2Ft[b & 0xFF];
                    char ch = EbcdicConverter.EbcdicByteToUnicode((byte)ebc);
                    var bytes = Encoding.UTF8.GetBytes(ch.ToString());
                    _output.Write(bytes, 0, bytes.Length);
                }
            }
        }

        private void DftGetRequest()
        {
            var cfg = _cb.Config;
            if (!_messageFlag && _cb.CurrentState == FTState.AbortWait)
            {
                DftAbort("Transfer cancelled by user", FTConstants.TR_GET_REQ);
                return;
            }

            int mtu = cfg != null ? Math.Clamp(cfg.DftBufferSize, FTConstants.DFT_MIN_BUF, FTConstants.DFT_MAX_BUF) : FTConstants.DFT_BUF;
            int maxBytes = mtu - 27;
            var readBuf = new byte[maxBytes];
            int totalRead = 0;

            bool isRecfmF = (cfg != null && cfg.Recfm == FTConfig.RecordFormat.Fixed) || string.Equals(_hostRecfm, "F", StringComparison.OrdinalIgnoreCase);
            bool isRecfmV = (cfg != null && cfg.Recfm == FTConfig.RecordFormat.Variable) || string.Equals(_hostRecfm, "V", StringComparison.OrdinalIgnoreCase);
            int lrecl = (cfg != null && cfg.Lrecl > 0) ? cfg.Lrecl : _hostLrecl;

            try
            {
                if (cfg != null && cfg.IsAscii && isRecfmF && lrecl > 0)
                {
                    totalRead = ReadFixedRecordUpload(readBuf, maxBytes, lrecl, cfg);
                }
                else if (cfg != null && cfg.IsAscii && isRecfmV)
                {
                    totalRead = ReadVariableRecordUpload(readBuf, maxBytes, cfg);
                }
                else
                {
                    while (!_dftEof && totalRead < maxBytes)
                    {
                        if (cfg != null && cfg.IsAscii)
                        {
                            int b = DftAsciiRead(cfg);
                            if (b == -1) { _dftEof = true; break; }
                            readBuf[totalRead++] = (byte)b;
                        }
                        else
                        {
                            if (_input == null) { _dftEof = true; break; }
                            int n = _input.Read(readBuf, totalRead, maxBytes - totalRead);
                            if (n <= 0) { _dftEof = true; break; }
                            totalRead += n;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DftAbort("Read error: " + ex.Message, FTConstants.TR_GET_REQ);
                return;
            }

            if (totalRead > 0)
            {
                using var ms = new MemoryStream(mtu);
                ms.WriteByte(DS3270Constants.AID_SF);
                ms.WriteByte(0); ms.WriteByte(0); // sfLen placeholder
                ms.WriteByte(FTConstants.SF_TRANSFER_DATA);
                ms.WriteByte((FTConstants.TR_GET_REPLY >> 8) & 0xFF);
                ms.WriteByte(FTConstants.TR_GET_REPLY & 0xFF);

                ms.WriteByte((FTConstants.TR_RECNUM_HDR >> 8) & 0xFF);
                ms.WriteByte(FTConstants.TR_RECNUM_HDR & 0xFF);
                ms.WriteByte((byte)((_recnum >> 24) & 0xFF));
                ms.WriteByte((byte)((_recnum >> 16) & 0xFF));
                ms.WriteByte((byte)((_recnum >> 8) & 0xFF));
                ms.WriteByte((byte)(_recnum & 0xFF));
                _recnum++;

                ms.WriteByte((FTConstants.TR_NOT_COMPRESSED >> 8) & 0xFF);
                ms.WriteByte(FTConstants.TR_NOT_COMPRESSED & 0xFF);

                ms.WriteByte(FTConstants.TR_BEGIN_DATA);
                int dataFieldLen = totalRead + 5;
                ms.WriteByte((byte)((dataFieldLen >> 8) & 0xFF));
                ms.WriteByte((byte)(dataFieldLen & 0xFF));
                ms.Write(readBuf, 0, totalRead);

                var packet = ms.ToArray();
                int sfLen = packet.Length - 1;
                packet[1] = (byte)((sfLen >> 8) & 0xFF);
                packet[2] = (byte)(sfLen & 0xFF);

                _dftSaveBuf = packet;
                _bytesTransferred += totalRead;
                _cb.Send3270Record(packet);
                _cb.OnBytesTransferred(_bytesTransferred);
            }
            else
            {
                _dftEof = true;
                _dftSaveBuf = (byte[])FTConstants.RbGetPastEof.Clone();
                _cb.Send3270Record(_dftSaveBuf);
                _cb.OnBytesTransferred(_bytesTransferred);
            }
        }

        private byte[] ReadNextUploadLineConverted(FTConfig cfg)
        {
            if (_input == null || _dftEof) return null;
            using var lineBytes = new MemoryStream();
            int c;
            bool hasData = false;
            while ((c = _input.ReadByte()) != -1)
            {
                hasData = true;
                if (c == '\r') continue;
                if (c == '\n' || c == FTConstants.EOF_CTRL_Z || c == FTConstants.EOF_CTRL_D) break;
                lineBytes.WriteByte((byte)c);
            }
            if (!hasData && c == -1) return null;

            string lineStr = Encoding.UTF8.GetString(lineBytes.ToArray());
            var outBytes = new byte[lineStr.Length];
            for (int i = 0; i < lineStr.Length; i++)
                outBytes[i] = (byte)ConvertAsciiChar(lineStr[i], cfg);
            return outBytes;
        }

        private int ReadFixedRecordUpload(byte[] outBuf, int maxBytes, int lrecl, FTConfig cfg)
        {
            int totalRead = 0;
            byte pad = (byte)(cfg.RemapFlag ? FTConstants.Ft2Asc[0x40] : 0x20);
            while (totalRead + lrecl <= maxBytes && !_dftEof)
            {
                byte[] rec = _pendingUploadRecord ?? ReadNextUploadLineConverted(cfg);
                _pendingUploadRecord = null;
                if (rec == null) { _dftEof = true; break; }
                if (rec.Length <= lrecl)
                {
                    Array.Copy(rec, 0, outBuf, totalRead, rec.Length);
                    totalRead += rec.Length;
                    for (int p = rec.Length; p < lrecl; p++)
                        outBuf[totalRead++] = pad;
                }
                else
                {
                    Array.Copy(rec, 0, outBuf, totalRead, lrecl);
                    totalRead += lrecl;
                    _pendingUploadRecord = new byte[rec.Length - lrecl];
                    Array.Copy(rec, lrecl, _pendingUploadRecord, 0, _pendingUploadRecord.Length);
                }
            }
            return totalRead;
        }

        private int ReadVariableRecordUpload(byte[] outBuf, int maxBytes, FTConfig cfg)
        {
            int totalRead = 0;
            while (totalRead + 4 < maxBytes && !_dftEof)
            {
                byte[] rec = _pendingUploadRecord ?? ReadNextUploadLineConverted(cfg);
                _pendingUploadRecord = null;
                if (rec == null) { _dftEof = true; break; }
                int needed = rec.Length + 4;
                if (totalRead + needed <= maxBytes)
                {
                    outBuf[totalRead++] = (byte)((needed >> 8) & 0xFF);
                    outBuf[totalRead++] = (byte)(needed & 0xFF);
                    outBuf[totalRead++] = 0;
                    outBuf[totalRead++] = 0;
                    Array.Copy(rec, 0, outBuf, totalRead, rec.Length);
                    totalRead += rec.Length;
                }
                else if (totalRead > 0)
                {
                    _pendingUploadRecord = rec;
                    break;
                }
                else
                {
                    int chunk = maxBytes - 4;
                    int rdw = chunk + 4;
                    outBuf[totalRead++] = (byte)((rdw >> 8) & 0xFF);
                    outBuf[totalRead++] = (byte)(rdw & 0xFF);
                    outBuf[totalRead++] = 0;
                    outBuf[totalRead++] = 0;
                    Array.Copy(rec, 0, outBuf, totalRead, chunk);
                    totalRead += chunk;
                    _pendingUploadRecord = new byte[rec.Length - chunk];
                    Array.Copy(rec, chunk, _pendingUploadRecord, 0, _pendingUploadRecord.Length);
                    break;
                }
            }
            return totalRead;
        }

        private int DftAsciiRead(FTConfig cfg)
        {
            if (_pendingByte != -1)
            {
                int b = _pendingByte;
                _pendingByte = -1;
                return b;
            }
            if (_input == null) return -1;
            int c = _input.ReadByte();
            if (c == -1) return -1;

            if (cfg.IsCrFlag && !_lastCr && c == '\n')
            {
                _lastCr = false;
                _pendingByte = ConvertAsciiChar('\n', cfg);
                return ConvertAsciiChar('\r', cfg);
            }
            _lastCr = (c == '\r');
            return ConvertAsciiChar((char)c, cfg);
        }

        private static int ConvertAsciiChar(char c, FTConfig cfg)
        {
            if (!cfg.RemapFlag)
            {
                int e = EbcdicConverter.UnicodeCharToEbcdic(c);
                return e >= 0 ? e : 0x40;
            }

            int ebc;
            if (c < 0x20 || (c >= 0x80 && c < 0x9F))
                ebc = FTConstants.Asc2Ft[c & 0xFF];
            else if (c == 0x9F)
                ebc = 0xFF;
            else
                ebc = EbcdicConverter.UnicodeCharToEbcdic(c);

            if (ebc < 0) ebc = 0x40;
            return FTConstants.Ft2Asc[ebc & 0xFF];
        }

        private void DftCloseRequest()
        {
            if (!_messageFlag)
            {
                // Closing FT:DATA stream: flush/close local file, acknowledge close, and stay in
                // FTState.Running so we also handle the host's subsequent FT:MSG (TRANS03) stream.
                try { FlushRemainingDownload(); } catch { }
                try { _input?.Dispose(); } catch { }
                try { _output?.Dispose(); } catch { }
                _input = null;
                _output = null;
                _cb.Send3270Record((byte[])FTConstants.RbCloseAck.Clone());
                _cb.ScheduleCompletionFallback(null, 2500);
                return;
            }

            // Closing FT:MSG stream: acknowledge close so host IND$FILE exits cleanly back to READY.
            _cb.CancelCompletionFallback();
            _cb.Send3270Record((byte[])FTConstants.RbCloseAck.Clone());
            if (_cb.CurrentState != FTState.None)
            {
                if (!string.IsNullOrEmpty(_pendingHostError))
                    _cb.OnAborted(_pendingHostError);
                else
                    _cb.OnComplete(null);
            }
        }

        private void DftAbort(string message, int code)
        {
            if (code == FTConstants.TR_OPEN_REQ)
            {
                _cb.Send3270Record((byte[])FTConstants.RbOpenFailed.Clone());
            }
            else
            {
                var pkt = new byte[]
                {
                    DS3270Constants.AID_SF,
                    0x00, 0x09,
                    FTConstants.SF_TRANSFER_DATA,
                    (byte)((code >> 8) & 0xFF),
                    FTConstants.TR_ERROR_REPLY,
                    (byte)((FTConstants.TR_ERROR_HDR >> 8) & 0xFF),
                    (byte)(FTConstants.TR_ERROR_HDR & 0xFF),
                    (byte)((FTConstants.TR_ERR_CMDFAIL >> 8) & 0xFF),
                    (byte)(FTConstants.TR_ERR_CMDFAIL & 0xFF)
                };
                _cb.Send3270Record(pkt);
            }
            _cb.OnAborted(message);
        }
    }

    /// <summary>
    /// High-level IND$FILE coordinator supporting both CUT and DFT (SF 0xD0) modes for J3270Session.
    /// </summary>
    public sealed class FileTransferCoordinator : IFtEngineCallbacks, IDisposable
    {
        private readonly J3270Session _session;
        private readonly FTCutHandler _cut;
        private readonly FTDftHandler _dft;
        private Timer _timeoutTimer;

        public FTState CurrentState { get; set; } = FTState.None;
        public FTMode ActiveMode { get; private set; } = FTMode.Unknown;
        public FTConfig Config { get; private set; }
        public long BytesTransferred { get; private set; }
        public string StatusMessage { get; private set; } = "Idle";
        public bool IsTransferActive => CurrentState != FTState.None;
        public int CompletedTransferRevision { get; private set; }
        public bool LastTransferSucceeded { get; private set; }
        public bool LastTransferWasSend { get; private set; }

        public FileTransferCoordinator(J3270Session session)
        {
            _session = session;
            _cut = new FTCutHandler(session.Screen, this);
            _dft = new FTDftHandler(this);
        }

        public string StartTransfer(FTConfig config)
        {
            if (!_session.IsConnected)
                return "Terminal is not connected to host.";
            if (CurrentState != FTState.None)
                return "A file transfer is already in progress.";
            if (config == null)
                return "Missing transfer configuration.";

            string err = config.Validate();
            if (err != null)
                return err;

            if (config.IsReceive && !config.IsAppend && !config.IsOverwrite && File.Exists(config.LocalFilename))
                return "Local file already exists and Overwrite/Append is not enabled.";

            // Detect whether TSO session is inside an ISPF/RPF panel ("===>") or at native MVS TSO "READY" prompt
            string screenText = _session.Screen.ExtractScreenText();
            bool isIspfPanel = screenText.IndexOf("===>", StringComparison.Ordinal) >= 0;
            string command = config.BuildCommand(isIspfPanel);

            int capacity = _session.Screen.PrimeInputFieldForCommand();
            if (capacity == -1)
                return "Keyboard is locked (X SYSTEM) — wait for host prompt or press Reset.";
            if (capacity < 0)
                return "No unprotected input field on screen — navigate to TSO READY or ISPF command prompt first.";
            if (capacity < command.Length)
                return $"Input field too short for IND$FILE command ({capacity} < {command.Length} chars).";

            Config = config;
            ActiveMode = FTMode.Unknown;
            BytesTransferred = 0;
            CurrentState = FTState.AwaitAck;
            StatusMessage = $"Starting: {command}";

            foreach (char ch in command)
                _session.Screen.TypeAsciiChar(ch);

            StartStartTimeout();
            _session.SendEnter();
            return null;
        }

        public void Cancel()
        {
            if (CurrentState == FTState.Running || CurrentState == FTState.AwaitAck)
            {
                CurrentState = FTState.AbortWait;
                StatusMessage = "Cancelling transfer...";
                _timeoutTimer?.Dispose();
                _timeoutTimer = new Timer(_ =>
                {
                    if (CurrentState != FTState.None)
                        FinishTransfer(false, "Transfer cancelled by user.");
                }, null, 2500, Timeout.Infinite);
            }
            else if (CurrentState != FTState.None)
            {
                FinishTransfer(false, "Transfer cancelled.");
            }
        }

        internal void OnHostStructuredFieldD0(byte[] data, int offset, int length)
        {
            if (CurrentState == FTState.None)
                return;
            _dft.ProcessStructuredField(data, offset, length);
        }

        internal bool TryHandleReadModified() =>
            CurrentState != FTState.None && ActiveMode == FTMode.Dft && _dft.ReadModified();

        internal void OnScreenUpdated()
        {
            if ((ActiveMode == FTMode.Cut || ActiveMode == FTMode.Unknown) &&
                (CurrentState == FTState.AwaitAck || CurrentState == FTState.Running || CurrentState == FTState.AbortWait))
            {
                _cut.ProcessScreenUpdate();
            }
        }

        void IFtEngineCallbacks.OnModeRunning(FTMode mode)
        {
            if (ActiveMode == FTMode.Unknown)
            {
                ActiveMode = mode;
                try
                {
                    if (mode == FTMode.Dft)
                        _dft.InitTransfer(Config.LocalFilename);
                    else
                        _cut.InitTransfer(Config.LocalFilename);
                }
                catch (Exception ex)
                {
                    FinishTransfer(false, "Failed to open local file: " + ex.Message);
                    return;
                }
            }
            _timeoutTimer?.Dispose();
            _timeoutTimer = null;
            CurrentState = FTState.Running;
            StatusMessage = $"{ActiveMode} {(Config.IsReceive ? "downloading" : "uploading")}...";
        }

        void IFtEngineCallbacks.OnBytesTransferred(long bytes)
        {
            BytesTransferred = bytes;
            StatusMessage = $"{ActiveMode} {(Config != null && Config.IsReceive ? "received" : "sent")} {bytes:N0} bytes...";
        }

        void IFtEngineCallbacks.OnComplete(string errorOrNull)
        {
            if (errorOrNull == null)
                FinishTransfer(true, $"IND$FILE complete ({BytesTransferred:N0} bytes {(Config != null && Config.IsReceive ? "downloaded" : "uploaded")} via {ActiveMode}).");
            else
                FinishTransfer(false, errorOrNull);
        }

        void IFtEngineCallbacks.OnAborted(string error)
        {
            FinishTransfer(false, $"IND$FILE aborted: {error}");
        }

        void IFtEngineCallbacks.ScheduleCompletionFallback(string pendingErrorOrNull, int delayMs)
        {
            _timeoutTimer?.Dispose();
            _timeoutTimer = new Timer(_ =>
            {
                if (CurrentState != FTState.None)
                {
                    if (!string.IsNullOrEmpty(pendingErrorOrNull))
                        FinishTransfer(false, $"IND$FILE aborted: {pendingErrorOrNull}");
                    else
                        FinishTransfer(true, $"IND$FILE complete ({BytesTransferred:N0} bytes {(Config != null && Config.IsReceive ? "downloaded" : "uploaded")} via {ActiveMode}).");
                }
            }, null, Math.Max(500, delayMs), Timeout.Infinite);
        }

        void IFtEngineCallbacks.CancelCompletionFallback()
        {
            _timeoutTimer?.Dispose();
            _timeoutTimer = null;
        }

        void IFtEngineCallbacks.Send3270Record(byte[] record) =>
            _session.Send3270RecordInternal(record);

        void IFtEngineCallbacks.SendAidFromFt(byte aid) =>
            _session.SendAid(aid);

        private void StartStartTimeout()
        {
            _timeoutTimer?.Dispose();
            _timeoutTimer = new Timer(_ =>
            {
                if (CurrentState == FTState.AwaitAck)
                    FinishTransfer(false, "IND$FILE timed out waiting for host acknowledgement (30s).");
            }, null, 30000, Timeout.Infinite);
        }

        private void FinishTransfer(bool success, string message)
        {
            _timeoutTimer?.Dispose();
            _timeoutTimer = null;
            var prevState = CurrentState;
            var cfg = Config;
            _cut.Cleanup();
            _dft.Cleanup();

            if (!success && cfg != null && cfg.IsReceive && !cfg.IsAppend &&
                prevState != FTState.None && prevState != FTState.AwaitAck && File.Exists(cfg.LocalFilename))
            {
                try { File.Delete(cfg.LocalFilename); } catch { }
            }

            CurrentState = FTState.None;
            ActiveMode = FTMode.Unknown;
            Config = null;
            _session.Screen.ResetKeyboardLock();
            StatusMessage = message;
            LastTransferSucceeded = success;
            LastTransferWasSend = cfg != null && !cfg.IsReceive;
            CompletedTransferRevision++;
        }

        public void Dispose()
        {
            _timeoutTimer?.Dispose();
            _timeoutTimer = null;
            _cut.Cleanup();
            _dft.Cleanup();
            CurrentState = FTState.None;
        }
    }
}
