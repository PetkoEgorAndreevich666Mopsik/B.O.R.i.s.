using UnityEngine;

namespace BORis
{
    // Shared by the walking suit and both pairs of gloves. The two seamless
    // albedos are Poly Haven CC0 originals by Rob Tuytel, stored locally:
    // https://polyhaven.com/a/brown_leather and https://polyhaven.com/a/denim_fabric
    internal sealed class MasterWardrobe : System.IDisposable
    {
        public readonly Material Leather, Worn, Dark, Stitch, Cloth, Hem, Brass, Skin, Sole, Pants;

        public MasterWardrobe()
        {
            var shader = Resources.Load<Shader>("MasterTailoring");
            var hide = Resources.Load<Texture2D>("MasterLeather");
            var twill = Resources.Load<Texture2D>("MasterDenim");
            Material Finish(string name, int rgb, float smooth, float grain = 0, float metal = 0)
            {
                var m = new Material(shader) { name = "C-07 · " + name, hideFlags = HideFlags.DontSave };
                m.SetColor("_BaseColor", new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
                m.SetTexture("_Weave", grain < 0 ? twill : hide);
                m.SetVector("_Finish", new Vector4(smooth, grain, metal, grain < 0 ? 3.4f : 5.1f));
                return m;
            }
            Leather = Finish("Chestnut", 0x6c3e26, .32f, 1);
            Worn = Finish("Buffed hide", 0x91603a, .37f, .94f);
            Dark = Finish("Oiled binding", 0x42281d, .37f, .88f);
            Stitch = Finish("Waxed linen", 0xa57a4a, .19f);
            Cloth = Finish("Canvas", 0x233552, .18f, -1);
            Hem = Finish("Folded indigo", 0x152137, .21f, -.92f);
            Brass = Finish("Old brass", 0xa67439, .49f, .18f, .69f);
            Skin = Finish("Wrist", 0xb26f51, .23f, .28f);
            Sole = Finish("Rubber", 0x2b2624, .21f, .36f);
            Pants = Finish("Drill", 0x303e53, .18f, -.87f);
        }

        public void Dispose()
        {
            foreach (var finish in new[] { Leather, Worn, Dark, Stitch, Cloth, Hem, Brass, Skin, Sole, Pants })
                Object.Destroy(finish);
        }
    }
}
