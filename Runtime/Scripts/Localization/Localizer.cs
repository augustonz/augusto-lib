using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AugustoLib.Settings;
using UnityEngine;

namespace AugustoLib.Localization
{
    public sealed class LocalizationOptions
    {
        public ILocalizationSource Source;
        public string DefaultLanguage = "en";
        public bool UseSystemLanguage = true;

        public static LocalizationOptions FromConfig(AugustoLibConfig config) => new()
        {
            Source = new StreamingAssetsLocalizationSource(config.localizationFolder),
            DefaultLanguage = config.defaultLanguage,
            UseSystemLanguage = config.useSystemLanguage,
        };
    }

    /// <summary>
    /// Runtime localization: string lookup with fallback to the default language, positional and named arguments,
    /// simple plurals and live language switching (persisted in the settings as <see cref="SettingKeys.Language"/>).
    /// <code>
    /// Localizer.Get("menu.play");                                  // "Play"
    /// Localizer.Get("hud.coins", 12);                              // "{0} coins" → "12 coins"
    /// Localizer.Get("hud.welcome", ("player", "Ana"));             // "Welcome, {player}!"
    /// Localizer.GetPlural("hud.enemies", 3);                       // hud.enemies.one / hud.enemies.other
    /// await Localizer.SetLanguageAsync("pt-BR");
    /// </code>
    /// </summary>
    public static class Localizer
    {
        static readonly TaggedLog Logger = Log.For("Localization");
        static readonly Regex NamedToken = new(@"\{([A-Za-z_][A-Za-z0-9_\.]*)\}", RegexOptions.Compiled);
        static readonly Regex PositionalToken = new(@"\{(\d+)(?::([^}]*))?\}", RegexOptions.Compiled);

        static ILocalizationSource _source;
        static Dictionary<string, string> _table = new();
        static Dictionary<string, string> _fallback = new();
        static readonly HashSet<string> _reportedMissing = new();
        static IReadOnlyList<LanguageInfo> _languages = Array.Empty<LanguageInfo>();
        static string _defaultLanguage = "en";
        static Task _initTask;
        static Task _switchTask = Task.CompletedTask;

        public static bool IsInitialized { get; private set; }
        public static string CurrentLanguage { get; private set; }
        public static CultureInfo CurrentCulture { get; private set; } = CultureInfo.InvariantCulture;
        public static IReadOnlyList<LanguageInfo> Languages => _languages;
        public static LanguageInfo CurrentLanguageInfo => _languages.FirstOrDefault(l => l.code == CurrentLanguage);

        /// <summary>The persisted language setting (null before initialization).</summary>
        public static OptionSetting LanguageSetting { get; private set; }

        /// <summary>Raised after the first language is loaded.</summary>
        public static event Action Initialized;

        /// <summary>Raised after every language load (including the first). Refresh texts here.</summary>
        public static event Action LanguageChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            _source = null;
            _table = new Dictionary<string, string>();
            _fallback = new Dictionary<string, string>();
            _reportedMissing.Clear();
            _languages = Array.Empty<LanguageInfo>();
            _initTask = null;
            _switchTask = Task.CompletedTask;
            IsInitialized = false;
            CurrentLanguage = null;
            CurrentCulture = CultureInfo.InvariantCulture;
            LanguageSetting = null;
            Initialized = null;
            LanguageChanged = null;
        }

        /// <summary>Loads the language list and the selected language. Safe to call more than once.</summary>
        public static Task InitializeAsync(LocalizationOptions options = null) =>
            _initTask ??= InitializeInternal(options ?? LocalizationOptions.FromConfig(AugustoLibConfig.Instance));

        static async Task InitializeInternal(LocalizationOptions options)
        {
            _source = options.Source ?? new StreamingAssetsLocalizationSource("Localization");
            _defaultLanguage = options.DefaultLanguage;

            try
            {
                _languages = await _source.GetLanguagesAsync() ?? Array.Empty<LanguageInfo>();
            }
            catch (Exception e)
            {
                Logger.Error("Could not list languages.", e);
                _languages = Array.Empty<LanguageInfo>();
            }

            var codes = _languages.Select(l => l.code).ToList();
            if (codes.Count == 0)
                Logger.Warning("No language files found. Keys will be shown as-is.");

            var defaultCode = LanguageCodes.Match(_defaultLanguage, codes) ?? codes.FirstOrDefault() ?? _defaultLanguage;
            var initial = options.UseSystemLanguage ? LanguageCodes.MatchSystemLanguage(codes) ?? defaultCode : defaultCode;

            LanguageSetting = GameSettings.Store.Register(new OptionSetting(SettingKeys.Language, initial,
                () => _languages.Select(l => new SettingOption(l.code, l.ToString())).ToList(), "language", "settings.language"));
            LanguageSetting.RefreshOptions();
            LanguageSetting.WithApply(code =>
            {
                if (IsInitialized && code != CurrentLanguage)
                    _switchTask = LoadLanguage(code);
            }, applyNow: false);

            _fallback = await SafeLoad(defaultCode);
            await LoadLanguage(LanguageSetting.Value ?? defaultCode);

            IsInitialized = true;
            Initialized?.Invoke();
        }

