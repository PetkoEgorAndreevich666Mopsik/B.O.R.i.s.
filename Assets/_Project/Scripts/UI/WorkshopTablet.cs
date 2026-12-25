using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // A single piece of artwork supplies the casing, the unprinted stock, the
    // workshop masthead and Boris's portrait. The screen contents are live UI.
    public sealed class WorkshopTablet : MaskableGraphic
    {
        public static readonly Color Ink = new Color32(13, 44, 38, 255);
        public static readonly Color Accent = new Color32(147, 53, 5, 255);
        public static readonly Color Paper = new Color32(239, 227, 205, 255);
        public static readonly Color Muted = new Color32(40, 66, 59, 255);
        const float AtlasWidth = 1672, AtlasHeight = 941;
        const float ScreenLeft = 273, ScreenTop = 153, Width = 1108, Height = 628;
        static Texture2D atlas;
        static Texture2D Atlas => atlas ? atlas : atlas = Resources.Load<Texture2D>("WorkshopTablet");

        RectTransform screen;
        Canvas display;
        bool border, printed, reinforceText;
        float trim = 1f;
        public override Texture mainTexture => border ? base.mainTexture : Atlas;

        public static WorkshopTablet Mount(RectTransform screen, bool reinforceText = true)
        {
            var face = screen.GetComponent<Image>();
            if (face != null) face.color = Color.clear;
            var casing = Layer(screen, "Leather folio");
            casing.reinforceText = reinforceText;
            casing.screen = screen;
            casing.display = screen.GetComponentInParent<Canvas>(true).rootCanvas;
            casing.Fit();
            var shadow = casing.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, .018f, .02f, .5f);
            shadow.effectDistance = new Vector2(2, -8);
            return casing;
        }

        static WorkshopTablet Layer(RectTransform parent, string name)
        {
            var layer = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<WorkshopTablet>();
            layer.raycastTarget = false;
            var rect = layer.rectTransform;
            rect.SetParent(parent, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return layer;
        }

        // Fit the whole object, including the photo above and the stylus below
        // the screen. Use canvas units so Expand and Match Width agree at 21:9.
        protected override void OnEnable()
        {
            base.OnEnable();
            if (!screen) return;
            // The scaler can change even if the fixed inner screen doesn't resize.
            Canvas.preWillRenderCanvases += Fit;
            Fit();
            if (printed || !reinforceText) return;
            printed = true;
            // A second ink pass keeps the small strokes visible over light stock
            // when the dynamic font is rasterized at the Game view scale.
            foreach (var label in screen.GetComponentsInChildren<Text>(true))
            {
                if (label.fontStyle == FontStyle.Normal) label.fontStyle = FontStyle.Bold;
                var ink = label.gameObject.AddComponent<Shadow>();
                ink.effectDistance = new Vector2(.32f, -.1f);
                ink.effectColor = new Color(.03f, .08f, .065f, .81f);
            }
        }

        protected override void OnDisable()
        {
            Canvas.preWillRenderCanvases -= Fit;
            base.OnDisable();
        }

        void Fit()
        {
            if (screen == null || display == null) return;
            var size = ((RectTransform)display.transform).rect.size;
            if (display.renderMode == RenderMode.ScreenSpaceCamera && display.worldCamera != null)
            {
                var pixels = display.worldCamera.pixelRect;
                if (pixels.width > 0) size.y = size.x * pixels.height / pixels.width;
            }
            // The folio and the pen take up a third of the height. Thin the
            // casing around the paper so print and buttons grow together.
            float next = Mathf.Lerp(1f, .6f, GameplaySettings.DocumentZoom);
            if (!Mathf.Approximately(trim, next))
            {
                trim = next;
                SetVerticesDirty();
            }
            float scale = Mathf.Min(1f, GameplaySettings.UiScale * .01f) * Mathf.Min(
                size.x / (screen.rect.width * (1f + .24f * trim)),
                size.y / (screen.rect.height * (1f + .51f * trim)));
            if (scale > 0 && !Mathf.Approximately(screen.localScale.x, scale))
                screen.localScale = Vector3.one * scale;
        }

        public static void StatusBar(RectTransform screen)
        {
            var bar = Art(screen, "C-07", 310, 170, 1353, 236);
            bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.up;
            bar.anchoredPosition = new Vector2(35, -16);
            bar.sizeDelta = new Vector2(screen.rect.width - 70, 63);
        }

        internal static RectTransform Portrait(RectTransform screen) =>
            Art(screen, "Boris portrait", 398, 416, 672, 632);

        static RectTransform Art(RectTransform parent, string name, float left, float top, float right, float bottom)
        {
            var icon = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            icon.transform.SetParent(parent, false);
            icon.raycastTarget = false;
            icon.texture = Atlas;
            icon.uvRect = new Rect(left / AtlasWidth, 1 - bottom / AtlasHeight,
                (right - left) / AtlasWidth, (bottom - top) / AtlasHeight);
            return icon.rectTransform;
        }

        public static void ButtonFrame(Button button)
        {
            var graphic = button.targetGraphic;
            graphic.color = Color.white;
            var colors = button.colors;
            colors.normalColor = Color.clear;
            colors.highlightedColor = colors.selectedColor = new Color(.9f, .52f, .14f, .17f);
            colors.pressedColor = new Color(.88f, .45f, .08f, .31f);
            colors.fadeDuration = .08f;
            button.colors = colors;
            Outline((RectTransform)button.transform);
        }

        internal static void Outline(RectTransform box)
        {
            var ring = Layer(box, "Printed border");
            ring.border = true;
            ring.color = Accent;
        }

        // Horizontal sections of the silhouette in the source atlas (y, left, right).
        // The protruding bookmark and index tabs don't mask out the room behind.
        static readonly Vector3[] Sections =
        {
            new(2, 401, 404), new(9, 372, 438), new(37, 272, 444), new(53, 259, 447),
            new(65, 262, 450), new(65, 247, 450), new(69, 221, 451), new(76, 206, 452),
            new(84, 197, 454), new(84, 197, 1374), new(87, 195, 1402), new(94, 190, 1423),
            new(108, 185, 1441), new(121, 182, 1451), new(132, 180, 1456), new(135, 170, 1457),
            new(142, 166, 1459), new(155, 165, 1461), new(168, 165, 1462),
            new(246, 162, 1463), new(248, 162, 1469), new(252, 162, 1475), new(261, 162, 1479),
            new(290, 162, 1479), new(298, 174, 1479), new(321, 174, 1479), new(332, 174, 1473),
            new(336, 174, 1463), new(375, 174, 1463), new(377, 174, 1473), new(386, 174, 1479),
            new(454, 174, 1479), new(463, 174, 1473), new(467, 174, 1463),
            new(502, 174, 1463), new(505, 174, 1474), new(516, 174, 1479),
            new(583, 174, 1479), new(594, 174, 1472), new(599, 174, 1463), new(766, 174, 1463),
            new(834, 176, 1462), new(854, 180, 1458), new(872, 189, 1450), new(886, 200, 1439),
            new(897, 214, 1425), new(906, 235, 1404), new(912, 266, 1378)
        };

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var area = rectTransform.rect;
            if (border)
            {
                DrawBorder(mesh, area);
                return;
            }

            // Keep the paper in its original coordinate system so the masthead
            // and hit targets align at every zoom. Only inset the outer strips.
            float Inset(float value, float min, float max) => Mathf.Lerp(Mathf.Clamp(value, min, max), value, trim);
            // The lighthouse photo sticks out of the top seam. Scale it uniformly
            // and let the plain spine to its right absorb the extra width.
            float Horizontal(float x, float y) => y < 155 && x > 308 && x <= 468
                ? Mathf.Lerp(308, x, Mathf.Lerp(trim, 1f, Mathf.InverseLerp(132, 155, y)))
                : Inset(x, 308, 1356);
            void Point(float x, float y, float u, float v) => mesh.AddVert(new Vector3(
                area.xMin + area.width * (Horizontal(x, y) - ScreenLeft) / Width,
                area.yMax - area.height * (Inset(y, 168, 766) - ScreenTop) / Height), color, new Vector2(u / AtlasWidth, 1 - v / AtlasHeight));
            void Strip(float top, float bottom, float l1, float r1, float l2, float r2)
            {
                Point(l1, top, l1, top);
                Point(r1, top, r1, top);
                Point(r2, bottom, r2, bottom);
                Point(l2, bottom, l2, bottom);
                Quad(mesh);
            }
            for (int i = 1; i < Sections.Length; i++)
            {
                var a = Sections[i - 1];
                var b = Sections[i];
                if (a.x == b.x) continue;
                if (a.z <= 1356)
                    Strip(a.x, b.x, a.y, a.z, b.y, b.z);
                else
                {
                    Strip(a.x, b.x, a.y, 308, b.y, 308);
                    if (a.x < 155)
                    {
                        Strip(a.x, b.x, 308, 468, 308, 468);
                        Strip(a.x, b.x, 468, 1356, 468, 1356);
                    }
                    else if (a.x < 168 || a.x >= 766)
                        Strip(a.x, b.x, 308, 1356, 308, 1356);
                    Strip(a.x, b.x, 1356, a.z, 1356, b.z);
                }
            }
            // Only the blank paper between the notes and the button is sampled.
            const int rows = 6;
            for (int i = 0; i < rows; i++)
            {
                float y = 168 + 598f * i / rows, next = 168 + 598f * (i + 1) / rows;
                float v = i % 2 == 0 ? 548 : 639;
                Point(308, y, 798, v);
                Point(1356, y, 1348, v);
                Point(1356, next, 1348, 1187 - v);
                Point(308, next, 798, 1187 - v);
                Quad(mesh);
            }
        }

        void DrawBorder(VertexHelper mesh, Rect area)
        {
            const float radius = 10f, thickness = 3f;
            for (int i = 0; i < 4; i++)
            {
                var centre = new Vector2(i == 0 || i == 3 ? area.xMax - radius : area.xMin + radius,
                    i < 2 ? area.yMin + radius : area.yMax - radius);
                for (int j = 0; j <= 6; j++)
                {
                    float angle = -(i + j / 6f) * Mathf.PI / 2;
                    var unit = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    mesh.AddVert(centre + radius * unit, color, Vector2.zero);
                    mesh.AddVert(centre + (radius - thickness) * unit, color, Vector2.zero);
                }
            }
            for (int i = 0; i < mesh.currentVertCount; i += 2)
            {
                int next = (i + 2) % mesh.currentVertCount;
                mesh.AddTriangle(i, next, i + 1);
                mesh.AddTriangle(i + 1, next, next + 1);
            }
        }

        static void Quad(VertexHelper mesh)
        {
            int i = mesh.currentVertCount - 4;
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
