using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BullPen.Core;
using Godot;

namespace BullPen.Devices
{
    /// <summary>
    /// Functional IBM 029 Card Punch runtime:
    /// - 80-column card buffer with authentic IBM 029 Hollerith 12-row punch encoding
    /// - Authentic Program Drum with 80-column Program Card (&, -, 0, 1, A, J, /) for
    ///   Auto-Skip, Auto-Dup, Field Skip, Field Dup, and built-in JCL / COBOL / FORTRAN presets
    ///   (plus "Mount Current Card on Drum" just like a real 029 operator!)
    /// - Output Stacker deck management (edit, reorder, delete, clear)
    /// - Save / Load deck text files (.txt / .jcl) in the active profile's CardDecks folder
    /// - Live 3D animation of CardInPunchTrack, ProgramDrumCyl, and OutputStackerDeck
    /// </summary>
    public sealed class Keypunch029Runtime : IDisposable
    {
        public const int CardColumns = 80;

        // 029 Front-Panel Toggle Switches
        public bool AutoSkipDupEnabled { get; set; } = true;
        public bool ProgramControlEnabled { get; set; } = false;
        public bool AutoFeedEnabled { get; set; } = true;
        public bool PrintEnabled { get; set; } = true;

        // Current Punch Station Card
        private readonly char[] _currentCard = new char[CardColumns];
        private readonly char[] _programCard = new char[CardColumns];
        private string _previousCard = new string(' ', CardColumns);

        public int CurrentCol { get; private set; } // 0..79 (displayed as 01..80)
        public bool CardRegistered { get; private set; } = true;
        public int EditingDeckIndex { get; private set; } = -1;
        public string ActiveProgramPreset { get; private set; } = "Free (Drum Off)";
        public string LastSavedPath { get; private set; } = "";
        public string StatusText { get; private set; } = "Ready — Col 01 • 0 cards in stacker";
        public int StateVersion { get; private set; }

        public List<string> StackerDeck { get; } = new List<string>();

        // 3D animated parts
        private Node3D _cardInTrack;
        private Vector3 _cardBasePos;
        private Node3D _programDrum;
        private Node3D _stackerDeckMesh;
        private Vector3 _stackerBaseScale = Vector3.One;

        public Keypunch029Runtime()
        {
            ClearBuffer(_currentCard);
            ClearBuffer(_programCard);
            CardRegistered = true;
            CurrentCol = 0;
            UpdateStatus();
        }

        public string GetCurrentCardText() => new string(_currentCard);
        public string GetProgramCardText() => new string(_programCard);
        public string GetPreviousCardText() => _previousCard;

        public void BindVisuals(Node3D visualRoot)
        {
            _cardInTrack = visualRoot.FindChild("CardInPunchTrack", recursive: true, owned: false) as Node3D;
            if (_cardInTrack != null) _cardBasePos = _cardInTrack.Position;

            _programDrum = visualRoot.FindChild("ProgramDrumCyl", recursive: true, owned: false) as Node3D;
            _stackerDeckMesh = visualRoot.FindChild("OutputStackerDeck", recursive: true, owned: false) as Node3D;
            if (_stackerDeckMesh != null) _stackerBaseScale = _stackerDeckMesh.Scale;
        }

        public void Tick(double delta)
        {
            if (_cardInTrack != null)
            {
                float frac = CardRegistered ? (CurrentCol / (float)CardColumns) : 0f;
                // Card slides left across the punch bed as columns 1..80 are punched
                Vector3 targetPos = _cardBasePos + new Vector3(-frac * 0.16f, 0f, 0f);
                _cardInTrack.Position = _cardInTrack.Position.Lerp(targetPos, Mathf.Clamp((float)delta * 16f, 0f, 1f));
                _cardInTrack.Visible = CardRegistered;
            }
            if (_programDrum != null)
            {
                float targetAngle = -(CurrentCol / (float)CardColumns) * 360f;
                _programDrum.RotationDegrees = new Vector3(0f, targetAngle, 0f);
            }
            if (_stackerDeckMesh != null)
            {
                float stackFactor = Mathf.Clamp(0.35f + StackerDeck.Count * 0.06f, 0.35f, 2.2f);
                _stackerDeckMesh.Scale = new Vector3(_stackerBaseScale.X, _stackerBaseScale.Y * stackFactor, _stackerBaseScale.Z);
            }
        }

