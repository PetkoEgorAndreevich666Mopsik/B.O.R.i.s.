using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    // Fixed joinery is grouped by station. Existing switches, drawer mechanics,
    // inspection targets and light circuits keep their scene references.
    internal sealed class WorkshopFurnishing : MonoBehaviour
    {
        readonly List<Object> generated = new();
        readonly List<Vector3> vertices = new();
        readonly List<Vector3> normals = new();
        readonly List<Vector2> uv = new();
        readonly Dictionary<Material, List<int>> faces = new();
        Material oak, frame, door, red, steel, brass, shadow, paper, winding;

        internal static void Build(Transform parent, Material oak, bool openRack)
        {
            if (parent.GetComponent<WorkshopFurnishing>()) return;
            Transform room = null, storage = null, bench = null;
            foreach (var root in parent.gameObject.scene.GetRootGameObjects())
            {
                if (root.TryGetComponent<CoastalWeather>(out _)) room = root.transform.Find("Workshop");
                if (root.name == "Existing workshop fittings") storage = root.transform.Find("Storage");
                if (root.TryGetComponent<Workbench>(out _)) bench = root.transform;
            }
            if (!room || !room.Find("Stock")) return;
            var kit = parent.gameObject.AddComponent<WorkshopFurnishing>();
            kit.Palette(oak);
            kit.SideWalls(room, storage, openRack);
            room.Find("Calibration station").gameObject.SetActive(false);
            if (bench) kit.Bench(bench);
            kit.vertices.TrimExcess();
            kit.normals.TrimExcess();
            kit.uv.TrimExcess();
        }

        void OnDestroy()
        {
            foreach (var item in generated) if (item) Destroy(item);
        }

        void Palette(Material wood)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var enamel = Resources.Load<Texture2D>("C07Console/Enamel");
            Material Paint(string name, int color, float metal, float gloss, bool coated = false)
            {
                var mat = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
                mat.color = new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255);
                mat.SetFloat("_Metallic", metal);
                mat.SetFloat("_Smoothness", gloss);
                if (coated && enamel) mat.SetTexture("_BaseMap", enamel);
                generated.Add(mat);
                return mat;
            }

            frame = Paint("Graphite frame", 0x565555, .26f, .33f, true);
            door = Paint("Graphite enamel", 0x767471, .16f, .44f, true);
            red = Paint("Oxide enamel", 0xAC3929, .18f, .44f, true);
            steel = Paint("Worn steel", 0xBFC0BB, .48f, .48f);
            brass = Paint("Cast brass", 0xBF8D50, .59f, .5f);
            shadow = Paint("Seals", 0x302D2C, .01f, .21f);
            paper = Paint("Card inserts", 0xD3BB99, 0, .2f);
            winding = Paint("Copper winding", 0x995D3A, .38f, .28f, true);
            if (wood)
            {
                oak = new Material(wood) { name = "Aged oak", color = new Color32(202,188,167,255) };
                generated.Add(oak);
            }
            else oak = Paint("Oiled oak", 0xA06736, 0, .37f);
        }

        // Box faces share a fillet radius. Project each corner of the outer cube
        // onto its inner rounded shell to get matching positions and normals.
        List<int> Surface(Material material)
        {
            if (!faces.TryGetValue(material, out var indices)) faces[material] = indices = new List<int>();
            return indices;
        }

        void Vertex(Vector3 p, Vector3 n, Vector2 tex)
        {
            vertices.Add(p);
            normals.Add(n);
            uv.Add(tex);
        }

        static void Quad(List<int> tris, int a, int b, int c, int d)
        {
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(c); tris.Add(d); tris.Add(a);
        }

        void Box(Material mat, float x, float y, float z, float w, float h, float d, float radius = 0)
        {
            var center = new Vector3(x,y,z);
            var half = new Vector3(w,h,d) * .5f;
            var tris = Surface(mat);
            float r = Mathf.Min(radius, .46f * Mathf.Min(w, Mathf.Min(h,d)));
            int steps = r > 0 ? 3 : 1;
            float Edge(int i, float s) => i == 0 ? -s : i == steps ? s : i == 1 ? r-s : s-r;
            for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int u = (axis+1)%3, v = (axis+2)%3;
                for (int j = 0; j <= steps; j++)
                for (int i = 0; i <= steps; i++)
                {
                    Vector3 p = default, n = default;
                    p[axis] = sign * half[axis];
                    p[u] = Edge(i,half[u]) * sign;
                    p[v] = Edge(j,half[v]);
                    n[axis] = sign;
                    if (r > 0)
                    {
                        if (i == 0 || i == steps) n[u] = i == 0 ? -sign : sign;
                        if (j == 0 || j == steps) n[v] = j == 0 ? -1 : 1;
                        p += (n.normalized-n)*r;
                        n.Normalize();
                    }
                    p += center;
                    var tex = axis == 0 ? new Vector2(p.z,p.y) : new Vector2(p.x,axis == 1 ? p.z : p.y);
                    Vertex(p,n,tex * (mat == oak ? .62f : 1.55f));
                    if (i == 0 || j == 0) continue;
                    int k = vertices.Count-1;
                    Quad(tris,k-steps-2,k-steps-1,k,k-1);
                }
            }
        }

        void Rod(Material mat, Vector3 a, Vector3 b, float radius, int steps = 12)
        {
            Vector3 axis = (b-a).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .92f ? Vector3.forward : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(axis,u);
            var tris = Surface(mat);
            int start = vertices.Count;
            for (int i = 0; i < steps; i++)
            {
                float angle = i * (2*Mathf.PI/steps);
                var uv = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector3 n = u*uv.x + v*uv.y;
                Vector3 p = a+radius*n, q = b+radius*n;
                Vertex(p,n,new Vector2(angle,0));
                Vertex(q,n,new Vector2(angle,1));
                Vertex(p,-axis,uv);
                Vertex(q,axis,uv);
                int j = start+i*4, next = start+(i+1)%steps*4;
                Quad(tris,j,next,next+1,j+1);
                if (i == 0 || i == steps-1) continue;
                tris.Add(start+2); tris.Add(next+2); tris.Add(j+2);
                tris.Add(start+3); tris.Add(j+3); tris.Add(next+3);
            }
        }

        void Batch(string name, Transform basis)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            generated.Add(mesh);
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.subMeshCount = faces.Count;
            var mats = new Material[faces.Count];
            int i = 0;
            foreach (var pair in faces)
            {
                mesh.SetTriangles(pair.Value, i);
                mats[i++] = pair.Key;
            }
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(basis.position, basis.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            vertices.Clear();
            uv.Clear();
            normals.Clear();
            faces.Clear();
        }

        // CoastalGeometry may already have batched the original placeholders.
        // The lights and the live trace remain under their original switches.
        static void ReplaceShell(Transform station)
        {
            var live = station.Find("Lit surfaces");
            foreach (var renderer in station.GetComponentsInChildren<MeshRenderer>(true))
                if (!live || !renderer.transform.IsChildOf(live)) renderer.enabled = false;
        }

        void Pull(float x, float y, float z, float span)
        {
            foreach (int s in new[] { -1, 1 })
            {
                float px = x + s*span*.5f;
                Box(door,px,y,z,.061f,.062f,.009f,.004f);
                Rod(steel,new(px,y,z),new(px,y,z-.048f),.018f);
            }
            Box(steel,x,y,z-.052f,span+.042f,.039f,.036f,.011f);
            Box(frame,x,y-.011f,z-.048f,span-.04f,.023f,.034f,.009f);
        }

        void Tag(float x, float y, float z)
        {
            Box(brass,x,y,z,.139f,.062f,.011f,.004f);
            Box(paper,x,y,z-.006f,.122f,.047f,.003f);
            Box(frame,x-.009f,y+.009f,z-.009f,.081f,.004f,.003f);
            Box(door,x-.022f,y-.004f,z-.009f,.055f,.003f,.003f);
        }

        void SideWalls(Transform room, Transform storage, bool openRack)
        {
            var stock = room.Find("Stock");
            ReplaceShell(stock);
            if (!openRack) Stock(stock);

            var motors = room.Find("Motor spares");
            ReplaceShell(motors);
            var basePoint = new GameObject("Motor service").transform;
            basePoint.SetParent(transform,false);
            basePoint.SetPositionAndRotation(motors.position, stock.rotation);
            Motors(basePoint);

            var clock = room.Find("Shift panel");
            clock.Find("Housing").GetComponent<Renderer>().sharedMaterial = frame;
            clock.Find("Bezel").GetComponent<Renderer>().sharedMaterial = steel;
            room.Find("Parts shelf").GetComponent<Renderer>().sharedMaterial = oak;
            if (!storage) return;
            Place(storage.Find("Pegboard"),basePoint,new(0,1.197f,.321f));
            Place(storage.Find("Upper spare parts case"),basePoint,new(-.42f,2.16f,.11f));
            Place(storage.Find("Spare parts case"),basePoint,new(.42f,2.16f,.11f));
            C07Workshop.ClearOldExtractor(storage,room);
        }

        void Place(Transform item, Transform station, Vector3 local)
        {
            item.SetPositionAndRotation(station.TransformPoint(local),station.rotation);
            foreach (var renderer in item.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i].name.Contains("Enamel")) mats[i] = door;
                    else if (mats[i].name.Contains("Frame")) mats[i] = frame;
                renderer.sharedMaterials = mats;
            }
        }

        void Hood(float width, float height, float depth)
        {
            foreach (int s in new[] {-1, 1})
            {
                float x = s * (width/2-.056f);
                Box(frame,x,height+.051f,-(depth+.16f)*.5f,.049f,.067f,depth-.16f,.008f);
                Rod(steel,new(x,height+.05f,-depth),new(x,height+.25f,-.2f),.014f);
                Box(steel,x,height+.045f,-depth,.094f,.111f,.194f,.01f);
            }
            Box(frame,0,height+.05f,-depth,width+.071f,.091f,.178f,.017f);
            Box(door,0,height+.023f,-depth-.091f,width+.021f,.028f,.01f,.004f);
        }

        void Stock(Transform stock)
        {
            Box(frame,0,1.418f,-.116f,2.55f,2.835f,.153f,.025f);
            foreach (int s in new[]{-1,1})
            {
                float x = s*1.241f;
                Box(frame,x,1.432f,-.545f,.091f,2.863f,.69f,.014f);
                Box(door,x,1.461f,-.889f,.095f,2.746f,.024f,.007f);
                for (int k = 0; k < 13; k++)
                {
                    float y = .211f+k*.201f;
                    Rod(shadow,new(x,y,-.897f),new(x,y,-.906f),.012f,8);
                    if (k%3 == 0) Rod(steel,new(x,y,-.906f),new(x,y,-.917f),.009f,6);
                }
            }
            Box(frame,0,2.815f,-.53f,2.55f,.09f,.73f,.02f);
            Box(frame,0,.072f,-.52f,2.411f,.143f,.623f,.015f);
            for (int row = 0; row < 4; row++)
            {
                float y = .18f+row*.61f;
                Box(oak,0,y,-.55f,2.432f,.07f,.711f,.012f);
                Box(steel,0,y-.019f,-.904f,2.41f,.021f,.011f);
                for (int col = 0; col < 4; col++)
                {
                    float x = -.88f+.585f*col;
                    float h = .25f + .048f*((row*3+col*2)%4);
                    if (row == 1 && col == 2 || row == 3 && col == 0)
                    {
                        Spool(x,y+.035f,-.546f,row == 3 ? shadow : winding);
                        continue;
                    }
                    if (row == 2 && col == 1)
                    {
                        for (int i = 0; i < 5; i++)
                        {
                            float x0 = x-.198f+.094f*i;
                            Box(i==3 ? red : frame,x0,y+.247f,-.511f,.089f,.424f,.39f,.014f);
                            Box(paper,x0,y+.316f,-.71f,.059f,.176f,.008f);
                            Rod(steel,new(x0,y+.147f,-.70f),new(x0,y+.147f,-.715f),.021f);
                            Rod(shadow,new(x0,y+.147f,-.714f),new(x0,y+.147f,-.719f),.014f);
                        }
                        continue;
                    }
                    var mat = (col+row*3)%5 == 0 ? red : (row+col)%2==0 ? frame : door;
                    float y0 = y+.036f;
                    Box(mat,x,y0+h/2,-.543f,.526f,h,.509f,.026f);
                    Box(shadow,x,y0+h,-.543f,.528f,.011f,.506f);
                    Box(frame,x,y0+h+.022f,-.543f,.54f,.045f,.525f,.012f);
                    for (int s = -1; s <= 1; s+=2)
                    {
                        Box(steel,x+s*.198f,y0+h-.013f,-.81f,.052f,.092f,.025f,.007f);
                        Box(door,x+s*.198f,y0+h-.028f,-.825f,.026f,.032f,.01f);
                    }
                    Tag(x,y0+.056f,-.801f);
                    Pull(x,y0+h-.093f,-.803f,.169f);
                }
            }
            Hood(2.40f,2.55f,1.15f);
            Batch("Stock · stores",stock);
        }

        void Spool(float x, float y, float z, Material wire)
        {
            Rod(wire,new(x,y+.03f,z),new(x,y+.356f,z),.17f,24);
            for (int i = 0; i < 11; i++)
            {
                float h = y+.043f+i*.028f;
                Rod(wire,new(x,h,z),new(x,h+.018f,z),.174f,24);
            }
            foreach (float h in new[]{y,y+.355f})
                Rod(door,new(x,h,z),new(x,h+.031f,z),.221f,24);
            Rod(shadow,new(x,y+.376f,z),new(x,y+.387f,z),.084f,20);
            Box(paper,x,y+.16f,z-.177f,.116f,.066f,.01f);
        }

        void Motors(Transform origin)
        {
            Box(shadow,0,.048f,0,1.49f,.096f,.58f,.011f);
            Box(frame,0,.448f,0,1.617f,.75f,.673f,.022f);
            Box(oak,0,.86f,0,1.695f,.08f,.757f,.012f);
            for (int j = -1; j <= 1; j++)
            {
                float x = j*.522f;
                Box(j == 0 ? red : door,x,.454f,-.345f,.50f,.679f,.041f,.018f);
                Pull(x,.681f,-.37f,.21f);
                Tag(x,.54f,-.371f);
                for (int k = 0; k < 3; k++)
                    Box(shadow,x,.225f+k*.042f,-.368f,.242f,.018f,.011f,.005f);

                // The large motors are supported by their feet, low on the counter.
                float r = j == 0 ? .168f : j < 0 ? .129f : .149f;
                Box(shadow,x,.912f,0,.405f,.024f,.497f,.008f);
                Box(frame,x,.956f,0,.344f,.067f,.357f,.013f);
                foreach (int side in new[]{-1,1})
                {
                    float foot=x+.147f*side;
                    Box(door,foot,.952f,0,.069f,.038f,.43f,.006f);
                    foreach (float end in new[]{-.19f,.19f})
                    {
                        Rod(shadow,new(foot,.97f,end),new(foot,.975f,end),.022f,12);
                        Rod(steel,new(foot,.974f,end),new(foot,.989f,end),.013f,6);
                    }
                }
                float h = .953f + r;
                Rod(frame,new(x,h,.199f),new(x,h,-.145f),r,28);
                for (int i = 0; i < 11; i++)
                {
                    float z = .177f-i*.028f;
                    Rod(door,new(x,h,z),new(x,h,z-.015f),r+.018f,24);
                }
                Rod(steel,new(x,h,-.142f),new(x,h,-.169f),r+.011f,24);
                Rod(j == -1 ? red : door,new(x,h,-.165f),new(x,h,-.204f),r,28);
                Rod(steel,new(x,h,-.201f),new(x,h,-.222f),r*.56f,16);
                Rod(shadow,new(x,h,-.22f),new(x,h,-.23f),r*.39f,16);
                Rod(steel,new(x,h,-.228f),new(x,h,-.338f),r*.25f,16);
                Box(frame,x,h+r*.253f,-.296f,.014f,.008f,.063f,.002f);
                Rod(frame,new(x,h,-.338f),new(x,h,-.339f),r*.087f,16);
                Box(door,x,h+r+.019f,.06f,.185f,.061f,.131f,.015f);
                Box(brass,x,h+r+.052f,.06f,.107f,.009f,.071f);
                for (int i=0; i<6; i++)
                {
                    float a = Mathf.PI*i/3;
                    float px = x+Mathf.Sin(a)*r*.77f, py = h+Mathf.Cos(a)*r*.77f;
                    Rod(shadow,new(px,py,-.204f),new(px,py,-.207f),.018f,12);
                    Rod(steel,new(px,py,-.206f),new(px,py,-.217f),.012f,6);
                }
            }
            foreach (int s in new[]{-1,1})
            {
                float x = .661f*s;
                Box(frame,x,1.564f,.403f,.087f,1.025f,.094f,.007f);
                Box(frame,x,2.052f,.111f,.056f,.057f,.479f,.007f);
                Rod(frame,new(x,2.05f,-.079f),new(x,1.822f,.366f),.024f);
            }
            Batch("Motor spares · drives",origin);
        }

        void Bench(Transform bench)
        {
            // Keep the original functional parts in place, preserving
            // the physical floor used by CarryVolume and RobotTransport.
            var model = bench.Find("WorkbenchModel/BlenderMesh");
            if (model)
            {
                // OutlineTarget belongs to the art assembly. Keep the picking
                // silhouettes on the tools, not on every rail and joint.
                if (model.GetComponent("OutlineTarget") is Behaviour outline) outline.enabled = false;
                var renderer = model.GetComponent<MeshRenderer>();
                var mats = renderer.sharedMaterials;
                for (int i=0; i<mats.Length; i++)
                {
                    if (mats[i].name == "WB_Teal") mats[i] = frame;
                    else if (mats[i].name == "WB_Wood") mats[i] = oak;
                    else if (mats[i].name == "WB_Dark") mats[i] = door;
                }
                renderer.sharedMaterials = mats;
            }
            foreach (Transform item in bench)
            {
                if (item.name.StartsWith("BenchRim")) item.GetComponent<Renderer>().sharedMaterial = door;
                if (item.name == "ServiceMat") item.GetComponent<Renderer>().sharedMaterial = oak;
            }

            var joinery = bench.Find("Joinery");
            if (!joinery) return;
            foreach (Transform part in joinery)
            {
                if (!part.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                bool moving = part.localPosition.x > 0 && part.localPosition.y > .72f;
                switch (part.name)
                {
                    case "Front edge": case "Side edge": renderer.enabled = false; break;
                    case "Drawer case": renderer.sharedMaterial = frame; renderer.enabled = false; break;
                    case "Tool drawer": renderer.sharedMaterial = red; renderer.enabled = moving; break;
                    case "Handle": renderer.sharedMaterial = steel; renderer.enabled = moving; break;
                    case "Label": renderer.enabled = moving; break;
                }
            }
            var live = joinery.Find("A-02");
            if (live)
            {
                foreach (var renderer in live.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer.name == "Tool drawer") renderer.sharedMaterial = red;
                    if (renderer.name == "Handle") renderer.sharedMaterial = steel;
                    if (renderer.name == "Tray") renderer.sharedMaterial = frame;
                }
            }
        }
    }
}
