using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace AugustoLib.Loading
{
    /// <summary>
    /// Reference-counted loading screen. Any number of systems can request it; it stays up until every requester
    /// has called <see cref="Hide"/>. Progress from all requesters is combined into one bar.
    /// <code>
    /// await LoadingScreen.Show(this, progress);   // resolves once the screen fully covers the game
    /// ... load things ...
    /// await LoadingScreen.Hide(this);
    /// </code>
    /// The view comes from <see cref="AugustoLibConfig.loadingScreenPrefab"/>, else <c>Resources/AugustoLib/LoadingScreen</c>,
    /// else a plain black overlay is generated.
    /// </summary>
    public static class LoadingScreen
    {
        public const string DefaultResourcePath = "AugustoLib/LoadingScreen";

        static readonly Dictionary<object, ILoadProgress> _requests = new();
        static readonly WeightedProgress _combined = new("loading-screen");
        static LoadingScreenView _view;

        public static bool IsVisible => _requests.Count > 0;

        public static event Action Shown;
        public static event Action Hidden;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            _requests.Clear();
            _combined.Clear();
            _view = null;
            Shown = null;
            Hidden = null;
        }

        /// <summary>Uses a custom view instead of the default prefab.</summary>
        public static void SetView(LoadingScreenView view)
        {
            _view = view;
            if (_view) UnityEngine.Object.DontDestroyOnLoad(_view.transform.root.gameObject);
        }

        public static LoadingScreenView View => EnsureView();

        /// <summary>Requests the loading screen. The returned task completes once it fully covers the screen.</summary>
        public static Task Show(object requester, ILoadProgress progress = null, string message = null)
        {
            if (requester == null) throw new ArgumentNullException(nameof(requester));

            var view = EnsureView();
            var wasVisible = _requests.Count > 0;
            _requests[requester] = progress ?? new ManualProgress(requester.ToString());
            RebuildProgress();

            if (message != null)
                view.SetMessage(message);

            if (!wasVisible)
            {
                view.SetProgressSource(_combined, reset: true);
                Shown?.Invoke();
            }

            return view.ShowAsync();
        }

        /// <summary>Replaces the progress source of a requester.</summary>
        public static void SetProgress(object requester, ILoadProgress progress)
        {
            if (requester == null || !_requests.ContainsKey(requester)) return;
            _requests[requester] = progress ?? LoadProgress.Zero;
            RebuildProgress();
        }

        public static void SetMessage(string message) => EnsureView().SetMessage(message);

        /// <summary>Releases a request. The screen fades out after the last requester releases it.</summary>
        public static async Task Hide(object requester)
        {
            if (requester == null || !_requests.ContainsKey(requester))
                return;

            // Mark this request as done so the combined bar can reach 100% before fading.
            _requests[requester] = LoadProgress.Completed;
            RebuildProgress();

            if (_requests.Count > 1)
            {
                _requests.Remove(requester);
                RebuildProgress();
                return;
            }

            var view = EnsureView();
            await view.HideAsync();

            // A new request may have arrived while fading out.
            _requests.Remove(requester);
            RebuildProgress();
            if (_requests.Count == 0)
            {
                view.SetMessage(null);
                Hidden?.Invoke();
            }
            else
            {
                await view.ShowAsync();
            }
        }

        /// <summary>Hides immediately regardless of requesters (e.g. after an error).</summary>
        public static Task ForceHide()
        {
            if (_requests.Count == 0) return Task.CompletedTask;
            _requests.Clear();
            _combined.Clear();
            var task = EnsureView().HideAsync();
            Hidden?.Invoke();
            return task;
        }

        static void RebuildProgress()
        {
            _combined.Clear();
            foreach (var progress in _requests.Values)
                _combined.Add(progress);
        }

        static LoadingScreenView EnsureView()
        {
            if (_view)
                return _view;

            var prefab = AugustoLibConfig.Instance.loadingScreenPrefab;
            if (!prefab) prefab = Resources.Load<LoadingScreenView>(DefaultResourcePath);

            _view = prefab ? UnityEngine.Object.Instantiate(prefab) : CreateFallbackView();
            _view.name = "[LoadingScreen]";
            UnityEngine.Object.DontDestroyOnLoad(_view.transform.root.gameObject);
            return _view;
        }

        static LoadingScreenView CreateFallbackView()
        {
            var go = new GameObject("[LoadingScreen]", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            go.SetActive(false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;

            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(go.transform, false);
            var rect = (RectTransform)bg.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color = Color.black;

            var view = go.AddComponent<LoadingScreenView>();
            go.SetActive(true); // runs Awake, which hides it again
            return view;
        }
    }
}
