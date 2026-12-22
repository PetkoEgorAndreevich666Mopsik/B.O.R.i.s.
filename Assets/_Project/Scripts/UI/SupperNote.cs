using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // A keepsake on the bench. The epilogue owns input, pause and dialogue.
    internal sealed class SupperNote : MenuPage
    {
        static readonly Color Sea = new Color32(25, 82, 91, 255);
        static readonly Color Rust = new Color32(158, 58, 36, 255);
        static readonly Color Paper = new Color32(255, 243, 213, 255);
        RectTransform page;
        CanvasGroup group;
        Font letter;
        Texture2D postage;
        float opened;

        internal static SupperNote Create(WorkshopSession session)
        {
            var root = new GameObject("SupperNoteCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(CanvasGroup));
            root.SetActive(false);
            root.transform.SetParent(session.transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15000;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var note = root.AddComponent<SupperNote>();
            note.Compose(session.MiraStickerKept);
            return note;
        }

        void Compose(bool sticker)
        {
            letter = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Cambria", "Times New Roman" }, 42);
            group = GetComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            var shade = Box(transform, "Shade", 0, 0, 0, 0, new Color(.018f, .065f, .075f, .72f));
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            page = Frame(transform, "Postcard", 0, 0, 844, 576);
            Center(page);
            Fit(page);
            Box(page, "Shadow", 7, 12, 844, 514, new Color(0, .03f, .04f, .33f));
            Box(page, "Edge", 0, 4, 844, 514, new Color32(185, 158, 116, 255));
            Box(page, "Paper", 0, 0, 844, 514, Paper);
            Box(page, "Top", 18, 17, 808, 5, new Color32(221, 91, 62, 255));
            Box(page, "Bottom", 18, 492, 808, 5, Sea);
            for (int i = 0; i < 3; ++i)
                Box(page, "Stripe", 55 + 12 * i, 57, 7, 15, Rust).transform.localRotation = Quaternion.Euler(0, 0, -28);
            Label(page, "Address", "С Т А Р Ы Й   П Р И Ч А Л     /     C - 0 7", 102, 46, 440, 38, 17, Rust, true);
            Signature("NoteTitle", "Мастеру и Борису", 50, 79, 560, 74, 48, Ink);
            var stamp = Frame(page, "Yellow sail", 586, 37, 210, 124).gameObject.AddComponent<RawImage>();
            stamp.texture = postage = PrintStamp();
            stamp.raycastTarget = false;
            stamp.transform.localRotation = Quaternion.Euler(0, 0, -5);

            void Message(string client, float y, string message, Color ink)
            {
                Box(page, "Rule", 54, y - 18, 736, 1, new Color(.15f, .32f, .31f, .22f));
                Signature(client, client, 53, y, 132, 46, 29, ink);
                var words = Label(page, client + " · текст", message, 192, y - 5, 610, 77, 25, Ink);
                words.lineSpacing = 1.08f;
            }
            Message("Мира", 191, sticker
                ? "Спасибо, что сберегли мой кораблик.\nЗавтра мы опять вместе на смену!"
                : "Спасибо за чистку! Я больше не чихаю.\nДаже на складе!", Sea);
            Message("Боб", 296, "Спасибо за руку! Я нёс ваш чай\nна полном ходу. Ни капли мимо.", Rust);
            Message("Жужа", 401, "Спасибо за щётки! Дорожку до парома\nя вам уже подмела. Дважды.", Sea);
            Label(page, "ReturnNote", "ЛКМ или Esc   Положить записку", 0, 532, 844, 44, 21, Cream,
                false, TextAnchor.MiddleCenter);
        }

        void Signature(string id, string value, int x, float y, int width, int height, int size, Color ink)
        {
            var text = Label(page, id, value, x, y, width, height, size, ink);
            if (letter) text.font = letter;
            text.fontStyle = FontStyle.Italic;
        }

        // Perforated stamp and postal cancellation in the colours of Mira's sailboat.
        static Texture2D PrintStamp()
        {
            const int w = 420, h = 248;
            var result = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w * h];
            Color32 cream = new(255, 251, 235, 255), sky = Sea, sail = new(255, 205, 49, 255);
            Color32 hull = new(255, 151, 37, 255), flag = new(252, 92, 66, 255), wave = new(113, 208, 190, 255);
            for (int y = 0; y < h; y++)
            for (int i = 0; i < w; i++)
            {
                int x = i - 180;
                Color32 color = default;
                int dx = x % 20 - 10, dy = y % 20 - 10;
                int u = Mathf.Min(x, 239 - x), v = Mathf.Min(y, 239 - y);
                if (u >= 0 && v >= 0 && u*u + dy*dy > 29 && v*v + dx*dx > 29)
                {
                    color = sky;
                    if (u < 15 || v < 15) color = cream;
                    else if (x >= 115 && x <= 120 && y >= 88 && y < 209) color = cream;
                    else if (y >= 188 && y < 208 && x > 120 && x < 164 - 2 * Mathf.Abs(y - 198)) color = flag;
                    else if (y >= 95 && y < 171 && x < 106 && x > 40 + (y - 95) * .83f) color = cream;
                    else if (y >= 95 && y < 190 && x > 130 && x < 201 - (y - 95) * .75f) color = sail;
                    else if (y >= 52 && y <= 85 && Mathf.Abs(x - 120) < 52 + (y - 52)) color = hull;
                    else if (Mathf.Abs(y - 39 - 4 * Mathf.Sin(x * .12f)) < 4) color = wave;
                }
                if (i < 231)
                {
                    float line = (y - 65 + 7 * Mathf.Sin(i * .072f)) / 22;
                    if (line > -.1f && line < 3.1f && Mathf.Abs(line - Mathf.Round(line)) < .09f)
                        color = new Color32(62, 81, 75, 143);
                }
                pixels[i + y * w] = color;
            }
            result.SetPixels32(pixels);
            result.Apply(true, true);
            return result;
        }

        void OnEnable()
        {
            opened = Time.time;
            Update();
        }

        void Update()
        {
            float t = Mathf.SmoothStep(0, 1, (Time.time - opened) / .24f);
            group.alpha = t;
            page.anchoredPosition = Vector2.down * (74 * (1 - t));
            page.localRotation = Quaternion.Euler(0, 0, -4 * (1 - t));
        }

        protected override void OnDestroy()
        {
            if (postage) Destroy(postage);
            if (letter) Destroy(letter);
            base.OnDestroy();
        }
    }
}
