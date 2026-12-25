using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // Two soft curved edges. Their feather opens with the gaze, independent of aspect ratio.
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class ArrivalEyelids : MaskableGraphic
    {
        float openness;

        public void Open(float amount)
        {
            if (amount >= 1) { gameObject.SetActive(false); return; }
            openness = amount;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            const int columns = 24;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i <= columns; i++)
                {
                    float u = (float)i / columns;
                    float edge = 2 * u - 1;
                    float gap = openness * (.77f - edge * edge * .115f);
                    float x = rect.xMin + u * rect.width;
                    int k = mesh.currentVertCount;
                    Add(.5f, 1);
                    Add(gap, 1);
                    Add(gap - .09f, .46f);
                    Add(gap - .23f, 0);
                    if (i == 0) continue;
                    for (int j = k; j < k + 3; j++)
                    {
                        mesh.AddTriangle(j - 4, j - 3, j);
                        mesh.AddTriangle(j, j - 3, j + 1);
                    }

                    void Add(float distance, float alpha)
                    {
                        float y = rect.center.y + side * rect.height * Mathf.Clamp(distance, 0, .5f);
                        mesh.AddVert(new Vector3(x, y), new Color(.023f, .012f, .006f, alpha), Vector2.zero);
                    }
                }
            }
        }
    }
}
