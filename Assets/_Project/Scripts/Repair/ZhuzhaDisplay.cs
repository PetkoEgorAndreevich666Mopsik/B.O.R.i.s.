using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BORis
{
    /// <summary>Materials and contact fixtures shared by the workbench and fitting room.</summary>
    public sealed class ZhuzhaDisplay : IDisposable
    {
        readonly Scene scene;
        readonly Dictionary<string, Material> materials = new();
        readonly Texture2D contact;
        readonly Transform shade;
        readonly Transform[] pads = new Transform[2];

        readonly MeshRenderer[] parts;
        readonly MeshPicker picker = new();

        public ZhuzhaDisplay(Transform root)
        {
            scene = root.gameObject.scene;
            parts = root.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var part in parts)
                part.sharedMaterials = part.sharedMaterials.Select(m => Surface(m.name, m.color)).ToArray();

            // The folded handle rests between two rubber rails when the brushes face up.
            var rubber = Surface("Support", new Color(.12f,.21f,.21f));
            for (int i = 0; i < 2; i++)
            {
                pads[i] = Prop(PrimitiveType.Cube, "Ложемент", rubber);
                pads[i].localScale = new Vector3(.058f, .068f, .29f);
            }
            // The workshop has no baked contact shadow for the moving model.
            contact = new Texture2D(128, 128, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var ink = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.HideAndDontSave };
            materials.Add("Contact", ink);
            Transparent(ink);
            ink.SetTexture("_BaseMap", contact);
            for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                float u = Mathf.Abs(x - 63.5f) / 128, v = (y - 63.5f) / 128;
                float body = .68f * Mathf.Pow(Mathf.Clamp01(1 - 5*u*u - 4*v*v), 2);
                float wheel = .6f * Mathf.Exp(-300 * Mathf.Pow(u - .22f, 2) - 85 * Mathf.Pow(v - .114f, 2));
                float brush = .48f * Mathf.Clamp01(1 - 43 * (Mathf.Pow(u - .15f, 2) + Mathf.Pow(v + .21f, 2)));
                contact.SetPixel(x, y, new Color(.035f, .02f, .01f, body + wheel + brush));
            }
            contact.Apply(false, true);
            shade = Prop(PrimitiveType.Quad, "Тень контакта", ink);
            Ground(root.position, Quaternion.identity, false);
        }

        public void Ground(Vector3 floor, Quaternion rotation, bool inverted)
        {
            for (int i = 0; i < pads.Length; i++)
            {
                pads[i].gameObject.SetActive(inverted);
                if (inverted)
                    pads[i].SetPositionAndRotation(floor + rotation * new Vector3(i == 0 ? -.173f : .173f, .034f, -.012f), rotation);
            }
            shade.gameObject.SetActive(true);
            shade.localScale = inverted ? new Vector3(.75f, .76f, 1) : Vector3.one;
            shade.SetPositionAndRotation(floor + Vector3.up * .003f, rotation * Quaternion.Euler(90, 0, 0));
        }

        public void Hide()
        {
            foreach (var pad in pads) if (pad) pad.gameObject.SetActive(false);
            if (shade) shade.gameObject.SetActive(false);
        }

        Transform Prop(PrimitiveType type, string name, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            SceneManager.MoveGameObjectToScene(go, scene);
            var collider = go.GetComponent<Collider>();
            collider.enabled = false;
            Release(collider);
            go.name = name;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
        }

        internal Material Surface(string name, Color color)
        {
            if (materials.TryGetValue(name, out var m)) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, hideFlags = HideFlags.HideAndDontSave };
            materials.Add(name, m);
            var id = name.StartsWith("Zhuzha_", StringComparison.Ordinal) ? name.Substring(7) : name;
            // The workshop's warm light pushes the enamel and the pale cut tips to white.
            if (id == "Yellow") color = new Color(.99f,.66f,.075f);
            if (id is "Paper" or "StrawLight") color *= new Color(.93f,.88f,.78f);
            if (id == "Line")
            {
                color = new Color(.19f,.87f,.96f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color.linear * .37f);
            }
            bool metal = id is "Brass" or "Gold" or "Steel" or "Bronze" or "Iron";
            m.SetFloat("_Metallic", metal ? .43f : .03f);
            m.SetFloat("_Smoothness", id switch
            {
                "Glass" => .79f,
                "Rubber" or "Paper" or "Sand" or "Support" => .2f,
                _ when id.StartsWith("Straw", StringComparison.Ordinal) => .16f,
                _ => metal ? .61f : .45f
            });
            if (id is "BinLens" or "Clear")
            {
                Transparent(m);
                color.a = id == "BinLens" ? .1f : .19f;
            }
            if (id == "Eye")
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color.linear * 1.4f);
            }
            m.color = color;
            return m;
        }

        internal static void Release(Object item)
        {
            if (!item) return;
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        // Test only the model. A cast against the workshop physics scene would also
        // hit its props, and a convex brush proxy would hide the fastener in its hub.
        public string Pick(Ray ray, out Vector3 point) => picker.Pick(parts, ray, out point);

        public void Dispose()
        {
            foreach (var pad in pads) if (pad) Release(pad.gameObject);
            if (shade) Release(shade.gameObject);
            if (contact) Release(contact);
            foreach (var m in materials.Values) Release(m);
            materials.Clear();
        }
    }

    internal sealed class MeshPicker
    {
        readonly List<Vector3> vertices = new();
        readonly List<int> indices = new();

        internal string Pick(MeshRenderer[] parts, Ray ray, out Vector3 point)
        {
            float nearest = float.MaxValue;
            string picked = null;
            foreach (var part in parts)
            {
                if (!part.enabled || part.forceRenderingOff || !part.gameObject.activeInHierarchy ||
                    !part.bounds.IntersectRay(ray, out float entry) || entry > nearest) continue;
                var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                var local = part.worldToLocalMatrix;
                var origin = local.MultiplyPoint3x4(ray.origin);
                // Keep the direction unnormalised to compare world distances even on scaled parts.
                var dir = local.MultiplyVector(ray.direction);
                mesh.GetVertices(vertices);
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    mesh.GetTriangles(indices, s);
                    for (int i = 0; i < indices.Count; i += 3)
                    {
                        var a = vertices[indices[i]];
                        var ab = vertices[indices[i+1]] - a;
                        var ac = vertices[indices[i+2]] - a;
                        var p = Vector3.Cross(dir, ac);
                        float det = Vector3.Dot(ab, p);
                        if (Mathf.Abs(det) < 1e-10f) continue;
                        var t = origin - a;
                        float u = Vector3.Dot(t, p) / det;
                        if (u < 0 || u > 1) continue;
                        var q = Vector3.Cross(t, ab);
                        float v = Vector3.Dot(dir, q) / det;
                        if (v < 0 || u + v > 1) continue;
                        float d = Vector3.Dot(ac, q) / det;
                        if (d <= 0 || d >= nearest) continue;
                        nearest = d;
                        picked = part.name;
                    }
                }
            }
            point = picked == null ? default : ray.GetPoint(nearest);
            return picked;
        }

    }
}
