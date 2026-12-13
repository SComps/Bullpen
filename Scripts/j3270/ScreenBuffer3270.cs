// Ported from j3270 / lib3270j (haus.nightmare.lib3270j.screen.ScreenBuffer & ExtendedAttribute)
// Original work released into the public domain under the Unlicense (see LICENSE).

using System;
using System.Collections.Generic;
using BullPen.Core;

namespace j3270
{
    public struct Cell3270
    {
        public byte EbcdicChar;
        public bool IsFieldStart;
        public byte FieldAttribute;
        public byte ForegroundColor;
        public byte BackgroundColor;
        public byte Highlighting;
        public byte CharSet;
        public byte Outlining;
        public byte Transparency;
    }

    /// <summary>
    /// Thread-safe IBM 3279 screen buffer (24x80 default, dynamically resizable for Models 2-5)
    /// with field attributes, extended colors/highlighting/charset/outlining, and inbound Read formatting.
    /// </summary>
    public class ScreenBuffer3270
    {
        public int Rows { get; private set; }
        public int Cols { get; private set; }
        public int DefaultRows { get; } = 24;
        public int DefaultCols { get; } = 80;
        public int AlternateRows { get; private set; }
        public int AlternateCols { get; private set; }
        public bool IsAlternateSize { get; private set; }
        public int Length => Rows * Cols;

        public int CursorPos { get; set; }
        public int BufferPos { get; set; }
        public bool KeyboardLocked { get; set; }
        public bool InsertMode { get; set; }
        public byte LastAid { get; set; } = DS3270Constants.AID_NO;
        public byte ReplyMode { get; set; } = DS3270Constants.SF_SRM_FIELD;
        public int Version { get; private set; }

        private Cell3270[] _cells;
        private readonly object _sync = new object();

        public ScreenBuffer3270(int rows = 24, int cols = 80)
        {
            AlternateRows = rows;
            AlternateCols = cols;
            Rows = rows;
            Cols = cols;
            IsAlternateSize = (rows != DefaultRows || cols != DefaultCols);
            _cells = new Cell3270[rows * cols];
        }

        public void SetAlternateDimensions(int altRows, int altCols)
        {
            lock (_sync)
            {
                AlternateRows = Math.Max(24, altRows);
                AlternateCols = Math.Max(80, altCols);
            }
        }

        public void SwitchSize(bool useAlternate)
        {
            lock (_sync)
            {
                int targetRows = useAlternate ? AlternateRows : DefaultRows;
                int targetCols = useAlternate ? AlternateCols : DefaultCols;
                IsAlternateSize = useAlternate && (targetRows != DefaultRows || targetCols != DefaultCols);
                if (Rows != targetRows || Cols != targetCols)
                {
                    Rows = targetRows;
                    Cols = targetCols;
                    _cells = new Cell3270[Rows * Cols];
                }
                else
                {
                    Array.Clear(_cells, 0, _cells.Length);
                }
                CursorPos = 0;
                BufferPos = 0;
                InsertMode = false;
                ReplyMode = DS3270Constants.SF_SRM_FIELD;
                Version++;
            }
        }

        /// <summary>
        /// Promotes the active screen buffer from default (24x80) to its negotiated alternate
        /// geometry (Model 3/4/5) while preserving existing cell content row-by-row.
        /// Used when a host writes alternate-size addresses without a preceding EWA command.
        /// </summary>
        public void PromoteToAlternatePreserveContent()
        {
            lock (_sync)
            {
                if (IsAlternateSize || (AlternateRows == Rows && AlternateCols == Cols))
                    return;

                int oldRows = Rows;
                int oldCols = Cols;
                var oldCells = _cells;

                Rows = AlternateRows;
                Cols = AlternateCols;
                IsAlternateSize = (Rows != DefaultRows || Cols != DefaultCols);
                _cells = new Cell3270[Rows * Cols];

                int copyRows = Math.Min(oldRows, Rows);
                int copyCols = Math.Min(oldCols, Cols);
                for (int r = 0; r < copyRows; r++)
                {
                    Array.Copy(oldCells, r * oldCols, _cells, r * Cols, copyCols);
                }

                if (CursorPos >= 0 && CursorPos < oldCells.Length)
                {
                    int cr = CursorPos / oldCols;
                    int cc = CursorPos % oldCols;
                    CursorPos = Math.Min(cr, Rows - 1) * Cols + Math.Min(cc, Cols - 1);
                }
                else
                {
                    CursorPos = 0;
                }

                Version++;
            }
        }

