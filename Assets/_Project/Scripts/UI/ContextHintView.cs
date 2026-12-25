using UnityEngine;

namespace BORis
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ContextHintView : MonoBehaviour
    {
        [SerializeField] UnityEngine.UI.Text label;
        [SerializeField] UnityEngine.UI.Image progress;
        RectTransform panel, canvas;
        CanvasGroup group;
        Transform target;
        float targetSince, lastWidth, lastScale;
        bool visible;
        string previousText;
        DialogueCaption dialogue;

        void Awake()
        {
            panel = (RectTransform)transform;
            canvas = (RectTransform)GetComponentInParent<Canvas>().transform;
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = group.interactable = false;
            // A fractional HUD scale can round down the last line of an auto-sized hint.
            // Width still controls wrapping, and the panel follows preferredHeight.
            label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        public void Present(string message, Transform nextTarget = null,
            float amount = -1f, bool immediate = false, bool bottom = false, bool atBench = false,
            bool clearDriveStand = false)
        {
            if (string.IsNullOrEmpty(message)) { Hide(); return; }
            if (dialogue != null) dialogue.gameObject.SetActive(false);
            if (target != nextTarget)
            {
                target = nextTarget;
                targetSince = Time.time;
                group.alpha = 0f;
            }
            bool meter = amount >= 0f;
            float maxWidth = atBench ? Mathf.Clamp(canvas.rect.width * .36f - 70f, 200f, 360f) : 380f;
            float scale = label.canvas.scaleFactor;
            if (message != previousText || progress.gameObject.activeSelf != meter || maxWidth != lastWidth || scale != lastScale)
            {
                previousText = message;
                lastScale = scale;
                lastWidth = maxWidth;
                label.text = message;
                // Fractional canvas scales can round a short final word or percentage onto a second line.
                float padding = atBench ? label.fontSize : Mathf.Ceil(label.preferredWidth * .08f) + 10f;
                float width = Mathf.Clamp(Mathf.Ceil(label.preferredWidth) + 36f + padding, 112f, maxWidth);
                label.rectTransform.sizeDelta = new Vector2(width - 32f, 120f);
                float height = Mathf.Max(label.fontSize + 4f, Mathf.Ceil(label.preferredHeight) + 3f);
                label.rectTransform.sizeDelta = new Vector2(width - 32f, height);
                panel.sizeDelta = new Vector2(width, height + (meter ? 38f : 24f));
            }
            progress.gameObject.SetActive(meter);
            progress.fillAmount = Mathf.Clamp01(amount);

            // Anchor gestures beside the tool dock. Only the text changes when the pointer
            // crosses parts. The hint never follows the cursor across the work surface.
            Vector2 size = panel.sizeDelta;
            panel.anchorMin = panel.anchorMax = clearDriveStand ? Vector2.up :
                atBench ? Vector2.zero : bottom ? new Vector2(.5f, 0) : Vector2.one * .5f;
            panel.anchoredPosition = clearDriveStand ? new Vector2(18, -18) : atBench ? new Vector2(100, 18 + size.y)
                : new Vector2(-size.x * .5f, bottom ? 42f + size.y : -42f);
            visible = immediate || target == null || Time.time - targetSince >= .12f;
        }

        public void PresentSpeech(string message)
        {
            if (string.IsNullOrEmpty(message)) { Hide(); return; }
            if (dialogue == null) dialogue = DialogueCaption.Create(canvas);
            if (!dialogue.gameObject.activeSelf)
            {
                Hide();
                group.alpha = 0;
            }
            dialogue.Present(message);
        }

        public void Hide(bool immediate = false)
        {
            if (immediate && group) group.alpha = 0;
            if (dialogue != null) dialogue.gameObject.SetActive(false);
            visible = false;
            target = null;
            targetSince = 0;
            if (label != null) label.text = "";
            previousText = null;
            if (progress != null) progress.gameObject.SetActive(false);
        }

        void LateUpdate() => group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f,
            Time.deltaTime / .1f);
    }
}
