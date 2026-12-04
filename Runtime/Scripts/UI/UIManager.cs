using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AugustoLib.Input;
using AugustoLib.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AugustoLib.UI
{
    /// <summary>
    /// Root of the UI: a screen stack, popups (stacked or queued), toasts and confirm dialogs on separate layers,
    /// plus back handling (Esc / gamepad B) and keyboard/gamepad focus management.
    /// <para>
    /// Add it to a scene (optionally with your own canvases assigned) or let it create itself on first use.
    /// Views can be prefabs (instantiated and reused) or objects already in the scene.
    /// </para>
    /// <code>
    /// var options = UIManager.Instance.Push(optionsPrefab);
    /// if (await UIManager.Instance.Confirm("Quit?", "Unsaved progress will be lost.")) Application.Quit();
    /// UIManager.Instance.Toast("Game saved");
    /// </code>
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class UIManager : AutoCreateSingleton<UIManager>
    {
        public const string ConfirmDialogResource = "AugustoLib/ConfirmDialog";
        public const string ToastResource = "AugustoLib/Toast";

        [Header("Layers (created automatically when empty)")]
        [SerializeField] RectTransform screenLayer;
        [SerializeField] RectTransform popupLayer;
        [SerializeField] RectTransform toastLayer;
        [SerializeField] Image dimmer;

        [Header("Input")]
        [Tooltip("Optional. Defaults to Esc and gamepad East (B / Circle).")]
        [SerializeField] InputActionReference backAction;

        readonly List<UIScreen> _screens = new();
        readonly List<UIPopup> _popups = new();
        readonly Queue<Func<UIPopup>> _popupQueue = new();
        readonly Dictionary<UIView, UIView> _instances = new();
        readonly Queue<(string message, float duration)> _toasts = new();
        InputAction _back;
        bool _keyboardNavigation;
        bool _showingToast;

        /// <summary>Raised when back is pressed with nothing open (open your pause menu here).</summary>
        public event Action BackPressedAtRoot;

        public event Action<UIView> ViewOpened;
        public event Action<UIView> ViewClosed;

        /// <summary>True while keyboard/gamepad navigation should keep something selected.</summary>
        public static bool NavigationSelectionActive =>
            InputDeviceTracker.IsGamepad || (TryGetInstance(out var manager) && manager._keyboardNavigation);

        public UIScreen TopScreen => _screens.Count > 0 ? _screens[^1] : null;
        public UIPopup TopPopup => _popups.Count > 0 ? _popups[^1] : null;

        /// <summary>Top-most open view (popups first).</summary>
        public UIView Top => TopPopup ? TopPopup : TopScreen;

        public IReadOnlyList<UIScreen> Screens => _screens;
        public IReadOnlyList<UIPopup> Popups => _popups;
        public bool HasOpenViews => _screens.Count > 0 || _popups.Count > 0;

        protected override void Awake()
        {
            base.Awake();
            if (IsDuplicate) return;

            BuildHierarchy();
            EnsureEventSystem();

            _back = backAction ? backAction.action : new InputAction("UI Back", InputActionType.Button);
            if (!backAction)
            {
                _back.AddBinding("<Keyboard>/escape");
                _back.AddBinding("<Gamepad>/buttonEast");
            }
        }

        void OnEnable()
        {
            if (_back == null) return;
            _back.performed += OnBackPerformed;
            _back.Enable();
            InputDeviceTracker.SchemeChanged += OnSchemeChanged;
        }

        void OnDisable()
        {
            if (_back == null) return;
            _back.performed -= OnBackPerformed;
            if (!backAction) _back.Disable();
            InputDeviceTracker.SchemeChanged -= OnSchemeChanged;
        }

        // ------------------------------------------------------------------ Screens

        /// <summary>Opens a screen on top of the stack. Accepts a prefab or a scene instance; returns the instance.</summary>
        public T Push<T>(T screen) where T : UIScreen
        {
            var instance = Resolve(screen, screenLayer);
            PushAsync(instance).Forget();
            return instance;
        }

        async Task PushAsync(UIScreen screen)
        {
            if (_screens.Contains(screen))
            {
                await PopToAsync(screen);
                return;
            }

            var previous = TopScreen;
            _screens.Add(screen);
            if (previous)
            {
                if (screen.HideScreenBelow) previous.HideAsync().Forget();
                else previous.Blur();
            }

            var opening = screen.OpenAsync();
            RefreshFocus();
            ViewOpened?.Invoke(screen);
            await opening;
        }

        /// <summary>Closes the top screen and reveals the previous one.</summary>
        public void Pop()
        {
            if (TopScreen) Close(TopScreen);
        }

        /// <summary>Closes screens above <paramref name="screen"/>.</summary>
        public void PopTo(UIScreen screen) => PopToAsync(screen).Forget();

        async Task PopToAsync(UIScreen screen)
        {
            while (TopScreen && TopScreen != screen)
                await CloseAsync(TopScreen);
        }

        public void PopAll() => PopToAsync(null).Forget();

        /// <summary>Replaces the top screen.</summary>
        public T Replace<T>(T screen) where T : UIScreen
        {
            var instance = Resolve(screen, screenLayer);
            ReplaceAsync(instance).Forget();
            return instance;
        }

        async Task ReplaceAsync(UIScreen screen)
        {
            var top = TopScreen;
            if (top && top != screen)
            {
                _screens.Remove(top);
                await top.CloseAsync();
                Release(top);
            }
            await PushAsync(screen);
        }

        // ------------------------------------------------------------------ Popups

        /// <summary>Opens a popup immediately on top of everything.</summary>
        public T ShowPopup<T>(T popup) where T : UIPopup
        {
            var instance = Resolve(popup, popupLayer);
            ShowPopupInternal(instance);
            return instance;
        }

        /// <summary>
        /// Opens a popup when no other popup is open (rewards, "what's new", tutorials...). <paramref name="setup"/> runs
        /// right before it opens.
        /// </summary>
        public void EnqueuePopup<T>(T popup, Action<T> setup = null) where T : UIPopup
        {
            _popupQueue.Enqueue(() =>
            {
                var instance = Resolve(popup, popupLayer);
                setup?.Invoke(instance);
                return instance;
            });
            TryShowQueuedPopup();
        }

        void ShowPopupInternal(UIPopup popup)
        {
            if (_popups.Contains(popup)) return;
            Top?.Blur();
            _popups.Add(popup);
            popup.OpenAsync().Forget();
            RefreshDimmer();
            RefreshFocus();
            ViewOpened?.Invoke(popup);
        }

        void TryShowQueuedPopup()
        {
            if (_popups.Count > 0 || _popupQueue.Count == 0) return;
            ShowPopupInternal(_popupQueue.Dequeue()());
        }

        // ------------------------------------------------------------------ Closing

        public void Close(UIView view) => CloseAsync(view).Forget();

        public async Task CloseAsync(UIView view)
        {
            if (!view) return;

            var wasTop = view == Top;
            if (view is UIPopup popup)
            {
                if (!_popups.Remove(popup)) return;
                RefreshDimmer();
            }
            else if (view is UIScreen screen)
            {
                var index = _screens.IndexOf(screen);
                if (index < 0) return;
                _screens.RemoveAt(index);

                // Reveal the screen below if it was hidden.
                if (wasTop && TopScreen && !TopScreen.gameObject.activeSelf)
                    TopScreen.ShowAgainAsync().Forget();
            }

            ViewClosed?.Invoke(view);
            if (wasTop) RefreshFocus();

            await view.CloseAsync();
            Release(view);
            TryShowQueuedPopup();
        }

        /// <summary>Closes every popup and screen.</summary>
        public async Task CloseAllAsync()
        {
            _popupQueue.Clear();
            while (_popups.Count > 0) await CloseAsync(_popups[^1]);
            while (_screens.Count > 0) await CloseAsync(_screens[^1]);
        }

        // ------------------------------------------------------------------ Dialogs & toasts

        /// <summary>
        /// Shows a yes/no dialog. Texts may be localization keys. With <paramref name="timeoutSeconds"/> &gt; 0 the dialog
        /// answers <paramref name="timeoutResult"/> by itself (e.g. "Keep these display settings?").
        /// </summary>
        public Task<bool> Confirm(string title, string message, string confirmLabel = "ui.confirm", string cancelLabel = "ui.cancel",
            float timeoutSeconds = 0f, bool timeoutResult = false)
        {
            var prefab = AugustoLibConfig.Instance.confirmDialogPrefab;
            if (!prefab) prefab = Resources.Load<ConfirmDialog>(ConfirmDialogResource);
            if (!prefab)
            {
                Debug.LogError("[UIManager] No ConfirmDialog prefab found (config or Resources/AugustoLib/ConfirmDialog).");
                return Task.FromResult(false);
            }

            var dialog = Resolve(prefab, popupLayer, forceNewInstance: true);
            var task = dialog.Setup(title, message, confirmLabel, cancelLabel, timeoutSeconds, timeoutResult);
            ShowPopupInternal(dialog);
            return task;
        }

        /// <summary>Shows a short message. Messages are queued and shown one at a time.</summary>
        public void Toast(string message, float duration = 2.5f)
        {
            _toasts.Enqueue((message, duration));
            if (!_showingToast) ShowToasts().Forget();
        }

        async Task ShowToasts()
        {
            var prefab = AugustoLibConfig.Instance.toastPrefab;
            if (!prefab) prefab = Resources.Load<ToastView>(ToastResource);
            if (!prefab)
            {
                Debug.LogWarning("[UIManager] No Toast prefab found (config or Resources/AugustoLib/Toast).");
                _toasts.Clear();
                return;
            }

            _showingToast = true;
            var toast = Instantiate(prefab, toastLayer);
            try
            {
                while (_toasts.Count > 0 && toast)
                {
                    var (message, duration) = _toasts.Dequeue();
                    await toast.Play(Localizer.Translate(message), duration);
                }
            }
            finally
            {
                if (toast) Destroy(toast.gameObject);
                _showingToast = false;
            }
        }

        // ------------------------------------------------------------------ Back & focus

        /// <summary>Routes a back press to the top-most view. Returns true when something handled it.</summary>
        public bool HandleBack()
        {
            var top = Top;
            if (top)
            {
                if (top.IsTransitioning) return true;
                return top.OnBack();
            }

            BackPressedAtRoot?.Invoke();
            return BackPressedAtRoot != null;
        }

        void OnBackPerformed(InputAction.CallbackContext _)
        {
            if (InputBindings.IsRebinding) return;
            HandleBack();
        }

        void OnSchemeChanged(InputScheme scheme)
        {
            if (scheme == InputScheme.KeyboardMouse) _keyboardNavigation = false;
            Top?.RestoreSelection(force: false);
        }

        void RefreshFocus()
        {
            var top = Top;
            foreach (var popup in _popups) if (popup != top) popup.Blur();
            foreach (var screen in _screens) if (screen != top) screen.Blur();
            if (top) top.Focus();
        }

        void RefreshDimmer()
        {
            if (!dimmer) return;
            var top = TopPopup;
            if (top && !top.ShowDimmer) top = null;
            dimmer.gameObject.SetActive(top);
            if (!top) return;
            // Only the top popup sits above the dimmer.
            dimmer.transform.SetAsLastSibling();
            top.transform.SetAsLastSibling();
        }

        void OnDimmerClicked()
        {
            var top = TopPopup;
            if (top && top.CloseOnBackgroundClick && !top.IsTransitioning)
                Close(top);
        }

        void Update()
        {
            // Keyboard navigation (arrows / tab) turns on focus highlighting for mouse+keyboard players.
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame ||
                                     keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame ||
                                     keyboard.tabKey.wasPressedThisFrame))
            {
                _keyboardNavigation = true;
            }

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                _keyboardNavigation = false;

            if (!NavigationSelectionActive) return;

            var top = Top;
            var eventSystem = EventSystem.current;
            if (!top || !eventSystem || top.IsTransitioning) return;

            var selected = eventSystem.currentSelectedGameObject;
            if (!selected || !selected.activeInHierarchy || !selected.transform.IsChildOf(top.transform))
                top.RestoreSelection(force: true);
        }

        // ------------------------------------------------------------------ Instances

        T Resolve<T>(T view, Transform layer, bool forceNewInstance = false) where T : UIView
        {
            if (!view) throw new ArgumentNullException(nameof(view));

            // Scene object: use as-is.
            if (view.gameObject.scene.IsValid())
            {
                if (view.transform.parent != layer && !view.GetComponentInParent<Canvas>(true))
                    view.transform.SetParent(layer, false);
                return view;
            }

            if (!forceNewInstance && view.ReuseInstance && _instances.TryGetValue(view, out var cached) && cached)
                return (T)cached;

            var instance = Instantiate(view, layer, false);
            instance.name = view.name;
            instance.SourcePrefab = view;
            instance.gameObject.SetActive(false);
            if (!forceNewInstance && view.ReuseInstance)
                _instances[view] = instance;
            return instance;
        }

        void Release(UIView view)
        {
            if (!view || view.SourcePrefab == null) return;
            if (view.ReuseInstance && _instances.TryGetValue(view.SourcePrefab, out var cached) && cached == view)
                return;
            Destroy(view.gameObject);
        }

        // ------------------------------------------------------------------ Setup

        void BuildHierarchy()
        {
            if (screenLayer && popupLayer && toastLayer)
            {
                if (dimmer) AddDimmerClick();
                return;
            }

            var canvas = GetComponent<Canvas>();
            if (!canvas)
            {
                canvas = gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;

                var scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = AugustoLibConfig.Instance.referenceResolution;
                scaler.matchWidthOrHeight = 0.5f;
                gameObject.AddComponent<GraphicRaycaster>();
            }

            screenLayer = screenLayer ? screenLayer : CreateLayer("Screens");
            popupLayer = popupLayer ? popupLayer : CreateLayer("Popups");
            toastLayer = toastLayer ? toastLayer : CreateLayer("Toasts");

            if (!dimmer)
            {
                var go = new GameObject("Dimmer", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(popupLayer, false);
                Stretch((RectTransform)go.transform);
                dimmer = go.GetComponent<Image>();
                dimmer.color = new Color(0f, 0f, 0f, 0.6f);
                go.SetActive(false);
            }

            AddDimmerClick();
        }

        void AddDimmerClick()
        {
            var button = dimmer.gameObject.GetOrAddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(OnDimmerClicked);
        }

        RectTransform CreateLayer(string layerName)
        {
            var go = new GameObject(layerName, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rect = (RectTransform)go.transform;
            Stretch(rect);
            return rect;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>Creates an EventSystem with the Input System UI module when the scene has none.</summary>
        public static void EnsureEventSystem()
        {
            if (EventSystem.current || FindFirstObjectByType<EventSystem>()) return;

            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            DontDestroyOnLoad(go);
        }
    }
}
