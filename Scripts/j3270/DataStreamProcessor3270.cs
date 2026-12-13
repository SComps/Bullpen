// Ported from j3270 / lib3270j (haus.nightmare.lib3270j.datastream.DataStreamProcessor & QueryReplyBuilder)
// Original work released into the public domain under the Unlicense (see LICENSE).

using System;
using System.Collections.Generic;

namespace j3270
{
    /// <summary>
    /// Processes outbound IBM 3270 Data Stream commands, orders, and structured fields
    /// into ScreenBuffer3270 and ProgramSymbolManager, and dispatches 3279/3179G Query Replies.
    /// </summary>
    public class DataStreamProcessor3270
    {
        private readonly ScreenBuffer3270 _screen;
        private readonly Action<byte[]> _sendOutbound;
        private readonly QueryReplyBuilder3270 _queryReplyBuilder;
        private readonly List<byte> _gocaAccumulator = new List<byte>(4096);
        private byte _currentGocaSubtype;

        public ProgramSymbolManager ProgramSymbols { get; }
        public GraphicsPlane GraphicsPlane { get; }
        public GocaDecoder GocaDecoder { get; }
        public FileTransferCoordinator FileTransfer { get; set; }

        public DataStreamProcessor3270(
            ScreenBuffer3270 screen,
            Action<byte[]> sendOutbound,
            ProgramSymbolManager programSymbols = null,
            GraphicsPlane graphicsPlane = null,
            GocaDecoder gocaDecoder = null)
        {
            _screen = screen;
            _sendOutbound = sendOutbound;
            ProgramSymbols = programSymbols ?? new ProgramSymbolManager();
            GraphicsPlane = graphicsPlane ?? new GraphicsPlane(720, 384);
            GraphicsPlane.ProgramSymbols = ProgramSymbols;
            GocaDecoder = gocaDecoder ?? new GocaDecoder(GraphicsPlane, ProgramSymbols);
            _queryReplyBuilder = new QueryReplyBuilder3270(_screen);
        }

        public void ProcessRecord(byte[] data, int offset, int length)
        {
            if (data == null || length <= 0 || offset >= data.Length)
                return;

            byte cmd = data[offset];
            int pos = offset + 1;
            int end = Math.Min(data.Length, offset + length);

            switch (cmd)
            {
                case DS3270Constants.CMD_EW:
                case DS3270Constants.SNA_CMD_EW:
                    lock (_screen.SyncRoot)
                    {
                        _screen.SwitchSize(false);
                        GraphicsPlane.Clear();
                        GocaDecoder.IsGraphicsCursorActive = false;
                        ProcessWrite(data, pos, end);
                    }
                    break;

                case DS3270Constants.CMD_EWA:
                case DS3270Constants.SNA_CMD_EWA:
                    lock (_screen.SyncRoot)
                    {
                        _screen.SwitchSize(true);
                        GraphicsPlane.Clear();
                        GocaDecoder.IsGraphicsCursorActive = false;
                        ProcessWrite(data, pos, end);
                    }
                    break;

                case DS3270Constants.CMD_W:
                case DS3270Constants.SNA_CMD_W:
                    ProcessWrite(data, pos, end);
                    break;

                case DS3270Constants.CMD_EAU:
                case DS3270Constants.SNA_CMD_EAU:
                    _screen.EraseAllUnprotected();
                    _screen.KeyboardLocked = false;
                    break;

                case DS3270Constants.CMD_RB:
                case DS3270Constants.SNA_CMD_RB:
                    {
                        byte aid = _screen.LastAid != 0 ? _screen.LastAid : DS3270Constants.AID_NO;
                        _screen.LastAid = DS3270Constants.AID_NO;
                        _sendOutbound?.Invoke(_screen.BuildReadBuffer(aid));
                    }
                    break;

                case DS3270Constants.CMD_RM:
                case DS3270Constants.SNA_CMD_RM:
                    {
                        if (FileTransfer != null && FileTransfer.TryHandleReadModified())
                            break;
                        byte aid = _screen.LastAid != 0 ? _screen.LastAid : DS3270Constants.AID_NO;
                        _screen.LastAid = DS3270Constants.AID_NO;
                        _sendOutbound?.Invoke(_screen.BuildReadModified(aid, false));
                    }
                    break;

                case DS3270Constants.CMD_RMA:
                case DS3270Constants.SNA_CMD_RMA:
                    {
                        if (FileTransfer != null && FileTransfer.TryHandleReadModified())
                            break;
                        byte aid = _screen.LastAid != 0 ? _screen.LastAid : DS3270Constants.AID_NO;
                        _screen.LastAid = DS3270Constants.AID_NO;
                        _sendOutbound?.Invoke(_screen.BuildReadModified(aid, true));
                    }
                    break;

                case DS3270Constants.CMD_WSF:
                case DS3270Constants.SNA_CMD_WSF:
                    ProcessWriteStructuredField(data, pos, end);
                    break;

                case DS3270Constants.CMD_NOP:
                    break;
            }
        }

