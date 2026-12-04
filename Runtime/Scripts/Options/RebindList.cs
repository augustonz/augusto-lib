using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AugustoLib.Input;
using AugustoLib.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AugustoLib.Options
{
    /// <summary>
    /// Generates a <see cref="RebindRow"/> for every action of the chosen maps. Drop it on a scroll view content.
    /// </summary>
    [AddComponentMenu("AugustoLib/Options/Rebind List")]
    public sealed class RebindList : MonoBehaviour
    {
        [SerializeField] RebindRow rowPrefab;
        [SerializeField] Transform container;
        [Tooltip("Defaults to the rebinding asset (AugustoLibConfig.inputActions or project-wide actions).")]
        [SerializeField] InputActionAsset actions;
        [Tooltip("Maps to list. Empty = every map except \"UI\".")]
        [SerializeField] List<string> actionMaps = new();
        [Tooltip("Action names (or Map/Action) to skip.")]
        [SerializeField] List<string> excludedActions = new();
        [SerializeField] string keyboardBindingGroup = "Keyboard&Mouse";
        [SerializeField] string gamepadBindingGroup = "Gamepad";

        bool _built;

        void OnEnable()
        {
            if (!_built) Build();
        }

        public void Build()
        {
            if (!rowPrefab) return;
            var parent = container ? container : transform;
            var asset = actions ? actions : InputBindings.Asset;
            if (!asset) return;

            InputBindings.EnsureAsset(asset);
            asset = InputBindings.Asset ? InputBindings.Asset : asset;

            foreach (Transform child in parent)
                if (child.GetComponent<RebindRow>()) Destroy(child.gameObject);

            var maps = actionMaps.Count > 0
                ? actionMaps.Select(m => asset.FindActionMap(m)).Where(m => m != null)
                : asset.actionMaps.Where(m => !string.Equals(m.name, "UI", StringComparison.OrdinalIgnoreCase));

            var hasKeyboardGroup = asset.controlSchemes.Any(s => s.bindingGroup == keyboardBindingGroup);
            var hasGamepadGroup = asset.controlSchemes.Any(s => s.bindingGroup == gamepadBindingGroup);

            foreach (var map in maps)
            {
                foreach (var action in map.actions)
                {
                    if (excludedActions.Contains(action.name) || excludedActions.Contains($"{map.name}/{action.name}"))
                        continue;

                    var row = Instantiate(rowPrefab, parent);
                    row.name = $"Rebind {map.name}/{action.name}";
                    row.Setup(action, null, hasKeyboardGroup ? keyboardBindingGroup : string.Empty, hasGamepadGroup ? gamepadBindingGroup : string.Empty);
                    row.gameObject.SetActive(true);
                }
            }

            _built = true;
        }
    }
}
