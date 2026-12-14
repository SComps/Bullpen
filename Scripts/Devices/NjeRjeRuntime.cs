using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BullPen.Core;
using BullPen.NjeRje;
using Godot;

namespace BullPen.Devices
{
    /// <summary>
    /// Runtime controller for the IBM NJE/RJE Communications Console Station.
    /// Manages either TCP/IP NJE (VMNET, Port 175) or BSC RJE (IBM 3780 over Hercules 2703),
    /// renders received SYSOUT automatically to greenbar PDFs, drives the 3D modem LEDs &
    /// tabletop greenbar printer animation/sound, and exposes thread-safe snapshots for the modal UI.
    /// </summary>
    public sealed class NjeRjeRuntime : IDisposable
    {
        private readonly object _lock = new object();
        private readonly List<string> _consoleLog = new List<string>(256);
        private readonly List<NjeRjeSysoutJob> _receivedJobs = new List<NjeRjeSysoutJob>(64);
        private int _logVersion;
        private int _jobVersion;

        private NjeTcpClient _njeClient;
        private RjeBsc3780Client _rjeClient;
        private PlacedDeviceRecord _boundRecord;
        private static byte[] _plexMonoBytes;
        private static bool _fontLoaded;

        // 3D Visual hooks (modem LEDs + tabletop greenbar printer)
        private StandardMaterial3D _ledCarrierMat;
        private StandardMaterial3D _ledSyncMat;
        private StandardMaterial3D _ledTxMat;
        private StandardMaterial3D _ledRxMat;
        private Node3D _greenbarStack;
        private Vector3 _greenbarBasePos;
        private Node3D _printHead;
        private Vector3 _printHeadBasePos;
        private Label3D _consoleStatusText;
        private string _lastCrtSnapshot = "";
        private AudioStreamPlayer3D _printAudio;

        private double _txFlashTimer;
        private double _rxFlashTimer;
        private double _printAnimTimer;
        private double _headSweepTimer;
        private bool _headSweepRight = true;
        private double _soundCooldown;
        private int _queuedPrintLines;
        private int _totalReceivedLines;
        private bool _lastOnlineVisual;

        public bool IsConnecting { get; private set; }
        public bool IsConnected =>
            (_njeClient != null && _njeClient.IsConnected) ||
            (_rjeClient != null && _rjeClient.IsConnected);

        public string ActiveProtocol =>
            string.Equals(_boundRecord?.PrinterProtocol, "RjeBsc3780", StringComparison.OrdinalIgnoreCase)
                ? "RjeBsc3780"
                : "NjeTcp";

        public string StatusText { get; private set; } = "Offline";
        public int LogVersion => Volatile.Read(ref _logVersion);
        public int JobVersion => Volatile.Read(ref _jobVersion);
        public long BytesSent => (_njeClient?.BytesSent ?? 0) + (_rjeClient?.BytesSent ?? 0);
        public long BytesReceived => (_njeClient?.BytesReceived ?? 0) + (_rjeClient?.BytesReceived ?? 0);

        public NjeRjeRuntime()
        {
            AppendLog("NJE/RJE Communications Console ready. Select TCP/IP NJE (Port 175) or BSC RJE 3780 (Hercules 2703).");
        }

        public List<string> GetLogSnapshot()
        {
            lock (_lock) return new List<string>(_consoleLog);
        }

        public List<NjeRjeSysoutJob> GetJobsSnapshot()
        {
            lock (_lock) return new List<NjeRjeSysoutJob>(_receivedJobs);
        }

        public void BindVisuals(Node3D visualRoot, PlacedDeviceRecord rec)
        {
            _boundRecord = rec;
            _ledCarrierMat = BindLed(visualRoot, "LedCarrier", new Color(0.10f, 0.28f, 0.12f));
            _ledSyncMat = BindLed(visualRoot, "LedSync", new Color(0.10f, 0.24f, 0.30f));
            _ledTxMat = BindLed(visualRoot, "LedTx", new Color(0.32f, 0.22f, 0.06f));
            _ledRxMat = BindLed(visualRoot, "LedRx", new Color(0.32f, 0.22f, 0.06f));

            _greenbarStack = visualRoot.FindChild("GreenbarStack", recursive: true, owned: false) as Node3D;
            if (_greenbarStack != null) _greenbarBasePos = _greenbarStack.Position;

            _printHead = visualRoot.FindChild("DotMatrixPrintHead", recursive: true, owned: false) as Node3D;
            if (_printHead != null) _printHeadBasePos = _printHead.Position;

            _consoleStatusText = visualRoot.FindChild("ConsoleStatusText", recursive: true, owned: false) as Label3D;
            _lastCrtSnapshot = "";
            RefreshCrtStatusDisplay();

            if (!MainBootstrap.IsSelfTestMode && _printAudio == null && visualRoot != null)
            {
                _printAudio = new AudioStreamPlayer3D
                {
                    Name = "NjePrinterAudio",
                    Position = new Vector3(0.55f, 0.90f, 0.0f),
                    MaxDistance = 14.0f,
                    UnitSize = 2.4f
                };
                visualRoot.AddChild(_printAudio);
            }
        }

