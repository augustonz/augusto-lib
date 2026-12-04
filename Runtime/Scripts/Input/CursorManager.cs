using System.Collections.Generic;
using UnityEngine;

namespace AugustoLib.Input
{
    /// <summary>
    /// Owns the OS cursor state. Gameplay can lock it (<see cref="GameplayLocksCursor"/>, e.g. first-person games);
    /// menus request a free cursor while open. The cursor is hidden while the player uses a gamepad.
    /// </summary>
    public static class CursorManager
    {
        static readonly HashSet<object> _freeRequests = new();
        static bool _gameplayLocks;

        /// <summary>When true and no menu requests the cursor, it is locked and hidden.</summary>
        public static bool GameplayLocksCursor
        {
            get => _gameplayLocks;
            set
            {
                _gameplayLocks = value;
                Apply();
            }
        }

        /// <summary>Hide the OS cursor while the gamepad is the active device.</summary>
        public static bool HideWithGamepad { get; set; } = true;

        public static bool IsFree => _freeRequests.Count > 0 || !_gameplayLocks;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            _freeRequests.Clear();
            _gameplayLocks = false;
            HideWithGamepad = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Initialize()
        {
            InputDeviceTracker.SchemeChanged -= OnSchemeChanged;
            InputDeviceTracker.SchemeChanged += OnSchemeChanged;
            Application.focusChanged -= OnFocusChanged;
            Application.focusChanged += OnFocusChanged;
        }

        /// <summary>Requests a visible, unlocked cursor (menus). Release with <see cref="ReleaseFreeCursor"/>.</summary>
        public static void RequestFreeCursor(object owner)
        {
            if (owner != null && _freeRequests.Add(owner))
                Apply();
        }

        public static void ReleaseFreeCursor(object owner)
        {
            if (owner != null && _freeRequests.Remove(owner))
                Apply();
        }

        public static void Apply()
        {
            var free = IsFree;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free && !(HideWithGamepad && InputDeviceTracker.IsGamepad);
        }

        static void OnSchemeChanged(InputScheme _) => Apply();

        static void OnFocusChanged(bool focused)
        {
            if (focused) Apply();
        }
    }
}
