using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AugustoLib.UI
{
    /// <summary>
    /// Tabs: each tab is a button and a page. Switch with the buttons, or Q/E and the gamepad shoulder buttons while
    /// the owning view is on top. The selected tab's button shows its <c>selectedIndicator</c>.
    /// </summary>
    [AddComponentMenu("AugustoLib/UI/Tab Group")]
    public sealed class TabGroup : MonoBehaviour
    {
        [Serializable]
        public sealed class Tab
        {
            public Button button;
            public GameObject page;
            [Tooltip("Optional object enabled while the tab is selected (underline, highlight...).")]
            public GameObject selectedIndicator;
            [Tooltip("Optional: first element selected when the tab opens with keyboard/gamepad.")]
            public Selectable firstSelected;
        }

        [SerializeField] List<Tab> tabs = new();
        [SerializeField] int startTab;
        [SerializeField] bool rememberLastTab = true;
        [Tooltip("Optional. Defaults to Q / gamepad LB.")]
        [SerializeField] InputActionReference previousTabAction;
        [Tooltip("Optional. Defaults to E / gamepad RB.")]
        [SerializeField] InputActionReference nextTabAction;

        InputAction _previous;
        InputAction _next;
        UIView _owner;
        int _current = -1;

        public int CurrentIndex => _current;
        public int Count => tabs.Count;
        public IReadOnlyList<Tab> Tabs => tabs;

        /// <summary>Raised with the new tab index.</summary>
        public event Action<int> TabChanged;

        void Awake()
        {
            _owner = GetComponentInParent<UIView>(true);

            for (var i = 0; i < tabs.Count; i++)
            {
                var index = i;
                if (tabs[i].button) tabs[i].button.onClick.AddListener(() => Select(index));
            }

            _previous = previousTabAction ? previousTabAction.action : CreateAction("Previous Tab", "<Keyboard>/q", "<Gamepad>/leftShoulder");
            _next = nextTabAction ? nextTabAction.action : CreateAction("Next Tab", "<Keyboard>/e", "<Gamepad>/rightShoulder");
        }

        static InputAction CreateAction(string actionName, params string[] bindings)
        {
            var action = new InputAction(actionName, InputActionType.Button);
            foreach (var binding in bindings) action.AddBinding(binding);
            return action;
        }

        void OnEnable()
        {
            _previous.performed += OnPrevious;
            _next.performed += OnNext;
            _previous.Enable();
            _next.Enable();

            if (_current < 0 || !rememberLastTab) Select(Mathf.Clamp(startTab, 0, tabs.Count - 1), selectContent: false);
            else Select(_current, selectContent: false);
        }

        void OnDisable()
        {
            _previous.performed -= OnPrevious;
            _next.performed -= OnNext;
            if (!previousTabAction) _previous.Disable();
            if (!nextTabAction) _next.Disable();
        }

        void OnPrevious(InputAction.CallbackContext _) { if (CanUseShortcuts()) Step(-1); }
        void OnNext(InputAction.CallbackContext _) { if (CanUseShortcuts()) Step(1); }

        bool CanUseShortcuts()
        {
            if (Input.InputBindings.IsRebinding) return false;
            if (_owner && (!_owner.IsFocused || _owner.IsTransitioning)) return false;

            // Don't steal Q/E while typing.
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            return !(selected && (selected.GetComponent<InputField>() || selected.GetComponent<TMPro.TMP_InputField>()));
        }

        public void Step(int direction)
        {
            if (tabs.Count == 0) return;
            Select((_current + direction + tabs.Count) % tabs.Count);
        }

        public void Select(int index) => Select(index, selectContent: true);

        void Select(int index, bool selectContent)
        {
            if (index < 0 || index >= tabs.Count) return;
            var changed = index != _current;
            _current = index;

            for (var i = 0; i < tabs.Count; i++)
            {
                var active = i == index;
                if (tabs[i].page) tabs[i].page.SetActive(active);
                if (tabs[i].selectedIndicator) tabs[i].selectedIndicator.SetActive(active);
            }

            if (selectContent && UIManager.NavigationSelectionActive && EventSystem.current)
            {
                var tab = tabs[index];
                var target = tab.firstSelected ? tab.firstSelected.gameObject : FirstSelectable(tab.page);
                if (target) EventSystem.current.SetSelectedGameObject(target);
            }

            if (changed) TabChanged?.Invoke(index);
        }

        static GameObject FirstSelectable(GameObject page)
        {
            if (!page) return null;
            foreach (var selectable in page.GetComponentsInChildren<Selectable>())
                if (selectable.IsInteractable() && selectable.gameObject.activeInHierarchy)
                    return selectable.gameObject;
            return null;
        }
    }
}
