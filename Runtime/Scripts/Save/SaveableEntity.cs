using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AugustoLib.Save
{
    /// <summary>
    /// Gives a GameObject a stable, unique ID so its <see cref="ISaveable"/> components can be saved and restored
    /// across sessions. IDs are generated in the editor; regenerate them from the context menu if you duplicate objects.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("AugustoLib/Save/Saveable Entity")]
    public sealed class SaveableEntity : MonoBehaviour
    {
        [SerializeField] string id;

        public string Id => id;

        void OnEnable() => SaveRegistry.Register(this);
        void OnDisable() => SaveRegistry.Unregister(this);

        /// <summary>Captures the state of every ISaveable component on this GameObject, keyed by type name.</summary>
        public Dictionary<string, JToken> Capture(JsonSerializer serializer)
        {
            var state = new Dictionary<string, JToken>();
            foreach (var saveable in GetComponents<ISaveable>())
            {
                var snapshot = saveable.CaptureState();
                state[saveable.GetType().FullName ?? saveable.GetType().Name] =
                    snapshot == null ? JValue.CreateNull() : JToken.FromObject(snapshot, serializer);
            }
            return state;
        }

        public void Restore(Dictionary<string, JToken> state, JsonSerializer serializer)
        {
            foreach (var saveable in GetComponents<ISaveable>())
            {
                var key = saveable.GetType().FullName ?? saveable.GetType().Name;
                if (state.TryGetValue(key, out var token))
                    saveable.RestoreState(token, serializer);
            }
        }

        /// <summary>Assigns a new unique ID (also available from the component context menu).</summary>
        [ContextMenu("Generate New ID")]
        public void GenerateId() => id = Guid.NewGuid().ToString("N");

        void Reset() => GenerateId();

#if UNITY_EDITOR
        void OnValidate()
        {
            // Prefab assets keep an empty ID so every instance gets its own.
            if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this))
            {
                id = string.Empty;
                return;
            }

            if (string.IsNullOrEmpty(id))
                GenerateId();
        }
#endif
    }
}
