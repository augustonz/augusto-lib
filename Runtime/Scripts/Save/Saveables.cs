using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AugustoLib.Save
{
    /// <summary>
    /// A component whose state is captured into / restored from a save. Put it on a GameObject that also has a
    /// <see cref="SaveableEntity"/>, which provides the stable ID.
    /// </summary>
    public interface ISaveable
    {
        /// <summary>Returns a serializable snapshot of the state (plain data class, struct, dictionary...).</summary>
        object CaptureState();

        /// <summary>Applies a snapshot previously returned by <see cref="CaptureState"/>.</summary>
        void RestoreState(JToken state, JsonSerializer serializer);
    }

    /// <summary>
    /// Tracks active <see cref="SaveableEntity"/> objects and captures/restores them as one dictionary you can store
    /// inside your own save data, e.g. <c>data.world = SaveRegistry.CaptureAll();</c>.
    /// </summary>
    public static class SaveRegistry
    {
        static readonly Dictionary<string, SaveableEntity> _entities = new();
        static readonly JsonSerializer DefaultSerializer = JsonSerializer.Create(JsonSettingsFactory.Create());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => _entities.Clear();

        public static IReadOnlyCollection<SaveableEntity> Entities => _entities.Values;

        internal static void Register(SaveableEntity entity)
        {
            if (string.IsNullOrEmpty(entity.Id))
            {
                Debug.LogWarning($"[SaveRegistry] '{entity.name}' has no save ID and will not be saved.", entity);
                return;
            }

            if (_entities.TryGetValue(entity.Id, out var existing) && existing && existing != entity)
                Debug.LogWarning($"[SaveRegistry] Duplicate save ID '{entity.Id}' on '{entity.name}' and '{existing.name}'. Regenerate one of them.", entity);

            _entities[entity.Id] = entity;
        }

        internal static void Unregister(SaveableEntity entity)
        {
            if (!string.IsNullOrEmpty(entity.Id) && _entities.TryGetValue(entity.Id, out var existing) && existing == entity)
                _entities.Remove(entity.Id);
        }

        public static Dictionary<string, Dictionary<string, JToken>> CaptureAll(JsonSerializer serializer = null)
        {
            serializer ??= DefaultSerializer;
            var result = new Dictionary<string, Dictionary<string, JToken>>();
            foreach (var pair in _entities)
            {
                if (pair.Value)
                    result[pair.Key] = pair.Value.Capture(serializer);
            }
            return result;
        }

        /// <summary>Restores every registered entity found in <paramref name="state"/>. Missing entries are ignored.</summary>
        public static void RestoreAll(Dictionary<string, Dictionary<string, JToken>> state, JsonSerializer serializer = null)
        {
            if (state == null) return;
            serializer ??= DefaultSerializer;
            foreach (var pair in _entities)
            {
                if (pair.Value && state.TryGetValue(pair.Key, out var entityState))
                    pair.Value.Restore(entityState, serializer);
            }
        }
    }
}
