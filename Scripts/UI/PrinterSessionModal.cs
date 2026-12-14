using System;
using System.Collections.Generic;
using BullPen.Core;
using BullPen.Devices;
using BullPen.Room;
using Godot;

namespace BullPen.UI
{
    public partial class PrinterSessionModal : PanelContainer
    {
        private RoomManager _roomManager;
        private PlacedDeviceNode _device;

        private Label _titleLabel;
        private LineEdit _hostEdit;
        private SpinBox _portSpin;
        private OptionButton _protoOpt;
        private LineEdit _luEdit;
        private OptionButton _fontOpt;
        private Button _connectBtn;
        private bool _syncingUi;
        private Label _statusLabel;
        private ItemList _jobList;
        private ScrollContainer _paperScroll;
        private GreenbarPaperCanvas _paperCanvas;
        private string _latestRawText = "";
        private CheckBox _autoScrollCheck;
        private Label _feedbackLabel;

        private int _lastSeenVersion = -1;
        private int _lastSeenJobVersion = -1;
        private List<PrinterJobRecord> _jobsSnapshot = new List<PrinterJobRecord>();
        private int _selectedJobIndex = -1; // -1 = Live Stream, >=0 = index into _jobsSnapshot

        public event Action CloseRequested;

        public void Initialize(RoomManager roomManager)
        {
            _roomManager = roomManager;
            SetAnchorsPreset(LayoutPreset.Center);
            AnchorLeft = 0.08f;
            AnchorRight = 0.92f;
            AnchorTop = 0.07f;
            AnchorBottom = 0.93f;
            OffsetLeft = 0;
            OffsetRight = 0;
            OffsetTop = 0;
            OffsetBottom = 0;

            BuildUi();
        }

