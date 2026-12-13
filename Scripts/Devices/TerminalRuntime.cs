using System;
using System.Threading.Tasks;
using BullPen.Core;
using Godot;
using j3270;

namespace BullPen.Devices
{
    public sealed class TerminalRuntime : IDisposable
    {
        public J3270Session Session { get; private set; }
        public Crt3279TextureRenderer CrtRenderer { get; private set; }

        public bool IsConnected => Session != null && Session.IsConnected;
        public bool IsConnecting { get; private set; }
        public string StatusText { get; private set; } = "Offline";

        private MeshInstance3D _screenMesh;
        private ShaderMaterial _screenMat;
        private static Shader _crtSharpShader;
        private MeshInstance3D _ledMesh;
        private StandardMaterial3D _ledMat;

        private int _lastRenderedVersion = -1;
        private bool _lastConnectedState;
        private bool _lastCursorVisible = true;
        private static int _sCursorPhaseSeed;
        private double _cursorTimer = ((_sCursorPhaseSeed++) * 0.13) % 0.5;
        private double _animTime;
        private string _lastBannerKey = "";
        private Texture2D _boundTex;
        private int _lastLedState = -1;

        public MeshInstance3D ScreenMesh => _screenMesh;

        public TerminalRuntime(string modelKey)
        {
            // All terminals use authentic IBM 3279 full 7/16-color rendering (matching ComputerRoom)
            CrtRenderer = new Crt3279TextureRenderer(monochromeGreen: false);
        }

        public void BindVisuals(Node3D visualRoot, PlacedDeviceRecord rec, DeviceCatalogEntry entry)
        {
            _screenMesh = visualRoot.FindChild("CrtScreen", recursive: true, owned: false) as MeshInstance3D;
            _ledMesh = visualRoot.FindChild("PowerLed", recursive: true, owned: false) as MeshInstance3D;

            if (_screenMesh != null)
            {
                // Unshaded CRT shader with negative mipmap LOD bias (-0.75) + anisotropic filtering
                // for razor-sharp phosphor text in 3D Focus mode while staying clean from across the room.
                if (_crtSharpShader == null)
                {
                    _crtSharpShader = new Shader
                    {
                        Code =
                            "shader_type spatial;\n" +
                            "render_mode unshaded, cull_back;\n" +
                            "uniform sampler2D screen_tex : source_color, filter_linear_mipmap_anisotropic, repeat_disable;\n" +
                            "uniform float lod_bias = -0.75;\n" +
                            "void fragment() {\n" +
                            "    vec4 col = texture(screen_tex, UV, lod_bias);\n" +
                            "    ALBEDO = col.rgb;\n" +
                            "}\n"
                    };
                }
                _screenMat = new ShaderMaterial { Shader = _crtSharpShader };
                _screenMat.SetShaderParameter("screen_tex", CrtRenderer.Texture);
                _screenMat.SetShaderParameter("lod_bias", -0.75f);
                _screenMesh.MaterialOverride = _screenMat;
            }

            if (_ledMesh != null)
            {
                _ledMat = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.25f, 0.25f, 0.25f),
                    Roughness = 0.25f,
                    EmissionEnabled = true,
                    Emission = Colors.Black,
                    EmissionEnergyMultiplier = 0f
                };
                _ledMesh.MaterialOverride = _ledMat;
            }