        private void ProcessWrite(byte[] data, int pos, int end)
        {
            if (pos >= end)
                return;

            byte wcc = data[pos++];

            lock (_screen.SyncRoot)
            {
                if ((wcc & DS3270Constants.WCC_RESET_MDT) != 0)
                    _screen.ResetAllMdt();

                byte curFg = 0;
                byte curBg = 0;
                byte curHl = 0;
                byte curCs = 0;
                byte curOl = 0;
                byte curTr = 0;

                while (pos < end)
                {
                    byte b = data[pos++];
                    switch (b)
                    {
                        case DS3270Constants.ORDER_SBA:
                            if (pos + 1 < end)
                            {
                                _screen.BufferPos = DecodeBufferAddressWithAutoPromote(data[pos], data[pos + 1]);
                                pos += 2;
                            }
                            break;

                        case DS3270Constants.ORDER_SF:
                            if (pos < end)
                            {
                                byte fa = data[pos++];
                                _screen.SetFieldStart(_screen.BufferPos, fa, 0, 0, 0, 0, 0, 0);
                                _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                                curFg = 0; curBg = 0; curHl = 0; curCs = 0; curOl = 0; curTr = 0;
                            }
                            break;

                        case DS3270Constants.ORDER_SFE:
                            if (pos < end)
                            {
                                int pairCount = data[pos++];
                                byte fa = 0, fg = 0, bg = 0, hl = 0, cs = 0, ol = 0, tr = 0;
                                for (int i = 0; i < pairCount && pos + 1 < end; i++)
                                {
                                    byte type = data[pos++];
                                    byte val = data[pos++];
                                    if (type == DS3270Constants.XA_3270) fa = val;
                                    else if (type == DS3270Constants.XA_FOREGROUND) fg = val;
                                    else if (type == DS3270Constants.XA_BACKGROUND) bg = val;
                                    else if (type == DS3270Constants.XA_HIGHLIGHTING) hl = MapHighlightValue(val);
                                    else if (type == DS3270Constants.XA_CHARSET) cs = val;
                                    else if (type == DS3270Constants.XA_OUTLINING) ol = val;
                                    else if (type == DS3270Constants.XA_TRANSPARENCY) tr = val;
                                }
                                _screen.SetFieldStart(_screen.BufferPos, fa, fg, bg, hl, cs, ol, tr);
                                _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                                curFg = 0; curBg = 0; curHl = 0; curCs = 0; curOl = 0; curTr = 0;
                            }
                            break;

                        case DS3270Constants.ORDER_SA:
                            if (pos + 1 < end)
                            {
                                byte type = data[pos++];
                                byte val = data[pos++];
                                if (type == DS3270Constants.XA_ALL) { curFg = 0; curBg = 0; curHl = 0; curCs = 0; curOl = 0; curTr = 0; }
                                else if (type == DS3270Constants.XA_FOREGROUND) curFg = val;
                                else if (type == DS3270Constants.XA_BACKGROUND) curBg = val;
                                else if (type == DS3270Constants.XA_HIGHLIGHTING) curHl = MapHighlightValue(val);
                                else if (type == DS3270Constants.XA_CHARSET) curCs = val;
                                else if (type == DS3270Constants.XA_OUTLINING) curOl = val;
                                else if (type == DS3270Constants.XA_TRANSPARENCY) curTr = val;
                            }
                            break;

                        case DS3270Constants.ORDER_MF:
                            if (pos < end)
                            {
                                int pairCount = data[pos++];
                                var existing = _screen.GetCellUnsafe(_screen.BufferPos);
                                byte fa = existing.FieldAttribute;
                                byte fg = existing.ForegroundColor;
                                byte bg = existing.BackgroundColor;
                                byte hl = existing.Highlighting;
                                byte cs = existing.CharSet;
                                byte ol = existing.Outlining;
                                byte tr = existing.Transparency;
                                for (int i = 0; i < pairCount && pos + 1 < end; i++)
                                {
                                    byte type = data[pos++];
                                    byte val = data[pos++];
                                    if (type == DS3270Constants.XA_3270) fa = val;
                                    else if (type == DS3270Constants.XA_FOREGROUND) fg = val;
                                    else if (type == DS3270Constants.XA_BACKGROUND) bg = val;
                                    else if (type == DS3270Constants.XA_HIGHLIGHTING) hl = MapHighlightValue(val);
                                    else if (type == DS3270Constants.XA_CHARSET) cs = val;
                                    else if (type == DS3270Constants.XA_OUTLINING) ol = val;
                                    else if (type == DS3270Constants.XA_TRANSPARENCY) tr = val;
                                }
                                if (existing.IsFieldStart)
                                    _screen.SetFieldStart(_screen.BufferPos, fa, fg, bg, hl, cs, ol, tr);
                                _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                            }
                            break;

                        case DS3270Constants.ORDER_IC:
                            _screen.CursorPos = _screen.BufferPos;
                            break;

                        case DS3270Constants.ORDER_PT:
                            {
                                int next = _screen.FindNextUnprotectedUnsafe(_screen.BufferPos);
                                if (next >= 0) _screen.BufferPos = next;
                            }
                            break;

                        case DS3270Constants.ORDER_RA:
                            if (pos + 2 < end)
                            {
                                int target = DecodeBufferAddressWithAutoPromote(data[pos], data[pos + 1]);
                                pos += 2;
                                byte repChar = data[pos++];
                                byte repCs = curCs;
                                if (repChar == DS3270Constants.ORDER_GE && pos < end)
                                {
                                    repChar = data[pos++];
                                    repCs = DS3270Constants.CS_APL_GE;
                                }

                                int safety = _screen.Length;
                                do
                                {
                                    _screen.SetChar(_screen.BufferPos, repChar, curFg, curBg, curHl, repCs, curOl, curTr);
                                    _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                                }
                                while (_screen.BufferPos != target && --safety > 0);
                            }
                            break;

                        case DS3270Constants.ORDER_EUA:
                            if (pos + 1 < end)
                            {
                                int target = DecodeBufferAddressWithAutoPromote(data[pos], data[pos + 1]);
                                pos += 2;
                                int safety = _screen.Length;
                                do
                                {
                                    if (!_screen.IsProtectedUnsafe(_screen.BufferPos))
                                        _screen.SetChar(_screen.BufferPos, 0x00, 0, 0, 0, 0, 0, 0);
                                    _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                                }
                                while (_screen.BufferPos != target && --safety > 0);
                            }
                            break;

                        case DS3270Constants.ORDER_GE:
                            if (pos < end)
                            {
                                byte gc = data[pos++];
                                _screen.SetChar(_screen.BufferPos, gc, curFg, curBg, curHl, DS3270Constants.CS_APL_GE, curOl, curTr);
                                _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                            }
                            break;

                        default:
                            _screen.SetChar(_screen.BufferPos, b, curFg, curBg, curHl, curCs, curOl, curTr);
                            _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                            break;
                    }
                }

                if ((wcc & DS3270Constants.WCC_KEYBOARD_RESTORE) != 0)
                    _screen.KeyboardLocked = false;

                _screen.Touch();
            }

            FileTransfer?.OnScreenUpdated();
        }

