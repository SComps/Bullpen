using System;
using System.IO;
using BullPen.Core;
using BullPen.Devices;
using Godot;

namespace BullPen.UI
{
    /// <summary>
    /// Custom 2D canvas rendering an authentic 80-column IBM 5081 manila punch card
    /// with clipped top-left corner, printed top-edge characters (when PRINT is ON),
    /// column ruler, real 12-row Hollerith punch holes (12, 11, 0, 1..9), and clickable
    /// red column indicator.
    /// </summary>
    internal partial class PunchCardVisualCanvas : Control
    {
        private Keypunch029Runtime _kp;
        // Authentic IBM 029 card-top print font (Cardpunch dot-matrix print-wheel face)
        private Font _cardFont;
        public event Action<int> ColumnClicked;

        public void Bind(Keypunch029Runtime kp)
        {
            _kp = kp;
            CustomMinimumSize = new Vector2(820, 215);
            FocusMode = FocusModeEnum.Click;
            MouseFilter = MouseFilterEnum.Stop;

            // Load the authentic Cardpunch font for the card top-edge print row.
            // Falls back to TELETYPE1945-1985 if Cardpunch hasn't been imported yet.
            const string cardPath = "res://Assets/Fonts/Cardpunch.ttf";
            const string fallPath = "res://Assets/Fonts/TELETYPE1945-1985.ttf";
            string fontPath = ResourceLoader.Exists(cardPath) ? cardPath
                            : ResourceLoader.Exists(fallPath) ? fallPath
                            : null;
            if (fontPath != null)
                _cardFont = ResourceLoader.Load<Font>(fontPath);

            QueueRedraw();
        }

        public override void _GuiInput(InputEvent @event)
        {
            if (_kp == null) return;
            if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            {
                GrabFocus();
                Rect2 cardRect = GetCardRect();
                float leftPad = 36f;
                float rightPad = 14f;
                float colsW = Mathf.Max(80f, cardRect.Size.X - leftPad - rightPad);
                float relX = mb.Position.X - (cardRect.Position.X + leftPad);
                if (relX >= 0f && relX <= colsW)
                {
                    int col = Mathf.Clamp((int)((relX / colsW) * Keypunch029Runtime.CardColumns), 0, Keypunch029Runtime.CardColumns - 1);
                    ColumnClicked?.Invoke(col);
                }
                AcceptEvent();
            }
        }

        private Rect2 GetCardRect()
        {
            float pad = 8f;
            return new Rect2(pad, pad, Mathf.Max(120f, Size.X - pad * 2f), Mathf.Max(120f, Size.Y - pad * 2f));
        }

