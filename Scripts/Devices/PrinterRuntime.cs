using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BullPen.Core;
using Godot;
using j3270;

namespace BullPen.Devices
{
    public sealed class PrinterJobRecord
    {
        public int JobNumber { get; init; }
        public string JobId { get; init; } = "";
        public string JobName { get; init; } = "";
        public string UserId { get; init; } = "";
        public string DetectedOs { get; init; } = "Generic";
        public int PageCount { get; init; }
        public string PdfPath { get; init; } = "";
        public DateTime CompletedAt { get; init; }
        public string RawText { get; init; } = "";
    }

    public sealed class PrinterRuntime : IDisposable
    {
        private const double LinePrinterInactivitySeconds = 1.8;
        private const double ClusterPrinterInactivitySeconds = 2.5;

        private readonly object _bufLock = new object();
        private readonly StringBuilder _outputBuffer = new StringBuilder(16384);
        private readonly StringBuilder _pendingJobBuffer = new StringBuilder(8192);
        private readonly List<PrinterJobRecord> _completedJobs = new List<PrinterJobRecord>();
        private int _pendingLines;
        private int _bufferVersion;
        private int _jobListVersion;
        private int _jobCounter;
        private bool _hasNewJobData;
        private double _lastJobDataTime = -999.0;

        private PlacedDeviceRecord _boundRecord;
        private DeviceCatalogEntry _boundEntry;

        private TcpClient _rawTcp;
        private CancellationTokenSource _rawCts;
        private Pr3287Session _pr3287;

        private Node3D _greenbarStack;
        private Vector3 _greenbarBasePos;
        private Node3D _printHead;
        private Vector3 _printHeadBasePos;
        private MeshInstance3D _readyLed;
        private StandardMaterial3D _ledMat;

        private double _printAnimTimer;
        private double _headSweepTimer;
        private bool _headSweepRight = true;
        private double _animTime;
        private int _lastLedState = -1;

        // Authentic per-line printer sound cadence & per-job duration cap (ported from ComputerRoom)
        private const double PrintJobIdleResetSeconds = 2.5;
        private int _queuedLinesToPrint;
        private double _lineStepCooldown;
        private double _continuousPrintEffectElapsed;
        private double _lastPrintDataReceivedTime = -999.0;
        private bool _printEffectCappedForJob;
        private AudioStreamPlayer3D _printAudioA;
        private AudioStreamPlayer3D _printAudioB;
        private bool _useAudioB;
        private static byte[] _plexMonoBytes;
        private static byte[] _dotWriterBytes;
        private static bool _fontsLoaded;

        public bool IsConnecting { get; private set; }
        public bool IsConnected =>
            (_rawTcp != null && _rawTcp.Connected) ||
            (_pr3287 != null && _pr3287.IsConnected);

        public bool IsPrinting => _printAnimTimer > 0.0;
        public string StatusText { get; private set; } = "Offline";
        public int TotalLinesReceived { get; private set; }
        public long TotalBytesReceived { get; private set; }
        public int BufferVersion => Volatile.Read(ref _bufferVersion);
        public int JobListVersion => Volatile.Read(ref _jobListVersion);
        public string LastSavedPath { get; private set; } = "";
        public bool IsReceivingJob
        {
            get { lock (_bufLock) return _pendingJobBuffer.Length > 0; }
        }

        private bool IsDotMatrixPrinter =>
            _boundEntry != null &&
            (_boundEntry.ModelType == DeviceModelType.Printer3287 ||
             _boundEntry.ModelType == DeviceModelType.PrinterProprinterXl);

        public List<PrinterJobRecord> GetCompletedJobsSnapshot()
        {
            lock (_bufLock) return new List<PrinterJobRecord>(_completedJobs);
        }

        public void BindVisuals(Node3D visualRoot, PlacedDeviceRecord rec = null, DeviceCatalogEntry entry = null)
        {
            if (rec != null) _boundRecord = rec;
            if (entry != null) _boundEntry = entry;
            _greenbarStack = visualRoot.FindChild("GreenbarStack", recursive: true, owned: false) as Node3D;
            if (_greenbarStack != null) _greenbarBasePos = _greenbarStack.Position;

            _printHead = visualRoot.FindChild("DotMatrixPrintHead", recursive: true, owned: false) as Node3D;
            if (_printHead != null) _printHeadBasePos = _printHead.Position;

            _readyLed = visualRoot.FindChild("ReadyLed", recursive: true, owned: false) as MeshInstance3D;
            if (_readyLed != null)
            {
                _ledMat = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.18f, 0.22f, 0.16f),
                    Roughness = 0.25f,
                    EmissionEnabled = true,
                    Emission = Colors.Black,
                    EmissionEnergyMultiplier = 0f
                };
                _readyLed.MaterialOverride = _ledMat;
            }

