using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AugustoLib.UI
{
    /// <summary>
    /// Keeps the selected element visible in a <see cref="ScrollRect"/> when navigating with keyboard or gamepad.
    /// Add it next to the ScrollRect.
    /// </summary>
    [RequireComponent(typeof(ScrollRect))]
    [AddComponentMenu("AugustoLib/UI/Scroll To Selection")]
    public sealed class ScrollToSelection : MonoBehaviour
    {
        [SerializeField, Min(0f)] float padding = 24f;
        [Tooltip("Scroll speed in units per second. 0 = jump instantly.")]
        [SerializeField, Min(0f)] float speed = 2500f;

        ScrollRect _scroll;
        GameObject _lastSelected;
        float? _target;

        void Awake() => _scroll = GetComponent<ScrollRect>();

        void LateUpdate()
        {
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != _lastSelected)
            {
                _lastSelected = selected;
                // Only follow focus that moved by navigation; the mouse already sees what it clicks.
                _target = selected && UIManager.NavigationSelectionActive ? ComputeTarget(selected.transform as RectTransform) : null;
            }

            if (_target == null || !_scroll.content) return;

            var position = _scroll.content.anchoredPosition;
            position.y = speed <= 0f ? _target.Value : Mathf.MoveTowards(position.y, _target.Value, speed * Time.unscaledDeltaTime);
            _scroll.content.anchoredPosition = position;
            _scroll.velocity = Vector2.zero;
            if (Mathf.Approximately(position.y, _target.Value)) _target = null;
        }

        float? ComputeTarget(RectTransform item)
        {
            var content = _scroll.content;
            var viewport = _scroll.viewport ? _scroll.viewport : (RectTransform)_scroll.transform;
            if (!item || !content || !_scroll.vertical || !item.IsChildOf(content)) return null;

            var viewBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, item);
            var viewRect = viewport.rect;
            var current = content.anchoredPosition.y;
            float delta;

            if (viewBounds.max.y + padding > viewRect.yMax) delta = viewBounds.max.y + padding - viewRect.yMax;
            else if (viewBounds.min.y - padding < viewRect.yMin) delta = viewBounds.min.y - padding - viewRect.yMin;
            else return null;

            var maxScroll = Mathf.Max(0f, content.rect.height - viewRect.height);
            return Mathf.Clamp(current - delta, 0f, maxScroll);
        }
    }
}