        public object SyncRoot => _sync;

        public void Touch()
        {
            Version++;
        }

        public void Clear()
        {
            lock (_sync)
            {
                Array.Clear(_cells, 0, _cells.Length);
                CursorPos = 0;
                BufferPos = 0;
                InsertMode = false;
                ReplyMode = DS3270Constants.SF_SRM_FIELD;
                Version++;
            }
        }

        public Cell3270 GetCellUnsafe(int pos) => _cells[Wrap(pos)];

        public void SetChar(int pos, byte ebcdic, byte fg = 0, byte bg = 0, byte hl = 0, byte cs = 0, byte ol = 0, byte tr = 0)
        {
            int p = Wrap(pos);
            _cells[p].IsFieldStart = false;
            _cells[p].FieldAttribute = 0;
            _cells[p].EbcdicChar = ebcdic;
            _cells[p].ForegroundColor = fg;
            _cells[p].BackgroundColor = bg;
            _cells[p].Highlighting = hl;
            _cells[p].CharSet = cs;
            _cells[p].Outlining = ol;
            _cells[p].Transparency = tr;
        }

        public void SetFieldStart(int pos, byte fa, byte fg = 0, byte bg = 0, byte hl = 0, byte cs = 0, byte ol = 0, byte tr = 0)
        {
            int p = Wrap(pos);
            _cells[p].IsFieldStart = true;
            _cells[p].FieldAttribute = fa;
            _cells[p].EbcdicChar = 0x00;
            _cells[p].ForegroundColor = fg;
            _cells[p].BackgroundColor = bg;
            _cells[p].Highlighting = hl;
            _cells[p].CharSet = cs;
            _cells[p].Outlining = ol;
            _cells[p].Transparency = tr;
        }

