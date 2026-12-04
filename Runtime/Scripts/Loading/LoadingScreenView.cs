using System.Collections.Generic;
using System.Threading.Tasks;
using AugustoLib.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AugustoLib.Loading
{
    /// <summary>
    /// Visual part of the loading screen: fades a full-screen canvas in/out and shows smoothed progress, an optional
    /// message and rotating tips. Driven by <see cref="LoadingScreen"/>; every reference is optional so you can make
    /// your own prefab (logo only, spinner only, ...). Subclass to customize behaviour.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class LoadingScreenView : MonoBehaviour
    {
        [Header("References (all optional)")]
        [SerializeField] protected Slider progressBar;
        [SerializeField] protected Image progressFill;
        [SerializeField] protected TMP_Text percentText;
        [SerializeField] protected TMP_Text messageText;
        [SerializeField] protected TMP_Text tipText;
        [SerializeField] protected RectTransform spinner;

        [Header("Behaviour")]
        [SerializeField, Min(0f)] protected float fadeDuration = 0.25f;
        [Tooltip("Keeps the screen visible at least this long to avoid flashes on fast loads.")]
        [SerializeField, Min(0f)] protected float minimumVisibleTime = 0.4f;
        [Tooltip("Upper bound waited for the bar to visually reach 100% before hiding.")]
        [SerializeField, Min(0f)] protected float maxFillWait = 1f;
        [SerializeField] protected float spinnerSpeed = -270f;

        [Header("Tips (text or localization keys)")]
        [SerializeField] protected List<string> tips = new();
        [SerializeField, Min(1f)] protected float tipInterval = 6f;

        CanvasGroup _group;
        readonly SmoothedProgress _smoothed = new();
        bool _targetVisible;
        float _visibleSince;
        float _nextTipTime;
        int _tipIndex = -1;
        TaskCompletionSource<bool> _fadeTcs;

        public bool IsVisible => _targetVisible;
        public float DisplayedProgress => _smoothed.Display;

        protected virtual void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _group.SetVisible(false);
            if (messageText) messageText.text = string.Empty;
            gameObject.SetActive(false);
        }

        public virtual void SetProgressSource(ILoadProgress source, bool reset) => _smoothed.SetSource(source, reset);

        public virtual void SetMessage(string message)
        {
            if (messageText) messageText.text = Localizer.Translate(message);
        }

        /// <summary>Fades in. Completes when fully opaque, so loading can start behind a covered screen.</summary>
        public virtual Task ShowAsync()
        {
            gameObject.SetActive(true);
            if (!_targetVisible)
            {
                _targetVisible = true;
                _visibleSince = Time.realtimeSinceStartup;
                _smoothed.Reset();
                _tipIndex = -1;
                _nextTipTime = 0f;
                _group.interactable = true;
                _group.blocksRaycasts = true;
            }

            return WaitForFade();
        }

        /// <summary>Waits for the minimum time and the bar to fill, then fades out.</summary>
        public virtual async Task HideAsync()
        {
            var timer = UnscaledTimer.StartNew();
            while (_targetVisible &&
                   (Time.realtimeSinceStartup - _visibleSince < minimumVisibleTime ||
                    (!_smoothed.IsComplete && timer.Elapsed < maxFillWait)))
            {
                await Awaitable.NextFrameAsync();
                if (!this) return;
            }

            _targetVisible = false;
            _group.interactable = false;
            _group.blocksRaycasts = false;
            await WaitForFade();
        }

        Task WaitForFade()
        {
            var target = _targetVisible ? 1f : 0f;
            if (Mathf.Approximately(_group.alpha, target))
            {
                if (!_targetVisible) gameObject.SetActive(false);
                return Task.CompletedTask;
            }

            _fadeTcs ??= new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            return _fadeTcs.Task;
        }

        protected virtual void Update()
        {
            var dt = Time.unscaledDeltaTime;

            // Fade
            var target = _targetVisible ? 1f : 0f;
            _group.alpha = fadeDuration <= 0f ? target : Mathf.MoveTowards(_group.alpha, target, dt / fadeDuration);
            if (Mathf.Approximately(_group.alpha, target))
            {
                var tcs = _fadeTcs;
                _fadeTcs = null;
                tcs?.TrySetResult(true);
                if (!_targetVisible)
                {
                    gameObject.SetActive(false);
                    return;
                }
            }

            // Progress
            var value = _smoothed.Tick(dt);
            if (progressBar) progressBar.SetValueWithoutNotify(value);
            if (progressFill) progressFill.fillAmount = value;
            if (percentText) percentText.text = $"{Mathf.FloorToInt(value * 100f)}%";
            if (spinner) spinner.Rotate(0f, 0f, spinnerSpeed * dt);

            // Tips
            if (tipText && tips.Count > 0 && Time.realtimeSinceStartup >= _nextTipTime)
            {
                _tipIndex = (_tipIndex + 1 + (tips.Count > 1 ? Random.Range(0, tips.Count - 1) : 0)) % tips.Count;
                tipText.text = Localizer.Translate(tips[_tipIndex]);
                _nextTipTime = Time.realtimeSinceStartup + tipInterval;
            }
        }

        protected virtual void OnDisable()
        {
            var tcs = _fadeTcs;
            _fadeTcs = null;
            tcs?.TrySetResult(true);
        }
    }
}
