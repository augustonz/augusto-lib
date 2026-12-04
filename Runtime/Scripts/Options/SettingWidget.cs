using System.Collections.Generic;
using System.Linq;
using AugustoLib.Localization;
using AugustoLib.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AugustoLib.Options
{
    /// <summary>
    /// Base for UI controls bound to a setting by key. Binding happens on enable; if the setting is registered later
    /// (e.g. by a module that loads after the menu), the widget binds as soon as it appears.
    /// </summary>
    public abstract class SettingWidget : MonoBehaviour
    {
        [SerializeField] protected string settingKey;
        [SerializeField] protected TMP_Text label;
        [Tooltip("Text or localization key. Empty = the setting's own label.")]
        [SerializeField] protected string labelOverride;
        [Tooltip("Hide the whole widget when the setting is not registered (e.g. display settings disabled).")]
        [SerializeField] protected bool hideWhenMissing = true;

        protected ISetting Setting { get; private set; }
        protected bool IsRefreshing { get; private set; }

        public string SettingKey => settingKey;

        /// <summary>Changes the bound setting at runtime (used by generated menus).</summary>
        public void Bind(string key)
        {
            Unbind();
            settingKey = key;
            if (isActiveAndEnabled) TryBind();
        }

        protected virtual void OnEnable()
        {
            Localizer.LanguageChanged += OnLanguageChanged;
            TryBind();
        }

        protected virtual void OnDisable()
        {
            Localizer.LanguageChanged -= OnLanguageChanged;
            if (GameSettings.IsInitialized) GameSettings.Store.SettingRegistered -= OnSettingRegistered;
            Unbind();
        }

        void TryBind()
        {
            if (string.IsNullOrEmpty(settingKey)) return;

            var store = GameSettings.Store;
            var setting = store.Get(settingKey);
            if (setting == null)
            {
                store.SettingRegistered -= OnSettingRegistered;
                store.SettingRegistered += OnSettingRegistered;
                SetAvailable(false);
                return;
            }

            if (!Accepts(setting))
            {
                Debug.LogWarning($"[{GetType().Name}] Setting '{settingKey}' is a {setting.GetType().Name}, which this widget does not support.", this);
                return;
            }

            Setting = setting;
            Setting.Changed += OnSettingChanged;
            SetAvailable(true);

            // Configuring the control (e.g. slider min/max) can raise its change event; don't write that back.
            IsRefreshing = true;
            try { OnBound(setting); }
            finally { IsRefreshing = false; }

            RefreshLabel();
            Refresh();
        }

        void Unbind()
        {
            if (Setting == null) return;
            Setting.Changed -= OnSettingChanged;
            Setting = null;
        }

        void OnSettingRegistered(ISetting setting)
        {
            if (setting.Key != settingKey) return;
            GameSettings.Store.SettingRegistered -= OnSettingRegistered;
            TryBind();
        }

        void SetAvailable(bool available)
        {
            if (!hideWhenMissing) return;
            foreach (Transform child in transform) child.gameObject.SetActive(available);
        }

        void OnSettingChanged(ISetting _) => Refresh();

        void OnLanguageChanged()
        {
            RefreshLabel();
            if (Setting != null) Refresh();
        }

        protected virtual void RefreshLabel()
        {
            if (!label) return;
            var text = !string.IsNullOrEmpty(labelOverride) ? labelOverride : Setting?.Label;
            label.text = Localizer.Translate(text);
        }

        void Refresh()
        {
            if (Setting == null) return;
            IsRefreshing = true;
            try { OnRefresh(); }
            finally { IsRefreshing = false; }
        }

        protected abstract bool Accepts(ISetting setting);
        protected virtual void OnBound(ISetting setting) { }

        /// <summary>Pushes the setting value into the UI (without raising UI events).</summary>
        protected abstract void OnRefresh();
    }
}