        public override void _Draw()
        {
            // Use the authentic period-correct typewriter font when available
            var font = _cardFont ?? ThemeDB.FallbackFont;
            var outer = new Rect2(Vector2.Zero, Size);
            DrawRect(outer, new Color(0.07f, 0.09f, 0.12f, 1f));

            Rect2 r = GetCardRect();
            // Manila card polygon with classic IBM 5081 top-left clipped corner
            float cut = 18f;
            Vector2[] cardPoly =
            {
                new Vector2(r.Position.X + cut, r.Position.Y),
                new Vector2(r.End.X, r.Position.Y),
                new Vector2(r.End.X, r.End.Y),
                new Vector2(r.Position.X, r.End.Y),
                new Vector2(r.Position.X, r.Position.Y + cut)
            };
            Color manila = new Color(0.92f, 0.86f, 0.71f);
            Color stripe = new Color(0.84f, 0.77f, 0.60f);
            Color borderCol = new Color(0.42f, 0.37f, 0.28f);
            Color inkFaint = new Color(0.46f, 0.41f, 0.32f, 0.85f);
            Color inkDark = new Color(0.11f, 0.11f, 0.13f, 1.0f);
            Color holeCol = new Color(0.10f, 0.11f, 0.13f, 1.0f);

            DrawColoredPolygon(cardPoly, manila);
            // Subtle top stripe band
            DrawRect(new Rect2(r.Position.X + cut, r.Position.Y + 2f, r.Size.X - cut - 2f, 22f), stripe);
            for (int i = 0; i < cardPoly.Length; i++)
                DrawLine(cardPoly[i], cardPoly[(i + 1) % cardPoly.Length], borderCol, 1.6f);

            if (_kp == null) return;

            float leftPad = 36f;
            float rightPad = 14f;
            float colW = Mathf.Max(4f, (r.Size.X - leftPad - rightPad) / Keypunch029Runtime.CardColumns);
            float topTextY = r.Position.Y + 18f;
            float gridTop = r.Position.Y + 34f;
            float gridH = Mathf.Max(60f, r.Size.Y - 44f);
            float rowH = gridH / 12f;

            // Highlight JCL col 72 (continuation) & cols 73..80 (sequence) subtly
            float x72 = r.Position.X + leftPad + 71 * colW;
            DrawRect(new Rect2(x72, gridTop - 8f, colW, gridH + 10f), new Color(0.85f, 0.55f, 0.20f, 0.14f));
            DrawRect(new Rect2(x72 + colW, gridTop - 8f, colW * 8f, gridH + 10f), new Color(0.25f, 0.52f, 0.85f, 0.10f));

            // Active column highlight band
            if (_kp.CardRegistered)
            {
                float curX = r.Position.X + leftPad + _kp.CurrentCol * colW;
                DrawRect(new Rect2(curX, r.Position.Y + 2f, colW, r.Size.Y - 4f), new Color(0.95f, 0.26f, 0.20f, 0.20f));
                DrawLine(new Vector2(curX, r.Position.Y + 2f), new Vector2(curX, r.End.Y - 2f), new Color(0.92f, 0.22f, 0.18f, 0.90f), 1.5f);
            }

            // Left-side 12-row labels (12, 11, 0, 1..9)
            string[] rowNames = { "12", "11", "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
            for (int row = 0; row < 12; row++)
            {
                float ry = gridTop + row * rowH;
                DrawString(font, new Vector2(r.Position.X + 6f, ry + rowH * 0.78f), rowNames[row], HorizontalAlignment.Right, 22f, 10, inkFaint);
            }

            string cardText = _kp.GetCurrentCardText();
            string progText = _kp.GetProgramCardText();

            for (int c = 0; c < Keypunch029Runtime.CardColumns; c++)
            {
                float cx = r.Position.X + leftPad + c * colW;
                char ch = cardText[c];

                // Column number ticks every 10 columns
                if ((c + 1) % 10 == 0 || c == 0)
                {
                    DrawString(font, new Vector2(cx - 4f, gridTop - 2f), (c + 1).ToString(), HorizontalAlignment.Center, colW + 8f, 9, inkFaint);
                }

                // Program Drum field marker along bottom edge when Program Control is ON
                if (_kp.ProgramControlEnabled && progText[c] != ' ')
                {
                    char pc = progText[c];
                    Color pCol = (pc == '-' || pc == 'J') ? new Color(0.85f, 0.25f, 0.20f, 0.85f)
                        : ((pc == '0' || pc == '/') ? new Color(0.16f, 0.52f, 0.85f, 0.85f)
                        : new Color(0.22f, 0.58f, 0.30f, 0.70f));
                    DrawRect(new Rect2(cx + 1f, r.End.Y - 7f, Mathf.Max(2f, colW - 2f), 4f), pCol);
                }

                // Top-edge interpreted character (when PRINT switch is ON)
                if (_kp.PrintEnabled && ch != ' ')
                {
                    DrawString(font, new Vector2(cx, topTextY), ch.ToString(), HorizontalAlignment.Center, colW, 11, inkDark);
                }

                // 12-row Hollerith punch holes
                int mask = Keypunch029Runtime.GetHollerithMask(ch);
                float holeW = Mathf.Clamp(colW * 0.62f, 3f, 8f);
                float holeH = Mathf.Clamp(rowH * 0.68f, 4f, 11f);
                float hx = cx + (colW - holeW) * 0.5f;

                for (int row = 0; row < 12; row++)
                {
                    float ry = gridTop + row * rowH;
                    if ((mask & (1 << row)) != 0)
                    {
                        DrawRect(new Rect2(hx, ry + (rowH - holeH) * 0.5f, holeW, holeH), holeCol);
                    }
                    else if (row >= 2)
                    {
                        // Tiny printed digit guide on unpunched rows 0..9
                        DrawString(font, new Vector2(cx, ry + rowH * 0.78f), (row - 2).ToString(), HorizontalAlignment.Center, colW, 8, new Color(0.55f, 0.50f, 0.40f, 0.35f));
                    }
                }
            }
        }
    }

