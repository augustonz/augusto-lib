using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AugustoLib.Input
{

    /// <summary>
    /// Builds human-readable (or icon) text for actions, following the device currently in use.
    /// </summary>
    public static class BindingDisplay
    {
        static InputGlyphSet _glyphs;
        static bool _glyphsResolved;

        /// <summary>Glyph set used for icons. Defaults to <see cref="AugustoLibConfig.inputGlyphs"/>.</summary>
        public static InputGlyphSet Glyphs
        {
            get
            {
                if (!_glyphsResolved)
                {
                    _glyphs = AugustoLibConfig.Instance.inputGlyphs;
                    _glyphsResolved = true;
                }
                return _glyphs;
            }
            set
            {
                _glyphs = value;
                _glyphsResolved = true;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            _glyphs = null;
            _glyphsResolved = false;
        }

        /// <summary>Text for <paramref name="action"/> on the current device (icons as TMP sprite tags when available).</summary>
        public static string GetText(InputAction action, bool useIcons = true) =>
            GetText(action, InputDeviceTracker.Current, InputDeviceTracker.LastGamepadFamily, useIcons);

        public static string GetText(InputAction action, InputScheme scheme, GamepadFamily family, bool useIcons = true)
        {
            var index = InputBindings.GetBindingIndex(action, scheme);
            if (index < 0) return string.Empty;
            return GetText(action, index, scheme, family, useIcons);
        }

        public static string GetText(InputAction action, int bindingIndex, InputScheme scheme, GamepadFamily family, bool useIcons = true)
        {
            if (action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count)
                return string.Empty;

            var bindings = action.bindings;
            if (bindings[bindingIndex].isComposite)
            {
                var parts = new List<string>();
                for (var p = bindingIndex + 1; p < bindings.Count && bindings[p].isPartOfComposite; p++)
                    parts.Add(GetText(action, p, scheme, family, useIcons));
                // Icons sit side by side; text needs a separator ("W/A/S/D").
                var allIcons = useIcons && parts.TrueForAll(p => p.StartsWith("<sprite", StringComparison.Ordinal));
                return string.Join(allIcons ? " " : "/", parts);
            }

            var display = action.GetBindingDisplayString(bindingIndex, out _, out var controlPath,
                InputBinding.DisplayStringOptions.DontIncludeInteractions);

            var glyphs = Glyphs;
            if (glyphs != null && glyphs.TryGet(scheme, family, controlPath, out var glyph, out var spriteAsset))
            {
                if (useIcons && !string.IsNullOrEmpty(glyph.spriteName))
                    return spriteAsset ? $"<sprite=\"{spriteAsset.name}\" name=\"{glyph.spriteName}\">" : $"<sprite name=\"{glyph.spriteName}\">";
                if (!string.IsNullOrEmpty(glyph.text))
                    return glyph.text;
            }

            return display;
        }

        /// <summary>Icon sprite for an action on the current device, or null.</summary>
        public static Sprite GetSprite(InputAction action)
        {
            var scheme = InputDeviceTracker.Current;
            var index = InputBindings.GetBindingIndex(action, scheme);
            if (index < 0 || Glyphs == null || action.bindings[index].isComposite) return null;

            action.GetBindingDisplayString(index, out _, out var controlPath);
            return Glyphs.TryGet(scheme, InputDeviceTracker.LastGamepadFamily, controlPath, out var glyph, out _) ? glyph.sprite : null;
        }
    }
}
