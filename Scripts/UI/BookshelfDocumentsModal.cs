using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BullPen.Core;
using Godot;

namespace BullPen.UI
{
    /// <summary>
    /// Reference Manuals Library modal opened when clicking or pressing E on an
    /// IBM Reference Manuals Bookshelf. Lists .pdf, .txt, .md, .log, and .html files
    /// from the portable Documents\ directory beside BullPen.exe, with live search,
    /// inline preview for text/markdown manuals, and one-click external viewer launch.
    /// </summary>
    public partial class BookshelfDocumentsModal : PanelContainer
    {
        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".txt", ".md", ".log", ".htm", ".html", ".jcl", ".asm", ".cob", ".pli"
        };

        private Label _pathLabel;
        private LineEdit _searchEdit;
        private ItemList _fileList;
        private TextEdit _previewText;
        private Label _statusLabel;
        private Button _openExternalBtn;

        private readonly List<string> _allFiles = new List<string>();
        private readonly List<string> _filteredFiles = new List<string>();
        private string _selectedPath = "";

        public event Action CloseRequested;

        public void Initialize()
        {
            SetAnchorsPreset(LayoutPreset.Center);
            AnchorLeft = 0.10f;
            AnchorRight = 0.90f;
            AnchorTop = 0.08f;
            AnchorBottom = 0.92f;
            OffsetLeft = 0;
            OffsetRight = 0;
            OffsetTop = 0;
            OffsetBottom = 0;

            BuildUi();
            Visible = false;
        }

        public void OpenLibrary()
        {
            EnsureDocumentsFolder();
            RefreshDocumentsList();
            Visible = true;
            MoveToFront();
        }

        private static void EnsureDocumentsFolder()
        {
            string dir = ProfileManager.DocumentsRoot;
            if (!Directory.Exists(dir))
            {
                try { Directory.CreateDirectory(dir); } catch { }
            }
            string readme = Path.Combine(dir, "README.txt");
            if (Directory.Exists(dir) && !File.Exists(readme))
            {
                try
                {
                    File.WriteAllText(readme,
                        "BullPen Reference Manuals Library\n" +
                        "=================================\n" +
                        "Place any .pdf, .txt, .md, .jcl, or .html reference manuals in this Documents folder\n" +
                        "(subfolders are supported too).\n\n" +
                        "Click or press E on any IBM Reference Manuals Bookshelf in the 3D room to browse,\n" +
                        "preview text manuals inline, or launch PDFs in your default viewer.\n");
                }
                catch { }
            }
        }

