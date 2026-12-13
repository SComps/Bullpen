using System;
using System.Collections.Generic;
using BullPen.Core;
using Godot;

namespace BullPen.Devices
{
    /// <summary>
    /// Interactive runtime for placeable lighting fixtures:
    /// - WallSconce: warm toggleable architectural wall sconce (ON by default)
    /// - DiscoBall: ceiling-mounted spinning mirror ball with multicolor sweeping SpotLight3D beams
    /// </summary>
    public sealed class LightingFixtureRuntime : IDisposable
    {
        public bool IsDiscoBall { get; }
        public bool IsActive { get; private set; }
        public string StatusText => IsActive ? "ON" : "OFF";

        // Wall sconce refs
        private OmniLight3D _sconceLight;
        private MeshInstance3D _sconceShade;
        private StandardMaterial3D _sconceMat;

        // Disco ball refs
        private Node3D _ceilingMount;
        private Node3D _retractRig;
        private Node3D _spherePivot;
        private Node3D _upperBeamRig;
        private MeshInstance3D _mirrorSphere;
        private StandardMaterial3D _mirrorMat;
        private OmniLight3D _centerGlow;
        private readonly List<SpotLight3D> _beams = new List<SpotLight3D>();
        private readonly List<float> _beamBaseEnergies = new List<float>();
        private double _spinTime;
        // 0.0 = fully retracted up into ceiling hatch; 1.0 = fully lowered & spinning
        private float _deployProgress;
        private const float RetractOffsetY = 0.82f;
        private const float RetractSpeed = 1.25f;

        public LightingFixtureRuntime(bool isDiscoBall)
        {
            IsDiscoBall = isDiscoBall;
            // Wall sconces start ON warmly; disco balls start OFF until flipped on at the wall switch (or E)
            IsActive = !isDiscoBall;
        }

        public void BindVisuals(Node3D visualRoot, float ceilingHeight = 3.4f)
        {
            _beams.Clear();
            if (IsDiscoBall)
            {
                _ceilingMount = visualRoot.FindChild("DiscoCeilingMount", recursive: true, owned: false) as Node3D;
                _retractRig = visualRoot.FindChild("DiscoRetractRig", recursive: true, owned: false) as Node3D;
                _spherePivot = visualRoot.FindChild("DiscoSpherePivot", recursive: true, owned: false) as Node3D;
                _upperBeamRig = visualRoot.FindChild("DiscoUpperBeamRig", recursive: true, owned: false) as Node3D;
                _mirrorSphere = visualRoot.FindChild("DiscoMirrorSphere", recursive: true, owned: false) as MeshInstance3D;
                _centerGlow = visualRoot.FindChild("DiscoCenterGlow", recursive: true, owned: false) as OmniLight3D;

                if (_ceilingMount != null)
                    _ceilingMount.Position = new Vector3(0f, ceilingHeight, 0f);

                if (_mirrorSphere?.MaterialOverride is StandardMaterial3D sm)
                {
                    _mirrorMat = (StandardMaterial3D)sm.Duplicate();
                    _mirrorSphere.MaterialOverride = _mirrorMat;
                }

                _beamBaseEnergies.Clear();
                CollectSpots(visualRoot, _beams);
                foreach (var b in _beams)
                    _beamBaseEnergies.Add(b.LightEnergy);

                _deployProgress = IsActive ? 1.0f : 0.0f;
            }
            else
            {
                _sconceLight = visualRoot.FindChild("SconceLight", recursive: true, owned: false) as OmniLight3D;
                _sconceShade = visualRoot.FindChild("SconceShade", recursive: true, owned: false) as MeshInstance3D;
                if (_sconceShade?.MaterialOverride is StandardMaterial3D sm)
                {
                    _sconceMat = (StandardMaterial3D)sm.Duplicate();
                    _sconceShade.MaterialOverride = _sconceMat;
                }
            }

            ApplyState();
        }

        public void SetCeilingHeight(float ceilingHeight)
        {
            if (IsDiscoBall && _ceilingMount != null)
                _ceilingMount.Position = new Vector3(0f, ceilingHeight, 0f);
        }

        public void SetActive(bool active)
        {
            if (IsActive == active) return;
            IsActive = active;
            ApplyState();
        }

