using System.Linq;
using AugustoLib.Loading;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AugustoLib.EditorTools
{
    /// <summary>
    /// "Play From Boot Scene": pressing Play always starts from the boot scene (first enabled scene in the build list,
    /// or a chosen one). The <see cref="Bootstrapper"/> then returns to the scene that was open in the editor.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromBootScene
    {
        const string MenuPath = "Tools/AugustoLib/Play From Boot Scene";
        static readonly string EnabledKey = $"AugustoLib.PlayFromBoot.Enabled.{Application.dataPath.GetHashCode()}";
        static readonly string ScenePathKey = $"AugustoLib.PlayFromBoot.Scene.{Application.dataPath.GetHashCode()}";

        static PlayFromBootScene()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.delayCall += Apply;
        }

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(EnabledKey, false);
            set
            {
                EditorPrefs.SetBool(EnabledKey, value);
                Apply();
            }
        }

        /// <summary>Explicit boot scene; empty = first enabled scene in the build list.</summary>
        public static string BootScenePath
        {
            get
            {
                var explicitPath = EditorPrefs.GetString(ScenePathKey, string.Empty);
                if (!string.IsNullOrEmpty(explicitPath) && AssetDatabase.LoadAssetAtPath<SceneAsset>(explicitPath))
                    return explicitPath;
                return EditorBuildSettings.scenes.FirstOrDefault(s => s.enabled)?.path;
            }
            set
            {
                EditorPrefs.SetString(ScenePathKey, value ?? string.Empty);
                Apply();
            }
        }

        [MenuItem(MenuPath, priority = 0)]
        static void Toggle() => Enabled = !Enabled;

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return !EditorApplication.isPlaying;
        }

        [MenuItem("Tools/AugustoLib/Set Current Scene As Boot Scene", priority = 1)]
        static void SetCurrentAsBoot()
        {
            var path = SceneManager.GetActiveScene().path;
            if (string.IsNullOrEmpty(path))
            {
                EditorUtility.DisplayDialog("Play From Boot Scene", "Save the scene first.", "OK");
                return;
            }

            BootScenePath = path;
            if (!EditorBuildSettings.scenes.Any(s => s.path == path))
            {
                var scenes = EditorBuildSettings.scenes.ToList();
                scenes.Insert(0, new EditorBuildSettingsScene(path, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            Debug.Log($"[AugustoLib] Boot scene set to {path}.");
        }

        static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            var path = Enabled ? BootScenePath : null;
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            switch (state)
            {
                case PlayModeStateChange.ExitingEditMode:
                    Apply();
                    var boot = Enabled ? BootScenePath : null;
                    var active = SceneManager.GetActiveScene().path;
                    if (!string.IsNullOrEmpty(boot) && !string.IsNullOrEmpty(active) && active != boot)
                        SessionState.SetString(Bootstrapper.EditorReturnSceneKey, active);
                    else
                        SessionState.EraseString(Bootstrapper.EditorReturnSceneKey);
                    break;

                case PlayModeStateChange.EnteredEditMode:
                    SessionState.EraseString(Bootstrapper.EditorReturnSceneKey);
                    break;
            }
        }
    }
}
