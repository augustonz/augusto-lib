using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AugustoLib.Input;
using AugustoLib.Settings;
using AugustoLib.UI;
using UnityEngine;
using UnityEngine.UI;

namespace AugustoLib.Options
{
    /// <summary>
    /// Options menu controller. Widgets (sliders, selectors, rebind rows...) edit settings live; this screen adds
    /// Apply / Back (with "unsaved changes" prompt) / Reset to defaults, and asks the player to confirm display changes
    /// with an auto-revert countdown.
    /// <para>Open it with <c>UIManager.Instance.Push(optionsPrefab)</c>, or keep it in a scene and toggle it.</para>
    /// </summary>
    public class ConfigurationManager : UIScreen
    {
        [Header("Buttons (optional)")]
        [SerializeField] Button applyButton;
        [SerializeField] Button backButton;
        [SerializeField] Button resetButton;

        [Header("Tabs (optional)")]
        [SerializeField] TabGroup tabs;
        [Tooltip("Setting categories reset by \"Reset\" for each tab, comma separated (e.g. \"display,graphics\"). Empty = reset everything.")]
        [SerializeField] List<string> tabCategories = new();

        [Header("Behaviour")]
        [Tooltip("Save every change immediately (no Apply button / unsaved prompt).")]
        [SerializeField] bool applyImmediately;
        [Tooltip("After applying changes to the settings below, ask to keep them and revert automatically otherwise.")]
        [SerializeField] bool confirmDisplayChanges = true;
        [Tooltip("Settings that can leave the screen unusable (resolution, window mode...).")]
        [SerializeField] List<string> confirmSettingKeys = new() { SettingKeys.Resolution, SettingKeys.WindowMode };
        [SerializeField, Min(3f)] float displayConfirmSeconds = 15f;
        [SerializeField] bool showSavedToast = true;

        SettingsSnapshot _snapshot;
        bool _busy;

        static SettingsStore Store => GameSettings.Store;

        public bool HasUnsavedChanges => !applyImmediately && _snapshot != null && Store.DiffersFrom(_snapshot);

        protected override void Awake()
        {
            base.Awake();
            if (applyButton) applyButton.onClick.AddListener(() => ApplyAsync().Forget());
            if (backButton) backButton.onClick.AddListener(() => OnBack());
            if (resetButton) resetButton.onClick.AddListener(() => ResetAsync().Forget());
        }

        protected virtual void OnEnable()
        {
            Store.SettingChanged += OnSettingChanged;
            _snapshot ??= Store.CaptureSnapshot();
            RefreshButtons();

            // Works without a UIManager too (scene object toggled on/off).
            if (!UIManager.IsValid) RestoreSelection(force: false);
        }

        protected virtual void OnDisable()
        {
            if (GameSettings.IsInitialized) Store.SettingChanged -= OnSettingChanged;
        }

        protected override void OnOpening()
        {
            _snapshot = Store.CaptureSnapshot();
            RefreshButtons();
        }

        void OnSettingChanged(ISetting _)
        {
            if (applyImmediately) Store.Save();
            RefreshButtons();
        }

        void RefreshButtons()
        {
            if (applyButton)
            {
                applyButton.gameObject.SetActive(!applyImmediately);
                applyButton.interactable = HasUnsavedChanges;
            }
        }

        /// <summary>Saves the current values (asking to keep display changes first).</summary>
        public async Task ApplyAsync()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                if (confirmDisplayChanges && DisplayChanged() && UIManager.IsValid)
                {
                    var keep = await UIManager.Instance.Confirm("settings.display.keep.title", "settings.display.keep.message",
                        "settings.display.keep.confirm", "settings.display.keep.revert", displayConfirmSeconds, timeoutResult: false);
                    if (!keep)
                        Store.RestoreSnapshot(_snapshot, confirmSettingKeys);
                }

                Store.Save();
                _snapshot = Store.CaptureSnapshot();
                RefreshButtons();
                if (showSavedToast && UIManager.IsValid) UIManager.Instance.Toast("settings.saved");
            }
            finally
            {
                _busy = false;
            }
        }

        /// <summary>Reverts every change made since the menu opened (or since the last Apply).</summary>
        public void Revert()
        {
            Store.RestoreSnapshot(_snapshot);
            RefreshButtons();
        }

        public async Task ResetAsync()
        {
            if (_busy) return;
            var categories = CurrentTabCategories();

            if (UIManager.IsValid)
            {
                _busy = true;
                var confirmed = await UIManager.Instance.Confirm("settings.reset.title", "settings.reset.message", "settings.reset.confirm", "ui.cancel");
                _busy = false;
                if (!confirmed) return;
            }

            if (categories.Count == 0)
            {
                Store.ResetToDefaults();
                InputBindings.ResetAll();
            }
            else
            {
                foreach (var category in categories)
                {
                    Store.ResetToDefaults(category);
                    if (string.Equals(category, "controls", StringComparison.OrdinalIgnoreCase))
                        InputBindings.ResetAll();
                }
            }

            RefreshButtons();
        }

        public override bool OnBack()
        {
            if (_busy || InputBindings.IsRebinding) return true;
            CloseWithPromptAsync().Forget();
            return true;
        }

        async Task CloseWithPromptAsync()
        {
            if (HasUnsavedChanges && UIManager.IsValid)
            {
                _busy = true;
                var apply = await UIManager.Instance.Confirm("settings.unsaved.title", "settings.unsaved.message", "settings.apply", "settings.discard");
                _busy = false;
                if (apply) await ApplyAsync();
                else Revert();
            }
            else if (HasUnsavedChanges)
            {
                Revert();
            }

            if (UIManager.IsValid && UIManager.Instance.Screens.Contains(this)) Close();
            else gameObject.SetActive(false);
        }

        bool DisplayChanged() => confirmSettingKeys.Count > 0 && Store.DiffersFrom(_snapshot, confirmSettingKeys);

        List<string> CurrentTabCategories()
        {
            if (!tabs || tabs.CurrentIndex < 0 || tabs.CurrentIndex >= tabCategories.Count)
                return new List<string>();

            return tabCategories[tabs.CurrentIndex]
                .Split(',')
                .Select(c => c.Trim())
                .Where(c => c.Length > 0)
                .ToList();
        }
    }
}
