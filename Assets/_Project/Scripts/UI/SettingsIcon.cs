using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // Thin, two-unit strokes to match the workshop mark and the active tab rule.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SettingsIcon : MaskableGraphic
    {
        internal int tab;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            void Line(Vector2 a, Vector2 b, float width = 2)
            {
                Vector2 n = Vector2.Perpendicular(b - a).normalized * (width / 2);
                int i = vh.currentVertCount;
                vh.AddVert(a + n, color, Vector2.zero);
                vh.AddVert(b + n, color, Vector2.zero);
                vh.AddVert(b - n, color, Vector2.zero);
                vh.AddVert(a - n, color, Vector2.zero);
                vh.AddTriangle(i, i + 1, i + 2);
                vh.AddTriangle(i, i + 2, i + 3);
            }
            void Arc(float x, float y, float radius, float start, float end)
            {
                Vector2 At(float angle) => new(x + radius * Mathf.Cos(angle), y + radius * Mathf.Sin(angle));
                for (int i = 0; i < 12; i++)
                    Line(At(Mathf.Lerp(start, end, i / 12f)), At(Mathf.Lerp(start, end, (i + 1) / 12f)));
            }
            if (tab == 0)
            {
                Line(new(-11, 9), new(11, 9));
                Line(new(11, 10), new(11, -5));
                Line(new(11, -5), new(-11, -5));
                Line(new(-11, -5), new(-11, 10));
                Line(new(0, -5), new(0, -10));
                Line(new(-5, -10), new(5, -10));
            }
            else if (tab == 1)
            {
                Line(new(-10, -4), new(-10, 4), 6);
                Line(new(-5, -6), new(-5, 6), 5);
                Line(new(-2, -9), new(-2, 9), 3);
                Arc(-2, 0, 7, -.84f, .84f);
                Arc(-2, 0, 12, -.87f, .87f);
            }
            else
            {
                Arc(0, 4, 7, 0, Mathf.PI);
                Arc(0, -4, 7, Mathf.PI, 2 * Mathf.PI);
                Line(new(-7, 4), new(-7, -4));
                Line(new(7, 4), new(7, -4));
                Line(new(0, 7), new(0, 2));
            }
        }
    }
}
