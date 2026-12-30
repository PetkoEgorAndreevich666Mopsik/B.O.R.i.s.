using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    // Keep the two FBX renderers, outlines and picking volumes. Dimensions are
    // millimetres in tool space, measured from the same datum as BrushBristles.
    internal sealed class BrushBody : System.IDisposable
    {
        readonly MeshFilter filter;
        readonly MeshRenderer renderer;
        readonly Mesh original, mesh;
        readonly Material[] originalFinishes;
        readonly Material enamel, brass;

        public BrushBody(Transform brush, MeshFilter filter, Material wood, bool grip)
        {
            this.filter = filter;
            renderer = filter.GetComponent<MeshRenderer>();
            original = filter.sharedMesh;
            originalFinishes = renderer.sharedMaterials;
            var toMesh = filter.transform.worldToLocalMatrix * brush.localToWorldMatrix;
            mesh = Build(toMesh, grip);
            enamel = Finish(wood, "Brush · marine enamel", new Color(.07f, .36f, .34f), .12f, .44f);
            brass = Finish(wood, "Brush · satin brass", new Color(.91f, .67f, .32f), .53f, .39f);
            renderer.sharedMaterials = new[] { wood, enamel, brass };
            filter.sharedMesh = mesh;
        }

        static Material Finish(Material wood, string name, Color tint, float metal, float gloss)
        {
            var finish = new Material(wood) { name = name, color = tint };
            finish.SetFloat("_Metallic", metal);
            finish.SetFloat("_Smoothness", gloss);
            return finish;
        }

        static Mesh Build(Matrix4x4 toMesh, bool grip)
        {
            const int timber = 0, paint = 1, metal = 2, sides = 32;
            var vertices = new List<Vector3>();
            var faces = new[] { new List<int>(), new List<int>(), new List<int>() };

            // Round the cross section from the flat faces of the shoe to the
            // oval palm swell. Each station specifies the finish up to its rim.
            void Loft(Vector3 origin, Quaternion rotation, float power,
                params (float y, float z, float rx, float rz, int finish)[] rings)
            {
                float Shape(float x) => Mathf.Abs(x) < .00001f ? 0 : Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), power);
                int start = vertices.Count;
                for (int ring = 0; ring < rings.Length; ring++)
                {
                    var r = rings[ring];
                    var triangles = faces[r.finish];
                    int first = vertices.Count;
                    for (int side = 0; side < sides; side++)
                    {
                        float a = side * (2 * Mathf.PI / sides);
                        var p = new Vector3(r.rx * Shape(Mathf.Cos(a)), r.y, r.z + r.rz * Shape(Mathf.Sin(a)));
                        vertices.Add(toMesh.MultiplyPoint3x4((origin + rotation * p) * .001f));
                        if (ring == 0) continue;
                        int v = first + side, next = first + (side + 1) % sides;
                        triangles.Add(v - sides); triangles.Add(v); triangles.Add(next);
                        triangles.Add(v - sides); triangles.Add(next); triangles.Add(next - sides);
                    }
                }
                int end = vertices.Count - sides;
                var bottom = faces[rings[0].finish];
                var top = faces[rings[^1].finish];
                for (int i = 1; i < sides - 1; i++)
                {
                    bottom.Add(start); bottom.Add(start + i); bottom.Add(start + i + 1);
                    top.Add(end); top.Add(end + i + 1); top.Add(end + i);
                }
            }

            if (grip)
            {
                // Raised heel, shallow thumb hollow and a dipped end. The
                // rack now supports the stock, leaving this swell exposed.
                Loft(Vector3.zero, Quaternion.identity, .77f,
                    (35, 49, 19, 13, paint), (40, 49, 20, 14, paint), (42, 49, 20, 14, metal),
                    (44, 49, 19, 13, metal), (47, 49, 18, 12, timber), (56, 50, 16, 11, timber),
                    (65, 52, 16, 11, timber), (78, 56, 19, 13, timber), (96, 60, 22, 16, timber),
                    (110, 61, 22, 16, timber), (128, 60, 20, 15, timber), (135, 58, 19, 14, timber),
                    (138, 57, 19, 14, metal), (147, 54, 19, 14, paint), (155, 52, 18, 13, paint),
                    (161, 51, 15, 11, paint), (165, 51, 9, 7, paint), (166, 51, 5, 4, paint));
                // A flush brass eye on each face of the lacquered heel.
                foreach (int sign in new[] { -1, 1 })
                    Loft(new Vector3(0, 150, 53), Quaternion.Euler(90 * sign - 17, 0, 0), 1,
                        (10, 0, 7, 7, metal), (13.9f, 0, 7, 7, metal), (14.6f, 0, 6, 6, metal),
                        (14.6f, 0, 4, 4, metal), (13.9f, 0, 3, 3, metal), (13.9f, 0, 2, 2, paint));
            }
            else
            {
                // Broad laminated stock with a rolled binding around the tuft sockets.
                Loft(Vector3.zero, Quaternion.identity, .31f,
                    (14, 49, 44, 13, paint), (14, 49, 46, 15, paint), (16, 49, 48, 17, paint),
                    (21, 49, 48, 17, paint), (23, 49, 47, 16, metal), (30, 49, 47, 16, timber),
                    (34, 49, 46, 15, timber), (37, 49, 43, 13, timber), (38, 49, 39, 11, timber));
                foreach (int side in new[] { -1, 1 })
                    Loft(new Vector3(side * 32, 37, 49), Quaternion.identity, 1,
                        (0, 0, 4, 4, metal), (1.6f, 0, 4, 4, metal), (2.4f, 0, 3, 3, metal));
            }
            var mesh = new Mesh { name = grip ? "Brush grip" : "Brush stock" };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = faces.Length;
            for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i);
            mesh.RecalculateNormals();
            return mesh;
        }

        public void Dispose()
        {
            if (filter && filter.sharedMesh == mesh)
            {
                filter.sharedMesh = original;
                if (renderer) renderer.sharedMaterials = originalFinishes;
            }
            Object.Destroy(mesh);
            Object.Destroy(enamel);
            Object.Destroy(brass);
        }
    }
}
