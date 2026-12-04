using System;
using System.Threading.Tasks;
using AugustoLib.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AugustoLib.UI
{
    /// <summary>
    /// Base class for anything managed by <see cref="UIManager"/>. Handles open/close transitions, input blocking
    /// while animating, focus/selection for keyboard and gamepad navigation, back handling and cursor requests.
    /// Override the <c>On…</c> hooks in subclasses.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class UIView : MonoBehaviour
    {
        [Header("Navigation")]
        [Tooltip("Selected when the view gains focus with keyboard/gamepad. Defaults to the first Selectable found.")]
        [SerializeField] protected Selectable firstSelected;
        [Tooltip("Back (Esc / gamepad B) closes this view.")]
        [SerializeField] protected bool closeOnBack = true;

        [Header("Behaviour")]
        [Tooltip("Unlock and show the OS cursor while this view is open.")]
        [SerializeField] protected bool freeCursorWhileOpen = true;
        [Tooltip("When opened from a prefab, keep the instance after closing and reuse it next time.")]
        [SerializeField] protected bool reuseInstance = true;

        CanvasGroup _group;
        UITransition[] _transitions;
        GameObject _lastSelected;
        bool _transitioning;

        public bool IsOpen { get; private set; }
        public bool IsFocused { get; private set; }
        public bool IsTransitioning => _transitioning;
        public bool ReuseInstance => reuseInstance;

        public event Action<UIView> Opened;
        public event Action<UIView> Closed;

        /// <summary>The prefab this instance was created from (null for scene objects).</summary>
        internal UIView SourcePrefab { get; set; }

        protected CanvasGroup Group => _group ? _group : _group = gameObject.GetOrAddComponent<CanvasGroup>();

        protected virtual void Awake()
        {
            _transitions = GetComponentsInChildren<UITransition>(true);
        }

        // ------------------------------------------------------------------ Hooks

        /// <summary>Before the open transition. Populate the view here.</summary>
        protected virtual void OnOpening() { }

        /// <summary>After the open transition.</summary>
        protected virtual void OnOpened() { }

        /// <summary>Before the close transition.</summary>
        protected virtual void OnClosing() { }

        /// <summary>After the close transition, before the object is hidden/destroyed.</summary>
        protected virtual void OnClosed() { }

        /// <summary>Became the top-most view.</summary>
        protected virtual void OnFocus() { }

        /// <summary>Another view opened on top.</summary>
        protected virtual void OnBlur() { }

        /// <summary>Back was pressed while this view was on top. Return true when handled.</summary>
        public virtual bool OnBack()
        {
            if (!closeOnBack) return false;
            Close();
            return true;
        }

        /// <summary>Closes this view through the UIManager.</summary>
        public void Close()
        {
            if (UIManager.TryGetInstance(out var manager))
                manager.Close(this);
            else
                CloseAsync().Forget();
        }

        // ------------------------------------------------------------------ Lifecycle (driven by UIManager)

        internal async Task OpenAsync()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            IsOpen = true;
            if (freeCursorWhileOpen) CursorManager.RequestFreeCursor(this);

            OnOpening();
            await PlayTransitions(true);
            if (!this) return;

            OnOpened();
            Opened?.Invoke(this);
        }

        internal async Task CloseAsync()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Blur();

            OnClosing();
            await PlayTransitions(false);
            if (!this) return;

            if (freeCursorWhileOpen) CursorManager.ReleaseFreeCursor(this);
            OnClosed();
            Closed?.Invoke(this);
            gameObject.SetActive(false);
            foreach (var transition in _transitions) transition.ResetToVisible();
        }

        /// <summary>Hides without closing (a screen covered by another screen).</summary>
        internal async Task HideAsync()
        {
            Blur();
            await PlayTransitions(false);
            if (!this || IsFocused) return;
            gameObject.SetActive(false);
            foreach (var transition in _transitions) transition.ResetToVisible();
        }

        internal async Task ShowAgainAsync()
        {
            gameObject.SetActive(true);
            await PlayTransitions(true);
        }

        internal void Focus()
        {
            if (IsFocused) return;
            IsFocused = true;
            Group.interactable = !_transitioning;
            OnFocus();
            RestoreSelection(force: false);
        }

        internal void Blur()
        {
            if (!IsFocused) return;
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (selected && selected.transform.IsChildOf(transform))
                _lastSelected = selected;
            IsFocused = false;
            OnBlur();
        }

        /// <summary>Selects the last selected element, or <see cref="firstSelected"/>, when navigating with keyboard/gamepad.</summary>
        public void RestoreSelection(bool force)
        {
            var eventSystem = EventSystem.current;
            if (!eventSystem || !IsFocused) return;
            if (!force && !UIManager.NavigationSelectionActive) return;

            var target = IsSelectable(_lastSelected) ? _lastSelected : null;
            if (!target && firstSelected && IsSelectable(firstSelected.gameObject)) target = firstSelected.gameObject;
            if (!target)
            {
                foreach (var selectable in GetComponentsInChildren<Selectable>())
                {
                    if (!IsSelectable(selectable.gameObject)) continue;
                    target = selectable.gameObject;
                    break;
                }
            }

            if (target) eventSystem.SetSelectedGameObject(target);
        }

        static bool IsSelectable(GameObject go) =>
            go && go.activeInHierarchy && go.TryGetComponent<Selectable>(out var s) && s.IsInteractable();

        async Task PlayTransitions(bool show)
        {
            _transitioning = true;
            Group.interactable = false;
            Group.blocksRaycasts = true;

            var maxDuration = 0f;
            foreach (var transition in _transitions)
            {
                if (!transition || !transition.PlaysFor(show)) continue;
                transition.Prepare(show);
                maxDuration = Mathf.Max(maxDuration, transition.TotalDuration);
            }

            var elapsed = 0f;
            while (elapsed < maxDuration)
            {
                foreach (var transition in _transitions)
                    if (transition && transition.PlaysFor(show))
                        transition.Evaluate(elapsed, show);

                try
                {
                    await Awaitable.NextFrameAsync(destroyCancellationToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                elapsed += Time.unscaledDeltaTime;
            }

            foreach (var transition in _transitions)
                if (transition && transition.PlaysFor(show))
                    transition.Evaluate(float.MaxValue, show);

            _transitioning = false;
            Group.interactable = show && IsFocused;
            Group.blocksRaycasts = show;
            if (show && IsFocused) RestoreSelection(force: false);
        }

        protected virtual void OnDestroy()
        {
            CursorManager.ReleaseFreeCursor(this);
        }
    }

    /// <summary>Full-screen view managed as a stack (main menu → options → controls...).</summary>
    public abstract class UIScreen : UIView
    {
        [Tooltip("Hide the screen below while this one is open (turn off for overlays such as a pause menu over gameplay HUD screens).")]
        [SerializeField] bool hideScreenBelow = true;

        public bool HideScreenBelow => hideScreenBelow;
    }

    /// <summary>Modal view on top of screens (dialogs, rewards...). A dimmer blocks the content below.</summary>
    public abstract class UIPopup : UIView
    {
        [Tooltip("Clicking the dimmed background closes the popup.")]
        [SerializeField] bool closeOnBackgroundClick;
        [SerializeField] bool showDimmer = true;

        public bool CloseOnBackgroundClick => closeOnBackgroundClick;
        public bool ShowDimmer => showDimmer;
    }
}
