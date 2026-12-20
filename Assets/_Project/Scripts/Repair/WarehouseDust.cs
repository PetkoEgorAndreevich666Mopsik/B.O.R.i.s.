using UnityEngine;

namespace BORis
{
    public static class WarehouseDust
    {
        // These values identify tiles in Resources/MiraDust.png. Regenerate
        // with BORis.MiraDustAtlas.Rebuild whenever the layout changes.
        public const int Size = 256;
        public enum Surface { Panel, Filter, Frame, Sticker, Shelf, Plinth, None }

        internal static Surface ForSurface(string name) => name switch
        {
            "OuterDirt" => Surface.Panel,
            "InnerDirt" => Surface.Filter,
            "FrameDirt" => Surface.Frame,
            "ShoulderSticker" => Surface.Sticker,
            "ShelfDirt" => Surface.Shelf,
            "PlinthDirt" => Surface.Plinth,
            _ => Surface.None
        };

        internal static void Paint(Surface surface, int size, Color32[] pixels, DirtPatternMode mode)
        {
            string source = mode switch
            {
                DirtPatternMode.Boris when surface <= Surface.Frame => "BorisDust",
                DirtPatternMode.Service when surface <= Surface.Frame => "ServiceDust",
                _ => "MiraDust"
            };
            var atlas = Resources.Load<Texture2D>(source);
            var tile = atlas.GetPixelData<Color32>(0).GetSubArray((int)surface * Size * Size, Size * Size);
            if (size == Size)
            {
                tile.CopyTo(pixels);
                return;
            }
            // The boat uses a smaller (128 px) local mask.
            for (int y = 0; y < size; ++y)
            for (int x = 0; x < size; ++x)
                pixels[y * size + x] = tile[(y * Size / size) * Size + x * Size / size];
        }
    }
}
