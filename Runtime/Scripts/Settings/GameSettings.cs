using System.IO;
using UnityEngine;

namespace AugustoLib.Settings
{
    /// <summary>Keys of the settings registered by AugustoLib modules.</summary>
    public static class SettingKeys
    {
        public const string MasterVolume = "audio.master";
        public const string MusicVolume = "audio.music";
        public const string SfxVolume = "audio.sfx";
        public const string AmbienceVolume = "audio.ambience";

        public const string Resolution = "display.resolution";
        public const string WindowMode = "display.windowMode";
        public const string VSync = "display.vsync";
        public const string FrameRateLimit = "display.frameRateLimit";

        public const string Quality = "graphics.quality";

        public const string Language = "language.current";

        public const string Bindings = "controls.bindings";
        public const string MouseSensitivity = "controls.mouseSensitivity";
        public const string GamepadSensitivity = "controls.gamepadSensitivity";
        public const string InvertY = "controls.invertY";
        public const string Vibration = "controls.vibration";
    }

    /// <summary>
    /// Global access to the game's <see cref="SettingsStore"/>. Initialized automatically from
    /// <see cref="AugustoLibConfig"/> (file name, version, built-in modules) and saved on quit when dirty.
    /// </summary>
    public static class GameSettings
    {
        static SettingsStore _store;

        public static bool IsInitialized => _store != null;

        public static SettingsStore Store
        {
            get
            {
                if (_store == null)
                    Initialize(AugustoLibConfig.Instance);
                return _store;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            _store = null;
            Application.quitting -= OnQuitting;
        }

        /// <summary>Creates and loads the store, then registers the built-in display/graphics settings enabled in the config.</summary>
        public static void Initialize(AugustoLibConfig config)
        {
            if (_store != null)
                return;

            var path = Path.Combine(Application.persistentDataPath, config.settingsFileName);
            _store = new SettingsStore(path, config.settingsVersion);
            _store.Load();

            if (config.registerDisplaySettings)
                DisplaySettings.Register(_store);
            if (config.registerGraphicsSettings)
                GraphicsQualitySettings.Register(_store, config.autoDetectQuality);

            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
        }

        /// <summary>Replaces the store (tests, custom storage).</summary>
        public static void SetStore(SettingsStore store) => _store = store;

        public static void Save() => Store.Save();

        public static T Get<T>(string key) where T : class, ISetting => Store.Get<T>(key);

        public static T Register<T>(T setting) where T : class, ISetting => Store.Register(setting);

        static void OnQuitting() => _store?.SaveIfDirty();
    }
}