        // =====================================================================
        // CARD PUNCHING OPERATIONS
        // =====================================================================
        public void TypeChar(char raw)
        {
            if (!CardRegistered)
                FeedAndRegisterCard();

            char ch = char.ToUpperInvariant(raw);
            if (ch < 32 || ch > 126) return;

            if (CurrentCol >= CardColumns)
                ReleaseCard();

            _currentCard[CurrentCol] = ch;
            CurrentCol++;

            if (CurrentCol >= CardColumns)
            {
                ReleaseCard();
            }
            else
            {
                ExecuteProgramDrumAutoActions();
            }
            Touch();
        }

        public void Backspace()
        {
            if (!CardRegistered) return;
            if (CurrentCol > 0)
            {
                CurrentCol--;
                _currentCard[CurrentCol] = ' ';
                Touch();
            }
        }

        public void MoveColumn(int delta)
        {
            if (!CardRegistered) return;
            CurrentCol = Mathf.Clamp(CurrentCol + delta, 0, CardColumns - 1);
            Touch();
        }

        public void SetColumn(int colZeroBased)
        {
            if (!CardRegistered) return;
            CurrentCol = Mathf.Clamp(colZeroBased, 0, CardColumns - 1);
            Touch();
        }

        public void FeedAndRegisterCard()
        {
            if (CardRegistered && HasAnyNonSpace(_currentCard))
                ReleaseCard(autoFeedOverride: false);

            ClearBuffer(_currentCard);
            CardRegistered = true;
            CurrentCol = 0;
            ExecuteProgramDrumAutoActions();
            Touch();
        }

        public void ReleaseCard(bool? autoFeedOverride = null)
        {
            if (!CardRegistered)
            {
                if (autoFeedOverride ?? AutoFeedEnabled)
                    FeedAndRegisterCard();
                return;
            }

            string card = new string(_currentCard);
            if (EditingDeckIndex >= 0 && EditingDeckIndex <= StackerDeck.Count)
            {
                StackerDeck.Insert(EditingDeckIndex, card);
                EditingDeckIndex = -1;
            }
            else
            {
                StackerDeck.Add(card);
            }
            _previousCard = card;

            ClearBuffer(_currentCard);
            CurrentCol = 0;
            bool feedNext = autoFeedOverride ?? AutoFeedEnabled;
            CardRegistered = feedNext;
            if (CardRegistered)
                ExecuteProgramDrumAutoActions();
            Touch();
        }

        public void ClearCurrentCard()
        {
            ClearBuffer(_currentCard);
            CurrentCol = 0;
            CardRegistered = true;
            EditingDeckIndex = -1;
            Touch();
        }

        public void SkipField()
        {
            if (!CardRegistered)
            {
                FeedAndRegisterCard();
                return;
            }

            if (ProgramControlEnabled)
            {
                // Advance past current column and all following field-continuation columns (& or A)
                CurrentCol++;
                while (CurrentCol < CardColumns && IsFieldContinuation(_programCard[CurrentCol]))
                    CurrentCol++;

                if (CurrentCol >= CardColumns)
                    ReleaseCard();
                else
                    ExecuteProgramDrumAutoActions();
            }
            else
            {
                // Standard JCL/8-col tab stops when drum is off
                int[] stops = { 2, 11, 16, 24, 32, 40, 48, 56, 64, 71, 72 };
                int next = CardColumns;
                foreach (int s in stops)
                {
                    if (s > CurrentCol) { next = s; break; }
                }
                if (next >= CardColumns)
                    ReleaseCard();
                else
                    CurrentCol = next;
            }
            Touch();
        }

