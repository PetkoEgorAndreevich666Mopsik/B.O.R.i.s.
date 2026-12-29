using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        // Sweep successive sections of a die along local X. The shared rows
        // give the rolled edges continuous normals under the workshop probe.
        // Straight half-spans of zero make the same tool a circular lathe.
        void PostProfile(Material finish, Vector3 centre, Quaternion rotation, Vector2 span,
            bool fill, bool openTop, params (float x, float radius)[] rows)
        {
            bool round = span == Vector2.zero;
            int count = round ? 64 : 36;
            var mesh = Part(finish);
            int start = mesh.vertices.Count;
            for (int k = 0; k < rows.Length; k++)
            {
                var (x, r) = rows[k];
                for (int i = 0; i < count; i++)
                {
                    int quadrant = i / 9;
                    float theta = round ? i * Mathf.PI / 32 : (quadrant + i % 9 / 8f) * Mathf.PI / 2;
                    float y = Mathf.Sin(theta)*r + (quadrant < 2 ? span.x : -span.x);
                    float z = Mathf.Cos(theta)*r + (quadrant is 0 or 3 ? span.y : -span.y);
                    var p = rotation * new Vector3(x, y, z);
                    mesh.vertices.Add(centre + p);
                    mesh.uv.Add(new Vector2(y + .61f*x, z - .49f*x));
                    if (k == 0 || (openTop && i == 8)) continue;
                    int a = start + (k - 1)*count + i, b = a + (i+1 == count ? 1-count : 1);
                    mesh.indices.Add(a); mesh.indices.Add(a+count); mesh.indices.Add(b+count);
                    mesh.indices.Add(b+count); mesh.indices.Add(b); mesh.indices.Add(a);
                }
            }
            if (!fill) return;
            int hub = mesh.vertices.Count;
            float depth = rows[rows.Length-1].x;
            mesh.vertices.Add(centre + rotation * new Vector3(depth,0,0));
            mesh.uv.Add(new(.61f*depth,-.49f*depth));
            for (int i = 0; i < count; i++)
            {
                mesh.indices.Add(hub);
                mesh.indices.Add(hub-count+(i+1)%count);
                mesh.indices.Add(hub-count+i);
            }
        }

        void PostTurn(Material finish, Vector3 origin, Vector3 axis, bool fill,
            params (float x, float radius)[] rows) =>
            PostProfile(finish, origin, Quaternion.FromToRotation(Vector3.right, axis), Vector2.zero, fill, false, rows);

        void PostRivet(Vector3 at, Vector3 axis, float r)
        {
            Tube(shadow, at, at+axis*.002f, r*1.2f, 16);
            Tube(steel, at+axis*.002f, at+axis*.008f, r, 16, r*.86f);
            Tube(graphite, at+axis*.008f, at+axis*.009f, r*.45f, 6);
        }

        // C-section backing, open to the front. A thin bronze wear line
        // distinguishes the return of the pressed shell from the gasket.
        void PostCabinet(Material casting, Material edge, Material bronze)
        {
            var centre = new Vector3(-4.814f, 1.346f, MailZ);
            void Shell(Material m, params (float,float)[] rows) =>
                PostProfile(m,centre,Quaternion.identity,new(.304f,.150f),false,false,rows);

            Shell(graphite,(-.47f,.111f),(-.43f,.111f),(-.425f,.106f),(-.425f,.084f));
            PostProfile(casting,centre,Quaternion.identity,new(.304f,.150f),false,true,
                (-.441f,.094f),(-.071f,.094f),(-.067f,.092f),(-.061f,.092f),(-.058f,.094f),(-.008f,.094f));
            Shell(edge,(-.008f,.094f),(-.002f,.089f),(0,.084f));
            Shell(casting,(0,.084f),(0,.061f),(-.002f,.057f));
            Shell(bronze,(-.002f,.057f),(-.006f,.054f),(-.014f,.054f));
            PostProfile(graphite,centre,Quaternion.identity,new(.304f,.150f),false,true,
                (-.014f,.054f),(-.32f,.054f),(-.351f,.04f));
            // Pierced top plate. The 236 mm rings travel through the 256 mm bore.
            void Roof(Material m, float y, float back, float front, int sign)
            {
                Vector3 Ring(int i,bool outer)
                {
                    float a = Mathf.PI*i*sign/32;
                    float u = Mathf.Cos(a), v = Mathf.Sin(a);
                    float r = Mathf.Max(Mathf.Abs(u),Mathf.Abs(v));
                    return new(PipeX + (outer ? u/r*(u>0?front:back) : u*.128f),y,
                        MailZ + (outer ? v/r*.15f : v*.128f));
                }
                for (int i=0;i<64;i++)
                    Part(m).Quad(Ring(i,false),Ring(i+1,false),Ring(i+1,true),Ring(i,true));
            }
            Roof(casting,1.744f,.288f,.145f,1);
            Roof(graphite,1.704f,.198f,.139f,-1);
            PostTurn(shadow,new(PipeX,1.704f,MailZ),Vector3.up,false,(1.96f,.128f),(0,.128f));
            Fillet(shadow,new(-5.20f,1.346f,MailZ),new(.073f,.748f,.426f),.029f);
            Block("Почтовый пост",new(-5.131f,1.387f,MailZ),new(.319f,.785f,.518f));
            for (int s=-1; s<=1; s+=2)
            {
                var axis = Vector3.forward*s;
                foreach (float y in new[]{1.105f,1.356f,1.591f})
                    PostRivet(new(-5.17f,y,MailZ+s*.243f),axis,.014f);
                var pivot = Trunnion + axis*.195f;
                Fillet(casting,pivot + axis*.031f + new Vector3(-.062f,0,0),new(.154f,.124f,.041f),.019f);
                PostTurn(shadow,pivot,axis,false,(-.01f,.058f),(.051f,.058f));
                PostTurn(casting,pivot,axis,false,(.045f,.067f),(.049f,.071f),(.066f,.071f),(.07f,.068f));
                PostTurn(edge,pivot,axis,false,(.07f,.068f),(.074f,.066f),(.075f,.062f),(.075f,.036f));
                PostTurn(shadow,pivot,axis,true,(.074f,.036f),(.076f,.036f));
                PostTurn(bronze,pivot,axis,true,(.075f,.03f),(.082f,.03f),(.085f,.026f),(.085f,.024f));
            }
        }

        void PostLine(Material casting, Material edge, Material bronze)
        {
            Vector3 pipe = new(PipeX,1.74f,MailZ);
            PostTurn(iron,pipe,Vector3.up,false,(0,.139f),(2.26f,.139f));
            PostTurn(casting,pipe,Vector3.up,false,(0,.165f),(.021f,.165f),(.026f,.16f),(.026f,.138f));
            for(int i=0; i<4; i++)
            {
                var p = pipe + Vector3.up*(.113f + i*.663f);
                PostTurn(shadow,p,Vector3.up,false,(-.037f,.144f),(.037f,.144f));
                PostTurn(casting,p,Vector3.up,false,(-.032f,.14f),(-.032f,.161f),(-.028f,.167f),
                    (.028f,.167f),(.032f,.161f),(.032f,.14f));
                Fillet(graphite,p - Vector3.right*.225f,new(.209f,.081f,.202f),.014f);
                for(int j=-3;j<=3;j++)
                {
                    var d = new Vector3(Mathf.Cos(.49f*j),0,Mathf.Sin(.49f*j));
                    PostRivet(p+d*.166f,d,.012f);
                }
            }

            var gauge = new Vector3(-4.907f,1.94f,MailZ+.27f);
            // Pressure tapping with a swept quarter bend and gland nut.
            Vector3 bend = new(PipeX,1.771f,MailZ+.231f);
            Tube(iron, bend-Vector3.forward*.10f, bend, .019f, 20);
            Tube(bronze,bend-Vector3.forward*.049f,bend-Vector3.forward*.023f,.025f,8);
            var elbow = Part(iron);
            Vector3 Elbow(int i,int j)
            {
                float a = Mathf.PI*i/24, b = Mathf.PI*j/8;
                float radius = .039f + .019f*Mathf.Cos(b);
                return bend + new Vector3(.019f*Mathf.Sin(b),.039f-radius*Mathf.Cos(a),radius*Mathf.Sin(a));
            }
            for(int i=0;i<12;i++)
            for(int j=0;j<16;j++)
                elbow.Quad(Elbow(i,j),Elbow(i,j+1),Elbow(i+1,j+1),Elbow(i+1,j));
            var stem = bend + new Vector3(0,.039f,.039f);
            Tube(iron,stem,stem+Vector3.up*.04f,.019f,20);
            Tube(bronze,stem-Vector3.up*.004f,stem+Vector3.up*.018f,.027f,8);

            void Dial(Material m, bool filled, params (float,float)[] rows) =>
                PostTurn(m,gauge,Vector3.right,filled,rows);
            PostTurn(graphite,gauge,Vector3.left,true,(.086f,.083f),(.09f,.083f));
            Dial(casting,false,(-.09f,.083f),(-.083f,.091f),(-.075f,.094f),(-.013f,.094f),(-.008f,.097f));
            Dial(edge,false,(-.008f,.097f),(.009f,.097f),(.013f,.096f),(.016f,.092f),(.016f,.089f));
            Dial(bronze,false,(.016f,.089f),(.015f,.085f),(.012f,.083f));
            Dial(shadow,false,(.012f,.083f),(-.012f,.083f));
            Dial(paper,true,(-.015f,.084f),(-.011f,.084f));
            for(int i=-12;i<=12;i++)
            {
                var turn=Quaternion.Euler(i*11,0,0);
                bool major = i%3 == 0;
                Box(i>9?oxide:shadow,gauge-Vector3.right*.01f + turn*Vector3.up*(major?.066f:.07f),
                    new(.001f,major?.017f:.009f,major?.0026f:.0014f),turn);
            }
            Dial(glass,true,(.008f,.083f),(.011f,.077f),(.014f,.059f),(.015f,.042f));
            Dial(steel,true,(-.01f,.006f),(.004f,.006f),(.006f,.004f));
            Tube(bronze,Bleed,Bleed+Vector3.forward*.071f,.022f,16);
            Tube(iron,Bleed,Bleed+Vector3.forward*.034f,.031f,6);
            Tube(shadow,Bleed,Bleed-Vector3.forward*.012f,.021f,16);
            Tube(steel,Bleed-Vector3.forward*.012f,Bleed-Vector3.forward*.022f,.024f,16,-1,false);
            Flush(IntakeNode("Пневмопочта",Vector3.zero));

            pressureArm=IntakeNode("Манометр • давление",gauge-Vector3.right*.004f);
            Tube(shadow,new(0,-.035f,0),new(0,.071f,0),.004f,8,.0013f);
            Box(shadow,new(0,-.031f,0),new(.004f,.011f,.011f),Quaternion.Euler(45,0,0));
            Tube(shadow,new(-.002f,0,0),new(.004f,0,0),.011f,24);
            Flush(pressureArm);
            pressureArm.localRotation=Quaternion.Euler(-132,0,0);
        }
    }
}
