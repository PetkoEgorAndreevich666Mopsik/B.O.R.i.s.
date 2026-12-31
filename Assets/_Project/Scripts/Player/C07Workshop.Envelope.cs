using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        GameObject ceiling;

        void Architecture()
        {
            var model = Resources.Load<GameObject>("C07Workstations/Envelope");
            var concrete = Resources.Load<Shader>("C07Surfaces/Concrete");
            Material Slab(string title, string map, int mode, Color32 tint)
            {
                var m = new Material(concrete) { name = title };
                owned.Add(m);
                string path = "C07Surfaces/"+map;
                m.SetTexture("_BaseMap",Resources.Load<Texture2D>(path+"Color"));
                m.SetTexture("_Relief",Resources.Load<Texture2D>(path+"Normal"));
                m.SetTexture("_Rough",Resources.Load<Texture2D>(path+"Rough"));
                m.SetColor("_BaseColor", tint);
                m.SetFloat("_Finish",mode);
                return m;
            }

            var wall = Slab("C-07 • известковая краска", "Wall",0,new(194,197,202,255));
            var deck = Slab("C-07 • затёртый бетон", "Floor",1,new(205,212,223,255));
            var mat = Slab("C-07 • рабочая площадка", "Floor",2,new(114,118,130,255));
            var soffit = Slab("C-07 • потолок", "Wall",3,new(218,220,222,255));
            var rib = Slab("C-07 • ребро", "Wall",3,new(188,187,185,255));
            var reveal = Slab("C-07 • паз", "Wall",3,new(124,124,123,255));
            foreach (Transform t in room)
            {
                switch (t.name)
                {
                    case "Under belt": case "Stencil intake": case "Suspension":
                        t.gameObject.SetActive(false); break;
                    case "East wall": case "Service wall": case "Tool wall": case "Entry header":
                    case "West return": case "East return": case "Above service bay":
                        t.GetComponent<Renderer>().sharedMaterial = wall; break;
                    case "Floor": t.GetComponent<Renderer>().sharedMaterial = deck; break;
                    case "Column": case "Wall rib": case "Kick rail": case "Skirting":
                    case "Channel": case "Roof truss": case "Conduit": case "Overhead conduit":
                    case "Floor joint":
                        t.GetComponent<Renderer>().enabled = false; break;
                    case "Intake canopy": t.GetComponent<Renderer>().sharedMaterial = graphite; break;
                }
            }
            // The roof is hidden during overhead inspection. Keep the floor trim
            // separate so that the off-axis view still has the same ground plane.
            ceiling = Node("C-07 • рёбра и щелевые решётки", Vector3.zero).gameObject;
            var trim = Node("C-07 • швы и площадки", Vector3.zero);
            var edge = Paint("Профиль • томпак",0x957454,.54f,.42f);
            foreach (var source in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var id = source.name;
                var part = new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer));
                part.transform.SetParent(id.StartsWith("Treads_") ? trim : ceiling.transform,false);
                part.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                part.GetComponent<MeshRenderer>().sharedMaterial = id.Substring(id.IndexOf('_')+1) switch
                {
                    "stone" => rib, "plaster" => soffit, "urethane" => mat, "deep" => reveal,
                    "cast" => graphite, "iron" => iron, "edge" => edge, _ => shadow
                };
            }
        }
    }
}