        public void DuplicateKey()
        {
            if (!CardRegistered)
                FeedAndRegisterCard();

            if (ProgramControlEnabled)
            {
                // Duplicate current column and all following field-continuation columns (& or A)
                do
                {
                    _currentCard[CurrentCol] = _previousCard[CurrentCol];
                    CurrentCol++;
                }
                while (CurrentCol < CardColumns && IsFieldContinuation(_programCard[CurrentCol]));

                if (CurrentCol >= CardColumns)
                    ReleaseCard();
                else
                    ExecuteProgramDrumAutoActions();
            }
            else
            {
                // Single-column duplicate when drum is off
                if (CurrentCol < CardColumns)
                {
                    _currentCard[CurrentCol] = _previousCard[CurrentCol];
                    CurrentCol++;
                    if (CurrentCol >= CardColumns)
                        ReleaseCard();
                }
            }
            Touch();
        }

        /// <summary>
        /// Executes authentic IBM 029 Program Drum automatic actions at the current column:
        /// '-' or 'J' (11-punch) = Auto-Skip through the field
        /// '0' or '/' (0-punch)  = Auto-Dup from PreviousCard through the field
        /// </summary>
        public void ExecuteProgramDrumAutoActions()
        {
            if (!CardRegistered || !ProgramControlEnabled || !AutoSkipDupEnabled)
                return;

            int guard = 0;
            while (CurrentCol < CardColumns && guard++ < CardColumns)
            {
                char code = _programCard[CurrentCol];
                if (code == '-' || code == 'J')
                {
                    // Auto-Skip this column and all following continuation columns
                    do
                    {
                        _currentCard[CurrentCol] = ' ';
                        CurrentCol++;
                    }
                    while (CurrentCol < CardColumns && IsFieldContinuation(_programCard[CurrentCol]));
                }
                else if (code == '0' || code == '/')
                {
                    // Auto-Dup this column and all following continuation columns from previous card
                    do
                    {
                        _currentCard[CurrentCol] = _previousCard[CurrentCol];
                        CurrentCol++;
                    }
                    while (CurrentCol < CardColumns && IsFieldContinuation(_programCard[CurrentCol]));
                }
                else
                {
                    break;
                }
            }

            if (CurrentCol >= CardColumns)
            {
                // Completed card via auto-action
                string card = new string(_currentCard);
                if (EditingDeckIndex >= 0 && EditingDeckIndex <= StackerDeck.Count)
                {
                    StackerDeck.Insert(EditingDeckIndex, card);
                    EditingDeckIndex = -1;
                }
                else
                {
                    StackerDeck.Add(card);
                }
                _previousCard = card;
                ClearBuffer(_currentCard);
                CurrentCol = 0;
                CardRegistered = AutoFeedEnabled;
            }
        }

        private static bool IsFieldContinuation(char code) => code == '&' || code == 'A';

        // =====================================================================
        // PROGRAM DRUM CARD PRESETS & CUSTOM MOUNTING
        // =====================================================================
        public void SetProgramCard(string raw80, string presetName, bool enableProgramControl)
        {
            ClearBuffer(_programCard);
            if (!string.IsNullOrEmpty(raw80))
            {
                int len = Math.Min(CardColumns, raw80.Length);
                for (int i = 0; i < len; i++)
                    _programCard[i] = char.ToUpperInvariant(raw80[i]);
            }
            ActiveProgramPreset = string.IsNullOrWhiteSpace(presetName) ? "Custom" : presetName;
            ProgramControlEnabled = enableProgramControl;
            Touch();
        }

        public void MountCurrentCardOnDrum()
        {
            SetProgramCard(GetCurrentCardText(), "Mounted Card", enableProgramControl: true);
            ClearCurrentCard();
        }