            _lastBannerKey = "";
            RefreshOfflineBannerIfNeeded(rec, entry);
        }

        public async Task<bool> ConnectAsync(PlacedDeviceRecord rec, DeviceCatalogEntry entry)
        {
            if (rec == null || IsConnecting) return IsConnected;

            string host = string.IsNullOrWhiteSpace(rec.Host) ? "127.0.0.1" : rec.Host.Trim();
            int port = rec.Port > 0 ? rec.Port : 3270;
            string lu = (rec.LuName ?? "").Trim();

            RoomLayoutData.GetTerminalDimensions(rec.TerminalModel, out int rows, out int cols);

            IsConnecting = true;
            StatusText = $"Connecting {host}:{port}...";
            _lastBannerKey = "";
            try
            {
                if (Session == null)
                {
                    Session = new J3270Session(rows, cols);
                }
                else
                {
                    Session.Disconnect();
                    Session.SetTerminalModel(rows, cols);
                }

                bool ok = await Session.ConnectAsync(host, port, lu);
                StatusText = ok
                    ? $"Connected ({host}:{port}{(string.IsNullOrEmpty(lu) ? "" : $" LU {lu}")})"
                    : (Session.StatusMessage ?? $"Failed ({host}:{port})");
                _lastRenderedVersion = -1;
                _lastBannerKey = "";
                if (ok)
                    CrtRenderer.Render(Session, _lastCursorVisible);
                else
                    RefreshOfflineBannerIfNeeded(rec, entry);
                return ok;
            }
            catch (Exception ex)
            {
                StatusText = $"Connect failed: {ex.Message}";
                return false;
            }
            finally
            {
                IsConnecting = false;
            }
        }

        public void Disconnect(PlacedDeviceRecord rec = null, DeviceCatalogEntry entry = null)
        {
            Session?.Disconnect();
            StatusText = "Offline";
            _lastRenderedVersion = -1;
            _lastBannerKey = "";
            if (rec != null && entry != null)
                RefreshOfflineBannerIfNeeded(rec, entry);
        }

        public void Tick(double delta, PlacedDeviceRecord rec, DeviceCatalogEntry entry)
        {
            _animTime += delta;
            _cursorTimer += delta;
            if (_cursorTimer >= 0.5)
            {
                _cursorTimer = 0;
                _lastCursorVisible = !_lastCursorVisible;
            }

            bool conn = IsConnected;
            if (conn && Session != null)
            {
                int ver = Session.Screen.Version;
                if (!_lastConnectedState || ver != _lastRenderedVersion || _cursorTimer < delta + 0.001)
                {
                    CrtRenderer.Render(Session, _lastCursorVisible);
                    _lastRenderedVersion = ver;
                }
                if (!_lastConnectedState)
                    StatusText = $"Connected ({Session.ConnectedHost}:{Session.ConnectedPort})";
            }
            else
            {
                if (_lastConnectedState && !IsConnecting)
                {
                    StatusText = Session?.StatusMessage ?? "Disconnected";
                    _lastBannerKey = "";
                }
                RefreshOfflineBannerIfNeeded(rec, entry);
            }
            _lastConnectedState = conn;

            if (_screenMat != null && _boundTex != CrtRenderer.Texture)
            {
                _boundTex = CrtRenderer.Texture;
                _screenMat.SetShaderParameter("screen_tex", _boundTex);
            }

            UpdateLedVisual(conn);
        }

        private void RefreshOfflineBannerIfNeeded(PlacedDeviceRecord rec, DeviceCatalogEntry entry)
        {
            if (IsConnected || rec == null || entry == null) return;
            const string key = "BLANK_STANDBY";
            if (key == _lastBannerKey) return;
            _lastBannerKey = key;
            // Match ComputerRoom: unlit dark CRT phosphor glass when disconnected
            CrtRenderer.RenderBlankStandbyScreen();
        }

        private void UpdateLedVisual(bool connected)
        {
            if (_ledMat == null) return;
            int state = IsConnecting ? 2 : (connected ? 1 : 0);
            if (state != 2 && state == _lastLedState) return;
            _lastLedState = state;
            if (state == 2)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin((float)_animTime * 8f);
                var col = new Color(1.0f, 0.72f, 0.16f);
                _ledMat.AlbedoColor = col;
                _ledMat.Emission = col;
                _ledMat.EmissionEnergyMultiplier = 0.6f + pulse * 1.4f;
            }
            else if (connected)
            {
                var col = new Color(0.28f, 0.96f, 0.42f);
                _ledMat.AlbedoColor = col;
                _ledMat.Emission = col;
                _ledMat.EmissionEnergyMultiplier = 1.6f;
            }
            else
            {
                var col = new Color(0.18f, 0.16f, 0.14f);
                _ledMat.AlbedoColor = col;
                _ledMat.Emission = Colors.Black;
                _ledMat.EmissionEnergyMultiplier = 0f;
            }
        }

        public void Dispose()
        {
            try { Session?.Dispose(); } catch { }
            Session = null;
            CrtRenderer?.Dispose();
            CrtRenderer = null;
        }
    }
}