        public void Toggle() => SetActive(!IsActive);

        private void ApplyState()
        {
            if (IsDiscoBall)
            {
                ApplyDiscoRetractVisuals();
            }
            else
            {
                if (_sconceLight != null && GodotObject.IsInstanceValid(_sconceLight))
                    _sconceLight.Visible = IsActive;
                if (_sconceMat != null)
                {
                    _sconceMat.EmissionEnergyMultiplier = IsActive ? 1.05f : 0.0f;
                    _sconceMat.AlbedoColor = IsActive
                        ? new Color(1.0f, 0.92f, 0.74f)
                        : new Color(0.68f, 0.66f, 0.62f);
                }
            }
        }

        private void ApplyDiscoRetractVisuals()
        {
            // Smoothstep easing for motorized ceiling drop / retract
            float t = Mathf.Clamp(_deployProgress, 0f, 1f);
            float eased = t * t * (3f - 2f * t);

            if (_retractRig != null && GodotObject.IsInstanceValid(_retractRig))
            {
                _retractRig.Position = new Vector3(0f, Mathf.Lerp(RetractOffsetY, 0f, eased), 0f);
                _retractRig.Visible = t > 0.01f;
            }

            // Beams and glow fade in once the mirror ball clears the ceiling hatch (t > 0.35)
            float lightFade = IsActive ? Mathf.Clamp((t - 0.35f) / 0.65f, 0f, 1f) : 0f;
            bool beamsOn = lightFade > 0.01f;
            for (int i = 0; i < _beams.Count; i++)
            {
                if (GodotObject.IsInstanceValid(_beams[i]))
                {
                    _beams[i].Visible = beamsOn;
                    if (beamsOn && i < _beamBaseEnergies.Count)
                        _beams[i].LightEnergy = _beamBaseEnergies[i] * lightFade;
                }
            }
            if (_centerGlow != null && GodotObject.IsInstanceValid(_centerGlow))
                _centerGlow.Visible = beamsOn;
            if (_mirrorMat != null)
                _mirrorMat.EmissionEnergyMultiplier = beamsOn ? (0.85f * lightFade) : 0.10f;
        }

        public void Tick(double delta)
        {
            if (!IsDiscoBall) return;

            float target = IsActive ? 1.0f : 0.0f;
            if (Mathf.Abs(_deployProgress - target) > 0.001f)
            {
                _deployProgress = Mathf.MoveToward(_deployProgress, target, (float)(RetractSpeed * delta));
                ApplyDiscoRetractVisuals();
            }

            if (_deployProgress <= 0.01f) return;

            _spinTime += delta;
            float spinScale = Mathf.Clamp(_deployProgress, 0.25f, 1.0f);
            if (_spherePivot != null && GodotObject.IsInstanceValid(_spherePivot))
            {
                _spherePivot.RotateY(Mathf.DegToRad((float)(65.0 * spinScale * delta)));
            }
            if (_upperBeamRig != null && GodotObject.IsInstanceValid(_upperBeamRig))
            {
                // Counter-rotate upper beams relative to sphere pivot for rich overlapping multicolor sweeps
                _upperBeamRig.RotateY(Mathf.DegToRad((float)(-160.0 * spinScale * delta)));
            }
            if (IsActive && _centerGlow != null && GodotObject.IsInstanceValid(_centerGlow) && _centerGlow.Visible)
            {
                float lightFade = Mathf.Clamp((_deployProgress - 0.35f) / 0.65f, 0f, 1f);
                float hue = (float)((_spinTime * 0.28) % 1.0);
                Color col = Color.FromHsv(hue, 0.85f, 1.0f);
                _centerGlow.LightColor = col;
                _centerGlow.LightEnergy = (1.85f + 0.55f * Mathf.Sin((float)_spinTime * 6.2f)) * lightFade;
                if (_mirrorMat != null)
                    _mirrorMat.Emission = col;
            }
        }

        private static void CollectSpots(Node node, List<SpotLight3D> dest)
        {
            foreach (Node child in node.GetChildren())
            {
                if (child is SpotLight3D spot)
                    dest.Add(spot);
                CollectSpots(child, dest);
            }
        }

        public void Dispose()
        {
            _beams.Clear();
        }
    }
}
