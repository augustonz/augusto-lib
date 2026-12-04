using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AugustoLib.Input
{
    /// <summary>
    /// Maps controls to button icons per device family. Icons come from a TMP sprite asset (so they can be inlined in
    /// text with &lt;sprite name=...&gt;) and/or plain sprites for Image components.
    /// Control paths are the device-less part of the binding, e.g. "buttonSouth", "space", "leftButton", "dpad/up".
    /// </summary>
    [CreateAssetMenu(menuName = "AugustoLib/Input Glyph Set", fileName = "InputGlyphSet")]
    public sealed class InputGlyphSet : ScriptableObject
    {
        [Serializable]
        public struct Glyph
        {
            public string controlPath;
            [Tooltip("Sprite name inside the TMP sprite asset.")]
            public string spriteName;
            public Sprite sprite;
            [Tooltip("Text used instead of the default display string (optional).")]
            public string text;
        }

        [Serializable]
        public sealed class GlyphTable
        {
            public TMP_SpriteAsset spriteAsset;
            public List<Glyph> glyphs = new();

            internal Dictionary<string, Glyph> Lookup;
        }

        public GlyphTable keyboardMouse = new();
        public GlyphTable xbox = new();
        public GlyphTable playStation = new();
        public GlyphTable nintendoSwitch = new();
        [Tooltip("Used for unknown gamepads and as a fallback for the brand tables.")]
        public GlyphTable genericGamepad = new();

        public bool TryGet(InputScheme scheme, GamepadFamily family, string controlPath, out Glyph glyph, out TMP_SpriteAsset spriteAsset)
        {
            glyph = default;
            spriteAsset = null;
            if (string.IsNullOrEmpty(controlPath)) return false;

            if (scheme == InputScheme.KeyboardMouse)
                return TryGet(keyboardMouse, controlPath, out glyph, out spriteAsset);

            var table = family switch
            {
                GamepadFamily.Xbox => xbox,
                GamepadFamily.PlayStation => playStation,
                GamepadFamily.Switch => nintendoSwitch,
                _ => genericGamepad,
            };

            return TryGet(table, controlPath, out glyph, out spriteAsset) || TryGet(genericGamepad, controlPath, out glyph, out spriteAsset);
        }

        static bool TryGet(GlyphTable table, string controlPath, out Glyph glyph, out TMP_SpriteAsset spriteAsset)
        {
            spriteAsset = table?.spriteAsset;
            glyph = default;
            if (table == null) return false;

            if (table.Lookup == null)
            {
                table.Lookup = new Dictionary<string, Glyph>(StringComparer.OrdinalIgnoreCase);
                foreach (var g in table.glyphs)
                    if (!string.IsNullOrEmpty(g.controlPath))
                        table.Lookup[g.controlPath.TrimStart('/')] = g;
            }

            return table.Lookup.TryGetValue(controlPath.TrimStart('/'), out glyph);
        }

        void OnValidate()
        {
            keyboardMouse.Lookup = xbox.Lookup = playStation.Lookup = nintendoSwitch.Lookup = genericGamepad.Lookup = null;
        }
    }
}
