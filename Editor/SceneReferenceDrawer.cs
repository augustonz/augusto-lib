using System.Linq;
using AugustoLib.Loading;
using UnityEditor;
using UnityEngine;

namespace AugustoLib.EditorTools
{
    /// <summary>Shows <see cref="SceneReference"/> as a scene asset field and offers to add it to the build list.</summary>
    [CustomPropertyDrawer(typeof(SceneReference))]
    public sealed class SceneReferenceDrawer : PropertyDrawer
    {
        const float ButtonWidth = 110f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var path = property.FindPropertyRelative("scenePath").stringValue;
            var line = EditorGUIUtility.singleLineHeight;
            return NeedsWarning(path) ? line * 2 + EditorGUIUtility.standardVerticalSpacing : line;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var pathProperty = property.FindPropertyRelative("scenePath");
            var path = pathProperty.stringValue;
            var line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);

            EditorGUI.BeginProperty(position, label, property);
            var current = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);

            EditorGUI.BeginChangeCheck();
            var picked = (SceneAsset)EditorGUI.ObjectField(line, label, current, typeof(SceneAsset), false);
            if (EditorGUI.EndChangeCheck())
                pathProperty.stringValue = picked ? AssetDatabase.GetAssetPath(picked) : string.Empty;

            if (!string.IsNullOrEmpty(path) && !current)
            {
                // Scene was moved or deleted: keep the path visible so the reference can be fixed.
                EditorGUI.LabelField(new Rect(line.xMax - 160, line.y, 140, line.height), $"missing: {System.IO.Path.GetFileName(path)}", EditorStyles.miniLabel);
            }

            if (NeedsWarning(pathProperty.stringValue))
            {
                var warning = new Rect(position.x, line.yMax + EditorGUIUtility.standardVerticalSpacing, position.width, line.height);
                var text = new Rect(warning.x, warning.y, warning.width - ButtonWidth - 4, warning.height);
                EditorGUI.HelpBox(EditorGUI.IndentedRect(text), "Not in the build scene list.", MessageType.Warning);
                if (GUI.Button(new Rect(warning.xMax - ButtonWidth, warning.y, ButtonWidth, warning.height), "Add to build"))
                    AddToBuild(pathProperty.stringValue);
            }

            EditorGUI.EndProperty();
        }

        static bool NeedsWarning(string path) =>
            !string.IsNullOrEmpty(path) &&
            AssetDatabase.LoadAssetAtPath<SceneAsset>(path) &&
            !EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path);

        internal static void AddToBuild(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            var existing = scenes.FindIndex(s => s.path == path);
            if (existing >= 0) scenes[existing].enabled = true;
            else scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
