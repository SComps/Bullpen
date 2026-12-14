using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace BullPen.Core
{
    public enum MainframeOsType
    {
        Mvs38j,
        Zos,
        Vm370,
        Vmsp,
        Zvm73,
        Generic
    }

    public enum PdfShadingColor
    {
        Green,
        Blue,
        None
    }

    public sealed class MainframeJobInfo
    {
        public string JobName { get; set; } = "UnknownJob";
        public string JobId { get; set; } = "0000";
        public string UserId { get; set; } = "UnknownUser";

        public void ApplyFallbacks(string devName)
        {
            if (string.IsNullOrWhiteSpace(JobName) || string.Equals(JobName, "UNKNOWNJOB", StringComparison.OrdinalIgnoreCase))
                JobName = "UNKNOWN";
            if (string.IsNullOrWhiteSpace(JobId) || JobId == "0000")
                JobId = DateTime.Now.ToString("HHmmss-ffff", CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(UserId) || string.Equals(UserId, "UNKNOWNUSER", StringComparison.OrdinalIgnoreCase))
                UserId = string.IsNullOrWhiteSpace(devName) ? "SYSTEM" : devName;
        }
    }

    public sealed class MainframeOsProfile
    {
        public MainframeOsType Os { get; }
        public string ConfigKey { get; }
        public string DisplayName { get; }
        public float DefaultFirstLinePt { get; }
        public int DefaultLinesPerPage { get; }
        public int DefaultStartLine { get; }

        public MainframeOsProfile(MainframeOsType os, string configKey, string displayName, float firstLinePt, int linesPerPage, int startLine)
        {
            Os = os;
            ConfigKey = configKey;
            DisplayName = displayName;
            DefaultFirstLinePt = firstLinePt;
            DefaultLinesPerPage = linesPerPage;
            DefaultStartLine = startLine;
        }

        public MainframeJobInfo ExtractJobInformation(List<string> lines, string devName)
        {
            var info = new MainframeJobInfo();
            if (lines == null)
            {
                info.ApplyFallbacks(devName);
                return info;
            }

            switch (Os)
            {
                case MainframeOsType.Mvs38j:
                    ExtractMvs38j(lines, info);
                    break;
                case MainframeOsType.Zos:
                    ExtractZos(lines, info);
                    break;
                case MainframeOsType.Vm370:
                    ExtractVm370(lines, info);
                    break;
                case MainframeOsType.Vmsp:
                    ExtractVmsp(lines, info);
                    break;
                case MainframeOsType.Zvm73:
                    ExtractZvm73(lines, info);
                    break;
                default:
                    info.JobName = "GENERIC";
                    info.JobId = DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture);
                    info.UserId = !string.IsNullOrWhiteSpace(devName) ? devName : "OUTPUT";
                    break;
            }

            info.ApplyFallbacks(devName);
            return info;
        }

        private static void ExtractMvs38j(List<string> lines, MainframeJobInfo info)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                string line = (lines[i] ?? "").ToUpperInvariant().Trim();
                if (line.Length == 0) continue;
                var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 0 && parts[0].StartsWith("****", StringComparison.Ordinal))
                {
                    if (parts.Length > 3) info.JobId = $"{parts[2]} {parts[3]}";
                    if (parts.Length > 4) info.JobName = parts[4];
                    if (parts.Length > 7) info.UserId = parts[parts.Length - 7];
                }
            }
        }

        private static void ExtractZos(List<string> lines, MainframeJobInfo info)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                string line = (lines[i] ?? "").ToUpperInvariant().Trim();
                if (line.Length == 0) continue;
                var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 0 && parts[0].StartsWith("*", StringComparison.Ordinal))
                {
                    if (parts.Length > 2 && parts[1] == "JOBID:") info.JobId = parts[2];
                    if (parts.Length > 3 && parts[1] == "JOB" && parts[2] == "NAME:") info.JobName = parts[3];
                    if (parts.Length > 3 && parts[1] == "USER" && parts[2] == "ID:") info.UserId = parts[3];
                }
            }
        }

        private static void ExtractVm370(List<string> lines, MainframeJobInfo info)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                string line = (lines[i] ?? "").ToUpperInvariant().Trim();
                if (line.Length == 0) continue;
                var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 2)
                {
                    if (parts[0] == "LOCATION" && parts[1] == "USERID" && parts.Length > 3)
                        info.UserId = parts[3];
                    if (parts[0] == "SPOOL" && parts[1] == "FILE" && parts[2] == "NAME" && parts.Length > 5)
                        info.JobName = $"{parts[4]}.{parts[5]}";
                    if (parts[0] == "SPOOL" && parts[1] == "FILE" && parts[2] == "ID" && parts.Length > 3)
                        info.JobId = parts[3];
                }
            }
        }

        private static void ExtractVmsp(List<string> lines, MainframeJobInfo info)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                string line = (lines[i] ?? "").ToUpperInvariant().Trim();
                if (line.Length == 0) continue;
                var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 4)
                {
                    if (parts[2] == "USERID" && parts[3] == "ORIGIN")
                        info.UserId = parts[0];
                    if (parts[2] == "FILENAME" && parts[3] == "FILETYPE")
                        info.JobName = $"{parts[0]}.{parts[1]}";
                    if (parts[2] == "SPOOLID")
                        info.JobId = parts[0];
                }
            }
        }

        private static void ExtractZvm73(List<string> lines, MainframeJobInfo info)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                string trimmed = (lines[i] ?? "").Trim();
                if (trimmed.Length == 0) continue;

                var parts = trimmed.Split(new[] { "  " }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;

                string first = parts[0].Trim();
                string second = parts[1].Trim();
                if (first.Length == 0 || !string.Equals(first, second, StringComparison.Ordinal))
                    continue;

                string rest = string.Join("  ", parts, 2, parts.Length - 2);
                if (rest.IndexOf("FILE NAME/TYPE=", StringComparison.Ordinal) >= 0)
                {
                    var fm = Regex.Match(rest, @"FILE NAME/TYPE=\s+(\S+)\s+(\S+)");
                    if (fm.Success)
                        info.JobName = $"{fm.Groups[1].Value.Trim()}.{fm.Groups[2].Value.Trim()}";

                    var om = Regex.Match(rest, @"ORIGINID=\s+(\S+)");
                    if (om.Success)
                        info.UserId = om.Groups[1].Value.Trim();
                }

                if (rest.IndexOf("SPID=", StringComparison.Ordinal) >= 0)
                {
                    var sm = Regex.Match(rest, @"SPID=\s+(\d+)");
                    if (sm.Success)
                        info.JobId = sm.Groups[1].Value.Trim();
                }

                if (string.IsNullOrEmpty(info.UserId) || info.UserId == "UnknownUser")
                    info.UserId = first;
            }
        }
    }

    public static class MainframeOsProfiles
    {
        public static readonly MainframeOsProfile[] All =
        {
            new MainframeOsProfile(MainframeOsType.Mvs38j,  "MVS38J",  "MVS 3.8j", 45f, 66, 5),
            new MainframeOsProfile(MainframeOsType.Zos,     "ZOS",     "z/OS",     46f, 66, 5),
            new MainframeOsProfile(MainframeOsType.Vm370,   "VM370",   "VM/370",    7f, 66, 2),
            new MainframeOsProfile(MainframeOsType.Vmsp,    "VMSP",    "VM/SP",     7f, 66, 0),
            new MainframeOsProfile(MainframeOsType.Zvm73,   "ZVM73",   "z/VM 7.3", 24f, 66, 2),
            new MainframeOsProfile(MainframeOsType.Generic, "GENERIC", "Generic",  10f, 66, 0),
        };

        public static MainframeOsProfile Get(MainframeOsType os)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].Os == os) return All[i];
            return All[0];
        }

        public static MainframeOsProfile Parse(string key)
        {
            string k = (key ?? "").Trim();
            for (int i = 0; i < All.Length; i++)
            {
                if (string.Equals(All[i].ConfigKey, k, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(All[i].DisplayName, k, StringComparison.OrdinalIgnoreCase))
                    return All[i];
            }
            return All[0];
        }

        public static PdfShadingColor ParseShading(string key)
        {
            string k = (key ?? "").Trim();
            if (string.Equals(k, "Blue", StringComparison.OrdinalIgnoreCase)) return PdfShadingColor.Blue;
            if (string.Equals(k, "None", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(k, "Plain", StringComparison.OrdinalIgnoreCase)) return PdfShadingColor.None;
            return PdfShadingColor.Green;
        }
    }

    /// <summary>
    /// Pure C# PDF 1.4 greenbar/bluebar mainframe line-printer renderer with embedded
    /// TrueType monospace font (IBM Plex Mono) — zero external dependencies.
    /// Ported from Flashback's RenderPDF / Devs / OsProfiles pipeline for IBM OS print streams.
    /// </summary>
    public static class GreenbarPdfRenderer
    {
        public sealed class RenderOptions
        {
            public MainframeOsType Os = MainframeOsType.Mvs38j;
            public PdfShadingColor Shading = PdfShadingColor.Green;
            public int Orientation = 0; // 0 = Landscape 14.875x11" (132 col), 1 = Portrait 8.5x11" (80 col)
            public float FirstLineOverridePt = -1f; // < 0 uses OS profile default
            public int LinesPerPageOverride = 0;    // <= 0 uses OS profile default
            public string Title = "PrintJob";
            public string TargetFilePath = "out.pdf";
            public byte[] TrueTypeFontBytes;
        }

        private static readonly Regex SanitizeRegex = new Regex(@"[^\x20-\x7E\x0C\x0D\u00A0\u00A2\u00A9\u00AC]", RegexOptions.Compiled);
        private static readonly char[] BoxRuleMarkers = { '\u00D0', '\u00AF', '\u00BF', '\u00A8', '\u00D7' };
        private static readonly char[] BoxRuleChars = { '\u00D0', '\u00AF', '\u00BF', '\u00A8', '\u00D7', '|', '\u00A6', ']' };

        public static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "UNKNOWN";
            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw.Trim())
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.')
                    sb.Append(c);
                else if (c == ' ')
                    sb.Append('_');
            }
            string result = sb.ToString().Trim('.', '_', '-');
            return string.IsNullOrEmpty(result) ? "UNKNOWN" : result;
        }

        /// <summary>
        /// Splits a Latin-1 decoded Hercules printer stream into physical lines, preserving CR (0x0D)
        /// inside lines for overprinting and emitting standalone FF ("\f") page-break entries.
        /// </summary>
        public static List<string> SplitDocumentStreamToLines(string documentData, MainframeOsType os)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(documentData))
                return lines;

            var currentLine = new StringBuilder();
            int ignoreChars = 0;

            for (int i = 0; i < documentData.Length; i++)
            {
                char c = documentData[i];
                if (ignoreChars > 0)
                {
                    ignoreChars--;
                    continue;
                }

                switch (c)
                {
                    case '\r':
                        if (os == MainframeOsType.Mvs38j || os == MainframeOsType.Vm370 ||
                            os == MainframeOsType.Vmsp || os == MainframeOsType.Zvm73)
                        {
                            currentLine.Append(c);
                        }
                        break;
                    case '\n':
                        lines.Add(currentLine.Length > 0 ? currentLine.ToString() : " ");
                        currentLine.Clear();
                        break;
                    case '\f':
                        if (currentLine.Length > 0)
                        {
                            lines.Add(currentLine.ToString());
                            currentLine.Clear();
                        }
                        lines.Add("\f");
                        break;
                    case '\x1B':
                        ignoreChars = 2;
                        break;
                    default:
                        currentLine.Append(c);
                        break;
                }
            }

            if (currentLine.Length > 0)
                lines.Add(currentLine.ToString().Replace("\r\n", "\n"));

            // Strip trailing end-of-job FF so we don't append a blank final page
            while (lines.Count > 0 && lines[lines.Count - 1] == "\f")
                lines.RemoveAt(lines.Count - 1);

            return lines;
        }

        /// <summary>
        /// Hercules default-codepage clean-up (MVS 3.8j, VM/370, VM/SP, z/VM 7.3):
        /// converts IBM print-train box-rule lines to '*', broken bar '¦' to '|',
        /// and applies virtual1403/Flashback character fix-ups.
        /// </summary>
        public static string NormalizeHerculesDefault(string line)
        {
            if (string.IsNullOrEmpty(line)) return line;

            bool isBoxRule = line.IndexOfAny(BoxRuleMarkers) >= 0;
            var sb = new StringBuilder(line.Length);

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                int code = c;
                if (code == 0xFF) continue;

                if (isBoxRule && (Array.IndexOf(BoxRuleChars, c) >= 0 || code >= 0x80))
                {
                    sb.Append('*');
                    continue;
                }

                switch (code)
                {
                    case 0xA6: sb.Append('|'); break;       // ¦ -> |
                    case 0x5E: sb.Append('\u00AC'); break;  // ^ -> ¬
                    case 0xD6: sb.Append('\u00A2'); break;  // Ö -> ¢
                    case 0x9B: sb.Append('^'); break;       // -> ^
                    case 0x9F: sb.Append('\u00A9'); break;  // -> ©
                    default: sb.Append(c); break;
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Renders the given lines to a PDF 1.4 file with greenbar/bluebar shading and embedded IBM Plex Mono.
        /// Returns the output file path on success, or empty string on failure.
        /// </summary>
        public static string CreatePdf(List<string> inputLines, RenderOptions options, out int pageCount)
        {
            pageCount = 0;
            if (inputLines == null || inputLines.Count == 0 || options == null || string.IsNullOrWhiteSpace(options.TargetFilePath))
                return "";

            var profile = MainframeOsProfiles.Get(options.Os);
            float firstLinePt = options.FirstLineOverridePt >= 0f ? options.FirstLineOverridePt : profile.DefaultFirstLinePt;
            int linesPerPage = options.LinesPerPageOverride > 0 ? options.LinesPerPageOverride : profile.DefaultLinesPerPage;

            // Page dimensions in points (72 pt = 1 inch)
            float pageW = options.Orientation == 0 ? 14.875f * 72f : 8.5f * 72f; // 1071 pt or 612 pt
            float pageH = 11f * 72f;                                             // 792 pt
            float leftMargin = 40f;
            float rightMargin = 40f;
            float availableW = pageW - leftMargin - rightMargin;
            int targetCols = options.Orientation == 0 ? 132 : 80;
            const float lineHeight = 12f; // 6 LPI

            // Parse TrueType metrics (falls back to 600/1000 if no TTF bytes provided)
            bool hasTtf = options.TrueTypeFontBytes != null && options.TrueTypeFontBytes.Length > 128;
            TtfMetrics metrics = hasTtf ? ParseTtfMetrics(options.TrueTypeFontBytes) : TtfMetrics.DefaultMono;
            float charWidthEm = metrics.MonoAdvance1000 / 1000f;
            float fontSize = availableW / (targetCols * charWidthEm);

            // Copy & strip single leading blank line just like Flashback
            var workLines = new List<string>(inputLines);
            if (workLines.Count > 0 && string.IsNullOrWhiteSpace(workLines[0]))
                workLines.RemoveAt(0);

            var pageStreams = new List<string>();
            StringBuilder curStream = null;
            float curYTop = firstLinePt;
            int curLine = 0;

            void StartNewPage()
            {
                if (curStream != null)
                    pageStreams.Add(curStream.ToString());
                curStream = new StringBuilder(8192);
                if (options.Shading != PdfShadingColor.None)
                    AppendGreenBarBackground(curStream, pageW, pageH, options.Shading);
                // Set text fill color to crisp black
                curStream.Append("0 0 0 rg\n");
                curYTop = firstLinePt;
                curLine = 0;
            }

            StartNewPage();

            bool applyHerculesFixups =
                options.Os == MainframeOsType.Mvs38j ||
                options.Os == MainframeOsType.Vm370 ||
                options.Os == MainframeOsType.Vmsp ||
                options.Os == MainframeOsType.Zvm73;

            // Baseline offset from top of line box (~80% of font size)
            float baselineDrop = fontSize * 0.80f;

            for (int li = 0; li < workLines.Count; li++)
            {
                string line = workLines[li] ?? "";
                if (applyHerculesFixups)
                    line = NormalizeHerculesDefault(line);

                if (options.Os != MainframeOsType.Vm370)
                {
                    line = SanitizeRegex.Replace(line, string.Empty);
                    if (string.IsNullOrEmpty(line))
                        line = " ";
                }

                if (line.StartsWith("\f", StringComparison.Ordinal))
                {
                    StartNewPage();
                    if (line == "\f")
                        continue;
                    line = line.TrimStart('\f');
                }

                if (curLine >= linesPerPage)
                    StartNewPage();

                if (line != "\f")
                {
                    string[] segments = line.Split('\r');
                    // Convert top-down Y (Flashback / PDFsharp convention) to bottom-up PDF Y
                    float pdfBaselineY = pageH - (curYTop + baselineDrop);

                    for (int s = 0; s < segments.Length; s++)
                    {
                        string seg = segments[s];
                        if (string.IsNullOrWhiteSpace(seg))
                            continue;

                        float xOffset = s > 0 ? 0.5f : 0f;
                        float x = leftMargin + xOffset;
                        curStream.Append("BT /F1 ")
                            .Append(Fmt(fontSize))
                            .Append(" Tf 1 0 0 1 ")
                            .Append(Fmt(x)).Append(' ').Append(Fmt(pdfBaselineY))
                            .Append(" Tm (");
                        AppendPdfEscapedWinAnsi(curStream, seg);
                        curStream.Append(") Tj ET\n");
                    }

                    curYTop += lineHeight;
                    curLine++;
                }
            }

            if (curStream != null)
                pageStreams.Add(curStream.ToString());

            pageCount = pageStreams.Count;
            if (pageCount == 0)
                return "";

            string dir = Path.GetDirectoryName(options.TargetFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            WritePdfFile(options.TargetFilePath, options.Title ?? "PrintJob", pageW, pageH, pageStreams, hasTtf ? options.TrueTypeFontBytes : null, metrics);
            return options.TargetFilePath;
        }

        private static void AppendGreenBarBackground(StringBuilder sb, float pageW, float pageH, PdfShadingColor shading)
        {
            const float tractorW = 30f;
            const float marginSpace = 10f;
            float contentStart = tractorW + marginSpace;
            float contentW = pageW - contentStart * 2f;
            const float bandH = 36f;
            const float lpi6 = 12f;

            // White paper base
            sb.Append("1 1 1 rg 0 0 ").Append(Fmt(pageW)).Append(' ').Append(Fmt(pageH)).Append(" re f\n");

            // Alternating 36 pt (0.5") shaded bands starting at topY = 72 pt
            if (shading == PdfShadingColor.Blue)
                sb.Append("0.843 0.882 0.941 rg\n"); // RGB(215, 225, 240)
            else
                sb.Append("0.843 0.941 0.843 rg\n"); // RGB(215, 240, 215)

            float curY = 72f;
            int bandNum = 1;
            while (curY < pageH - 1f)
            {
                if ((bandNum & 1) == 1)
                {
                    float pdfBottomY = pageH - (curY + bandH);
                    sb.Append(Fmt(contentStart)).Append(' ').Append(Fmt(pdfBottomY)).Append(' ')
                      .Append(Fmt(contentW)).Append(' ').Append(Fmt(bandH)).Append(" re f\n");
                }
                curY += bandH;
                bandNum++;
            }

            // Vertical margin & tractor guide rules (gray 180/255 = 0.706, width 0.5 pt)
            sb.Append("0.706 0.706 0.706 RG 0.5 w\n");
            AppendLine(sb, contentStart, 0, contentStart, pageH);
            AppendLine(sb, contentStart + contentW, 0, contentStart + contentW, pageH);
            AppendLine(sb, tractorW, 0, tractorW, pageH);
            AppendLine(sb, pageW - tractorW, 0, pageW - tractorW, pageH);

            // Gutter line numbers 1..60 on both left and right edges
            sb.Append("0.706 0.706 0.706 rg\n");
            for (int i = 1; i <= 60; i++)
            {
                int physLine = 6 + i;
                float topY = (physLine - 1) * lpi6;
                float pdfY = pageH - (topY + 8.5f);
                string numStr = i.ToString(CultureInfo.InvariantCulture);
                float numXLeft = tractorW + (numStr.Length == 1 ? 3.2f : 1.5f);
                float numXRight = pageW - tractorW - marginSpace + (numStr.Length == 1 ? 3.2f : 1.5f);

                sb.Append("BT /F1 5.5 Tf 1 0 0 1 ").Append(Fmt(numXLeft)).Append(' ').Append(Fmt(pdfY))
                  .Append(" Tm (").Append(numStr).Append(") Tj ET\n");
                sb.Append("BT /F1 5.5 Tf 1 0 0 1 ").Append(Fmt(numXRight)).Append(' ').Append(Fmt(pdfY))
                  .Append(" Tm (").Append(numStr).Append(") Tj ET\n");
            }

            // Tractor sprocket holes every 36 pt (0.5") down both margins
            const float holeR = 4.5f;
            float centerX = tractorW * 0.5f;
            sb.Append("0.922 0.922 0.922 rg 0.706 0.706 0.706 RG 0.5 w\n");
            for (float y = 18f; y <= pageH; y += 36f)
            {
                float pdfCy = pageH - y;
                AppendCircle(sb, centerX, pdfCy, holeR, fill: true, stroke: true);
                AppendCircle(sb, pageW - centerX, pdfCy, holeR, fill: true, stroke: true);
            }

            // Top-left alignment registration target
            float markX = centerX;
            float markY = pageH - 18f;
            const float sz = 9f;
            AppendLine(sb, markX - sz, markY, markX + sz, markY);
            AppendLine(sb, markX, markY - sz, markX, markY + sz);
            AppendCircle(sb, markX, markY, sz * 0.8f, fill: false, stroke: true);
            sb.Append(Fmt(markX)).Append(' ').Append(Fmt(markY + sz)).Append(" m ")
              .Append(Fmt(markX + sz)).Append(' ').Append(Fmt(markY)).Append(" l ")
              .Append(Fmt(markX)).Append(' ').Append(Fmt(markY - sz)).Append(" l ")
              .Append(Fmt(markX - sz)).Append(' ').Append(Fmt(markY)).Append(" l h S\n");
        }

        private static void AppendLine(StringBuilder sb, float x1, float y1, float x2, float y2)
        {
            sb.Append(Fmt(x1)).Append(' ').Append(Fmt(y1)).Append(" m ")
              .Append(Fmt(x2)).Append(' ').Append(Fmt(y2)).Append(" l S\n");
        }

        private static void AppendCircle(StringBuilder sb, float cx, float cy, float r, bool fill, bool stroke)
        {
            float k = r * 0.55228475f;
            sb.Append(Fmt(cx + r)).Append(' ').Append(Fmt(cy)).Append(" m ")
              .Append(Fmt(cx + r)).Append(' ').Append(Fmt(cy + k)).Append(' ')
              .Append(Fmt(cx + k)).Append(' ').Append(Fmt(cy + r)).Append(' ')
              .Append(Fmt(cx)).Append(' ').Append(Fmt(cy + r)).Append(" c ")
              .Append(Fmt(cx - k)).Append(' ').Append(Fmt(cy + r)).Append(' ')
              .Append(Fmt(cx - r)).Append(' ').Append(Fmt(cy + k)).Append(' ')
              .Append(Fmt(cx - r)).Append(' ').Append(Fmt(cy)).Append(" c ")
              .Append(Fmt(cx - r)).Append(' ').Append(Fmt(cy - k)).Append(' ')
              .Append(Fmt(cx - k)).Append(' ').Append(Fmt(cy - r)).Append(' ')
              .Append(Fmt(cx)).Append(' ').Append(Fmt(cy - r)).Append(" c ")
              .Append(Fmt(cx + k)).Append(' ').Append(Fmt(cy - r)).Append(' ')
              .Append(Fmt(cx + r)).Append(' ').Append(Fmt(cy - k)).Append(' ')
              .Append(Fmt(cx + r)).Append(' ').Append(Fmt(cy)).Append(" c ")
              .Append(fill && stroke ? "B\n" : (fill ? "f\n" : "S\n"));
        }

        private static void AppendPdfEscapedWinAnsi(StringBuilder sb, string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\\' || c == '(' || c == ')')
                {
                    sb.Append('\\').Append(c);
                }
                else if (c >= 0x20 && c <= 0x7E)
                {
                    sb.Append(c);
                }
                else if (c == '\u00A2' || c == '\u00A9' || c == '\u00AC' || c == '\u00A0')
                {
                    // WinAnsi octal escape (matches Latin-1 code points 0xA0, 0xA2, 0xA9, 0xAC)
                    int b = c;
                    sb.Append('\\')
                      .Append((char)('0' + ((b >> 6) & 7)))
                      .Append((char)('0' + ((b >> 3) & 7)))
                      .Append((char)('0' + (b & 7)));
                }
                else
                {
                    sb.Append(' ');
                }
            }
        }

        private static void WritePdfFile(
            string path,
            string title,
            float pageW,
            float pageH,
            List<string> pageStreams,
            byte[] ttfBytes,
            TtfMetrics metrics)
        {
            var objects = new List<byte[]>();

            // Reserve IDs:
            // 1: Catalog, 2: Pages, 3: Info, 4: Font
            // If TTF embedded: 5: FontDescriptor, 6: FontFile2, then pages start at 7
            // Else: pages start at 5
            bool embedTtf = ttfBytes != null && ttfBytes.Length > 128;
            int fontObjId = 4;
            int firstPageObjId = embedTtf ? 7 : 5;

            var pageIds = new List<int>(pageStreams.Count);
            for (int i = 0; i < pageStreams.Count; i++)
                pageIds.Add(firstPageObjId + i * 2);

            // 1: Catalog
            objects.Add(Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"));

            // 2: Pages
            var kidsSb = new StringBuilder();
            kidsSb.Append("<< /Type /Pages /Kids [ ");
            for (int i = 0; i < pageIds.Count; i++)
                kidsSb.Append(pageIds[i]).Append(" 0 R ");
            kidsSb.Append("] /Count ").Append(pageIds.Count).Append(" >>");
            objects.Add(Encoding.ASCII.GetBytes(kidsSb.ToString()));

            // 3: Info
            var infoSb = new StringBuilder();
            infoSb.Append("<< /Title (");
            AppendPdfEscapedWinAnsi(infoSb, title);
            infoSb.Append(") /Producer (IBM S/370 Computer Room) >>");
            objects.Add(Encoding.ASCII.GetBytes(infoSb.ToString()));

            // 4: Font (+ 5: FontDescriptor, 6: FontFile2 if TTF embedded)
            if (embedTtf)
            {
                var widths = new StringBuilder(1024);
                widths.Append("[ ");
                for (int ch = 32; ch <= 255; ch++)
                    widths.Append(metrics.MonoAdvance1000).Append(' ');
                widths.Append(']');

                string fontDict =
                    $"<< /Type /Font /Subtype /TrueType /BaseFont /IBMPlexMono /Encoding /WinAnsiEncoding /FirstChar 32 /LastChar 255 /Widths {widths} /FontDescriptor 5 0 R >>";
                objects.Add(Encoding.ASCII.GetBytes(fontDict));

                string descDict =
                    $"<< /Type /FontDescriptor /FontName /IBMPlexMono /Flags 33 /FontBBox [{metrics.XMin1000} {metrics.YMin1000} {metrics.XMax1000} {metrics.YMax1000}] /ItalicAngle 0 /Ascent {metrics.Ascent1000} /Descent {metrics.Descent1000} /CapHeight {metrics.Ascent1000} /StemV 80 /AvgWidth {metrics.MonoAdvance1000} /MaxWidth {metrics.MonoAdvance1000} /FontFile2 6 0 R >>";
                objects.Add(Encoding.ASCII.GetBytes(descDict));

                byte[] compressedTtf = ZlibCompress(ttfBytes);
                objects.Add(BuildStreamObject(
                    $"<< /Length {compressedTtf.Length} /Length1 {ttfBytes.Length} /Filter /FlateDecode >>",
                    compressedTtf));
            }
            else
            {
                objects.Add(Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding /WinAnsiEncoding >>"));
            }

            // Page + Content stream pairs
            string mediaBox = $"[0 0 {Fmt(pageW)} {Fmt(pageH)}]";
            for (int i = 0; i < pageStreams.Count; i++)
            {
                int contentObjId = firstPageObjId + i * 2 + 1;
                string pageDict =
                    $"<< /Type /Page /Parent 2 0 R /MediaBox {mediaBox} /Resources << /Font << /F1 {fontObjId} 0 R >> >> /Contents {contentObjId} 0 R >>";
                objects.Add(Encoding.ASCII.GetBytes(pageDict));

                byte[] rawContent = Encoding.ASCII.GetBytes(pageStreams[i]);
                byte[] compContent = ZlibCompress(rawContent);
                objects.Add(BuildStreamObject(
                    $"<< /Length {compContent.Length} /Filter /FlateDecode >>",
                    compContent));
            }

            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
            {
                // Header + binary marker
                byte[] header = { (byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-', (byte)'1', (byte)'.', (byte)'4', (byte)'\n', (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' };
                fs.Write(header, 0, header.Length);

                var offsets = new long[objects.Count + 1];
                for (int i = 0; i < objects.Count; i++)
                {
                    offsets[i + 1] = fs.Position;
                    byte[] objHeader = Encoding.ASCII.GetBytes($"{i + 1} 0 obj\n");
                    fs.Write(objHeader, 0, objHeader.Length);
                    fs.Write(objects[i], 0, objects[i].Length);
                    byte[] objFooter = Encoding.ASCII.GetBytes("\nendobj\n");
                    fs.Write(objFooter, 0, objFooter.Length);
                }

                long xrefPos = fs.Position;
                var xref = new StringBuilder();
                xref.Append("xref\n0 ").Append(objects.Count + 1).Append('\n');
                xref.Append("0000000000 65535 f \n");
                for (int i = 1; i <= objects.Count; i++)
                    xref.Append(offsets[i].ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");

                xref.Append("trailer\n<< /Size ").Append(objects.Count + 1)
                    .Append(" /Root 1 0 R /Info 3 0 R >>\nstartxref\n")
                    .Append(xrefPos.ToString(CultureInfo.InvariantCulture))
                    .Append("\n%%EOF\n");

                byte[] xrefBytes = Encoding.ASCII.GetBytes(xref.ToString());
                fs.Write(xrefBytes, 0, xrefBytes.Length);
            }
        }

        private static byte[] BuildStreamObject(string dict, byte[] payload)
        {
            byte[] pre = Encoding.ASCII.GetBytes(dict + "\nstream\n");
            byte[] post = Encoding.ASCII.GetBytes("\nendstream");
            var result = new byte[pre.Length + payload.Length + post.Length];
            Buffer.BlockCopy(pre, 0, result, 0, pre.Length);
            Buffer.BlockCopy(payload, 0, result, pre.Length, payload.Length);
            Buffer.BlockCopy(post, 0, result, pre.Length + payload.Length, post.Length);
            return result;
        }

        private static byte[] ZlibCompress(byte[] input)
        {
            using (var ms = new MemoryStream())
            {
                // RFC 1950 zlib header (CM=8 deflate, CINFO=7 32K window, FCHECK valid)
                ms.WriteByte(0x78);
                ms.WriteByte(0x9C);
                using (var ds = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                {
                    ds.Write(input, 0, input.Length);
                }

                // Adler-32 checksum (big-endian)
                uint s1 = 1, s2 = 0;
                for (int i = 0; i < input.Length; i++)
                {
                    s1 = (s1 + input[i]) % 65521;
                    s2 = (s2 + s1) % 65521;
                }
                uint adler = (s2 << 16) | s1;
                ms.WriteByte((byte)((adler >> 24) & 0xFF));
                ms.WriteByte((byte)((adler >> 16) & 0xFF));
                ms.WriteByte((byte)((adler >> 8) & 0xFF));
                ms.WriteByte((byte)(adler & 0xFF));
                return ms.ToArray();
            }
        }

        private struct TtfMetrics
        {
            public int MonoAdvance1000;
            public int Ascent1000;
            public int Descent1000;
            public int XMin1000;
            public int YMin1000;
            public int XMax1000;
            public int YMax1000;

            public static readonly TtfMetrics DefaultMono = new TtfMetrics
            {
                MonoAdvance1000 = 600,
                Ascent1000 = 780,
                Descent1000 = -220,
                XMin1000 = -50,
                YMin1000 = -250,
                XMax1000 = 650,
                YMax1000 = 950
            };
        }

        private static TtfMetrics ParseTtfMetrics(byte[] ttf)
        {
            var m = TtfMetrics.DefaultMono;
            try
            {
                if (ttf == null || ttf.Length < 12) return m;
                int numTables = ReadU16BE(ttf, 4);
                int headOff = -1, hheaOff = -1, hmtxOff = -1;

                for (int i = 0; i < numTables; i++)
                {
                    int rec = 12 + i * 16;
                    if (rec + 16 > ttf.Length) break;
                    string tag = Encoding.ASCII.GetString(ttf, rec, 4);
                    int offset = (int)ReadU32BE(ttf, rec + 8);
                    if (tag == "head") headOff = offset;
                    else if (tag == "hhea") hheaOff = offset;
                    else if (tag == "hmtx") hmtxOff = offset;
                }

                int upem = 1000;
                if (headOff >= 0 && headOff + 54 <= ttf.Length)
                {
                    upem = Math.Max(1, ReadU16BE(ttf, headOff + 18));
                    m.XMin1000 = Scale1000(ReadS16BE(ttf, headOff + 36), upem);
                    m.YMin1000 = Scale1000(ReadS16BE(ttf, headOff + 38), upem);
                    m.XMax1000 = Scale1000(ReadS16BE(ttf, headOff + 40), upem);
                    m.YMax1000 = Scale1000(ReadS16BE(ttf, headOff + 42), upem);
                }

                int numHMetrics = 0;
                if (hheaOff >= 0 && hheaOff + 36 <= ttf.Length)
                {
                    m.Ascent1000 = Scale1000(ReadS16BE(ttf, hheaOff + 4), upem);
                    m.Descent1000 = Scale1000(ReadS16BE(ttf, hheaOff + 6), upem);
                    numHMetrics = ReadU16BE(ttf, hheaOff + 34);
                }

                if (hmtxOff >= 0 && numHMetrics > 0)
                {
                    // For a monospaced TTF, sample the last longHorMetric (or index 3+ for ASCII glyphs)
                    int sampleIdx = Math.Min(numHMetrics - 1, 3);
                    int pos = hmtxOff + sampleIdx * 4;
                    if (pos + 2 <= ttf.Length)
                    {
                        int adv = ReadU16BE(ttf, pos);
                        if (adv > 0)
                            m.MonoAdvance1000 = Scale1000(adv, upem);
                    }
                }
            }
            catch { }
            return m;
        }

        private static int Scale1000(int val, int upem) => (int)Math.Round(val * 1000.0 / upem);
        private static int ReadU16BE(byte[] b, int o) => (b[o] << 8) | b[o + 1];
        private static short ReadS16BE(byte[] b, int o) => (short)((b[o] << 8) | b[o + 1]);
        private static uint ReadU32BE(byte[] b, int o) => ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | b[o + 3];
        private static string Fmt(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Shared catalog and loader for all selectable per-printer printout fonts
    /// (both embedded TrueType PDF fonts and live Godot preview fonts).
    /// </summary>
    public static class PrinterFontCatalog
    {
        public static readonly string[] Keys =
        {
            "Auto",
            "IBMPlexMono",
            "TractorFeedSans",
            "TractorFeedSerif",
            "DOTwriter",
            "Courier"
        };

        public static readonly string[] Labels =
        {
            "Auto (Model Default)",
            "IBM Plex Mono (Band / Chain)",
            "TractorFeed Sans (Dot Matrix)",
            "TractorFeed Serif (Dot Matrix)",
            "DOTwriter (DECwriter III)",
            "Courier (PDF Built-in)"
        };

        private static readonly object _cacheLock = new object();
        private static readonly Dictionary<string, byte[]> _bytesCache = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        public static string NormalizeKey(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Auto";
            string trimmed = raw.Trim();
            for (int i = 0; i < Keys.Length; i++)
            {
                if (string.Equals(Keys[i], trimmed, StringComparison.OrdinalIgnoreCase))
                    return Keys[i];
            }
            return "Auto";
        }

        public static int IndexOfKey(string raw)
        {
            string norm = NormalizeKey(raw);
            for (int i = 0; i < Keys.Length; i++)
            {
                if (string.Equals(Keys[i], norm, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return 0;
        }

        public static string KeyAtIndex(int index)
        {
            if (index < 0 || index >= Keys.Length) return "Auto";
            return Keys[index];
        }

        public static string ResolveResourcePath(string rawKey, bool defaultDotMatrix)
        {
            string key = NormalizeKey(rawKey);
            if (string.Equals(key, "Auto", StringComparison.OrdinalIgnoreCase))
                key = defaultDotMatrix ? "TractorFeedSans" : "IBMPlexMono";

            switch (key)
            {
                case "IBMPlexMono":      return "res://Assets/Fonts/ibmplexmono.ttf";
                case "TractorFeedSans":  return "res://Assets/Fonts/TractorFeedSans-Regular.ttf";
                case "TractorFeedSerif": return "res://Assets/Fonts/TractorFeedSerif-Regular.ttf";
                case "DOTwriter":        return "res://Assets/Fonts/DOTwriter.ttf";
                case "Courier":          return null; // Built-in PDF /Courier
                default:                 return "res://Assets/Fonts/ibmplexmono.ttf";
            }
        }

        public static byte[] LoadPdfFontBytes(string rawKey, bool defaultDotMatrix)
        {
            string resPath = ResolveResourcePath(rawKey, defaultDotMatrix);
            if (string.IsNullOrEmpty(resPath))
                return null; // Courier built-in

            byte[] bytes = LoadRawTtfBytes(resPath);
            if (bytes == null && !string.Equals(resPath, "res://Assets/Fonts/ibmplexmono.ttf", StringComparison.OrdinalIgnoreCase))
                bytes = LoadRawTtfBytes("res://Assets/Fonts/ibmplexmono.ttf");
            return bytes;
        }

        public static Godot.Font LoadGodotFont(string rawKey, bool defaultDotMatrix)
        {
            string resPath = ResolveResourcePath(rawKey, defaultDotMatrix);
            if (string.IsNullOrEmpty(resPath))
                resPath = "res://Assets/Fonts/ibmplexmono.ttf"; // Closest monospace preview for Courier

            try
            {
                if (Godot.ResourceLoader.Exists(resPath))
                    return Godot.ResourceLoader.Load<Godot.Font>(resPath);
                if (Godot.ResourceLoader.Exists("res://Assets/Fonts/ibmplexmono.ttf"))
                    return Godot.ResourceLoader.Load<Godot.Font>("res://Assets/Fonts/ibmplexmono.ttf");
            }
            catch { }
            return null;
        }

        private static byte[] LoadRawTtfBytes(string resPath)
        {
            lock (_cacheLock)
            {
                if (_bytesCache.TryGetValue(resPath, out var cached))
                    return cached;
            }

            byte[] loaded = null;
            try
            {
                if (Godot.ResourceLoader.Exists(resPath))
                {
                    var ff = Godot.ResourceLoader.Load<Godot.FontFile>(resPath);
                    if (ff?.Data != null && ff.Data.Length > 128)
                        loaded = ff.Data;
                }
                if (loaded == null && Godot.FileAccess.FileExists(resPath))
                {
                    byte[] raw = Godot.FileAccess.GetFileAsBytes(resPath);
                    if (raw != null && raw.Length > 128)
                        loaded = raw;
                }
            }
            catch { }

            if (loaded != null)
            {
                lock (_cacheLock) _bytesCache[resPath] = loaded;
            }
            return loaded;
        }
    }
}