        private void BuildUi()
        {
            var root = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            root.AddThemeConstantOverride("separation", 8);
            AddChild(root);

            var hdrRow = new HBoxContainer();
            hdrRow.AddThemeConstantOverride("separation", 8);
            root.AddChild(hdrRow);

            _titleLabel = new Label { Text = "IBM LINE / CLUSTER PRINTER", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _titleLabel.AddThemeFontSizeOverride("font_size", 16);
            _titleLabel.AddThemeColorOverride("font_color", new Color(0.65f, 0.85f, 1.0f));
            hdrRow.AddChild(_titleLabel);

            _statusLabel = new Label { Text = "Offline", CustomMinimumSize = new Vector2(260, 0), HorizontalAlignment = HorizontalAlignment.Right };
            hdrRow.AddChild(_statusLabel);

            var closeBtn = new Button { Text = "Close (Esc)", CustomMinimumSize = new Vector2(105, 28) };
            closeBtn.Pressed += () => CloseRequested?.Invoke();
            hdrRow.AddChild(closeBtn);

            // TCP/IP connection bar
            var connRow = new HBoxContainer();
            connRow.AddThemeConstantOverride("separation", 6);
            root.AddChild(connRow);

            connRow.AddChild(new Label { Text = "Host:" });
            _hostEdit = new LineEdit { CustomMinimumSize = new Vector2(165, 0), PlaceholderText = "127.0.0.1", SelectAllOnFocus = true };
            _hostEdit.TextSubmitted += _ => { if (!_device.IsConnected) OnConnectTogglePressed(); };
            connRow.AddChild(_hostEdit);

            connRow.AddChild(new Label { Text = "Port:" });
            _portSpin = new SpinBox { MinValue = 1, MaxValue = 65535, Step = 1, UpdateOnTextChanged = true, CustomMinimumSize = new Vector2(92, 0) };
            _portSpin.GetLineEdit().SelectAllOnFocus = true;
            _portSpin.GetLineEdit().TextSubmitted += _ => { if (!_device.IsConnected) OnConnectTogglePressed(); };
            connRow.AddChild(_portSpin);

            connRow.AddChild(new Label { Text = "Protocol:" });
            _protoOpt = new OptionButton { CustomMinimumSize = new Vector2(175, 0) };
            _protoOpt.AddItem("Raw TCP (Sockdev)");
            _protoOpt.AddItem("TN3270E (IBM-3287-1)");
            _protoOpt.ItemSelected += idx =>
            {
                if (_luEdit != null) _luEdit.Editable = idx == 1;
            };
            connRow.AddChild(_protoOpt);

            connRow.AddChild(new Label { Text = "LU:" });
            _luEdit = new LineEdit { CustomMinimumSize = new Vector2(72, 0), PlaceholderText = "0C7" };
            connRow.AddChild(_luEdit);

            connRow.AddChild(new Label { Text = "Font:" });
            _fontOpt = new OptionButton { CustomMinimumSize = new Vector2(195, 0) };
            for (int i = 0; i < PrinterFontCatalog.Labels.Length; i++)
                _fontOpt.AddItem(PrinterFontCatalog.Labels[i]);
            _fontOpt.ItemSelected += OnPrintFontSelected;
            connRow.AddChild(_fontOpt);

            _connectBtn = new Button { Text = "Connect", CustomMinimumSize = new Vector2(100, 28) };
            _connectBtn.Pressed += OnConnectTogglePressed;
            connRow.AddChild(_connectBtn);

            // Split body: Left Completed Jobs / PDFs list + Right Greenbar Paper Viewer
            var bodyRow = new HBoxContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            bodyRow.AddThemeConstantOverride("separation", 8);
            root.AddChild(bodyRow);

            var jobsCol = new VBoxContainer { CustomMinimumSize = new Vector2(235, 0) };
            jobsCol.AddThemeConstantOverride("separation", 4);
            bodyRow.AddChild(jobsCol);

            var jobsHdr = new Label { Text = "Print Jobs (Auto-PDF)" };
            jobsHdr.AddThemeFontSizeOverride("font_size", 13);
            jobsHdr.AddThemeColorOverride("font_color", new Color(0.68f, 0.88f, 0.78f));
            jobsCol.AddChild(jobsHdr);

            _jobList = new ItemList
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SelectMode = ItemList.SelectModeEnum.Single
            };
            _jobList.ItemSelected += OnJobListSelected;
            _jobList.ItemActivated += OnJobListActivated;
            jobsCol.AddChild(_jobList);

            // Authentic Continuous-Form Greenbar Paper Printout View (mirrors Greenbar PDF output)
            var paperFrame = new PanelContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            paperFrame.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0.16f, 0.18f, 0.17f),
                BorderColor = new Color(0.32f, 0.44f, 0.38f),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                ContentMarginLeft = 6,
                ContentMarginRight = 6,
                ContentMarginTop = 6,
                ContentMarginBottom = 6
            });
            bodyRow.AddChild(paperFrame);

            _paperScroll = new ScrollContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            paperFrame.AddChild(_paperScroll);

            _paperCanvas = new GreenbarPaperCanvas
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            _paperScroll.AddChild(_paperCanvas);

            // Toolbar
            var toolRow = new HBoxContainer();
            toolRow.AddThemeConstantOverride("separation", 8);
            root.AddChild(toolRow);

            var saveTxtBtn = new Button { Text = "Save .txt" };
            saveTxtBtn.Pressed += () =>
            {
                if (_device?.Printer == null) return;
                bool ok = _device.Printer.SaveOutputText(_device.Data, out string msg);
                _feedbackLabel.Text = ok ? $"Saved TXT: {msg}" : msg;
            };
            toolRow.AddChild(saveTxtBtn);

            var viewPdfBtn = new Button { Text = "View Greenbar PDF" };
            viewPdfBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.14f, 0.46f, 0.28f), new Color(0.28f, 0.82f, 0.48f)));
            viewPdfBtn.Pressed += () =>
            {
                if (_device?.Printer == null) return;
                if (_selectedJobIndex >= 0 && _selectedJobIndex < _jobsSnapshot.Count)
                {
                    var job = _jobsSnapshot[_selectedJobIndex];
                    if (!string.IsNullOrEmpty(job.PdfPath) && System.IO.File.Exists(job.PdfPath))
                    {
                        _feedbackLabel.Text = $"Opening PDF: {job.PdfPath}";
                        OS.ShellOpen(job.PdfPath);
                        return;
                    }
                }
                bool ok = _device.Printer.ExportGreenbarPdf(_device.Data, _device.CatalogEntry, out string msg);
                _feedbackLabel.Text = ok ? $"Opening PDF: {msg}" : msg;
                if (ok && !string.IsNullOrEmpty(_device.Printer.LastSavedPath))
                    OS.ShellOpen(_device.Printer.LastSavedPath);
            };
            toolRow.AddChild(viewPdfBtn);

            var exportPdfBtn = new Button { Text = "Save Greenbar PDF" };
            exportPdfBtn.Pressed += () =>
            {
                if (_device?.Printer == null) return;
                bool ok = _device.Printer.ExportGreenbarPdf(_device.Data, _device.CatalogEntry, out string msg);
                _feedbackLabel.Text = ok ? $"Generated PDF: {msg}" : msg;
            };
            toolRow.AddChild(exportPdfBtn);

            var copyBtn = new Button { Text = "Copy Output" };
            copyBtn.Pressed += () =>
            {
                DisplayServer.ClipboardSet(_latestRawText ?? "");
                _feedbackLabel.Text = "Copied printout text to clipboard.";
            };
            toolRow.AddChild(copyBtn);

            var clearBtn = new Button { Text = "Clear Buffer" };
            clearBtn.Pressed += () =>
            {
                _device?.Printer?.ClearBuffer();
                _lastSeenVersion = -1;
                RefreshBufferView();
                _feedbackLabel.Text = "Cleared buffer.";
            };
            toolRow.AddChild(clearBtn);

            var folderBtn = new Button { Text = "Open Output Folder" };
            folderBtn.Pressed += () =>
            {
                if (_device?.Printer == null) return;
                string dir = _device.Printer.GetPrintoutsDirectory();
                OS.ShellOpen(dir);
            };
            toolRow.AddChild(folderBtn);

            _autoScrollCheck = new CheckBox { Text = "Auto-scroll", ButtonPressed = true };
            toolRow.AddChild(_autoScrollCheck);

            _feedbackLabel = new Label { Text = "", SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
            _feedbackLabel.AddThemeColorOverride("font_color", new Color(0.75f, 0.88f, 0.98f));
            toolRow.AddChild(_feedbackLabel);
        }

        public void OpenForDevice(PlacedDeviceNode device)
        {
            _device = device;
            if (_device?.Data == null || _device.Printer == null) return;

            var rec = _device.Data;
            var entry = _device.CatalogEntry;
            _syncingUi = true;
            _titleLabel.Text = $"{entry.DisplayName} [{rec.Label}]";
            _hostEdit.Text = rec.Host ?? "127.0.0.1";
            _portSpin.Value = rec.Port > 0 ? rec.Port : 1403;
            bool is3287 = string.Equals(rec.PrinterProtocol, "Tn3270E", StringComparison.OrdinalIgnoreCase);
            _protoOpt.Selected = is3287 ? 1 : 0;
            _luEdit.Text = rec.LuName ?? "";
            _luEdit.Editable = is3287;
            if (_fontOpt != null)
                _fontOpt.Selected = PrinterFontCatalog.IndexOfKey(rec.PrintFont);
            _syncingUi = false;
            _feedbackLabel.Text = "";
            _lastSeenVersion = -1;
            _lastSeenJobVersion = -1;
            _selectedJobIndex = -1;

            ApplySelectedPreviewFont();

            Visible = true;
            RefreshJobList();
            RefreshBufferView();
            SyncStatusUi();
        }

        private void OnPrintFontSelected(long idx)
        {
            if (_syncingUi || _device?.Data == null) return;
            int i = (int)idx;
            _device.Data.PrintFont = PrinterFontCatalog.KeyAtIndex(i);
            _roomManager?.SaveActiveLayout();
            ApplySelectedPreviewFont();
            if (_feedbackLabel != null && i >= 0 && i < PrinterFontCatalog.Labels.Length)
                _feedbackLabel.Text = $"Print font: {PrinterFontCatalog.Labels[i]} (applied to preview & future PDFs).";
        }

        private void ApplySelectedPreviewFont()
        {
            if (_device?.Data == null || _device.CatalogEntry == null) return;
            bool isDotMatrix = _device.CatalogEntry.ModelType == DeviceModelType.Printer3287 ||
                               _device.CatalogEntry.ModelType == DeviceModelType.PrinterProprinterXl;
            Font chosenFont = PrinterFontCatalog.LoadGodotFont(_device.Data.PrintFont, isDotMatrix);
            _paperCanvas?.SetPrinterFont(chosenFont, 13);
        }

        private void OnJobListSelected(long idx)
        {
            int i = (int)idx;
            _selectedJobIndex = i <= 0 ? -1 : i - 1;
            _lastSeenVersion = -1;
            RefreshBufferView();
        }

        private void OnJobListActivated(long idx)
        {
            int i = (int)idx;
            if (i <= 0) return;
            int jIdx = i - 1;
            if (jIdx >= 0 && jIdx < _jobsSnapshot.Count)
            {
                var job = _jobsSnapshot[jIdx];
                if (!string.IsNullOrEmpty(job.PdfPath) && System.IO.File.Exists(job.PdfPath))
                {
                    _feedbackLabel.Text = $"Opening PDF: {job.PdfPath}";
                    OS.ShellOpen(job.PdfPath);
                }
            }
        }

        private void RefreshJobList()
        {
            if (_device?.Printer == null || _jobList == null) return;
            int jVer = _device.Printer.JobListVersion;
            if (jVer == _lastSeenJobVersion && _jobList.ItemCount > 0) return;
            _lastSeenJobVersion = jVer;

            _jobsSnapshot = _device.Printer.GetCompletedJobsSnapshot();
            _jobList.Clear();
            _jobList.AddItem("Live Stream (Current)");
            for (int i = 0; i < _jobsSnapshot.Count; i++)
            {
                var j = _jobsSnapshot[i];
                string label = $"{j.JobId} • {j.JobName}\n{j.UserId} • {j.PageCount} pg • {j.CompletedAt:HH:mm:ss}";
                _jobList.AddItem(label);
            }

            if (_selectedJobIndex >= _jobsSnapshot.Count)
                _selectedJobIndex = -1;
            _jobList.Select(_selectedJobIndex < 0 ? 0 : _selectedJobIndex + 1);
        }

        private async void OnConnectTogglePressed()
        {
            if (_device?.Printer == null) return;
            if (_device.IsConnected)
            {
                _device.Disconnect();
                SyncStatusUi();
                return;
            }

            _portSpin.Apply();
            string host = string.IsNullOrWhiteSpace(_hostEdit.Text) ? "127.0.0.1" : _hostEdit.Text.Trim();
            int port = int.TryParse(_portSpin.GetLineEdit().Text.Trim(), out int parsedPort) && parsedPort >= 1 && parsedPort <= 65535
                ? parsedPort
                : (int)_portSpin.Value;
            _portSpin.Value = port;
            string proto = _protoOpt.Selected == 1 ? "Tn3270E" : "RawTcp";
            string lu = _luEdit.Text.Trim();

            _roomManager.UpdateDeviceConnection(_device.Data.Id, host, port, lu, proto, _device.Data.AutoConnect);
            _connectBtn.Disabled = true;
            _connectBtn.Text = "Connecting...";
            await _device.ConnectAsync();
            _connectBtn.Disabled = false;
            _lastSeenVersion = -1;
            RefreshBufferView();
            SyncStatusUi();
        }

        private void SyncStatusUi()
        {
            if (_device?.Printer == null) return;
            bool conn = _device.IsConnected;
            _connectBtn.Text = _device.IsConnecting ? "Connecting..." : (conn ? "Disconnect" : "Connect");
            _statusLabel.Text = $"{_device.Printer.StatusText}  •  {_device.Printer.TotalLinesReceived:N0} lines";
            _statusLabel.AddThemeColorOverride("font_color",
                conn ? new Color(0.45f, 0.95f, 0.55f) : new Color(0.95f, 0.72f, 0.35f));
        }

        private void RefreshBufferView()
        {
            if (_device?.Printer == null) return;

            if (_selectedJobIndex >= 0 && _selectedJobIndex < _jobsSnapshot.Count)
            {
                if (_lastSeenVersion == -2 - _selectedJobIndex) return;
                _lastSeenVersion = -2 - _selectedJobIndex;
                var job = _jobsSnapshot[_selectedJobIndex];
                _latestRawText = job.RawText ?? "";
                _paperCanvas?.SetPrintoutText(_latestRawText);
                _feedbackLabel.Text = $"Job {job.JobId} ({job.JobName}) • User: {job.UserId} • {job.DetectedOs} • {job.PageCount} pg • PDF saved";
                return;
            }

            int ver = _device.Printer.BufferVersion;
            if (ver == _lastSeenVersion) return;
            _lastSeenVersion = ver;
            _latestRawText = _device.Printer.GetLiveOutputText(_device.Data, _device.CatalogEntry) ?? "";
            _paperCanvas?.SetPrintoutText(_latestRawText);
            if (_autoScrollCheck.ButtonPressed && _paperScroll != null)
            {
                Callable.From(() =>
                {
                    if (!GodotObject.IsInstanceValid(_paperScroll)) return;
                    var vbar = _paperScroll.GetVScrollBar();
                    if (vbar != null) _paperScroll.ScrollVertical = (int)vbar.MaxValue;
                }).CallDeferred();
            }
        }

        public override void _Process(double delta)
        {
            if (!Visible || _device?.Printer == null) return;
            RefreshJobList();
            RefreshBufferView();
            SyncStatusUi();
        }

        /// <summary>
        /// Custom 2D canvas that renders live printer output on continuous-form Greenbar paper
        /// (alternating 3-line pale-green bars, hairline rules, left/right tractor-feed pinholes,
        /// vertical tear perforations, and page-fold rules) using the printer's authentic font.
        /// </summary>
        private sealed partial class GreenbarPaperCanvas : Control
        {
            private const float LineHeight = 18f;
            private const float MarginX = 44f;
            private const float TopPad = 14f;
            private const float BottomPad = 24f;
            private const int LinesPerPage = 66;

            private static readonly Color PaperWhite = new Color(0.972f, 0.984f, 0.964f);
            private static readonly Color GreenBar   = new Color(0.845f, 0.935f, 0.855f);
            private static readonly Color RuleGreen  = new Color(0.640f, 0.800f, 0.665f);
            private static readonly Color PerfLine   = new Color(0.720f, 0.780f, 0.730f);
            private static readonly Color HoleFill   = new Color(0.180f, 0.200f, 0.190f);
            private static readonly Color HoleRim    = new Color(0.660f, 0.710f, 0.670f);
            private static readonly Color InkColor   = new Color(0.105f, 0.125f, 0.110f);

            private Font _font;
            private int _fontSize = 13;
            private string[] _lines = Array.Empty<string>();
            private int _maxCols = 132;

            public void SetPrinterFont(Font font, int fontSize)
            {
                _font = font;
                _fontSize = fontSize;
                UpdateCanvasSize();
                QueueRedraw();
            }

            public void SetPrintoutText(string text)
            {
                if (string.IsNullOrEmpty(text))
                {
                    _lines = Array.Empty<string>();
                    _maxCols = 132;
                }
                else
                {
                    string normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");
                    _lines = normalized.Split('\n');
                    int mc = 132;
                    for (int i = 0; i < _lines.Length; i++)
                    {
                        if (_lines[i].Length > mc) mc = _lines[i].Length;
                    }
                    _maxCols = Math.Min(mc, 220);
                }
                UpdateCanvasSize();
                QueueRedraw();
            }

            private void UpdateCanvasSize()
            {
                Font f = _font ?? ThemeDB.FallbackFont;
                float charW = f != null ? f.GetStringSize("M", HorizontalAlignment.Left, -1, _fontSize).X : 8f;
                if (charW < 4f) charW = 8f;
                float w = MarginX * 2f + _maxCols * charW + 24f;
                int displayLines = Math.Max(36, _lines.Length);
                float h = TopPad + displayLines * LineHeight + BottomPad;
                CustomMinimumSize = new Vector2(w, h);
            }

            public override void _Draw()
            {
                float w = Math.Max(Size.X, CustomMinimumSize.X);
                float h = Math.Max(Size.Y, CustomMinimumSize.Y);

                // Base paper sheet
                DrawRect(new Rect2(0, 0, w, h), PaperWhite);

                // Alternating 3-line greenbar bands across printable area
                float bandLeft = MarginX - 8f;
                float bandWidth = Math.Max(100f, w - (MarginX - 8f) * 2f);
                int totalBands = Mathf.CeilToInt((h - TopPad) / (LineHeight * 3f)) + 1;
                for (int b = 0; b < totalBands; b++)
                {
                    float by = TopPad + b * (LineHeight * 3f);
                    if ((b & 1) == 0)
                        DrawRect(new Rect2(bandLeft, by, bandWidth, LineHeight * 3f), GreenBar);
                    DrawLine(new Vector2(bandLeft, by), new Vector2(bandLeft + bandWidth, by), RuleGreen, 1f);
                }

                // Vertical tractor-feed perforation tear lines + sprocket pinholes on left & right margins
                float perfL = MarginX - 12f;
                float perfR = w - (MarginX - 12f);
                DrawDashedLine(new Vector2(perfL, 0), new Vector2(perfL, h), PerfLine, 1f, 5f);
                DrawDashedLine(new Vector2(perfR, 0), new Vector2(perfR, h), PerfLine, 1f, 5f);

                float holeLX = MarginX * 0.42f;
                float holeRX = w - MarginX * 0.42f;
                for (float hy = TopPad + 12f; hy < h - 10f; hy += LineHeight * 2f)
                {
                    DrawCircle(new Vector2(holeLX, hy), 4.2f, HoleRim);
                    DrawCircle(new Vector2(holeLX, hy), 3.3f, HoleFill);
                    DrawCircle(new Vector2(holeRX, hy), 4.2f, HoleRim);
                    DrawCircle(new Vector2(holeRX, hy), 3.3f, HoleFill);
                }

                // Draw printout lines + horizontal page-fold perforation rules
                Font f = _font ?? ThemeDB.FallbackFont;
                if (f == null || _lines.Length == 0) return;

                float ascent = f.GetAscent(_fontSize);
                for (int i = 0; i < _lines.Length; i++)
                {
                    float yTop = TopPad + i * LineHeight;
                    if (i > 0 && (i % LinesPerPage == 0 || _lines[i].IndexOf('\f') >= 0))
                    {
                        DrawDashedLine(new Vector2(0, yTop - 1f), new Vector2(w, yTop - 1f), PerfLine, 1.2f, 8f);
                    }

                    string line = _lines[i].Replace("\f", "");
                    if (line.Length == 0) continue;
                    DrawString(f, new Vector2(MarginX, yTop + ascent + 1f), line, HorizontalAlignment.Left, -1, _fontSize, InkColor);
                }
            }
        }
    }
}
