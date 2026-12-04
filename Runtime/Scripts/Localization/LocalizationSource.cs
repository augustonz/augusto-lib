using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AugustoLib.Localization
{
    [Serializable]
    public sealed class LanguageInfo
    {
        /// <summary>Language code, e.g. "en", "pt-BR", "zh-Hans". Matches the file name.</summary>
        public string code;

        /// <summary>Name in the language itself ("Português (Brasil)"), shown in language pickers.</summary>
        public string name;

        public string englishName;
        public bool rightToLeft;

        public override string ToString() => string.IsNullOrEmpty(name) ? code : name;
    }

    /// <summary>Provides the list of languages and their string tables.</summary>
    public interface ILocalizationSource
    {
        Task<IReadOnlyList<LanguageInfo>> GetLanguagesAsync();
        Task<Dictionary<string, string>> LoadTableAsync(string languageCode);
    }

    /// <summary>
    /// Reads <c>StreamingAssets/&lt;folder&gt;/&lt;code&gt;.json</c> files. Files are JSON objects; nested objects are
    /// flattened with dots (<c>{"menu":{"play":"Play"}}</c> → <c>menu.play</c>). An optional <c>languages.json</c>
    /// (<c>[{"code":"en","name":"English"}]</c>) defines order and names; otherwise every json file is a language and the
    /// name comes from its <c>language.name</c> key. Players can add or edit files (mod-friendly).
    /// </summary>
    public sealed class StreamingAssetsLocalizationSource : ILocalizationSource
    {
        public const string IndexFileName = "languages.json";
        public const string LanguageNameKey = "language.name";

        readonly string _folder;

        public StreamingAssetsLocalizationSource(string folder)
        {
            _folder = Path.IsPathRooted(folder) ? folder : Path.Combine(Application.streamingAssetsPath, folder ?? "Localization");
        }

        public string Folder => _folder;

        public async Task<IReadOnlyList<LanguageInfo>> GetLanguagesAsync()
        {
            if (!Directory.Exists(_folder))
                return Array.Empty<LanguageInfo>();

            var indexPath = Path.Combine(_folder, IndexFileName);
            if (File.Exists(indexPath))
            {
                var json = await Task.Run(() => File.ReadAllText(indexPath));
                var token = JToken.Parse(json);
                var array = token as JArray ?? token["languages"] as JArray;
                if (array != null)
                    return array.ToObject<List<LanguageInfo>>().Where(l => !string.IsNullOrEmpty(l.code)).ToList();
            }

            var files = Directory.GetFiles(_folder, "*.json")
                .Where(f => !string.Equals(Path.GetFileName(f), IndexFileName, StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f)
                .ToList();

            var languages = new List<LanguageInfo>();
            foreach (var file in files)
            {
                var code = Path.GetFileNameWithoutExtension(file);
                string name = null;
                try
                {
                    var table = await LoadFileAsync(file);
                    table.TryGetValue(LanguageNameKey, out name);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Localization] Could not read '{file}': {e.Message}");
                    continue;
                }

                languages.Add(new LanguageInfo
                {
                    code = code,
                    name = name ?? LanguageCodes.GetNativeName(code),
                    englishName = LanguageCodes.GetEnglishName(code),
                    rightToLeft = LanguageCodes.IsRightToLeft(code),
                });
            }

            return languages;
        }

        public async Task<Dictionary<string, string>> LoadTableAsync(string languageCode)
        {
            var path = Path.Combine(_folder, languageCode + ".json");
            return File.Exists(path) ? await LoadFileAsync(path) : new Dictionary<string, string>();
        }

        static async Task<Dictionary<string, string>> LoadFileAsync(string path)
        {
            var text = await Task.Run(() => File.ReadAllText(path));
            return LocalizationJson.Flatten(JObject.Parse(text));
        }
    }

    /// <summary>In-memory source (tests, procedurally generated tables).</summary>
    public sealed class DictionaryLocalizationSource : ILocalizationSource
    {
        readonly List<LanguageInfo> _languages = new();
        readonly Dictionary<string, Dictionary<string, string>> _tables = new();

        public DictionaryLocalizationSource Add(string code, Dictionary<string, string> table, string name = null)
        {
            _languages.Add(new LanguageInfo { code = code, name = name ?? code, englishName = name ?? code });
            _tables[code] = table;
            return this;
        }

        public Task<IReadOnlyList<LanguageInfo>> GetLanguagesAsync() => Task.FromResult<IReadOnlyList<LanguageInfo>>(_languages);

        public Task<Dictionary<string, string>> LoadTableAsync(string languageCode) =>
            Task.FromResult(_tables.TryGetValue(languageCode, out var t) ? new Dictionary<string, string>(t) : new Dictionary<string, string>());
    }

    public static class LocalizationJson
    {
        /// <summary>Flattens nested objects into dotted keys. Arrays become key.0, key.1, ...</summary>
        public static Dictionary<string, string> Flatten(JObject root)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            Visit(root, null, result);
            return result;
        }

        static void Visit(JToken token, string prefix, Dictionary<string, string> result)
        {
            switch (token)
            {
                case JObject obj:
                    foreach (var property in obj.Properties())
                        Visit(property.Value, prefix == null ? property.Name : prefix + "." + property.Name, result);
                    break;
                case JArray array:
                    for (var i = 0; i < array.Count; i++)
                        Visit(array[i], prefix + "." + i.ToString(CultureInfo.InvariantCulture), result);
                    break;
                case JValue value when prefix != null:
                    result[prefix] = value.Type == JTokenType.Null ? string.Empty : Convert.ToString(value.Value, CultureInfo.InvariantCulture);
                    break;
            }
        }

        /// <summary>Builds a flat JSON object (sorted keys) from a table.</summary>
        public static JObject ToJson(IDictionary<string, string> table)
        {
            var obj = new JObject();
            foreach (var pair in table.OrderBy(p => p.Key, StringComparer.Ordinal))
                obj[pair.Key] = pair.Value;
            return obj;
        }
    }

    /// <summary>Language code helpers.</summary>
    public static class LanguageCodes
    {
        static readonly HashSet<string> RtlLanguages = new(StringComparer.OrdinalIgnoreCase) { "ar", "he", "fa", "ur", "ps", "yi" };

        public static bool IsRightToLeft(string code) => !string.IsNullOrEmpty(code) && RtlLanguages.Contains(code.Split('-')[0]);

        public static string GetNativeName(string code)
        {
            try
            {
                var name = CultureInfo.GetCultureInfo(code).NativeName;
                return string.IsNullOrEmpty(name) ? code : char.ToUpper(name[0], CultureInfo.GetCultureInfo(code)) + name.Substring(1);
            }
            catch (CultureNotFoundException)
            {
                return code;
            }
        }

        public static string GetEnglishName(string code)
        {
            try { return CultureInfo.GetCultureInfo(code).EnglishName; }
            catch (CultureNotFoundException) { return code; }
        }

        public static CultureInfo GetCulture(string code)
        {
            try { return string.IsNullOrEmpty(code) ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(code); }
            catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
        }

        /// <summary>Best match for the OS language among <paramref name="available"/> codes, or null.</summary>
        public static string MatchSystemLanguage(IEnumerable<string> available) => Match(FromSystemLanguage(Application.systemLanguage), available);

        /// <summary>Exact match first, then same base language ("pt" ↔ "pt-BR").</summary>
        public static string Match(string wanted, IEnumerable<string> available)
        {
            if (string.IsNullOrEmpty(wanted)) return null;
            var list = available.ToList();
            var exact = list.FirstOrDefault(c => string.Equals(c, wanted, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;

            var baseCode = wanted.Split('-')[0];
            return list.FirstOrDefault(c => string.Equals(c.Split('-')[0], baseCode, StringComparison.OrdinalIgnoreCase));
        }

        public static string FromSystemLanguage(SystemLanguage language) => language switch
        {
            SystemLanguage.Afrikaans => "af",
            SystemLanguage.Arabic => "ar",
            SystemLanguage.Basque => "eu",
            SystemLanguage.Belarusian => "be",
            SystemLanguage.Bulgarian => "bg",
            SystemLanguage.Catalan => "ca",
            SystemLanguage.Chinese => "zh-Hans",
            SystemLanguage.ChineseSimplified => "zh-Hans",
            SystemLanguage.ChineseTraditional => "zh-Hant",
            SystemLanguage.Czech => "cs",
            SystemLanguage.Danish => "da",
            SystemLanguage.Dutch => "nl",
            SystemLanguage.English => "en",
            SystemLanguage.Estonian => "et",
            SystemLanguage.Faroese => "fo",
            SystemLanguage.Finnish => "fi",
            SystemLanguage.French => "fr",
            SystemLanguage.German => "de",
            SystemLanguage.Greek => "el",
            SystemLanguage.Hebrew => "he",
            SystemLanguage.Hungarian => "hu",
            SystemLanguage.Icelandic => "is",
            SystemLanguage.Indonesian => "id",
            SystemLanguage.Italian => "it",
            SystemLanguage.Japanese => "ja",
            SystemLanguage.Korean => "ko",
            SystemLanguage.Latvian => "lv",
            SystemLanguage.Lithuanian => "lt",
            SystemLanguage.Norwegian => "no",
            SystemLanguage.Polish => "pl",
            SystemLanguage.Portuguese => "pt",
            SystemLanguage.Romanian => "ro",
            SystemLanguage.Russian => "ru",
            SystemLanguage.SerboCroatian => "sr",
            SystemLanguage.Slovak => "sk",
            SystemLanguage.Slovenian => "sl",
            SystemLanguage.Spanish => "es",
            SystemLanguage.Swedish => "sv",
            SystemLanguage.Thai => "th",
            SystemLanguage.Turkish => "tr",
            SystemLanguage.Ukrainian => "uk",
            SystemLanguage.Vietnamese => "vi",
            SystemLanguage.Hindi => "hi",
            _ => null,
        };
    }
}
