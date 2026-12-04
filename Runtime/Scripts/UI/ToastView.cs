using System.Threading.Tasks;
using TMPro;
using UnityEngine;

namespace AugustoLib.UI
{
    /// <summary>Short non-blocking message ("Game saved"). Shown by <see cref="UIManager.Toast"/>.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ToastView : MonoBehaviour
    {
        [SerializeField] TMP_Text messageText;
        [SerializeField, Min(0f)] float fadeDuration = 0.2f;

        CanvasGroup _group;

        protected virtual void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
        }

        public virtual async Task Play(string message, float duration)
        {
            if (messageText) messageText.text = Localization.Localizer.Translate(message);
            await Fade(0f, 1f);
            var timer = UnscaledTimer.StartNew();
            while (this && timer.Elapsed < duration)
                await Awaitable.NextFrameAsync();
            await Fade(1f, 0f);
        }

        async Task Fade(float from, float to)
        {
            var elapsed = 0f;
            while (this && elapsed < fadeDuration)
            {
                _group.alpha = Mathf.Lerp(from, to, elapsed / fadeDuration);
                await Awaitable.NextFrameAsync();
                elapsed += Time.unscaledDeltaTime;
            }
            if (this) _group.alpha = to;
        }
    }
}
