using System.Collections.Generic;
using UnityEngine;
using static BORis.FirstArrival.Coat;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        // The shell, colliders, moving leaf, contacts and thresholds still belong
        // to CoastalWorkshop. All measurements below use its corridor floor datum.
        Material interiorEnamel;
        Texture2D enamelTiles, lampTiles;
        readonly List<Mesh> interiorMeshes = new();
        Transform doorLever;
        WorkshopDoor swingDoor;

        // The grille, rub rail and its bolt heads travel with the steel leaf.
        // All of them fit inside the slot, from z = .862 to .991 in the cabin.
        // CorridorStart marks the rider, the portal stays at the hall threshold.
        public const float RiderSetback = 1.64f;
        const float GateTrack = RiderSetback + .962f;
        const float GateJamb = 1.37f;
        const float LeafHalf = .738f;
        static Vector3 GatePosition(int side, float travel) =>
            new(side * Mathf.Lerp(LeafHalf+.004f, 2.192f, travel), 1.17f, GateTrack);

        void PrepareInterior()
        {
            swingDoor = session.Opening.EntryDoor;
            var portal = swingDoor.transform.parent;
            var hall = portal.parent.Find("Freight lift and corridor");
            foreach (Transform child in hall)
            {
                if (child.TryGetComponent<Renderer>(out var old)) old.enabled = false;
                if (child.TryGetComponent<Light>(out var pool)) pool.enabled = false;
                if (child.name == "Lift jamb" && child.TryGetComponent<BoxCollider>(out var jamb))
                {
                    // Keep the eye clear of the return when hugging the jamb.
                    float width = 2 * (Mathf.Abs(child.localPosition.x) - GateJamb);
                    jamb.size = new(width / child.localScale.x, jamb.size.y, .338f / child.localScale.z);
                }
            }
            foreach (var old in portal.GetComponentsInChildren<MeshRenderer>()) old.enabled = false;
            portal.parent.Find("Stencil workshop").gameObject.SetActive(false);
            session.Opening.transform.Find("Door locator").gameObject.SetActive(false);

            Glazes();
            Cabin(hall);
            Gate(leftDoor, -1);
            Gate(rightDoor, 1);
            Passage(hall);
            FactoryDoor(hall);
        }

        void UpdateInterior()
        {
            if (swingDoor == null) return;
            UpdateFreight();
            float angle = Mathf.Sin(Mathf.Clamp01(swingDoor.OpenFraction * 3) * Mathf.PI);
            doorLever.localRotation = Quaternion.Euler(0, 0, -17 * angle);
        }

        void DisposeInterior()
        {
            DisposePost();
            foreach (var mesh in interiorMeshes) Destroy(mesh);
            if (cartShade != null) Destroy(cartShade);
            if (enamelTiles != null) Destroy(enamelTiles);
            if (lampTiles != null) Destroy(lampTiles);
        }

        static void WarmPool(Transform parent, Vector3 where, float power, float range, Vector3 cone = default)
        {
            var light = Group("Tungsten", parent, where).gameObject.AddComponent<Light>();
            light.range = range;
            light.intensity = power;
            light.color = new(1f, .785f, .55f);
            light.type = cone == default ? LightType.Point : LightType.Spot;
            if (cone == default) return;
            light.transform.localRotation = Quaternion.LookRotation(cone, Vector3.forward);
            light.spotAngle = 102;
            light.innerSpotAngle = 48;
        }

        static void Mark(Transform parent, string value, Vector3 point, float width, bool lit = false)
        {
            var tag = Sign(parent, value, point, width, lit ? new(1, .795f, .49f) : new(.126f, .071f, .039f));
            tag.GetComponentInChildren<UnityEngine.UI.Text>().fontStyle = FontStyle.Bold;
        }

        // One shared pair of atlases keeps the enamel, aged fittings, the
        // rubber dots and the lit glass in the same draw per moving part.
        internal enum Coat
        {
            Dark, Iron, Rubber, Jade, Lacquer, Slate, Pipe, Bronze,
            Brass, Ochre, Alloy, Cream, Sand, Cord, Grip, Stone,
            StoneB, StoneC, Tile, TileB, TileC, Honey, Bulb, MutedLight, Linen,
            GraphiteRubber, GaugeFace, ClearKey, RunKey, TargetLegend, LandingLegend, ShaftLegend,
            FloorKey = 32, DrumFace = 53, CartEnamel = 63
        }

        const int TilePixels = 96, Columns = 8, Rows = 4;

        void Glazes()
        {
            int[] paints =
            {
                0x130f10, 0x323639, 0x382f2b, 0x244742, 0x39605a, 0x354c5b, 0x275350, 0xb97b3f,
                0xefab4c, 0xdf9139, 0x816f58, 0xf1d2ac, 0xc1a484, 0x923926, 0x483d37, 0x8a7869,
                0x937969, 0x856f60, 0xe1c4ab, 0xd9bca3, 0xe7c9b3, 0xf59632, 0xffdd89, 0xad875b, 0xac9987
            };
            int width = Columns * TilePixels, height = Rows * TilePixels;
            var albedo = new Color32[width * height];
            var glow = new Color32[albedo.Length];
            var random = new System.Random(708);
            for (int k = 0; k < paints.Length; k++)
            {
                var coat = (Coat)k;
                Color dye = new Color32((byte)(paints[k] >> 16), (byte)(paints[k] >> 8), (byte)paints[k], 255);
                float power = coat switch
                {
                    Bulb => 1f, Honey => .491f, MutedLight => .35f, Dark => 0,
                    _ => .136f
                };
                for (int y = 0; y < TilePixels; y++)
                for (int x = 0; x < TilePixels; x++)
                {
                    float u = x / (TilePixels - 1f), v = y / (TilePixels - 1f);
                    float edge = Mathf.Min(Mathf.Min(u, v), Mathf.Min(1 - u, 1 - v));
                    float fleck = (float)random.NextDouble();
                    float grain = (fleck - .5f) * .053f;
                    float shade = Mathf.Min(.335f, edge * 4.2f) + .644f;
                    var surface = dye;
                    if (coat == Grip)
                    {
                        float tx = x % 24 - 12, ty = y % 24 - 12;
                        float d = tx * tx + ty * ty;
                        shade = d > 102 ? .73f : d > 79 ? .83f + tx * .033f : 1;
                    }
                    else if (coat == Honey)
                        shade = 1.1f - .331f * (u - .5f) * (u - .5f);
                    else if (coat is Jade or Lacquer or Pipe or Slate)
                    {
                        float p = Mathf.PerlinNoise(u * 8, v * 9 + k);
                        grain += .111f * (p - .5f);
                        float worn = Mathf.SmoothStep(0, 1, (.066f * p - edge) * 66);
                        surface = Color.Lerp(dye, new(.756f, .411f, .199f), worn * (.23f + .185f * fleck));
                    }
                    else if (coat is Stone or StoneB or StoneC)
                        grain += .165f * (Mathf.PerlinNoise(u * 3 + k, v * 3) - .5f);
                    int pixel = (k / Columns * TilePixels + y) * width + k % Columns * TilePixels + x;
                    Color tint = surface * (grain + shade);
                    albedo[pixel] = tint;
                    glow[pixel] = tint * power;
                }
            }
            Texture2D Make(Color32[] pixels, string label)
            {
                var map = new Texture2D(width, height, TextureFormat.RGB24, true) { name = label };
                map.SetPixels32(pixels);
                map.Apply(true, true);
                return map;
            }
            interiorEnamel = Paint(0xffffff, 2.28f);
            interiorEnamel.name = "Lift and corridor enamel";
            enamelTiles = Make(albedo, "Enamel colour");
            lampTiles = Make(glow, "Enamel practicals");
            interiorEnamel.SetTexture("_BaseMap", enamelTiles);
            interiorEnamel.SetTexture("_EmissionMap", lampTiles);
        }

        // Extrude a convex section, round the silhouette on stamped pieces and
        // merge the small hardware into the same mesh as its supporting panel.
        sealed class Mould
        {
            readonly bool freight;
            public Mould(bool freight = false) => this.freight = freight;

            readonly List<Vector3> vertices = new();
            readonly List<Vector2> uv = new();
            readonly List<int> triangles = new();
            readonly Vector2[] section = new Vector2[64];

            public void Bake(FirstArrival arrival, Transform parent)
            {
                var mesh = new Mesh { name = parent.name };
                if (vertices.Count >= 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                if (freight) mesh.RecalculateTangents();
                mesh.UploadMeshData(true);
                arrival.interiorMeshes.Add(mesh);
                parent.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                parent.gameObject.AddComponent<MeshRenderer>().sharedMaterial = freight ? arrival.freightSteel : arrival.interiorEnamel;
            }

            public void Panel(float x, float y, float z, float w, float h, float depth,
                Coat coat, float round = 0, Quaternion rotation = default)
            {
                if (rotation.Equals(default(Quaternion))) rotation = Quaternion.identity;
                int count = 0;
                for (int i = 0; i < 4; i++)
                {
                    int dx = i == 0 || i == 3 ? 1 : -1, dy = i < 2 ? 1 : -1;
                    Vector2 corner = new(dx * (w * .5f - round), dy * (h * .5f - round));
                    if (round == 0) section[count++] = corner;
                    else for (int j = 0; j <= 3; j++)
                    {
                        float angle = (i * 3 + j) * Mathf.PI / 6;
                        section[count++] = corner + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * round;
                    }
                }
                Extrude(new(x, y, z), rotation, count, w, h, depth, coat, 1);
            }

            public void Stud(float x, float y, float z, float radius, Coat coat, int sides = 8)
                => Tube(new(x, y, z - .009f), new(x, y, z + .009f), radius, coat, sides);

            public void Dial(float y, float z, float r, Coat coat)
            {
                for (int i = 0; i <= 32; i++)
                    section[i] = new Vector2(Mathf.Cos(i * Mathf.PI / 32), Mathf.Sin(i * Mathf.PI / 32)) * r;
                Extrude(new(0, y, z), Quaternion.identity, 33, r * 2, r * 2, .019f, coat, 1);
            }

            public void Tube(Vector3 from, Vector3 to, float radius, Coat coat, int sides = 8, float endRadius = 0)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a = 2 * Mathf.PI * i / sides;
                    section[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                }
                var axis = to - from;
                Extrude((from + to) * .5f, Quaternion.FromToRotation(Vector3.forward, axis), sides,
                    2 * radius, 2 * radius, axis.magnitude, coat, endRadius > 0 ? endRadius / radius : 1);
            }

            // Closed, rolled light surround. One continuous profile avoids the
            // visible seams produced by a chain of capped cylinders in each corner.
            public void WindowRim(float x, float y, float w, float h, float radius, int side)
            {
                const int segments = 8;
                const int count = (segments + 1) * 4;
                for (int corner = 0; corner < 4; corner++)
                for (int j = 0; j <= segments; j++)
                {
                    float angle = (corner + (float)j / segments) * Mathf.PI * .5f;
                    section[corner * (segments+1) + j] = new(Mathf.Cos(angle), Mathf.Sin(angle));
                }
                Vector3 Point(int i, float offset, float depth)
                {
                    int q = i / (segments + 1);
                    return new(x + (q == 0 || q == 3 ? 1 : -1) * (w-radius) + section[i].x * (radius+offset),
                        y + (q < 2 ? 1 : -1) * (h-radius) + section[i].y * (radius+offset), side * depth);
                }
                void Band(float outer, float z0, float inner, float z1, Coat coat)
                {
                    var tile = new Vector2((int)coat % Columns + .5f, (int)coat / Columns + .5f);
                    int start = vertices.Count;
                    for (int i=0; i<count; i++)
                    {
                        var a=Point(i,outer,z0);
                        var b=Point(i,inner,z1);
                        vertices.Add(a);
                        vertices.Add(b);
                        uv.Add((tile + new Vector2((a.x-x)*2.4f,(a.y-y)*.56f))/Columns);
                        uv.Add((tile + new Vector2((b.x-x)*2.4f,(b.y-y)*.56f))/Columns);
                        int p = start + 2*i, q = start + 2*((i+1)%count);
                        if (side<0) (p,q)=(q,p);
                        triangles.Add(p); triangles.Add(q); triangles.Add(p+1);
                        triangles.Add(q); triangles.Add(q+1); triangles.Add(p+1);
                    }
                }
                Band(.025f,.027f,.022f,.035f,Rubber);
                Band(.022f,.035f,.015f,.042f,Alloy);
                Band(.015f,.042f,-.008f,.042f,Bronze);
                Band(-.008f,.042f,-.014f,.036f,Alloy);
                Band(-.014f,.036f,-.014f,.003f,Dark);
            }

            void Extrude(Vector3 point, Quaternion orientation, int count, float w, float h, float depth,
                Coat coat, float scale)
            {
                var dz = orientation * Vector3.forward * (depth * .5f);
                var start = point - dz;
                var end = point + dz;
                var tile = new Vector2((int)coat % Columns + .5f, (int)coat / Columns + .5f);
                // The tread sits one row below the emissive lamp in the freight atlas.
                // Extra padding keeps its reflection dark at shallow hallway angles.
                float tileSpan = freight && coat == Grip ? .75f : .946f;
                void Add(Vector3 position, float u, float v)
                {
                    vertices.Add(position);
                    uv.Add(new((tile.x + tileSpan * u) / Columns, (tile.y + tileSpan * v) / (freight ? 8 : Rows)));
                }
                void Tri(int a, int b, int c)
                {
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                }
                // Stamp a bevel between the painted face and folded return.
                float bevel = freight && depth > .009f && Mathf.Min(w,h) > .026f && scale == 1
                    ? Mathf.Min(.0042f, Mathf.Min(.21f * depth, .085f * Mathf.Min(w,h))) : 0;
                Vector3 inset = orientation * Vector3.forward * bevel;
                int cap = vertices.Count;
                Add(start, 0, 0);
                Add(end, 0, 0);
                for (int i = 0; i < count; i++)
                {
                    var p = section[i];
                    Vector3 v = orientation * new Vector3(p.x * (1 - 2*bevel/w), p.y * (1 - 2*bevel/h), 0);
                    Add(start + v, p.x / w, p.y / h);
                    Add(end + scale * v, p.x / w, p.y / h);
                }
                // Narrow end faces should sample within their tile even at
                // grazing angles, without picking up neighbouring lightmaps.
                float edge = coat is Grip or Stone or StoneB or StoneC ? .5f : .085f;
                for (int i = 0; i < count; i++)
                {
                    int a = cap + 2 + 2 * i;
                    int b = cap + 2 + 2 * ((i + 1) % count);
                    Tri(cap, b, a);
                    Tri(cap + 1, a + 1, b + 1);
                    if (bevel > 0)
                    {
                        var v = orientation * (Vector3)section[i];
                        var wv = orientation * (Vector3)section[(i+1) % count];
                        int rim = vertices.Count;
                        Add(vertices[a], -.27f, -.15f);
                        Add(vertices[b], .27f, -.15f);
                        Add(start + wv + inset, .27f, .15f);
                        Add(start + v + inset, -.27f, .15f);
                        Add(end + v - inset, -.27f, -.15f);
                        Add(end + wv - inset, .27f, -.15f);
                        Add(vertices[b + 1], .27f, .15f);
                        Add(vertices[a + 1], -.27f, .15f);
                        for (int step = rim; step < rim + 8; step += 4)
                        {
                            Tri(step, step+1, step+2);
                            Tri(step, step+2, step+3);
                        }
                        a = rim+3;
                        b = rim+2;
                        int wall = vertices.Count;
                        Add(vertices[a], -edge, -edge);
                        Add(vertices[b], edge, -edge);
                        Add(vertices[rim+5], edge, edge);
                        Add(vertices[rim+4], -edge, edge);
                        Tri(wall, wall+1, wall+2);
                        Tri(wall, wall+2, wall+3);
                        continue;
                    }
                    int index = vertices.Count;
                    Add(vertices[a], -edge, -edge);
                    Add(vertices[b], edge, -edge);
                    Add(vertices[b + 1], edge, edge);
                    Add(vertices[a + 1], -edge, edge);
                    Tri(index, index + 1, index + 2);
                    Tri(index, index + 2, index + 3);
                }
            }
        }
    }
}
