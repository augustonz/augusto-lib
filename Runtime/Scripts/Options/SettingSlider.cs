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
    /// <summary>Slider bound to a <see cref="FloatSetting"/> or <see cref="IntSetting"/>.</summary>
    [AddComponentMenu("AugustoLib/Options/Setting Slider")]
    public sealed class SettingSlider : SettingWidget
    {
        [SerializeField] Slider slider;
        [SerializeField] TMP_Text valueText;
        [Tooltip("Overrides the setting's display format (e.g. \"P0\", \"0.0\").")]
        [SerializeField] string valueFormat;

        void Awake()
        {
            if (!slider) slider = GetComponentInChildren<Slider>(true);
            if (slider) slider.onValueChanged.AddListener(OnSliderChanged);
        }

        protected override bool Accepts(ISetting setting) => setting is FloatSetting or IntSetting;

        protected override void OnBound(ISetting setting)
        {
            if (!slider) return;
            switch (setting)
            {
                case FloatSetting f:
                    slider.wholeNumbers = false;
                    slider.minValue = f.Min;
                    slider.maxValue = f.Max;
                    break;
                case IntSetting i:
                    slider.wholeNumbers = true;
                    slider.minValue = i.Min;
                    slider.maxValue = i.Max;
                    break;
            }
        }

        protected override void OnRefresh()
        {
            var value = Setting is FloatSetting f ? f.Value : ((IntSetting)Setting).Value;
            if (slider) slider.SetValueWithoutNotify(value);
            if (valueText) valueText.text = Format(value);
        }

        string Format(float value)
        {
            var format = !string.IsNullOrEmpty(valueFormat) ? valueFormat : Setting is FloatSetting f ? f.DisplayFormat : "0";
            return value.ToString(format, Localizer.CurrentCulture);
        }

        void OnSliderChanged(float value)
        {
            if (IsRefreshing || Setting == null) return;
            if (Setting is FloatSetting f) f.Value = value;
            else if (Setting is IntSetting i) i.Value = Mathf.RoundToInt(value);
        }
    }
}
