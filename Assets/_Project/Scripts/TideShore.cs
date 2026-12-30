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
        const int FarColumns = 68, NearColumns = 215, Rows = 78;
        readonly List<Vector3> points = new(118000);
        readonly List<Vector2> finish = new(118000);
        readonly List<Vector2> relief = new(118000);
        readonly List<int> faces = new(620000);
        // Preserve just the little intertidal ledge at the west side of the
        // basin. The 62.5 mm shelf texels are too coarse for walking legs.
        internal readonly List<(Vector3 a,Vector3 b,Vector3 c)> ledge=new(80);
        readonly System.Random random = new(711);
        readonly float[] cut = new float[16];
        readonly Vector2[] profile = new Vector2[16];

        float R(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

        void Point(Vector3 p, float kind, float tint, float roundness = 0, float cavity = 0)
        {
            points.Add(p);
            finish.Add(new Vector2(kind, tint));
            relief.Add(new Vector2(cavity, roundness));
        }

        void Tri(int a, int b, int c)
        {
            faces.Add(a);
            faces.Add(b);
            faces.Add(c);
        }

        void Connect(int current, int count, int previous = -1, bool cleft = false)
        {
            int stride = previous < 0 ? count : current - previous;
            for (int k = 0; k < count; k++)
            {
                int a = current + k, b = current + (k + 1) % count;
                // The two narrow chamfers use their own normals. Sharing
                // them with the crown would round the entire fracture over.
                if (cleft && (k == 2 || k == 11))
                {
                    a = current + count + (k == 2 ? 0 : 2);
                    b = a + 1;
                }
                Tri(a - stride, a, b - stride);
                Tri(b - stride, a, b);
            }
        }

        void CloseTop(int start, int count, Vector3 top, float kind, float tint, float wear = 0)
        {
            int tip = points.Count;
            Point(top, kind, tint, wear);
            for (int i = 0; i < count; i++)
                Tri(tip, start + (i + 1) % count, start + i);
        }

        internal Mesh Build(out Texture2D shelf)
        {
            Floor(-422, -22, FarColumns, Rows);
            Floor(-22, 22, NearColumns, Rows);
            Floor(22, 422, FarColumns, Rows);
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
            Slab(new Vector3(10.47f, -.752f, 5.89f), 1.38f, .51f, .12f, .834f, cleft:true);
            Slab(new Vector3(14.74f, -.637f, 7.85f), 1.56f, .79f, .154f, .66f, cleft:true);
            Slab(new Vector3(15.28f, -.826f, 8.86f), 2.15f, .48f, .062f, .94f, cleft:true);
            Slab(new Vector3(18.51f, -1.19f, 6.96f), 1.33f, .63f, -.18f, -.24f);
            PierApproach();
            Talus();
            // A broken pair of beds rises out of the swash. The lower
            // one disappears first. Leave an inlet under the C-08 deck.
            Slab(new(9.86f,-.794f,8.31f),1.21f,.549f,.258f,-.961f,cleft:true,shoreward:true);
            Slab(new(9.60f,-.998f,7.64f),.948f,.394f,.109f,-.863f,cleft:true,shoreward:true);
            // Pieces dislodged on the two sides of the fracture.
            Boulder(new(9.197f,-1.093f,7.584f),new(.44f,.308f,.389f),
                Quaternion.Euler(6,29,-8),9,.93f,Basalt,true);
            Boulder(new(9.488f,-1.007f,7.214f),new(.418f,.256f,.315f),
                Quaternion.Euler(-13,-16,9),8,.791f);
            Boulder(new(9.093f,-1.108f,7.123f),new(.265f,.184f,.196f),
                Quaternion.Euler(5,34,18),7,.78f);
            Boulder(new(9.38f,-1.132f,9.466f),new(.435f,.29f,.32f),
                Quaternion.Euler(14,15,3),9,.92f,Basalt,true);
            Boulder(new(9.87f,-1.144f,9.18f),new(.35f,.227f,.317f),
                Quaternion.Euler(4,26,18),8,.76f);
            shelf = BakeShelf();
            var mesh = new Mesh { name = "C-07 rock pool and C-08 mooring", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(points);
            mesh.SetUVs(0, finish);
            mesh.SetUVs(1, relief);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        void PierApproach()
        {
            // At C-08 the outer crest has gone. Only a low string of
            // cobbles under the landing connects the ridge to the mooring.
            Slab(new(7.05f,-.786f,4.6f),1.42f,.43f,-.151f,-.47f);
            Slab(new(6.79f,-.939f,5.4f),1.17f,.39f,-.156f,-.36f);
            // Two broken blades of basalt, dipping towards the old pier.
            Slab(new(15.73f,-.716f,9.22f),2.05f,.51f,-.078f,1.427f,cleft:true);
            Slab(new(16.08f,-.865f,9.98f),1.64f,.48f,-.115f,1.119f,cleft:true);
            Slab(new(19.63f,-.664f,8.42f),1.59f,.61f,.195f,-.977f,cleft:true);
            Slab(new(20.19f,-.893f,9.46f),1.9f,.49f,.14f,-1.01f,cleft:true);
            for (float x = 6; x < 37; x += R(.35f,.78f))
            {
                if (x > 10 && x < 14.3f) continue;
                float beach = x < 10 ? 5.32f : Mathf.Max(5.26f, Edge(x)+.8f+Mathf.Sin(x*1.245f));
                for (float z = 3.91f; z < beach; z += R(.51f,.82f))
                {
                    float r = R(.27f,.76f);
                    float v = Mathf.Clamp01((z-4.12f)/(beach-4));
                    float y = -.72f-.626f*v+.103f*Mathf.Sin(x*2+z)+R(-.13f,.07f);
                    if (x < 10) y -= .16f;
                    Boulder(new(x,y,z),new(r*1.17f,r*.582f,r*.849f),
                        Quaternion.Euler(R(-16,16),R(-37,37),R(-19,19)),7,R(.75f,1.14f),Basalt,true);
                }
            }
            // A low fractured course under the exposed corner of the old
            // quay. Its two ends submerge before the higher, isolated rocks.
            Slab(new(11.28f,-.891f,8.036f),1.153f,.245f,.054f,.831f,cleft:true);
            Boulder(new(10.64f,-1.112f,7.08f),new(.279f,.181f,.234f),
                Quaternion.Euler(9,-15,6),8,.972f,Basalt,true);
            Boulder(new(10.884f,-1.118f,8.049f),new(.178f,.128f,.141f),
                Quaternion.Euler(5,23,-11),8,.819f,Basalt,true);
            Boulder(new(11.473f,-1.067f,8.524f),new(.273f,.171f,.214f),
                Quaternion.Euler(15,21,2),8,.876f,Basalt,true);
            Boulder(new(11.829f,-1.123f,8.627f),new(.167f,.123f,.16f),
                Quaternion.Euler(-6,8,-3),7,1.03f,Basalt,true);
        }

        // Place the broken toes after the existing scatter so the rest of
        // the cove, including its colonies and loose gravel, stays identical.
        void Talus()
        {
            void Stone(float x, float y, float z, float r, float angle)
            {
                Boulder(new(x,y,z),new(1.11f*r,.583f*r,.794f*r),
                    Quaternion.Euler(-8,angle,11),8,R(.74f,1.038f),Basalt,true);
            }
            Stone(-1.274f,-1.036f,9.874f,.424f, 34);
            Stone(-1.608f,-.99f,10.519f,.403f,-19);
            Stone(-.845f,-1.102f,9.923f,.267f,-11);
            Stone(9.245f,-1.091f,5.367f,.386f,16);
            Stone(9.475f,-1.149f,5.813f,.39f,-34);
            Stone(9.956f,-1.038f,6.218f,.486f,-24);
            Stone(10.042f,-1.141f,6.596f,.253f,-35);
            Stone(15.425f,-1.147f,10.067f,.512f,9);
            Stone(16.237f,-1.132f,10.481f,.365f,-42);
            Stone(16.959f,-1.258f,10.416f,.741f,16);
            Stone(17.372f,-1.133f,9.769f,.542f,41);
            Stone(17.682f,-1.229f,10.635f,.408f,-28);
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
                Vector3 pa=points[faces[t]],pb=points[faces[t+1]],pc=points[faces[t+2]];
                if(pa.x<-.56f || pb.x<-.56f || pc.x<-.56f)
                {
                    var lo=Vector3.Min(pa,Vector3.Min(pb,pc));
                    var hi=Vector3.Max(pa,Vector3.Max(pb,pc));
                    if(hi.x>=-1 && lo.z<=9.8f && hi.z>=9.38f && hi.y>=-1.02f && lo.y<=-.91f)
                        ledge.Add((pa,pb-pa,pc-pa));
                }
                var a = Texel(pa);
                var b = Texel(pb);
                var c = Texel(pc);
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
            // Reuse the bed-height bake to shade the gaps where stones meet.
            // Four close and four wide horizons. Skip the submerged apron.
            for (int i = 0; i < points.Count; ++i)
            {
                Vector3 p = Texel(points[i]);
                int x = Mathf.RoundToInt(p.x), z = Mathf.RoundToInt(p.z);
                if (finish[i].x == Concrete || p.y < -1.72f || x < 8 || z < 8 || x >= width - 8 || z >= height - 8) continue;
                int k = z*width + x;
                float level = 255 + 85*p.y + 1;
                float Nearby(int offset) => Mathf.Clamp01((map[k + offset] - level) / 14);
                float Far(int offset) => Mathf.Clamp01((map[k + offset] - level) / 36);
                const int a = 5*width + 5, b = 5*width - 5;
                float depth = .145f*(Nearby(2)+Nearby(-2)+Nearby(2*width)+Nearby(-2*width)) +
                    .105f*(Far(a)+Far(-a)+Far(b)+Far(-b));
                var attr = relief[i];
                attr.x = Mathf.Clamp01(attr.x + depth);
                relief[i] = attr;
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
            height = Mathf.Lerp(height, -1.53f + .07f * (height + 1), slot);
            return Mathf.Min(height, BraceLimit(x,z));
        }

        // Clear the low triangular gussets and rising steel diagonals under
        // C-06 and C-08. The extra width allows for floor triangulation.
        static float BraceLimit(float x, float z)
        {
            if (z > 4.62f || Mathf.Abs(x) < 6) return 0;
            float centre = x < 0 ? -8.65f : 10.68f;
            float spread = x < 0 ? 2.025f : 1.855f;
            float d = Mathf.Abs(x-centre);
            if (Mathf.Min(d,Mathf.Abs(d-spread)) > .308f) return 0;
            return -1.356f + Mathf.Max(0,z-3.6f)*1.03f;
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

        // Reuse the exact two triangles of the floor cell. Sampling
        // noise again here can leave small pebbles hovering on the ebb.
        float FloorY(Vector3 p)
        {
            int stride = NearColumns+1, first = (Rows+6)*(FarColumns+1);
            if (Mathf.Abs(p.x) > 22)
            {
                first = p.x < 0 ? 0 : first+(Rows+6)*stride;
                stride = FarColumns+1;
            }
            int ix = 0, right = stride-1;
            while (right-ix > 1)
            {
                int mid = (ix+right)/2;
                if (points[first+mid].x < p.x) ix = mid;
                else right = mid;
            }
            float z = Mathf.Clamp((p.z-2.75f)*(Rows/16.25f),0,Rows);
            int iz = Mathf.FloorToInt(z), k = first+iz*stride+ix;
            float u = Mathf.InverseLerp(points[k].x,points[k+1].x,p.x), v = z-iz;
            return points[k].y*(1-Mathf.Max(u,v)) + points[k+stride+1].y*Mathf.Min(u,v)
                + points[k+1].y*Mathf.Max(0,u-v) + points[k+stride].y*Mathf.Max(0,v-u);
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

        // Use a worn dome for loose cobbles and a sheared, bevelled
        // shoulder for pieces still attached to the parent rock.
        void Boulder(Vector3 p, Vector3 size, Quaternion q, int sides, float tint, float kind = Basalt, bool tumbled = false)
        {
            int first = points.Count;
            bool near = Mathf.Abs(p.x) < 19;
            bool broad = size.x > .4f;
            bool round = tumbled || !broad || R(0,1) < .55f;
            bool detail = near && size.x > .195f;
            float wear = round ? R(.72f,1) : R(.189f,.495f);
            if(detail) sides += broad ? 4 : 2;
            float shear = R(-.12f,.16f);
            float rake = R(-.17f,.21f);
            float slope = R(-.21f,.21f);
            float face = R(0,6.28f);
            float cutX = Mathf.Cos(face), cutZ = Mathf.Sin(face);
            for (int i = 0; i < sides; i++)
            {
                float a = (i + R(-.17f,.17f)) * (2 * Mathf.PI / sides);
                Vector2 n = new(Mathf.Cos(a), Mathf.Sin(a));
                float planar = Mathf.Max(.71f, Mathf.Max(Mathf.Abs(n.x), Mathf.Abs(n.y)));
                float radius = Mathf.Lerp(1/planar, 1, wear);
                // A broad conchoidal break on one flank of the stone.
                float projection = cutX*n.x + cutZ*n.y;
                radius = Mathf.Min(radius,(.6f+.27f*wear)/Mathf.Max(.3f,projection));
                profile[i] = n * (radius * R(.91f,1.08f));
                cut[i] = R(-.16f,.16f);
            }

            int levels = detail ? 5 : 3;
            float shoulder = R(.66f,.84f);
            for (int j = 0; j < levels; j++)
            {
                int start = points.Count;
                int band = detail ? j : j*2;
                float r = band switch { 0 => .66f, 1 => .94f, 2 => 1,
                    3 => round ? .81f : .92f, _ => round ? .45f : shoulder*.89f };
                float h = band switch { 0 => broad ? -1.59f : -.96f, 1 => -.29f,
                    2 => detail ? (round ? .16f : .39f) : 0,
                    3 => round ? .62f : .82f, _ => round ? .87f : .95f };
                for (int k = 0; k < sides; k++)
                {
                    Vector2 v = profile[k] * (r*R(.965f,1.036f));
                    float y = h + v.x*rake + v.y*slope + cut[k]*(band == 4 ? .36f : .84f);
                    var local = new Vector3(v.x + h*shear, y, v.y);
                    Point(p + q * Vector3.Scale(size,local),kind,
                        tint * Mathf.Lerp(.48f,1,h * .77f + .38f),wear);
                }
                if (j > 0) Connect(start,sides);
            }
            CloseTop(points.Count - sides,sides,p + q * new Vector3(size.x*shear,size.y,0),kind,tint,wear);
            if (kind == Basalt) SeatStone(first, sides, p);
        }

        // Lower a whole stone instead of planing off its upper vertices.
        // Leave the shoal's escape route below the overhang unobstructed.
        void SeatStone(int first, int sides, Vector3 centre)
        {
            float drop = 0;
            float foot = FloorY(centre) - .025f;
            for(int i = first; i < points.Count; ++i)
            {
                var p = points[i];
                if (i < first+sides && p.y > foot)
                {
                    p.y = foot;
                    points[i] = p;
                }
                bool shoal = p.x > -.46f && p.x < 2.11f && p.z > 8.98f && p.z < 9.84f;
                bool notch = Mathf.Abs(p.x-2.24f) < .285f && Mathf.Abs(p.z-10.38f)<.59f;
                float cap = shoal ? -1.362f : notch ? -1.085f : Mathf.Min(-.21f, BraceLimit(p.x,p.z));
                if (Mathf.Abs(p.x-12) < 1.03f && Mathf.Abs(p.z-7.5f) < .71f)
                    cap = -.533f + .29f*(p.x-12) + .054f*(p.z-7.5f);
                drop = Mathf.Max(drop,p.y-cap);
            }
            int basePoint = points.Count;
            Point(new(centre.x,Mathf.Min(foot,points[first].y),centre.z),Basalt,.47f);
            for (int i = 0; i < sides; ++i)
                Tri(basePoint,first+i,first+(i+1)%sides);
            if (drop <= 0) return;
            for(int i = first; i < points.Count; ++i)
                points[i] -= Vector3.up * drop;
        }

        void Inlet()
        {
            // A long ridge broken in two. The submerged low sill between
            // them is the only direct path from a moderate swell into the pool.
            Slab(new Vector3(-.11f, -.674f, 10.45f), 2.04f, .48f, .265f, .31f, cleft:true);
            // Secondary bedding behind the crown, one deep diagonal joint.
            Slab(new Vector3(-.59f, -.782f, 11.03f), 1.95f, .27f, .193f, .29f);
            Slab(new Vector3(3.48f, -.827f, 10.4f), .78f, .49f, .078f, -.15f);
            Boulder(new(3.67f,-1.09f,10.26f),new(.612f,.454f,.51f),
                Quaternion.Euler(9,17,-9),10,.92f,Basalt,true);
            Boulder(new(2.94f,-1.071f,10.23f),new(.282f,.23f,.32f),
                Quaternion.Euler(0,12,4),9,.76f,Basalt,true);
            Slab(new Vector3(2.24f,-.948f,10.38f),.67f,.435f,0,0,true);
            Slab(new Vector3(.99f, -.789f, 8.21f), 1.41f, .36f, -.125f, .247f);
            Slab(new Vector3(-1.66f, -.713f, 8.6f), 1.01f, .61f, -.113f, -.27f);
            Slab(new Vector3(3.82f, -.732f, 8.95f), 1.21f, .67f, .124f, .317f);
            Slab(new Vector3(3.49f, -.836f, 8.09f), 1.15f, .44f, .178f, .255f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 43; i++)
                {
                    float x = 1.1f + side * R(1.75f, 2.88f);
                    float z = R(8.32f, 10.58f);
                    float r = R(.15f, .525f);
                    var p = new Vector3(x, Mathf.Max(Bed(x, z), -1.41f + .25f*r), z);
                    Boulder(p, new Vector3(r, r * .65f, r * .74f), Quaternion.Euler(0, R(-48, 48), 8*side), 8, R(.69f, 1.33f));
                }
            }
            // Retain a distinct pebbled bed even in the deepest part.
            for (int i = 0; i < 480; i++)
            {
                float x = R(-.84f, 3.04f), z = R(8.55f, 10.19f);
                float r = Mathf.Lerp(.047f,.142f, Mathf.Sqrt(R(0,1)));
                Boulder(new Vector3(x, Bed(x, z) + .023f, z), new Vector3(r, r * R(.49f,.78f), r * R(.52f,.91f)),
                    Quaternion.Euler(0, R(0, 180), 0), 6, R(1.22f, 3.55f));
            }
            for (int i = 0; i < 8; i++)
                Frond(new Vector3(R(2.13f,2.44f),-1.499f,R(9.52f,9.71f)),R(.49f,1.24f),R(-.51f,.2f));
            // Two shorter, denser clumps tucked against the sides of the inlet.
            for (int side = -1; side <= 1; side += 2)
            for(int i = 0; i < 6; i++)
                Frond(new Vector3(1.19f+side*1.59f,-1.507f,9.72f+R(-.06f,.14f)),
                    side*R(.28f,.69f),R(-.23f,.16f));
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

        // Cross-section of exposed basalt. Z is a fraction of the half
        // width, while Y is the vertical drop from the bedding plane in m.
        static readonly Vector2[] SplitProfile =
        {
            new(0,0), new(-.64f,-.002f), new(-.908f,-.004f), new(-.992f,-.039f),
            new(-1.014f,-.218f), new(-1.048f,-.482f), new(-1.092f,-.694f),
            new(-1.143f,-1.12f), new(.91f,-1.12f), new(1.038f,-.62f),
            new(1.066f,-.22f), new(1.002f,-.064f), new(.928f,-.009f), new(.66f,0)
        };

        void SplitSection(int start, Vector3 origin, float length, float radius, float grade,
            float skew, float u, float chip, float groove, float phase, bool shoreward)
        {
            // One broad tilted plane, with local chips confined to the lip.
            // A short cut across the last section leaves a blunt broken nose.
            float toe = Mathf.InverseLerp(-.69f,-1,u);
            float end = Mathf.InverseLerp(.934f,1,u);
            float fall = .149f+.026f*Mathf.Sin(phase);
            float width = radius*(1-.184f*toe-.042f*end+.022f*Mathf.Sin(5*u+phase));
            bool quay = origin.x > 0;
            // The seaward limbs at C-08 break off in steps and eventually
            // dip under the surf, with a wider skirt of basalt below them.
            float dip = shoreward ? .38f*toe : quay ? Mathf.InverseLerp(.534f,1,u) : 0;
            float crack = Bulge(u+.341f+.107f*Mathf.Sin(phase),.168f)
                + .74f*Bulge(u-.248f+.139f*Mathf.Cos(phase),.138f);
            if (quay) width *= 1-.208f*dip-.196f*crack+.093f*Mathf.Sin(8*u+phase);
            else width = Mathf.Min(width,(origin.z+skew*u-9.854f)*.852f);
            // A large chip on the narrow course below the ring still has
            // to leave the upper lip outboard of its next supporting edge.
            float spall = Mathf.Min(.18f*width,.025f*groove+.37f*chip+.049f*Bulge(u-.57f,.101f)+.061f*crack);
            for (int i = 0; i < SplitProfile.Length; ++i)
            {
                var v = SplitProfile[i];
                float split = Mathf.Sin(19*u+phase+v.y*11);
                float rim = i == 2 || i == 3 ? spall : 0;
                float dz = v.x*width + rim + .011f*split*Mathf.Abs(v.x);
                float dx = u*length + .132f*dz + .076f*v.y - end*(.024f+.042f*v.x*v.x);
                float dy = grade*u - fall*dz + v.y - .079f*toe - .028f*end
                    - .014f*groove + .004f*split - (i == 3 ? rim*.63f : rim*.109f);
                if (i == 3) dy -= .011f*split+.013f*crack;
                if (quay)
                {
                    float fracture = .076f*crack + .031f*Mathf.Sin(7*u+phase);
                    dy -= .267f*dip + (shoreward ? .23f*fracture : fracture);
                    // Let the chamfer open and close around the broken tips.
                    if (i == 11) dy -= .044f*split+.048f*crack;
                    if (i == 12) dy -= .016f*split;
                    dz += radius*v.x*Mathf.Min(.793f,-v.y*1.24f);
                    dx -= Mathf.Min(.318f,-v.y*.637f);
                }
                var p = origin + new Vector3(dx,dy,skew*u+dz);
                if (i == 7 || i == 8) p.y = Mathf.Min(p.y,FloorY(p)-.17f);
                points[start+i] = p;
            }
            CopyEdge(start+2);
            CopyEdge(start+3);
            CopyEdge(start+11);
            CopyEdge(start+12);
        }

        void CopyEdge(int i)
        {
            points.Add(points[i]);
            finish.Add(finish[i]);
            relief.Add(relief[i]);
        }

        // Successive cross sections follow the same fault. Closely spaced
        // cuts make a chipped lip, while long intervals leave the crown intact.
        // The low, rounded water gate uses a surveyed centre height.
        void Slab(Vector3 origin, float halfLength, float radius, float grade, float skew,
            bool gate = false, bool cleft = false, bool shoreward = false)
        {
            const int sides = 14;
            // Sample the original marine growth band before splitting the
            // crown. Its random sequence also determines all later gravel.
            System.Span<Vector3> band = stackalloc Vector3[6];
            int sections = 2 * Mathf.CeilToInt(halfLength * 7);
            int previous = -1;
            float twist = R(-.053f,.069f);
            float phase = R(-2.7f,2.7f);
            float cant = R(-.047f,.048f);
            float fracture = R(-.36f,.29f);
            float step = R(.039f,.092f);
            int joint = Mathf.RoundToInt((1+fracture)*sections*.5f);
            for (int j = 0; j <= sections; j++)
            {
                float u = 2f * j / sections - 1;
                float end = Mathf.Pow(Mathf.Abs(u),6);
                float groove = !gate && j == joint ? 1 : 0;
                float shear = !gate && j < joint ? step : 0;
                float flank = .073f * Mathf.Sin(4*u+phase) + .022f * Mathf.Sin(11*u);
                float span = radius * (1-.49f*end+.069f*Mathf.Sin(7*u+phase)-.11f*groove);
                float chip = R(.007f,.057f) + .052f*groove;
                float lift = grade*u + .48f*flank + R(-.016f,.018f)
                    - end*(u<0 ? .185f : .054f) - shear - groove*.074f;
                int start = points.Count;
                for (int i = 0; i < sides; i++)
                {
                    // Negative Z faces the player. Preserve a sharp arris on
                    // that side and a wave-cut lip on the ocean side.
                    Vector2 cross = i switch {
                        0 => new(0,0), 1 => new(-.48f,-.008f), 2 => new(-.79f,-chip*.4f),
                        3 => new(-.96f,-chip-.029f), 4 => new(-.995f,-.2f),
                        5 => new(-.96f,-.48f), 6 => new(-1.09f,-.69f),
                        7 => new(-1.15f,-1.12f), 8 => new(.91f,-1.12f),
                        9 => new(.99f,-.59f), 10 => new(1.04f,-.247f),
                        11 => new(.97f,-.13f), 12 => new(.81f,-.062f),
                        _ => new(.56f,-.018f)
                    };
                    float x = u * halfLength + cross.x*(gate ? 0 : .087f) + cross.y*.074f;
                    float z = skew*u + cross.x*span + flank + R(-.018f,.018f);
                    float y = lift+cross.y+cross.x*(cant+twist*u)+R(-.007f,.007f);
                    if (origin.z > 10 && origin.x < 0 && origin.x + halfLength > 1)
                        z = Mathf.Max(z,9.845f-origin.z);
                    if (gate)
                    {
                        z = cross.x*span;
                        y = cross.y-.077f*end-.045f*cross.x*cross.x;
                    }
                    else
                    {
                        y -= end*(.045f+.099f*cross.x*cross.x);
                        x -= u*end*cross.x*cross.x*.073f;
                    }
                    var p = origin + new Vector3(x,y,z);
                    if (i == 7 || i == 8) p.y = Mathf.Min(p.y, FloorY(p)-.17f);
                    Point(p,Basalt,.948f-.91f*shear+R(-.04f,.04f),.07f,.49f*groove);
                }
                int row = (j%2)*3;
                for (int k = 0; k < 3; ++k) band[row+k] = points[start+3+k];
                if (cleft) SplitSection(start,origin,halfLength,radius,grade,skew,u,chip,groove,phase,shoreward);
                if (j > 0) Connect(start,sides,previous,cleft);
                if (j == 0 || j == sections)
                {
                    int border = start;
                    if (cleft)
                    {
                        border = points.Count;
                        for (int k = 0; k < sides; ++k) CopyEdge(start+k);
                    }
                    int cap = points.Count;
                    var centre = cleft ? Vector3.Lerp(points[start+5],points[start+9],.5f)
                        : origin + new Vector3(u*halfLength-.039f,-.53f+lift,skew*u+flank);
                    Point(centre,Basalt,.8f);
                    for(int k = 0; k < sides; k++)
                    {
                        int a = border+k, b = border+(k+1)%sides;
                        if(j == 0) Tri(cap,a,b);
                        else Tri(cap,b,a);
                    }
                }
                // Use the previous ring's actual base. Caps and colonies also
                // append vertices, so start-sides need not be on this surface.
                if (j > 0 && !gate && Mathf.Abs(origin.x)<7.5f && R(0,1)<.61f)
                {
                    int k = R(0,1)<.32f ? 3 : 4;
                    int last = k-row;
                    Vector3 a = band[last], b = band[row+k-3], c = band[last+1];
                    var normal = Vector3.Cross(b-a,c-a).normalized;
                    if(normal.z<-.23f)
                    {
                        Vector3 p = points[previous+k], q = points[start+k], r = points[previous+k+1];
                        var faceNormal = Vector3.Cross(q-p,r-p).normalized;
                        int count = (int)R(3,10);
                        for(int n = 0; n < count; n++)
                        {
                            float s = R(.05f,.925f);
                            float t = R(0,1-s);
                            var anchor = a + s*(b-a) + t*(c-a);
                            if(anchor.y > -.994f && anchor.y < -.689f)
                                Barnacle(p + s*(q-p) + t*(r-p),faceNormal);
                        }
                    }
                }
                previous = start;
            }
        }

        void Barnacle(Vector3 p, Vector3 normal)
        {
            float r = R(.009f,.026f);
            Quaternion q = Quaternion.FromToRotation(Vector3.back,normal);
            int start = points.Count;
            float tint = R(.44f,.76f);
            for (int i = 0; i < 3; ++i)
            {
                for (int k = 0; k < 5; ++k)
                {
                    float a = k*2*Mathf.PI/5;
                    float s = i == 0 ? r : .51f*r;
                    var local = new Vector3(s*Mathf.Cos(a),s*Mathf.Sin(a),
                        i==0 ? .34f*r : i==1 ? -1.08f*r : -.52f*r);
                    Point(p + q*local,Shell,i==2 ? .105f : tint);
                }
                if(i>0) Connect(start+5*i,5);
            }
        }

        void Frond(Vector3 p, float length, float fan)
        {
            float phase = R(0, 6);
            for (int i = 0; i <= 20; i++)
            {
                float u = i / 20f;
                float width = (.028f+.013f*Mathf.Sin(phase+u*7))*Mathf.Pow(1-u,.35f)+.003f;
                float twist = phase + u*7 + Mathf.Sin(u*9+phase)*.76f;
                var centre = p + new Vector3(-u*length,.201f*Mathf.Sqrt(u)+.042f*u*Mathf.Sin(twist),
                    u*fan+.074f*u*Mathf.Sin(twist*.7f));
                Vector3 offset = new Vector3(0,Mathf.Cos(twist),Mathf.Sin(twist))*width;
                if (centre.x>-.04f && centre.x<2.02f && centre.z>8.99f && centre.z<9.92f)
                    centre.y = Mathf.Min(centre.y,-1.346f-.105f*u*u-Mathf.Abs(offset.y));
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
            var top = new Vector3(12,-.526f,7.5f);
            var q = Quaternion.Euler(-7,-13,17);
            // Toe of the overturned block disappears into a bed of rubble.
            // Leave the uphill arris and the two shackle bosses fully exposed.
            Boulder(new(10.86f,-1.023f,7.24f),new(.49f,.238f,.41f),
                Quaternion.Euler(11,23,12),10,.91f,Basalt,true);
            Boulder(new(11.35f,-1.071f,8.09f),new(.379f,.214f,.33f),
                Quaternion.Euler(7,-17,6),9,.85f,Basalt,true);
            Boulder(new(12.34f,-1.16f,8.25f),new(.74f,.44f,.59f),
                Quaternion.Euler(0,11,8),9,.84f);
            // A chipped corner towards the eye and a smaller loss along the
            // top edge. The recess is wider on the cap than at its buried toe.
            Vector2[] outline =
            {
                new(1.13f,.42f), new(.94f,.66f), new(.41f,.66f), new(.35f,.599f),
                new(.19f,.637f), new(.11f,.661f), new(-.78f,.66f), new(-1.03f,.48f),
                new(-1.12f,.29f), new(-1.12f,-.18f), new(-1.07f,-.26f), new(-1.085f,-.36f),
                new(-.93f,-.57f), new(-.78f,-.609f), new(-.669f,-.68f), new(.95f,-.68f), new(1.13f,-.57f)
            };
            for (int j = 0; j < 5; j++)
            {
                int start = points.Count;
                float depth = j switch { 0 => -1.45f, 1 => -.37f, 2 => -.124f, 3 => -.04f, _ => 0 };
                for (int k = 0; k < outline.Length; k++)
                {
                    bool broken = k is 3 or 10 or 11 or 12 or 13;
                    float loss = broken ? j switch { 2 => .04f, 3 => .095f, 4 => .131f, _ => 0 } : 0;
                    Vector2 v = outline[k] * ((j == 4 ? .949f : R(.991f,1.009f))-loss);
                    float y = depth-(broken && (j==2 || j==3) ? R(.023f,.078f) : 0);
                    Point(top + q * new Vector3(v.x,y,v.y),Concrete,broken ? R(.55f,.88f) : R(.88f,1.06f));
                    relief[relief.Count-1] = v;
                }
                if (j > 0) Connect(start,outline.Length);
            }
            CloseTop(points.Count - outline.Length,outline.Length,top,Concrete,1);
            // The steel ring sits against the concrete at the far rim.
            // Its near edge threads through the crown of the eye staple.
            Vector3 anchor = top + q*new Vector3(-.22f,.042f,.02f);
            Torus(anchor + q*new Vector3(.246f,.005f,0),q*Quaternion.Euler(0,0,-1.33f),.251f,.041f);
            Torus(anchor,q*Quaternion.Euler(0,0,90),.095f,.033f);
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