        static async Task<Dictionary<string, string>> SafeLoad(string code)
        {
            if (string.IsNullOrEmpty(code) || _source == null)
                return new Dictionary<string, string>();

            try
            {
                return await _source.LoadTableAsync(code) ?? new Dictionary<string, string>();
            }
            catch (Exception e)
            {
                Logger.Error($"Could not load language '{code}'.", e);
                return new Dictionary<string, string>();
            }
        }

        static async Task LoadLanguage(string code)
        {
            var table = code == _defaultLanguage && _fallback.Count > 0 ? _fallback : await SafeLoad(code);
            _table = table;
            CurrentLanguage = code;
            CurrentCulture = LanguageCodes.GetCulture(code);
            _reportedMissing.Clear();
            Logger.Debug($"Language '{code}' loaded ({table.Count} strings).");
            LanguageChanged?.Invoke();
        }

        /// <summary>Switches language (and persists the choice). Completes when the new table is loaded.</summary>
        public static Task SetLanguageAsync(string code)
        {
            if (LanguageSetting == null)
            {
                Logger.Warning("SetLanguageAsync called before initialization.");
                return Task.CompletedTask;
            }

            LanguageSetting.Value = code;
            return _switchTask;
        }

        /// <summary>Adds or overrides strings at runtime (mods, debug, tests). Applies to the current language.</summary>
        public static void AddStrings(IDictionary<string, string> strings, bool notify = true)
        {
            foreach (var pair in strings)
                _table[pair.Key] = pair.Value;
            if (notify) LanguageChanged?.Invoke();
        }

        // ---------------------------------------------------------------- Lookup

        public static bool HasKey(string key) =>
            TryGet(key, out _);

        public static bool TryGet(string key, out string value)
        {
            if (!string.IsNullOrEmpty(key) && (_table.TryGetValue(key, out value) || _fallback.TryGetValue(key, out value)))
                return true;

            // Library keys (options menu, dialogs) work out of the box.
            return LibraryStrings.TryGet(CurrentLanguage, key, out value);
        }

        /// <summary>Returns the translation, or the key itself when missing (logged once in development).</summary>
        public static string Get(string key)
        {
            if (TryGet(key, out var value))
                return value;

            ReportMissing(key);
            return key ?? string.Empty;
        }

        /// <summary>Translation formatted with positional arguments: "{0} coins".</summary>
        public static string Get(string key, params object[] args) => Format(Get(key), args);

        /// <summary>Translation formatted with named arguments: "Welcome, {player}!".</summary>
        public static string Get(string key, params (string name, object value)[] args) => FormatNamed(Get(key), args);

        public static string Get(string key, IReadOnlyDictionary<string, object> args) =>
            FormatNamed(Get(key), args.Select(p => (p.Key, p.Value)).ToArray());

        /// <summary>Returns the translation when it exists, otherwise <paramref name="fallback"/>.</summary>
        public static string GetOrDefault(string key, string fallback) => TryGet(key, out var value) ? value : fallback;

        /// <summary>Translates when <paramref name="textOrKey"/> is a known key, otherwise returns it unchanged.</summary>
        public static string Translate(string textOrKey) => TryGet(textOrKey, out var value) ? value : textOrKey ?? string.Empty;

        /// <summary>
        /// Plural lookup: uses <c>key.zero</c> (count 0, optional), <c>key.one</c> (count 1) or <c>key.other</c>, then
        /// <c>key</c>. The count is available as {0} and {count}.
        /// </summary>
        public static string GetPlural(string key, long count, params object[] extraArgs)
        {
            string text = null;
            if (count == 0) TryGet(key + ".zero", out text);
            if (text == null && count == 1) TryGet(key + ".one", out text);
            if (text == null) TryGet(key + ".other", out text);
            text ??= Get(key);

            var args = new object[1 + (extraArgs?.Length ?? 0)];
            args[0] = count;
            extraArgs?.CopyTo(args, 1);
            return Format(FormatNamed(text, ("count", count)), args);
        }

        /// <summary>
        /// Replaces {0}, {1:N0}... with the arguments using the current culture. Unlike string.Format it never throws:
        /// unknown indices and named tokens are left untouched.
        /// </summary>
        public static string Format(string text, object[] args)
        {
            if (args == null || args.Length == 0 || string.IsNullOrEmpty(text))
                return text;

            return PositionalToken.Replace(text, match =>
            {
                var index = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                if (index >= args.Length)
                    return match.Value;

                var value = args[index];
                var format = match.Groups[2].Success ? match.Groups[2].Value : null;
                return format != null && value is IFormattable formattable
                    ? formattable.ToString(format, CurrentCulture)
                    : Convert.ToString(value, CurrentCulture);
            });
        }

        public static string FormatNamed(string text, params (string name, object value)[] args)
        {
            if (args == null || args.Length == 0 || string.IsNullOrEmpty(text))
                return text;

            return NamedToken.Replace(text, match =>
            {
                var name = match.Groups[1].Value;
                foreach (var (argName, value) in args)
                {
                    if (argName == name)
                        return Convert.ToString(value, CurrentCulture);
                }
                return match.Value;
            });
        }

        static void ReportMissing(string key)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Projects without any localization files yet just see the keys, without a warning per key.
            if (IsInitialized && _languages.Count > 0 && !string.IsNullOrEmpty(key) && _reportedMissing.Add(key))
                Logger.Warning($"Missing key '{key}' for language '{CurrentLanguage}'.");
#endif
        }
    }
}
