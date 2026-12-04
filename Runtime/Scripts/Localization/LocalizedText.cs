using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AugustoLib.Localization
{
    /// <summary>
    /// Keeps a TextMeshPro (or legacy UI Text) label translated. Refreshes automatically when the language changes
    /// and swaps fonts when a <see cref="LocalizationFontMap"/> is configured.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("AugustoLib/Localization/Localized Text")]
    public sealed class LocalizedText : MonoBehaviour
    {
        [SerializeField] string key;
        [Tooltip("Positional arguments for {0}, {1}...")]
        [SerializeField] List<string> arguments = new();
        [Tooltip("Swap fonts per language using the font map in AugustoLibConfig.")]
        [SerializeField] bool applyLanguageFont = true;

        TMP_Text _tmp;
        Text _legacy;
        TMP_FontAsset _originalTmpFont;
        Font _originalFont;
        object[] _runtimeArgs;

        public string Key => key;

        void Awake()
        {
            _tmp = GetComponent<TMP_Text>();
            _legacy = GetComponent<Text>();
            if (_tmp) _originalTmpFont = _tmp.font;
            if (_legacy) _originalFont = _legacy.font;
        }

        void OnEnable()
        {
            Localizer.LanguageChanged += Refresh;
            Refresh();
        }

        void OnDisable() => Localizer.LanguageChanged -= Refresh;

        /// <summary>Changes the key (and optionally the arguments) and refreshes.</summary>
        public void SetKey(string newKey, params object[] args)
        {
            key = newKey;
            _runtimeArgs = args is { Length: > 0 } ? args : null;
            Refresh();
        }

        public void SetArguments(params object[] args)
        {
            _runtimeArgs = args;
            Refresh();
        }

        public void Refresh()
        {
            if (string.IsNullOrEmpty(key) || !Localizer.IsInitialized)
                return;

            object[] args = _runtimeArgs;
            if (args == null && arguments.Count > 0)
                args = arguments.ConvertAll(a => (object)Localizer.Translate(a)).ToArray();

            var text = args != null ? Localizer.Get(key, args) : Localizer.Get(key);

            if (_tmp)
            {
                _tmp.text = text;
                if (_tmp.isRightToLeftText != (Localizer.CurrentLanguageInfo?.rightToLeft ?? false))
                    _tmp.isRightToLeftText = Localizer.CurrentLanguageInfo?.rightToLeft ?? false;
            }
            if (_legacy) _legacy.text = text;

            if (applyLanguageFont)
                ApplyFont();
        }

        void ApplyFont()
        {
            var map = AugustoLibConfig.Instance.fontMap;
            if (!map) return;

            var language = Localizer.CurrentLanguage;
            if (_tmp)
            {
                var font = map.GetTmpFont(language);
                _tmp.font = font ? font : _originalTmpFont;
            }

            if (_legacy)
            {
                var font = map.GetFont(language);
                _legacy.font = font ? font : _originalFont;
            }
        }
    }
}
