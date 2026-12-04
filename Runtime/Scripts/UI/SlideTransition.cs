using UnityEngine;

namespace AugustoLib.UI
{
    /// <summary>Slides a RectTransform in from / out to an offset.</summary>
    [AddComponentMenu("AugustoLib/UI/Transitions/Slide")]
    public sealed class SlideTransition : UITransition
    {
        [SerializeField] RectTransform target;
        [Tooltip("Offset (in canvas units) of the hidden position relative to the rest position.")]
        [SerializeField] Vector2 hiddenOffset = new(0f, -60f);

        Vector2 _restPosition;
        bool _captured;

        RectTransform Target => target ? target : target = (RectTransform)transform;

        public override void Prepare(bool show)
        {
            if (!_captured)
            {
                _restPosition = Target.anchoredPosition;
                _captured = true;
            }

            if (show) Target.anchoredPosition = _restPosition + hiddenOffset;
        }

        protected override void Apply(float t, bool show)
        {
            var hidden = _restPosition + hiddenOffset;
            Target.anchoredPosition = show ? Vector2.LerpUnclamped(hidden, _restPosition, t) : Vector2.LerpUnclamped(_restPosition, hidden, t);
        }

        public override void ResetToVisible()
        {
            if (_captured) Target.anchoredPosition = _restPosition;
        }
    }
}
