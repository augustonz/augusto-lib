using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI
;

namespace AugustoLib
{
    public class VolumeSlider : MonoBehaviour
    {
        [SerializeField]
        Slider slider;
        [SerializeField]
        EnumAudioType audioType;

        void OnEnable()
        {
            slider.value = AudioManager.Instance.getVolume(audioType);
        }

        public void OnValueChanged(float newValue)
        {
            AudioManager.Instance.updateVolume(audioType, newValue);
        }
    }
}
