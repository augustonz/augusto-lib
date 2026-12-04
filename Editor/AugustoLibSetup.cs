using System.IO;
using UnityEditor;
using UnityEngine;

namespace AugustoLib.EditorTools
{
    /// <summary>Project setup menu items.</summary>
    public static class AugustoLibSetup
    {
        const string ConfigFolder = "Assets/Resources";
        const string ConfigPath = ConfigFolder + "/" + AugustoLibConfig.ResourcesPath + ".asset";

        [MenuItem("Tools/AugustoLib/Config Asset", priority = 20)]
        public static AugustoLibConfig SelectOrCreateConfig()
        {
            var config = FindConfig();
            if (!config)
            {
                Directory.CreateDirectory(ConfigFolder);
                config = ScriptableObject.CreateInstance<AugustoLibConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[AugustoLib] Created {ConfigPath}.");
            }

            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
            return config;
        }

        /// <summary>Finds the config wherever it is (it must be in a Resources folder to be used at runtime).</summary>
        public static AugustoLibConfig FindConfig()
        {
            var config = Resources.Load<AugustoLibConfig>(AugustoLibConfig.ResourcesPath);
            if (config) return config;

            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(AugustoLibConfig)))
            {
                config = AssetDatabase.LoadAssetAtPath<AugustoLibConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (config) return config;
            }
            return null;
        }

        /// <summary>The config asset if it exists, otherwise runtime defaults (never null).</summary>
        public static AugustoLibConfig ConfigOrDefaults() => FindConfig() ? FindConfig() : AugustoLibConfig.Instance;

        [MenuItem("Tools/AugustoLib/Open Persistent Data Folder", priority = 40)]
        static void OpenPersistentData() => EditorUtility.RevealInFinder(Application.persistentDataPath + "/");

        [MenuItem("Tools/AugustoLib/Open Log Folder", priority = 41)]
        static void OpenLogs()
        {
            var path = Path.Combine(Application.persistentDataPath, "Logs");
            Directory.CreateDirectory(path);
            EditorUtility.RevealInFinder(path + "/");
        }
    }

    [CustomEditor(typeof(AugustoLibConfig))]
    sealed class AugustoLibConfigEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var config = (AugustoLibConfig)target;
            var path = AssetDatabase.GetAssetPath(config);
            if (!path.Contains("/Resources/") || Path.GetFileNameWithoutExtension(path) != AugustoLibConfig.ResourcesPath)
                EditorGUILayout.HelpBox($"The runtime loads this asset from Resources/{AugustoLibConfig.ResourcesPath}. Move/rename it there or it will be ignored.", MessageType.Warning);

            if (config.encryptSaves && config.encryptionKey == "change-me")
                EditorGUILayout.HelpBox("Save encryption uses the default key. Change it before shipping (existing encrypted saves become unreadable when the key changes).", MessageType.Warning);

            DrawDefaultInspector();

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Save Data Window")) SaveDataWindow.Open();
                if (GUILayout.Button("Localization Window")) LocalizationWindow.Open();
            }
        }
    }
}
