using System.Collections.Generic;
using UnityEngine;
using static BORis.MiraMesh.Finish;

namespace BORis
{
    // The underside of the closed FBX block is replaced with working parts once
    // the block is seated fins down. Local +Z is the far edge of the bench.
    internal sealed class MiraControllerModel : System.IDisposable
    {
        public readonly Transform Root, Housing, Lid, Iron;
        public readonly Transform[] Clips = new Transform[2];
        public readonly MiraCircuitBoard Board;
        readonly List<Mesh> meshes = new();
        readonly Material[] paints;
        readonly Transform[] pivots = new Transform[2];
        public static readonly Vector3 LidHome = new(0,.095f,.024f), LidTray = new(0,.021f,.152f);
        public static readonly Vector3 BoardHome = new(0,.080f,.024f), BoardTray = new(0,.034f,-.108f);

        static Transform Child(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        public MiraControllerModel(Transform bench)
        {
            Root = Child(bench,"Controller work pad",new Vector3(1.028f,1.101f,-.172f));
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Material Paint(Color color, float gloss, float metal = 0)
            {
                var m = new Material(shader) { color = color, hideFlags = HideFlags.HideAndDontSave };
                m.SetFloat("_Smoothness", gloss);
                m.SetFloat("_Metallic", metal);
                return m;
            }
            paints = new Material[(int)Brass+1];
            paints[(int)Mask] = Paint(new Color(.055f,.52f,.47f), .47f);
            paints[(int)Copper] = Paint(new Color(.88f,.46f,.24f), .5f,.35f);
            paints[(int)Steel] = Paint(new Color(.71f,.78f,.78f),.52f,.49f);
            paints[(int)Ink] = Paint(new Color(.95f,.92f,.76f),.27f);
            paints[(int)Case] = Paint(new Color(.095f,.16f,.16f),.34f);
            paints[(int)Rubber] = Paint(new Color(.08f,.115f,.121f),.14f);
            paints[(int)Olive] = Paint(new Color(.51f,.57f,.29f), .41f,.11f);
            paints[(int)Edge] = Paint(new Color(.24f,.30f,.16f), .32f);
            paints[(int)Felt] = Paint(new Color(.27f,.385f,.36f),.15f);
            paints[(int)Brass] = Paint(new Color(.98f,.68f,.22f), .4f,.22f);
            Pad();
            Housing = Child(Root,"Controller assembly",Vector3.zero);
            Shell();
            Lid = Child(Housing,"ServiceLid",LidHome);
            Cover();
            Board = new MiraCircuitBoard(Housing);
            Board.Root.name = "ServicePCB";
            Board.Root.localPosition = BoardHome;
            Iron = Child(Root,"ServiceIron",Vector3.zero);
            Tip();
            Iron.gameObject.SetActive(false);
            Housing.gameObject.SetActive(false);
        }

        void Bake(MiraMesh mesh, Transform part, string label) => meshes.Add(mesh.Build(part,label,paints));

        void Pad()
        {
            var m = new MiraMesh();
            m.Box(Rubber,0,0,424,408,0,11,4);
            m.Box(Felt,0,0,418,402,8,15,3);
            m.Box(Case,0,24,317,113,15,19,3);
            m.Box(Rubber,0,24,264,100,19,21,1);
            m.Box(Case,0,152,264,95,15,21,2);
            m.Box(Case,0,-108,296,128,15,19,3);
            m.Box(Rubber,0,-108,268,108,19,20,1);
            for (int i=-18; i<=18; ++i)
                m.Print(Felt,6*i,-153,1.2f,i%5==0 ? 9:4,20.2f);
            foreach (int s in new[] {-1,1})
            {
                m.Box(Rubber,s*95,-108,25,79,20,31,3);
                m.Box(Mask,s*111,-108,7,47,20,32,2);
                m.Box(Rubber,s*132,24,8,85,19,33,2);
                for(int i=0;i<9;i++) m.Box(Case,s*183,-140+36*i,12,28,15,17,1);
                m.Print(Ink,s*136,-108,2,14,19.2f);
                if (s==1) m.Print(Ink,s*136,-108,14,2,19.2f);
            }
            Bake(m,Root,"Ложе и опоры платы");
        }

        void Shell()
        {
            var m = new MiraMesh();
            m.Box(Edge,0,24,246,86,27,66,4);
            m.Box(Olive,0,24,248,88,39,70,3);
            m.Box(Case,0,24,221,75,70,71);
            for (int i=0; i<5; ++i) m.Box(Steel,-92+22*i,24,14,72,21,32,3);
            for (int i=0; i<8; ++i)
            {
                var pin = MiraCircuitBoard.Pin(i)*1000;
                m.Turn(Brass,pin.x,pin.z+24,18,(4,71),(4,76),(3,77),(0,77));
            }
            foreach (int s in new[] {-1,1})
            {
                m.Box(Olive,0,24+s*41,244,6,65,94,1);
                m.Box(Edge,0,24+s*41,239,4,94,95);
                m.Box(Olive,s*116,24,13,79,65,94,1);
                m.Box(Rubber,s*116,24,9,35,88,95,1);
                for (int j=-1; j<=1; j+=2)
                    m.Turn(Brass,s*100,24+j*28,16,(5,71),(5,77),(2.1f,77),(2.1f,81),(0,81));

                int i = s==1 ? 1 : 0;
                pivots[i] = Child(Housing,"Spring "+i,new Vector3(s*.124f,.063f,.024f));
                Clips[i] = Child(pivots[i],"ServiceClip"+i,new Vector3(-s*.006f,.051f,0));
                var clip = new MiraMesh();
                clip.Box(Steel,s*9,0,4,22,-53,2,1);
                clip.Box(Brass,0,0,26,29,-6,4,2);
                clip.Box(Copper,-s*9,0,6,23,-11,0,1);
                for (int j=-1;j<=1;j++) clip.Box(Copper,j*5,0,2,19,4,5,.45f);
                Bake(clip,Clips[i],"Язычок");
            }
            Bake(m,Housing,"Корпус и опоры");
        }

        public void Flex(int i, float amount) =>
            pivots[i].localRotation = Quaternion.Euler(0,0,(i==0 ? 1:-1)*amount*46);

        void Cover()
        {
            var m = new MiraMesh();
            m.Box(Edge,0,0,245,87,0,5,1);
            m.Box(Olive,0,0,246,86,3,13,4);
            m.Box(Edge,-54,0,80,58,12,14,1);
            for (int i=0; i<6; i++)
            {
                float x = -84+i*12;
                m.Box(Rubber,x,0,7,47,14,14.6f);
                m.Box(Olive,x-1,0,6,48,14.6f,18,1.5f);
            }
            m.Box(Mask,44,0,93,57,13,15,1);
            // Port insignia, two stripes and a serial stamped in the enamel.
            m.Turn(Ink,24,0,36,(17,15.2f),(15,15.2f));
            m.Print(Ink,24,-5,20,3,15.2f);
            m.Quad(Ink,new(17,15.2f,-2),new(25,15.2f,10),new(25,15.2f,-2),new(17,15.2f,-2));
            m.Print(Ink,30,1,5,6,15.2f);
            m.Print(Ink,64,12,31,3,15.2f);
            m.Print(Ink,59,5,21,2,15.2f);
            for(int i=0; i<11;i++) m.Print(Ink,49+3*i,-9, i%3==1?2:1,10,15.2f);
            foreach (int s in new[] {-1,1})
            {
                m.Box(Edge, s*111,0,12,32,10,14,1);
                for (int j=-1;j<=1;j+=2) m.Turn(Steel,s*105,j*27,16,(2.8f,13),(2,14),(0,14));
            }
            Bake(m,Lid,"Радиатор и клеймо");
        }

        void Tip()
        {
            var m = new MiraMesh();
            m.Turn(Copper,0,0,20,(0,0),(.58f,.08f),(1.9f,9),(1.9f,15));
            m.Turn(Steel,0,0,24,(1.85f,12),(3.2f,14),(3.2f,36),(4,39));
            for(int j=0;j<3;j++) m.Turn(Case,0,0,24,(3.3f,26+j*3),(3.3f,27+j*3));
            m.Turn(Brass,0,0,24,(4,38),(6,40),(6,44));
            m.Turn(Rubber,0,0,32,(6,44),(10,46),(10,50),(8,52),(8,97));
            for(int j=0;j<8;j++) m.Turn(Case,0,0,32,(8,54+j*4),(8.6f,55+j*4),(8,56+j*4));
            m.Turn(Mask,0,0,32,(8,92),(10,95),(10,151),(6,157),(2,158));
            m.Turn(Rubber,0,0,16,(2,158),(2,320));
            Bake(m,Iron,"Жало и рукоять");
        }

        public void Dispose()
        {
            Board.Dispose();
            foreach (var mesh in meshes) Object.Destroy(mesh);
            foreach (var m in paints) if (m) Object.Destroy(m);
            if (Root) Object.Destroy(Root.gameObject);
        }
    }
}
