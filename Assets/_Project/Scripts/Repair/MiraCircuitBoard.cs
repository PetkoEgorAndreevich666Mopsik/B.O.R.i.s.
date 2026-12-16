using System.Collections.Generic;
using UnityEngine;
using Finish = BORis.MiraMesh.Finish;
using static BORis.MiraMesh;

namespace BORis
{
    /// <summary>Removable arm driver. The artwork is laid out in millimetres, local +Y faces the iron.</summary>
    internal sealed class MiraCircuitBoard : System.IDisposable
    {
        public Transform Root { get; }
        public static Vector3 Pin(int i) => new(.031f + .020f * (i % 4), .002f, i < 4 ? .012f : -.012f);

        const int Sectors = 12, Steps = 4;
        readonly Material[] paints;
        readonly Mesh board, pins, fillets;
        readonly Vector3[] pinRest, pinVertices;
        readonly int[] bridges;
        readonly List<int> intact;
        int fault = -1, filled, depressed = -1;
        float pressure;

        public MiraCircuitBoard(Transform parent)
        {
            Root = new GameObject("Мира · плата привода").transform;
            Root.SetParent(parent, false);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Material Paint(string name, Color color, float gloss, float metal = 0)
            {
                var m = new Material(shader) { name = name, color = color, hideFlags = HideFlags.HideAndDontSave };
                m.SetFloat("_Smoothness", gloss);
                m.SetFloat("_Metallic", metal);
                return m;
            }

            paints = new[]
            {
                Paint("Лак", new Color(.055f,.36f,.30f), .39f),
                Paint("Дорожки под лаком", new Color(.24f,.57f,.41f), .44f, .12f),
                Paint("Медь", new Color(.96f,.55f,.22f), .50f, .40f),
                Paint("Припой", new Color(.82f,.86f,.87f), .53f, .39f),
                Paint("Маркировка", new Color(.97f,.92f,.73f), .30f),
                Paint("Графит", new Color(.068f,.099f,.113f), .27f),
                Paint("Керамика", new Color(.90f,.40f,.12f), .31f)
            };
            var body = new MiraMesh();
            var posts = new MiraMesh();
            var solder = new MiraMesh();
            Laminate(body);
            Components(body);
            for (int i = 0; i < 8; i++) Terminal(body, posts, solder, i);
            board = body.Build(Root, "Печатная плата", paints);
            pins = posts.Build(Root, "Выводы", paints);
            fillets = solder.Build(Root, "Кольца припоя", paints);
            pinRest = pins.vertices;
            pinVertices = pins.vertices;
            bridges = fillets.triangles;
            intact = new List<int>(bridges.Length);
        }

        // All joints share a mesh. Omit strips from one ring to expose the recessed fracture.
        public void ShowJoint(int index, int mask)
        {
            if (index == fault && filled == mask) return;
            fault = index;
            filled = mask;
            intact.Clear();
            const int stride = Steps * 6;
            for (int i = 0; i < bridges.Length; i += stride)
            {
                int section = i / stride;
                if (section / Sectors == index && (mask & (1 << (section % Sectors))) == 0) continue;
                for (int j = 0; j < stride; j++) intact.Add(bridges[i + j]);
            }
            fillets.SetTriangles(intact, 0, false);
        }

        public void Press(int index, float amount)
        {
            if (index < 0) amount = 0;
            if (depressed == index && Mathf.Approximately(pressure, amount)) return;
            depressed = index;
            pressure = amount;
            int count = pinRest.Length / 8;
            for (int i = 0; i < pinRest.Length; i++)
            {
                // A loose post rocks in its bore. Straight down travel alone is nearly
                // invisible when looking through the magnifier from directly above.
                Vector3 rest = pinRest[i];
                float sway = Mathf.Max(0,rest.y-.003f)*.36f;
                pinVertices[i] = i/count == index ? rest + new Vector3(-sway,-.0023f,sway*.45f)*amount : rest;
            }
            pins.vertices = pinVertices;
        }

        public void Dispose()
        {
            if (Root) Release(Root.gameObject);
            Release(board);
            Release(pins);
            Release(fillets);
            foreach (var m in paints) Release(m);
        }

