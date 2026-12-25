using UnityEngine;

namespace BORis
{
    // The imported bristle mesh isn't readable in a player. Keep the FBX
    // renderer, material and outline, replacing only its rigid tufts.
    internal sealed class BrushBristles : System.IDisposable
    {
        const int Columns = 12, Rows = 3, Sides = 6, Segments = 5;
        const float Length = .043f;
        // A slight rake keeps the trailing edge clear of the ferrule when
        // viewed down the handle. The roots stay centred on the FBX socket.
        const float Rake = .009f;
        static readonly Vector3 Rest = new(0, -.026f, .049f + Rake);
        readonly Transform brush;
        readonly MeshFilter filter;
        readonly Mesh source, mesh;
        readonly Matrix4x4 toMesh;
        readonly Vector3[] vertices;
        readonly (Vector3 rest, float depth)[] samples;
        readonly Vector3[] offsets = new Vector3[Segments + 1];
        Vector3 bend, velocity, normal = Vector3.up;

        // Brush-local point used by the tool to keep the tips on the cursor.
        public Vector3 Contact { get; private set; } = Rest;

        public BrushBristles(Transform brush, float width, float depth)
        {
            this.brush = brush;
            var model = brush.Find("BrushModel");
            if (!model) return;
            foreach (var part in model.GetComponentsInChildren<MeshFilter>(true))
                if (part.sharedMesh && part.sharedMesh.name == "BrushModel.002")
                {
                    filter = part;
                    break;
                }
            if (!filter) return;
            source = filter.sharedMesh;
            toMesh = filter.transform.worldToLocalMatrix * brush.localToWorldMatrix;
            mesh = new Mesh { name = "Brush tufts" };
            mesh.MarkDynamic();
            vertices = new Vector3[Columns * Rows * (Segments + 1) * Sides];
            samples = new (Vector3, float)[vertices.Length];
            BuildTufts(width, depth);
            filter.sharedMesh = mesh;
        }

        void BuildTufts(float width, float depth)
        {
            // Root rings sit inside the ferrule. Spread the ends into an
            // 88 x 12 mm edge with slightly uneven lengths and staggered rows.
            var indices = new int[Columns * Rows * (Segments * Sides * 6 + (Sides - 2) * 3)];
            int v = 0, i = 0;
            for (int row = 0; row < Rows; row++)
            for (int column = 0; column < Columns; column++)
            {
                float x = (column + .5f) / Columns - .5f;
                float z = row - 1;
                float variation = Mathf.Sin(column * 11.3f + row * 3.7f);
                for (int ring = 0; ring <= Segments; ring++)
                {
                    float t = (float)ring / Segments;
                    int first = v;
                    for (int side = 0; side < Sides; side++, v++)
                    {
                        float a = side * (2f * Mathf.PI / Sides) + variation * .32f;
                        float u = Mathf.Cos(a), w = Mathf.Sin(a);
                        var root = new Vector3(.080f * x + .0037f * u, Length, .011f * z + .0059f * w - Rake);
                        var tip = new Vector3(width * (x + (.44f * u + .08f * variation) / Columns), 0,
                            depth * (z + .55f * w) / Rows);
                        var point = Rest + Vector3.Lerp(root, tip, t)
                            + Vector3.up * ((1f + variation) * .0007f * t);
                        samples[v] = (point, tip.z * t * t);
                        vertices[v] = toMesh.MultiplyPoint3x4(point);
                        if (ring == 0) continue;
                        int next = first + (side + 1) % Sides;
                        indices[i++] = v - Sides; indices[i++] = next - Sides; indices[i++] = v;
                        indices[i++] = v; indices[i++] = next - Sides; indices[i++] = next;
                    }
                }
                for (int k = 1; k < Sides - 1; k++)
                {
                    indices[i++] = v - Sides;
                    indices[i++] = v - Sides + k;
                    indices[i++] = v - Sides + k + 1;
                }
            }
            mesh.vertices = vertices;
            mesh.triangles = indices;
            mesh.RecalculateNormals();
        }

        public void Sweep(Vector3 worldVelocity, Vector3 surfaceNormal)
        {
            if (!mesh) return;
            Vector3 drag = Vector3.ProjectOnPlane(-worldVelocity, surfaceNormal);
            var target = brush.InverseTransformDirection(Vector3.ClampMagnitude(drag * .038f, .014f));
            var surface = brush.InverseTransformDirection(surfaceNormal);
            // Pushing into the inclined tufts loads them along their length.
            // They flex less than when pulled and don't fold under the ferrule.
            var along = Vector3.Cross(surface, Vector3.right);
            target -= along * (.5f * Mathf.Max(0, Vector3.Dot(target, along)));
            target.y = 0;
            Ease(target, surface, .046f);
        }

        public void Release()
        {
            if (mesh && (bend != Vector3.zero || normal != Vector3.up))
                Ease(Vector3.zero, Vector3.up, .055f);
        }

        public void Reset()
        {
            velocity = Vector3.zero;
            Apply(Vector3.zero, Vector3.up);
        }

        void Ease(Vector3 target, Vector3 surface, float response)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var next = Vector3.SmoothDamp(bend, target, ref velocity, response, Mathf.Infinity, dt);
            if (target == Vector3.zero && next.sqrMagnitude < 1e-9f) next = velocity = Vector3.zero;
            Apply(next, surface);
        }

        void Apply(Vector3 next, Vector3 surface)
        {
            // Approximate Vector3 equality can stall the last spring steps at
            // high frame rates, leaving the brush permanently slightly bent.
            if (!mesh || next.Equals(bend) && normal.Equals(surface)) return;
            bend = next;
            normal = surface;
            // Bend around the fixed roots. Recover the axial component from
            // the length of each segment so a tilted brush can't stretch.
            const float segmentSquared = (Length * Length + Rake * Rake) / (Segments * Segments);
            for (int ring = 1; ring <= Segments; ring++)
            {
                float t = (float)ring / Segments;
                Vector3 offset = bend * (t * t * (1.5f - .5f * t));
                Vector3 previous = offsets[ring - 1];
                float x = offset.x - previous.x, z = offset.z - previous.z + Rake / Segments;
                offset.y = previous.y + Length / Segments - Mathf.Sqrt(Mathf.Max(0, segmentSquared - x * x - z * z));
                offsets[ring] = offset;
            }
            Contact = Rest + offsets[Segments];

            // Rotate the last ring onto the surface rather than foreshorten
            // the working depth when the player tips the handle.
            Vector3 edge = Vector3.Cross(Vector3.right, normal) - Vector3.forward;
            for (int i = 0; i < vertices.Length; i++)
            {
                var sample = samples[i];
                var delta = offsets[(i / Sides) % (Segments + 1)] + edge * sample.depth;
                vertices[i] = toMesh.MultiplyPoint3x4(sample.rest + delta);
            }
            mesh.SetVertices(vertices);
            mesh.RecalculateNormals();
        }

        public void Dispose()
        {
            if (filter && filter.sharedMesh == mesh) filter.sharedMesh = source;
            if (mesh) Object.Destroy(mesh);
        }
    }
}
