using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace AugustoLib.Input
{
    public enum InputScheme
    {
        KeyboardMouse,
        Gamepad,
    }

    public enum GamepadFamily
    {
        Generic,
        Xbox,
        PlayStation,
        Switch,
    }

    /// <summary>
    /// Tracks which kind of device the player is using right now ("last activity wins"). Drives button prompts,
    /// cursor visibility and UI focus. Mouse jitter and stick noise are ignored, and virtual devices (such as the
    /// gamepad cursor's virtual mouse) never count as activity.
    /// </summary>
    public static class InputDeviceTracker
    {
        const float MouseMoveThreshold = 3f;
        const float StickThreshold = 0.5f;

        public static InputScheme Current { get; private set; } = InputScheme.KeyboardMouse;
        public static GamepadFamily LastGamepadFamily { get; private set; } = GamepadFamily.Generic;
        public static InputDevice LastDevice { get; private set; }

        public static bool IsGamepad => Current == InputScheme.Gamepad;

        public static event Action<InputScheme> SchemeChanged;

        /// <summary>Raised when the active device changes, including between two gamepads.</summary>
        public static event Action<InputDevice> DeviceChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Initialize()
        {
            Current = InputScheme.KeyboardMouse;
            LastGamepadFamily = GamepadFamily.Generic;
            LastDevice = null;

            InputSystem.onDeviceChange -= OnDeviceChange;
            InputSystem.onDeviceChange += OnDeviceChange;
            PlayerLoopUtility.Insert<UnityEngine.PlayerLoop.PreUpdate>(typeof(InputDeviceTracker), Tick);
        }

        /// <summary>Forces a scheme (e.g. for testing prompts).</summary>
        public static void SetScheme(InputScheme scheme, InputDevice device = null) => Switch(scheme, device);

        static void Tick()
        {
            var devices = InputSystem.devices;
            for (var i = 0; i < devices.Count; i++)
            {
                var device = devices[i];
                if (!device.native || !device.wasUpdatedThisFrame)
                    continue;

                switch (device)
                {
                    case Keyboard keyboard when keyboard.anyKey.wasPressedThisFrame:
                        Switch(InputScheme.KeyboardMouse, keyboard);
                        return;

                    case Mouse mouse when MouseActive(mouse):
                        Switch(InputScheme.KeyboardMouse, mouse);
                        return;

                    case Gamepad gamepad when GamepadActive(gamepad):
                        Switch(InputScheme.Gamepad, gamepad);
                        return;
                }
            }
        }

        static bool MouseActive(Mouse mouse) =>
            mouse.delta.ReadValue().sqrMagnitude > MouseMoveThreshold * MouseMoveThreshold
            || mouse.leftButton.wasPressedThisFrame
            || mouse.rightButton.wasPressedThisFrame
            || mouse.middleButton.wasPressedThisFrame
            || Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f;

        static bool GamepadActive(Gamepad gamepad)
        {
            if (gamepad.leftStick.ReadValue().sqrMagnitude > StickThreshold * StickThreshold
                || gamepad.rightStick.ReadValue().sqrMagnitude > StickThreshold * StickThreshold)
                return true;

            foreach (var control in gamepad.allControls)
            {
                if (control is ButtonControl button && !button.synthetic && button.wasPressedThisFrame)
                    return true;
            }

            return false;
        }

        static void Switch(InputScheme scheme, InputDevice device)
        {
            var deviceChanged = device != null && device != LastDevice;
            if (device != null)
                LastDevice = device;

            if (device is Gamepad gamepad)
                LastGamepadFamily = GetFamily(gamepad);

            if (deviceChanged)
                DeviceChanged?.Invoke(device);

            if (scheme == Current)
                return;

            Current = scheme;
            SchemeChanged?.Invoke(scheme);
        }

        static void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change is InputDeviceChange.Removed or InputDeviceChange.Disconnected
                && device == LastDevice && device is Gamepad)
            {
                Switch(InputScheme.KeyboardMouse, null);
            }
        }

        /// <summary>Identifies the controller brand from its layout (used to pick button glyphs).</summary>
        public static GamepadFamily GetFamily(InputDevice device)
        {
            if (device == null) return GamepadFamily.Generic;
            return GetFamily(device.layout + " " + device.description.product + " " + device.description.manufacturer);
        }

        public static GamepadFamily GetFamily(string layoutOrName)
        {
            if (string.IsNullOrEmpty(layoutOrName)) return GamepadFamily.Generic;
            var s = layoutOrName.ToLowerInvariant();
            if (s.Contains("dualshock") || s.Contains("dualsense") || s.Contains("playstation") || s.Contains("sony")) return GamepadFamily.PlayStation;
            if (s.Contains("xinput") || s.Contains("xbox") || s.Contains("microsoft")) return GamepadFamily.Xbox;
            if (s.Contains("switch") || s.Contains("nintendo")) return GamepadFamily.Switch;
            return GamepadFamily.Generic;
        }
    }
}
