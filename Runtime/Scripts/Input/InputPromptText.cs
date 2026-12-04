using System.Text.RegularExpressions;
using AugustoLib.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AugustoLib.Input
{
    /// <summary>
    /// Text with input prompts that follow the active device and the player's bindings, e.g.
    /// <c>"Press {Jump} to jump"</c> or <c>"{Player/Interact} Open"</c>. The template can be a localization key.
    /// Tokens name an action (optionally "Map/Action") of the rebinding asset.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    [AddComponentMenu("AugustoLib/Input/Input Prompt Text")]
    public sealed class InputPromptText : MonoBehaviour
    {
        static readonly Regex Token = new(@"\{([A-Za-z0-9_ \-]+(?:/[A-Za-z0-9_ \-]+)?)\}", RegexOptions.Compiled);

        [Tooltip("Text or localization key. Use {ActionName} or {Map/ActionName} for prompts.")]
        [SerializeField, TextArea] string template = "Press {Jump}";
        [Tooltip("Optional: actions are looked up here instead of the rebinding asset.")]
        [SerializeField] InputActionAsset actions;
        [SerializeField] bool useIcons = true;

        TMP_Text _text;

        public string Template
        {
            get => template;
            set
            {
                template = value;
                Refresh();
            }
        }

        void Awake() => _text = GetComponent<TMP_Text>();

        void OnEnable()
        {
            InputDeviceTracker.SchemeChanged += OnSchemeChanged;
            InputDeviceTracker.DeviceChanged += OnDeviceChanged;
            InputBindings.BindingsChanged += Refresh;
            Localizer.LanguageChanged += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            InputDeviceTracker.SchemeChanged -= OnSchemeChanged;
            InputDeviceTracker.DeviceChanged -= OnDeviceChanged;
            InputBindings.BindingsChanged -= Refresh;
            Localizer.LanguageChanged -= Refresh;
        }

        void OnSchemeChanged(InputScheme _) => Refresh();
        void OnDeviceChanged(InputDevice _) => Refresh();

        public void Refresh()
        {
            if (!_text) return;
            var asset = actions ? actions : InputBindings.Asset;
            var source = Localizer.Translate(template);

            _text.text = Token.Replace(source, match =>
            {
                var action = asset ? asset.FindAction(match.Groups[1].Value) : null;
                if (action == null) return match.Value;
                var display = BindingDisplay.GetText(action, useIcons);
                return string.IsNullOrEmpty(display) ? "—" : display;
            });
        }
    }
}
