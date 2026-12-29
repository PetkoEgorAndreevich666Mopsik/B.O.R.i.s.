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
        Material oak, frame, door, red, steel, brass, shadow, paper, winding, lens;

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
            kit.Calibration(room.Find("Calibration station"));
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
            lens = Paint("Scope glass", 0x194038, .24f, .71f);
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
            ExtractionBay(storage,room);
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

        void ExtractionBay(Transform storage, Transform room)
        {
            var counter = new GameObject("Ventilation bench").transform;
            counter.SetParent(transform,false);
            counter.SetPositionAndRotation(new(6.12f,0,-2.43f),Quaternion.Euler(0,90,0));

            // Three lower cabinets, two on top. Keep the first counter clear
            // so the ventilation switch remains accessible from the aisle.
            const float pitch = .83f, first = 1.12f;
            for (int i = 0; i < 3; i++)
            {
                var drawers = storage.Find("Drawer bank " + (i+1));
                drawers.localScale = new(.78f,1,1);
                Place(drawers,counter,new(first+i*pitch,0,.17f));
            }
            var shelf = storage.Find("Shelf near bench");
            Vector3 ledge = new(0,2.264f,.26f);
            int upper = 1;
            foreach (Transform item in storage)
            {
                if (item.name == "Service spares")
                {
                    Place(item,counter,new(first+upper*pitch,.863f,.17f));
                    upper++;
                }
                else if (item.name == "Shelf bracket")
                    Place(item,counter,ledge + (item.localPosition - shelf.localPosition));
            }
            Place(shelf,counter,ledge);
            shelf.GetComponent<Renderer>().sharedMaterial = oak;
            room.Find("Task lights/Shelf diffuser").SetPositionAndRotation(
                counter.TransformPoint(0,2.227f,.134f),counter.rotation);
            storage.Find("Under-shelf fixture").SetPositionAndRotation(
                counter.TransformPoint(0,2.173f,.083f),Quaternion.LookRotation(counter.TransformDirection(0,-1,.28f)));
            Place(storage.Find("PartsRack"),counter,new(0,1.006f,.22f));
            Place(storage.Find("PowerStrip"),counter,new(0,1.529f,.377f));
            Place(storage.Find("Solder fume extractor"),counter,new(0,2.48f,.388f));

            var body = counter.gameObject.AddComponent<BoxCollider>();
            body.center = new(0,.50f,0);
            body.size = new(1.27f,1,.747f);
            Box(frame,0,1.87f,.435f,1.275f,1.79f,.026f,.007f);
            Box(frame,0,.51f,0,1.27f,.89f,.732f,.024f);
            Box(shadow,0,.049f,0,1.16f,.098f,.66f,.013f);
            Box(oak,0,.966f,0,1.326f,.08f,.78f,.015f);
            for (int s = -1; s <= 1; s+=2)
            {
                Box(frame,s*.47f,1.87f,.514f,.05f,1.77f,.132f,.007f);
                float x = s*.301f;
                Box(door,x,.51f,-.375f,.58f,.80f,.038f,.017f);
                Pull(x,.785f,-.398f,.195f);
                for (int j = 0; j < 4; j++) Box(shadow,x,.198f+j*.044f,-.399f,.373f,.017f,.013f,.004f);
            }
            Batch("Extraction bench · steel shutters",counter);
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

        void Calibration(Transform unit)
        {
            ReplaceShell(unit);
            Box(shadow,0,.069f,-.48f,2.767f,.138f,.699f,.018f);
            Box(frame,0,.57f,-.48f,2.94f,.944f,.79f,.022f);
            Box(oak,0,1.08f,-.54f,3.12f,.1f,.95f,.018f);
            Box(steel,0,1.034f,-1.01f,3.061f,.016f,.015f,.005f);
            for (int col = -2; col <= 2; col++)
            {
                float x = col*.574f;
                if (col == 0)
                {
                    Box(door,0,.569f,-.9f,.553f,.858f,.06f,.02f);
                    Pull(x,.871f,-.935f,.20f);
                    for (int i = 0; i < 5; i++)
                    {
                        Box(shadow,0,.222f+i*.045f,-.935f,.325f,.019f,.012f,.005f);
                        Box(frame,0,.23f+i*.045f,-.944f,.325f,.014f,.011f);
                    }
                    continue;
                }
                for (int i = 0; i < 4; i++)
                {
                    float y = .236f+.222f*i;
                    Box(Mathf.Abs(col)==2 ? red : door,x,y,-.891f,.555f,.204f,.064f,.012f);
                    Pull(x,y+.031f,-.927f,.232f);
                    Tag(x,y-.048f,-.927f);
                }
            }
            // A slotted panel with two rails. Tool lengths follow the size order.
            Box(frame,0,1.9f,-.207f,2.991f,1.54f,.138f,.032f);
            Box(door,0,1.873f,-.275f,2.871f,1.392f,.021f,.009f);
            for (int i=-16; i<=16; i++)
            for (int j=0;j<12;j++)
                Box(frame,i*.084f,1.49f+j*.083f,-.288f,.013f,.013f,.006f);
            Box(shadow,0,2.359f,-.318f,2.743f,.066f,.082f,.009f);
            Box(steel,0,2.366f,-.358f,2.741f,.021f,.011f);
            for (int i = 0; i < 9; i++)
            {
                float x = -1.228f+.166f*i;
                float len = .51f-.025f*i;
                Spanner(x,2.36f,len,.064f-.0025f*i);
            }
            for (int i=0; i<6; i++)
            {
                float x = .393f+.158f*i;
                float bottom = 1.868f+i*.024f;
                var grip = i%3 == 1 ? frame : red;
                Box(frame,x,2.239f,-.369f,.14f,.046f,.178f,.01f);
                Rod(steel,new(x,2.298f,-.399f),new(x,bottom,-.399f),.016f);
                Box(door,x,bottom-.021f,-.399f,.042f,.049f,.013f,.005f);
                Rod(grip,new(x,2.467f,-.399f),new(x,2.256f,-.399f),.047f,16);
                for(int k=0;k<8;k++)
                {
                    float t = k*Mathf.PI*.25f;
                    var rib = new Vector3(.045f*Mathf.Sin(t),0,.045f*Mathf.Cos(t));
                    Rod(grip,new Vector3(x,2.303f,-.399f)+rib,new Vector3(x,2.439f,-.399f)+rib,.009f,8);
                }
                Rod(brass,new(x,2.282f,-.399f),new(x,2.261f,-.399f),.051f,16);
                Rod(steel,new(x,2.219f,-.399f),new(x,2.191f,-.399f),.025f);
                Rod(shadow,new(x,2.481f,-.399f),new(x,2.457f,-.399f),.049f,16);
                Rod(grip,new(x,2.491f,-.399f),new(x,2.478f,-.399f),.041f,16);
            }
            Hood(2.9f,2.56f,1.13f);
            Box(oak,0,2.697f,-.441f,3.04f,.057f,.597f,.011f);
            for (int i=0;i<3;i++)
            {
                float x = -1.018f + i*.609f;
                Box(i == 1 ? red : frame,x,2.884f,-.456f,.549f,.317f,.401f,.025f);
                Box(door,x,3.042f,-.456f,.563f,.037f,.423f,.012f);
                Tag(x,2.886f,-.663f);
            }
            Spool(.842f,2.725f,-.43f,winding);
            Batch("Calibration · tools",unit);
            Meter();
            TestBed();
            Batch("Calibration · equipment",unit);
        }

        void Spanner(float x, float y, float length, float radius)
        {
            // Forged flats, a relieved centre web and stepped open jaws.
            float end = y-length;
            Box(steel,x,(y+end)*.5f,-.394f,radius*1.06f,length-.036f,.033f,.009f);
            Box(door,x,(y+end)*.5f,-.412f,radius*.61f,length-.147f,.005f,.002f);
            Box(steel,x,(y+end)*.5f+.024f,-.416f,radius*.244f,.057f,.006f,.002f);
            Rod(steel,new(x,end,-.372f),new(x,end,-.417f),radius*.86f,20);
            Rod(door,new(x,end,-.414f),new(x,end,-.422f),radius*.65f,12);
            Rod(frame,new(x,end,-.421f),new(x,end,-.424f),radius*.49f,6);
            Rod(brass,new(x,y,-.337f),new(x,y,-.419f),radius*.41f);
            Box(steel,x,y-radius*.67f,-.395f,radius*1.58f,radius*.56f,.046f,.013f);
            for (int s=-1;s<=1;s+=2)
            {
                float dx=radius*.71f*s;
                Box(steel,x+dx,y,-.395f,radius*.52f,radius*1.52f,.046f,.012f);
                Rod(steel,new(x+dx,y-radius*.51f,-.395f),new(x+s*radius*.23f,y-radius,-.395f),.018f);
            }
        }

        void Meter()
        {
            // The live trace is a separate, switch-controlled child of Lit surfaces.
            // Its original local centre is (-.457, 1.422, -.865).
            Box(shadow,-.28f,1.158f,-.58f,.899f,.053f,.41f,.009f);
            Box(paper,-.28f,1.425f,-.58f,1.017f,.49f,.431f,.037f);
            Box(frame,-.28f,1.424f,-.807f,.967f,.446f,.043f,.019f);
            Box(shadow,-.457f,1.422f,-.832f,.553f,.4f,.038f,.018f);
            Box(lens,-.457f,1.422f,-.85f,.511f,.36f,.016f,.007f);
            for (int i=-4; i<=4; i++)
                Box(door,-.457f+i*.051f,1.422f,-.86f,.0031f,.35f,.001f);
            for (int i=-3; i<=3; i++)
                Box(door,-.457f,1.422f+i*.05f,-.8615f,.504f,.0031f,.001f);
            for (int side=-1; side<=1; side+=2)
            {
                float x = .012f+.089f*side;
                for (int i=0; i<2; i++)
                {
                    float y = 1.566f-.144f*i;
                    Rod(steel,new(x,y,-.827f),new(x,y,-.849f),.066f,24);
                    Rod(shadow,new(x,y,-.848f),new(x,y,-.901f),.049f,24);
                    Box(paper,x,y+.026f,-.902f,.008f,.039f,.008f);
                }
                Rod(side < 0 ? red : steel,new(x,1.262f,-.826f),new(x,1.262f,-.894f),.032f,16);
                Vector3 Lead(float t) => new(x+.29f*t,1.262f+.215f*t*t-.111f*Mathf.Sin(t*Mathf.PI),
                    -.894f-.104f*Mathf.Sin(t*Mathf.PI));
                for (int i=0; i<12; i++)
                    Rod(side<0 ? red : shadow,Lead(i/12f),Lead((i+1)/12f),.007f,8);
                Rod(steel,Lead(1),new(x+.29f,1.477f,-.59f),.013f);
            }
            // A scale on the left-hand gauge, with two contact terminals.
            Box(door,-1.117f,1.323f,-.557f,.408f,.388f,.407f,.027f);
            Rod(steel,new(-1.117f,1.371f,-.752f),new(-1.117f,1.371f,-.791f),.132f,32);
            Rod(paper,new(-1.117f,1.371f,-.79f),new(-1.117f,1.371f,-.797f),.117f,32);
            for (int i=-8; i<=8; i++)
            {
                float a = i*.26f;
                Vector3 Tick(float r) => new(-1.117f+r*Mathf.Sin(a),1.371f+r*Mathf.Cos(a),-.799f);
                Rod(shadow,Tick(i%2 == 0 ? .086f : .097f),Tick(.108f),.002f,6);
            }
            Rod(red,new(-1.117f,1.371f,-.802f),new(-1.17f,1.438f,-.802f),.004f);
            Rod(shadow,new(-1.117f,1.371f,-.796f),new(-1.117f,1.371f,-.81f),.013f);
            for (int i=-1;i<=1;i+=2)
                Rod(i>0 ? red : shadow,new(-1.117f+i*.077f,1.189f,-.759f),new(-1.117f+i*.077f,1.189f,-.817f),.029f);
        }

        void TestBed()
        {
            Box(shadow,.815f,1.164f,-.59f,.923f,.068f,.475f,.017f);
            Box(door,.815f,1.231f,-.59f,.879f,.068f,.446f,.011f);
            Vector3 Axis(float offset) => new(.815f+offset,1.471f,-.59f);
            Rod(steel,Axis(-.463f),Axis(.463f),.038f,20);
            Rod(frame,Axis(-.22f),Axis(.22f),.114f,24);
            for (int i=0; i<14; i++)
            {
                float t = i*(2*Mathf.PI/14);
                var p = new Vector3(0,.115f*Mathf.Cos(t),.115f*Mathf.Sin(t));
                Rod(winding,Axis(-.22f)+p,Axis(.22f)+p,.029f);
            }
            foreach (int s in new[]{-1,1})
            {
                Box(red,.815f+.334f*s,1.354f,-.59f,.077f,.205f,.141f,.016f);
                Rod(steel,Axis(.212f*s),Axis(.249f*s),.15f,24);
                Rod(door,Axis(.293f*s),Axis(.379f*s),.103f,24);
                Rod(brass,Axis(.378f*s),Axis(.412f*s),.075f,20);
                Rod(shadow,Axis(.183f*s),Axis(.204f*s),.146f,24);
                Rod(steel,Axis(.129f*s),Axis(.149f*s),.147f,24);
                for(int i=0;i<7;i++)
                    Rod(door,Axis(.017f*i*s),Axis((.017f*i+.011f)*s),.146f,24);
                Box(frame,.815f+.333f*s,1.275f,-.59f,.143f,.048f,.315f,.012f);
                foreach(int end in new[]{-1,1})
                    Rod(steel,new(.815f+.333f*s,1.295f,-.59f+.116f*end),new(.815f+.333f*s,1.317f,-.59f+.116f*end),.023f,6);
            }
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
