using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        const int PacketCream=0xe5d8be, PacketRoof=0xa64a37, PacketNavy=0x142e41;
        static readonly float[] Stations={-31,-29,-22,-15,6,14,19,24,28,32};
        static readonly float[] HalfBeam={5,6.5f,7,7,7,7,6.6f,5.1f,3,.07f};
        static readonly float[] Sheer={0,0,0,0,0,.3f,.74f,1.44f,2.2f,3};

        // Keep the original 63 m hull and deck elevations. The same stations
        // drive the plating, chine guards, portholes and boarding threshold.
        static Vector3 At(int i,float h)
        {
            float u=h/6, d=Sheer[i], flare=Clamp01(1-u);
            return new(Stations[i]-flare*(1.36f*d-(i==0?1:0)),h+u*u*d,HalfBeam[i]*(1-flare*(.11f+.1f*d)));
        }

        void Plate(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int paint)
        {
            int n=positions.Count;
            positions.Add(a);positions.Add(b);positions.Add(c);positions.Add(d);
            Color tint=Tint(paint,.31f);
            for(int i=0;i<4;i++) colours.Add(tint);
            Face(n,n+1,n+2);
            Face(n,n+2,n+3);
        }

        // Chambers with cropped corners and a continuous, slightly raked roof.
        // Hard normals on long panels keep the windows straight in grazing light.
        void DeckHouse(float aft,float fore,float bottom,float top,float beam,int paint,
            float corner=.32f,float rake=0)
        {
            float bevel=Min(corner,Min((fore-aft)*.45f,beam*.85f));
            Vector3[] deck={
                new(aft+bevel,bottom,-beam),new(fore-bevel,bottom,-beam),
                new(fore,bottom,-beam+bevel),new(fore,bottom,beam-bevel),
                new(fore-bevel,bottom,beam),new(aft+bevel,bottom,beam),
                new(aft,bottom,beam-bevel),new(aft,bottom,-beam+bevel)};
            Vector3 rise=new(rake,top-bottom,0);
            for(int i=0;i<8;i++)
            {
                int j=(i+1)%8;
                Plate(deck[i],deck[i]+rise,deck[j]+rise,deck[j],paint);
            }
            for(int i=1;i<=5;i+=2)
            {
                Plate(deck[0],deck[i],deck[i+1],deck[i+2],Graphite);
                Plate(deck[0]+rise,deck[i+2]+rise,deck[i+1]+rise,deck[i]+rise,paint);
            }
        }

        internal void FitPacket(Transform ship,Material enamel)
        {
            // Split along the two rubbing strips, the sheer and the boot stripe.
            // Close the transom and stem all the way down through the troughs.
            Vector3 Other(Vector3 p)=>new(p.x,p.y,-p.z);
            float[] h={-1.8f,.42f,1.05f,4.95f,5.43f,6};
            int[] coat={0x7c332a,0x592d29,PacketNavy,0x9a693d,0x355268};
            int end=Stations.Length-1;
            for(int i=0;i<end;i++)
            {
                for(int j=0;j<coat.Length;j++)
                {
                    Vector3 a=At(i,h[j]),b=At(i,h[j+1]),c=At(i+1,h[j+1]),d=At(i+1,h[j]);
                    Plate(d,c,b,a,coat[j]);
                    Plate(Other(a),Other(b),Other(c),Other(d),coat[j]);
                    if(i==0) Plate(a,b,Other(b),Other(a),coat[j]);
                    if(i==end-1) Plate(Other(d),Other(c),c,d,coat[j]);
                }
                Vector3 top=At(i,6),next=At(i+1,6);
                Plate(Other(top),top,next,Other(next),0x65584a);
                Vector3 keel=At(i,h[0]),bottom=At(i+1,h[0]);
                Plate(keel,Other(keel),Other(bottom),bottom,Ink);
            }
            DeckHouse(-25,20,5.99f,9.65f,6.23f,PacketCream,.51f);
            DeckHouse(-26,21,9.64f,9.93f,6.86f,0x395364);
            DeckHouse(-26,21,9.93f,10.13f,6.86f,0xa0a295);
            DeckHouse(-22,18,10.1f,13.49f,5.94f,PacketCream,.48f);
            DeckHouse(-23,18.8f,13.45f,13.64f,6.45f,PacketNavy);
            DeckHouse(-23,18.8f,13.64f,13.99f,6.45f,PacketRoof);
            DeckHouse(-7,8.12f,13.98f,16.84f,4.75f,PacketCream);
            DeckHouse(-7.35f,8.12f,16.84f,17.1f,5.03f,PacketRoof);
            DeckHouse(7,17,13.98f,15.16f,6.33f,PacketCream);
            DeckHouse(8,17,15.15f,17.35f,6.16f,0x1c3542);
            DeckHouse(7.5f,18.12f,17.32f,17.55f,6.56f,PacketCream);
            DeckHouse(7.5f,18.12f,17.55f,17.93f,6.56f,PacketRoof);
            PacketStack();
            var hull=new Mesh{name="Island line • plated hull and deckhouses"};
            hull.SetVertices(positions);
            hull.SetColors(colours);
            hull.SetTriangles(faces,0);
            hull.RecalculateNormals();
            hull.UploadMeshData(true);
            meshes.Add(hull);
            positions.Clear();colours.Clear();faces.Clear();
            ship.GetComponent<MeshFilter>().sharedMesh=hull;
            ship.GetComponent<MeshRenderer>().sharedMaterial=enamel;

            for(int s=-1;s<=1;s+=2) SaloonSide(s);
            FerryBridge();
            Finish(ship,"Port saloons and davits").GetComponent<Renderer>().sharedMaterial=enamel;
            PacketDecks();
            FerryHull();
            Finish(ship,"Mooring gear and hull fittings").GetComponent<Renderer>().sharedMaterial=enamel;
        }

        void PacketDecks()
        {
            Vector3 up=Vector3.up;
            void Guard(Vector3 a,Vector3 b)
            {
                int n=CeilToInt((b-a).magnitude/1.88f);
                for(int i=0;i<n;i++)
                {
                    Vector3 p=Vector3.Lerp(a,b,(float)i/n);
                    Shaft(p,p+up*1.05f,.039f,Slate,6);
                }
                Shaft(a+up*.47f,b+up*.47f,.035f,Slate,6);
                Shaft(a+up*1.05f,b+up*1.05f,.056f,Graphite,7);
            }
            for(int s=-1;s<=1;s+=2)
            {
                float start=s==1 ? -25.81f : 20.81f, end=s==1 ? 20.81f : -25.81f;
                Guard(new(start,10.11f,6.66f*s),new(end,10.11f,6.66f*s));
                Guard(new(end,10.11f,6.66f*s),new(end,10.11f,-6.66f*s));
                Guard(new(-22.75f,13.97f,6.26f*s),new(-22.75f,13.97f,0));
                Guard(new(7.75f,17.9f,6.37f*s),new(7.75f,17.9f,0));
                // A sheltered timber bench either side of the aft door.
                for(int i=0;i<3;i++)
                {
                    Case(new(-25.89f+i*.2f,6.48f,3.29f*s),new(.172f,.079f,3.14f),0x955e3b);
                    Case(new(-25.37f+i*.033f,6.66f+i*.193f,3.29f*s),new(.076f,.156f,3.14f),0xaa7747);
                }
                for(int j=-1;j<=1;j+=2)
                {
                    Vector3 leg=new(-25.67f,5.99f,3.29f*s+1.22f*j);
                    Shaft(leg,leg+up*.45f,.08f,Slate);
                    Shaft(leg+up*.428f,leg+new Vector3(.41f,1.16f,0),.056f,Graphite,7);
                    Shaft(leg+new Vector3(-.3f,.42f,0),leg+new Vector3(.31f,.42f,0),.055f,Graphite,7);
                }

                // Paired mooring bitts on welded pads and a capstan
                // recessed at the foot of the raised foredeck.
                for(int i=0;i<2;i++)
                {
                    var pad=i==0 ? new Vector3(-28.1f,6,4.9f*s) : new Vector3(23.5f,7.36f,3.86f*s);
                    Case(pad,new(1.85f,i==0 ? .13f : .38f,.88f),Slate);
                    for(int k=-1;k<=1;k+=2)
                    {
                        Vector3 p=pad+Vector3.right*(.41f*k);
                        Shaft(p,p+up*.64f,.205f,Ink,10);
                        Shaft(p+up*.62f,p+up*.71f,.275f,Graphite,10);
                    }
                }
                Vector3 drum=new(24.4f,7.38f,1.65f*s);
                Shaft(drum-up*.11f,drum+up*.28f,.68f,Graphite,14,.49f);
                Shaft(drum+up*.28f,drum+up*.84f,.38f,Ink,14);
                Shaft(drum+up*.84f,drum+up*.98f,.55f,Slate,14);
                // Wrap the raised rubbing strakes around the sloped transom.
                for(int i=0;i<2;i++)
                {
                    Vector3 p=At(0,i==0 ? 2.15f : 6);
                    Shaft(new(p.x,p.y,0),new(p.x,p.y,p.z*s),i==0 ? .18f : .15f,Ink,9);
                }
            }
            Shaft(new(7.75f,17.9f,0),new(7.75f,18.95f,0),.046f,Graphite);
            Shaft(new(-22.75f,13.97f,0),new(-22.75f,15.53f,0),.08f,Graphite);
            Shaft(new(-22.75f,15.49f,0),new(-22.75f,15.7f,0),.155f,Ink);
            Oval(new(-22.88f,15.59f,0),new(.1f,.099f,.142f),0xffecc3,9,1);
            // Maintenance ladder inclined with the transom.
            Vector3 Ladder(float y,float z)=>new(At(0,y).x-.19f,y,z);
            for(int i=0;i<=13;i++)
            {
                float y=1.47f+i*.346f;
                Shaft(Ladder(y,2.42f),Ladder(y,3.11f),.04f,Pearl,7);
            }
            foreach(float z in new[]{2.42f,3.11f})
            {
                Shaft(Ladder(1.43f,z),Ladder(6,z),.06f,Slate,8);
                Shaft(Ladder(6,z),Ladder(6,z)+up*1.06f,.054f,Slate,8);
                Shaft(Ladder(6,z)+up*1.06f,Ladder(6,z)+up*1.06f+Vector3.right*.21f,.054f,Slate,8);
                for(int j=0;j<3;j++)
                {
                    var p=Ladder(1.65f+2.02f*j,z);
                    Shaft(p,p+Vector3.right*.22f,.06f,Slate);
                }
            }
        }

        static Vector3 PacketOutlet(int i) => new(-14.12f+1.95f*i,20.9f,0);

        void PacketStack()
        {
            // Faded oxide funnel, pale collar, three separate cowlings.
            DeckHouse(-15,-6.95f,13.98f,15,3.7f,Ink);
            DeckHouse(-14,-7.1f,15,18.12f,2.56f,0xba4a31,.77f,-.93f);
            DeckHouse(-14.93f,-8.03f,18.12f,18.96f,2.56f,PacketCream,.77f,-.25f);
            DeckHouse(-15.18f,-8.28f,18.96f,20.2f,2.56f,Ink,.77f,-.36f);
            for(int i=0;i<3;i++)
            {
                Vector3 p=PacketOutlet(i)-.71f*Vector3.up;
                Shaft(p,p+.65f*Vector3.up,.71f,Graphite,12,.64f);
                Shaft(p+.59f*Vector3.up,p+.69f*Vector3.up,.69f,Slate,12);
                Shaft(p+.68f*Vector3.up,p+.71f*Vector3.up,.53f,Seal,12);
            }
            // Mast feet, stays and a short folded harbour pennant.
            Shaft(new(6,17,0),new(5.4f,24,0),.29f,PacketCream,12,.095f);
            Shaft(new(5.61f,21.6f,-2),new(5.61f,21.6f,2),.092f,Graphite,9);
            for(int s=-1;s<=1;s+=2)
            {
                Shaft(new(5.61f,21.6f,1.95f*s),new(3.35f,17.04f,4.53f*s),.031f,Ink,6);
                Shaft(new(5.61f,21.6f,1.95f*s),new(5.61f,22.28f,1.95f*s),.031f,Slate,6);
                Oval(new(5.61f,22.31f,1.95f*s),Vector3.one*.086f,Lamp,8,1);
                for(int i=0;i<6;i++)
                {
                    float y=15.41f+i*.29f;
                    float x=-11.02f-.296f*(y-15);
                    Case(new(x,y,2.57f*s),new(3.7f,.12f,.14f),0x652e29);
                }
            }
            Oval(new(5.4f,24.06f,0),new(.19f,.29f,.19f),Lamp,10,1);
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 p=new(5.49f,22.51f,0),q=new(4.22f,22.62f,.35f),r=new(2.53f,22.34f,.15f);
                Vector3 up=Vector3.up;
                if(s>0) {Plate(p,p+up,q+up,q,Red);Plate(q,q+up,r+.85f*up,r,Red);}
                else {Plate(q,q+up,p+up,p,Red);Plate(r,r+.85f*up,q+up,q,Red);}
            }
            Shaft(new(10,17.88f,0),new(10,19.63f,0),.24f,Ink,12);
            Case(new(10,19.72f,0),new(.73f,.39f,3.52f),PacketCream);
        }

        void SaloonSide(int side)
        {
            // Both sides become visible on the turn. Keep the warm lower
            // row readable from the bench, with quieter upper compartments.
            Vector3 normal=Vector3.forward*side;
            for(int row=0;row<2;row++)
            {
                float z=6.26f-row*.29f,y=7.86f+3.87f*row;
                float length=43.66f-row*4.32f;
                Vector3 centre=new(-2.25f,y,z*side);
                Case(centre,new(length,2.34f,.08f),0x203949);
                Case(centre+normal*.052f+Vector3.up*1.16f,new(length,.09f,.29f),0x757974);
                Case(centre+normal*.069f-Vector3.up*1.15f,new(length,.11f,.16f),0x435861);
                for(int i=0;i<20-row*2;i++)
                {
                    float at=-22.77f+2.16f*(i+row);
                    float width=i%5==0 ? 1.13f : 1.61f;
                    Vector3 p=new(at,y,(z+.077f)*side);
                    bool lit=row==0 ? i%7!=0 : i%4==2;
                    int tint=lit ? (row==1 ? 0xc09161 : i%3==0 ? 0xf1b15c : 0xffdb95) : 0x355362;
                    Case(p,new(width,1.67f,.078f),tint,lit ? .5f : .72f);
                    Case(p+normal*.055f+Vector3.up*.47f,new(width,.071f,.076f),Ink);
                    if(i%5==0)
                        Case(p-Vector3.right*.94f,new(.31f,3.48f,.29f),0xd2c6ae);
                    if((i+row*3)%4==1)
                        Case(p+normal*.057f+Vector3.up*.63f,new(width,.42f,.04f),0x8d826f);
                }
            }
            for(int k=0;k<6;k++)
                Case(new(-5.58f+k*2.14f,15.48f,4.78f*side),new(1.55f,1.22f,.1f),
                    k==4 ? 0xb3865b : 0x3b5160,k==4 ? .5f : .67f);
            for(int k=0;k<4;k++)
            {
                Vector3 p=new(9.86f+k*2.04f,16.28f,6.18f*side);
                Case(p,new(1.78f,1.41f,.11f),k==2 ? 0xd7a15a : 0x326070,k==2 ? .5f : .61f);
                Case(p+Vector3.right*.985f,new(.13f,2.16f,.19f),PacketCream);
            }
            for(int i=0;i<3;i++)
            {
                Vector3 p=new(-19+i*11,6.77f,7.105f*side);
                LaunchRing(p,false);
                Case(p+Vector3.up*.3f-normal*.095f,new(.19f,.08f,.23f),Graphite);
                Shaft(p-Vector3.up*.29f-normal*.13f,p-Vector3.up*.29f+normal*.049f,.046f,Slate);
            }

            for(int i=0;i<2;i++)
            {
                float mid=-18.1f+i*8.23f;
                int start=positions.Count;
                Loft(0xc8532c,12,new(-3.45f,.23f,.21f,.24f),new(-2.8f,.05f,.49f,.72f),
                    new(-1,0,.54f,.91f),new(1.83f,.03f,.55f,.92f),
                    new(2.82f,.21f,.44f,.62f),new(3.52f,.51f,.22f,.054f));
                Loft(0xe1cfad,12,new(-2.91f,.46f,.15f,.45f),new(-1.95f,.6f,.33f,.72f),
                    new(1.54f,.61f,.34f,.74f),new(2.52f,.52f,.13f,.51f));
                Vector3 pivot=new(mid,12.78f,6.98f*side);
                for(int j=start;j<positions.Count;j++)
                {
                    Vector3 v=positions[j];
                    v.z*=.79f;
                    positions[j]=pivot+v;
                }
                for(int k=0;k<3;k++)
                    Case(pivot+normal*.555f+new Vector3(k*.89f-.99f,.61f,0),new(.61f,.21f,.093f),0x3c4b51);
                for(int s=-1;s<=1;s+=2)
                {
                    Vector3 foot=new(mid+s*2.31f,13.98f,5.53f*side);
                    Vector3 upright=foot+Vector3.up*1.31f;
                    Vector3 elbow=upright+normal*1.51f;
                    Vector3 hook=elbow-Vector3.up*1.36f;
                    Case(foot,new(.52f,.18f,.45f),Slate);
                    Shaft(foot,upright,.149f,Pearl,10,.111f);
                    Shaft(upright,elbow,.11f,Pearl,10,.09f);
                    Shaft(foot+Vector3.up*.46f,upright+normal*.53f,.07f,Slate,7);
                    Shaft(elbow,hook,.093f,Slate);
                    Shaft(elbow-Vector3.right*.131f,elbow+Vector3.right*.131f,.148f,Ink,10);
                    for(int j=-1;j<=1;j+=2)
                        Shaft(hook,pivot+new Vector3(2.31f*s,.32f,.445f*j),.037f,Ink,6);
                }
            }
        }
    }
}