    /// <summary>
    /// Interactive IBM 029 Card Punch modal with live 80-column Hollerith card punching,
    /// Program Drum Card presets + custom editor, output stacker deck management, and
    /// deck-to-text file (.txt / .jcl) Save & Load.
    /// </summary>
    public partial class Keypunch029Modal : PanelContainer
    {
        private PlacedDeviceNode _device;
        private Keypunch029Runtime _kp;
        private int _lastSeenVersion = -1;

        private Label _titleLabel;
        private Label _statusLabel;
        private PunchCardVisualCanvas _cardCanvas;

        // 029 Toggle Switches
        private CheckBox _autoSkipDupChk;
        private CheckBox _progCtrlChk;
        private CheckBox _autoFeedChk;
        private CheckBox _printChk;

        // Program Drum Controls
        private OptionButton _progPresetOpt;
        private LineEdit _progCardEdit;
        private HBoxContainer _progCustomRow;

        // Stacker & File Save/Load
        private ItemList _stackerList;
        private Label _stackerCountLabel;
        private LineEdit _fileNameEdit;
        private CheckBox _trimTrailingChk;
        private OptionButton _savedDecksOpt;
        private Label _feedbackLabel;
        private bool _syncingUi;

        public event Action CloseRequested;

        public void Initialize()
        {
            SetAnchorsPreset(LayoutPreset.Center);
            AnchorLeft = 0.05f;
            AnchorRight = 0.95f;
            AnchorTop = 0.04f;
            AnchorBottom = 0.96f;
            OffsetLeft = 0;
            OffsetRight = 0;
            OffsetTop = 0;
            OffsetBottom = 0;

            BuildUi();
        }

        private void BuildUi()
        {
            var root = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            root.AddThemeConstantOverride("separation", 6);
            AddChild(root);

            // Header
            var hdrRow = new HBoxContainer();
            hdrRow.AddThemeConstantOverride("separation", 8);
            root.AddChild(hdrRow);

            _titleLabel = new Label { Text = "IBM 029 CARD PUNCH (KEYPUNCH)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _titleLabel.AddThemeFontSizeOverride("font_size", 16);
            _titleLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.82f, 0.42f));
            hdrRow.AddChild(_titleLabel);

            _statusLabel = new Label { Text = "Col 01 • 0 cards", CustomMinimumSize = new Vector2(280, 0), HorizontalAlignment = HorizontalAlignment.Right };
            _statusLabel.AddThemeColorOverride("font_color", new Color(0.65f, 0.92f, 0.72f));
            hdrRow.AddChild(_statusLabel);

            var closeBtn = new Button { Text = "Close (Esc)", CustomMinimumSize = new Vector2(105, 28) };
            closeBtn.Pressed += () => CloseRequested?.Invoke();
            hdrRow.AddChild(closeBtn);

            // Live 80-column IBM 5081 Punch Card Canvas
            _cardCanvas = new PunchCardVisualCanvas
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(820, 215)
            };
            _cardCanvas.ColumnClicked += col =>
            {
                _kp?.SetColumn(col);
                RefreshAll();
            };
            root.AddChild(_cardCanvas);

            // Row 1: 029 Physical Switches + Function Keys
            var ctrlRow = new HBoxContainer();
            ctrlRow.AddThemeConstantOverride("separation", 6);
            root.AddChild(ctrlRow);

            _autoSkipDupChk = new CheckBox { Text = "AUTO SKIP/DUP", ButtonPressed = true };
            _autoSkipDupChk.Toggled += on => { if (_kp != null && !_syncingUi) _kp.AutoSkipDupEnabled = on; _cardCanvas.GrabFocus(); };
            ctrlRow.AddChild(_autoSkipDupChk);

            _progCtrlChk = new CheckBox { Text = "PROG DRUM", ButtonPressed = false };
            _progCtrlChk.Toggled += on =>
            {
                if (_kp != null && !_syncingUi)
                {
                    _kp.ProgramControlEnabled = on;
                    if (on) _kp.ExecuteProgramDrumAutoActions();
                    RefreshAll();
                }
                _cardCanvas.GrabFocus();
            };
            ctrlRow.AddChild(_progCtrlChk);

