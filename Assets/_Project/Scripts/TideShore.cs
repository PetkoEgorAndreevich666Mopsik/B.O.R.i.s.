using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    // One immutable mesh, no per-stone game objects, colliders or Update calls.
    // Positions in metres are also used by TideSurface for shelter and run-up.
    internal sealed class TideShore
    {
        const float Basalt = 0, Iron = 1, Concrete = 2, Kelp = 3, Shell = 4;
        readonly List<Vector3> points = new(89000);
        readonly List<Vector2> finish = new(89000);
        readonly List<int> faces = new(447000);
        readonly System.Random random = new(711);
        readonly float[] cut = new float[12];
        readonly float[] angle = new float[12];

        float R(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

        void Point(Vector3 p, float kind, float tint)
        {
            points.Add(p);
            finish.Add(new Vector2(kind, tint));
        }

        void Tri(int a, int b, int c)
        {
            faces.Add(a);
            faces.Add(b);
            faces.Add(c);
        }

        void Connect(int current, int count, int previous = -1)
        {
            int stride = previous < 0 ? count : current - previous;
            for (int k = 0; k < count; k++)
            {
                int a = current + k, b = current + (k + 1) % count;
                Tri(a - stride, a, b - stride);
                Tri(b - stride, a, b);
            }
        }

        void CloseTop(int start, int count, Vector3 top, float kind, float tint)
        {
            int tip = points.Count;
            Point(top, kind, tint);
            for (int i = 0; i < count; i++)
                Tri(tip, start + (i + 1) % count, start + i);
        }

        internal Mesh Build(out Texture2D shelf)
        {
            Floor(-422, -22, 68, 78);
            Floor(-22, 22, 215, 78);
            Floor(22, 422, 68, 78);
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = 14; x < 156; x += R(.5f, 1.15f))
                {
                    float z = Edge(x * side) + R(-1.6f, .7f);
                    Scatter(x * side, z, R(.53f, 1.28f), 6);
                }
            }
            // Large tilted shore spurs with clustered satellite stones. The
            // shallow shelf ends well before the ferry's approach to the quay.
            for (int j = 0; j < 90; j++)
            {
                float x = R(-18, 22);
                float z = Edge(x) + R(-2.5f, .9f);
                if (Protected(x, z) || z < 3.65f) continue;
                float r = R(.34f, 1.13f);
                Scatter(x, z, r, 9);
                for (int i = 0; i < 6; i++)
                {
                    float a = R(-Mathf.PI, Mathf.PI);
                    float b = x + Mathf.Cos(a) * r, c = z + Mathf.Sin(a) * r;
                    if (!Protected(b, c)) Scatter(b, c, r * R(.18f, .6f), 7);
                }
            }
            for (int i = 0; i < 730; i++)
            {
                float x = R(-14, 18), z = R(3.7f, Edge(x) + 2.85f);
                if (!Protected(x, z)) Scatter(x, z, R(.063f, .45f), 6);
            }
            Inlet();
            Mooring();
            // Exposed bedding follows two faults. Leave the narrow inlet
            // beneath C-08 clear and the old landing clear of the fairway.
            Slab(new Vector3(-7.18f, -.74f, 6.61f), 1.41f, .87f, -.16f, .93f);
            Slab(new Vector3(-6.84f, -.96f, 7.91f), 1.98f, .36f, -.23f, .77f);
            Slab(new Vector3(-3.88f, -.69f, 8.25f), 1.41f, .76f, .13f, .55f);
            Slab(new Vector3(4.95f, -.65f, 6.87f), 1.74f, .64f, -.16f, -.79f);
            Slab(new Vector3(5.39f, -.73f, 7.69f), 1.17f, .37f, -.18f, -.57f);
            Slab(new Vector3(10.47f, -.97f, 5.56f), 1.38f, .51f, .15f, .85f);
            Slab(new Vector3(14.74f, -.73f, 7.85f), 1.56f, .79f, .22f, .77f);
            Slab(new Vector3(15.28f, -.98f, 8.86f), 2.15f, .48f, .16f, .94f);
            Slab(new Vector3(18.51f, -1.19f, 6.96f), 1.33f, .63f, -.18f, -.24f);
            shelf = BakeShelf();
            var mesh = new Mesh { name = "C-07 rock pool and C-08 mooring", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(points);
            mesh.SetUVs(0, finish);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        // Bake the upper skin of the actual triangles once. Shallow water
        // and contact foam must also work with a sky-only camera depth copy.
        // X [-19,45], Z [3,19] at 16 samples/metre. The red channel spans
        // -3 to 0 m, with the deepest value outside the dredged shelf.
        Texture2D BakeShelf()
        {
            const int width = 1024, height = 256;
            var map = new byte[width * height];
            Vector3 Texel(Vector3 p) => new((p.x + 19) * 16 - .5f, p.y, (p.z - 3) * 16 - .5f);
            for (int t = 0; t < faces.Count; t += 3)
            {
                if (finish[faces[t]].x >= Kelp) continue;
                var a = Texel(points[faces[t]]);
                var b = Texel(points[faces[t + 1]]);
                var c = Texel(points[faces[t + 2]]);
                int left = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
                int right = Mathf.Min(width-1, Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                if (left > right) continue;
                int bottom = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z))));
                int top = Mathf.Min(height-1, Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z))));
                b -= a;
                c -= a;
                float determinant = b.x * c.z - b.z * c.x;
                if (Mathf.Abs(determinant) < .00001f) continue;
                for (int z = bottom; z <= top; z++)
                for (int x = left; x <= right; x++)
                {
                    float u = ((x-a.x)*c.z-(z-a.z)*c.x)/determinant;
                    float v = (b.x*(z-a.z)-b.z*(x-a.x))/determinant;
                    if (u < -.0001f || v < -.0001f || u + v > 1.0001f) continue;
                    int k = z * width + x;
                    float y = a.y + b.y*u + c.y*v;
                    byte value = (byte)Mathf.Clamp(255 + 85*y,0,255);
                    if (value > map[k]) map[k] = value;
                }
            }
            var shelf = new Texture2D(width,height,TextureFormat.R8,true,true)
            {
                name = "C-07 shelf depth", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
            };
            shelf.SetPixelData(map,0);
            shelf.Apply(true,true);
            return shelf;
        }

        static float Bulge(float x, float width)
        {
            float u = Mathf.Max(0, 1 - x * x / (width * width));
            return u * u;
        }

        static float Edge(float x) => 7.15f + 1.05f * Mathf.Sin(x * .41f + 1.5f)
            + .54f * Mathf.Sin(x * .81f - 1.5f) + 1.81f * Bulge(x - 1, 6)
            - 2.58f * Bulge(x - 7.55f, 3.55f) + 1.16f * Bulge(x - 12, 3.1f);

        static bool Protected(float x, float z) =>
            (Mathf.Abs(x - 1) < 2.87f && Mathf.Abs(z - 9.47f) < 1.96f)
            || (Mathf.Abs(x - 12) < 1.28f && Mathf.Abs(z - 7.5f) < 1.05f);

        // Diagonal tidal cuts reach all the way to the seawall. Both bedrock
        // and loose stones follow them. Keep a spur at the old mooring.
        static float Erosion(float x, float z)
        {
            float u = x + .29f * (z - 6);
            float coast = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Mathf.Abs(x-1) - 3) * .55f));
            float remote = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Mathf.Abs(x) - 20) * .22f));
            float scours = 1.05f * Bulge(u + 11.6f, 3.25f) + .55f * Bulge(u + 5.35f, 1.8f)
                + .93f * Bulge(u - 8.73f, 2.15f) + .9f * Bulge(u - 18.9f, 3.94f);
            return coast * (.154f + scours + remote * (.29f + .39f * Mathf.Sin(u * .35f)));
        }

        static float Bed(float x, float z)
        {
            float s = z - Edge(x);
            float height = -.93f - s * .26f + .38f * (Mathf.PerlinNoise(84 + x * 1.4f, z * 1.7f) - .5f);
            height -= .37f * Mathf.SmoothStep(0, 1, Mathf.Clamp01((z - 10.48f) * .86f));
            float cap = -.43f - .14f * Bulge(x - 1.1f, 5.75f);
            height = Mathf.Min(cap, height) - Erosion(x,z) * (1 - Mathf.Clamp01((z-8.27f)*.34f));
            float slot = Mathf.SmoothStep(0, 1, Mathf.Clamp01((2.53f - Mathf.Abs(x - 1.1f)) / .65f))
                * Mathf.SmoothStep(0, 1, Mathf.Clamp01((1.55f - Mathf.Abs(z - 9.45f)) / .53f));
            return Mathf.Lerp(height, -1.53f + .07f * (height + 1), slot);
        }

        void Floor(float from, float to, int nx, int nz)
        {
            // A coarse apron beyond the surveyed strip catches oblique
            // through-water views. It remains under the navigation channel.
            for (int iz = 0; iz <= nz + 5; iz++)
            for (int ix = 0; ix <= nx; ix++)
            {
                float x = from + (to - from) * ix / nx;
                if (Mathf.Abs(x) > 22)
                {
                    float m = Mathf.Abs(x)-22;
                    x = (x < 0 ? -1 : 1) * (22 + m*(.059f + .941f*m/400));
                }
                float z = iz <= nz ? 2.75f + 16.25f * iz / nz : 19 + 2.26f * (iz - nz);
                int p = points.Count;
                Point(new Vector3(x, Mathf.Max(-5.48f,Bed(x, z)), z), Basalt, .59f);
                if (ix == 0 || iz == 0) continue;
                Tri(p - nx - 2, p - 1, p);
                Tri(p, p - nx - 1, p - nx - 2);
            }
        }

        void Scatter(float x, float z, float radius, int sides)
        {
            // Wave-rounded gravel packs between lower, tilted, angular plates.
            float plate = Mathf.Clamp01((radius - .23f) * 3.9f);
            radius *= 1 - .39f * Mathf.Clamp01(Erosion(x,z)*1.5f);
            float height = radius * R(.42f, .79f) * (1 - .38f * plate);
            float y = Bed(x, z) - .23f * height;
            if (Mathf.Abs(x - 1.1f) < 5.35f && z < 7.2f) y = Mathf.Min(y, -.22f - height);
            float strike = 27 * Mathf.Sin(x*.36f);
            var size = new Vector3(radius * (1 + plate * .29f), height, radius * R(.44f, .97f));
            Boulder(new Vector3(x, y, z), size, Quaternion.Euler(R(-9, 14),
                strike + R(-82, 82)*(1-.74f*plate), R(-11, 9)), sides, R(.67f, 1.32f));
        }

        // A common fracture plane persists across levels; chipped edges and a
        // shallow shoulder keep a different profile from tumbled beach gravel.
        void Boulder(Vector3 p, Vector3 size, Quaternion q, int sides, float tint, float kind = Basalt)
        {
            bool slab = size.x > .4f;
            float jitter = slab ? .12f : .095f;
            for (int i = 0; i < sides; i++)
            {
                angle[i] = (i + R(-.16f, .16f)) * 2 * Mathf.PI / sides;
                cut[i] = R(1 - jitter, 1 + jitter);
                if (slab) cut[i] /= Mathf.Max(.76f, Mathf.Max(Mathf.Abs(Mathf.Sin(angle[i])), Mathf.Abs(Mathf.Cos(angle[i]))));
            }
            int levels = slab ? 5 : 3;
            for (int j = 0; j < levels; j++)
            {
                int start = points.Count;
                float r = slab ? j switch { 0 => .92f, 1 => 1, 2 => .98f, 3 => .89f, _ => .71f }
                               : j switch { 0 => .71f, 1 => 1, _ => .64f };
                float h = slab ? j switch { 0 => -1.54f, 1 => -.38f, 2 => .63f, 3 => .91f, _ => .986f }
                               : j switch { 0 => -.95f, 1 => .05f, _ => .73f };
                for (int k = 0; k < sides; k++)
                {
                    float reach = r * cut[k] * R(.956f, 1.035f);
                    float chip = R(-.083f, .071f) * (slab && j > 2 ? .33f : 1);
                    var local = new Vector3(Mathf.Cos(angle[k]) * reach + (slab ? .12f * h : 0), h + chip, Mathf.Sin(angle[k]) * reach);
                    Point(p + q * Vector3.Scale(size, local), kind, tint * Mathf.Lerp(.47f, 1, h * .8f + .3f));
                }
                if (j > 0) Connect(start, sides);
            }
            CloseTop(points.Count - sides, sides, p + q * (Vector3.up * size.y), kind, tint);
        }

        void Inlet()
        {
            // A long ridge broken in two. The submerged low sill between
            // them is the only direct path from a moderate swell into the pool.
            Slab(new Vector3(.05f, -.614f, 10.48f), 1.91f, .51f, .137f, .27f);
            Slab(new Vector3(3.43f, -.701f, 10.38f), .82f, .58f, .096f, -.19f);
            Slab(new Vector3(2.24f, -.948f, 10.38f), .66f, .49f, .026f, 0);
            Slab(new Vector3(1.33f, -.807f, 8.11f), 1.61f, .49f, -.168f, .35f);
            Slab(new Vector3(-1.51f, -.622f, 8.67f), 1.23f, .81f, -.14f, -.44f);
            Slab(new Vector3(3.32f, -.693f, 8.84f), .91f, .67f, .181f, .45f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 43; i++)
                {
                    float x = 1.1f + side * R(1.75f, 2.88f);
                    float z = R(8.32f, 10.58f);
                    float r = R(.18f, .64f);
                    var p = new Vector3(x, Mathf.Max(Bed(x, z), -1.41f + .25f*r), z);
                    Boulder(p, new Vector3(r, r * .65f, r * .74f), Quaternion.Euler(0, R(-48, 48), 8*side), 8, R(.69f, 1.33f));
                }
            }
            // Retain a distinct pebbled bed even in the deepest part.
            for (int i = 0; i < 480; i++)
            {
                float x = R(-.84f, 3.04f), z = R(8.55f, 10.19f);
                float r = R(.048f, .157f);
                Boulder(new Vector3(x, Bed(x, z) + .023f, z), new Vector3(r, r * .71f, r * .72f),
                    Quaternion.Euler(0, R(0, 180), 0), 6, R(1.22f, 3.55f));
            }
            for (int i = 0; i < 9; i++)
                Frond(new Vector3(R(1.84f, 2.57f), -1.5f, R(9.37f, 9.78f)), R(.47f, 1.48f), R(-.62f, .34f));
            // Break the outline at the slab ends. Leave the middle of the
            // pool navigable and the spillway free for the incoming bore.
            for (int j = 0; j < 60; j++)
            {
                float x = R(-1.8f, 4.1f);
                float z = R(7.83f, 10.49f);
                if (x > 1.84f && x < 2.73f && z > 9.64f) continue;
                if (x > -.34f && x < 2.66f && z > 8.57f && z < 9.89f) continue;
                for (int k = 0; k < 4; k++)
                {
                    float radius = R(.093f,.42f);
                    var origin = new Vector3(x + R(-.24f,.24f),0,z + R(-.21f,.21f));
                    origin.y = Mathf.Min(-.91f, Bed(origin.x,origin.z)+.18f*radius);
                    // A shard centred on the rim may still overhang the
                    // sanctuary. Keep its full tilted extent off the shoal.
                    float clearance = Mathf.Max(Mathf.Abs(origin.x-1.03f)-.93f,
                        Mathf.Abs(origin.z-9.39f)-.33f);
                    if (clearance < 1.52f*radius)
                        origin.y = Mathf.Min(origin.y, -1.29f-1.13f*radius);
                    Boulder(origin,new Vector3(radius,radius*.72f,radius*.84f),
                        Quaternion.Euler(R(-15,15),R(-90,90),R(-24,24)),8,R(.67f,1.62f));
                }
            }
        }

        // Tilt sheared layers longitudinally, with deliberate vertical joints.
        void Slab(Vector3 origin, float halfLength, float radius, float grade, float skew)
        {
            const int sides = 10;
            int sections = Mathf.CeilToInt(halfLength * 11);
            int previous = -1;
            for (int j = 0; j <= sections; j++)
            {
                float u = 2f * j / sections - 1;
                float end = Mathf.Pow(Mathf.Abs(u), 6);
                float step = j % 5 == 3 ? -.044f : 0;
                float flank = .049f * Mathf.Sin(6*u+origin.x) + .028f * Mathf.Sin(14*u);
                int start = points.Count;
                // Local zero is the slab top.
                for (int i = 0; i < sides; i++)
                {
                    Vector2 cross = i switch {
                        0 => new(.05f, .0f), 1 => new(-.72f, -.014f), 2 => new(-.93f, -.066f),
                        3 => new(-1f, -.29f), 4 => new(-1.04f, -.54f), 5 => new(-.89f, -1.18f),
                        6 => new(.78f, -1.18f), 7 => new(.99f, -.63f), 8 => new(.93f, -.131f),
                        _ => new(.68f, -.026f)
                    };
                    float x = u * halfLength + R(-.04f, .04f) + cross.x*.12f + cross.y*.074f;
                    float z = skew * u + flank + radius * cross.x * (1 - .48f * end + step + R(-.09f, .09f));
                    float y = cross.y + grade * u - .137f * end + .46f * flank + step + R(-.025f, .029f);
                    var p = origin + new Vector3(x, y, z);
                    Point(p, Basalt, .91f + step * 4 + R(-.07f, .07f));
                }
                if (j > 0) Connect(start, sides, previous);
                previous = start;
                if (j == 0 || j == sections)
                {
                    int cap = points.Count;
                    Point(origin + new Vector3(u * halfLength, -.56f, skew * u), Basalt, .81f);
                    for (int k = 0; k < sides; k++)
                    {
                        int a = start + k, b = start + (k + 1) % sides;
                        if (j == 0) Tri(cap, a, b);
                        else Tri(cap, b, a);
                    }
                }
                if (j > 0 && j < sections - 1 && j % 3 != 0 && Mathf.Abs(origin.x)<4.25f)
                {
                    // Small colonies follow the actual creases of the face.
                    for (int k = 0; k < 8; k++)
                    {
                        // Barycentric anchors lie on the rendered triangle.
                        float u1 = R(.02f, .98f);
                        Vector3 seam = Vector3.Lerp(points[start + 2], points[start + 3], u1);
                        Barnacle(Vector3.Lerp(seam,points[start-sides+3], R(.02f,.69f)));
                    }
                }
            }
        }

        void Barnacle(Vector3 p)
        {
            float r = R(.012f, .026f);
            if (p.y < -.94f || p.y > -.698f) return;
            int start = points.Count;
            for (int i = 0; i < 3; i++)
            {
                for (int k = 0; k < 5; k++)
                {
                    float a = k * 2 * Mathf.PI / 5;
                    float s = i == 0 ? r : .49f * r;
                    var local = new Vector3(s * Mathf.Cos(a), s * Mathf.Sin(a), i == 0 ? .54f * r : i == 1 ? -1.1f * r : -.62f * r);
                    Point(p + local, Shell, i == 2 ? .14f : R(.37f, .78f));
                }
                if (i > 0) Connect(start + 5 * i, 5);
            }
        }

        void Frond(Vector3 p, float length, float fan)
        {
            float phase = R(0, 6);
            for (int i = 0; i <= 20; i++)
            {
                float u = i / 20f;
                float width = (.02f + .021f * Mathf.Sin(phase + u * 3)) * Mathf.Sqrt(1 - u) + .004f;
                float twist = phase + u * 13;
                var centre = p + new Vector3(-u * length, .248f * Mathf.Sqrt(u) + .045f * Mathf.Sin(twist),
                    u * fan + .054f * Mathf.Sin(twist * .7f));
                Vector3 offset = new Vector3(0, Mathf.Cos(twist), Mathf.Sin(twist)) * width;
                int a = points.Count;
                Point(centre + offset, Kelp, u);
                Point(centre - offset, Kelp, u);
                if (i == 0) continue;
                Tri(a - 2, a, a - 1);
                Tri(a, a + 1, a - 1);
            }
        }

        void Mooring()
        {
            var top = new Vector3(12, -.32f, 7.5f);
            var q = Quaternion.Euler(19, -13, -7);
            // Spalled corners, an inset perimeter around a sloping cap.
            Vector2[] outline =
            {
                new(1.13f,.42f), new(.94f,.66f), new(-.78f,.66f), new(-1.03f,.48f),
                new(-1.12f,.29f), new(-1.12f,-.52f), new(-.96f,-.68f), new(.95f,-.68f), new(1.13f,-.57f)
            };
            for (int j = 0; j < 4; j++)
            {
                int start = points.Count;
                float depth = j switch { 0 => -1.45f, 1 => -.27f, 2 => -.061f, _ => 0 };
                for (int k = 0; k < outline.Length; k++)
                {
                    var v = outline[k] * (j == 3 ? .92f : R(.987f, 1.016f));
                    Point(top + q * new Vector3(v.x, depth, v.y), Concrete, R(.87f, 1.12f));
                }
                if (j > 0) Connect(start, outline.Length);
            }
            CloseTop(points.Count - outline.Length, outline.Length, top, Concrete, 1);
            // Thin torus rests on its lower rim. A vertical staple links it
            // to a pair of weathered pin bosses cast into the concrete.
            Vector3 anchor = top + q * new Vector3(-.22f, .042f, .02f);
            Torus(anchor + q * new Vector3(.236f, .04f, 0), q * Quaternion.Euler(0, 0, 8), .251f, .041f);
            Torus(anchor, q * Quaternion.Euler(0, 0, 90), .095f, .033f);
            for (int i = -1; i <= 1; i += 2)
                Boulder(anchor + q * new Vector3(0, -.05f, .095f * i), new Vector3(.084f, .046f, .084f), q, 9, .92f, Iron);
        }

        void Torus(Vector3 p, Quaternion q, float radius, float wire)
        {
            int begin = points.Count;
            const int sides = 8;
            for (int ring = 0; ring < 28; ring++)
            {
                float a = 2 * Mathf.PI * ring / 28;
                Vector3 arm = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int k = 0; k < sides; k++)
                {
                    float u = 2 * Mathf.PI * k / sides;
                    Vector3 offset = arm * Mathf.Cos(u) - Vector3.up * Mathf.Sin(u);
                    Point(p + q * (arm * radius + offset * wire), Iron, .92f);
                }
                int start = begin + ring * sides;
                if (ring > 0) Connect(start, sides);
                if (ring != 27) continue;
                for (int k = 0; k < sides; k++)
                {
                    int next = (k + 1) % sides;
                    Tri(start + k, begin + k, start + next);
                    Tri(start + next, begin + k, begin + next);
                }
            }
        }
    }
}
