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
        private Node3D _spherePivot;
        private Node3D _upperBeamRig;
        private MeshInstance3D _mirrorSphere;
        private StandardMaterial3D _mirrorMat;
        private OmniLight3D _centerGlow;
        private readonly List<SpotLight3D> _beams = new List<SpotLight3D>();
        private double _spinTime;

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

                CollectSpots(visualRoot, _beams);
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
                for (int i = 0; i < _beams.Count; i++)
                {
                    if (GodotObject.IsInstanceValid(_beams[i]))
                        _beams[i].Visible = IsActive;
                }
                if (_centerGlow != null && GodotObject.IsInstanceValid(_centerGlow))
                    _centerGlow.Visible = IsActive;
                if (_mirrorMat != null)
                    _mirrorMat.EmissionEnergyMultiplier = IsActive ? 0.85f : 0.12f;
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

        public void Tick(double delta)
        {
            if (!IsDiscoBall || !IsActive) return;

            _spinTime += delta;
            if (_spherePivot != null && GodotObject.IsInstanceValid(_spherePivot))
            {
                _spherePivot.RotateY(Mathf.DegToRad((float)(65.0 * delta)));
            }
            if (_upperBeamRig != null && GodotObject.IsInstanceValid(_upperBeamRig))
            {
                // Counter-rotate upper beams relative to sphere pivot for rich overlapping multicolor sweeps
                _upperBeamRig.RotateY(Mathf.DegToRad((float)(-160.0 * delta)));
            }
            if (_centerGlow != null && GodotObject.IsInstanceValid(_centerGlow))
            {
                float hue = (float)((_spinTime * 0.28) % 1.0);
                Color col = Color.FromHsv(hue, 0.85f, 1.0f);
                _centerGlow.LightColor = col;
                _centerGlow.LightEnergy = 1.85f + 0.55f * Mathf.Sin((float)_spinTime * 6.2f);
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