            _autoFeedChk = new CheckBox { Text = "AUTO FEED", ButtonPressed = true };
            _autoFeedChk.Toggled += on => { if (_kp != null && !_syncingUi) _kp.AutoFeedEnabled = on; _cardCanvas.GrabFocus(); };
            ctrlRow.AddChild(_autoFeedChk);

            _printChk = new CheckBox { Text = "PRINT", ButtonPressed = true };
            _printChk.Toggled += on => { if (_kp != null && !_syncingUi) { _kp.PrintEnabled = on; _cardCanvas.QueueRedraw(); } _cardCanvas.GrabFocus(); };
            ctrlRow.AddChild(_printChk);

            ctrlRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

            AddFnBtn(ctrlRow, "FEED / REG", () => _kp?.FeedAndRegisterCard());
            AddFnBtn(ctrlRow, "REL (Enter)", () => _kp?.ReleaseCard(), accent: true);
            AddFnBtn(ctrlRow, "DUP (F2)", () => _kp?.DuplicateKey());
            AddFnBtn(ctrlRow, "SKIP (Tab)", () => _kp?.SkipField());
            AddFnBtn(ctrlRow, "Clear Card", () => _kp?.ClearCurrentCard());

            // Row 2: Program Drum Card Preset & Custom Editor
            var drumCard = new PanelContainer();
            drumCard.AddThemeStyleboxOverride("panel", UiThemeFactory.MakeSectionCard(new Color(0.40f, 0.65f, 0.90f, 0.70f)));
            root.AddChild(drumCard);

            var drumVBox = new VBoxContainer();
            drumVBox.AddThemeConstantOverride("separation", 4);
            drumCard.AddChild(drumVBox);

            var drumTopRow = new HBoxContainer();
            drumTopRow.AddThemeConstantOverride("separation", 8);
            drumVBox.AddChild(drumTopRow);

            var drumLbl = new Label { Text = "Program Drum Card:" };
            drumLbl.AddThemeColorOverride("font_color", new Color(0.65f, 0.86f, 1.0f));
            drumTopRow.AddChild(drumLbl);

            _progPresetOpt = new OptionButton { CustomMinimumSize = new Vector2(180, 0) };
            _progPresetOpt.AddItem("Free (Drum Off)");
            _progPresetOpt.AddItem("JCL Standard (// Auto-Dup)");
            _progPresetOpt.AddItem("COBOL 80-Col");
            _progPresetOpt.AddItem("FORTRAN IV");
            _progPresetOpt.AddItem("Custom Program Card");
            _progPresetOpt.ItemSelected += OnProgramPresetSelected;
            drumTopRow.AddChild(_progPresetOpt);

            var mountBtn = new Button { Text = "Mount Current Card on Drum", TooltipText = "Punch an 80-col program card (& cont, - skip, 0 dup, 1/A alpha) and mount it on the drum" };
            mountBtn.Pressed += () =>
            {
                _kp?.MountCurrentCardOnDrum();
                _feedbackLabel.Text = "Mounted current card onto Program Drum (PROG DRUM enabled).";
                RefreshAll();
                _cardCanvas.GrabFocus();
            };
            drumTopRow.AddChild(mountBtn);

            var legendLbl = new Label
            {
                Text = "Codes:  &/A = Field Cont   -/J = Auto-Skip   0// = Auto-Dup   1 = Alpha",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                HorizontalAlignment = HorizontalAlignment.Right,
                ClipText = true
            };
            legendLbl.AddThemeFontSizeOverride("font_size", 11);
            legendLbl.AddThemeColorOverride("font_color", new Color(0.75f, 0.84f, 0.92f));
            drumTopRow.AddChild(legendLbl);

            _progCustomRow = new HBoxContainer { Visible = false };
            _progCustomRow.AddThemeConstantOverride("separation", 6);
            drumVBox.AddChild(_progCustomRow);
            _progCustomRow.AddChild(new Label { Text = "Drum 80-Col:" });
            _progCardEdit = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = 80, PlaceholderText = "Enter 80-col program card codes (&, -, 0, 1, A)..." };
            if (ResourceLoader.Exists("res://Assets/Fonts/ibmplexmono.ttf"))
            {
                var mono = ResourceLoader.Load<Font>("res://Assets/Fonts/ibmplexmono.ttf");
                if (mono != null) _progCardEdit.AddThemeFontOverride("font", mono);
            }
            _progCustomRow.AddChild(_progCardEdit);
            var applyDrumBtn = new Button { Text = "Load to Drum" };
            applyDrumBtn.Pressed += () =>
            {
                _kp?.SetProgramCard(_progCardEdit.Text, "Custom", enableProgramControl: true);
                _feedbackLabel.Text = "Loaded custom 80-column program card onto drum.";
                RefreshAll();
                _cardCanvas.GrabFocus();
            };
            _progCustomRow.AddChild(applyDrumBtn);

