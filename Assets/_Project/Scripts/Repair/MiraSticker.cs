using UnityEngine;

namespace BORis
{
    // Local XY lies on the shoulder cap. The free corner is the upper right.
    public sealed class MiraSticker : MonoBehaviour
    {
        const float Size = .116f;
        const float TouchArea = .144f;
        const int Segments = 12;
        const int Side = Segments + 1;
        readonly Vector3[] points = new Vector3[Side * Side];
        Mesh sheet;
        Mesh backing;
        Material adhesive;
        MeshRenderer crease;
        Material paper;
        Texture2D ink;
        float bend;
        public bool Lifted { get; private set; }

        internal void Build()
        {
            var uv = new Vector2[points.Length];
            var faces = new int[Segments * Segments * 6];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                {
                    int i = y * Side + x;
                    uv[i] = new Vector2(x, y) / Segments;
                    if (x == Segments || y == Segments) continue;
                    int k = 6 * (y * Segments + x);
                    faces[k] = i;
                    faces[k + 1] = faces[k + 4] = i + Side;
                    faces[k + 2] = faces[k + 3] = i + 1;
                    faces[k + 5] = i + Side + 1;
                }
            sheet = new Mesh { name = "Ferry sticker" };
            Fold();
            sheet.uv = uv;
            sheet.triangles = faces;
            sheet.RecalculateNormals();
            gameObject.AddComponent<MeshFilter>().sharedMesh = sheet;
            ink = PrintBoat();
            paper = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            paper.SetTexture("_BaseMap", ink);
            paper.SetFloat("_Smoothness", .33f);
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = paper;
            // The fit model has a painted boat on its badge. Mask the old print
            // where the paper lifts, leaving a shaded patch of the mounting pad.
            backing = Instantiate(sheet);
            var under = new GameObject("Under the fold");
            under.transform.SetParent(transform, false);
            under.transform.localPosition = Vector3.forward * .0006f;
            under.AddComponent<MeshFilter>().sharedMesh = backing;
            adhesive = new Material(paper.shader) { color = new Color(.24f, .19f, .115f) };
            crease = under.AddComponent<MeshRenderer>();
            crease.sharedMaterial = adhesive;
            crease.enabled = false;
            gameObject.AddComponent<BoxCollider>().size = new Vector3(TouchArea, TouchArea, .004f);
        }

        internal void Brush(Vector3 from, Vector3 to)
        {
            if (Lifted) return;
            Vector3 a = transform.InverseTransformPoint(from);
            Vector3 b = transform.InverseTransformPoint(to);
            // Catch the lip only when sweeping inwards across the crease.
            float start = a.x + a.y;
            float end = b.x + b.y;
            const float edge = Size * .54f;
            if (start >= edge && end < edge) SetLifted(true);
        }

        internal void SetLifted(bool lifted, bool restore = false)
        {
            Lifted = lifted;
            if (restore)
            {
                bend = lifted ? 1 : 0;
                Fold();
            }
            else WorkshopAudio.Play(lifted ? WorkshopSound.StickerLift : WorkshopSound.StickerPress,
                lifted ? .27f : .3f, transform.position);
        }

        void Update()
        {
            float target = Lifted ? 1 : 0;
            if (bend == target) return;
            bend = Mathf.MoveTowards(bend, target, Time.deltaTime * 7f);
            Fold();
        }

        void Fold()
        {
            if (crease) crease.enabled = bend > .001f;
            for (int y = 0; y < Side; ++y)
                for (int x = 0; x < Side; ++x)
                {
                    var p = new Vector2(x, y) / Segments - Vector2.one * .5f;
                    Vector2 inner = new(Mathf.Clamp(p.x, -.38f, .38f), Mathf.Clamp(p.y, -.38f, .38f));
                    p = inner + Vector2.ClampMagnitude(p - inner, .12f);
                    float flap = Mathf.Max(0, (p.x + p.y - .54f) * .5f);
                    p -= Vector2.one * (flap * bend * .8f);
                    points[y * Side + x] = new Vector3(p.x, p.y, -flap * bend * 1.3f) * Size;
                }
            sheet.vertices = points;
            sheet.RecalculateNormals();
            sheet.RecalculateBounds();
        }

        static Texture2D PrintBoat()
        {
            const int resolution = 128;
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, true)
                { name = "Yellow sailboat", wrapMode = TextureWrapMode.Clamp };
            Color32 ivory = new(255, 242, 206, 255), sea = new(27, 90, 109, 255);
            Color32 sun = new(255, 205, 49, 255), hull = new(252, 152, 36, 255);
            Color32 flag = new(255, 98, 68, 255), foam = new(112, 213, 198, 255);
            var pixels = new Color32[resolution * resolution];
            for (int y = 0; y < resolution; ++y)
                for (int x = 0; x < resolution; ++x)
                {
                    Color32 color = sea;
                    if (x < 7 || x > 120 || y < 7 || y > 120) color = ivory;
                    else if (x is >= 60 and <= 63 && y is >= 46 and <= 109) color = ivory;
                    else if (y is >= 100 and <= 109 && x > 63 && x < 85 - 2 * Mathf.Abs(y - 104)) color = flag;
                    else if (y is >= 50 and <= 93 && x < 55 && x > 19 + (y - 50) * .8f) color = ivory;
                    else if (y is >= 50 and <= 99 && x > 68 && x < 107 - (y - 50) * .78f) color = sun;
                    else if (y is >= 25 and <= 44 && Mathf.Abs(x - 64) < 27 + (y - 25)) color = hull;
                    else if (Mathf.Abs(y - 19 - 2 * Mathf.Sin(.2f * x)) < 2.5f) color = foam;
                    pixels[y * resolution + x] = color;
                }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        void OnDestroy()
        {
            if (paper != null) Destroy(paper);
            if (backing != null) Destroy(backing);
            if (adhesive != null) Destroy(adhesive);
            if (ink != null) Destroy(ink);
            if (sheet != null) Destroy(sheet);
        }
    }
}
