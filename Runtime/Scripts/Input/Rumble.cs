using UnityEngine;
using UnityEngine.InputSystem;

namespace AugustoLib.Input
{
    /// <summary>
    /// Gamepad vibration that respects the player's vibration setting and pauses when the game loses focus.
    /// <code>Rumble.Play(0.3f, 0.8f, 0.2f);</code>
    /// </summary>
    public static class Rumble
    {
        static int _token;

        public static bool Enabled => InputBindings.Vibration?.Value ?? true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Initialize()
        {
            _token = 0;
            Application.focusChanged -= OnFocusChanged;
            Application.focusChanged += OnFocusChanged;
            Application.quitting -= StopAll;
            Application.quitting += StopAll;
        }

        /// <param name="lowFrequency">Left (heavy) motor, 0..1.</param>
        /// <param name="highFrequency">Right (light) motor, 0..1.</param>
        /// <param name="duration">Seconds (unscaled). Overlapping calls replace the previous one.</param>
        public static void Play(float lowFrequency, float highFrequency, float duration, Gamepad gamepad = null)
        {
            if (!Enabled) return;

            gamepad ??= InputDeviceTracker.LastDevice as Gamepad ?? Gamepad.current;
            if (gamepad == null) return;

            gamepad.SetMotorSpeeds(Mathf.Clamp01(lowFrequency), Mathf.Clamp01(highFrequency));
            var token = ++_token;
            MainThreadDispatcher.RunAfter(duration, () =>
            {
                if (token == _token) gamepad.SetMotorSpeeds(0f, 0f);
            });
        }

        public static void StopAll()
        {
            _token++;
            InputSystem.ResetHaptics();
        }

        static void OnFocusChanged(bool focused)
        {
            if (focused) InputSystem.ResumeHaptics();
            else InputSystem.PauseHaptics();
        }
    }
}
