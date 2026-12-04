using System.Collections;
using System.Linq;
using AugustoLib.Loading;
using AugustoLib.Options;
using AugustoLib.Settings;
using AugustoLib.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AugustoLib.Tests
{
    public sealed class OptionsMenuPlayTests
    {
        const string MenuPath = "Packages/com.augusto.augustolib/Prefabs/UI/Options/Options Menu.prefab";

        [SetUp]
        public void SetUp() => LogAssert.ignoreFailingMessages = true; // batchmode logs "no graphic device" errors

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (UIManager.IsValid)
            {
                var close = UIManager.Instance.CloseAllAsync();
                while (!close.IsCompleted) yield return null;
            }
        }

        static IEnumerator Wait(float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator BackWithUnsavedChangesAsksAndDiscards()
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<ConfigurationManager>(MenuPath);
            Assert.IsNotNull(prefab, "Options Menu prefab missing");

            var master = AudioVolumeSettings.GetOrRegister(EnumAudioType.MASTER);
            master.Value = 1f;
            GameSettings.Save();

            var ui = UIManager.Instance;
            var menu = ui.Push(prefab);
            yield return Wait(0.6f);
            Assert.IsTrue(menu.IsOpen);
            Assert.IsTrue(menu.IsFocused);
            menu.GetComponentInChildren<TabGroup>().Select(0); // the instance is reused and remembers its last tab
            yield return null;

            var masterRow = menu.GetComponentsInChildren<SettingSlider>(true).First(w => w.SettingKey == "audio.master");
            var slider = masterRow.GetComponentInChildren<Slider>();
            Assert.AreEqual(1f, slider.value, 1e-4f, "widget shows the stored value");

            slider.value = 0.3f; // as if dragged
            Assert.AreEqual(0.3f, master.Value, 1e-4f, "widget writes the setting live");
            Assert.IsTrue(menu.HasUnsavedChanges);

            menu.OnBack();
            yield return Wait(0.5f);
            var dialog = ui.TopPopup as ConfirmDialog;
            Assert.IsNotNull(dialog, "unsaved-changes dialog shown");
            Assert.IsTrue(menu.IsOpen, "menu stays open while asking");

            // Cancel = "Discard".
            dialog.GetComponentsInChildren<Button>().First(b => b.name == "Cancel").onClick.Invoke();
            yield return Wait(0.8f);

            Assert.AreEqual(1f, master.Value, 1e-4f, "discard reverts the value");
            Assert.IsFalse(menu && menu.IsOpen, "menu closed");
            Assert.AreEqual(0, ui.Screens.Count);
            Assert.IsNull(ui.TopPopup);
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator ApplySavesAndTabsSwitch()
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<ConfigurationManager>(MenuPath);
            var vsyncKey = SettingKeys.VSync;
            var store = GameSettings.Store;
            Assume.That(store.Get(vsyncKey), Is.Not.Null, "display settings registered");

            var ui = UIManager.Instance;
            var menu = ui.Push(prefab);
            yield return Wait(0.6f);

            var tabs = menu.GetComponentInChildren<TabGroup>();
            tabs.Select(1); // display
            yield return null;
            Assert.IsTrue(tabs.Tabs[1].page.activeSelf);
            Assert.IsFalse(tabs.Tabs[0].page.activeSelf);

            var toggleRow = menu.GetComponentsInChildren<SettingToggle>(true).First(w => w.SettingKey == vsyncKey);
            var toggle = toggleRow.GetComponentInChildren<Toggle>();
            var before = store.GetValue<bool>(vsyncKey);
            Assert.AreEqual(before, toggle.isOn);
            toggle.isOn = !before;
            Assert.AreEqual(!before, store.GetValue<bool>(vsyncKey));

            var applyTask = menu.ApplyAsync();
            yield return Wait(0.3f);
            Assert.IsTrue(applyTask.IsCompleted, "no display confirm for vsync-only change");
            Assert.IsFalse(menu.HasUnsavedChanges);
            Assert.IsFalse(store.IsDirty, "saved to disk");

            store.SetValue(vsyncKey, before);
            store.Save();
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator OpeningMenuDoesNotChangeAnySetting()
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<ConfigurationManager>(MenuPath);
            var store = GameSettings.Store;
            var sensitivity = store.Get<FloatSetting>(SettingKeys.MouseSensitivity);
            Assume.That(sensitivity, Is.Not.Null);
            sensitivity.Value = 1.5f; // outside the slider's default 0..1 range
            var before = store.CaptureSnapshot();

            var menu = UIManager.Instance.Push(prefab);
            yield return Wait(0.6f);
            var tabs = menu.GetComponentInChildren<TabGroup>();
            for (var i = 0; i < tabs.Count; i++)
            {
                tabs.Select(i);
                yield return null;
            }

            Assert.AreEqual(1.5f, sensitivity.Value, 1e-4f, "binding a slider must not clamp/write the value");
            Assert.IsFalse(store.DiffersFrom(before));
            Assert.IsFalse(menu.HasUnsavedChanges);
            sensitivity.ResetToDefault();
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator DisplayChangeRevertsWhenNotConfirmed()
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<ConfigurationManager>(MenuPath);
            var windowMode = GameSettings.Store.Get<OptionSetting>(SettingKeys.WindowMode);
            Assume.That(windowMode, Is.Not.Null);
            var original = windowMode.Value;

            var ui = UIManager.Instance;
            var menu = ui.Push(prefab);
            yield return Wait(0.6f);

            windowMode.Next();
            Assert.AreNotEqual(original, windowMode.Value);

            var apply = menu.ApplyAsync();
            yield return Wait(0.4f);
            Assert.IsFalse(apply.IsCompleted, "waits for the keep/revert answer");
            var dialog = ui.TopPopup as ConfirmDialog;
            Assert.IsNotNull(dialog);

            // "Revert" (cancel) — same path as the countdown running out.
            dialog.GetComponentsInChildren<Button>().First(b => b.name == "Cancel").onClick.Invoke();
            yield return Wait(0.5f);
            Assert.IsTrue(apply.IsCompleted);
            Assert.AreEqual(original, windowMode.Value, "display change reverted");
            Assert.IsFalse(menu.HasUnsavedChanges);
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator LoadingScreenShowsAndHides()
        {
            var owner = new object();
            var progress = new ManualProgress();
            var show = LoadingScreen.Show(owner, progress, "loading.default");
            yield return Wait(0.5f);
            Assert.IsTrue(show.IsCompleted);
            Assert.IsTrue(LoadingScreen.IsVisible);
            Assert.IsTrue(LoadingScreen.View.IsVisible);

            progress.Report(1f);
            var hide = LoadingScreen.Hide(owner);
            yield return Wait(2f);
            Assert.IsTrue(hide.IsCompleted);
            Assert.IsFalse(LoadingScreen.IsVisible);
        }

        [UnityTest]
        public IEnumerator ConfirmDialogTimeoutReturnsTimeoutResult()
        {
            var task = UIManager.Instance.Confirm("t", "m", timeoutSeconds: 0.5f, timeoutResult: false);
            yield return Wait(1.5f);
            Assert.IsTrue(task.IsCompleted);
            Assert.IsFalse(task.Result);
            Assert.IsNull(UIManager.Instance.TopPopup);
        }
    }
}