        static void Release(Object asset)
        {
            if (Application.isPlaying) Object.Destroy(asset);
            else Object.DestroyImmediate(asset);
        }

        static void Terminal(MiraMesh body, MiraMesh posts, MiraMesh solder, int i)
        {
            Vector3 p = Pin(i) * 1000;
            float x = p.x, z = p.z;
            body.Turn(Finish.Copper, x,z, 48, (8.6f,0), (8.6f,.3f), (8.35f,.48f), (0,.48f));
            body.Turn(Finish.Steel, x,z, 48, (7.65f,.48f), (7.38f,.99f), (6.36f,1.86f));
            body.Turn(Finish.Steel, x,z, 48, (5.64f,2.14f), (4.05f,2.58f), (2.9f,3.27f), (2.2f,3.36f), (0,3.36f));
            body.Turn(Finish.Case, x,z, 48, (6.36f,1.86f), (6.22f,1.17f), (5.78f,1.36f), (5.64f,2.14f));
            solder.Turn(Finish.Steel, x,z, Sectors*Steps, (6.36f,1.86f), (5.64f,2.14f));
            posts.Turn(Finish.Steel, x,z, 20, (2.2f,1), (2.2f,6.4f), (1.75f,6.85f), (0,6.85f));

            // Pin IDs are printed towards the centreline, clear of the tool's sweep.
            int segments = new[] { 6, 91, 79, 102, 109, 125, 7, 127 }[i];
            float mid = Mathf.Sign(z) * 1.8f;
            void Mark(int bit, float dx, float dz, float w, float h)
            {
                if ((segments & (1 << bit)) != 0)
                    body.Print(Finish.Ink, x + dx, mid + dz, w, h);
            }
            Mark(0,0,1.22f,1.93f,.39f);
            Mark(1,.78f,.61f,.37f,1.19f);
            Mark(2,.78f,-.61f,.37f,1.19f);
            Mark(3,0,-1.22f,1.93f,.39f);
            Mark(4,-.78f,-.61f,.37f,1.19f);
            Mark(5,-.78f,.61f,.37f,1.19f);
            Mark(6,0,0,1.93f,.39f);
        }

