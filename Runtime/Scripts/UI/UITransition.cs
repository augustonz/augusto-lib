using UnityEngine;

namespace AugustoLib.UI
{
    /// <summary>
    /// Animates a <see cref="UIView"/> when it opens/closes. Add one or more transitions to the view's GameObject
    /// (or children); they run together, in unscaled time, and input is blocked while they play.
    /// </summary>
    public abstract class UITransition : MonoBehaviour
    {
        [SerializeField, Min(0f)] protected float duration = 0.2f;
        [SerializeField, Min(0f)] protected float delay;
        [SerializeField] protected AnimationCurve curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [Tooltip("Play only when opening / only when closing.")]
        [SerializeField] protected bool playOnShow = true;
        [SerializeField] protected bool playOnHide = true;

        public float TotalDuration => delay + duration;

        public bool PlaysFor(bool show) => show ? playOnShow : playOnHide;

        /// <summary>Called once before the transition starts.</summary>
        public abstract void Prepare(bool show);

        /// <summary>
        /// <paramref name="t"/> goes 0 → 1 over the duration. When showing, 1 is the fully visible state; when hiding,
        /// 1 is the fully hidden state.
        /// </summary>
        protected abstract void Apply(float t, bool show);

        /// <summary>Restores the visible (rest) state.</summary>
        public abstract void ResetToVisible();

        public void Evaluate(float elapsed, bool show)
        {
            var t = duration <= 0f ? 1f : Mathf.Clamp01((elapsed - delay) / duration);
            Apply(curve.Evaluate(t), show);
        }
    }
}
