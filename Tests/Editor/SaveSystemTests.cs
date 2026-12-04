using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AugustoLib.Save;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AugustoLib.Tests
{
    public sealed class SaveSystemTests
    {
        sealed class Profile
        {
            public string Name;
            public int Level;
            public Vector3 Position;
            public List<string> Items = new();
        }

        static Profile Sample() => new() { Name = "Ana", Level = 7, Position = new Vector3(1, 2, 3), Items = { "sword", "shield" } };

        static SaveSystem Create(ISaveStorage storage, bool compress = false, bool encrypt = false, int version = 1, string key = "test-key") =>
            new(storage, new SaveSystemOptions { Compress = compress, Encrypt = encrypt, EncryptionKey = key, DataVersion = version });

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void RoundTrip(bool compress, bool encrypt)
        {
            var system = Create(new MemorySaveStorage(), compress, encrypt);
            system.Save("slot", Sample());

            Assert.IsTrue(system.TryLoad<Profile>("slot", out var loaded));
            Assert.AreEqual("Ana", loaded.Name);
            Assert.AreEqual(7, loaded.Level);
            Assert.AreEqual(new Vector3(1, 2, 3), loaded.Position);
            CollectionAssert.AreEqual(new[] { "sword", "shield" }, loaded.Items);

            Assert.IsTrue(system.GetSlotInfo("slot", out var info));
            Assert.AreEqual(compress, info.Compressed);
            Assert.AreEqual(encrypt, info.Encrypted);
        }

        [Test]
        public void EncryptedFileIsNotPlainText()
        {
            var storage = new MemorySaveStorage();
            Create(storage, encrypt: true).Save("slot", Sample());
            storage.TryRead("slot", out var bytes);
            StringAssert.DoesNotContain("sword", System.Text.Encoding.UTF8.GetString(bytes));
        }

        [Test]
        public void ReadsFilesWrittenWithDifferentOptions()
        {
            // Header flags drive decoding, so turning compression/encryption on or off keeps old saves readable.
            var storage = new MemorySaveStorage();
            Create(storage, compress: true, encrypt: true).Save("slot", Sample());

            Assert.IsTrue(Create(storage).TryLoad<Profile>("slot", out var loaded));
            Assert.AreEqual("Ana", loaded.Name);
        }

        [Test]
        public void WrongKeyFails()
        {
            var storage = new MemorySaveStorage();
            Create(storage, encrypt: true, key: "right").Save("slot", Sample());
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Assert.IsFalse(Create(storage, key: "wrong").TryLoad<Profile>("slot", out _));
        }

        [Test]
        public void CorruptedSaveFallsBackToBackup()
        {
            var storage = new MemorySaveStorage();
            var system = Create(storage);
            system.Save("slot", new Profile { Name = "first" });
            system.Save("slot", new Profile { Name = "second" });

            storage.TryRead("slot", out var bytes);
            bytes[bytes.Length - 3] ^= 0xFF; // flip payload bits: CRC mismatch
            storage.Corrupt("slot", bytes);

            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Assert.IsTrue(system.TryLoad<Profile>("slot", out var loaded));
            Assert.AreEqual("first", loaded.Name);
        }

        [Test]
        public void MissingSlotReturnsFallback()
        {
            var system = Create(new MemorySaveStorage());
            Assert.IsFalse(system.Exists("nope"));
            Assert.AreEqual(42, system.Load("nope", 42));
        }

        [Test]
        public void MigrationsRunInOrder()
        {
            var storage = new MemorySaveStorage();
            Create(storage, version: 1).Save("slot", new JObject { ["playerName"] = "Ana" });

            var system = Create(storage, version: 3);
            system.AddMigration(SaveMigration.RenameField(1, "playerName", "Name"));
            system.AddMigration(SaveMigration.AddField(2, "Level", 1));

            Assert.IsTrue(system.TryLoad<Profile>("slot", out var loaded));
            Assert.AreEqual("Ana", loaded.Name);
            Assert.AreEqual(1, loaded.Level);
        }

        [Test]
        public async Task AsyncRoundTrip()
        {
            var system = Create(new MemorySaveStorage(), compress: true);
            await system.SaveAsync("slot", Sample());
            var result = await system.LoadAsync<Profile>("slot");
            Assert.IsTrue(result.IsSuccess, result.Error);
            Assert.AreEqual(7, result.Value.Level);
        }

        [Test]
        public void FileStorageWritesAtomicallyAndKeepsBackup()
        {
            var folder = Path.Combine(Path.GetTempPath(), "augustolib-tests-" + Guid.NewGuid().ToString("N"));
            try
            {
                var storage = new FileSaveStorage(folder, ".sav", keepBackup: true);
                var system = Create(storage);
                system.Save("profile 1", new Profile { Name = "a" });
                system.Save("profile 1", new Profile { Name = "b" });

                Assert.IsTrue(File.Exists(storage.GetPath("profile 1")));
                Assert.IsTrue(storage.TryReadBackup("profile 1", out _));
                Assert.IsFalse(File.Exists(storage.GetPath("profile 1") + ".tmp"));
                CollectionAssert.Contains(storage.ListKeys(), "profile 1");

                Assert.AreEqual("b", system.Load<Profile>("profile 1").Name);
                system.Delete("profile 1");
                Assert.IsFalse(system.Exists("profile 1"));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Test]
        public void SlotsListAndRawJson()
        {
            var system = Create(new MemorySaveStorage(), compress: true);
            system.Save("b", Sample());
            system.Save("a", Sample());

            var slots = system.GetSlots();
            Assert.AreEqual(2, slots.Count);
            Assert.IsTrue(system.TryReadRawJson("a", out var json));
            StringAssert.Contains("\"Ana\"", json);
        }
    }
}
