using UnityEngine;
using UnityEngine.EventSystems;

namespace AugustoLib
{
    /// <summary>
    /// Plays named FMOD events (from <see cref="FMODEvents"/>) for UI interactions: click/submit, hover/select.
    /// Leave a field empty to disable that sound.
    /// </summary>
    [AddComponentMenu("AugustoLib/Audio/UI Sound")]
    public sealed class UISound : MonoBehaviour, IPointerClickHandler, ISubmitHandler, IPointerEnterHandler, ISelectHandler
    {
        [SerializeField] string clickEvent = "buttonClicked";
        [SerializeField] string hoverEvent;

        public void OnPointerClick(PointerEventData eventData) => Play(clickEvent);
        public void OnSubmit(BaseEventData eventData) => Play(clickEvent);
        public void OnPointerEnter(PointerEventData eventData) => Play(hoverEvent);

        public void OnSelect(BaseEventData eventData)
        {
            // Pointer hover already plays the sound; only play for keyboard/gamepad navigation.
            if (eventData is not PointerEventData)
                Play(hoverEvent);
        }

        static void Play(string eventName)
        {
            if (string.IsNullOrEmpty(eventName) || !AudioManager.TryGetInstance(out var audio))
                return;
            if (FMODEvents.TryGetInstance(out var events) && events.Contains(eventName))
                audio.PlayOneShot(eventName);
        }
    }
}
