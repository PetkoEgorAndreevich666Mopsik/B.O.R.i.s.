using System.IO;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using Surface = BORis.WarehouseDust.Surface;

namespace BORis
{
    // A-001. Match ArtSource/Mira/build_mira.py in millimetres. Baking all six
    // masks once keeps the procedural noise out of the customer's arrival.
    public static class MiraDustAtlas
    {
        const string Path = "Assets/_Project/Resources/MiraDust.png";

        public static void Rebuild()
        {
            const int size = WarehouseDust.Size;
            var atlas = new Texture2D(size, size * (int)Surface.None, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[size * size];
                for (int i = 0; i < (int)Surface.None; i++)
                {
                    Paint((Surface)i, size, pixels);
                    atlas.SetPixels32(0, i * size, size, size, pixels);
                }
                File.WriteAllBytes(Path, atlas.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(atlas); }
            AssetDatabase.ImportAsset(Path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(Path);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        static float Fade(float value, float start, float end) =>
            SmoothStep(0, 1, InverseLerp(start, end, value));

        static float Spot(float u, float v, float cx, float cy, float rx, float ry)
        {
            float x = (u - cx) / rx, y = (v - cy) / ry;
            return Exp(-x * x - y * y);
        }

        static float Layers(float x, float y) =>
            .39f * PerlinNoise(x, y) + .27f * PerlinNoise(x * 2.63f, y * 2.63f)
            + .21f * PerlinNoise(x * 7.14f, y * 7.14f) + .13f * PerlinNoise(x * 18.7f, y * 18.7f);

        static void Paint(Surface surface, int size, Color32[] pixels)
        {
            int zone = (int)surface;
            var random = new System.Random(297 + zone);
            Color dark = new(.29f, .244f, .186f), light = new(.556f, .445f, .322f);
            // The low panels are much wider than their height. Keep the grains
            // round in world space and soften the ends of the deposits.
            bool strip = surface == Surface.Plinth || surface == Surface.Shelf;
            float scaleX = strip ? 2.48f : 1;
            float scaleY = surface == Surface.Plinth ? .61f : surface == Surface.Shelf ? .36f : 1;
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                float u = (i + .5f) / size, v = (j + .5f) / size;
                float a = Layers(15 + zone + u * 4.73f * scaleX, 69 + v * 4.17f * scaleY) - .5f;
                float b = Layers(7 + u * 12.1f * scaleX, 20 + zone + v * 13 * scaleY) - .5f;
                float grain = (float)random.NextDouble();
                float x = u + (a * .13f + b * .09f) / scaleX, y = v + (b * .11f + a * .05f) / scaleY;
                float drift = a * 1.4f + b * .82f;
                float edge = Fade(Min(Min(u, 1 - u), Min(v, 1 - v)), .002f, .036f);
                float amount = surface switch
                {
                    Surface.Panel => Panel(u, v, x, y, a, b, drift),
                    Surface.Filter => Filter(u, v, x, y, drift),
                    Surface.Frame => Frame(u, v, x, y, a, drift),
                    Surface.Sticker => Sticker(u, v, x, y, drift),
                    Surface.Shelf => Shelf(x, y, drift),
                    _ => Plinth(x, y, drift)
                };
                Color tint = Color.Lerp(dark, light, .36f + .7f * b + .42f * (grain - .5f));
                if (surface == Surface.Sticker || surface == Surface.Plinth || surface == Surface.Shelf)
                    tint = Color.Lerp(tint, new Color(.76f, .62f, .46f), surface == Surface.Sticker ? .46f : .59f);
                float speck = grain > .976f ? .28f : 0;
                tint.a = edge * Clamp01(amount * (.96f + (grain - .5f) * .42f) + speck * Fade(amount, .09f, .23f));
                if (tint.a < .075f) tint.a = 0;
                pixels[i + j * size] = tint;
            }
            if (surface == Surface.Filter) AddFibres(size, pixels, random);
        }

        static float Panel(float u, float v, float x, float y, float a, float b, float drift)
        {
            float mmX = Abs((u - .5f) * 522), mmY = (v - .5f) * 422 + 8;
            float rim = 200 - .27f * mmY - mmX;
            float edge = Fade(Min(rim, 211 + mmY), 107, 5);
            float low = Fade(y, .29f, .015f);
            float screw = Max(Spot(mmX, mmY, 170, 10, 39, 43), Spot(mmX, mmY, 200, -150, 46, 39));
            float top = Spot(mmX, mmY, 0, 152, 95, 24);
            float field = Spot(x, y, .29f, .67f, .29f, .24f) + Spot(x, y, .7f, .37f, .34f, .3f)
                + .6f * Spot(x, y, .29f, .2f, .26f, .18f);
            // Boxes dragged across the chest leave a polished diagonal path.
            float worn = Fade(Abs(v - .52f + .17f * (u - .5f) + .04f * a + .008f * b), .098f, .067f)
                * Fade(Abs(u - .5f), .34f, .27f);
            float streak = PerlinNoise(2 + u * 5, 20 + (v + .17f * u) * 127);
            float haze = Clamp01(.11f + .59f * field + drift);
            float lines = Clamp01(edge * .82f + .23f * low + .31f * screw + .8f * top + drift * 1.46f - .14f);
            return Clamp01(.66f * haze + .83f * lines + .12f * low) * (1 - worn * (.57f + .48f * streak))
                * Fade(rim, -1, 4) * Fade(mmY, 195, 158) * Fade(y + a * .09f, -.03f, .123f);
        }

        static float Filter(float u, float v, float x, float y, float drift)
        {
            float groove = .5f + .5f * Cos((u - .5f) * 226 / 19 * 2 * PI);
            float groups = .97f * Spot(x, y, .19f, .57f, .125f, .46f)
                + .85f * Spot(x, y, .73f, .33f, .2f, .42f) + .71f * Spot(x, y, .88f, .78f, .128f, .28f);
            float trails = PerlinNoise(37 + u * 29, 63 + v * 1.8f);
            return Clamp01(.74f * groups + .45f * groove + .33f * trails + drift - .25f);
        }

        static void AddFibres(int size, Color32[] pixels, System.Random random)
        {
            // The filter is 226 x 266 mm with a 19 mm pleat pitch. Fragments
            // catch at the lip of a dusty fold and bend out across its face.
            var mm = new Vector2(226, 266) / size;
            float Pick(float lo, float hi) => Lerp(lo, hi, (float)random.NextDouble());
            foreach (int fold in new[] { -5, -4, -3, 2, 3, 4, 5 })
            for (int band = 0; band < 4; band++)
            {
                int side = random.Next(2) == 0 ? -1 : 1;
                var root = new Vector2(113 + fold * 19 + side * Pick(1, 3), 24 + band * 56 + Pick(0, 47));
                byte deposit = pixels[(int)(root.x / mm.x) + (int)(root.y / mm.y) * size].a;
                if (deposit < 102 || random.Next(5) == 0) continue;
                float angle = Pick(.19f, .91f);
                var axis = new Vector2(side * Sin(angle), (random.Next(2) == 0 ? -1 : 1) * Cos(angle));
                float length = Pick(11, 24);
                float curl = Pick(-2.7f, 2.7f);
                float width = Pick(1.05f, 1.96f);
                Shred(root, axis, length, width, curl, Pick(.1f, .5f));
                // Strands separate as the top ply tears away. Keep the roots
                // together and scatter the lighter ends in the flow of air.
                for (int i = 0; i < deposit / 80; i++)
                {
                    float spread = Pick(-.44f, .44f);
                    var strand = axis + Vector2.Perpendicular(axis) * spread;
                    Shred(root, strand.normalized, length * Pick(.49f, 1.17f), Pick(.49f, .94f),
                        curl + Pick(-.84f, .84f), Pick(.57f, 1));
                }
                Shred(root + new Vector2(side * Pick(2, 8), Pick(-9, 9)),
                    Vector2.Perpendicular(axis), Pick(2, 5), Pick(.6f, 1.3f), .4f, Pick(0, .7f));
            }

            void Shred(Vector2 root, Vector2 axis, float length, float width, float curl, float shade)
            {
                var tangent = Vector2.Perpendicular(axis);
                float recess = Vector2.Dot(tangent, new Vector2(.72f, -.83f));
                float reach = length + width + Abs(curl) + 2;
                int x0 = Max(0, FloorToInt((root.x - reach) / mm.x));
                int y0 = Max(0, FloorToInt((root.y - reach) / mm.y));
                int x1 = Min(size, CeilToInt((root.x + reach) / mm.x));
                int y1 = Min(size, CeilToInt((root.y + reach) / mm.y));
                for (int y = y0; y < y1; ++y)
                for (int x = x0; x < x1; ++x)
                {
                    var p = new Vector2((x + .5f) * mm.x, (y + .5f) * mm.y) - root;
                    float t = Vector2.Dot(p, axis) / length;
                    if (t < 0 || t > 1) continue;
                    float across = Vector2.Dot(p, tangent) - curl * Sin(5 * t);
                    float rough = PerlinNoise(11 + t * length * .56f, root.y);
                    float radius = width * (.17f + 1.6f * rough) * (1 - t * t * t);
                    float cover = Clamp01(.5f + radius - Abs(across)) * Fade(t, 0, .29f);
                    float shadow = Clamp01(1.35f + radius - Abs(across - recess)) * Sin(PI * t);
                    if (cover + shadow <= 0) continue;
                    int index = x + y * size;
                    Color dust = pixels[index];
                    Color baseTone = Color.Lerp(dust, new Color(.19f, .12f, .07f), .4f * shadow);
                    float light = shade - .27f * recess * across / width + .4f * (rough - .5f) + .26f * t;
                    Color paper = Color.Lerp(new Color(.39f, .25f, .13f), new Color(.90f, .75f, .54f), light);
                    pixels[index] = Color.Lerp(baseTone, paper, cover * .95f);
                }
            }
        }

        static float Frame(float u, float v, float x, float y, float a, float drift)
        {
            float ridge = Fade(y + .04f * a, .68f, .09f);
            float diffuse = Spot(x, y, .32f, .54f, .35f, .55f) + .51f * Spot(x, y, .76f, .39f, .2f, .22f);
            return Clamp01(.48f * diffuse + .64f * ridge - .13f + drift) * Fade(x, 1, .7f)
                * Fade(u, 0, .156f) * Fade(v, 1, .74f) * Fade(y + .4f * a, -.02f, .23f);
        }

        static float Sticker(float u, float v, float x, float y, float drift)
        {
            float contact = Spot(x, y, .43f, .37f, .46f, .36f) + .28f * Spot(x, y, .7f, .65f, .25f, .3f);
            return Clamp01(.89f * contact + .14f + drift) * Fade(Max(Abs(u - .5f), Abs(v - .5f)), .405f, .335f);
        }

        static float Shelf(float x, float y, float drift)
        {
            float piles = Spot(x, y, .22f, .38f, .17f, .28f) + Spot(x, y, .68f, .35f, .18f, .38f);
            return Clamp01(.76f * piles + .34f * Fade(y, .83f, .18f) + 1.15f * drift)
                * Fade(y, .03f, .24f) * Fade(y, .96f, .64f) * Fade(Abs(x - .5f), .46f, .30f);
        }

        static float Plinth(float x, float y, float drift)
        {
            float wheels = Spot(x, y, .12f, .55f, .095f, .41f) + Spot(x, y, .89f, .38f, .12f, .31f);
            float lip = Fade(y, .37f + .07f * Sin(16 * x), .12f);
            return Clamp01(.55f * wheels + .72f * lip + 1.13f * drift) * Fade(y, .01f, .18f)
                * Fade(y, .87f, .46f) * Fade(Abs(x - .5f), .46f, .32f);
        }
    }
}
