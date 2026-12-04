using UnityEngine;
using FMODUnity;
using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;

namespace AugustoLib
{
    public class FMODEvents : Singleton<FMODEvents>
    {

        [SerializeField]
        public List<FMODEventEntry> soundList = new List<FMODEventEntry>();

        [HideInInspector]
        public Dictionary<string, EventReference> eventsReferences = new Dictionary<string, EventReference>();

        void Awake()
        {
            Singleton<FMODEvents>.ShouldPersist = true;
            foreach (var entry in soundList)
            {
                eventsReferences[entry.Name] = entry.Reference;
            }
        }
    }

    [Serializable]
    public struct FMODEventEntry
    {
        public string Name;
        public EventReference Reference;
    }
}