using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    // BobFit uses solid finishes. Preserve the imported split normals and material slots.
    // Both methods return a new mesh owned by the rig.
    public static class BobGearMesh
    {
        public static Mesh Replacement(Mesh original) => Build(original, true);
        public static Mesh WithoutChip(Mesh housing) => Build(housing, false);

        // Local metres in ArtSource/Bob/gearbox.py. The broken tooth is at three
        // o'clock. A half turn brings the opposite tooth exactly 14 pitches round.
        static bool Tooth(Vector3 p) => p.x > .074f && Mathf.Abs(p.y) < .006f;
        static Vector3 HalfTurn(Vector3 v) => new(-v.x, -v.y, v.z);
        static readonly Bounds Chip = new(new Vector3(.153f, -.0305f, .0385f),
                                          new Vector3(.018f, .013f, .015f));

        static Mesh Build(Mesh source, bool gear)
        {
            var points = source.vertices;
            var normals = source.normals;
            bool Remove(int i) => gear ? Tooth(points[i]) : Chip.Contains(points[i]);
            bool Duplicate(int i) => gear && Tooth(HalfTurn(points[i]));
            var roots = new List<Vector3>();
            if (gear)
                foreach (var p in points)
                    if (Tooth(p)) roots.Add(p);

            var vertices = new List<Vector3>(points.Length);
            var shading = new List<Vector3>(points.Length);
            var map = new int[gear ? 2 * points.Length : points.Length];
            System.Array.Fill(map, -1);
            int Vertex(int i, bool rotate)
            {
                int key = rotate ? i + points.Length : i;
                if (map[key] >= 0) return map[key];
                var p = points[i];
                if (rotate)
                {
                    p = HalfTurn(p);
                    // FBX rounding differs on opposite sides. Snap the shared root
                    // edges to the original coordinates, retaining the bevel normals.
                    foreach (var root in roots)
                        if (root == p) { p = root; break; }
                }
                vertices.Add(p);
                shading.Add(rotate ? HalfTurn(normals[i]) : normals[i]);
                return map[key] = vertices.Count - 1;
            }

            var slots = new List<int>[source.subMeshCount];
            for (int s = 0; s < slots.Length; s++)
            {
                var indices = source.GetTriangles(s);
                var output = slots[s] = new List<int>(indices.Length);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    int a = indices[i], b = indices[i+1], c = indices[i+2];
                    if (Remove(a) && Remove(b) && Remove(c)) continue;
                    output.Add(Vertex(a, false));
                    output.Add(Vertex(b, false));
                    output.Add(Vertex(c, false));
                    if (!Duplicate(a) || !Duplicate(b) || !Duplicate(c)) continue;
                    output.Add(Vertex(a, true));
                    output.Add(Vertex(b, true));
                    output.Add(Vertex(c, true));
                }
            }

            var result = new Mesh { name = gear ? "PR-2 Gear" : "PR-2 Housing", hideFlags = HideFlags.HideAndDontSave };
            result.SetVertices(vertices);
            result.SetNormals(shading);
            result.subMeshCount = slots.Length;
            for (int s = 0; s < slots.Length; s++) result.SetTriangles(slots[s], s, false);
            result.RecalculateBounds();
            return result;
        }
    }
}