        static void Laminate(MiraMesh b)
        {
            // Tile the four mounting corners separately so the bores remain open from both faces.
            b.Box(Finish.Mask, 0,0,188,68,-3,0);
            foreach (int side in new[] { -1, 1 })
            {
                b.Box(Finish.Mask, side*100,0,12,44,-3,0);
                foreach (int end in new[] { -1, 1 })
                {
                    float x = side*100, z = end*28;
                    Vector3 rim(int n)
                    {
                        Vector3 v = Radial(n,16);
                        v *= 6 / Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.z));
                        if (v.x*side > 5 && v.z*end > 5) v *= .75f;
                        return new Vector3(x,0,z) + v;
                    }
                    Vector3 bore(int n) => new Vector3(x,0,z) + Radial(n,16)*2.45f;
                    Vector3 h = Vector3.up*3;
                    for (int j = 0; j < 16; j++)
                    {
                        Vector3 a = rim(j), c = rim(j+1), d = bore(j), e = bore(j+1);
                        b.Quad(Finish.Mask,a,d,e,c);
                        b.Quad(Finish.Mask,c-h,e-h,d-h,a-h);
                        b.Quad(Finish.Mask,a-h,a,c,c-h);
                        b.Quad(Finish.Copper,d,d-h,e-h,e);
                    }
                    b.Turn(Finish.Copper,x,z,16,(4,0),(3.88f,.12f),(2.45f,.12f),(2.45f,0));
                }
            }
        }

        static void Components(MiraMesh b)
        {
            // Quad flat package with bent legs and a pin-one dimple.
            b.Box(Finish.Case,-44,0,29,29,.45f,5,.95f);
            b.Turn(Finish.Trace,-54,10,16,(1.4f,5),(0,5.1f));
            b.Turn(Finish.Steel,-49,2,24,(4.75f,5.04f),(4.2f,5.04f));
            b.Print(Finish.Steel,-49,1,6,.66f,5.05f);
            b.Quad(Finish.Steel,new(-51,5.05f,1.7f),new(-48,5.05f,5),new(-48,5.05f,1.7f),new(-51,5.05f,1.7f));
            for (int j=0;j<5;j++) b.Print(Finish.Steel,-42+j*1.7f,2,j%2==0?.9f:.45f,5,5.04f);
            b.Print(Finish.Steel,-44,-5,19,.52f,5.04f);
            b.Print(Finish.Steel,-47,-7,13,.52f,5.04f);
            for (int i = 0; i < 10; i++)
            {
                float t = (i-4.5f)*2.55f;
                foreach (int s in new[] {-1,1})
                {
                    b.Box(Finish.Steel,-44+s*16,t,4,1.14f,0,.86f);
                    b.Box(Finish.Steel,-44+s*15,t,2,1.14f,.8f,2.31f,.26f);
                    b.Box(Finish.Steel,-44+t,s*16,1.14f,4,0,.86f);
                    b.Box(Finish.Steel,-44+t,s*15,1.14f,2,.8f,2.31f,.26f);
                    b.Print(Finish.Trace,-44+t,s*21,1,8);
                    b.Turn(Finish.Copper,-44+t,s*25,12,(.95f,.09f),(.52f,.09f));
                    b.Print(Finish.Trace,-64,t,9,.84f);
                    b.Print(Finish.Trace,-19,t,15,.84f);
                }
            }
            foreach (int s in new[] {-1,1})
            {
                // Power routing fans out to both sides of the connector.
                for (int i = 0; i < 4; i++)
                {
                    float lane = (22 + i*2.6f)*s;
                    float x = Pin(i).x*1000;
                    float start = 16-i*4;
                    b.Print(Finish.Trace,(x+start)/2,lane,x-start+1.31f,1.31f);
                    b.Print(Finish.Trace,x,(lane+s*17)/2,1.31f,Mathf.Abs(lane)-17);
                    b.Print(Finish.Trace,start,(lane+s*10)/2,1.31f,Mathf.Abs(lane)-10);
                }
                b.Print(Finish.Ink,60,32.5f*s,62,.49f);
                b.Print(Finish.Ink,20.5f,s*14,.5f,25);
                b.Box(Finish.Case,0,s*10,32,8,.4f,5,.7f);
                for (int i = 0; i < 8; i++)
                {
                    float x = -12 + 4*i;
                    b.Box(Finish.Steel,x,s*10,1.86f,12,.12f,1.1f,.27f);
                }
                for (int i = 0; i < 2; i++)
                {
                    float x = -82 + 18*i, z = s*20;
                    b.Turn(Finish.Case,x,z,32,(7.6f,0),(7.6f,1),(7,1.4f),(7,11.8f),(6.5f,12.4f),(0,12.4f));
                    b.Turn(Finish.Steel,x,z,32,(5.9f,12.4f),(5.6f,12.75f),(0,12.75f));
                    b.Print(Finish.Case,x,z,.48f,8,12.83f);
                    b.Print(Finish.Case,x,z,8,.48f,12.83f);
                    b.Print(Finish.Ink,x,s*29,3,.52f);
                    b.Print(Finish.Ink,x,s*29,.52f,3);
                }
                for (int i = 0; i < 4; i++)
                {
                    float x = -83 + 6*i;
                    b.Box(Finish.Steel,x,s*5,3.8f,8,0,1.9f,.32f);
                    b.Box(Finish.Ceramic,x,s*5,4,5,0,2.3f,.4f);
                    b.Box(Finish.Steel,-28+i*7,s*23,4,9,0,1.3f,.25f);
                    b.Box(Finish.Case,-28+i*7,s*23,4,5,0,1.7f,.29f);
                }
                b.Box(Finish.Ink,-97,s*8,11,15,0,7,.76f);
                for (int i = 0; i < 3; i++)
                {
                    b.Box(Finish.Case,-97,s*(3+i*5),7,3,7,7.33f);
                    b.Box(Finish.Copper,-97,s*(3+i*5),2,1.6f,7.3f,8.45f,.21f);
                }
            }
        }
    }
}