        public void LoadProgramPreset(string presetKey)
        {
            switch ((presetKey ?? "").Trim().ToUpperInvariant())
            {
                case "JCL":
                    // Cols 1-2: Auto-Dup (//), 3-10: Alpha Name, 11: Auto-Skip, 12-15: Alpha Op, 16: Auto-Skip, 17-71: Alpha Operands, 72: Cont, 73-80: Numeric Seq
                    SetProgramCard(BuildJclProgramCard(), "JCL Standard", enableProgramControl: true);
                    break;
                case "COBOL":
                    // Cols 1-6: Numeric Seq, 7: Indicator, 8-11: Area A, 12-72: Area B, 73-80: Auto-Dup Program ID
                    SetProgramCard(BuildCobolProgramCard(), "COBOL 80-Col", enableProgramControl: true);
                    break;
                case "FORTRAN":
                    // Cols 1-5: Numeric Stmt#, 6: Cont, 7-72: Statement, 73-80: Numeric Seq
                    SetProgramCard(BuildFortranProgramCard(), "FORTRAN IV", enableProgramControl: true);
                    break;
                default:
                    SetProgramCard(new string(' ', CardColumns), "Free (Drum Off)", enableProgramControl: false);
                    break;
            }
        }

        private static string BuildJclProgramCard()
        {
            var c = new char[CardColumns];
            for (int i = 0; i < CardColumns; i++) c[i] = ' ';
            c[0] = '0'; c[1] = '&'; // Col 1-2 Auto-Dup ("//")
            c[2] = '1'; for (int i = 3; i <= 9; i++) c[i] = 'A';   // Col 3-10 Name
            c[10] = '-';                                            // Col 11 Auto-Skip
            c[11] = '1'; for (int i = 12; i <= 14; i++) c[i] = 'A'; // Col 12-15 Operation
            c[15] = '-';                                            // Col 16 Auto-Skip
            c[16] = '1'; for (int i = 17; i <= 70; i++) c[i] = 'A'; // Col 17-71 Operands
            c[71] = '1';                                            // Col 72 Continuation
            c[72] = ' '; for (int i = 73; i <= 79; i++) c[i] = '&'; // Col 73-80 Sequence
            return new string(c);
        }

        private static string BuildCobolProgramCard()
        {
            var c = new char[CardColumns];
            for (int i = 0; i < CardColumns; i++) c[i] = ' ';
            c[0] = ' '; for (int i = 1; i <= 5; i++) c[i] = '&';    // Col 1-6 Seq
            c[6] = '1';                                             // Col 7 Indicator
            c[7] = '1'; for (int i = 8; i <= 10; i++) c[i] = 'A';   // Col 8-11 Area A
            c[11] = '1'; for (int i = 12; i <= 71; i++) c[i] = 'A'; // Col 12-72 Area B
            c[72] = '0'; for (int i = 73; i <= 79; i++) c[i] = '&'; // Col 73-80 Auto-Dup ID
            return new string(c);
        }

        private static string BuildFortranProgramCard()
        {
            var c = new char[CardColumns];
            for (int i = 0; i < CardColumns; i++) c[i] = ' ';
            c[0] = ' '; for (int i = 1; i <= 4; i++) c[i] = '&';    // Col 1-5 Stmt Num
            c[5] = '1';                                             // Col 6 Cont
            c[6] = '1'; for (int i = 7; i <= 71; i++) c[i] = 'A';   // Col 7-72 Statement
            c[72] = ' '; for (int i = 73; i <= 79; i++) c[i] = '&'; // Col 73-80 Seq
            return new string(c);
        }

