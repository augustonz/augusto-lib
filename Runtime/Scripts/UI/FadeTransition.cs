using UnityEngine;

namespace AugustoLib.UI
{
    /// <summary>Fades a CanvasGroup.</summary>
    [AddComponentMenu("AugustoLib/UI/Transitions/Fade")]
    public sealed class FadeTransition : UITransition
    {
        [SerializeField] CanvasGroup target;

        CanvasGroup Target => target ? target : target = this.GetOrAddComponent<CanvasGroup>();

        public override void Prepare(bool show)
        {
            if (show) Target.alpha = 0f;
        }

        protected override void Apply(float t, bool show) => Target.alpha = show ? t : 1f - t;

        public override void ResetToVisible() => Target.alpha = 1f;
    }
}
