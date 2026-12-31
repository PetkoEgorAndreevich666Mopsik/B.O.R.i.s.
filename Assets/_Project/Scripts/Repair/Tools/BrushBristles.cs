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
        readonly Vector2[] support = new Vector2[Columns * Rows];
        readonly float width, depth;
        Vector3 bend, velocity, normal = Vector3.up;
        Vector3 capOffset;
        float capRadius;

        // Brush-local point used by the tool to keep the tips on the cursor.
        public Vector3 Contact { get; private set; } = Rest;
        public float SupportedFraction { get; private set; }

        public BrushBristles(Transform brush, float width, float depth)
        {
            this.brush = brush;
            this.width = width;
            this.depth = depth;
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

        public void Sweep(Vector3 worldVelocity, Vector3 surfaceNormal, Vector3 contactPoint, float headLift,
            RepairPart cover)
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
            Ease(target, surface, .046f, SampleSupport(contactPoint, surfaceNormal, headLift, cover));
        }

        // Probe the two lips in the same tangent frame as the working edge.
        // Only split the middle row where the front and back straddle a step.
        // The footprint used by DirtPatch is independent of these visual samples.
        bool SampleSupport(Vector3 center, Vector3 up, float headLift, RepairPart cover)
        {
            bool hadCap = capRadius > 0;
            capRadius = 0;
            var across = brush.right;
            var lip = Vector3.Cross(across, up) * (depth / Rows);
            Collider previous = null;
            ScrewFastener screw = null;
            Vector3 cap = default;
            void ReadCap(ScrewFastener fastener)
            {
                // The stock and Mira heads are scaled unit cylinders.
                var head = fastener.transform.Find("ScrewHead");
                cap = head ? head.TransformPoint(Vector3.up) : fastener.transform.position + up * .014f;
                capRadius = head ? head.TransformVector(Vector3.right * .5f).magnitude : .019f;
                capOffset = brush.InverseTransformVector(cap - center);
            }
            Vector2 Probe(Vector3 tip)
            {
                // Start above the screw's oversized picking capsule.
                const float reach = .06f;
                if (!Physics.Raycast(tip + up * reach, -up, out var hit, reach + .009f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    return Vector2.zero;

                float rise = reach - hit.distance;
                var collider = hit.collider;
                if (collider != previous)
                {
                    previous = collider;
                    screw = collider.GetComponentInParent<ScrewFastener>();
                    if (screw && !screw.IsRemoved) ReadCap(screw);
                }
                if (screw)
                {
                    rise = -headLift;
                    if (!screw.IsRemoved)
                    {
                        var offset = cap - tip;
                        float distance = Vector3.ProjectOnPlane(offset, up).magnitude;
                        float rim = Mathf.InverseLerp(capRadius, capRadius + width * .55f / Columns, distance);
                        rise = Mathf.SmoothStep(Vector3.Dot(offset, up), rise, rim);
                    }
                }
                // Beyond a small step down the tuft is free, not stretched
                // across the gap. Allow only the slack in the inclined fibres.
                float load = Mathf.InverseLerp(-.009f, -.002f, rise);
                return new Vector2(load, Mathf.Clamp(rise, -.003f, .018f) * load);
            }

            bool changed = false;
            float response = 1 - Mathf.Exp(-Time.deltaTime * 60);
            float total = 0;
            void Set(int index, Vector2 next)
            {
                // Hard contact stops the tips this frame. A trailing tuft
                // springs back progressively as it leaves the support.
                var value = Vector2.Max(next, Vector2.Lerp(support[index], next, response));
                if ((value - next).sqrMagnitude < 1e-10f) value = next;
                changed |= !support[index].Equals(value);
                support[index] = value;
                total += value.x;
            }
            for (int column = 0; column < Columns; column++)
            {
                var mid = center + across * (width * ((column + .5f) / Columns - .5f));
                var front = Probe(mid - lip);
                var back = Probe(mid + lip);
                Set(column, front);
                Set(Columns + column, (front - back).sqrMagnitude > 1e-6f ? Probe(mid) : (front + back) * .5f);
                Set(2 * Columns + column, back);
            }
            SupportedFraction = total / support.Length;
            // On a reversal the tips can all be clear while the inclined
            // fibres still straddle the rim. Include the nearest raised head
            // on this face even if none of the downwards rays found it.
            if (capRadius == 0 && cover && cover.Screws != null)
            {
                float nearest = (.5f * width + Length) * (.5f * width + Length);
                ScrewFastener nearby = null;
                foreach (var item in cover.Screws)
                {
                    if (!item || item.IsRemoved || !item.BrushSurface) continue;
                    var delta = item.transform.position - center;
                    if (delta.sqrMagnitude >= nearest || Mathf.Abs(Vector3.Dot(up,delta)) > .025f) continue;
                    nearest = delta.sqrMagnitude;
                    nearby = item;
                }
                if (nearby) ReadCap(nearby);
            }
            return changed || hadCap || capRadius > 0;
        }

        public void Release()
        {
            capRadius = 0;
            if (mesh && (bend != Vector3.zero || normal != Vector3.up || SupportedFraction > 0))
            {
                float decay = Mathf.Exp(-Time.deltaTime * 40);
                if (SupportedFraction * decay < .0001f) decay = 0;
                SupportedFraction *= decay;
                for (int i = 0; i < support.Length; i++) support[i] *= decay;
                Ease(Vector3.zero, decay == 0 ? Vector3.up : normal, .055f, true);
            }
        }

        public void Reset()
        {
            capRadius = 0;
            velocity = Vector3.zero;
            SupportedFraction = 0;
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

        // A little more camber in the middle keeps the inclined fibres
        // clear of the lip without displacing their roots or working tips.
        static float LiftProfile(float t) => Mathf.SmoothStep(0, 1, t) + .25f * t * (1 - t);

        // An inclined tuft can catch the side of a screw while its end is
        // already beyond the head. Find the smallest lift of this tuft's
        // bend curve which also clears the barrel along the last four rings.
        float ClearRim(int first, Vector3 edge, Vector2 load)
        {
            float lift = load.y;
            var cap = Contact + capOffset;
            float top = Vector3.Dot(capOffset,normal);
            if (lift >= top) return lift;
            for (int ring = 2; ring <= Segments; ring++)
            {
                var a = samples[first + ring*Sides];
                var b = samples[first + ring*Sides + Sides/2];
                var mid = (a.rest + b.rest) * .5f;
                var fan = edge * ((a.depth + b.depth) * .5f) + Vector3.right * ((a.spread + b.spread) * .5f);
                var delta = mid + (offsets[ring] + fan)*load.x - cap;
                float height = Vector3.Dot(delta,normal);
                float radial = (delta - normal*height).magnitude;
                // Include half a tuft and the slope between sections. Feather
                // outside that radius so a reversal cannot switch rows at once.
                float weight = Mathf.SmoothStep(1,0,(radial-capRadius-.0036f)/.005f);
                float curve = LiftProfile((float)ring / Segments);
                lift = Mathf.Max(lift,Mathf.Lerp(load.y,Mathf.Min(top,(.002f-height)/curve),weight));
            }
            return lift;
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
                int bundle = row * Columns + column;
                var load = support[bundle];
                if (capRadius > 0)
                {
                    load.y = ClearRim(i,edge,load);
                    support[bundle] = load;
                }
                for (int ring = 0; ring <= Segments; ring++)
                {
                    float t = (float)ring / Segments;
                    var shift = offsets[ring] * load.x + normal * (load.y * LiftProfile(t));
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
