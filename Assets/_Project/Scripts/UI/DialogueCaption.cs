using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // The words have a fixed place from the first frame, including during pauses.
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class DialogueCaption : MaskableGraphic
    {
        readonly Text[] groups = new Text[4];
        Text speaker, pocket;
        float pause, pulse, began, lastWidth, lastScale;
        string current;
        static readonly Color Brass = new(1, .82f, .5f);
        static readonly Color Ivory = new(1, .955f, .84f);

        internal static DialogueCaption Create(Transform parent, bool inspection = false)
        {
            var obj = new GameObject("Dialogue", typeof(RectTransform), typeof(DialogueCaption));
            var line = obj.GetComponent<DialogueCaption>();
            var rect = line.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.right;
            rect.pivot = new(.5f, 0);
            rect.sizeDelta = new(0, 192);
            rect.anchoredPosition = Vector2.zero;
            line.raycastTarget = false;
            line.speaker = Words("М А С Т Е Р", 129, 17, Brass);
            line.speaker.fontStyle = FontStyle.Bold;
            for (int i = 0; i < line.groups.Length; i++)
                line.groups[i] = Words("", 67, 30, Ivory);
            if (inspection) line.pocket = Words("ЛКМ   ·   Убрать в карман", 23, 16, Ivory);
            obj.SetActive(false);
            return line;

            Text Words(string text, float height, int size, Color tint)
            {
                var label = new GameObject("Voice", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(rect, false);
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.fontSize = size;
                label.text = text;
                label.alignment = TextAnchor.MiddleCenter;
                label.rectTransform.anchoredPosition = new(0, height - rect.sizeDelta.y / 2);
                label.rectTransform.sizeDelta = new(610, 54);
                label.raycastTarget = false;
                label.color = tint;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                var shadow = label.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new(0, .018f, .016f, .89f);
                shadow.effectDistance = new(1, -2);
                return label;
            }
        }

        internal void Present(string message)
        {
            if (current != message || !gameObject.activeSelf)
            {
                current = message;
                began = Time.unscaledTime;
                int split = message.IndexOf(" · ", System.StringComparison.Ordinal);
                string name = split < 0 ? "Мастер" : message[..split];
                speaker.text = string.Join(" ", name.ToUpperInvariant().ToCharArray());
                string words = split < 0 ? message : message[(split + 3)..];
                // Keep each beat intact at a word boundary. A pause after recognition
                // has a little more space than a normal sentence.
                string[] parts = words.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
                bool longLine = words.Length > 60 && parts.Length >= 4;
                int b = longLine ? (parts.Length + 1) / 2 : (2 * parts.Length + 2) / 3;
                if (longLine)
                {
                    // Prefer a sentence break near the centre on two-line captions.
                    for (int i = Mathf.Max(2, b - 2); i <= Mathf.Min(b + 2, parts.Length - 2); i++)
                        if (parts[i - 1][^1] is '.' or '?' or '!' or '…') { b = i; break; }
                }
                int a = longLine ? (b + 1) / 2 : (parts.Length + 2) / 3;
                int c = longLine ? (parts.Length + b + 1) / 2 : parts.Length;
                string first = string.Join(" ", parts, 0, a);
                string middle = string.Join(" ", parts, a, b - a);
                string end = string.Join(" ", parts, b, c - b);
                Say(first, middle, end, first.EndsWith("..") || first.EndsWith("…") ? .54f : .32f,
                    string.Join(" ", parts, c, parts.Length - c));
            }
            Animate(Time.unscaledTime - began);
        }

        internal void Say(string first, string middle, string end, float secondBeat = .31f, string tail = "")
        {
            gameObject.SetActive(true);
            pause = secondBeat;
            groups[0].text = first;
            groups[1].text = middle;
            groups[2].text = end;
            groups[3].text = tail;
            LayoutLine();
            Animate(0);
        }

        void LayoutLine()
        {
            lastWidth = rectTransform.rect.width;
            lastScale = canvas.scaleFactor;
            const float space = 9;
            float available = Mathf.Max(1, lastWidth - 72);
            float width = Measure(0, groups.Length);
            // A visitor's longer story can use the free line below the dialogue.
            // The inspection view reserves that line for the pocket gesture.
            if (pocket == null && width > available && groups[2].text.Length > 0)
            {
                int split = groups[3].text.Length > 0 || Measure(0, 2) <= Measure(1, 3) ? 2 : 1;
                float top = Measure(0, split), bottom = Measure(split, groups.Length);
                float scale = Mathf.Clamp01(available / Mathf.Max(top, bottom));
                Row(0, split, top, scale, -29);
                Row(split, groups.Length, bottom, scale, -65);
            }
            else Row(0, groups.Length, width, Mathf.Clamp01(available / Mathf.Max(1, width)), -29);

            float Measure(int start, int stop)
            {
                float span = -space;
                for (int i = start; i < stop; i++)
                    if (groups[i].text.Length > 0) span += groups[i].preferredWidth + space;
                return span;
            }

            void Row(int start, int stop, float span, float scale, float y)
            {
                float x = -span * .5f;
                for (int i = start; i < stop; i++)
                {
                    var word = groups[i];
                    float size = word.preferredWidth;
                    word.rectTransform.anchoredPosition = new(scale * (x + size * .5f), y);
                    word.rectTransform.localScale = Vector3.one * scale;
                    x += size + space;
                }
            }
        }

        internal void Animate(float t)
        {
            if (lastWidth != rectTransform.rect.width || lastScale != canvas.scaleFactor) LayoutLine();
            if (t <= 1.6f || groups[3].color.a < 1 || pulse > 0)
            {
                color = new Color(1, 1, 1, Fade(t));
                speaker.color = Brass * color;
                groups[0].color = Ivory * new Color(1, 1, 1, Fade(t - .05f));
                groups[1].color = Ivory * new Color(1, 1, 1, Fade(t - pause));
                groups[2].color = Ivory * new Color(1, 1, 1, Fade(t - pause - .29f));
                groups[3].color = Ivory * new Color(1, 1, 1, Fade(t - pause - .58f));
                pulse = Mathf.Max(Beat(t - .17f), Beat(t - pause - .12f), Beat(t - pause - .45f));
                if (groups[3].text.Length > 0) pulse = Mathf.Max(pulse, Beat(t - pause - .73f));
                SetVerticesDirty();
            }
            if (pocket != null)
                pocket.color = new(1, .92f, .77f, RepairHUD.ShowControlHints ? .9f * Fade(t - 2.6f) : 0);

            static float Fade(float time) => Mathf.SmoothStep(0, 1, time / .225f);
            static float Beat(float time) => Mathf.SmoothStep(1, 0, Mathf.Abs(time) / .19f);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            Color ink = new(.018f, .029f, .027f, .82f * color.a);
            Draw(rect.xMin, rect.xMax, 0, 0, 54, 54, ink, ink);
            Draw(rect.xMin, rect.xMax, 54, 54, rect.height, rect.height, ink, Color.clear);
            var gold = Brass * color;
            const float y = 102;
            Draw(-144, -30, y, y - 1.5f, y, y + 1.5f, gold, gold);
            Draw(30, 144, y - 1.5f, y, y + 1.5f, y, gold, gold);
            for (int i = -6; i <= 6; i++)
            {
                float x = i * 4;
                float height = Mathf.Abs(i) switch { 0 => 9, 1 => 4, 2 => 6, 3 => 2, 4 => 3, _ => 1 };
                height *= 1 + pulse * .42f;
                Draw(x - 1, x + 1, y - height, y - height, y + height, y + height, gold, gold);
            }

            void Draw(float x0, float x1, float b0, float b1, float t0, float t1, Color bottom, Color top)
            {
                int n = mesh.currentVertCount;
                mesh.AddVert(new Vector3(x0, b0), bottom, Vector2.zero);
                mesh.AddVert(new Vector3(x0, t0), top, Vector2.zero);
                mesh.AddVert(new Vector3(x1, t1), top, Vector2.zero);
                mesh.AddVert(new Vector3(x1, b1), bottom, Vector2.zero);
                mesh.AddTriangle(n, n + 1, n + 2);
                mesh.AddTriangle(n, n + 2, n + 3);
            }
        }
    }
}
