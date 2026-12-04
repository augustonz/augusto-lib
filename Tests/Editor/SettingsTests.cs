using System;
using System.IO;
using AugustoLib.Settings;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AugustoLib.Tests
{
    public sealed class SettingsTests
    {
        string _path;

        [SetUp]
        public void SetUp() => _path = Path.Combine(Path.GetTempPath(), $"augustolib-settings-{Guid.NewGuid():N}.json");

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_path)) File.Delete(_path);
        }

        [Test]
        public void SaveAndLoadRoundTrip()
        {
            var store = new SettingsStore(_path);
            var volume = store.Register(new FloatSetting("audio.master", 1f));
            var vsync = store.Register(new BoolSetting("display.vsync", true));
            volume.Value = 0.25f;
            vsync.Value = false;
            Assert.IsTrue(store.IsDirty);
            store.Save();
            Assert.IsFalse(store.IsDirty);

            var reloaded = new SettingsStore(_path);
            reloaded.Load();
            Assert.AreEqual(0.25f, reloaded.Register(new FloatSetting("audio.master", 1f)).Value, 1e-5f);
            Assert.IsFalse(reloaded.Register(new BoolSetting("display.vsync", true)).Value);
        }

        [Test]
        public void UnknownKeysArePreserved()
        {
            File.WriteAllText(_path, "{\"version\":1,\"values\":{\"mod.custom\":5,\"audio.master\":0.5}}");
            var store = new SettingsStore(_path);
            store.Load();
            store.Register(new FloatSetting("audio.master", 1f)).Value = 0.75f;
            store.Save();

            var json = JObject.Parse(File.ReadAllText(_path));
            Assert.AreEqual(5, (int)json["values"]["mod.custom"]);
            Assert.AreEqual(0.75f, (float)json["values"]["audio.master"], 1e-5f);
        }

        [Test]
        public void LateRegistrationReceivesStoredValue()
        {
            File.WriteAllText(_path, "{\"version\":1,\"values\":{\"controls.invertY\":true}}");
            var store = new SettingsStore(_path);
            store.Load();
            Assert.IsTrue(store.Register(new BoolSetting("controls.invertY", false)).Value);
        }

        [Test]
        public void FloatSettingClampsAndSteps()
        {
            var setting = new FloatSetting("x", 0.5f, 0f, 1f, 0.1f);
            setting.Value = 3f;
            Assert.AreEqual(1f, setting.Value, 1e-5f);
            setting.Value = 0.43f;
            Assert.AreEqual(0.4f, setting.Value, 1e-5f);
        }

        [Test]
        public void OptionSettingFallsBackToDefault()
        {
            var options = new[] { new SettingOption("low", "Low"), new SettingOption("high", "High") };
            var setting = new OptionSetting("graphics.quality", "high", options);
            setting.Value = "ultra";
            Assert.AreEqual("high", setting.Value);
            setting.Next();
            Assert.AreEqual("low", setting.Value);
        }

        [Test]
        public void SnapshotRestoreAndCategories()
        {
            var store = new SettingsStore(_path);
            var volume = store.Register(new FloatSetting("audio.master", 1f));
            var vsync = store.Register(new BoolSetting("display.vsync", true));
            var snapshot = store.CaptureSnapshot();

            volume.Value = 0.1f;
            vsync.Value = false;
            Assert.IsTrue(store.DiffersFrom(snapshot));
            Assert.IsTrue(store.DiffersFrom(snapshot, "display"));

            store.RestoreSnapshot(snapshot, "display");
            Assert.IsTrue(vsync.Value);
            Assert.AreEqual(0.1f, volume.Value, 1e-5f);
            Assert.IsFalse(store.DiffersFrom(snapshot, "display"));
            Assert.IsTrue(store.DiffersFrom(snapshot, "audio"));

            store.RestoreSnapshot(snapshot);
            Assert.IsFalse(store.DiffersFrom(snapshot));
        }

        [Test]
        public void ResetCategoryOnlyTouchesThatCategory()
        {
            var store = new SettingsStore(_path);
            var volume = store.Register(new FloatSetting("audio.master", 1f));
            var vsync = store.Register(new BoolSetting("display.vsync", true));
            volume.Value = 0.2f;
            vsync.Value = false;

            store.ResetToDefaults("audio");
            Assert.AreEqual(1f, volume.Value, 1e-5f);
            Assert.IsFalse(vsync.Value);
        }

        [Test]
        public void ApplyCallbackRunsOnChange()
        {
            var store = new SettingsStore(_path);
            var applied = -1f;
            var setting = store.Register(new FloatSetting("audio.music", 0.8f).WithApply(v => applied = v));
            Assert.AreEqual(0.8f, applied, 1e-5f);
            setting.Value = 0.3f;
            Assert.AreEqual(0.3f, applied, 1e-5f);
        }
    }
}
