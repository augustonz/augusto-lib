using System;
using System.Collections.Generic;
using FMODUnity;
using UnityEngine;

namespace AugustoLib
{
    /// <summary>Name → FMOD event table, so gameplay code can play sounds by name.</summary>
    public class FMODEvents : Singleton<FMODEvents>
    {
        [SerializeField]
        public List<FMODEventEntry> soundList = new List<FMODEventEntry>();

        [HideInInspector]
        public Dictionary<string, EventReference> eventsReferences = new Dictionary<string, EventReference>();

        protected override void Awake()
        {
            base.Awake();
            if (IsDuplicate) return;
            Rebuild();
        }

        /// <summary>Rebuilds the lookup table from <see cref="soundList"/>.</summary>
        public void Rebuild()
        {
            eventsReferences.Clear();
            foreach (var entry in soundList)
            {
                if (string.IsNullOrEmpty(entry.Name))
                    continue;

                if (eventsReferences.ContainsKey(entry.Name))
                    Debug.LogWarning($"[FMODEvents] Duplicate event name '{entry.Name}'.", this);

                eventsReferences[entry.Name] = entry.Reference;
            }
        }

        public bool TryGet(string eventName, out EventReference reference)
        {
            if (eventName != null && eventsReferences.TryGetValue(eventName, out reference))
                return true;

            Debug.LogWarning($"[FMODEvents] Unknown event '{eventName}'.", this);
            reference = default;
            return false;
        }

        public bool Contains(string eventName) => eventName != null && eventsReferences.ContainsKey(eventName);
    }

    [Serializable]
    public struct FMODEventEntry
    {
        public string Name;
        public EventReference Reference;
    }
}