            if (!MainBootstrap.IsSelfTestMode)
            {
                _printAudioA = CreateSpatialPrinterPlayer(visualRoot, "PrintAudioA");
                _printAudioB = CreateSpatialPrinterPlayer(visualRoot, "PrintAudioB");
            }
        }

        private static AudioStreamPlayer3D CreateSpatialPrinterPlayer(Node3D parent, string name)
        {
            var existing = parent.FindChild(name, recursive: false, owned: false) as AudioStreamPlayer3D;
            if (existing != null) return existing;
            var p = new AudioStreamPlayer3D
            {
                Name = name,
                Position = new Vector3(0f, 0.95f, 0f),
                UnitSize = 2.2f,
                MaxDistance = 12.0f,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance
            };
            parent.AddChild(p);
            return p;
        }

        private float GetAuthenticLinesPerSecond()
        {
            if (_boundEntry == null) return 17.5f;
            return _boundEntry.ModelType switch
            {
                DeviceModelType.Printer3287 => 1.75f,         // 120 CPS 7-wire matrix (~570ms/line)
                DeviceModelType.PrinterProprinterXl => 3.8f,  // 200 CPS 9-pin draft (~260ms/line)
                DeviceModelType.Printer3211 => 26.0f,         // 2,000 LPM train printer (~38ms/line)
                _ => 17.5f                                    // IBM 1403-N1 1,100 LPM chain (~57ms/line)
            };
        }

        private AudioStreamWav GetLineSoundClip()
        {
            if (_boundEntry == null) return MainframeAudioSynth.Printer1403Line;
            return _boundEntry.ModelType switch
            {
                DeviceModelType.Printer3287 => MainframeAudioSynth.Printer3287Line,
                DeviceModelType.PrinterProprinterXl => MainframeAudioSynth.PrinterProprinterLine,
                _ => MainframeAudioSynth.Printer1403Line
            };
        }

        private void EnqueueLinesToPrint(int lines)
        {
            if (lines <= 0) return;

            if ((_animTime - _lastPrintDataReceivedTime) >= PrintJobIdleResetSeconds &&
                _queuedLinesToPrint == 0 && _printAnimTimer <= 0.0)
            {
                _continuousPrintEffectElapsed = 0.0;
                _printEffectCappedForJob = false;
            }
            _lastPrintDataReceivedTime = _animTime;

            if (_printEffectCappedForJob)
                return;

            double maxSec = RoomAudioMix.MaxPrinterSoundSeconds;
            double remainingSec = Math.Max(0.0, maxSec - _continuousPrintEffectElapsed);
            int maxLinesForBudget = (int)Math.Floor(remainingSec * GetAuthenticLinesPerSecond());
            if (maxLinesForBudget <= 0)
            {
                _printEffectCappedForJob = true;
                return;
            }

            _queuedLinesToPrint = Math.Min(maxLinesForBudget, _queuedLinesToPrint + lines);
        }

        public async Task<bool> ConnectAsync(PlacedDeviceRecord rec)
        {
            if (rec == null || IsConnecting) return IsConnected;
            _boundRecord = rec;
            _boundEntry ??= DeviceCatalog.GetOrDefault(rec.ModelKey);

            string host = string.IsNullOrWhiteSpace(rec.Host) ? "127.0.0.1" : rec.Host.Trim();
            int port = rec.Port > 0 ? rec.Port : (rec.PrinterProtocol == "Tn3270E" ? 3270 : 1403);
            string lu = (rec.LuName ?? "").Trim();
            bool use3287 = string.Equals(rec.PrinterProtocol, "Tn3270E", StringComparison.OrdinalIgnoreCase);

            Disconnect();
            IsConnecting = true;
            StatusText = $"Connecting {host}:{port}...";

            try
            {
                if (use3287)
                {
                    if (_pr3287 == null)
                    {
                        _pr3287 = new Pr3287Session();
                        _pr3287.PrintDataReceived += HandleIncomingText;
                    }
                    bool ok = await _pr3287.ConnectAsync(host, port, lu);
                    StatusText = ok
                        ? $"TN3270E Connected ({host}:{port}{(string.IsNullOrEmpty(lu) ? "" : $" LU {lu}")})"
                        : (_pr3287.StatusMessage ?? $"Failed ({host}:{port})");
                    return ok;
                }
                else
                {
                    var cts = new CancellationTokenSource();
                    var client = new TcpClient { NoDelay = true };
                    var connectTask = client.ConnectAsync(host, port);
                    if (await Task.WhenAny(connectTask, Task.Delay(4000, cts.Token)) != connectTask)
                    {
                        client.Dispose();
                        cts.Dispose();
                        StatusText = $"Timed out connecting to {host}:{port}";
                        return false;
                    }
                    await connectTask;
                    if (!client.Connected)
                    {
                        client.Dispose();
                        cts.Dispose();
                        StatusText = $"Could not connect to {host}:{port}";
                        return false;
                    }

                    _rawTcp = client;
                    _rawCts = cts;
                    StatusText = $"TCP Connected ({host}:{port})";
                    _ = Task.Run(() => ReadRawTcpLoopAsync(client, cts.Token));
                    return true;
                }
            }
            catch (Exception ex)
            {
                StatusText = $"Connect failed: {ex.Message}";
                Disconnect();
                return false;
            }
            finally
            {
                IsConnecting = false;
            }
        }

        public void Disconnect()
        {
            try { _rawCts?.Cancel(); } catch { }
            try { _rawTcp?.Client?.Shutdown(SocketShutdown.Both); } catch { }
            try { _rawTcp?.Close(); } catch { }
            try { _rawTcp?.Dispose(); } catch { }
            _rawTcp = null;
            _rawCts = null;

            _pr3287?.Disconnect();
            if (!IsConnecting)
                StatusText = "Offline";
        }

        private async Task ReadRawTcpLoopAsync(TcpClient client, CancellationToken ct)
        {
            var buf = new byte[8192];
            var latin1 = Encoding.GetEncoding(28591);
            try
            {
                var stream = client.GetStream();
                while (!ct.IsCancellationRequested && client.Connected)
                {
                    int n = await stream.ReadAsync(buf, 0, buf.Length, ct);
                    if (n <= 0) break;

                    int lines = 0;
                    for (int i = 0; i < n; i++)
                        if (buf[i] == (byte)'\n') lines++;
                    if (lines <= 0) lines = Math.Max(1, n / 85);

                    string text = latin1.GetString(buf, 0, n);
                    TotalBytesReceived += n;
                    HandleIncomingText(text, lines);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    StatusText = $"Disconnected: {ex.Message}";
            }
            finally
            {
                // Flush any buffered job when the sockdev stream closes cleanly
                FlushPendingPdfJob();
                if (!ct.IsCancellationRequested && !IsConnected)
                    StatusText = "Disconnected";
            }
        }

        private void HandleIncomingText(string text, int lineCount)
        {
            if (string.IsNullOrEmpty(text)) return;
            lock (_bufLock)
            {
                _outputBuffer.Append(text);
                if (_outputBuffer.Length > 262144)
                    _outputBuffer.Remove(0, _outputBuffer.Length - 196608);
                _pendingJobBuffer.Append(text);
                _hasNewJobData = true;
                TotalLinesReceived += Math.Max(1, lineCount);
                if (_pr3287 != null && _pr3287.IsConnected)
                    TotalBytesReceived += Encoding.UTF8.GetByteCount(text);
                _pendingLines += Math.Max(1, lineCount);
                Interlocked.Increment(ref _bufferVersion);
            }
        }

        public string GetLiveOutputText(PlacedDeviceRecord rec = null, DeviceCatalogEntry entry = null)
        {
            lock (_bufLock)
            {
                if (_outputBuffer.Length == 0)
                {
                    string target = rec != null ? $"{rec.Host}:{rec.Port} ({rec.PrinterProtocol})" : "configured TCP/IP endpoint";
                    return $"[{entry?.DisplayName ?? "IBM Printer"} — Station {rec?.Label ?? "PRT"}]\n" +
                           $"Target: {target}\n" +
                           $"Status: {StatusText}\n\n" +
                           "Waiting for incoming print stream...";
                }
                return _outputBuffer.ToString();
            }
        }

        public void ClearBuffer()
        {
            lock (_bufLock)
            {
                _outputBuffer.Clear();
                _pendingJobBuffer.Clear();
                _hasNewJobData = false;
                TotalLinesReceived = 0;
                TotalBytesReceived = 0;
                Interlocked.Increment(ref _bufferVersion);
            }
        }

        public string GetPrintoutsDirectory()
        {
            string dir = ProfileManager.ActivePrintoutsDirectory;
            Directory.CreateDirectory(dir);
            return dir;
        }

        public bool SaveOutputText(PlacedDeviceRecord rec, out string pathOrError)
        {
            string text;
            lock (_bufLock) text = _outputBuffer.ToString();
            if (string.IsNullOrEmpty(text))
            {
                pathOrError = "No print output received yet.";
                return false;
            }

            try
            {
                string dir = GetPrintoutsDirectory();
                string tag = GreenbarPdfRenderer.SanitizeFileName(string.IsNullOrWhiteSpace(rec?.Label) ? "PRT" : rec.Label);
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                string full = Path.Combine(dir, $"PRT_{tag}_{stamp}.txt");
                File.WriteAllText(full, text, Encoding.UTF8);
                LastSavedPath = full;
                pathOrError = full;
                return true;
            }
            catch (Exception ex)
            {
                pathOrError = ex.Message;
                return false;
            }
        }

        public bool ExportGreenbarPdf(PlacedDeviceRecord rec, DeviceCatalogEntry entry, out string pathOrError)
        {
            string text;
            lock (_bufLock) text = _outputBuffer.ToString();
            if (string.IsNullOrWhiteSpace(text))
            {
                pathOrError = "No print output received yet.";
                return false;
            }

            try
            {
                EnsureFontLoaded();
                string dir = GetPrintoutsDirectory();
                string tag = GreenbarPdfRenderer.SanitizeFileName(string.IsNullOrWhiteSpace(rec?.Label) ? "PRT" : rec.Label);
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");

                // Auto-detect Mainframe OS profile (MVS 3.8j / z/OS / z/VM / VM/370 / VM/SP / Generic)
                // and extract job number, job name, and user ID just like ComputerRoom.
                var profile = DetectOsProfile(text, out var lines, out var jobInfo, tag);
                bool isDotMatrix = entry != null &&
                                   (entry.ModelType == DeviceModelType.Printer3287 ||
                                    entry.ModelType == DeviceModelType.PrinterProprinterXl);
                byte[] fontBytes = (isDotMatrix && _dotWriterBytes != null) ? _dotWriterBytes : _plexMonoBytes;

                string safeUser = GreenbarPdfRenderer.SanitizeFileName(jobInfo.UserId);
                string safeJobName = GreenbarPdfRenderer.SanitizeFileName(jobInfo.JobName);
                string safeJobId = GreenbarPdfRenderer.SanitizeFileName(jobInfo.JobId);
                string userDir = Path.Combine(dir, safeUser);
                Directory.CreateDirectory(userDir);
                string pdfPath = Path.Combine(userDir, $"PRT{tag}-{safeUser}-{safeJobId}-{safeJobName}_{stamp}.pdf");

                var opts = new GreenbarPdfRenderer.RenderOptions
                {
                    Os = profile.Os,
                    Shading = PdfShadingColor.Green,
                    Orientation = 0,
                    FirstLineOverridePt = -1f,
                    LinesPerPageOverride = profile.DefaultLinesPerPage,
                    Title = $"{safeJobName} ({safeJobId})",
                    TargetFilePath = pdfPath,
                    TrueTypeFontBytes = fontBytes
                };

                string written = GreenbarPdfRenderer.CreatePdf(lines, opts, out int pages);
                if (!string.IsNullOrEmpty(written))
                {
                    LastSavedPath = written;
                    pathOrError = $"{written} ({pages} pages)";
                    return true;
                }
                pathOrError = "PDF generator produced no output.";
                return false;
            }
            catch (Exception ex)
            {
                pathOrError = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// ComputerRoom-style automatic end-of-job PDF renderer triggered when an IBM printer's
        /// sockdev or TN3270E stream goes idle (1.8s for 1403/3211, 2.5s for 3287/Proprinter XL)
        /// or closes cleanly. Extracts Job ID, Job Name, and User ID from JES2/VM separator banners.
        /// </summary>
        private void FlushPendingPdfJob()
        {
            string rawDoc;
            lock (_bufLock)
            {
                if (_pendingJobBuffer.Length == 0) return;
                rawDoc = _pendingJobBuffer.ToString();
                _pendingJobBuffer.Clear();
                _hasNewJobData = false;
            }

            if (string.IsNullOrWhiteSpace(rawDoc)) return;

            EnsureFontLoaded();
            var rec = _boundRecord;
            var entry = _boundEntry;
            bool isDotMatrix = entry != null &&
                               (entry.ModelType == DeviceModelType.Printer3287 ||
                                entry.ModelType == DeviceModelType.PrinterProprinterXl);
            byte[] fontBytes = (isDotMatrix && _dotWriterBytes != null) ? _dotWriterBytes : _plexMonoBytes;
            string outRoot = GetPrintoutsDirectory();
            string devTag = GreenbarPdfRenderer.SanitizeFileName(string.IsNullOrWhiteSpace(rec?.Label) ? "PRT" : rec.Label);
            string lu = GreenbarPdfRenderer.SanitizeFileName(string.IsNullOrWhiteSpace(rec?.LuName) ? devTag : rec.LuName);
            int jobNum = Interlocked.Increment(ref _jobCounter);

            Task.Run(() =>
            {
                try
                {
                    var profile = DetectOsProfile(rawDoc, out var lines, out var jobInfo, $"PRT{devTag}");
                    if (!isDotMatrix && lines.Count <= 3)
                        return; // Ignore tiny control-character noise on line printers
                    if (lines.Count == 0)
                        return;

                    string safeUser = GreenbarPdfRenderer.SanitizeFileName(jobInfo.UserId);
                    string safeJobName = GreenbarPdfRenderer.SanitizeFileName(jobInfo.JobName);
                    string safeJobId = GreenbarPdfRenderer.SanitizeFileName(jobInfo.JobId);

                    string subFolder = (isDotMatrix && profile.Os == MainframeOsType.Generic) ? "3287" : safeUser;
                    string targetDir = Path.Combine(outRoot, subFolder);
                    Directory.CreateDirectory(targetDir);

                    string fileName = (isDotMatrix && profile.Os == MainframeOsType.Generic)
                        ? $"PRT{devTag}-LU{lu}-{DateTime.Now:yyyyMMdd-HHmmss}_{jobNum}.pdf"
                        : $"PRT{devTag}-{safeUser}-{safeJobId}-{safeJobName}_{jobNum}.pdf";
                    string pdfPath = Path.Combine(targetDir, fileName);

                    var opts = new GreenbarPdfRenderer.RenderOptions
                    {
                        Os = profile.Os,
                        Shading = PdfShadingColor.Green,
                        Orientation = 0,
                        FirstLineOverridePt = -1f,
                        LinesPerPageOverride = profile.DefaultLinesPerPage,
                        Title = $"{safeJobName} ({safeJobId})",
                        TargetFilePath = pdfPath,
                        TrueTypeFontBytes = fontBytes
                    };

                    string written = GreenbarPdfRenderer.CreatePdf(lines, opts, out int pages);
                    if (!string.IsNullOrEmpty(written))
                    {
                        LastSavedPath = written;
                        var jobRec = new PrinterJobRecord
                        {
                            JobNumber = jobNum,
                            JobId = jobInfo.JobId,
                            JobName = jobInfo.JobName,
                            UserId = jobInfo.UserId,
                            DetectedOs = profile.DisplayName,
                            PageCount = pages,
                            PdfPath = written,
                            CompletedAt = DateTime.Now,
                            RawText = rawDoc
                        };
                        lock (_bufLock)
                        {
                            _completedJobs.Insert(0, jobRec);
                            if (_completedJobs.Count > 100)
                                _completedJobs.RemoveAt(_completedJobs.Count - 1);
                            Interlocked.Increment(ref _jobListVersion);
                        }
                    }
                }
                catch { }
            });
        }

        /// <summary>
        /// Probes MVS 3.8j, z/OS, z/VM 7.3, VM/370, and VM/SP banner parsers in order so
        /// sockdev jobs automatically extract Job ID, Job Name, and User ID without manual OS setup.
        /// </summary>
        private static MainframeOsProfile DetectOsProfile(
            string rawDoc,
            out List<string> bestLines,
            out MainframeJobInfo bestInfo,
            string devTag)
        {
            MainframeOsType[] probeOrder =
            {
                MainframeOsType.Mvs38j,
                MainframeOsType.Zos,
                MainframeOsType.Zvm73,
                MainframeOsType.Vm370,
                MainframeOsType.Vmsp
            };

            foreach (var osType in probeOrder)
            {
                var prof = MainframeOsProfiles.Get(osType);
                var lines = GreenbarPdfRenderer.SplitDocumentStreamToLines(rawDoc, osType);
                var info = prof.ExtractJobInformation(lines, devTag);
                bool foundRealJob = !string.Equals(info.JobName, "UNKNOWN", StringComparison.OrdinalIgnoreCase) &&
                                    !string.Equals(info.JobName, "GENERIC", StringComparison.OrdinalIgnoreCase);
                if (foundRealJob)
                {
                    bestLines = lines;
                    bestInfo = info;
                    return prof;
                }
            }

            var generic = MainframeOsProfiles.Get(MainframeOsType.Generic);
            bestLines = GreenbarPdfRenderer.SplitDocumentStreamToLines(rawDoc, MainframeOsType.Generic);
            bestInfo = generic.ExtractJobInformation(bestLines, devTag);
            return generic;
        }

        private static byte[] LoadFontBytes(string resPath)
        {
            try
            {
                if (ResourceLoader.Exists(resPath))
                {
                    var ff = ResourceLoader.Load<FontFile>(resPath);
                    if (ff?.Data != null && ff.Data.Length > 128)
                        return ff.Data;
                }
                if (Godot.FileAccess.FileExists(resPath))
                {
                    byte[] bytes = Godot.FileAccess.GetFileAsBytes(resPath);
                    if (bytes != null && bytes.Length > 128)
                        return bytes;
                }
            }
            catch { }
            return null;
        }

        private static void EnsureFontLoaded()
        {
            if (_fontsLoaded) return;
            _fontsLoaded = true;
            _plexMonoBytes = LoadFontBytes("res://Assets/Fonts/ibmplexmono.ttf");
            _dotWriterBytes = LoadFontBytes("res://Assets/Fonts/DOTwriter.ttf");
        }

        public void Tick(double delta)
        {
            _animTime += delta;

            int newLines = 0;
            bool shouldFlushJob = false;
            lock (_bufLock)
            {
                if (_pendingLines > 0)
                {
                    newLines = _pendingLines;
                    _pendingLines = 0;
                }
                if (_hasNewJobData)
                {
                    _lastJobDataTime = _animTime;
                    _hasNewJobData = false;
                }
                double threshold = IsDotMatrixPrinter ? ClusterPrinterInactivitySeconds : LinePrinterInactivitySeconds;
                if (_pendingJobBuffer.Length > 0 && (_animTime - _lastJobDataTime) >= threshold)
                    shouldFlushJob = true;
            }

            if (shouldFlushJob)
                FlushPendingPdfJob();

            if (newLines > 0)
                EnqueueLinesToPrint(newLines);

            // Cap continuous printer sound & animation per job (data & PDF capture continue unaffected)
            double maxSec = RoomAudioMix.MaxPrinterSoundSeconds;
            if (_queuedLinesToPrint > 0 || _printAnimTimer > 0.0)
            {
                _continuousPrintEffectElapsed += delta;
                if (_continuousPrintEffectElapsed >= maxSec)
                {
                    _printEffectCappedForJob = true;
                    _queuedLinesToPrint = 0;
                    _printAnimTimer = 0.0;
                    _lineStepCooldown = 0.0;
                }
            }
            else if ((_animTime - _lastPrintDataReceivedTime) >= PrintJobIdleResetSeconds)
            {
                _continuousPrintEffectElapsed = 0.0;
                _printEffectCappedForJob = false;
            }

            // One crisp impact/carriage pass sound per queued line at authentic printer speed
            double lineInterval = 1.0 / GetAuthenticLinesPerSecond();
            if (_lineStepCooldown > 0.0)
                _lineStepCooldown -= delta;

            float printerGain = RoomAudioMix.EffectivePrinterGain;
            if (printerGain <= 0.001f)
            {
                if (_printAudioA != null && GodotObject.IsInstanceValid(_printAudioA) && _printAudioA.Playing) _printAudioA.Stop();
                if (_printAudioB != null && GodotObject.IsInstanceValid(_printAudioB) && _printAudioB.Playing) _printAudioB.Stop();
            }

            if (_queuedLinesToPrint > 0 && _lineStepCooldown <= 0.0)
            {
                _queuedLinesToPrint--;
                _lineStepCooldown = lineInterval;
                _printAnimTimer = Math.Max(_printAnimTimer, lineInterval + 0.04);

                if (!MainBootstrap.IsSelfTestMode && printerGain > 0.001f)
                {
                    var player = _useAudioB ? _printAudioB : _printAudioA;
                    _useAudioB = !_useAudioB;
                    if (player != null && GodotObject.IsInstanceValid(player) && player.IsInsideTree())
                    {
                        var clip = GetLineSoundClip();
                        float baseVol = IsDotMatrixPrinter ? 0.42f : 0.32f;
                        player.Stream = clip;
                        player.VolumeDb = MainframeAudioSynth.LinearToDbSafe(baseVol * printerGain);
                        player.PitchScale = IsDotMatrixPrinter
                            ? MainframeAudioSynth.RandomRange(0.94f, 1.06f)
                            : MainframeAudioSynth.RandomRange(0.97f, 1.03f);
                        player.Play();
                    }
                }
            }

            if (_printAnimTimer > 0.0)
                _printAnimTimer = Math.Max(0.0, _printAnimTimer - delta);

            if (_greenbarStack != null)
            {
                if (_printAnimTimer > 0.0)
                {
                    float jitter = Mathf.Sin((float)_animTime * 42f) * 0.008f;
                    _greenbarStack.Position = _greenbarBasePos + new Vector3(0f, jitter, 0f);
                }
                else
                {
                    _greenbarStack.Position = _greenbarBasePos;
                }
            }

            if (_printHead != null)
            {
                if (_printAnimTimer > 0.0)
                {
                    _headSweepTimer += delta * 2.4;
                    if (_headSweepTimer >= 1.0)
                    {
                        _headSweepTimer = 0.0;
                        _headSweepRight = !_headSweepRight;
                    }
                    float xOff = _headSweepRight
                        ? Mathf.Lerp(-0.17f, 0.17f, (float)_headSweepTimer)
                        : Mathf.Lerp(0.17f, -0.17f, (float)_headSweepTimer);
                    _printHead.Position = _printHeadBasePos + new Vector3(xOff, 0f, 0f);
                }
                else
                {
                    _printHead.Position = _printHead.Position.MoveToward(_printHeadBasePos, (float)delta * 0.5f);
                }
            }

            UpdateLedVisual();
        }

        private void UpdateLedVisual()
        {
            if (_ledMat == null) return;
            int state = IsConnecting ? 3 : (IsPrinting ? 2 : (IsConnected ? 1 : 0));
            if (state <= 1 && state == _lastLedState) return;
            _lastLedState = state;
            if (state == 3)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin((float)_animTime * 8f);
                var col = new Color(1.0f, 0.72f, 0.16f);
                _ledMat.AlbedoColor = col;
                _ledMat.Emission = col;
                _ledMat.EmissionEnergyMultiplier = 0.6f + pulse * 1.4f;
            }
            else if (IsPrinting)
            {
                bool flash = (_animTime * 9.0) % 1.0 < 0.6;
                var col = flash ? new Color(1.0f, 0.78f, 0.24f) : new Color(0.52f, 0.90f, 0.30f);
                _ledMat.AlbedoColor = col;
                _ledMat.Emission = col;
                _ledMat.EmissionEnergyMultiplier = flash ? 2.1f : 1.2f;
            }
            else if (IsConnected)
            {
                var col = new Color(0.32f, 0.94f, 0.38f);
                _ledMat.AlbedoColor = col;
                _ledMat.Emission = col;
                _ledMat.EmissionEnergyMultiplier = 1.5f;
            }
            else
            {
                var col = new Color(0.16f, 0.18f, 0.15f);
                _ledMat.AlbedoColor = col;
                _ledMat.Emission = Colors.Black;
                _ledMat.EmissionEnergyMultiplier = 0f;
            }
        }

        public void Dispose()
        {
            Disconnect();
            if (_pr3287 != null)
            {
                _pr3287.PrintDataReceived -= HandleIncomingText;
                _pr3287.Dispose();
                _pr3287 = null;
            }
        }
    }
}
