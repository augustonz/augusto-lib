using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AugustoLib.Save
{
    public sealed class SaveSystemOptions
    {
        /// <summary>Version written into new saves. Older saves are upgraded through registered migrations.</summary>
        public int DataVersion = 1;

        public bool Compress;
        public bool Encrypt;
        public string EncryptionKey;

        /// <summary>Indent JSON (only matters when neither compression nor encryption is on). Handy while developing.</summary>
        public bool PrettyPrint;

        /// <summary>Custom transforms applied after compression/encryption (applied in order, reversed on load).</summary>
        public List<IByteTransform> ExtraTransforms = new();

        public JsonSerializerSettings JsonSettings;

        public static SaveSystemOptions FromConfig(AugustoLibConfig config) => new()
        {
            DataVersion = config.saveDataVersion,
            Compress = config.compressSaves,
            Encrypt = config.encryptSaves,
            EncryptionKey = config.encryptionKey,
#if UNITY_EDITOR
            PrettyPrint = true,
#endif
        };
    }

    /// <summary>
    /// Slot-based save system: <c>Save("slot1", data)</c> / <c>Load&lt;T&gt;("slot1")</c>.
    /// <list type="bullet">
    /// <item>Data is serialized with Newtonsoft JSON (Unity structs supported).</item>
    /// <item>Optional GZip compression and AES encryption.</item>
    /// <item>CRC-32 corruption detection with automatic fallback to the backup file.</item>
    /// <item>Versioned saves with a migration chain.</item>
    /// <item>Atomic writes (via <see cref="FileSaveStorage"/>), sync and async APIs.</item>
    /// </list>
    /// </summary>
    public sealed class SaveSystem
    {
        static readonly TaggedLog Logger = Log.For("SaveSystem");
        static SaveSystem _default;

        readonly ISaveStorage _storage;
        readonly SaveSystemOptions _options;
        readonly JsonSerializer _serializer;
        readonly Dictionary<int, ISaveMigration> _migrations = new();
        readonly List<IByteTransform> _transforms = new();
        readonly GZipTransform _gzip = new();
        readonly AesTransform _aes;
        readonly SemaphoreSlim _ioLock = new(1, 1);

        /// <summary>Raised after a successful save (main thread for sync calls, caller context for async).</summary>
        public event Action<string> Saved;
        public event Action<string> Loaded;
        public event Action<string> Deleted;
        public event Action<string, Exception> Failed;

        /// <summary>Save system configured from <see cref="AugustoLibConfig"/>. Replaceable (e.g. for tests).</summary>
        public static SaveSystem Default
        {
            get
            {
                if (_default != null)
                    return _default;

                var config = AugustoLibConfig.Instance;
                _default = new SaveSystem(
                    new FileSaveStorage(config.saveFolder, config.saveExtension, config.keepBackups),
                    SaveSystemOptions.FromConfig(config));
                return _default;
            }
            set => _default = value;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => _default = null;

        public SaveSystem(ISaveStorage storage, SaveSystemOptions options = null)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _options = options ?? new SaveSystemOptions();
            _serializer = JsonSerializer.Create(_options.JsonSettings ?? JsonSettingsFactory.Create());

            // The AES transform is created whenever a key exists so encrypted saves stay readable even if
            // encryption is later turned off.
            if (!string.IsNullOrEmpty(_options.EncryptionKey))
                _aes = new AesTransform(_options.EncryptionKey);
            else if (_options.Encrypt)
                throw new ArgumentException("Encryption is enabled but no encryption key was provided.");

            if (_options.Compress)
                _transforms.Add(_gzip);
            if (_options.Encrypt)
                _transforms.Add(_aes);
            _transforms.AddRange(_options.ExtraTransforms);
        }

        public ISaveStorage Storage => _storage;
        public int DataVersion => _options.DataVersion;

        public void AddMigration(ISaveMigration migration)
        {
            if (migration == null) throw new ArgumentNullException(nameof(migration));
            _migrations[migration.FromVersion] = migration;
        }

        public void AddMigration(int fromVersion, Func<JToken, JToken> migrate) => AddMigration(new SaveMigration(fromVersion, migrate));

        public bool Exists(string slot) => _storage.Exists(slot);

        // ---------------------------------------------------------------- Save

        public void Save<T>(string slot, T data)
        {
            try
            {
                var bytes = Encode(data);
                _ioLock.Wait();
                try { _storage.Write(slot, bytes); }
                finally { _ioLock.Release(); }

                Logger.Debug($"Saved '{slot}' ({bytes.Length} B).");
                Saved?.Invoke(slot);
            }
            catch (Exception e)
            {
                Logger.Error($"Failed to save '{slot}'.", e);
                Failed?.Invoke(slot, e);
                throw;
            }
        }

        /// <summary>
        /// Serializes on the calling thread (so the data is captured consistently) and writes on a background thread.
        /// </summary>
        public async Task SaveAsync<T>(string slot, T data, CancellationToken cancellationToken = default)
        {
            try
            {
                var bytes = Encode(data);
                await _ioLock.WaitAsync(cancellationToken);
                try
                {
                    await Task.Run(() => _storage.Write(slot, bytes), cancellationToken);
                }
                finally
                {
                    _ioLock.Release();
                }

                Logger.Debug($"Saved '{slot}' ({bytes.Length} B).");
                Saved?.Invoke(slot);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                Logger.Error($"Failed to save '{slot}'.", e);
                Failed?.Invoke(slot, e);
                throw;
            }
        }

        // ---------------------------------------------------------------- Load

        /// <summary>Loads a slot. Returns <paramref name="fallback"/> when it does not exist or cannot be read.</summary>
        public T Load<T>(string slot, T fallback = default) => TryLoad<T>(slot, out var data) ? data : fallback;

        public bool TryLoad<T>(string slot, out T data)
        {
            var result = LoadInternal<T>(slot);
            data = result.GetValueOrDefault();
            return result.IsSuccess;
        }

        /// <summary>Reads, validates and decodes on a background thread.</summary>
        public async Task<Result<T>> LoadAsync<T>(string slot, CancellationToken cancellationToken = default)
        {
            await _ioLock.WaitAsync(cancellationToken);
            Result<T> result;
            try
            {
                result = await Task.Run(() => LoadUnlocked<T>(slot), cancellationToken);
            }
            finally
            {
                _ioLock.Release();
            }

            Report(slot, result);
            return result;
        }

        Result<T> LoadInternal<T>(string slot)
        {
            _ioLock.Wait();
            Result<T> result;
            try { result = LoadUnlocked<T>(slot); }
            finally { _ioLock.Release(); }

            Report(slot, result);
            return result;
        }

        void Report<T>(string slot, Result<T> result)
        {
            if (result.IsSuccess)
            {
                Loaded?.Invoke(slot);
            }
            else if (result.Exception != null)
            {
                Logger.Error($"Failed to load '{slot}': {result.Error}", result.Exception);
                Failed?.Invoke(slot, result.Exception);
            }
        }

        Result<T> LoadUnlocked<T>(string slot)
        {
            if (!_storage.TryRead(slot, out var file))
                return Result<T>.Failure($"Save '{slot}' not found.");

            var primary = TryDecode<T>(file);
            if (primary.IsSuccess)
                return primary;

            Logger.Warning($"Save '{slot}' is unreadable ({primary.Error}). Trying backup.");
            if (_storage.TryReadBackup(slot, out var backup))
            {
                var fromBackup = TryDecode<T>(backup);
                if (fromBackup.IsSuccess)
                {
                    Logger.Warning($"Recovered '{slot}' from backup.");
                    return fromBackup;
                }
            }

            return primary;
        }

        // ---------------------------------------------------------------- Other

        public void Delete(string slot)
        {
            _storage.Delete(slot);
            Deleted?.Invoke(slot);
        }

        public IReadOnlyList<SaveSlotInfo> GetSlots() =>
            _storage.ListKeys()
                .Select(k => GetSlotInfo(k, out var info) ? info : (SaveSlotInfo?)null)
                .Where(i => i.HasValue)
                .Select(i => i.Value)
                .OrderByDescending(i => i.SavedAtUtc)
                .ToList();

        public bool GetSlotInfo(string slot, out SaveSlotInfo info)
        {
            info = default;
            if (!_storage.TryRead(slot, out var file) || !SaveFile.TryReadHeader(file, out var header))
                return false;

            info = new SaveSlotInfo(slot, header.SavedAtUtc, header.DataVersion, file.LongLength,
                (header.Flags & GZipTransform.FlagValue) != 0, (header.Flags & AesTransform.FlagValue) != 0,
                _storage.GetLocation(slot));
            return true;
        }

        /// <summary>Decodes a slot to indented JSON (debug tools).</summary>
        public bool TryReadRawJson(string slot, out string json)
        {
            json = null;
            if (!_storage.TryRead(slot, out var file))
                return false;

            var result = TryDecodeToken(file);
            if (!result.IsSuccess)
            {
                json = result.Error;
                return false;
            }

            json = result.Value.ToString(Formatting.Indented);
            return true;
        }

        // ---------------------------------------------------------------- Encoding

        byte[] Encode<T>(T data)
        {
            var token = data == null ? JValue.CreateNull() : JToken.FromObject(data, _serializer);
            var pretty = _options.PrettyPrint && _transforms.Count == 0;
            var payload = Encoding.UTF8.GetBytes(token.ToString(pretty ? Formatting.Indented : Formatting.None));

            byte flags = 0;
            foreach (var transform in _transforms)
            {
                payload = transform.Encode(payload);
                flags |= transform.Flag;
            }

            return SaveFile.Write(payload, flags, _options.DataVersion, DateTime.UtcNow);
        }

        Result<T> TryDecode<T>(byte[] file)
        {
            var token = TryDecodeToken(file);
            if (!token.IsSuccess)
                return Result<T>.Failure(token.Error);

            try
            {
                var value = token.Value.Type == JTokenType.Null ? default : token.Value.ToObject<T>(_serializer);
                return Result<T>.Success(value);
            }
            catch (Exception e)
            {
                return Result<T>.Failure(e);
            }
        }

        Result<JToken> TryDecodeToken(byte[] file)
        {
            if (!SaveFile.TryRead(file, out var header, out var payload))
                return Result<JToken>.Failure("corrupted or not a save file");

            try
            {
                // Reverse of the encode order: extras → AES → GZip. Driven by the header flags, so saves
                // written with different options still load.
                var extras = _options.ExtraTransforms;
                for (var i = extras.Count - 1; i >= 0; i--)
                {
                    if ((header.Flags & extras[i].Flag) != 0)
                        payload = extras[i].Decode(payload);
                }

                if ((header.Flags & AesTransform.FlagValue) != 0)
                {
                    if (_aes == null)
                        return Result<JToken>.Failure("save is encrypted but no encryption key is configured");
                    payload = _aes.Decode(payload);
                }

                if ((header.Flags & GZipTransform.FlagValue) != 0)
                    payload = _gzip.Decode(payload);

                var token = JToken.Parse(Encoding.UTF8.GetString(payload));
                return Result<JToken>.Success(Migrate(token, header.DataVersion));
            }
            catch (Exception e)
            {
                return Result<JToken>.Failure(e);
            }
        }

        JToken Migrate(JToken token, int fromVersion)
        {
            if (fromVersion > _options.DataVersion)
                throw new InvalidOperationException($"Save version {fromVersion} is newer than supported version {_options.DataVersion}.");

            for (var v = fromVersion; v < _options.DataVersion; v++)
            {
                if (_migrations.TryGetValue(v, out var migration))
                {
                    token = migration.Migrate(token) ?? token;
                    Logger.Info($"Migrated save data v{v} → v{v + 1}.");
                }
            }

            return token;
        }
    }
}