            // Row 3: Output Stacker (Deck) List
            var stackHdr = new HBoxContainer();
            stackHdr.AddThemeConstantOverride("separation", 8);
            root.AddChild(stackHdr);

            _stackerCountLabel = new Label { Text = "Output Stacker (0 cards)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _stackerCountLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.85f, 0.55f));
            stackHdr.AddChild(_stackerCountLabel);

            AddStackBtn(stackHdr, "Edit Selected", () =>
            {
                int sel = GetSelectedStackerIndex();
                if (sel >= 0 && _kp != null)
                {
                    _kp.PullCardFromStackerToEdit(sel);
                    _feedbackLabel.Text = $"Editing card #{sel + 1:0000} — press REL (Enter) to return it to slot #{sel + 1:0000}.";
                    RefreshAll();
                    _cardCanvas.GrabFocus();
                }
            });
            AddStackBtn(stackHdr, "Move Up", () =>
            {
                int sel = GetSelectedStackerIndex();
                if (sel > 0 && _kp != null)
                {
                    _kp.MoveStackerCard(sel, -1);
                    RefreshAll(preserveSelection: sel - 1);
                }
            });
            AddStackBtn(stackHdr, "Move Down", () =>
            {
                int sel = GetSelectedStackerIndex();
                if (sel >= 0 && _kp != null && sel < _kp.StackerDeck.Count - 1)
                {
                    _kp.MoveStackerCard(sel, 1);
                    RefreshAll(preserveSelection: sel + 1);
                }
            });
            AddStackBtn(stackHdr, "Delete Card", () =>
            {
                int sel = GetSelectedStackerIndex();
                if (sel >= 0 && _kp != null)
                {
                    _kp.DeleteStackerCard(sel);
                    int nextSel = Math.Min(sel, _kp.StackerDeck.Count - 1);
                    RefreshAll(preserveSelection: nextSel);
                }
            });
            AddStackBtn(stackHdr, "Clear Deck", () =>
            {
                _kp?.ClearDeck();
                RefreshAll();
                _cardCanvas.GrabFocus();
            });

            _stackerList = new ItemList
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                AllowRmbSelect = false
            };
            if (ResourceLoader.Exists("res://Assets/Fonts/ibmplexmono.ttf"))
            {
                var mono = ResourceLoader.Load<Font>("res://Assets/Fonts/ibmplexmono.ttf");
                if (mono != null) _stackerList.AddThemeFontOverride("font", mono);
            }
            _stackerList.AddThemeFontSizeOverride("font_size", 12);
            _stackerList.ItemActivated += idx =>
            {
                _kp?.PullCardFromStackerToEdit((int)idx);
                RefreshAll();
                _cardCanvas.GrabFocus();
            };
            root.AddChild(_stackerList);

            // Row 4: Save / Load Deck Text File Bar
            var fileRow = new HBoxContainer();
            fileRow.AddThemeConstantOverride("separation", 6);
            root.AddChild(fileRow);

            fileRow.AddChild(new Label { Text = "Deck File:" });
            _fileNameEdit = new LineEdit { CustomMinimumSize = new Vector2(180, 0), Text = "deck01.txt", PlaceholderText = "myjob.jcl or deck.txt", SelectAllOnFocus = true };
            fileRow.AddChild(_fileNameEdit);

            _trimTrailingChk = new CheckBox { Text = "Trim trailing spaces", ButtonPressed = false, TooltipText = "Unchecked = authentic 80-column fixed-width records" };
            fileRow.AddChild(_trimTrailingChk);

