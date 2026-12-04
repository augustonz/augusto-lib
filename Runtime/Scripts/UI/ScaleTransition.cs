using UnityEngine;

namespace AugustoLib.UI
{
    /// <summary>Scales a RectTransform from/to <see cref="hiddenScale"/>.</summary>
    [AddComponentMenu("AugustoLib/UI/Transitions/Scale")]
    public sealed class ScaleTransition : UITransition
    {
        [SerializeField] RectTransform target;
        [SerializeField] Vector3 hiddenScale = new(0.9f, 0.9f, 1f);

        Vector3 _restScale = Vector3.one;
        bool _captured;

        RectTransform Target => target ? target : target = (RectTransform)transform;

        public override void Prepare(bool show)
        {
            if (!_captured)
            {
                _restScale = Target.localScale;
                _captured = true;
            }

            if (show) Target.localScale = Vector3.Scale(_restScale, hiddenScale);
        }

        protected override void Apply(float t, bool show)
        {
            var hidden = Vector3.Scale(_restScale, hiddenScale);
            Target.localScale = show ? Vector3.LerpUnclamped(hidden, _restScale, t) : Vector3.LerpUnclamped(_restScale, hidden, t);
        }

        public override void ResetToVisible()
        {
            if (_captured) Target.localScale = _restScale;
        }
    }
}
