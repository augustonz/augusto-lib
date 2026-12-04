using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace AugustoLib.Settings
{
    /// <summary>
    /// Desktop display settings: resolution, window mode, vSync and frame-rate limit.
    /// Resolution and window mode are applied together; nothing is applied in the Editor (it would resize the Game view).
    /// </summary>
    public static class DisplaySettings
    {
        public const string Exclusive = "exclusive";
        public const string Borderless = "borderless";
        public const string Windowed = "windowed";

        public static OptionSetting Resolution { get; private set; }
        public static OptionSetting WindowMode { get; private set; }
        public static BoolSetting VSync { get; private set; }
        public static OptionSetting FrameRateLimit { get; private set; }

        static readonly int[] FrameRates = { 30, 60, 75, 90, 120, 144, 165, 240 };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            Resolution = null;
            WindowMode = null;
            VSync = null;
            FrameRateLimit = null;
        }

        public static void Register(SettingsStore store)
        {
            var native = Screen.currentResolution;

            WindowMode = store.Register(new OptionSetting(SettingKeys.WindowMode, Borderless, GetWindowModes(), "display", "settings.display.windowMode"));
            Resolution = store.Register(new OptionSetting(SettingKeys.Resolution, ToId(native.width, native.height), GetResolutions, "display", "settings.display.resolution"));
            VSync = store.Register(new BoolSetting(SettingKeys.VSync, true, "display", "settings.display.vsync"));
            FrameRateLimit = store.Register(new OptionSetting(SettingKeys.FrameRateLimit, "0", GetFrameRates, "display", "settings.display.frameRateLimit"));

            Resolution.WithApply(_ => ApplyScreen());
            WindowMode.WithApply(_ => ApplyScreen());
            VSync.WithApply(_ => ApplyFrameRate());
            FrameRateLimit.WithApply(_ => ApplyFrameRate());
        }

        /// <summary>Applies vSync and the frame-rate cap (vSync wins when both are on).</summary>
        public static void ApplyFrameRate()
        {
            var vsync = VSync?.Value ?? true;
            QualitySettings.vSyncCount = vsync ? 1 : 0;

            var limit = 0;
            if (FrameRateLimit != null)
                int.TryParse(FrameRateLimit.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out limit);

            Application.targetFrameRate = vsync || limit <= 0 ? -1 : limit;
        }

        public static void ApplyScreen()
        {
            if (Resolution == null || WindowMode == null)
                return;

            var mode = ToFullScreenMode(WindowMode.Value);
            if (!TryParse(Resolution.Value, out var width, out var height))
            {
                width = Screen.currentResolution.width;
                height = Screen.currentResolution.height;
            }

#if UNITY_EDITOR
            Log.Debug($"[DisplaySettings] {width}x{height} {mode} (not applied in the Editor).");
#else
            if (Screen.width == width && Screen.height == height && Screen.fullScreenMode == mode)
                return;
            Screen.SetResolution(width, height, mode);
#endif
        }

        public static FullScreenMode ToFullScreenMode(string id) => id switch
        {
            Exclusive => FullScreenMode.ExclusiveFullScreen,
            Windowed => FullScreenMode.Windowed,
            _ => FullScreenMode.FullScreenWindow,
        };

        static IReadOnlyList<SettingOption> GetWindowModes()
        {
            var list = new List<SettingOption>();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            list.Add(new SettingOption(Exclusive, "Fullscreen", "settings.display.windowMode.exclusive"));
#endif
            list.Add(new SettingOption(Borderless, "Borderless Window", "settings.display.windowMode.borderless"));
            list.Add(new SettingOption(Windowed, "Windowed", "settings.display.windowMode.windowed"));
            return list;
        }

        static IReadOnlyList<SettingOption> GetResolutions()
        {
            var sizes = Screen.resolutions
                .Select(r => (r.width, r.height))
                .Distinct()
                .OrderByDescending(r => r.width * r.height)
                .ToList();

            var native = (Screen.currentResolution.width, Screen.currentResolution.height);
            if (!sizes.Contains(native))
                sizes.Insert(0, native);

            return sizes.Select(r => new SettingOption(ToId(r.width, r.height), $"{r.width} × {r.height}")).ToList();
        }

        static IReadOnlyList<SettingOption> GetFrameRates()
        {
            var rates = new SortedSet<int>(FrameRates);
            var refresh = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            if (refresh > 0) rates.Add(refresh);

            var list = new List<SettingOption> { new("0", "Unlimited", "settings.display.frameRateLimit.unlimited") };
            list.AddRange(rates.Select(r => new SettingOption(r.ToString(CultureInfo.InvariantCulture), $"{r} FPS")));
            return list;
        }

        public static string ToId(int width, int height) => $"{width}x{height}";

        public static bool TryParse(string id, out int width, out int height)
        {
            width = height = 0;
            if (string.IsNullOrEmpty(id)) return false;
            var parts = id.Split('x');
            return parts.Length == 2
                   && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out width)
                   && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out height);
        }
    }

    /// <summary>Quality preset setting backed by the project's Quality levels (Project Settings ▸ Quality).</summary>
    public static class GraphicsQualitySettings
    {
        public static OptionSetting Quality { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => Quality = null;

        public static void Register(SettingsStore store, bool autoDetect)
        {
            var names = QualitySettings.names;
            if (names.Length == 0)
                return;

            var defaultIndex = autoDetect ? SuggestQualityLevel() : QualitySettings.GetQualityLevel();
            var options = names.Select(n => new SettingOption(n, n, "settings.graphics.quality." + n.ToLowerInvariant().Replace(' ', '_'))).ToList();

            Quality = store.Register(new OptionSetting(SettingKeys.Quality, names[Mathf.Clamp(defaultIndex, 0, names.Length - 1)], options, "graphics", "settings.graphics.quality"));
            Quality.WithApply(Apply);
        }

        static void Apply(string name)
        {
            var index = System.Array.IndexOf(QualitySettings.names, name);
            if (index < 0 || index == QualitySettings.GetQualityLevel())
                return;

            QualitySettings.SetQualityLevel(index, applyExpensiveChanges: true);

            // Every quality level carries its own vSync value; restore the user's choice.
            DisplaySettings.ApplyFrameRate();
        }

        /// <summary>
        /// Rough hardware heuristic: maps video memory (and CPU cores as a tie-breaker) onto the available
        /// quality levels. Only used for the first launch when "auto detect" is enabled.
        /// </summary>
        public static int SuggestQualityLevel()
        {
            var levels = QualitySettings.names.Length;
            if (levels <= 1) return 0;

            var vram = SystemInfo.graphicsMemorySize;
            float score = vram switch
            {
                < 1500 => 0f,
                < 3000 => 0.35f,
                < 6000 => 0.7f,
                _ => 1f,
            };

            if (SystemInfo.processorCount <= 2) score = Mathf.Min(score, 0.35f);

            return Mathf.Clamp(Mathf.RoundToInt(score * (levels - 1)), 0, levels - 1);
        }
    }
}
