using UnityEngine;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        // A small faded print, composed in pixels so the old harbour stays with
        // the suitcase even when the live weather and the hour of day change.
        static Texture2D Harbour()
        {
            const int width = 384, height = 246, horizon = 113;
            var film = new Color32[width * height];
            var random = new System.Random(7);
            static Color32 Dye(int r, int g, int b) => new((byte)r, (byte)g, (byte)b, 255);
            var ink = Dye(53, 58, 59);
            var ochre = Dye(193, 96, 62);
            var cream = Dye(249, 222, 172);
            var light = Dye(255, 246, 196);
            var blue = Dye(70, 108, 115);
            void Paint(int x, int y, int w, int h, Color32 color)
            {
                for (int row = Mathf.Max(y, 0); row < Mathf.Min(y + h, height); row++)
                for (int i = Mathf.Max(x, 0); i < Mathf.Min(x + w, width); i++)
                    film[row * width + i] = color;
            }
            for (int y = 0; y < height; y++)
            {
                Color32 tint = y < horizon ? Color32.Lerp(blue, Dye(160, 182, 170), y / (float)horizon)
                    : Color32.Lerp(cream, Dye(95, 139, 154), (y - horizon) / 133f);
                Paint(0, y, width, 1, tint);
            }
            for (int i = -33; i <= 33; i++)
            {
                int span = Mathf.RoundToInt(Mathf.Sqrt(1089 - i * i));
                Paint(261 - span, 164 + i, span * 2, 1, light);
            }
            for (int i = 0; i < 70; i++)
            {
                int x = random.Next(width), y = random.Next(141, height);
                Paint(x, y, random.Next(8, 72), random.Next(1, 5), Color32.Lerp(film[y * width + x], cream, .42f));
            }
            for (int i = 0; i < width; i++)
            {
                int hill = Mathf.RoundToInt(11 * (Mathf.Sin(i * .042f) + Mathf.Sin(i * .015f) + 2));
                Paint(i, horizon, 1, hill, Dye(151, 149, 134));
            }
            for (int i = 0; i < 620; i++)
            {
                int x = random.Next(width), y = random.Next(horizon);
                Paint(x, y, random.Next(4, 18), random.Next(1, 3), Mathf.Abs(x - 259) < 24 ? cream :
                    Color32.Lerp(film[width * y + x], random.Next(3) == 0 ? ink : light, .23f));
            }

            // Lighthouse and the old quay.
            Paint(0, 105, 171, 13, ink);
            for (int x = 0; x < 157; x += 18)
            {
                int h = random.Next(12, 27);
                Paint(x, 116, 18, h, random.Next(2) == 0 ? ochre : blue);
                Paint(x, 115 + h, 19, 4, ink);
                Paint(x + 4, 121, 5, 7, cream);
            }
            for (int i = 0; i < 85; i++)
            {
                int r = 18 - i / 10;
                Paint(67 - r, 116 + i, r * 2, 1, i / 20 % 2 == 0 ? cream : ochre);
                Paint(67 - r, 116 + i, 4, 1, Dye(125, 92, 80));
            }
            Paint(48, 198, 38, 5, ink);
            Paint(55, 203, 24, 14, ink);
            Paint(59, 205, 16, 9, light);
            for (int i = 0; i < 12; i++) Paint(51 + i, 216 + i, 32 - i * 2, 1, ochre);
            // Afternoon ferry with a full upper deck.
            Paint(171, 64, 158, 4, cream);
            for (int i = 0; i < 22; i++) Paint(187 - i / 2, 69 + i, 124 + i, 1, i < 6 ? ochre : ink);
            Paint(188, 91, 128, 21, cream);
            Paint(202, 112, 103, 13, cream);
            Paint(197, 124, 111, 4, ochre);
            for (int x = 194; x < 312; x += 10) Paint(x, 98, 5, 8, ink);
            for (int x = 208; x < 296; x += 9) Paint(x, 115, 6, 7, blue);
            Paint(225, 128, 16, 19, ochre);
            Paint(225, 147, 16, 5, ink);
            Paint(276, 128, 2, 28, ink);
            Paint(265, 150, 11, 6, ochre);
            Paint(0, 0, width, 25, ink);
            Paint(0, 53, width, 4, ink);
            for (int i = 6; i < width; i += 41) Paint(i, 24, 4, 30, ink);
            foreach (int x in new[] { 30, 57, 129, 153, 308, 340 })
            {
                int h = random.Next(32, 64);
                Paint(x - 8, 22, 6, h / 2, ink);
                Paint(x + 3, 22, 6, h / 2, ink);
                Paint(x - 11, 22 + h / 3, 22, h * 2 / 3, x % 2 == 0 ? ochre : ink);
                Paint(x - 6, 24 + h, 12, 12, ink);
                Paint(x - 10, 33 + h, 20, 5, x % 2 == 0 ? ink : cream);
            }
            for (int i = 0; i < film.Length; i++)
            {
                var px = film[i];
                int grain = random.Next(-11, 11);
                film[i] = Dye(Mathf.Min(255, px.r + grain), Mathf.Min(255, px.g + grain), px.b + grain);
            }
            var result = new Texture2D(width, height, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp };
            result.SetPixels32(film);
            result.Apply(true, true);
            return result;
        }
    }
}