        private int DecodeBufferAddressWithAutoPromote(byte b1, byte b2)
        {
            int raw = DS3270Constants.DecodeBufferAddress(b1, b2, 0);
            if (!_screen.IsAlternateSize)
            {
                int altLen = _screen.AlternateRows * _screen.AlternateCols;
                if (altLen > _screen.Length && raw >= _screen.Length && raw < altLen)
                    _screen.PromoteToAlternatePreserveContent();
            }
            return _screen.Length > 0 ? (raw % _screen.Length) : raw;
        }

        private static byte MapHighlightValue(byte val)
        {
            switch (val)
            {
                case DS3270Constants.XAH_BLINK: return DS3270Constants.GR_BLINK;
                case DS3270Constants.XAH_REVERSE: return DS3270Constants.GR_REVERSE;
                case DS3270Constants.XAH_UNDERSCORE: return DS3270Constants.GR_UNDERLINE;
                case DS3270Constants.XAH_INTENSIFY: return DS3270Constants.GR_INTENSIFY;
                default: return 0;
            }
        }

        private void ProcessWriteStructuredField(byte[] data, int pos, int end)
        {
            while (pos + 2 <= end)
            {
                int sfLen = (data[pos] << 8) | data[pos + 1];
                if (sfLen == 0)
                    sfLen = end - pos;
                if (sfLen < 3 || pos + sfLen > end)
                    break;

                byte sfId = data[pos + 2];
                switch (sfId)
                {
                    case DS3270Constants.SF_READ_PARTITION:
                        ProcessSfReadPartition(data, pos, sfLen);
                        break;

                    case DS3270Constants.SF_ERASE_RESET:
                        {
                            bool alt = sfLen >= 4 && data[pos + 3] == DS3270Constants.SF_ER_ALT;
                            _screen.SwitchSize(alt);
                            GraphicsPlane.Clear();
                            GocaDecoder.ResetDefaults();
                        }
                        break;

                    case DS3270Constants.SF_SET_REPLY_MODE:
                        if (sfLen >= 5)
                            _screen.ReplyMode = data[pos + 4];
                        break;

                    case DS3270Constants.SF_LOADPS_DIRECT:
                        if (sfLen > 3)
                        {
                            ProgramSymbols.LoadPs(data, pos + 3, sfLen - 3);
                            _screen.Touch();
                        }
                        break;

                    case DS3270Constants.SF_SET_WINDOW:
                        ProcessSfSetWindow(data, pos, sfLen);
                        break;

                    case DS3270Constants.SF_3270_GRAPHICS:
                        if (sfLen > 3)
                        {
                            SyncGraphicsDimensions();
                            GocaDecoder.DecodeStream(data, pos + 3, sfLen - 3);
                            _screen.Touch();
                        }
                        break;

                    case DS3270Constants.SF_DOCUMENT_DATA:
                        if (sfLen > 3)
                        {
                            SyncGraphicsDimensions();
                            GocaDecoder.ProcessProcedureOrders(data, pos + 3, sfLen - 3);
                            _screen.Touch();
                        }
                        break;

                    case DS3270Constants.SF_OBJDATA:
                        if (sfLen > 3)
                        {
                            SyncGraphicsDimensions();
                            GocaDecoder.DecodeStream(data, pos + 3, sfLen - 3);
                            _screen.Touch();
                        }
                        break;

                    case DS3270Constants.SF_OUTBOUND_DS:
                        if (sfLen > 4)
                            ProcessRecord(data, pos + 4, sfLen - 4);
                        break;

                    case DS3270Constants.SF_TRANSFER_DATA:
                        FileTransfer?.OnHostStructuredFieldD0(data, pos, sfLen);
                        break;
                }

                pos += sfLen;
            }
        }

