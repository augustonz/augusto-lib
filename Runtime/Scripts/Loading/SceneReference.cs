using System;
using System.IO;
using UnityEngine;

namespace AugustoLib.Loading
{
    /// <summary>
    /// Inspector-friendly scene reference (drag a scene asset in the Inspector). Stores the scene path, which
    /// survives renames of the variable and works with SceneManager.LoadScene.
    /// </summary>
    [Serializable]
    public struct SceneReference : IEquatable<SceneReference>
    {
        [SerializeField] string scenePath;

        public SceneReference(string path) => scenePath = path;

        /// <summary>Path such as "Assets/Scenes/Menu.unity".</summary>
        public string Path => scenePath;

        /// <summary>Scene name without folder or extension.</summary>
        public string Name => string.IsNullOrEmpty(scenePath) ? string.Empty : System.IO.Path.GetFileNameWithoutExtension(scenePath);

        public bool IsValid => !string.IsNullOrEmpty(scenePath);

        public bool Equals(SceneReference other) => scenePath == other.scenePath;
        public override bool Equals(object obj) => obj is SceneReference other && Equals(other);
        public override int GetHashCode() => scenePath?.GetHashCode() ?? 0;
        public override string ToString() => Name;

        public static implicit operator string(SceneReference reference) => reference.scenePath;
    }
}