        private void BuildUi()
        {
            var root = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            root.AddThemeConstantOverride("separation", 8);
            AddChild(root);

            // Header bar
            var hdr = new HBoxContainer();
            hdr.AddThemeConstantOverride("separation", 8);
            root.AddChild(hdr);

            var title = new Label
            {
                Text = "IBM REFERENCE MANUALS & DOCUMENTS LIBRARY",
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            title.AddThemeFontSizeOverride("font_size", 15);
            title.AddThemeColorOverride("font_color", new Color(0.62f, 0.86f, 1.0f));
            hdr.AddChild(title);

            var openDirBtn = new Button { Text = "Open Documents Folder", CustomMinimumSize = new Vector2(162, 28) };
            openDirBtn.Pressed += () =>
            {
                EnsureDocumentsFolder();
                OS.ShellOpen(ProfileManager.DocumentsRoot);
            };
            hdr.AddChild(openDirBtn);

            var refreshBtn = new Button { Text = "Refresh", CustomMinimumSize = new Vector2(76, 28) };
            refreshBtn.Pressed += RefreshDocumentsList;
            hdr.AddChild(refreshBtn);

            var closeBtn = new Button { Text = "Close (Esc)", CustomMinimumSize = new Vector2(96, 28) };
            closeBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.50f, 0.16f, 0.18f), new Color(0.86f, 0.36f, 0.38f)));
            closeBtn.Pressed += () => CloseRequested?.Invoke();
            hdr.AddChild(closeBtn);

            // Folder path + search bar
            var toolRow = new HBoxContainer();
            toolRow.AddThemeConstantOverride("separation", 8);
            root.AddChild(toolRow);

            _pathLabel = new Label
            {
                Text = ProfileManager.DocumentsRoot,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true
            };
            _pathLabel.AddThemeFontSizeOverride("font_size", 11);
            _pathLabel.AddThemeColorOverride("font_color", new Color(0.68f, 0.78f, 0.88f));
            toolRow.AddChild(_pathLabel);

            _searchEdit = new LineEdit
            {
                PlaceholderText = "Filter manuals...",
                CustomMinimumSize = new Vector2(240, 26),
                ClearButtonEnabled = true
            };
            _searchEdit.TextChanged += _ => ApplyFilter();
            toolRow.AddChild(_searchEdit);

            // Split pane: left file list, right preview / launch pane
            var split = new HSplitContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            root.AddChild(split);

            _fileList = new ItemList
            {
                CustomMinimumSize = new Vector2(300, 0),
                SizeFlagsVertical = SizeFlags.ExpandFill
            };
            _fileList.ItemSelected += idx => SelectDocument((int)idx);
            _fileList.ItemActivated += idx =>
            {
                SelectDocument((int)idx);
                OpenSelectedExternal();
            };
            split.AddChild(_fileList);

            var rightVBox = new VBoxContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            rightVBox.AddThemeConstantOverride("separation", 6);
            split.AddChild(rightVBox);

            var actRow = new HBoxContainer();
            actRow.AddThemeConstantOverride("separation", 8);
            rightVBox.AddChild(actRow);

            _statusLabel = new Label
            {
                Text = "Select a manual on the left to preview or open.",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true
            };
            _statusLabel.AddThemeColorOverride("font_color", new Color(0.84f, 0.92f, 1.0f));
            actRow.AddChild(_statusLabel);

            _openExternalBtn = new Button
            {
                Text = "Open in External Viewer",
                Disabled = true,
                CustomMinimumSize = new Vector2(172, 28)
            };
            _openExternalBtn.AddThemeStyleboxOverride("normal", UiThemeFactory.MakeAccentButton(new Color(0.14f, 0.46f, 0.28f), new Color(0.30f, 0.84f, 0.50f)));
            _openExternalBtn.Pressed += OpenSelectedExternal;
            actRow.AddChild(_openExternalBtn);

            _previewText = new TextEdit
            {
                Editable = false,
                WrapMode = TextEdit.LineWrappingMode.Boundary,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            if (ResourceLoader.Exists("res://Assets/Fonts/ibmplexmono.ttf"))
            {
                var mono = ResourceLoader.Load<Font>("res://Assets/Fonts/ibmplexmono.ttf");
                if (mono != null) _previewText.AddThemeFontOverride("font", mono);
            }
            _previewText.AddThemeFontSizeOverride("font_size", 12);
            rightVBox.AddChild(_previewText);
        }

        private void RefreshDocumentsList()
        {
            _allFiles.Clear();
            string rootDir = ProfileManager.DocumentsRoot;
            if (_pathLabel != null)
            {
                _pathLabel.Text = $"Documents Folder: {rootDir}";
                _pathLabel.TooltipText = rootDir;
            }

            if (Directory.Exists(rootDir))
            {
                try
                {
                    foreach (string full in Directory.EnumerateFiles(rootDir, "*.*", SearchOption.AllDirectories))
                    {
                        string ext = Path.GetExtension(full);
                        if (SupportedExtensions.Contains(ext))
                            _allFiles.Add(full);
                    }
                    _allFiles.Sort(StringComparer.OrdinalIgnoreCase);
                }
                catch (Exception ex)
                {
                    GD.PushWarning($"[BookshelfDocumentsModal] Error scanning Documents: {ex.Message}");
                }
            }

            ApplyFilter();
        }

        private void ApplyFilter()
        {
            _filteredFiles.Clear();
            _fileList.Clear();
            string query = (_searchEdit?.Text ?? "").Trim();
            string rootDir = ProfileManager.DocumentsRoot;

            foreach (string full in _allFiles)
            {
                string rel = full.StartsWith(rootDir, StringComparison.OrdinalIgnoreCase)
                    ? full.Substring(rootDir.Length).TrimStart('\\', '/')
                    : Path.GetFileName(full);
                if (!string.IsNullOrEmpty(query) && rel.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                _filteredFiles.Add(full);
                string extTag = Path.GetExtension(full).TrimStart('.').ToUpperInvariant();
                _fileList.AddItem($"[{extTag}]  {rel}");
            }

            if (_filteredFiles.Count == 0)
            {
                _selectedPath = "";
                _openExternalBtn.Disabled = true;
                _statusLabel.Text = _allFiles.Count == 0
                    ? "No reference manuals found yet. Drop .pdf / .txt / .md files into the Documents folder."
                    : $"No manuals match '{query}'.";
                _previewText.Text = $"Place IBM reference manuals (.pdf, .txt, .md, .jcl, .html) into:\n  {rootDir}\n\nThen click Refresh (or Open Documents Folder).";
            }
            else
            {
                _fileList.Select(0);
                SelectDocument(0);
            }
        }

        private void SelectDocument(int index)
        {
            if (index < 0 || index >= _filteredFiles.Count)
            {
                _selectedPath = "";
                _openExternalBtn.Disabled = true;
                return;
            }

            _selectedPath = _filteredFiles[index];
            _openExternalBtn.Disabled = false;

            var fi = new FileInfo(_selectedPath);
            string ext = fi.Extension.ToLowerInvariant();
            double kb = fi.Length / 1024.0;
            string sizeStr = kb >= 1024.0 ? $"{kb / 1024.0:0.00} MB" : $"{kb:0.0} KB";
            _statusLabel.Text = $"{fi.Name}  ({sizeStr})  •  Double-click or press Open to view externally";

            if (ext == ".pdf" || ext == ".htm" || ext == ".html")
            {
                _previewText.Text =
                    $"Document: {fi.Name}\n" +
                    $"Type:     {ext.TrimStart('.').ToUpperInvariant()}\n" +
                    $"Size:     {sizeStr}\n" +
                    $"Path:     {_selectedPath}\n\n" +
                    "Click 'Open in External Viewer' (or double-click the entry on the left) to open this manual in your system PDF/document viewer.";
            }
            else
            {
                try
                {
                    const int maxPreviewChars = 250000;
                    string txt = File.ReadAllText(_selectedPath);
                    if (txt.Length > maxPreviewChars)
                        txt = txt.Substring(0, maxPreviewChars) + "\n\n... [Truncated for inline preview — click 'Open in External Viewer' to view full file] ...";
                    _previewText.Text = txt;
                }
                catch (Exception ex)
                {
                    _previewText.Text = $"Could not read preview: {ex.Message}";
                }
            }
        }

        private void OpenSelectedExternal()
        {
            if (string.IsNullOrEmpty(_selectedPath) || !File.Exists(_selectedPath)) return;
            OS.ShellOpen(_selectedPath);
        }

        public override void _Input(InputEvent @event)
        {
            if (!Visible) return;
            if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
            {
                CloseRequested?.Invoke();
                GetViewport().SetInputAsHandled();
            }
        }
    }
}