        private void SyncGraphicsDimensions()
        {
            GraphicsPlane.SetScreenAndCharDimensions(
                _screen.Cols,
                _screen.Rows,
                QueryReplyBuilder3270.CharWidth,
                QueryReplyBuilder3270.CharHeight);
        }

        private void ProcessSfReadPartition(byte[] data, int offset, int fieldLen)
        {
            if (fieldLen < 5)
                return;

            byte type = data[offset + 4];
            switch (type)
            {
                case DS3270Constants.SF_RP_QUERY:
                    GraphicsPlane.Clear();
                    GocaDecoder.ResetDefaults();
                    _sendOutbound?.Invoke(_queryReplyBuilder.BuildAllQueryReplies());
                    break;

                case DS3270Constants.SF_RP_QLIST:
                    if (fieldLen >= 6)
                    {
                        byte listType = data[offset + 5];
                        if (listType == DS3270Constants.SF_RPQ_ALL)
                        {
                            _sendOutbound?.Invoke(_queryReplyBuilder.BuildCompleteQueryReplies());
                        }
                        else if (listType == DS3270Constants.SF_RPQ_EQUIV)
                        {
                            _sendOutbound?.Invoke(_queryReplyBuilder.BuildAllQueryReplies());
                        }
                        else if (listType == DS3270Constants.SF_RPQ_LIST)
                        {
                            var req = new byte[fieldLen - 6];
                            Array.Copy(data, offset + 6, req, 0, req.Length);
                            _sendOutbound?.Invoke(_queryReplyBuilder.BuildQueryReplies(req));
                        }
                        else
                        {
                            _sendOutbound?.Invoke(_queryReplyBuilder.BuildAllQueryReplies());
                        }
                    }
                    else
                    {
                        _sendOutbound?.Invoke(_queryReplyBuilder.BuildAllQueryReplies());
                    }
                    break;

                case DS3270Constants.CMD_RM:
                case DS3270Constants.SNA_CMD_RM:
                    _sendOutbound?.Invoke(_screen.BuildReadModified(DS3270Constants.AID_QREPLY_RM, false));
                    break;

                case DS3270Constants.CMD_RMA:
                case DS3270Constants.SNA_CMD_RMA:
                    _sendOutbound?.Invoke(_screen.BuildReadModified(DS3270Constants.AID_QREPLY_RM, true));
                    break;

                case DS3270Constants.SNA_CMD_RB:
                    _sendOutbound?.Invoke(_screen.BuildReadBuffer(DS3270Constants.AID_QREPLY_RM));
                    break;
            }
        }