        // =====================================================================
        // STACKER DECK MANAGEMENT & TEXT FILE SAVE/LOAD
        // =====================================================================
        public void PullCardFromStackerToEdit(int index)
        {
            if (index < 0 || index >= StackerDeck.Count) return;
            // If already editing another card, return it to its slot first so it isn't lost
            if (EditingDeckIndex >= 0 && HasAnyNonSpace(_currentCard))
            {
                int restoreIdx = Math.Clamp(EditingDeckIndex, 0, StackerDeck.Count);
                StackerDeck.Insert(restoreIdx, new string(_currentCard));
                if (restoreIdx <= index) index++;
            }
            string card = StackerDeck[index].PadRight(CardColumns).Substring(0, CardColumns);
            StackerDeck.RemoveAt(index);
            EditingDeckIndex = index;
            for (int i = 0; i < CardColumns; i++) _currentCard[i] = card[i];
            CardRegistered = true;
            CurrentCol = 0;
            Touch();
        }

        public void DeleteStackerCard(int index)
        {
            if (index < 0 || index >= StackerDeck.Count) return;
            StackerDeck.RemoveAt(index);
            if (EditingDeckIndex > index) EditingDeckIndex--;
            Touch();
        }

        public void MoveStackerCard(int index, int delta)
        {
            int target = index + delta;
            if (index < 0 || index >= StackerDeck.Count || target < 0 || target >= StackerDeck.Count) return;
            string item = StackerDeck[index];
            StackerDeck.RemoveAt(index);
            StackerDeck.Insert(target, item);
            Touch();
        }

        public void ClearDeck()
        {
            StackerDeck.Clear();
            ClearBuffer(_currentCard);
            _previousCard = new string(' ', CardColumns);
            CurrentCol = 0;
            CardRegistered = true;
            EditingDeckIndex = -1;
            Touch();
        }

