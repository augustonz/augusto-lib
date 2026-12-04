using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;

namespace AugustoLib.Input
{
    /// <summary>
    /// Software cursor moved with the gamepad stick, built on the Input System's <see cref="VirtualMouseInput"/>.
    /// It feeds a virtual mouse to the EventSystem, so every existing UI element works with a pad without changes.
    /// <para>
    /// The cursor only appears while the gamepad is the active device <b>and</b> something requested it with
    /// <see cref="Request"/> (inventories, maps, drag &amp; drop). Menus that use regular focus navigation do not need it.
    /// Set <see cref="alwaysOnWithGamepad"/> to show it whenever a gamepad is in use.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(VirtualMouseInput))]
    [AddComponentMenu("AugustoLib/Input/Gamepad Cursor")]
    public sealed class GamepadCursor : MonoBehaviour
    {
        static readonly HashSet<object> _requests = new();
        static GamepadCursor _active;

        [SerializeField] bool alwaysOnWithGamepad;
        [SerializeField, Min(1f)] float speed = 1200f;
        [Tooltip("Assigned automatically when the VirtualMouseInput has no actions configured.")]
        [SerializeField] bool configureDefaultActions = true;

        VirtualMouseInput _virtualMouse;
        bool _visible;

        public static bool IsVisible => _active && _active._visible;

        /// <summary>Asks for the cursor (e.g. while an inventory is open). Release with <see cref="Release"/>.</summary>
        public static void Request(object owner)
        {
            if (owner == null) return;
            _requests.Add(owner);
            if (_active) _active.Refresh();
        }

        public static void Release(object owner)
        {
            if (owner == null) return;
            _requests.Remove(owner);
            if (_active) _active.Refresh();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            _requests.Clear();
            _active = null;
        }

        void Awake()
        {
            _virtualMouse = GetComponent<VirtualMouseInput>();
            _virtualMouse.cursorSpeed = speed;

            if (configureDefaultActions && _virtualMouse.stickAction.action == null)
            {
                _virtualMouse.stickAction = new InputActionProperty(new InputAction("Cursor Move", InputActionType.Value, "<Gamepad>/leftStick"));
                _virtualMouse.leftButtonAction = new InputActionProperty(new InputAction("Cursor Click", InputActionType.Button, "<Gamepad>/buttonSouth"));
                _virtualMouse.rightButtonAction = new InputActionProperty(new InputAction("Cursor Right Click", InputActionType.Button, "<Gamepad>/buttonWest"));
                _virtualMouse.scrollWheelAction = new InputActionProperty(new InputAction("Cursor Scroll", InputActionType.Value, "<Gamepad>/rightStick"));
            }
        }

        void OnEnable()
        {
            _active = this;
            InputDeviceTracker.SchemeChanged += OnSchemeChanged;
            _visible = true; // force the first refresh to apply
            SetVisible(false);
            Refresh();
        }

        void OnDisable()
        {
            InputDeviceTracker.SchemeChanged -= OnSchemeChanged;
            if (_active == this) _active = null;
        }

        void OnSchemeChanged(InputScheme scheme) => Refresh();

        void Refresh()
        {
            var shouldShow = InputDeviceTracker.IsGamepad && (alwaysOnWithGamepad || _requests.Count > 0);
            SetVisible(shouldShow);
        }

        void SetVisible(bool visible)
        {
            if (_visible == visible) return;
            _visible = visible;

            if (visible)
                WarpToCenterOrMouse();

            _virtualMouse.enabled = visible;
            if (_virtualMouse.cursorGraphic) _virtualMouse.cursorGraphic.enabled = visible;
        }

        void WarpToCenterOrMouse()
        {
            var target = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            foreach (var device in InputSystem.devices)
            {
                if (device is Mouse mouse && mouse.native)
                {
                    target = mouse.position.ReadValue();
                    break;
                }
            }

            var virtualMouse = _virtualMouse.virtualMouse;
            if (virtualMouse != null)
                InputState.Change(virtualMouse.position, target);

            var cursor = _virtualMouse.cursorTransform;
            if (cursor && cursor.parent is RectTransform parent)
            {
                var canvas = cursor.GetComponentInParent<Canvas>();
                var cam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, target, cam, out var local))
                    cursor.anchoredPosition = local;
            }
        }
    }
}