        private void ProcessSfSetWindow(byte[] data, int offset, int fieldLen)
        {
            if (fieldLen < 4)
                return;

            byte subId = data[offset + 3];
            switch (subId)
            {
                case DS3270Constants.SF_LOADPS_SUB:
                    if (fieldLen > 4)
                    {
                        ProgramSymbols.LoadPs(data, offset + 4, fieldLen - 4);
                        _screen.Touch();
                    }
                    break;

                case DS3270Constants.SF_OBJDATA_SUB:
                    GocaDecoder.IsGraphicsCursorActive = true;
                    _screen.Touch();
                    break;

                case DS3270Constants.SF_OBJPICT_SUB:
                case DS3270Constants.SF_OBJCNTL_SUB:
                    {
                        int flags = fieldLen >= 6 ? (data[offset + 5] & 0xC0) : 0xC0;
                        int orderOffset = fieldLen >= 7 ? (offset + 7) : (offset + 4);
                        int orderLen = Math.Max(0, fieldLen - (orderOffset - offset));
                        SyncGraphicsDimensions();

                        if (flags == 0x80) // SPAN_FIRST
                        {
                            _gocaAccumulator.Clear();
                            _currentGocaSubtype = subId;
                            for (int i = 0; i < orderLen; i++)
                                _gocaAccumulator.Add(data[orderOffset + i]);
                        }
                        else if (flags == 0x00) // SPAN_MIDDLE
                        {
                            for (int i = 0; i < orderLen; i++)
                                _gocaAccumulator.Add(data[orderOffset + i]);
                        }
                        else if (flags == 0x40) // SPAN_LAST
                        {
                            for (int i = 0; i < orderLen; i++)
                                _gocaAccumulator.Add(data[orderOffset + i]);
                            var full = _gocaAccumulator.ToArray();
                            _gocaAccumulator.Clear();
                            if (_currentGocaSubtype == DS3270Constants.SF_OBJCNTL_SUB)
                                GocaDecoder.ProcessProcedureOrders(full, 0, full.Length);
                            else
                                GocaDecoder.DecodeStream(full, 0, full.Length);
                            _screen.Touch();
                        }
                        else // SPAN_ONLY (0xC0)
                        {
                            _gocaAccumulator.Clear();
                            if (subId == DS3270Constants.SF_OBJCNTL_SUB)
                                GocaDecoder.ProcessProcedureOrders(data, orderOffset, orderLen);
                            else
                                GocaDecoder.DecodeStream(data, orderOffset, orderLen);
                            _screen.Touch();
                        }
                    }
                    break;

                default:
                    if (fieldLen >= 11)
                    {
                        short xMin = (short)((data[offset + 3] << 8) | data[offset + 4]);
                        short yMin = (short)((data[offset + 5] << 8) | data[offset + 6]);
                        short xMax = (short)((data[offset + 7] << 8) | data[offset + 8]);
                        short yMax = (short)((data[offset + 9] << 8) | data[offset + 10]);
                        GraphicsPlane.SetViewingWindow(xMin, yMin, xMax, yMax);
                    }
                    break;
            }
        }
    }
}