            var saveBtn = new Button { Text = "Save Deck (.txt)", CustomMinimumSize = new Vector2(125, 28) };
            saveBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.16f, 0.50f, 0.30f), new Color(0.32f, 0.86f, 0.52f)));
            saveBtn.Pressed += () =>
            {
                if (_kp == null) return;
                if (_kp.SaveDeckToFile(_fileNameEdit.Text, _trimTrailingChk.ButtonPressed, includeCurrentCardIfNonEmpty: true, out string res))
                {
                    _feedbackLabel.Text = $"Saved deck to: {res}";
                    RefreshSavedDecksList();
                }
                else
                {
                    _feedbackLabel.Text = $"Save failed: {res}";
                }
                _cardCanvas.GrabFocus();
            };
            fileRow.AddChild(saveBtn);

            fileRow.AddChild(new Label { Text = "  Saved:" });
            _savedDecksOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(150, 0) };
            fileRow.AddChild(_savedDecksOpt);

            var loadBtn = new Button { Text = "Load" };
            loadBtn.Pressed += () =>
            {
                if (_kp == null || _savedDecksOpt.ItemCount == 0 || _savedDecksOpt.Selected < 0) return;
                string fn = _savedDecksOpt.GetItemText(_savedDecksOpt.Selected);
                if (_kp.LoadDeckFromFile(fn, append: false, out string msg))
                {
                    _fileNameEdit.Text = fn;
                    _feedbackLabel.Text = msg;
                    RefreshAll();
                }
                else _feedbackLabel.Text = msg;
                _cardCanvas.GrabFocus();
            };
            fileRow.AddChild(loadBtn);

            var openDirBtn = new Button { Text = "Open Folder" };
            openDirBtn.Pressed += () => OS.ShellOpen(Keypunch029Runtime.GetCardDecksDirectory());
            fileRow.AddChild(openDirBtn);

            _feedbackLabel = new Label { Text = $"Type directly to punch 80-column cards • Enter = Release card to stacker • Tab = Skip • F2 = Dup • Decks saved in {Keypunch029Runtime.GetCardDecksDirectory()}", ClipText = true };
            _feedbackLabel.AddThemeFontSizeOverride("font_size", 11);
            _feedbackLabel.AddThemeColorOverride("font_color", new Color(0.75f, 0.88f, 0.98f));
            root.AddChild(_feedbackLabel);
        }

        private void AddFnBtn(HBoxContainer row, string label, Action onPress, bool accent = false)
        {
            var b = new Button { Text = label, CustomMinimumSize = new Vector2(82, 26) };
            b.AddThemeFontSizeOverride("font_size", 12);
            if (accent)
                b.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.16f, 0.48f, 0.30f), new Color(0.32f, 0.85f, 0.50f)));
            b.Pressed += () =>
            {
                onPress?.Invoke();
                RefreshAll();
                _cardCanvas.GrabFocus();
            };
            row.AddChild(b);
        }

        private void AddStackBtn(HBoxContainer row, string label, Action onPress)
        {
            var b = new Button { Text = label, FocusMode = FocusModeEnum.None };
            b.AddThemeFontSizeOverride("font_size", 11);
            b.Pressed += () => onPress?.Invoke();
            row.AddChild(b);
        }

        private int GetSelectedStackerIndex()
        {
            var sel = _stackerList.GetSelectedItems();
            return (sel != null && sel.Length > 0) ? sel[0] : -1;
        }

        private void OnProgramPresetSelected(long idx)
        {
            if (_syncingUi || _kp == null) return;
            _progCustomRow.Visible = idx == 4;
            switch (idx)
            {
                case 0: _kp.LoadProgramPreset("NONE"); break;
                case 1: _kp.LoadProgramPreset("JCL"); break;
                case 2: _kp.LoadProgramPreset("COBOL"); break;
                case 3: _kp.LoadProgramPreset("FORTRAN"); break;
                case 4:
                    _progCardEdit.Text = _kp.GetProgramCardText();
                    break;
            }
            if (_kp.ProgramControlEnabled)
                _kp.ExecuteProgramDrumAutoActions();
            RefreshAll();
            if (idx != 4) _cardCanvas.GrabFocus();
        }

        public void OpenForDevice(PlacedDeviceNode device)
        {
            _device = device;
            _kp = device?.Keypunch;
            if (_kp == null) return;

            _titleLabel.Text = $"{device.CatalogEntry.DisplayName}";
            _cardCanvas.Bind(_kp);
            RefreshSavedDecksList();
            Visible = true;
            _lastSeenVersion = -1;
            RefreshAll();
            _cardCanvas.GrabFocus();
        }

        private void RefreshSavedDecksList()
        {
            _savedDecksOpt.Clear();
            var files = Keypunch029Runtime.ListSavedDeckFiles();
            foreach (string f in files)
                _savedDecksOpt.AddItem(f);
        }

        private void RefreshAll(int preserveSelection = -1)
        {
            if (_kp == null) return;
            _lastSeenVersion = _kp.StateVersion;

            if (preserveSelection < 0)
                preserveSelection = GetSelectedStackerIndex();

            _syncingUi = true;
            _autoSkipDupChk.ButtonPressed = _kp.AutoSkipDupEnabled;
            _progCtrlChk.ButtonPressed = _kp.ProgramControlEnabled;
            _autoFeedChk.ButtonPressed = _kp.AutoFeedEnabled;
            _printChk.ButtonPressed = _kp.PrintEnabled;
            _progCardEdit.Text = _kp.GetProgramCardText();
            _syncingUi = false;

            string editTag = _kp.EditingDeckIndex >= 0 ? $" • Editing #{_kp.EditingDeckIndex + 1:0000}" : "";
            _statusLabel.Text = _kp.StatusText + editTag;
            _stackerCountLabel.Text = $"Output Stacker ({_kp.StackerDeck.Count} card(s) — double-click any card to pull back for editing)";

            _stackerList.Clear();
            for (int i = 0; i < _kp.StackerDeck.Count; i++)
            {
                string c = _kp.StackerDeck[i];
                _stackerList.AddItem($"{i + 1:0000} | {c.TrimEnd()}");
            }
            if (preserveSelection >= 0 && preserveSelection < _stackerList.ItemCount)
            {
                _stackerList.Select(preserveSelection);
                _stackerList.EnsureCurrentIsVisible();
            }

            _cardCanvas.QueueRedraw();
        }

        public override void _Process(double delta)
        {
            if (!Visible || _kp == null) return;
            if (_kp.StateVersion != _lastSeenVersion)
                RefreshAll();
        }

        public override void _Input(InputEvent @event)
        {
            if (!Visible || _kp == null) return;

            var focus = GetViewport()?.GuiGetFocusOwner();
            bool typingInField = focus == _fileNameEdit || focus == _progCardEdit;

            if (@event is InputEventKey key && key.Pressed)
            {
                if (key.Keycode == Key.Escape)
                {
                    if (typingInField)
                        _cardCanvas.GrabFocus();
                    else
                        CloseRequested?.Invoke();
                    GetViewport().SetInputAsHandled();
                    return;
                }

                if (typingInField) return;

                switch (key.Keycode)
                {
                    case Key.Enter:
                    case Key.KpEnter:
                        _kp.ReleaseCard();
                        MainframeAudioSynth.PlayKeyClick(this, DeviceModelType.Keypunch029);
                        RefreshAll();
                        GetViewport().SetInputAsHandled();
                        return;
                    case Key.Backspace:
                        _kp.Backspace();
                        MainframeAudioSynth.PlayKeyClick(this, DeviceModelType.Keypunch029);
                        RefreshAll();
                        GetViewport().SetInputAsHandled();
                        return;
                    case Key.Tab:
                        _kp.SkipField();
                        MainframeAudioSynth.PlayKeyClick(this, DeviceModelType.Keypunch029);
                        RefreshAll();
                        GetViewport().SetInputAsHandled();
                        return;
                    case Key.F2:
                        _kp.DuplicateKey();
                        RefreshAll();
                        GetViewport().SetInputAsHandled();
                        return;
                    case Key.Left:
                        _kp.MoveColumn(-1);
                        RefreshAll();
                        GetViewport().SetInputAsHandled();
                        return;
                    case Key.Right:
                        _kp.MoveColumn(1);
                        RefreshAll();
                        GetViewport().SetInputAsHandled();
                        return;
                    case Key.Home:
                        _kp.SetColumn(0);
                        RefreshAll();
                        GetViewport().SetInputAsHandled();
                        return;
                }

                if (!key.CtrlPressed && !key.AltPressed && key.Unicode >= 32 && key.Unicode <= 126)
                {
                    _kp.TypeChar((char)key.Unicode);
                    MainframeAudioSynth.PlayKeyClick(this, DeviceModelType.Keypunch029);
                    RefreshAll();
                    GetViewport().SetInputAsHandled();
                }
            }
        }
    }
}
