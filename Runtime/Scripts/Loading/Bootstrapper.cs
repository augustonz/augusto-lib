using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AugustoLib.Localization;
using UnityEngine;

namespace AugustoLib.Loading
{
    /// <summary>
    /// A unit of boot work defined as an asset (e.g. "warm up shaders", "load player profile"). Create subclasses
    /// and add them to the <see cref="Bootstrapper"/> list.
    /// </summary>
    public abstract class BootStep : ScriptableObject
    {
        [Tooltip("Relative share of the boot progress bar.")]
        [Min(0f)] public float weight = 1f;

        public virtual string DisplayName => name;

        public abstract Task RunAsync(IProgress<float> progress, CancellationToken cancellationToken);
    }

    /// <summary>Boot work implemented by a component on the Bootstrapper's GameObject (when it needs scene references).</summary>
    public interface IBootTask
    {
        string Name { get; }
        float Weight { get; }
        Task RunAsync(IProgress<float> progress, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Entry point placed in the first scene of the build. Shows the loading screen, runs every
    /// <see cref="BootStep"/> asset and <see cref="IBootTask"/> component in order, waits for localization, then
    /// loads <see cref="firstScene"/>.
    /// <para>Use <b>AugustoLib ▸ Play From Boot Scene</b> to always start Play Mode here and come back to the scene you were editing.</para>
    /// </summary>
    [AddComponentMenu("AugustoLib/Loading/Bootstrapper")]
    public sealed class Bootstrapper : MonoBehaviour
    {
        /// <summary>SessionState key set by the editor tool with the scene to return to.</summary>
        public const string EditorReturnSceneKey = "AugustoLib.PlayFromBoot.ReturnScene";

        static readonly TaggedLog Logger = Log.For("Boot");

        [SerializeField] List<BootStep> steps = new();
        [SerializeField] SceneReference firstScene;
        [SerializeField] bool showLoadingScreen = true;
        [SerializeField, Min(0f)] float minimumDuration = 0.5f;
        [SerializeField] bool waitForLocalization = true;
        [SerializeField] string loadingMessage;

        public static bool HasBooted { get; private set; }
        public static event Action Booted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            HasBooted = false;
            Booted = null;
        }

        async void Start()
        {
            try
            {
                await RunAsync(destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                Logger.Error("Boot failed.", e);
                await LoadingScreen.ForceHide();
            }
        }

        async Task RunAsync(CancellationToken token)
        {
            var timer = UnscaledTimer.StartNew();
            var tasks = new List<(string name, float weight, Func<IProgress<float>, CancellationToken, Task> run)>();

            foreach (var step in steps.Where(s => s))
                tasks.Add((step.DisplayName, step.weight, step.RunAsync));
            foreach (var task in GetComponents<IBootTask>())
                tasks.Add((task.Name, task.Weight, task.RunAsync));

            var phases = tasks.Select(t => (t.name, Mathf.Max(0.0001f, t.weight))).ToList();
            phases.Add(("localization", waitForLocalization ? 0.2f : 0f));
            phases.Add(("scene", 1f));
            var progress = new SequentialProgress("boot", phases.ToArray());

            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            var requester = this;
            if (showLoadingScreen)
                await LoadingScreen.Show(requester, progress, string.IsNullOrEmpty(loadingMessage) ? null : Localizer.Translate(loadingMessage));

            try
            {
                foreach (var (name, _, run) in tasks)
                {
                    var stepProgress = new ManualProgress(name);
                    progress.BeginPhase(name, stepProgress);
                    Logger.Debug($"Running boot step '{name}'.");
                    await run(stepProgress, token);
                    stepProgress.Complete();
                }

                if (waitForLocalization && AugustoLibConfig.Instance.enableLocalization)
                {
                    progress.BeginPhase("localization");
                    while (!Localizer.IsInitialized && timer.Elapsed < 10f)
                        await Awaitable.NextFrameAsync(token);
                }

                var scene = ResolveFirstScene();
                if (!string.IsNullOrEmpty(scene))
                {
                    await SceneLoader.LoadAsync(scene, new SceneLoadOptions
                    {
                        ShowLoadingScreen = false,
                        BeforeActivation = async (_, ct) =>
                        {
                            while (timer.Elapsed < minimumDuration)
                                await Awaitable.NextFrameAsync(ct);
                        },
                    }, token);
                }

                progress.Complete();
                HasBooted = true;
                Logger.Info($"Boot finished in {timer.Elapsed:0.00}s.");
                Booted?.Invoke();
            }
            finally
            {
                if (showLoadingScreen)
                    await LoadingScreen.Hide(requester);
                if (this) Destroy(gameObject);
            }
        }

        string ResolveFirstScene()
        {
#if UNITY_EDITOR
            var returnScene = UnityEditor.SessionState.GetString(EditorReturnSceneKey, string.Empty);
            if (!string.IsNullOrEmpty(returnScene))
            {
                UnityEditor.SessionState.EraseString(EditorReturnSceneKey);
                return returnScene;
            }
#endif
            return firstScene.Path;
        }
    }
}
