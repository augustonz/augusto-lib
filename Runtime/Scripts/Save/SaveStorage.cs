using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace AugustoLib.Save
{
    /// <summary>Where save bytes live. Keys are slot names, not paths.</summary>
    public interface ISaveStorage
    {
        bool Exists(string key);
        bool TryRead(string key, out byte[] data);

        /// <summary>Reads the previous version of <paramref name="key"/> kept by the last write, if any.</summary>
        bool TryReadBackup(string key, out byte[] data);

        void Write(string key, byte[] data);
        void Delete(string key);
        IEnumerable<string> ListKeys();

        /// <summary>Size in bytes of the stored data, or -1.</summary>
        long GetSize(string key);

        /// <summary>Human-readable location (path) for debugging, or null.</summary>
        string GetLocation(string key);
    }

    /// <summary>
    /// File storage under a folder. Writes are atomic: data goes to a temporary file which then replaces the
    /// target, so a crash or power loss mid-write never leaves a half-written save. The previous file is kept
    /// as <c>.bak</c> when backups are enabled.
    /// </summary>
    public sealed class FileSaveStorage : ISaveStorage
    {
        const string TempSuffix = ".tmp";
        const string BackupSuffix = ".bak";

        readonly string _folder;
        readonly string _extension;
        readonly bool _keepBackup;

        public string Folder => _folder;

        /// <param name="folder">Absolute folder, or relative to <see cref="Application.persistentDataPath"/>.</param>
        public FileSaveStorage(string folder, string extension = ".sav", bool keepBackup = true)
        {
            _folder = Path.IsPathRooted(folder) ? folder : Path.Combine(Application.persistentDataPath, folder ?? string.Empty);
            _extension = string.IsNullOrEmpty(extension) ? string.Empty : extension.StartsWith(".") ? extension : "." + extension;
            _keepBackup = keepBackup;
        }

        public string GetPath(string key) => Path.Combine(_folder, Sanitize(key) + _extension);

        public bool Exists(string key) => File.Exists(GetPath(key));

        public bool TryRead(string key, out byte[] data) => TryReadFile(GetPath(key), out data);

        public bool TryReadBackup(string key, out byte[] data) => TryReadFile(GetPath(key) + BackupSuffix, out data);

        public void Write(string key, byte[] data)
        {
            Directory.CreateDirectory(_folder);
            var path = GetPath(key);
            AtomicFile.WriteAllBytes(path, data, _keepBackup ? path + BackupSuffix : null);
        }

        public void Delete(string key)
        {
            var path = GetPath(key);
            TryDelete(path);
            TryDelete(path + BackupSuffix);
            TryDelete(path + TempSuffix);
        }

        public IEnumerable<string> ListKeys()
        {
            if (!Directory.Exists(_folder))
                return Enumerable.Empty<string>();

            var pattern = "*" + (string.IsNullOrEmpty(_extension) ? string.Empty : _extension);
            return Directory.GetFiles(_folder, pattern)
                .Where(p => string.IsNullOrEmpty(_extension) || p.EndsWith(_extension, StringComparison.OrdinalIgnoreCase))
                .Select(Path.GetFileNameWithoutExtension)
                .OrderBy(k => k)
                .ToList();
        }

        public long GetSize(string key)
        {
            var info = new FileInfo(GetPath(key));
            return info.Exists ? info.Length : -1;
        }

        public string GetLocation(string key) => GetPath(key);

        static bool TryReadFile(string path, out byte[] data)
        {
            data = null;
            if (!File.Exists(path))
                return false;

            try
            {
                data = File.ReadAllBytes(path);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (IOException)
            {
            }
        }

        static string Sanitize(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("Save key cannot be empty.", nameof(key));

            foreach (var c in Path.GetInvalidFileNameChars())
                key = key.Replace(c, '_');
            return key;
        }
    }

    /// <summary>In-memory storage, for tests or temporary sessions.</summary>
    public sealed class MemorySaveStorage : ISaveStorage
    {
        readonly Dictionary<string, byte[]> _data = new();
        readonly Dictionary<string, byte[]> _backups = new();

        public bool Exists(string key) => _data.ContainsKey(key);
        public bool TryRead(string key, out byte[] data) => _data.TryGetValue(key, out data);
        public bool TryReadBackup(string key, out byte[] data) => _backups.TryGetValue(key, out data);

        public void Write(string key, byte[] data)
        {
            if (_data.TryGetValue(key, out var previous))
                _backups[key] = previous;
            _data[key] = (byte[])data.Clone();
        }

        public void Delete(string key)
        {
            _data.Remove(key);
            _backups.Remove(key);
        }

        public IEnumerable<string> ListKeys() => _data.Keys.OrderBy(k => k).ToList();
        public long GetSize(string key) => _data.TryGetValue(key, out var d) ? d.Length : -1;
        public string GetLocation(string key) => null;

        /// <summary>Test helper: overwrite raw bytes without keeping a backup (simulates corruption).</summary>
        public void Corrupt(string key, byte[] data) => _data[key] = data;
    }

    /// <summary>Crash-safe file writes.</summary>
    public static class AtomicFile
    {
        /// <summary>
        /// Writes to <c>path.tmp</c>, flushes it to disk, then swaps it into place. When
        /// <paramref name="backupPath"/> is given, the previous file is moved there.
        /// </summary>
        public static void WriteAllBytes(string path, byte[] data, string backupPath = null)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var temp = path + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(data, 0, data.Length);
                stream.Flush(true);
            }

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(temp, path, backupPath, ignoreMetadataErrors: true);
                    return;
                }
                catch (PlatformNotSupportedException)
                {
                }
                catch (IOException)
                {
                    // Some file systems do not support Replace; fall back to copy + move below.
                }

                if (backupPath != null)
                    File.Copy(path, backupPath, overwrite: true);
                File.Delete(path);
            }

            File.Move(temp, path);
        }

        public static void WriteAllText(string path, string text, string backupPath = null) =>
            WriteAllBytes(path, new System.Text.UTF8Encoding(false).GetBytes(text), backupPath);
    }
}
