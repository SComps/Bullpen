using System;
using Godot;

namespace BullPen.Player
{
    public enum GamepadFamily
    {
        None,
        Xbox,
        PlayStation,
        NintendoSwitch,
        Generic
    }

    /// <summary>
    /// Helper for polling connected gamepads (Xbox, PlayStation, Nintendo, Generic)
    /// with radial deadzone rescaling and controller-family button prompt labels.
    /// </summary>
    public static class GamepadHelper
    {
        public const float DefaultDeadzone = 0.16f;

        private static ulong _lastPollMsec;
        private static int _cachedDeviceId = -1;
        private static bool _cachedConnected;

        public static bool TryGetPrimaryDevice(out int deviceId)
        {
            ulong now = Time.GetTicksMsec();
            if (now - _lastPollMsec >= 500 || _lastPollMsec == 0)
            {
                _lastPollMsec = now;
                var pads = Input.GetConnectedJoypads();
                if (pads != null && pads.Count > 0)
                {
                    _cachedDeviceId = pads[0];
                    _cachedConnected = true;
                }
                else
                {
                    _cachedDeviceId = -1;
                    _cachedConnected = false;
                }
            }
            deviceId = _cachedDeviceId;
            return _cachedConnected;
        }

        public static bool IsConnected => TryGetPrimaryDevice(out _);

        public static GamepadFamily GetFamily(int deviceId = -1)
        {
            if (deviceId < 0 && !TryGetPrimaryDevice(out deviceId))
                return GamepadFamily.None;

            string name = (Input.GetJoyName(deviceId) ?? "").ToLowerInvariant();
            if (name.Contains("dualsense") || name.Contains("dualshock") || name.Contains("ps4") || name.Contains("ps5") || name.Contains("playstation") || name.Contains("sony"))
                return GamepadFamily.PlayStation;
            if (name.Contains("switch") || name.Contains("joy-con") || name.Contains("nintendo") || name.Contains("pro controller"))
                return GamepadFamily.NintendoSwitch;
            if (name.Contains("xbox") || name.Contains("xinput") || name.Contains("microsoft"))
                return GamepadFamily.Xbox;
            return GamepadFamily.Generic;
        }

        public static string GetPrimaryDeviceName()
        {
            return TryGetPrimaryDevice(out int id) ? Input.GetJoyName(id) : "None";
        }

        public static Vector2 GetStickVector(int deviceId, JoyAxis xAxis, JoyAxis yAxis, float deadzone = DefaultDeadzone)
        {
            float rawX = Input.GetJoyAxis(deviceId, xAxis);
            float rawY = Input.GetJoyAxis(deviceId, yAxis);
            var v = new Vector2(rawX, rawY);
            float len = v.Length();
            if (len < deadzone)
                return Vector2.Zero;

            float scaled = Mathf.Clamp((len - deadzone) / Mathf.Max(0.01f, 1.0f - deadzone), 0f, 1f);
            // Slight curve for fine aim precision near center while preserving full speed at rim
            float curved = scaled * (0.45f + 0.55f * scaled);
            return (v / len) * curved;
        }

        public static float GetTrigger(int deviceId, JoyAxis axis, float threshold = 0.08f)
        {
            float raw = Mathf.Clamp(Input.GetJoyAxis(deviceId, axis), 0f, 1f);
            return raw < threshold ? 0f : (raw - threshold) / (1f - threshold);
        }

        public static string InteractLabel(GamepadFamily fam) => fam switch
        {
            GamepadFamily.PlayStation => "Cross",
            GamepadFamily.NintendoSwitch => "B",
            _ => "A"
        };

        public static string BackLabel(GamepadFamily fam) => fam switch
        {
            GamepadFamily.PlayStation => "Circle",
            GamepadFamily.NintendoSwitch => "A",
            _ => "B"
        };

        public static string FlyToggleLabel(GamepadFamily fam) => fam switch
        {
            GamepadFamily.PlayStation => "Triangle",
            GamepadFamily.NintendoSwitch => "X",
            _ => "Y"
        };

        public static string SnapLabel(GamepadFamily fam) => fam switch
        {
            GamepadFamily.PlayStation => "Square",
            GamepadFamily.NintendoSwitch => "Y",
            _ => "X"
        };

        public static string MenuLabel(GamepadFamily fam) => fam switch
        {
            GamepadFamily.PlayStation => "Options",
            GamepadFamily.NintendoSwitch => "+",
            _ => "Menu"
        };
    }
}
