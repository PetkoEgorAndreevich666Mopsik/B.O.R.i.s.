using UnityEngine;

namespace BORis
{
    // Poly Haven, CC0. The locally packed detail maps use +Y tangent normals.
    // https://polyhaven.com/a/brown_leather and https://polyhaven.com/a/denim_fabric
    internal sealed class MasterWardrobe : System.IDisposable
    {
        public readonly Material Leather, Worn, Dark, Stitch, Cloth, Hem, Brass, Skin, Sole, Pants;

        public MasterWardrobe()
        {
            var shader = Resources.Load<Shader>("MasterTailoring");
            var hide = Resources.Load<Texture2D>("MasterLeather");
            var twill = Resources.Load<Texture2D>("MasterDenim");
            var hideDetail = Resources.Load<Texture2D>("MasterLeatherPBR");
            var twillDetail = Resources.Load<Texture2D>("MasterDenimPBR");

            // Signed grain selects the material family. UVs are in metres.
            Material Finish(string name, int rgb, float roughness, float grain = 0, float metal = 0)
            {
                var m = new Material(shader) { name = "C-07 · " + name, hideFlags = HideFlags.DontSave };
                m.SetColor("_BaseColor", new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
                m.SetTexture("_Weave", grain < 0 ? twill : hide);
                var detail = grain < 0 ? twillDetail : hideDetail;
                if (detail) m.SetTexture("_Packed", detail);
                m.SetVector("_Finish", new Vector4(roughness, grain, metal, grain < 0 ? 3.75f : 5.25f));
                m.SetFloat("_Relief", detail ? Mathf.Abs(grain) : 0f);
                return m;
            }
            Leather = Finish("Chestnut", 0x714029, .62f, .9f);
            Worn = Finish("Buffed hide", 0x95613e, .73f, .98f);
            Dark = Finish("Oiled binding", 0x3d241c, .44f, .68f);
            Stitch = Finish("Waxed linen", 0x98734d, .76f);
            Cloth = Finish("Canvas", 0x233857, .78f, -.96f);
            Hem = Finish("Folded indigo", 0x162742, .68f, -.9f);
            Brass = Finish("Old brass", 0xa77035, .47f, 0, .74f);
            Skin = Finish("Wrist", 0xad674c, .64f, .13f);
            Sole = Finish("Rubber", 0x29262a, .78f, .28f);
            Pants = Finish("Drill", 0x2e3e53, .8f, -.74f);
        }

        public void Dispose()
        {
            foreach (var finish in new[] { Leather, Worn, Dark, Stitch, Cloth, Hem, Brass, Skin, Sole, Pants })
                Object.Destroy(finish);
        }
    }
}
