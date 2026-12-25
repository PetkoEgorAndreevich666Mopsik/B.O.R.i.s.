using UnityEngine;

namespace BORis
{
    // The imported meshes aren't readable in a player. Reuse their renderers
    // and outlines, keeping the profile of the stock tied to the tuft roots.
    internal sealed class BrushBristles : System.IDisposable
    {
        const int Columns = 12, Rows = 3, Sides = 6, Segments = 5;
        const float Length = .043f;
        // A slight rake keeps the trailing edge clear of the shoe.
        const float Rake = .009f;
        static readonly Vector3 Rest = new(0, -.026f, .049f + Rake);
        readonly BrushBody stock, grip;
        readonly Transform brush;
        readonly MeshFilter filter;
        readonly Mesh source, mesh;
        readonly Matrix4x4 toMesh;
        readonly Vector3[] vertices;
        readonly (Vector3 rest, float depth, float spread)[] samples;
        readonly Vector3[] offsets = new Vector3[Segments + 1];
        readonly Vector2[] support = new Vector2[5];
        readonly float width;
        Vector3 bend, velocity, normal = Vector3.up;

        // Brush-local point used by the tool to keep the tips on the cursor.
        public Vector3 Contact { get; private set; } = Rest;

        public BrushBristles(Transform brush, float width, float depth)
        {
            this.brush = brush;
            this.width = width;
            var model = brush.Find("BrushModel");
            if (!model) return;
            MeshFilter head = null, handle = null;
            foreach (var part in model.GetComponentsInChildren<MeshFilter>(true))
                if (part.sharedMesh)
                {
                    switch (part.sharedMesh.name)
                    {
                        case "BrushModel": head = part; break;
                        case "BrushModel.001": handle = part; break;
                        case "BrushModel.002": filter = part; break;
                    }
                }
            if (!filter) return;
            if (head && handle && head.TryGetComponent<MeshRenderer>(out _)
                && handle.TryGetComponent<MeshRenderer>(out var renderer) && renderer.sharedMaterial)
            {
                var wood = renderer.sharedMaterial;
                stock = new BrushBody(brush, head, wood, false);
                grip = new BrushBody(brush, handle, wood, true);
            }
            source = filter.sharedMesh;
            toMesh = filter.transform.worldToLocalMatrix * brush.localToWorldMatrix;
            mesh = new Mesh { name = "Brush tufts" };
            mesh.MarkDynamic();
            vertices = new Vector3[Columns * Rows * (Segments + 1) * Sides];
            samples = new (Vector3, float, float)[vertices.Length];
            BuildTufts(width, depth);
            filter.sharedMesh = mesh;
        }

        void BuildTufts(float width, float depth)
        {
            // Three staggered rows. At rest the tips gather slightly, then
            // fan out to the working 88 x 12 mm edge when supported.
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
                        var root = new Vector3(.080f * x + .0034f * u, Length, .0075f * z + .0037f * w - Rake);
                        var tip = new Vector3(width * (x + (.44f * u + .08f * variation) / Columns), 0,
                            depth * (z + .55f * w) / Rows);
                        float spread = tip.x * .065f * t * t;
                        var point = Rest + Vector3.Lerp(root, tip, t)
                            + Vector3.up * ((1f + variation) * .00045f * t) - Vector3.right * spread;
                        samples[v] = (point, tip.z * t * t, spread);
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

        public void Sweep(Vector3 worldVelocity, Vector3 surfaceNormal, Vector3? contactPoint = null)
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
            Ease(target, surface, .046f, SampleSupport(contactPoint, surfaceNormal));
        }

        // BrushTool already knows the middle contact. Four short probes along
        // the width let one end ride a screw or relax over a gap independently.
        // The samples affect the mesh only, never the cleaning mask.
        bool SampleSupport(Vector3? center, Vector3 up)
        {
            bool changed = false;
            float response = normal == Vector3.up ? 1 : 1 - Mathf.Exp(-Time.deltaTime * 60);
            for (int i = 0; i < support.Length; i++)
            {
                var next = Vector2.right; // x = supported fraction, y = rise above centre
                if (center.HasValue && i != 2)
                {
                    var tip = center.Value + brush.right * ((i - 2) * width * .23f);
                    const float reach = .04f;
                    if (!Physics.Raycast(tip + up * reach, -up, out var hit, reach + .012f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        next = Vector2.zero;
                    else
                    {
                        float rise = reach - hit.distance;
                        // The picking sphere extends above the actual screw head.
                        if (hit.collider.GetComponentInParent<ScrewFastener>() is { } screw)
                            rise = screw.IsRemoved ? 0 : .014f + Vector3.Dot(screw.transform.position - tip, up);
                        if (Mathf.Abs(rise) > .001f) next.y = Mathf.Clamp(rise, -.006f, .011f);
                    }
                }
                var value = Vector2.Lerp(support[i], next, response);
                if ((value - next).sqrMagnitude < 1e-10f) value = next;
                changed |= !support[i].Equals(value);
                support[i] = value;
            }
            return changed;
        }

        public void Release()
        {
            if (mesh && (bend != Vector3.zero || normal != Vector3.up || support[2].x > 0))
            {
                float decay = Mathf.Exp(-Time.deltaTime * 40);
                if (support[2].x * decay < .0001f) decay = 0;
                for (int i = 0; i < support.Length; i++) support[i] *= decay;
                Ease(Vector3.zero, decay == 0 ? Vector3.up : normal, .055f, true);
            }
        }

        public void Reset()
        {
            velocity = Vector3.zero;
            System.Array.Clear(support, 0, support.Length);
            Apply(Vector3.zero, Vector3.up, true);
        }

        void Ease(Vector3 target, Vector3 surface, float response, bool supportChanged)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var next = Vector3.SmoothDamp(bend, target, ref velocity, response, Mathf.Infinity, dt);
            if (target == Vector3.zero && next.sqrMagnitude < 1e-9f) next = velocity = Vector3.zero;
            Apply(next, surface, supportChanged);
        }

        void Apply(Vector3 next, Vector3 surface, bool supportChanged)
        {
            // Approximate Vector3 equality can stall the last spring steps at
            // high frame rates, leaving the brush permanently slightly bent.
            if (!mesh || !supportChanged && next.Equals(bend) && normal.Equals(surface)) return;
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
            int i = 0;
            for (int row = 0; row < Rows; row++)
            for (int column = 0; column < Columns; column++)
            {
                float at = column * 4f / (Columns - 1);
                int left = Mathf.Min(3, (int)at);
                var load = Vector2.Lerp(support[left], support[left + 1], at - left);
                for (int ring = 0; ring <= Segments; ring++)
                {
                    float t = (float)ring / Segments;
                    var shift = offsets[ring] * load.x + normal * (load.y * t * t);
                    for (int side = 0; side < Sides; side++, i++)
                    {
                        var sample = samples[i];
                        var fan = edge * sample.depth + Vector3.right * sample.spread;
                        vertices[i] = toMesh.MultiplyPoint3x4(sample.rest + shift + fan * load.x);
                    }
                }
            }
            mesh.SetVertices(vertices);
            mesh.RecalculateNormals();
        }

        public void Dispose()
        {
            stock?.Dispose();
            grip?.Dispose();
            if (filter && filter.sharedMesh == mesh) filter.sharedMesh = source;
            if (mesh) Object.Destroy(mesh);
        }
    }
}
