using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace AugustoLib.Localization
{
    /// <summary>
    /// Per-language fonts, e.g. a CJK font for "ja"/"zh-Hans" or an Arabic font for "ar". Codes match exactly first,
    /// then by base language ("zh" matches "zh-Hant"). Languages without an entry keep the label's own font.
    /// </summary>
    [CreateAssetMenu(menuName = "AugustoLib/Localization Font Map", fileName = "LocalizationFontMap")]
    public sealed class LocalizationFontMap : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string languageCode;
            public TMP_FontAsset tmpFont;
            public Font legacyFont;
        }

        [SerializeField] List<Entry> entries = new();

        public TMP_FontAsset GetTmpFont(string languageCode) => Find(languageCode)?.tmpFont;
        public Font GetFont(string languageCode) => Find(languageCode)?.legacyFont;

        Entry? Find(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;

            foreach (var entry in entries)
                if (string.Equals(entry.languageCode, code, StringComparison.OrdinalIgnoreCase))
                    return entry;

            var baseCode = code.Split('-')[0];
            foreach (var entry in entries)
                if (string.Equals(entry.languageCode, baseCode, StringComparison.OrdinalIgnoreCase))
                    return entry;

            return null;
        }
    }
}