        private static StandardMaterial3D BindLed(Node3D root, string name, Color idleAlbedo)
        {
            var mesh = root?.FindChild(name, recursive: true, owned: false) as MeshInstance3D;
            if (mesh == null) return null;
            var mat = new StandardMaterial3D
            {
                AlbedoColor = idleAlbedo,
                Roughness = 0.22f,
                EmissionEnabled = true,
                Emission = Colors.Black,
                EmissionEnergyMultiplier = 0.0f
            };
            mesh.MaterialOverride = mat;
            return mat;
        }

        public async Task<bool> ConnectAsync(PlacedDeviceRecord rec)
        {
            if (rec != null) _boundRecord = rec;
            if (_boundRecord == null) return false;

            Disconnect();
            IsConnecting = true;
            string proto = ActiveProtocol;
            string host = string.IsNullOrWhiteSpace(_boundRecord.Host) ? "127.0.0.1" : _boundRecord.Host.Trim();
            int port = _boundRecord.Port;
            string localNode = string.IsNullOrWhiteSpace(_boundRecord.NjeLocalNode) ? "BULLPEN" : _boundRecord.NjeLocalNode.Trim();
            string remoteNode = string.IsNullOrWhiteSpace(_boundRecord.NjeRemoteNode) ? "MVS38J" : _boundRecord.NjeRemoteNode.Trim();
            string pwd = _boundRecord.NjePassword ?? "";

            StatusText = proto == "RjeBsc3780" ? $"Dialing {host}:{port}..." : $"Opening NJE {host}:{port}...";
            try
            {
                if (proto == "RjeBsc3780")
                {
                    if (port <= 0) port = RjeBsc3780Client.DefaultPort;
                    _rjeClient = new RjeBsc3780Client();
                    _rjeClient.OnLog += AppendLog;
                    _rjeClient.OnMessageReceived += m => AppendLog($"[HOST] {m}");
                    _rjeClient.OnSysoutJobReceived += HandleInboundSysout;
                    _rjeClient.OnStateChanged += (_, st) => StatusText = st;
                    _rjeClient.OnTxPulse += () => _txFlashTimer = 0.16;
                    _rjeClient.OnRxPulse += () => _rxFlashTimer = 0.16;
                    return await _rjeClient.ConnectAsync(host, port, localNode, pwd);
                }
                else
                {
                    if (port <= 0) port = NjeTcpClient.DefaultPort;
                    _njeClient = new NjeTcpClient();
                    _njeClient.OnLog += AppendLog;
                    _njeClient.OnMessageReceived += m => AppendLog($"[HOST] {m}");
                    _njeClient.OnSysoutJobReceived += HandleInboundSysout;
                    _njeClient.OnStateChanged += (_, st) => StatusText = st;
                    _njeClient.OnTxPulse += () => _txFlashTimer = 0.16;
                    _njeClient.OnRxPulse += () => _rxFlashTimer = 0.16;
                    return await _njeClient.ConnectAsync(host, port, localNode, remoteNode, pwd);
                }
            }
            finally
            {
                IsConnecting = false;
            }
        }

        public void Disconnect()
        {
            IsConnecting = false;
            try { _njeClient?.Dispose(); } catch { }
            try { _rjeClient?.Dispose(); } catch { }
            _njeClient = null;
            _rjeClient = null;
            StatusText = "Offline";
        }

        public async Task<bool> SubmitJclAsync(string jclText, string jobName = "")
        {
            if (_njeClient != null && _njeClient.IsConnected)
            {
                string user = string.IsNullOrWhiteSpace(_boundRecord?.NjeLocalNode) ? "BULLPEN" : _boundRecord.NjeLocalNode;
                string dest = string.IsNullOrWhiteSpace(_boundRecord?.NjeRemoteNode) ? "MVS38J" : _boundRecord.NjeRemoteNode;
                return await _njeClient.SubmitJclAsync(jclText, jobName, user, dest);
            }
            if (_rjeClient != null && _rjeClient.IsConnected)
            {
                return await _rjeClient.SubmitJclAsync(jclText);
            }
            AppendLog("[ERR] Connect the NJE/RJE link first before submitting JCL.");
            return false;
        }

