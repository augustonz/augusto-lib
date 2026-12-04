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
    /// <summary>Toggle bound to a <see cref="BoolSetting"/>.</summary>
    [AddComponentMenu("AugustoLib/Options/Setting Toggle")]
    public sealed class SettingToggle : SettingWidget
    {
        [SerializeField] Toggle toggle;
        [Tooltip("Optional text showing On/Off.")]
        [SerializeField] TMP_Text stateText;

        void Awake()
        {
            if (!toggle) toggle = GetComponentInChildren<Toggle>(true);
            if (toggle) toggle.onValueChanged.AddListener(OnToggleChanged);
        }

        protected override bool Accepts(ISetting setting) => setting is Setting<bool>;

        protected override void OnRefresh()
        {
            var value = ((Setting<bool>)Setting).Value;
            if (toggle) toggle.SetIsOnWithoutNotify(value);
            if (stateText) stateText.text = Localizer.Translate(value ? "ui.on" : "ui.off");
        }

        void OnToggleChanged(bool value)
        {
            if (IsRefreshing || Setting == null) return;
            ((Setting<bool>)Setting).Value = value;
        }
    }
}
