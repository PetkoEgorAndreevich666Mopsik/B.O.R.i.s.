using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BORis
{
    // Navigation and pointer focus share one mark, drawn behind the label.
    public sealed class MenuHighlight : BaseMeshEffect,
        ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler
    {
        bool selected, pressed;
        Button button;
        float amount;
        RectTransform moving;
        Vector2 origin;
        bool card;

        internal void Bind(RectTransform target, bool photo)
        {
            moving = target;
            button = GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            origin = moving.anchoredPosition;
            card = photo;
            graphic.raycastTarget = true;
        }

        public void OnPointerDown(PointerEventData e) => pressed = true;
        public void OnPointerUp(PointerEventData e) => pressed = false;
        public void OnSelect(BaseEventData e) => selected = true;
        public void OnDeselect(BaseEventData e) => selected = false;

        protected override void OnDisable()
        {
            base.OnDisable();
            selected = pressed = false;
            amount = 0;
            if (moving != null) moving.anchoredPosition = origin;
        }

        void Update()
        {
            float next = Mathf.MoveTowards(amount, selected ? 1f : 0f, 8f * Time.unscaledDeltaTime);
            if (next != amount) { amount = next; graphic.SetVerticesDirty(); }
            float offset = Mathf.SmoothStep(0, 1, amount);
            var palette = button.colors;
            button.targetGraphic.canvasRenderer.SetColor(pressed ? palette.pressedColor
                : Color.Lerp(palette.normalColor, palette.selectedColor, offset));
            moving.anchoredPosition = origin + (card ? Vector2.up * (offset * 7f - (pressed ? 5 : 0))
                : Vector2.right * (offset * 20f - (pressed ? 3 : 0)));
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = graphic.rectTransform.rect;
            if (amount <= 0)
            {
                // Keep the transparent hit area available to the GraphicRaycaster.
                Quad(vh, r.xMin, r.yMin, r.width, r.height, Color.clear, Color.clear);
                return;
            }
            Color amber = new(1f, .73f, .30f, amount);
            if (card)
            {
                float top = r.yMax + 21f;
                for (int i = 0; i < 4; i++)
                {
                    int dx = i % 2 == 0 ? 1 : -1, dy = i < 2 ? -1 : 1;
                    float x = dx > 0 ? r.xMin - 14 : r.xMax + 14;
                    float y = dy < 0 ? top : top - 414;
                    Quad(vh, x, y, dx * 30, dy * 3, amber, amber);
                    Quad(vh, x, y, dx * 3, dy * 30, amber, amber);
                }
                return;
            }
            Color start = new(.94f, .64f, .23f, amount * .09f);
            Quad(vh, r.xMin, r.yMin, r.width, r.height, start, new Color(start.r, start.g, start.b, 0));
            Quad(vh, r.xMin, r.yMin, 3, r.height, amber, amber);
            vh.AddVert(new Vector3(r.xMin + 17, -6), amber, Vector2.zero);
            vh.AddVert(new Vector3(r.xMin + 17, 6), amber, Vector2.zero);
            vh.AddVert(new Vector3(r.xMin + 26, 0), amber, Vector2.zero);
            vh.AddTriangle(8, 9, 10);
        }

        static void Quad(VertexHelper mesh, float x, float y, float w, float h, Color a, Color b)
        {
            int n = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x, y), a, Vector2.zero);
            mesh.AddVert(new Vector3(x, y + h), a, Vector2.zero);
            mesh.AddVert(new Vector3(x + w, y + h), b, Vector2.zero);
            mesh.AddVert(new Vector3(x + w, y), b, Vector2.zero);
            mesh.AddTriangle(n, n + 1, n + 2);
            mesh.AddTriangle(n, n + 2, n + 3);
        }
    }
}