        public async Task<bool> SendCommandAsync(string command)
        {
            if (_njeClient != null && _njeClient.IsConnected)
                return await _njeClient.SendCommandAsync(command, _boundRecord?.NjeRemoteNode ?? "");
            if (_rjeClient != null && _rjeClient.IsConnected)
                return await _rjeClient.SendCommandAsync(command);
            AppendLog("[ERR] Connect the NJE/RJE link first before sending commands.");
            return false;
        }

        private void HandleInboundSysout(NjeRjeSysoutJob job)
        {
            if (job == null) return;
            lock (_lock)
            {
                _queuedPrintLines += Math.Min(60, Math.Max(4, job.LineCount));
                _totalReceivedLines += job.LineCount;
            }

            // Render greenbar PDF in background using IBM Plex Mono
            EnsureFontLoaded();
            string outRoot = Path.Combine(ProfileManager.ActivePrintoutsDirectory, "NJE_RJE");
            byte[] fontBytes = _plexMonoBytes;

            Task.Run(() =>
            {
                try
                {
                    Directory.CreateDirectory(outRoot);
                    string safeNode = GreenbarPdfRenderer.SanitizeFileName(string.IsNullOrWhiteSpace(job.OriginNode) ? "NJE" : job.OriginNode);
                    string safeJob = GreenbarPdfRenderer.SanitizeFileName(string.IsNullOrWhiteSpace(job.JobName) ? "SYSOUT" : job.JobName);
                    string safeId = GreenbarPdfRenderer.SanitizeFileName(string.IsNullOrWhiteSpace(job.JobId) ? $"J{job.SequenceNumber:0000}" : job.JobId);
                    string pdfPath = Path.Combine(outRoot, $"{safeNode}-{safeId}-{safeJob}-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");

                    var lines = GreenbarPdfRenderer.SplitDocumentStreamToLines(job.RawText ?? "", MainframeOsType.Mvs38j);
                    if (lines.Count > 0)
                    {
                        var opts = new GreenbarPdfRenderer.RenderOptions
                        {
                            Os = MainframeOsType.Mvs38j,
                            Shading = PdfShadingColor.Green,
                            Orientation = 0,
                            FirstLineOverridePt = -1f,
                            LinesPerPageOverride = 60,
                            Title = $"{safeJob} ({safeId}) — {job.Protocol}",
                            TargetFilePath = pdfPath,
                            TrueTypeFontBytes = fontBytes
                        };
                        string written = GreenbarPdfRenderer.CreatePdf(lines, opts, out int pages);
                        if (!string.IsNullOrEmpty(written))
                        {
                            job.PdfPath = written;
                            job.PageCount = pages;
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppendLog($"[PDF] Failed to generate greenbar PDF: {ex.Message}");
                }
                finally
                {
                    lock (_lock)
                    {
                        _receivedJobs.Insert(0, job);
                        if (_receivedJobs.Count > 100)
                            _receivedJobs.RemoveAt(_receivedJobs.Count - 1);
                        Interlocked.Increment(ref _jobVersion);
                    }
                }
            });
        }

        public void Tick(double delta)
        {
            bool online = IsConnected;
            if (online != _lastOnlineVisual)
            {
                _lastOnlineVisual = online;
                SetLed(_ledCarrierMat, online ? new Color(0.18f, 0.96f, 0.34f) : Colors.Black, online ? 1.8f : 0f);
                SetLed(_ledSyncMat, online ? new Color(0.22f, 0.78f, 1.0f) : Colors.Black, online ? 1.5f : 0f);
            }

            if (_txFlashTimer > 0.0)
            {
                _txFlashTimer -= delta;
                SetLed(_ledTxMat, _txFlashTimer > 0.0 ? new Color(1.0f, 0.72f, 0.14f) : Colors.Black, _txFlashTimer > 0.0 ? 2.2f : 0f);
            }
            if (_rxFlashTimer > 0.0)
            {
                _rxFlashTimer -= delta;
                SetLed(_ledRxMat, _rxFlashTimer > 0.0 ? new Color(1.0f, 0.62f, 0.12f) : Colors.Black, _rxFlashTimer > 0.0 ? 2.2f : 0f);
            }

            RefreshCrtStatusDisplay();

            // Tabletop greenbar printer animation & sound when SYSOUT arrives
            int queued = 0;
            lock (_lock) queued = _queuedPrintLines;
            if (queued > 0)
            {
                _printAnimTimer = 0.6;
                _soundCooldown -= delta;
                if (_soundCooldown <= 0.0)
                {
                    lock (_lock) { if (_queuedPrintLines > 0) _queuedPrintLines--; }
                    _soundCooldown = 0.11;
                    PlayTabletopPrintSound();
                }
            }

            if (_printAnimTimer > 0.0)
            {
                _printAnimTimer = Math.Max(0.0, _printAnimTimer - delta);
                if (_printHead != null)
                {
                    _headSweepTimer += delta * 2.8;
                    if (_headSweepTimer >= 1.0)
                    {
                        _headSweepTimer = 0.0;
                        _headSweepRight = !_headSweepRight;
                    }
                    float t = (float)(_headSweepRight ? _headSweepTimer : 1.0 - _headSweepTimer);
                    _printHead.Position = _printHeadBasePos + new Vector3((t - 0.5f) * 0.28f, 0f, 0f);
                }
                if (_greenbarStack != null)
                {
                    float lift = Mathf.Clamp(_totalReceivedLines * 0.00025f, 0f, 0.06f);
                    _greenbarStack.Scale = new Vector3(1f, 1f + lift * 12f, 1f);
                    _greenbarStack.Position = _greenbarBasePos + new Vector3(0f, lift * 0.5f, 0f);
                }
            }
        }

        private void PlayTabletopPrintSound()
        {
            if (MainBootstrap.IsSelfTestMode || _printAudio == null || !GodotObject.IsInstanceValid(_printAudio)) return;
            float gain = RoomAudioMix.EffectivePrinterGain;
            if (gain <= 0.001f) return;
            _printAudio.Stream = MainframeAudioSynth.Printer3287Line;
            _printAudio.VolumeDb = MainframeAudioSynth.LinearToDbSafe(0.32f * gain);
            _printAudio.PitchScale = MainframeAudioSynth.RandomRange(0.95f, 1.06f);
            _printAudio.Play();
        }

        private static void SetLed(StandardMaterial3D mat, Color emission, float energy)
        {
            if (mat == null) return;
            mat.Emission = emission;
            mat.EmissionEnergyMultiplier = energy;
        }

        private void RefreshCrtStatusDisplay()
        {
            if (_consoleStatusText == null || !GodotObject.IsInstanceValid(_consoleStatusText)) return;
            string proto = ActiveProtocol == "RjeBsc3780" ? "RJE-3780" : "NJE-TCP";
            int port = _boundRecord?.Port ?? (ActiveProtocol == "RjeBsc3780" ? 3780 : 175);
            string loc = string.IsNullOrWhiteSpace(_boundRecord?.NjeLocalNode) ? "BULLPEN" : _boundRecord.NjeLocalNode;
            string rem = string.IsNullOrWhiteSpace(_boundRecord?.NjeRemoteNode) ? "MVS38J" : _boundRecord.NjeRemoteNode;
            string link = IsConnected ? "ONLINE" : (IsConnecting ? "DIALING..." : "OFFLINE");
            string route = ActiveProtocol == "RjeBsc3780" ? $"RMT : {loc}" : $"NODE: {loc}->{rem}";
            string snap =
                $"IBM NJE/RJE CONSOLE\n" +
                $"-------------------\n" +
                $"MODE: {proto} :{port}\n" +
                $"{route}\n" +
                $"LINK: {link}\n" +
                $"TX:{BytesSent}B RX:{BytesReceived}B";
            if (snap != _lastCrtSnapshot)
            {
                _lastCrtSnapshot = snap;
                _consoleStatusText.Text = snap;
            }
        }

        private void AppendLog(string msg)
        {
            string stamped = $"[{DateTime.Now:HH:mm:ss}] {msg}";
            lock (_lock)
            {
                _consoleLog.Add(stamped);
                if (_consoleLog.Count > 300)
                    _consoleLog.RemoveAt(0);
                Interlocked.Increment(ref _logVersion);
            }
        }

        private static void EnsureFontLoaded()
        {
            if (_fontLoaded) return;
            _fontLoaded = true;
            try
            {
                if (Godot.FileAccess.FileExists("res://Assets/Fonts/ibmplexmono.ttf"))
                {
                    byte[] bytes = Godot.FileAccess.GetFileAsBytes("res://Assets/Fonts/ibmplexmono.ttf");
                    if (bytes != null && bytes.Length > 128) _plexMonoBytes = bytes;
                }
            }
            catch { }
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}
