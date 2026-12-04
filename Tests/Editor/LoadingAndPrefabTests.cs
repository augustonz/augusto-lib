using System.Linq;
using AugustoLib.Loading;
using AugustoLib.Options;
using AugustoLib.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AugustoLib.Tests
{
    public sealed class LoadProgressTests
    {
        [Test]
        public void WeightedProgressAverages()
        {
            var a = new ManualProgress("a");
            var b = new ManualProgress("b");
            var group = new WeightedProgress().Add(a, 1f).Add(b, 3f);
            a.Report(1f);
            Assert.AreEqual(0.25f, group.Progress, 1e-5f);
            b.Report(0.5f);
            Assert.AreEqual(0.625f, group.Progress, 1e-5f);
        }

        [Test]
        public void SequentialProgressIsMonotonic()
        {
            var sequence = new SequentialProgress("boot", ("init", 1f), ("scene", 1f));
            var init = new ManualProgress();
            sequence.BeginPhase("init", init);
            init.Report(0.5f);
            Assert.AreEqual(0.25f, sequence.Progress, 1e-5f);

            var scene = new ManualProgress();
            sequence.BeginPhase("scene", scene);
            Assert.GreaterOrEqual(sequence.Progress, 0.5f - 1e-5f);
            scene.Report(1f);
            sequence.Complete();
            Assert.AreEqual(1f, sequence.Progress, 1e-5f);
        }

        [Test]
        public void TaskBarrierCompletesWhenAllTasksDone()
        {
            var barrier = new TaskBarrier();
            var completed = false;
            barrier.AddCompletion(() => completed = true);
            barrier.AddTask("a");
            barrier.AddTask("b");
            barrier.TaskDone("a");
            Assert.IsFalse(completed);
            barrier.TaskDone("b");
            Assert.IsTrue(completed);
        }
    }

    /// <summary>Checks the generated default prefabs are intact (no missing scripts, references wired).</summary>
    public sealed class DefaultPrefabTests
    {
        const string Root = "Packages/com.augusto.augustolib/";

        static GameObject Load(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + path);
            Assert.IsNotNull(prefab, $"{path} not found. Run Tools > AugustoLib > Generate Default Prefabs.");
            return prefab;
        }

        static void AssertNoMissingScripts(GameObject prefab)
        {
            foreach (var transform in prefab.GetComponentsInChildren<Transform>(true))
                Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject), $"Missing script on {transform.name} in {prefab.name}");
        }

        static void AssertReferencesAssigned(Component component, params string[] fields)
        {
            var so = new SerializedObject(component);
            foreach (var field in fields)
                Assert.IsNotNull(so.FindProperty(field).objectReferenceValue, $"{component.GetType().Name}.{field} is not assigned");
        }

        [TestCase("Runtime/Resources/AugustoLib/ConfirmDialog.prefab")]
        [TestCase("Runtime/Resources/AugustoLib/Toast.prefab")]
        [TestCase("Runtime/Resources/AugustoLib/LoadingScreen.prefab")]
        [TestCase("Prefabs/UI/Options/Options Menu.prefab")]
        [TestCase("Prefabs/UI/Options/Rebind Row.prefab")]
        [TestCase("Prefabs/Input/GamepadCursor.prefab")]
        public void PrefabHasNoMissingScripts(string path) => AssertNoMissingScripts(Load(path));

        [Test]
        public void ResourcesLoadDefaultViews()
        {
            Assert.IsNotNull(Resources.Load<ConfirmDialog>(UIManager.ConfirmDialogResource));
            Assert.IsNotNull(Resources.Load<ToastView>(UIManager.ToastResource));
            Assert.IsNotNull(Resources.Load<LoadingScreenView>(LoadingScreen.DefaultResourcePath));
        }

        [Test]
        public void OptionsMenuIsWired()
        {
            var menu = Load("Prefabs/UI/Options/Options Menu.prefab").GetComponent<ConfigurationManager>();
            Assert.IsNotNull(menu);
            AssertReferencesAssigned(menu, "applyButton", "backButton", "resetButton", "tabs", "firstSelected");

            var tabs = menu.GetComponentInChildren<TabGroup>(true);
            Assert.AreEqual(5, tabs.Count);
            Assert.IsTrue(tabs.Tabs.All(t => t.button && t.page && t.selectedIndicator));

            var keys = menu.GetComponentsInChildren<SettingWidget>(true).Select(w => w.SettingKey).ToList();
            CollectionAssert.IsSubsetOf(new[] { "audio.master", "display.resolution", "graphics.quality", "language.current", "controls.invertY" }, keys);
            Assert.IsNotNull(menu.GetComponentInChildren<RebindList>(true));
        }
    }
}