        public static string GetCardDecksDirectory()
        {
            string dir = ProfileManager.ActiveCardDecksDirectory;
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static List<string> ListSavedDeckFiles()
        {
            var result = new List<string>();
            string dir = GetCardDecksDirectory();
            if (!Directory.Exists(dir)) return result;
            foreach (string f in Directory.GetFiles(dir))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".txt" || ext == ".jcl" || ext == ".crd" || ext == ".deck")
                    result.Add(Path.GetFileName(f));
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        public bool SaveDeckToFile(string rawFileName, bool trimTrailingSpaces, bool includeCurrentCardIfNonEmpty, out string pathOrError)
        {
            var lines = new List<string>(StackerDeck);
            if (includeCurrentCardIfNonEmpty && CardRegistered && HasAnyNonSpace(_currentCard))
                lines.Add(new string(_currentCard));

            if (lines.Count == 0)
            {
                pathOrError = "Deck is empty — punch at least one card first.";
                return false;
            }

            try
            {
                string dir = GetCardDecksDirectory();
                string baseName = string.IsNullOrWhiteSpace(rawFileName)
                    ? $"deck_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
                    : rawFileName.Trim();
                foreach (char bad in Path.GetInvalidFileNameChars())
                    baseName = baseName.Replace(bad, '_');
                if (string.IsNullOrEmpty(Path.GetExtension(baseName)))
                    baseName += ".txt";

                string fullPath = Path.Combine(dir, baseName);
                var sb = new StringBuilder(lines.Count * 82);
                foreach (string card in lines)
                {
                    string fixed80 = (card ?? "").PadRight(CardColumns).Substring(0, CardColumns);
                    sb.AppendLine(trimTrailingSpaces ? fixed80.TrimEnd() : fixed80);
                }

                File.WriteAllText(fullPath, sb.ToString(), Encoding.ASCII);
                LastSavedPath = fullPath;
                pathOrError = fullPath;
                UpdateStatus();
                return true;
            }
            catch (Exception ex)
            {
                pathOrError = ex.Message;
                return false;
            }
        }

        public bool LoadDeckFromFile(string fileNameOrFullPath, bool append, out string statusMsg)
        {
            try
            {
                string fullPath = Path.IsPathRooted(fileNameOrFullPath)
                    ? fileNameOrFullPath
                    : Path.Combine(GetCardDecksDirectory(), fileNameOrFullPath);
                if (!File.Exists(fullPath))
                {
                    statusMsg = $"File not found: {fullPath}";
                    return false;
                }

                string[] rawLines = File.ReadAllLines(fullPath);
                if (!append) StackerDeck.Clear();
                foreach (string line in rawLines)
                {
                    string upper = (line ?? "").ToUpperInvariant();
                    string fixed80 = upper.Length >= CardColumns ? upper.Substring(0, CardColumns) : upper.PadRight(CardColumns);
                    StackerDeck.Add(fixed80);
                }
                if (StackerDeck.Count > 0)
                    _previousCard = StackerDeck[StackerDeck.Count - 1];

                LastSavedPath = fullPath;
                statusMsg = $"Loaded {rawLines.Length} card(s) from {Path.GetFileName(fullPath)}.";
                Touch();
                return true;
            }
            catch (Exception ex)
            {
                statusMsg = ex.Message;
                return false;
            }
        }

        // =====================================================================
        // AUTHENTIC IBM 029 12-ROW HOLLERITH ENCODING
        // Bit layout: bit 0=Row 12, bit 1=Row 11, bit 2=Row 0, bits 3..11=Rows 1..9
        // =====================================================================
        public static int GetHollerithMask(char raw)
        {
            char c = char.ToUpperInvariant(raw);
            if (c == ' ') return 0;

            const int R12 = 1 << 0;
            const int R11 = 1 << 1;
            const int R0  = 1 << 2;
            static int Digit(int d) => 1 << (2 + d); // d = 1..9 -> bits 3..11

            if (c >= '0' && c <= '9')
                return c == '0' ? R0 : Digit(c - '0');
            if (c >= 'A' && c <= 'I')
                return R12 | Digit(c - 'A' + 1);
            if (c >= 'J' && c <= 'R')
                return R11 | Digit(c - 'J' + 1);
            if (c >= 'S' && c <= 'Z')
                return R0 | Digit(c - 'S' + 2);

            return c switch
            {
                '&' => R12,
                '-' => R11,
                '/' => R0 | Digit(1),
                '+' => R12 | Digit(6) | Digit(8),
                '.' => R12 | Digit(3) | Digit(8),
                '<' => R12 | Digit(4) | Digit(8),
                '(' => R12 | Digit(5) | Digit(8),
                '|' => R12 | Digit(7) | Digit(8),
                '$' => R11 | Digit(3) | Digit(8),
                '*' => R11 | Digit(4) | Digit(8),
                ')' => R11 | Digit(5) | Digit(8),
                ';' => R11 | Digit(6) | Digit(8),
                '!' => R11 | Digit(2) | Digit(8),
                ',' => R0 | Digit(3) | Digit(8),
                '%' => R0 | Digit(4) | Digit(8),
                '_' => R0 | Digit(5) | Digit(8),
                '>' => R0 | Digit(6) | Digit(8),
                '?' => R0 | Digit(7) | Digit(8),
                ':' => Digit(2) | Digit(8),
                '#' => Digit(3) | Digit(8),
                '@' => Digit(4) | Digit(8),
                '\'' => Digit(5) | Digit(8),
                '=' => Digit(6) | Digit(8),
                '"' => Digit(7) | Digit(8),
                _ => R12 | R11 | R0 // Unknown/overpunch marker
            };
        }

        private static void ClearBuffer(char[] buf)
        {
            for (int i = 0; i < buf.Length; i++) buf[i] = ' ';
        }

        private static bool HasAnyNonSpace(char[] buf)
        {
            for (int i = 0; i < buf.Length; i++)
                if (buf[i] != ' ') return true;
            return false;
        }

        private void Touch()
        {
            StateVersion++;
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            string prog = ProgramControlEnabled ? $"Drum: {ActiveProgramPreset}" : "Drum: Off";
            StatusText = $"Col {CurrentCol + 1:00} • {StackerDeck.Count} card(s) • {prog}";
        }

        public void Dispose() { }
    }
}
