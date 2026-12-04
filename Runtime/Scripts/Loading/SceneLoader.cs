using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AugustoLib.Loading
{
    public sealed class SceneLoadOptions
    {
        public LoadSceneMode Mode = LoadSceneMode.Single;
        public bool ShowLoadingScreen = true;

        /// <summary>Optional message shown on the loading screen.</summary>
        public string Message;

        /// <summary>Keeps the loading screen up at least this long (seconds, unscaled).</summary>
        public float MinimumDuration;

        /// <summary>Calls Resources.UnloadUnusedAssets after a single-mode load.</summary>
        public bool UnloadUnusedAssets = true;

        /// <summary>
        /// Work that runs while the scene loads in the background, before it is activated (e.g. reading a save).
        /// Report progress through the given <see cref="IProgress{T}"/>.
        /// </summary>
        public Func<IProgress<float>, CancellationToken, Task> BeforeActivation;

        /// <summary>Work that runs after the scene is active but before the loading screen hides (spawn, warm-up...).</summary>
        public Func<IProgress<float>, CancellationToken, Task> AfterActivation;

        /// <summary>Relative weights of the loading phases on the progress bar.</summary>
        public float SceneWeight = 0.7f, BeforeActivationWeight = 0.15f, AfterActivationWeight = 0.15f;
    }

    /// <summary>
    /// Async scene loading with the loading screen, extra loading work and progress reporting.
    /// Loads are serialized: a load requested while another is running waits for it.
    /// </summary>
    public static class SceneLoader
    {
        static readonly SemaphoreSlim _lock = new(1, 1);
        static readonly TaggedLog Logger = Log.For("SceneLoader");

        public static bool IsLoading { get; private set; }

        /// <summary>Raised with the scene name before loading starts and after it completes.</summary>
        public static event Action<string> LoadStarted;
        public static event Action<string> LoadCompleted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            IsLoading = false;
            LoadStarted = null;
            LoadCompleted = null;
        }

        public static Task LoadAsync(SceneReference scene, SceneLoadOptions options = null, CancellationToken cancellationToken = default) =>
            LoadAsync(scene.Path, options, cancellationToken);

        /// <param name="scene">Scene name or path (must be in the build settings).</param>
        public static async Task LoadAsync(string scene, SceneLoadOptions options = null, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(scene))
                throw new ArgumentException("Scene name cannot be empty.", nameof(scene));

            options ??= new SceneLoadOptions();
            await _lock.WaitAsync(cancellationToken);
            IsLoading = true;

            var requester = new object();
            var start = UnscaledTimer.StartNew();
            var progress = new SequentialProgress("scene",
                ("scene", options.SceneWeight),
                ("before", options.BeforeActivation != null ? options.BeforeActivationWeight : 0f),
                ("after", options.AfterActivation != null ? options.AfterActivationWeight : 0f));

            try
            {
                LoadStarted?.Invoke(scene);

                if (options.ShowLoadingScreen)
                    await LoadingScreen.Show(requester, progress, options.Message);

                var operation = StartLoad(scene, options.Mode);
                if (operation == null)
                    throw new InvalidOperationException($"Scene '{scene}' could not be loaded. Is it in the Build Profile scene list?");

                operation.allowSceneActivation = false;
                var sceneProgress = new AsyncOperationProgress(operation, "scene");
                progress.BeginPhase("scene", sceneProgress);

                Task before = null;
                ManualProgress beforeProgress = null;
                if (options.BeforeActivation != null)
                {
                    beforeProgress = new ManualProgress("before");
                    before = options.BeforeActivation(beforeProgress, cancellationToken);
                }

                while (operation.progress < 0.9f)
                    await Awaitable.NextFrameAsync(cancellationToken);

                if (before != null)
                {
                    progress.BeginPhase("before", new TaskProgress(before, "before", beforeProgress));
                    await before;
                }

                var remaining = options.MinimumDuration - start.Elapsed;
                while (remaining > 0f)
                {
                    await Awaitable.NextFrameAsync(cancellationToken);
                    remaining = options.MinimumDuration - start.Elapsed;
                }

                operation.allowSceneActivation = true;
                while (!operation.isDone)
                    await Awaitable.NextFrameAsync(cancellationToken);

                if (options.Mode == LoadSceneMode.Additive)
                {
                    var loaded = SceneManager.GetSceneByPath(scene);
                    if (!loaded.IsValid()) loaded = SceneManager.GetSceneByName(scene);
                    if (loaded.IsValid()) SceneManager.SetActiveScene(loaded);
                }

                if (options.AfterActivation != null)
                {
                    var afterProgress = new ManualProgress("after");
                    progress.BeginPhase("after", afterProgress);
                    await options.AfterActivation(afterProgress, cancellationToken);
                }

                if (options.UnloadUnusedAssets && options.Mode == LoadSceneMode.Single)
                {
                    var unload = Resources.UnloadUnusedAssets();
                    while (!unload.isDone)
                        await Awaitable.NextFrameAsync(cancellationToken);
                }

                progress.Complete();
                LoadCompleted?.Invoke(scene);
                Logger.Debug($"Loaded '{scene}' in {start.Elapsed:0.00}s.");
            }
            finally
            {
                if (options.ShowLoadingScreen)
                    await LoadingScreen.Hide(requester);

                IsLoading = false;
                _lock.Release();
            }
        }

        /// <summary>Loads a scene additively without the loading screen (e.g. UI or lighting scenes).</summary>
        public static async Task LoadAdditiveAsync(string scene, bool setActive = false, IProgress<float> progress = null, CancellationToken cancellationToken = default)
        {
            var operation = StartLoad(scene, LoadSceneMode.Additive);
            if (operation == null)
                throw new InvalidOperationException($"Scene '{scene}' could not be loaded.");

            while (!operation.isDone)
            {
                progress?.Report(operation.progress);
                await Awaitable.NextFrameAsync(cancellationToken);
            }

            progress?.Report(1f);
            if (setActive)
            {
                var loaded = SceneManager.GetSceneByName(System.IO.Path.GetFileNameWithoutExtension(scene));
                if (loaded.IsValid()) SceneManager.SetActiveScene(loaded);
            }
        }

        public static async Task UnloadAsync(string scene, CancellationToken cancellationToken = default)
        {
            var operation = SceneManager.UnloadSceneAsync(scene);
            if (operation == null) return;
            while (!operation.isDone)
                await Awaitable.NextFrameAsync(cancellationToken);
        }

        /// <summary>Reloads the active scene.</summary>
        public static Task ReloadAsync(SceneLoadOptions options = null) =>
            LoadAsync(SceneManager.GetActiveScene().path, options);

        static AsyncOperation StartLoad(string scene, LoadSceneMode mode)
        {
#if UNITY_EDITOR
            // In the editor, allow scene paths that are not in the build list (e.g. "Play From Boot" returning to
            // the scene being edited).
            if (scene.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) && SceneUtility.GetBuildIndexByScenePath(scene) < 0)
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(mode));
#endif
            return SceneManager.LoadSceneAsync(scene, mode);
        }
    }
}
