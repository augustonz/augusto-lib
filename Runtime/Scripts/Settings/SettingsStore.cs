using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AugustoLib.Save;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AugustoLib.Settings
{
    /// <summary>Copy of setting values used to revert an options menu ("Cancel" / "Discard changes").</summary>
    public sealed class SettingsSnapshot
    {
        internal readonly Dictionary<string, JToken> Values;
        internal SettingsSnapshot(Dictionary<string, JToken> values) => Values = values;
    }

    /// <summary>
    /// Registry and persistence of settings. Settings are saved as human-readable JSON:
    /// <code>{ "version": 1, "values": { "audio.master": 0.8, "display.vsync": true } }</code>
    /// Values stored for settings that are not (yet) registered are preserved, so modules can register their
    /// settings at any time and still receive the stored value.
    /// </summary>
    public sealed class SettingsStore
    {
        static readonly TaggedLog Logger = Log.For("Settings");

        readonly Dictionary<string, ISetting> _settings = new();
        readonly List<ISetting> _order = new();
        JObject _stored = new();

        /// <summary>Path of the JSON file, or null for an in-memory store.</summary>
        public string FilePath { get; }

        /// <summary>Stored files with a different version are discarded on load.</summary>
        public int Version { get; }

        /// <summary>True when a value changed since the last load/save.</summary>
        public bool IsDirty { get; private set; }

        public event Action<ISetting> SettingChanged;
        public event Action<ISetting> SettingRegistered;
        public event Action Loaded;
        public event Action Saved;

        public SettingsStore(string filePath, int version = 1)
        {
            FilePath = filePath;
            Version = version;
        }

        public IReadOnlyList<ISetting> All => _order;

        public IEnumerable<ISetting> GetCategory(string category) =>
            _order.Where(s => string.Equals(s.Category, category, StringComparison.OrdinalIgnoreCase));

        public IEnumerable<string> Categories => _order.Select(s => s.Category).Distinct();

        // ---------------------------------------------------------------- Registration

        /// <summary>
        /// Registers a setting and applies the stored value (or the default). Registering a key twice returns the
        /// existing instance when the types match, so modules can safely re-register after scene reloads.
        /// </summary>
        public T Register<T>(T setting) where T : class, ISetting
        {
            if (setting == null) throw new ArgumentNullException(nameof(setting));

            if (_settings.TryGetValue(setting.Key, out var existing))
            {
                if (existing is T typed)
                    return typed;

                throw new InvalidOperationException(
                    $"Setting '{setting.Key}' is already registered as {existing.GetType().Name}, not {typeof(T).Name}.");
            }

            _settings.Add(setting.Key, setting);
            _order.Add(setting);

            if (!(_stored.TryGetValue(setting.Key, out var token) && setting.FromJson(token)))
                setting.Apply();

            setting.Changed += OnSettingChanged;
            SettingRegistered?.Invoke(setting);
            return setting;
        }

        public bool Unregister(string key)
        {
            if (!_settings.TryGetValue(key, out var setting))
                return false;

            _stored[key] = setting.ToJson();
            setting.Changed -= OnSettingChanged;
            _settings.Remove(key);
            _order.Remove(setting);
            return true;
        }

        public bool Contains(string key) => _settings.ContainsKey(key);

        public ISetting Get(string key) => _settings.TryGetValue(key, out var s) ? s : null;

        public T Get<T>(string key) where T : class, ISetting => Get(key) as T;

        public bool TryGet<T>(string key, out T setting) where T : class, ISetting
        {
            setting = Get(key) as T;
            return setting != null;
        }

        /// <summary>Reads a value. Falls back to the stored (unregistered) value, then to <paramref name="fallback"/>.</summary>
        public TValue GetValue<TValue>(string key, TValue fallback = default)
        {
            if (_settings.TryGetValue(key, out var setting) && setting.BoxedValue is TValue value)
                return value;

            if (_stored.TryGetValue(key, out var token))
            {
                try { return token.ToObject<TValue>(); }
                catch (Exception) { /* ignored */ }
            }

            return fallback;
        }

        /// <summary>Sets a registered setting's value, or stores the raw value for a later registration.</summary>
        public void SetValue<TValue>(string key, TValue value)
        {
            if (_settings.TryGetValue(key, out var setting))
            {
                setting.BoxedValue = value;
                return;
            }

            _stored[key] = value == null ? JValue.CreateNull() : JToken.FromObject(value);
            IsDirty = true;
        }

        void OnSettingChanged(ISetting setting)
        {
            IsDirty = true;
            SettingChanged?.Invoke(setting);
        }

        // ---------------------------------------------------------------- Persistence

        /// <summary>Loads the file and applies its values to registered settings. Missing or invalid files are ignored.</summary>
        public void Load()
        {
            _stored = new JObject();

            if (!string.IsNullOrEmpty(FilePath) && File.Exists(FilePath))
            {
                try
                {
                    var root = JObject.Parse(File.ReadAllText(FilePath));
                    var version = root.Value<int?>("version") ?? 0;
                    if (version == Version && root["values"] is JObject values)
                        _stored = values;
                    else
                        Logger.Info($"Settings file version {version} differs from {Version}; using defaults.");
                }
                catch (Exception e)
                {
                    Logger.Warning($"Could not read settings file, using defaults: {e.Message}");
                }
            }

            foreach (var setting in _order)
            {
                if (_stored.TryGetValue(setting.Key, out var token))
                    setting.FromJson(token);
            }

            IsDirty = false;
            Loaded?.Invoke();
        }

        public void Save()
        {
            foreach (var setting in _order)
                _stored[setting.Key] = setting.ToJson();

            if (!string.IsNullOrEmpty(FilePath))
            {
                var root = new JObject { ["version"] = Version, ["values"] = _stored };
                try
                {
                    AtomicFile.WriteAllText(FilePath, root.ToString(Formatting.Indented));
                }
                catch (Exception e)
                {
                    Logger.Error("Could not write settings file.", e);
                    return;
                }
            }

            IsDirty = false;
            Saved?.Invoke();
        }

        public void SaveIfDirty()
        {
            if (IsDirty) Save();
        }

        /// <summary>Deletes the file and resets every setting to its default.</summary>
        public void DeleteFile()
        {
            if (!string.IsNullOrEmpty(FilePath) && File.Exists(FilePath))
                File.Delete(FilePath);
            _stored = new JObject();
            ResetToDefaults();
            IsDirty = false;
        }

        // ---------------------------------------------------------------- Snapshots / defaults

        public SettingsSnapshot CaptureSnapshot(string category = null)
        {
            var values = new Dictionary<string, JToken>();
            foreach (var setting in _order)
            {
                if (category == null || string.Equals(setting.Category, category, StringComparison.OrdinalIgnoreCase))
                    values[setting.Key] = setting.ToJson();
            }
            return new SettingsSnapshot(values);
        }

        /// <summary>Restores the values in <paramref name="snapshot"/>, optionally only those of one category.</summary>
        public void RestoreSnapshot(SettingsSnapshot snapshot, string category = null) =>
            RestoreSnapshot(snapshot, s => InCategory(s, category));

        /// <summary>Restores the values in <paramref name="snapshot"/> of the given keys only.</summary>
        public void RestoreSnapshot(SettingsSnapshot snapshot, IEnumerable<string> keys)
        {
            var set = new HashSet<string>(keys);
            RestoreSnapshot(snapshot, s => set.Contains(s.Key));
        }

        public void RestoreSnapshot(SettingsSnapshot snapshot, Func<ISetting, bool> filter)
        {
            if (snapshot == null) return;
            foreach (var pair in snapshot.Values)
            {
                if (_settings.TryGetValue(pair.Key, out var setting) && filter(setting))
                    setting.FromJson(pair.Value);
            }
        }

        /// <summary>True when any value (optionally of one category) differs from <paramref name="snapshot"/>.</summary>
        public bool DiffersFrom(SettingsSnapshot snapshot, string category = null) =>
            DiffersFrom(snapshot, s => InCategory(s, category));

        /// <summary>True when any of the given keys differs from <paramref name="snapshot"/>.</summary>
        public bool DiffersFrom(SettingsSnapshot snapshot, IEnumerable<string> keys)
        {
            var set = new HashSet<string>(keys);
            return DiffersFrom(snapshot, s => set.Contains(s.Key));
        }

        public bool DiffersFrom(SettingsSnapshot snapshot, Func<ISetting, bool> filter)
        {
            if (snapshot == null) return false;
            foreach (var pair in snapshot.Values)
            {
                if (_settings.TryGetValue(pair.Key, out var setting) && filter(setting) &&
                    !JToken.DeepEquals(setting.ToJson(), pair.Value))
                    return true;
            }
            return false;
        }

        static bool InCategory(ISetting setting, string category) =>
            category == null || string.Equals(setting.Category, category, StringComparison.OrdinalIgnoreCase);

        public void ResetToDefaults(string category = null)
        {
            foreach (var setting in _order.ToList())
            {
                if (category == null || string.Equals(setting.Category, category, StringComparison.OrdinalIgnoreCase))
                    setting.ResetToDefault();
            }
        }

        /// <summary>Re-applies every setting to the engine.</summary>
        public void ApplyAll()
        {
            foreach (var setting in _order)
                setting.Apply();
        }
    }
}
