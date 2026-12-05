using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DearOcean
{
    // The game's text field. On WebGL the HTML box (WebTextInput) does the typing, so the field itself never activates
    // there: on a phone that opened Unity's own keyboard bar at the bottom of the screen, which took the focus from the
    // box and closed both at once (2026-12-05).
    public sealed class WebInputField : InputField
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        public override bool shouldActivateOnSelect { get => false; set { } }
        public override void OnPointerClick(PointerEventData eventData) { }

        // On a phone InputField takes a touch only as it lifts; select (and so open the box) as the finger goes down, so
        // the box can take the focus inside the lift, the only time a phone opens its keyboard.
        public override void OnPointerDown(PointerEventData eventData)
        {
            if (IsInteractable()) EventSystem.current.SetSelectedGameObject(gameObject, eventData);
            base.OnPointerDown(eventData);
        }
#endif
    }
}
