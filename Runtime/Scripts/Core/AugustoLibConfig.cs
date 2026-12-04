using AugustoLib.Loading;
using AugustoLib.Localization;
using AugustoLib.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AugustoLib
{
    /// <summary>
    /// Project-wide configuration for AugustoLib. Create one with <b>AugustoLib ▸ Create Config Asset</b>; it must live
    /// in a Resources folder as <c>Resources/AugustoLibConfig.asset</c>. When no asset exists, defaults are used.
    /// </summary>
    [CreateAssetMenu(menuName = "AugustoLib/Config", fileName = ResourcesPath)]
    public sealed class AugustoLibConfig : ScriptableObject
    {
        public const string ResourcesPath = "AugustoLibConfig";

        [Header("Startup")]
        [Tooltip("Initialize logging, settings, saves, localization and input automatically before the first scene loads.")]
        public bool autoInitialize = true;

        [Header("Logging")]
        public LogLevel minimumLogLevel = LogLevel.Info;
        [Tooltip("Write all Unity logs to persistentDataPath/Logs in player builds.")]
        public bool writeLogFile = true;
        public bool writeLogFileInEditor;
        public string logFileName = "game";
        [Min(1)] public int maxLogFiles = 5;

        [Header("Save System")]
        public string saveFolder = "Saves";
        public string saveExtension = ".sav";
        [Tooltip("Version written into every save. Bump it and register migrations when the save data shape changes.")]
        [Min(1)] public int saveDataVersion = 1;
        public bool compressSaves;
        public bool encryptSaves;
        [Tooltip("Passphrase used to derive the AES key. Deters casual editing; it is not a security boundary.")]
        public string encryptionKey = "change-me";
        [Tooltip("Keep the previous save as .bak and fall back to it when the main file is corrupted.")]
        public bool keepBackups = true;

        [Header("Settings")]
        public string settingsFileName = "settings.json";
        [Tooltip("Bump to discard every stored setting (e.g. after changing defaults or keys).")]
        [Min(1)] public int settingsVersion = 1;
        [Tooltip("Register resolution / window mode / vSync / frame-rate settings.")]
        public bool registerDisplaySettings = true;
        [Tooltip("Register the quality preset setting.")]
        public bool registerGraphicsSettings = true;
        [Tooltip("When no quality is stored yet, pick one from the hardware (VRAM / CPU) instead of the project default.")]
        public bool autoDetectQuality;

        [Header("Localization")]
        public bool enableLocalization = true;
        [Tooltip("Folder inside StreamingAssets containing <language>.json files.")]
        public string localizationFolder = "Localization";
        public string defaultLanguage = "en";
        [Tooltip("Pick the operating system language on first launch when it is available.")]
        public bool useSystemLanguage = true;
        [Tooltip("Optional per-language fonts (CJK, Cyrillic, ...).")]
        public LocalizationFontMap fontMap;

        [Header("Input")]
        [Tooltip("Actions used by the rebinding system. Binding overrides are persisted in the settings file.")]
        public InputActionAsset inputActions;
        public bool enableInputActionsOnStart = true;
        [Tooltip("Optional button icons per device family.")]
        public AugustoLib.Input.InputGlyphSet inputGlyphs;

        [Header("UI")]
        public Vector2 referenceResolution = new(1920, 1080);
        [Tooltip("Optional overrides. When empty the defaults from Resources/AugustoLib are used.")]
        public ConfirmDialog confirmDialogPrefab;
        public ToastView toastPrefab;
        public LoadingScreenView loadingScreenPrefab;

        static AugustoLibConfig _instance;

        public static AugustoLibConfig Instance
        {
            get
            {
                if (_instance)
                    return _instance;

                _instance = Resources.Load<AugustoLibConfig>(ResourcesPath);
                if (!_instance)
                {
                    _instance = CreateInstance<AugustoLibConfig>();
                    _instance.name = "AugustoLibConfig (defaults)";
                    _instance.hideFlags = HideFlags.DontSave;
                }

                return _instance;
            }
            set => _instance = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => _instance = null;
    }
}
