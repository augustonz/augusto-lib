using AugustoLib.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace AugustoLib
{
    /// <summary>
    /// Slider bound to one of the persisted bus volumes. Works with or without an <see cref="AudioManager"/> in the
    /// scene: the value is stored in the settings and applied by the AudioManager when it exists.
    /// </summary>
    public class VolumeSlider : MonoBehaviour
    {
        [SerializeField]
        Slider slider;
        [SerializeField]
        EnumAudioType audioType;

        FloatSetting _setting;
        bool _updating;

        void Awake()
        {
            if (!slider) slider = GetComponentInChildren<Slider>();
        }

        void OnEnable()
        {
            _setting = AudioVolumeSettings.GetOrRegister(audioType);
            if (slider)
            {
                slider.minValue = _setting.Min;
                slider.maxValue = _setting.Max;
                slider.onValueChanged.AddListener(OnValueChanged);
            }
            _setting.ValueChanged += Refresh;
            Refresh(_setting.Value);
        }

        void OnDisable()
        {
            if (slider) slider.onValueChanged.RemoveListener(OnValueChanged);
            if (_setting != null) _setting.ValueChanged -= Refresh;
        }

        void Refresh(float value)
        {
            if (!slider) return;
            _updating = true;
            slider.SetValueWithoutNotify(value);
            _updating = false;
        }

        /// <summary>Hooked to the slider (also callable from UnityEvents).</summary>
        public void OnValueChanged(float newValue)
        {
            if (_updating) return;
            (_setting ?? AudioVolumeSettings.GetOrRegister(audioType)).Value = newValue;
        }
    }
}
