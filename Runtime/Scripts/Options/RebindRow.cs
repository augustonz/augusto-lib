using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AugustoLib.Input;
using AugustoLib.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AugustoLib.Options
{
    /// <summary>
    /// One row of a controls menu: action name, a keyboard/mouse binding button, a gamepad binding button and a reset
    /// button. Clicking a binding listens for a new control (Esc / Start cancels).
    /// </summary>
    [AddComponentMenu("AugustoLib/Options/Rebind Row")]
    public sealed class RebindRow : MonoBehaviour
    {
        [Serializable]
        public sealed class Slot
        {
            public Button button;
            public TMP_Text text;
            [Tooltip("Binding group (control scheme) to edit, e.g. \"Keyboard&Mouse\". Empty = detect by device.")]
            public string bindingGroup;
            public InputScheme scheme;
        }

        [SerializeField] InputActionReference actionReference;
        [Tooltip("Alternative to the reference: \"Map/Action\" looked up in the rebinding asset.")]
        [SerializeField] string actionPath;
        [SerializeField] TMP_Text actionLabel;
        [Tooltip("Text or localization key. Empty = input.action.<map>.<action>, falling back to the action name.")]
        [SerializeField] string labelOverride;

        [SerializeField] Slot keyboardSlot = new() { scheme = InputScheme.KeyboardMouse };
        [SerializeField] Slot gamepadSlot = new() { scheme = InputScheme.Gamepad };
        [SerializeField] Button resetButton;

        [SerializeField] string waitingText = "ui.rebind.waiting";
        [SerializeField] bool useIcons = true;
        [SerializeField] DuplicateBindingPolicy duplicates = DuplicateBindingPolicy.Swap;

        InputAction _action;
        Slot _listeningSlot;

        public InputAction Action => _action ??= ResolveAction();

        /// <summary>Configures the row at runtime (used by <see cref="RebindList"/>).</summary>
        public void Setup(InputAction action, string label = null, string keyboardGroup = null, string gamepadGroup = null)
        {
            _action = action;
            labelOverride = label;
            if (keyboardGroup != null) keyboardSlot.bindingGroup = keyboardGroup;
            if (gamepadGroup != null) gamepadSlot.bindingGroup = gamepadGroup;
            if (isActiveAndEnabled) Refresh();
        }

        void Awake()
        {
            if (keyboardSlot.button) keyboardSlot.button.onClick.AddListener(() => StartRebind(keyboardSlot));
            if (gamepadSlot.button) gamepadSlot.button.onClick.AddListener(() => StartRebind(gamepadSlot));
            if (resetButton) resetButton.onClick.AddListener(ResetBindings);
        }

        void OnEnable()
        {
            InputBindings.BindingsChanged += Refresh;
            InputDeviceTracker.DeviceChanged += OnDeviceChanged;
            Localizer.LanguageChanged += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            InputBindings.BindingsChanged -= Refresh;
            InputDeviceTracker.DeviceChanged -= OnDeviceChanged;
            Localizer.LanguageChanged -= Refresh;
            if (_listeningSlot != null) InputBindings.CancelRebind();
        }

        void OnDeviceChanged(InputDevice _) => Refresh();

        InputAction ResolveAction()
        {
            if (actionReference && actionReference.action != null)
            {
                InputBindings.EnsureAsset(actionReference.asset);
                // Use the runtime asset's instance so overrides are shared.
                var asset = InputBindings.Asset;
                return asset ? asset.FindAction(actionReference.action.id) ?? actionReference.action : actionReference.action;
            }

            return !string.IsNullOrEmpty(actionPath) && InputBindings.Asset ? InputBindings.Asset.FindAction(actionPath) : null;
        }

        public void Refresh()
        {
            var action = Action;
            if (actionLabel) actionLabel.text = GetLabel(action);

            RefreshSlot(keyboardSlot, action);
            RefreshSlot(gamepadSlot, action);

            if (resetButton)
                resetButton.interactable = action != null && (HasOverride(action, keyboardSlot) || HasOverride(action, gamepadSlot));
        }

        string GetLabel(InputAction action)
        {
            if (!string.IsNullOrEmpty(labelOverride)) return Localizer.Translate(labelOverride);
            if (action == null) return "—";
            var key = $"input.action.{action.actionMap?.name}.{action.name}".ToLowerInvariant().Replace(' ', '_');
            return Localizer.GetOrDefault(key, Nicify(action.name));
        }

        static string Nicify(string name) => Regex.Replace(name ?? string.Empty, "(?<=[a-z])(?=[A-Z])", " ");

        int GetIndex(InputAction action, Slot slot) =>
            action == null ? -1 :
            !string.IsNullOrEmpty(slot.bindingGroup) ? InputBindings.GetBindingIndex(action, slot.bindingGroup) :
            InputBindings.GetBindingIndex(action, slot.scheme);

        bool HasOverride(InputAction action, Slot slot) => InputBindings.HasOverride(action, GetIndex(action, slot));

        void RefreshSlot(Slot slot, InputAction action)
        {
            if (slot == null || (!slot.button && !slot.text)) return;

            var index = GetIndex(action, slot);
            if (slot.button) slot.button.interactable = index >= 0;
            if (!slot.text) return;

            if (_listeningSlot == slot)
            {
                var part = InputBindings.CurrentOperation?.PartName;
                slot.text.text = Localizer.Translate(waitingText) + (string.IsNullOrEmpty(part) ? string.Empty : $" ({Nicify(part)})");
                return;
            }

            var display = index >= 0 ? BindingDisplay.GetText(action, index, slot.scheme, InputDeviceTracker.LastGamepadFamily, useIcons) : string.Empty;
            slot.text.text = string.IsNullOrEmpty(display) ? "—" : display;
        }

        void StartRebind(Slot slot)
        {
            var action = Action;
            var index = GetIndex(action, slot);
            if (index < 0) return;

            _listeningSlot = slot;
            InputBindings.StartRebind(action, index, new RebindOptions { Duplicates = duplicates }, _ =>
            {
                _listeningSlot = null;
                if (!this) return;
                Refresh();
                if (slot.button && EventSystem.current && slot.button.gameObject.activeInHierarchy)
                    EventSystem.current.SetSelectedGameObject(slot.button.gameObject);
            });

            if (_listeningSlot == slot) Refresh();
        }

        void Update()
        {
            // Composite rebinding moves through parts; keep the waiting text in sync.
            if (_listeningSlot != null) RefreshSlot(_listeningSlot, Action);
        }

        void ResetBindings()
        {
            var action = Action;
            if (action == null) return;
            InputBindings.ResetBinding(action, GetIndex(action, keyboardSlot));
            InputBindings.ResetBinding(action, GetIndex(action, gamepadSlot));
        }
    }
}
