using System;
using System.Threading.Tasks;
using BullPen.Core;
using BullPen.Vt;
using Godot;

namespace BullPen.Devices
{
    /// <summary>
    /// Live runtime for DEC VT100 and DEC VT220 terminals:
    /// binds VtSession + VtCrtTextureRenderer onto the 3D CrtScreen QuadMesh with
    /// the same sharp negative-LOD-bias unshaded CRT shader used on IBM terminals.
    /// </summary>
    public sealed class VtTerminalRuntime : IDisposable
    {
        public VtSession Session { get; }
        public VtCrtTextureRenderer CrtRenderer { get; }
        public MeshInstance3D ScreenMesh => _screenMesh;

        public bool IsConnected => Session.IsConnected;
        public bool IsConnecting => Session.IsConnecting;
        public string StatusText => Session.StatusMessage;
        public string SessionSshPassword { get; set; } = "";

        private MeshInstance3D _screenMesh;
        private ShaderMaterial _screenMat;
        private static Shader _vtSharpShader;
        private MeshInstance3D _ledMesh;
        private StandardMaterial3D _ledMat;

        private int _lastVersion = -1;
        private bool _lastConnected;
        private bool _cursorVisible = true;
        private static int _sCursorPhaseSeed;
        private double _cursorTimer = ((_sCursorPhaseSeed++) * 0.17) % 0.5;
        private double _animTime;
        private Texture2D _boundTex;
        private int _lastLedState = -1;

        public VtTerminalRuntime(bool isVt220)
            : this(isVt220 ? "VT220" : "VT100")
        {
        }

        public VtTerminalRuntime(string terminalType)
        {
            string tt = string.IsNullOrWhiteSpace(terminalType) ? "VT220" : terminalType.ToUpperInvariant();
            Session = new VtSession(tt, 80, 24);
            var defPhosphor = tt == "VT220" ? VtPhosphorMode.GreenP31 : VtPhosphorMode.WhiteP4;
            CrtRenderer = new VtCrtTextureRenderer(defPhosphor);
            if (Session.IsDasherD2)
                CrtRenderer.FontStyle = VtCrtFontStyle.Dasher5x7;
        }

        public void BindVisuals(Node3D visualRoot)
        {
            _screenMesh = visualRoot.FindChild("CrtScreen", recursive: true, owned: false) as MeshInstance3D;
            _ledMesh = visualRoot.FindChild("PowerLed", recursive: true, owned: false) as MeshInstance3D;

            if (_screenMesh != null)
            {
                if (_vtSharpShader == null)
                {
                    _vtSharpShader = new Shader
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
                _screenMat = new ShaderMaterial { Shader = _vtSharpShader };
                _screenMat.SetShaderParameter("screen_tex", CrtRenderer.Texture);
                _screenMat.SetShaderParameter("lod_bias", -0.75f);
                _screenMesh.MaterialOverride = _screenMat;
            }

            if (_ledMesh != null)
            {
                _ledMat = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.22f, 0.22f, 0.22f),
                    Roughness = 0.25f,
                    EmissionEnabled = true,
                    Emission = Colors.Black,
                    EmissionEnergyMultiplier = 0f
                };
                _ledMesh.MaterialOverride = _ledMat;
            }

            if (!IsConnected)
                CrtRenderer.RenderBlankStandby();
        }

        public async Task<bool> ConnectAsync(PlacedDeviceRecord rec)
        {
            if (rec == null) return false;
            string host = string.IsNullOrWhiteSpace(rec.Host) ? "127.0.0.1" : rec.Host.Trim();
            int port = rec.Port > 0 ? rec.Port : (rec.UseSsh ? 22 : 23);
            bool ok = rec.UseSsh
                ? await Session.ConnectSshAsync(host, port, rec.SshUsername ?? "", SessionSshPassword ?? "", rec.SshKeyPath ?? "")
                : await Session.ConnectAsync(host, port);
            _lastVersion = -1;
            if (ok)
                CrtRenderer.Render(Session, _cursorVisible);
            else
                CrtRenderer.RenderBlankStandby();
            return ok;
        }

        public void Disconnect()
        {
            Session.Disconnect();
            _lastVersion = -1;
            CrtRenderer.RenderBlankStandby();
        }

        public void Tick(double delta)
        {
            _animTime += delta;
            _cursorTimer += delta;
            bool blinkFlip = false;
            if (_cursorTimer >= 0.5)
            {
                _cursorTimer = 0;
                _cursorVisible = !_cursorVisible;
                blinkFlip = true;
            }

            bool conn = IsConnected;
            if (conn)
            {
                if (!_lastConnected || Session.Version != _lastVersion || blinkFlip)
                {
                    CrtRenderer.Render(Session, _cursorVisible && Session.CursorVisible);
                    _lastVersion = Session.Version;
                }
            }
            else if (_lastConnected)
            {
                CrtRenderer.RenderBlankStandby();
            }
            _lastConnected = conn;

            if (_screenMat != null && _boundTex != CrtRenderer.Texture)
            {
                _boundTex = CrtRenderer.Texture;
                _screenMat.SetShaderParameter("screen_tex", _boundTex);
            }

            if (_ledMat != null)
            {
                int state = IsConnecting ? 2 : (conn ? 1 : 0);
                if (state == 2 || state != _lastLedState)
                {
                    _lastLedState = state;
                    if (state == 2)
                    {
                        float p = 0.5f + 0.5f * Mathf.Sin((float)_animTime * 8f);
                        _ledMat.AlbedoColor = new Color(1f, 0.72f, 0.16f);
                        _ledMat.Emission = _ledMat.AlbedoColor;
                        _ledMat.EmissionEnergyMultiplier = 0.6f + p * 1.4f;
                    }
                    else if (state == 1)
                    {
                        _ledMat.AlbedoColor = new Color(0.28f, 0.96f, 0.42f);
                        _ledMat.Emission = _ledMat.AlbedoColor;
                        _ledMat.EmissionEnergyMultiplier = 1.6f;
                    }
                    else
                    {
                        _ledMat.AlbedoColor = new Color(0.18f, 0.16f, 0.14f);
                        _ledMat.Emission = Colors.Black;
                        _ledMat.EmissionEnergyMultiplier = 0f;
                    }
                }
            }
        }

        public void Dispose()
        {
            Session?.Dispose();
            CrtRenderer?.Dispose();
        }
    }
}