        public void ResetAllMdt()
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                if (_cells[i].IsFieldStart)
                    _cells[i].FieldAttribute = (byte)(_cells[i].FieldAttribute & ~DS3270Constants.FA_MODIFY);
            }
        }

        public void EraseAllUnprotected()
        {
            int firstUnprot = -1;
            for (int i = 0; i < _cells.Length; i++)
            {
                if (_cells[i].IsFieldStart)
                {
                    if (!DS3270Constants.FaIsProtected(_cells[i].FieldAttribute))
                    {
                        _cells[i].FieldAttribute = (byte)(_cells[i].FieldAttribute & ~DS3270Constants.FA_MODIFY);
                        if (firstUnprot < 0)
                            firstUnprot = Wrap(i + 1);
                    }
                }
                else
                {
                    int fs = FindFieldStartUnsafe(i);
                    if (fs < 0 || !DS3270Constants.FaIsProtected(_cells[fs].FieldAttribute))
                        _cells[i].EbcdicChar = 0x00;
                }
            }
            if (firstUnprot >= 0)
                CursorPos = firstUnprot;
            Version++;
        }

        public int FindFieldStartUnsafe(int pos)
        {
            int p = Wrap(pos);
            for (int step = 0; step < _cells.Length; step++)
            {
                if (_cells[p].IsFieldStart)
                    return p;
                p = (p - 1 + _cells.Length) % _cells.Length;
            }
            return -1;
        }

        public bool IsProtectedUnsafe(int pos)
        {
            int p = Wrap(pos);
            if (_cells[p].IsFieldStart)
                return true;
            int fs = FindFieldStartUnsafe(p);
            return fs >= 0 && DS3270Constants.FaIsProtected(_cells[fs].FieldAttribute);
        }

        public bool TypeAsciiChar(char ch)
        {
            lock (_sync)
            {
                if (KeyboardLocked)
                    return false;

                if (IsProtectedUnsafe(CursorPos))
                {
                    int next = FindNextUnprotectedUnsafe(CursorPos);
                    if (next < 0)
                        return false;
                    CursorPos = next;
                }

                int fs = FindFieldStartUnsafe(CursorPos);

                if (InsertMode)
                {
                    // Authentic 3270 Insert Mode: shift characters right within the current unprotected field
                    // up to the first null (0x00), or drop a trailing space (0x40) at the end of the field
                    // (for ISPF/RPF space-padded editor lines). If the field is completely full, inhibit input.
                    int shiftCount = -1;
                    int fieldEndSteps = 0;
                    for (int step = 0; step < _cells.Length; step++)
                    {
                        int p = Wrap(CursorPos + step);
                        if (step > 0 && (_cells[p].IsFieldStart || p == fs))
                            break;

                        fieldEndSteps = step;
                        if (_cells[p].EbcdicChar == 0x00)
                        {
                            shiftCount = step;
                            break;
                        }
                    }

                    if (shiftCount < 0)
                    {
                        int endPos = Wrap(CursorPos + fieldEndSteps);
                        if (_cells[endPos].EbcdicChar == 0x40)
                            shiftCount = fieldEndSteps;
                        else
                            return false; // Field full — 3270 insert-inhibit
                    }

                    for (int k = shiftCount; k > 0; k--)
                    {
                        int dst = Wrap(CursorPos + k);
                        int src = Wrap(CursorPos + k - 1);
                        _cells[dst].EbcdicChar = _cells[src].EbcdicChar;
                    }
                }

                if (fs >= 0)
                    _cells[fs].FieldAttribute = (byte)(_cells[fs].FieldAttribute | DS3270Constants.FA_MODIFY);

                var ebcdic = EbcdicConverter.AsciiToEbcdic(ch.ToString());
                _cells[CursorPos].EbcdicChar = ebcdic.Length > 0 ? ebcdic[0] : (byte)0x40;
                CursorPos = Wrap(CursorPos + 1);

                // Auto-skip if cursor landed on a field start
                if (_cells[CursorPos].IsFieldStart)
                {
                    int next = FindNextUnprotectedUnsafe(CursorPos);
                    if (next >= 0)
                        CursorPos = next;
                }

                Version++;
                return true;
            }
        }

        public void Backspace()
        {
            lock (_sync)
            {
                if (KeyboardLocked) return;
                int prev = Wrap(CursorPos - 1);
                if (IsProtectedUnsafe(prev)) return;
                CursorPos = prev;
                _cells[CursorPos].EbcdicChar = 0x00;
                int fs = FindFieldStartUnsafe(CursorPos);
                if (fs >= 0)
                    _cells[fs].FieldAttribute = (byte)(_cells[fs].FieldAttribute | DS3270Constants.FA_MODIFY);
                Version++;
            }
        }

        public void TabNext()
        {
            lock (_sync)
            {
                int next = FindNextUnprotectedUnsafe(CursorPos);
                if (next >= 0)
                {
                    CursorPos = next;
                    Version++;
                }
            }
        }

        public void MoveCursor(int dRow, int dCol)
        {
            lock (_sync)
            {
                int r = (CursorPos / Cols + dRow + Rows) % Rows;
                int c = (CursorPos % Cols + dCol + Cols) % Cols;
                CursorPos = r * Cols + c;
                Version++;
            }
        }

        public void ResetKeyboardLock()
        {
            lock (_sync)
            {
                KeyboardLocked = false;
                InsertMode = false;
                Version++;
            }
        }

        public void ToggleInsertMode()
        {
            lock (_sync)
            {
                if (KeyboardLocked)
                    return;
                InsertMode = !InsertMode;
                Version++;
            }
        }

        public void Home()
        {
            lock (_sync)
            {
                int first = FindNextUnprotectedUnsafe(_cells.Length - 1);
                CursorPos = first >= 0 ? first : 0;
                Version++;
            }
        }

        public void BackTab()
        {
            lock (_sync)
            {
                int p = Wrap(CursorPos - 1);
                int curFs = FindFieldStartUnsafe(p);
                int searchFrom = curFs >= 0 ? Wrap(curFs - 1) : p;
                for (int step = 0; step < _cells.Length; step++)
                {
                    int idx = Wrap(searchFrom - step);
                    if (_cells[idx].IsFieldStart && !DS3270Constants.FaIsProtected(_cells[idx].FieldAttribute))
                    {
                        CursorPos = Wrap(idx + 1);
                        Version++;
                        return;
                    }
                }
            }
        }

        public void EraseEof()
        {
            lock (_sync)
            {
                if (KeyboardLocked || IsProtectedUnsafe(CursorPos))
                    return;
                int fs = FindFieldStartUnsafe(CursorPos);
                if (fs >= 0)
                    _cells[fs].FieldAttribute = (byte)(_cells[fs].FieldAttribute | DS3270Constants.FA_MODIFY);

                int p = CursorPos;
                for (int step = 0; step < _cells.Length; step++)
                {
                    if (_cells[p].IsFieldStart)
                        break;
                    _cells[p].EbcdicChar = 0x00;
                    p = Wrap(p + 1);
                }
                Version++;
            }
        }

        public void EraseInput()
        {
            lock (_sync)
            {
                if (KeyboardLocked)
                    return;

                bool inProtected = false;
                for (int i = _cells.Length - 1; i >= 0; i--)
                {
                    if (_cells[i].IsFieldStart)
                    {
                        inProtected = DS3270Constants.FaIsProtected(_cells[i].FieldAttribute);
                        break;
                    }
                }

                int firstUnprotectedPos = -1;
                for (int i = 0; i < _cells.Length; i++)
                {
                    if (_cells[i].IsFieldStart)
                    {
                        inProtected = DS3270Constants.FaIsProtected(_cells[i].FieldAttribute);
                        if (!inProtected)
                        {
                            _cells[i].FieldAttribute = (byte)(_cells[i].FieldAttribute & ~DS3270Constants.FA_MODIFY);
                            if (firstUnprotectedPos < 0)
                                firstUnprotectedPos = Wrap(i + 1);
                        }
                    }
                    else if (!inProtected)
                    {
                        _cells[i].EbcdicChar = 0x00;
                    }
                }

                if (firstUnprotectedPos >= 0)
                    CursorPos = firstUnprotectedPos;
                Version++;
            }
        }

        public void DeleteChar()
        {
            lock (_sync)
            {
                if (KeyboardLocked || IsProtectedUnsafe(CursorPos))
                    return;
                int fs = FindFieldStartUnsafe(CursorPos);
                if (fs >= 0)
                    _cells[fs].FieldAttribute = (byte)(_cells[fs].FieldAttribute | DS3270Constants.FA_MODIFY);

                int p = CursorPos;
                for (int step = 0; step < _cells.Length; step++)
                {
                    int next = Wrap(p + 1);
                    if (_cells[next].IsFieldStart || next == fs)
                    {
                        _cells[p].EbcdicChar = 0x00;
                        break;
                    }
                    _cells[p].EbcdicChar = _cells[next].EbcdicChar;
                    p = next;
                }
                Version++;
            }
        }

        public byte GetCellEbcdic(int pos)
        {
            lock (_sync)
            {
                if (pos < 0 || pos >= _cells.Length) return 0;
                return _cells[pos].IsFieldStart ? (byte)0 : _cells[pos].EbcdicChar;
            }
        }

        public byte GetCellFieldAttr(int pos)
        {
            lock (_sync)
            {
                if (pos < 0 || pos >= _cells.Length) return 0;
                return _cells[pos].IsFieldStart ? _cells[pos].FieldAttribute : (byte)0;
            }
        }

        public void SetCellEbcdicRaw(int pos, byte ebcdic)
        {
            lock (_sync)
            {
                if (pos < 0 || pos >= _cells.Length) return;
                _cells[pos].IsFieldStart = false;
                _cells[pos].FieldAttribute = 0;
                _cells[pos].EbcdicChar = ebcdic;
                Version++;
            }
        }

        public void SetCellFieldAttrRaw(int pos, byte fa)
        {
            lock (_sync)
            {
                if (pos < 0 || pos >= _cells.Length) return;
                _cells[pos].IsFieldStart = true;
                _cells[pos].FieldAttribute = fa;
                _cells[pos].EbcdicChar = 0x00;
                Version++;
            }
        }

        /// <summary>
        /// Prepares the active unprotected input field for an IND$FILE command (ported from kybdPrime in InputProcessor).
        /// Returns available field capacity, -1 if keyboard locked, or -3 if no unprotected field exists.
        /// </summary>
        public int PrimeInputFieldForCommand()
        {
            lock (_sync)
            {
                if (KeyboardLocked)
                    return -1;

                bool formatted = false;
                for (int i = 0; i < _cells.Length; i++)
                {
                    if (_cells[i].IsFieldStart) { formatted = true; break; }
                }

                if (!formatted)
                {
                    CursorPos = 0;
                    for (int i = 0; i < _cells.Length; i++)
                        _cells[i].EbcdicChar = 0x00;
                    Version++;
                    return _cells.Length;
                }

                if (IsProtectedUnsafe(CursorPos))
                {
                    int next = FindNextUnprotectedUnsafe(CursorPos);
                    if (next < 0)
                        return -3;
                    CursorPos = next;
                }

                int fs = FindFieldStartUnsafe(CursorPos);
                if (fs < 0 || DS3270Constants.FaIsProtected(_cells[fs].FieldAttribute))
                    return -3;

                int start = Wrap(fs + 1);
                CursorPos = start;
                _cells[fs].FieldAttribute = (byte)(_cells[fs].FieldAttribute | DS3270Constants.FA_MODIFY);

                int capacity = 0;
                int p = start;
                while (!_cells[p].IsFieldStart && capacity < _cells.Length)
                {
                    _cells[p].EbcdicChar = 0x00;
                    capacity++;
                    p = Wrap(p + 1);
                    if (p == start) break;
                }
                Version++;
                return capacity;
            }
        }

        public string ExtractScreenText()
        {
            lock (_sync)
            {
                var sb = new System.Text.StringBuilder((Cols + 2) * Rows);
                byte activeFa = 0;
                for (int i = _cells.Length - 1; i >= 0; i--)
                {
                    if (_cells[i].IsFieldStart) { activeFa = _cells[i].FieldAttribute; break; }
                }

                for (int r = 0; r < Rows; r++)
                {
                    var line = new System.Text.StringBuilder(Cols);
                    for (int c = 0; c < Cols; c++)
                    {
                        var cell = _cells[r * Cols + c];
                        if (cell.IsFieldStart)
                        {
                            activeFa = cell.FieldAttribute;
                            line.Append(' ');
                        }
                        else if (DS3270Constants.FaIsZero(activeFa) || cell.EbcdicChar == 0x00)
                        {
                            line.Append(' ');
                        }
                        else
                        {
                            char ch = cell.CharSet == DS3270Constants.CS_APL_GE
                                ? EbcdicConverter.MapAplGraphicEscape(cell.EbcdicChar)
                                : EbcdicConverter.EbcdicByteToUnicode(cell.EbcdicChar);
                            line.Append(ch >= ' ' ? ch : ' ');
                        }
                    }
                    sb.AppendLine(line.ToString().TrimEnd());
                }
                return sb.ToString().TrimEnd();
            }
        }

        public int PasteText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return 0;

            int typed = 0;
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int l = 0; l < lines.Length; l++)
            {
                string line = lines[l];
                for (int i = 0; i < line.Length; i++)
                {
                    char ch = line[i];
                    if (ch == '\t')
                        TabNext();
                    else if (ch >= 0x20 && ch <= 0x7E && TypeAsciiChar(ch))
                        typed++;
                }
                if (l + 1 < lines.Length)
                    TabNext();
            }
            return typed;
        }

        public int FindNextUnprotectedUnsafe(int fromPos)
        {
            int p = Wrap(fromPos);
            bool inField = !IsProtectedUnsafe(p);
            for (int step = 1; step <= _cells.Length; step++)
            {
                int idx = Wrap(p + step);
                if (_cells[idx].IsFieldStart)
                {
                    inField = false;
                    if (!DS3270Constants.FaIsProtected(_cells[idx].FieldAttribute))
                        return Wrap(idx + 1);
                }
                else if (!inField && !IsProtectedUnsafe(idx))
                {
                    return idx;
                }
            }
            return -1;
        }

        public byte[] BuildReadModified(byte aid, bool all = false)
        {
            lock (_sync)
            {
                var outBytes = new List<byte> { aid };

                // Short-read AIDs (CLEAR, PA1-PA3) send ONLY the AID byte unless RMA (all=true)
                if (!all && (aid == DS3270Constants.AID_CLEAR ||
                             aid == DS3270Constants.AID_PA1 ||
                             aid == DS3270Constants.AID_PA2 ||
                             aid == DS3270Constants.AID_PA3))
                {
                    return outBytes.ToArray();
                }

                DS3270Constants.EncodeBufferAddress(CursorPos, _cells.Length, out byte c1, out byte c2);
                outBytes.Add(c1);
                outBytes.Add(c2);

                bool hasAnyFields = false;
                for (int i = 0; i < _cells.Length; i++)
                {
                    if (!_cells[i].IsFieldStart) continue;
                    hasAnyFields = true;

                    if (!all && !DS3270Constants.FaIsModified(_cells[i].FieldAttribute))
                        continue;

                    int start = Wrap(i + 1);
                    outBytes.Add(DS3270Constants.ORDER_SBA);
                    DS3270Constants.EncodeBufferAddress(start, _cells.Length, out byte f1, out byte f2);
                    outBytes.Add(f1);
                    outBytes.Add(f2);

                    int p = start;
                    while (!_cells[p].IsFieldStart)
                    {
                        byte ch = _cells[p].EbcdicChar;
                        if (ch != 0x00)
                            outBytes.Add(ch);
                        p = Wrap(p + 1);
                        if (p == start) break;
                    }
                }

                // Unformatted screen: send non-null bytes from start of buffer
                if (!hasAnyFields)
                {
                    for (int i = 0; i < _cells.Length; i++)
                    {
                        if (_cells[i].EbcdicChar != 0x00)
                            outBytes.Add(_cells[i].EbcdicChar);
                    }
                }

                return outBytes.ToArray();
            }
        }

        /// <summary>
        /// Builds a standard 3270 Read Buffer (CMD_RB / SNA_CMD_RB) inbound stream,
        /// honoring active ReplyMode (SF_SRM_FIELD, SF_SRM_XFIELD, SF_SRM_CHAR).
        /// </summary>
        public byte[] BuildReadBuffer(byte aid)
        {
            lock (_sync)
            {
                var outBytes = new List<byte>(_cells.Length + 128) { aid };
                DS3270Constants.EncodeBufferAddress(CursorPos, _cells.Length, out byte c1, out byte c2);
                outBytes.Add(c1);
                outBytes.Add(c2);

                if (ReplyMode == DS3270Constants.SF_SRM_XFIELD || ReplyMode == DS3270Constants.SF_SRM_CHAR)
                {
                    byte curFg = 0, curBg = 0, curHl = 0, curCs = 0, curTr = 0;
                    for (int i = 0; i < _cells.Length; i++)
                    {
                        var cell = _cells[i];
                        if (cell.IsFieldStart)
                        {
                            int count = 1;
                            if (cell.ForegroundColor != 0) count++;
                            if (cell.BackgroundColor != 0) count++;
                            if (cell.Highlighting != 0) count++;
                            if (cell.CharSet != 0) count++;
                            if (cell.Outlining != 0) count++;
                            if (cell.Transparency != 0) count++;

                            outBytes.Add(DS3270Constants.ORDER_SFE);
                            outBytes.Add((byte)count);
                            outBytes.Add(DS3270Constants.XA_3270);
                            outBytes.Add(cell.FieldAttribute);
                            if (cell.ForegroundColor != 0) { outBytes.Add(DS3270Constants.XA_FOREGROUND); outBytes.Add(cell.ForegroundColor); }
                            if (cell.BackgroundColor != 0) { outBytes.Add(DS3270Constants.XA_BACKGROUND); outBytes.Add(cell.BackgroundColor); }
                            if (cell.Highlighting != 0) { outBytes.Add(DS3270Constants.XA_HIGHLIGHTING); outBytes.Add(UnmapHighlight(cell.Highlighting)); }
                            if (cell.CharSet != 0) { outBytes.Add(DS3270Constants.XA_CHARSET); outBytes.Add(cell.CharSet); }
                            if (cell.Outlining != 0) { outBytes.Add(DS3270Constants.XA_OUTLINING); outBytes.Add(cell.Outlining); }
                            if (cell.Transparency != 0) { outBytes.Add(DS3270Constants.XA_TRANSPARENCY); outBytes.Add(cell.Transparency); }
                        }
                        else
                        {
                            if (ReplyMode == DS3270Constants.SF_SRM_CHAR)
                            {
                                if (cell.ForegroundColor != curFg)
                                {
                                    outBytes.Add(DS3270Constants.ORDER_SA); outBytes.Add(DS3270Constants.XA_FOREGROUND); outBytes.Add(cell.ForegroundColor);
                                    curFg = cell.ForegroundColor;
                                }
                                if (cell.BackgroundColor != curBg)
                                {
                                    outBytes.Add(DS3270Constants.ORDER_SA); outBytes.Add(DS3270Constants.XA_BACKGROUND); outBytes.Add(cell.BackgroundColor);
                                    curBg = cell.BackgroundColor;
                                }
                                if (cell.Highlighting != curHl)
                                {
                                    outBytes.Add(DS3270Constants.ORDER_SA); outBytes.Add(DS3270Constants.XA_HIGHLIGHTING); outBytes.Add(UnmapHighlight(cell.Highlighting));
                                    curHl = cell.Highlighting;
                                }
                                if (cell.CharSet != curCs)
                                {
                                    outBytes.Add(DS3270Constants.ORDER_SA); outBytes.Add(DS3270Constants.XA_CHARSET); outBytes.Add(cell.CharSet);
                                    curCs = cell.CharSet;
                                }
                                if (cell.Transparency != curTr)
                                {
                                    outBytes.Add(DS3270Constants.ORDER_SA); outBytes.Add(DS3270Constants.XA_TRANSPARENCY); outBytes.Add(cell.Transparency);
                                    curTr = cell.Transparency;
                                }
                            }
                            outBytes.Add(cell.EbcdicChar);
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < _cells.Length; i++)
                    {
                        if (_cells[i].IsFieldStart)
                        {
                            outBytes.Add(DS3270Constants.ORDER_SF);
                            outBytes.Add(_cells[i].FieldAttribute);
                        }
                        else
                        {
                            outBytes.Add(_cells[i].EbcdicChar);
                        }
                    }
                }

                return outBytes.ToArray();
            }
        }

        private static byte UnmapHighlight(byte gr)
        {
            if ((gr & DS3270Constants.GR_BLINK) != 0) return DS3270Constants.XAH_BLINK;
            if ((gr & DS3270Constants.GR_REVERSE) != 0) return DS3270Constants.XAH_REVERSE;
            if ((gr & DS3270Constants.GR_UNDERLINE) != 0) return DS3270Constants.XAH_UNDERSCORE;
            if ((gr & DS3270Constants.GR_INTENSIFY) != 0) return DS3270Constants.XAH_INTENSIFY;
            return DS3270Constants.XAH_NORMAL;
        }

        public Cell3270[] SnapshotCells(out int cursorPos, out bool locked)
        {
            return SnapshotCells(out cursorPos, out locked, out _);
        }

        public Cell3270[] SnapshotCells(out int cursorPos, out bool locked, out bool insertMode)
        {
            Cell3270[] copy = null;
            SnapshotCells(ref copy, out cursorPos, out locked, out insertMode);
            return copy;
        }

        /// <summary>
        /// Zero-allocation snapshot into a caller-owned reusable buffer (resizes only if screen geometry changes).
        /// </summary>
        public int SnapshotCells(ref Cell3270[] destination, out int cursorPos, out bool locked, out bool insertMode)
        {
            return SnapshotCells(ref destination, out _, out _, out cursorPos, out locked, out insertMode);
        }

        /// <summary>
        /// Atomically snapshots cells along with the exact matching (rows, cols) geometry
        /// so the renderer can never observe a torn dimension/buffer mismatch during EWA/EW switches.
        /// </summary>
        public int SnapshotCells(ref Cell3270[] destination, out int rows, out int cols, out int cursorPos, out bool locked, out bool insertMode)
        {
            lock (_sync)
            {
                rows = Rows;
                cols = Cols;
                int len = _cells.Length;
                if (destination == null || destination.Length != len)
                    destination = new Cell3270[len];
                Array.Copy(_cells, destination, len);
                cursorPos = CursorPos;
                locked = KeyboardLocked;
                insertMode = InsertMode;
                return len;
            }
        }

        public int Wrap(int pos)
        {
            int len = _cells.Length;
            int r = pos % len;
            return r < 0 ? r + len : r;
        }
    }
}
