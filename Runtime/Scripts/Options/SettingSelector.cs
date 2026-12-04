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
    /// "◀ Value ▶" selector bound to an <see cref="OptionSetting"/> (or <see cref="BoolSetting"/>). Gamepad-friendly:
    /// left/right on the selected row changes the value instead of moving focus.
    /// </summary>
    [AddComponentMenu("AugustoLib/Options/Setting Selector")]
    public sealed class SettingSelector : SettingWidget, IMoveHandler, ISelectHandler
    {
        [SerializeField] TMP_Text valueText;
        [SerializeField] Button previousButton;
        [SerializeField] Button nextButton;
        [Tooltip("The selectable that receives focus for this row (usually a Button on this GameObject).")]
        [SerializeField] Selectable focusTarget;
        [SerializeField] bool wrap = true;

        void Awake()
        {
            if (previousButton) previousButton.onClick.AddListener(() => Step(-1));
            if (nextButton) nextButton.onClick.AddListener(() => Step(1));
            if (!focusTarget) focusTarget = GetComponent<Selectable>();
        }

        protected override bool Accepts(ISetting setting) => setting is OptionSetting or Setting<bool>;

        protected override void OnBound(ISetting setting)
        {
            if (setting is OptionSetting option)
            {
                option.OptionsChanged -= OnOptionsChanged;
                option.OptionsChanged += OnOptionsChanged;
            }
        }

        protected override void OnDisable()
        {
            if (Setting is OptionSetting option) option.OptionsChanged -= OnOptionsChanged;
            base.OnDisable();
        }

        void OnOptionsChanged(OptionSetting _) => OnRefresh();

        protected override void OnRefresh()
        {
            if (!valueText) return;
            switch (Setting)
            {
                case OptionSetting option:
                    var selected = option.Selected;
                    valueText.text = selected.HasValue
                        ? Localizer.GetOrDefault(selected.Value.LabelKey, selected.Value.Label)
                        : option.Value;
                    if (!wrap)
                    {
                        if (previousButton) previousButton.interactable = option.SelectedIndex > 0;
                        if (nextButton) nextButton.interactable = option.SelectedIndex < option.Options.Count - 1;
                    }
                    break;
                case Setting<bool> toggle:
                    valueText.text = Localizer.Translate(toggle.Value ? "ui.on" : "ui.off");
                    break;
            }
        }

        public void Step(int direction)
        {
            switch (Setting)
            {
                case OptionSetting option:
                    var count = option.Options.Count;
                    if (count == 0) return;
                    var index = option.SelectedIndex + direction;
                    if (wrap) index = (index + count) % count;
                    option.SelectedIndex = Mathf.Clamp(index, 0, count - 1);
                    break;
                case Setting<bool> toggle:
                    toggle.Value = !toggle.Value;
                    break;
            }
        }

        public void OnMove(AxisEventData eventData)
        {
            if (eventData.moveDir == MoveDirection.Left) Step(-1);
            else if (eventData.moveDir == MoveDirection.Right) Step(1);
        }

        public void OnSelect(BaseEventData eventData)
        {
            // Keep up/down navigation automatic but stop left/right from leaving the row.
            if (!focusTarget) return;
            var navigation = focusTarget.navigation;
            if (navigation.mode == Navigation.Mode.Explicit) return;

            var up = focusTarget.FindSelectableOnUp();
            var down = focusTarget.FindSelectableOnDown();
            focusTarget.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up,
                selectOnDown = down,
            };
        }
    }
}
