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
    /// <summary>Dropdown bound to an <see cref="OptionSetting"/> (long lists such as resolutions or languages).</summary>
    [AddComponentMenu("AugustoLib/Options/Setting Dropdown")]
    public sealed class SettingDropdown : SettingWidget
    {
        [SerializeField] TMP_Dropdown dropdown;

        void Awake()
        {
            if (!dropdown) dropdown = GetComponentInChildren<TMP_Dropdown>(true);
            if (dropdown) dropdown.onValueChanged.AddListener(OnDropdownChanged);
        }

        protected override bool Accepts(ISetting setting) => setting is OptionSetting;

        protected override void OnBound(ISetting setting)
        {
            var option = (OptionSetting)setting;
            option.OptionsChanged -= OnOptionsChanged;
            option.OptionsChanged += OnOptionsChanged;
        }

        protected override void OnDisable()
        {
            if (Setting is OptionSetting option) option.OptionsChanged -= OnOptionsChanged;
            base.OnDisable();
        }

        void OnOptionsChanged(OptionSetting _) => OnRefresh();

        protected override void OnRefresh()
        {
            if (!dropdown) return;
            var option = (OptionSetting)Setting;
            var labels = option.Options.Select(o => Localizer.GetOrDefault(o.LabelKey, o.Label)).ToList();

            if (!dropdown.options.Select(o => o.text).SequenceEqual(labels))
            {
                dropdown.ClearOptions();
                dropdown.AddOptions(labels);
            }

            dropdown.SetValueWithoutNotify(Mathf.Max(0, option.SelectedIndex));
            dropdown.RefreshShownValue();
        }

        void OnDropdownChanged(int index)
        {
            if (IsRefreshing || Setting == null) return;
            ((OptionSetting)Setting).SelectedIndex = index;
        }
    }
}
