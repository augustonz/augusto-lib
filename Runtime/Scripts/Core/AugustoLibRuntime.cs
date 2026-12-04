using System;
using AugustoLib.Input;
using AugustoLib.Localization;
using AugustoLib.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AugustoLib
{
    /// <summary>
    /// Starts AugustoLib's services before the first scene loads, following <see cref="AugustoLibConfig"/>:
    /// logging (+ log file), settings (+ display/graphics), localization and input bindings.
    /// Disable <see cref="AugustoLibConfig.autoInitialize"/> to call <see cref="Initialize"/> yourself.
    /// </summary>
    public static class AugustoLibRuntime
    {
        public static bool IsInitialized { get; private set; }
        public static event Action Initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            IsInitialized = false;
            Initialized = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoInitialize()
        {
            var config = AugustoLibConfig.Instance;
            if (config.autoInitialize)
                Initialize(config);
        }

        public static void Initialize(AugustoLibConfig config = null)
        {
            if (IsInitialized)
                return;

            config ??= AugustoLibConfig.Instance;
            IsInitialized = true;

            Log.MinimumLevel = config.minimumLogLevel;
#if UNITY_EDITOR
            Log.MinimumLevel = (LogLevel)Mathf.Min((int)config.minimumLogLevel, (int)LogLevel.Debug);
            if (config.writeLogFileInEditor)
                FileLogger.Start(config.logFileName + "_editor", config.maxLogFiles);
#else
            if (config.writeLogFile)
                FileLogger.Start(config.logFileName, config.maxLogFiles);
#endif

            GameSettings.Initialize(config);

            var actions = config.inputActions ? config.inputActions : InputSystem.actions;
            InputBindings.Initialize(actions, config.enableInputActionsOnStart);

            if (config.enableLocalization)
                Localizer.InitializeAsync(LocalizationOptions.FromConfig(config)).Forget();

            Initialized?.Invoke();
        }
    }
}
