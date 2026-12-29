using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    // Static workshop pieces are built as material batches, separate for each moving assembly.
    internal sealed partial class C07Workshop
    {
        readonly List<Object> owned = new();
        readonly Dictionary<Material, Surface> parts = new();
        Material graphite, iron, steel, shadow, oxide, yellow, bulb, glass, paper, enamel;

        sealed class Surface
        {
            public readonly List<Vector3> vertices = new();
            public readonly List<Vector2> uv = new();
            public readonly List<int> indices = new();

            public void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                uv.Add(Vector2.zero);
                uv.Add(new((b-a).magnitude, 0));
                uv.Add(new(0, (c-a).magnitude));
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                float w = (b - a).magnitude, h = (d - a).magnitude;
                uv.Add(Vector2.zero); uv.Add(new(w, 0)); uv.Add(new(w, h)); uv.Add(new(0, h));
                indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
                indices.Add(i + 2); indices.Add(i + 3); indices.Add(i);
            }
        }

        Surface Part(Material m)
        {
            if (!parts.TryGetValue(m, out var surface)) parts.Add(m, surface = new Surface());
            return surface;
        }

        Transform Node(string title, Vector3 position)
        {
            var node = new GameObject(title).transform;
            node.SetParent(transform, false);
            node.position = position;
            return node;
        }

        void ContactPad(Material occlusion, Vector3 o, float width, float depth)
        {
            var sheet = Part(occlusion);
            var a = Vector3.right * (width * .5f);
            var b = Vector3.forward * (depth * .5f);
            sheet.Quad(o-a+b,o+a+b,o+a-b,o-a-b);
            int end = sheet.uv.Count;
            sheet.uv[end-3] = Vector2.right;
            sheet.uv[end-2] = Vector2.one;
            sheet.uv[end-1] = Vector2.up;
        }

        void Flush(Transform parent)
        {
            foreach (var pair in parts)
            {
                Surface p = pair.Value;
                var mesh = new Mesh { name = parent.name + " • " + pair.Key.name };
                if (p.vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(p.vertices);
                mesh.SetUVs(0, p.uv);
                mesh.SetTriangles(p.indices, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                owned.Add(mesh);
                var go = new GameObject(pair.Key.name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = pair.Key;
            }
            parts.Clear();
        }

        void Box(Material m, Vector3 centre, Vector3 size, Quaternion rotation = default)
        {
            if (rotation == default) rotation = Quaternion.identity;
            var a = rotation * Vector3.right * (.5f * size.x);
            var b = rotation * Vector3.up * (.5f * size.y);
            var c = rotation * Vector3.forward * (.5f * size.z);
            var surface = Part(m);
            for (int i = 0; i < 3; i++)
            {
                var f = centre + c;
                surface.Quad(f-a-b, f+a-b, f+a+b, f-a+b);
                f = centre - c;
                surface.Quad(f-a+b, f+a+b, f+a-b, f-a-b);
                (a,b,c) = (b,c,a);
            }
        }

        // Tangent arc strips share the footprint of the original panel, including
        // the eight spherical corner patches. The batches stay split by finish.
        void Fillet(Material m, Vector3 centre, Vector3 size, float radius, Quaternion rotation = default)
        {
            if (rotation == default) rotation = Quaternion.identity;
            float r = Mathf.Min(radius, .49f * Mathf.Min(size.x, Mathf.Min(size.y, size.z)));
            if (r <= .00001f) { Box(m, centre, size, rotation); return; }
            Vector3 h = size * .5f - Vector3.one*r;
            Vector3 u = rotation * Vector3.right, v = rotation * Vector3.up, w = rotation * Vector3.forward;
            var surface = Part(m);
            for (int axis = 0; axis < 3; ++axis)
            {
                Vector3 a = u*h[axis], b = v*h[(axis+1)%3], c = w*h[(axis+2)%3];
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 f = centre + c*k + w*(k*r);
                    surface.Quad(f-a-b*k, f+a-b*k, f+a+b*k, f-a+b*k);
                    for (int j = -1; j <= 1; j += 2)
                    {
                        var p = centre + b*j + c*k;
                        var e = a * (j*k);
                        Vector3 lo = p + v*(j*r), hi = p + w*(k*r);
                        Vector3 mid = p + (v*j + w*k)*(.70710678f*r);
                        surface.Quad(lo-e, mid-e, mid+e, lo+e);
                        surface.Quad(mid-e, hi-e, hi+e, mid+e);
                    }
                }
                (u,v,w) = (v,w,u);
            }
            for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
            for (int k = -1; k <= 1; k += 2)
            {
                var p = centre + u*(i*h.x) + v*(j*h.y) + w*(k*h.z);
                Vector3 x = u*(i*r), y = v*(j*r), z = w*(k*r);
                if (i*j*k < 0) (x,y) = (y,x);
                var xy = p + (x+y)*.70710678f;
                var yz = p + (y+z)*.70710678f;
                var zx = p + (z+x)*.70710678f;
                surface.Triangle(p+x, xy, zx);
                surface.Triangle(p+y, yz, xy);
                surface.Triangle(p+z, zx, yz);
                surface.Triangle(xy, yz, zx);
            }
        }

        void Tube(Material m, Vector3 a, Vector3 b, float radius, int count = 12, float endRadius = -1, bool caps = true)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.forward : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(axis, u);
            if (endRadius < 0) endRadius = radius;
            var surface = Part(m);
            var p = u;
            for (int i = 1; i <= count; i++)
            {
                float t = i * Mathf.PI * 2 / count;
                var q = u * Mathf.Cos(t) + v * Mathf.Sin(t);
                surface.Quad(a+p*radius, a+q*radius, b+q*endRadius, b+p*endRadius);
                if (caps)
                {
                    surface.Triangle(a, a+q*radius, a+p*radius);
                    surface.Triangle(b, b+p*endRadius, b+q*endRadius);
                }
                p = q;
            }
        }

        void Bolt(Vector3 point, float radius = .017f)
        {
            Tube(iron, point, point + Vector3.right * .006f, radius * 1.45f);
            Tube(steel, point, point + Vector3.right * .019f, radius, 6);
        }

        Material Paint(string title, int hex, float metal, float gloss, float glow = 0)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = title };
            owned.Add(m);
            m.color = (Color)new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", gloss);
            if (glow > 0)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", m.color.linear * glow);
            }
            return m;
        }

        void FinishMaterials()
        {
            graphite = Paint("Graphite • structural", 0x4a4846, .24f, .35f);
            iron = Paint("Oiled cast iron", 0x68635f, .32f, .47f);
            steel = Paint("Bare fasteners", 0xb4a892, .51f, .58f);
            var coating = Resources.Load<Texture2D>("C07Console/Enamel");
            graphite.SetTexture("_BaseMap",coating);
            iron.SetTexture("_BaseMap",coating);
            shadow = Paint("Rubber seals", 0x201e1d, .08f, .27f);
            oxide = Paint("Oxide enamel", 0x9c3021, .27f, .47f);
            yellow = Paint("Ochre floor paint", 0xcc8e34, .08f, .29f);
            enamel = Paint("Yellow enamel", 0xd79225, .28f, .46f);
            bulb = Paint("Tungsten", 0xffdfab, .05f, .44f, 2.4f);
            paper = Paint("Manila", 0xc7ad82, 0, .22f);
            glass = Paint("Wired glass", 0x6d817d, .11f, .76f);
            glass.color = new Color(.32f,.38f,.37f,.17f);
            glass.SetFloat("_Surface", 1);
            glass.SetFloat("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0);
            glass.SetOverrideTag("RenderType","Transparent");
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.SetShaderPassEnabled("ShadowCaster", false);
            glass.renderQueue = 3000;
        }

        UnityEngine.UI.Text Sign(string message, Vector3 position, float height, Color color)
        {
            var canvas = new GameObject(message, typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var node = canvas.transform;
            node.SetParent(intake,false);
            node.SetLocalPositionAndRotation(position,Quaternion.Euler(0,-90,0));
            node.localScale = Vector3.one * (height / 48f);
            var label = new GameObject("Ink",typeof(RectTransform),typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
            label.transform.SetParent(node, false);
            label.rectTransform.sizeDelta = new Vector2(720, 72);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 48;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.color = color;
            label.text = message;
            return label;
        }

        void OnDestroy()
        {
            if (shop) shop.TicketFiled -= StoreTicket;
            foreach (Object item in owned) if (item) Destroy(item);
        }
    }
}
