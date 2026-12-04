using System.Threading.Tasks;
using AugustoLib.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AugustoLib.UI
{
    /// <summary>Yes/no dialog used by <see cref="UIManager.Confirm"/>. Back answers "cancel".</summary>
    public class ConfirmDialog : UIPopup
    {
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text messageText;
        [SerializeField] Button confirmButton;
        [SerializeField] TMP_Text confirmLabel;
        [SerializeField] Button cancelButton;
        [SerializeField] TMP_Text cancelLabel;
        [Tooltip("Shows the remaining seconds when a timeout is used.")]
        [SerializeField] TMP_Text countdownText;

        TaskCompletionSource<bool> _result;
        float _deadline;
        bool _timeoutResult;
        bool _hasTimeout;

        protected override void Awake()
        {
            base.Awake();
            if (confirmButton) confirmButton.onClick.AddListener(() => Answer(true));
            if (cancelButton) cancelButton.onClick.AddListener(() => Answer(false));
        }

        public Task<bool> Setup(string title, string message, string confirm, string cancel, float timeoutSeconds, bool timeoutResult)
        {
            _result = new TaskCompletionSource<bool>();

            SetText(titleText, title);
            SetText(messageText, message);
            SetText(confirmLabel, confirm);
            SetText(cancelLabel, cancel);
            if (cancelButton) cancelButton.gameObject.SetActive(!string.IsNullOrEmpty(cancel));

            _hasTimeout = timeoutSeconds > 0f;
            _deadline = Time.realtimeSinceStartup + timeoutSeconds;
            _timeoutResult = timeoutResult;
            if (countdownText) countdownText.gameObject.SetActive(_hasTimeout);

            // Gamepad/keyboard focus starts on the safe answer.
            firstSelected = cancelButton && cancelButton.gameObject.activeSelf ? cancelButton : confirmButton;
            return _result.Task;
        }

        static void SetText(TMP_Text label, string textOrKey)
        {
            if (!label) return;
            label.gameObject.SetActive(!string.IsNullOrEmpty(textOrKey));
            label.text = Localizer.Translate(textOrKey);
        }

        void Update()
        {
            if (!_hasTimeout || _result == null || _result.Task.IsCompleted) return;

            var remaining = _deadline - Time.realtimeSinceStartup;
            if (countdownText) countdownText.text = Mathf.CeilToInt(Mathf.Max(0f, remaining)).ToString();
            if (remaining <= 0f) Answer(_timeoutResult);
        }

        public override bool OnBack()
        {
            Answer(false);
            return true;
        }

        void Answer(bool value)
        {
            if (_result == null || _result.Task.IsCompleted || IsTransitioning) return;
            _result.TrySetResult(value);
            Close();
        }

        protected override void OnClosed() => _result?.TrySetResult(false);

        protected override void OnDestroy()
        {
            _result?.TrySetResult(false);
            base.OnDestroy();
        }
    }
}
