using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DearOcean
{
    // WebGL only: edits the InputField through an HTML text box laid over it, so Korean IME typing works.
    // Elsewhere it does nothing and the InputField works as usual.
    public sealed class WebTextInput : MonoBehaviour, ISelectHandler
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int DO_OpenTextInput(string value, int multiline, int maxLength, float x, float y, float w, float h, float fontSize);
        [DllImport("__Internal")] static extern string DO_TextInputValue(int id);
        [DllImport("__Internal")] static extern int DO_TextInputOpen(int id);
        [DllImport("__Internal")] static extern void DO_CloseTextInput(int id);

        InputField field;
        int id;
        string last;

        void Awake() => field = GetComponent<InputField>();

        public void OnSelect(BaseEventData e)
        {
            if (id != 0) return;
            var corners = new Vector3[4];
            ((RectTransform)transform).GetWorldCorners(corners); // screen-space overlay canvas: world units are pixels
            float scale = field.textComponent.canvas.scaleFactor;
            id = DO_OpenTextInput(field.text, field.lineType == InputField.LineType.SingleLine ? 0 : 1, field.characterLimit,
                corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y, field.textComponent.fontSize * scale);
            last = field.text;
        }

        void Update()
        {
            if (id == 0) return;
            if (field.isFocused) field.DeactivateInputField(); // the HTML box owns typing; avoid double input
            var value = DO_TextInputValue(id);
            if (value != last)
            {
                last = value;
                field.text = value;
            }
            if (DO_TextInputOpen(id) == 0)
            {
                id = 0;
                if (EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject) EventSystem.current.SetSelectedGameObject(null);
            }
        }

        void OnDisable()
        {
            if (id == 0) return;
            field.text = DO_TextInputValue(id);
            DO_CloseTextInput(id);
            id = 0;
        }
#else
        public void OnSelect(BaseEventData e) { }
#endif
    }

    public static class WebPlatform
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void DO_SyncFs();

        // Let keystrokes reach the HTML text box; the game still gets keys while the canvas has focus.
        public static void Init() => WebGLInput.captureAllKeyboardInput = false;
        public static void FlushSaves() => DO_SyncFs();
#else
        public static void Init() { }
        public static void FlushSaves() { }
#endif
    }
}
