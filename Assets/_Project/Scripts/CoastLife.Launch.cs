using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        void BuildLaunch()
        {
            LaunchPlating();
            LaunchWheelhouse();
            for(int side=-1;side<=1;side+=2)
            {
                // Two old tyres slung over the rubbing strake on each side.
                LaunchFender(-1.31f,.466f,.914f,1.38f,side);
                LaunchFender(1.36f,.566f,1.052f,1.34f,side);
            }
            motorboat=Finish(habitat,"Utility launch");
            LaunchCrate();
            cargoBox=Finish(motorboat,"Parts crate");
        }

        void LaunchPlating()
        {
            // Station X, sheer, half-beam, inset of the stem at the boot stripe.
            // Vertical transom, full stern sections and a raked, flared forefoot.
            Vector4[] stations={
                new(-4.10f,.87f,1.08f,-.074f),new(-4.01f,.87f,1.18f,-.066f),
                new(-3.69f,.872f,1.262f,-.048f),new(-2.65f,.885f,1.34f,-.023f),
                new(-1.31f,.914f,1.38f,0),new(.31f,.974f,1.384f,0),
                new(1.36f,1.052f,1.34f,.017f),new(2.28f,1.139f,1.21f,.059f),
                new(3.12f,1.238f,.938f,.158f),new(3.74f,1.334f,.589f,.296f),
                new(4.15f,1.406f,.292f,.46f),new(4.45f,1.47f,.037f,.586f)
            };
            const int blue=0x205473;
            int[] bands={0x485351,0x183745,Slate,Graphite,Seal,0x193f52,blue,0x17405a,0x844738,0x342f30};
            Vector3 Seam(Vector4 s,int k,int side)
            {
                float x=s.x, y=s.y, z=s.z*side;
                float deck=.82f+Max(0,x-2.28f)*.262f;
                // Set the inboard seams back to leave a real capping rail across both ends.
                if(k<=2) x=Clamp(x,-4.04f,4.38f);
                return k switch {
                    0=>new(x,deck,0),
                    1=>new(x,deck,z*.91f),
                    2=>new(x,y,z*.94f),
                    3=>new(x,y,z*1.013f),
                    4=>new(x,y-.029f,z*1.041f),
                    5=>new(x,y-.115f,z*1.041f),
                    6=>new(x,y-.145f,z),
                    7=>new(x-.86f*s.w,.152f,z*.97f),
                    8=>new(x-s.w,.042f,z*.954f),
                    9=>new(x-1.12f*s.w,-.267f,z*.822f),
                    _=>new(x-1.5f*s.w,-.545f,0)
                };
            }
            // Separate vertices across hard chines. Normals are shared along
            // the run so a grazing reflection follows the curve of the hull.
            void Strip(Vector3 a,Vector3 b,Color colour,bool first,bool flip)
            {
                int n=positions.Count;
                positions.Add(a);positions.Add(b);
                colours.Add(colour);colours.Add(colour);
                if(first)return;
                if(flip) { Face(n-2,n+1,n-1);Face(n-2,n,n+1); }
                else     { Face(n-2,n-1,n+1);Face(n-2,n+1,n); }
            }
            foreach(int side in new[]{-1,1})
            {
                for(int course=0;course<bands.Length;course++)
                {
                    Color paint=Tint(bands[course],course==4 ? .12f : .35f);
                    for(int i=0;i<stations.Length;i++)
                        Strip(Seam(stations[i],course,side),Seam(stations[i],course+1,side),paint,i==0,side<0);
                }
                // Close each end across the beam, continuing the boot stripe.
                Vector4 section=stations[side<0 ? 0 : stations.Length-1];
                for(int k=1;k<bands.Length;k++)
                {
                    Color paint=Tint(bands[k],.3f);
                    Vector3 a=Seam(section,k,1), b=Seam(section,k+1,1);
                    Vector3 c=Seam(section,k,-1),d=Seam(section,k+1,-1);
                    int n=positions.Count;
                    positions.Add(a); positions.Add(b); positions.Add(c);
                    colours.Add(paint);colours.Add(paint);colours.Add(paint);
                    if(side<0) Face(n,n+2,n+1); else Face(n,n+1,n+2);
                    if(k==bands.Length-1) continue;
                    positions.Add(d); colours.Add(paint);
                    if(side<0) Face(n+1,n+2,n+3); else Face(n+1,n+3,n+2);
                }
            }

            // Twin mooring bitts aft and a foredeck fairlead just inboard of the sheer.
            foreach(int side in new[]{-1,1})
            {
                Case(new(-3.794f,.848f,.831f*side),new(.366f,.059f,.182f),Graphite);
                foreach(int j in new[]{-1,1})
                {
                    Vector3 foot=new(-3.794f+j*.094f,.87f,.831f*side);
                    Shaft(foot,foot+Vector3.up*.139f,.051f,Slate);
                    Shaft(foot+Vector3.up*.135f,foot+Vector3.up*.164f,.068f,Ink);
                }
                Shaft(new(3.56f,1.13f,side*.345f),new(3.56f,1.336f,side*.345f),.055f,Slate);
                Shaft(new(3.397f,1.285f,side*.345f),new(3.713f,1.357f,side*.345f),.036f,Pearl);
            }
        }

        // In the plane of the topsides. The tyre and cork ring have different
        // cross-sections and continuous normals around their inner apertures.
        void LaunchRing(Vector3 centre,bool tyre)
        {
            const int around=32, tube=10;
            int first=positions.Count;
            for(int i=0;i<around;i++)
            {
                float a=2*PI*i/around;
                Vector3 radial=new(Cos(a),Sin(a),0);
                bool tape=!tyre && i%8<2;
                for(int j=0;j<tube;j++)
                {
                    float b=2*PI*j/tube;
                    float r=tyre ? .277f+.098f*Cos(b) : .301f+.072f*Cos(b);
                    float z=(tyre ? .115f : .072f)*Sin(b);
                    int rubber=j==1 || j==tube-1 ? 0x3a3a3a : 0x242629;
                    colours.Add(Tint(tyre ? rubber : tape ? Chalk : 0xff6020,tyre ? .16f : .36f));
                    positions.Add(centre+radial*r+Vector3.forward*z);

                    int next=first+(i+1)%around*tube;
                    int row=first+i*tube, k=(j+1)%tube;
                    Face(row+j,next+j,next+k);
                    Face(row+j,next+k,row+k);
                }
            }
        }

        void LaunchFender(float x,float y,float gunwale,float beam,int side)
        {
            float z=(beam*1.041f+.099f)*side;
            LaunchRing(new(x,y,z),true);
            Vector3 eye=new(x,gunwale+.062f,side*beam);
            Shaft(eye-Vector3.up*.111f,eye,.054f,Slate);
            Shaft(eye,eye+Vector3.up*.027f,.066f,Ink);
            for(int i=-1;i<=1;i+=2)
            {
                Vector3 sling=new(x+i*.031f,gunwale+.029f,z+.121f*side);
                Shaft(eye+Vector3.right*(.03f*i),sling,.024f,0x997c56,6);
                Shaft(sling,new(x+i*.031f,y+.28f,z+.103f*side),.025f,0xa48b68,6);
            }
        }

        void LaunchWheelhouse()
        {
            const int cream=0xe7d6b2, ivory=0xf5e6cd;
            // The two side lights look out over a short working deck. Dark
            // gaskets under the frames also separate them at the balcony LOD.
            Case(new(.978f,.924f,0),new(2.302f,.219f,1.79f),Graphite);
            Case(new(.978f,1.812f,0),new(2.21f,1.692f,1.694f),cream);
            Case(new(.998f,2.633f,0),new(2.464f,.085f,1.915f),Slate);
            Case(new(.998f,2.697f,0),new(2.50f,.085f,1.967f),ivory);
            Case(new(.998f,2.755f,0),new(2.35f,.059f,1.842f),Pearl);
            foreach(int side in new[]{-1,1})
            {
                float z=.847f*side;
                // Quarter light and watertight side door.
                Case(new(1.438f,1.773f,z),new(.989f,1.57f,.052f),0x817967);
                Case(new(1.438f,1.779f,side*.877f),new(.923f,1.516f,.033f),cream);
                for(int k=0;k<2;k++)
                {
                    float x=.406f+k*1.032f;
                    float face=.859f+k*.044f;
                    Case(new(x,2.209f,side*face),new(.727f,.678f,.047f),Ink);
                    Case(new(x,2.209f,side*(face+.026f)),new(.627f,.574f,.017f),
                        k==0 ? 0x3f5863 : 0x674d35,.5f);
                    Case(new(x,1.867f,side*(face+.021f)),new(.804f,.035f,.061f),Slate);
                    Case(new(1.885f,1.218f+k*.51f,side*.901f),new(.135f,.068f,.038f),Slate);
                }
                Case(new(1.095f,1.719f,side*.906f),new(.116f,.147f,.035f),Graphite);
                Shaft(new(1.09f,1.714f,side*.917f),new(1.09f,1.714f,side*.975f),.031f,Slate);
                Shaft(new(1.083f,1.714f,side*.974f),new(1.246f,1.714f,side*.974f),.026f,Pearl);

                // Life ring seats in two cradles against the fixed panel.
                foreach(int j in new[]{-1,1})
                    Case(new(.328f+j*.175f,1.146f,side*.909f),new(.057f,.166f,.138f),Graphite);
                Case(new(.328f,1.732f,side*.898f),new(.114f,.167f,.105f),Slate);
                LaunchRing(new(.328f,1.407f,side*.958f),false);

                // Windshield corners carry the roof load. Navigation lights
                // face outboard, with green to starboard (local -Z).
                Case(new(2.094f,2.211f,side*.373f),new(.052f,.688f,.691f),Ink);
                Case(new(2.124f,2.211f,side*.373f),new(.019f,.58f,.608f),0x344c55,.5f);
                Shaft(new(2.081f,1.895f,side*.296f),new(2.154f,1.895f,side*.296f),.034f,Slate,8);
                Shaft(new(2.145f,1.895f,side*.296f),new(2.145f,2.365f,side*.41f),.016f,Graphite,6);
                Case(new(.382f,2.838f,side*.825f),new(.319f,.132f,.138f),Graphite);
                Case(new(.417f,2.843f,side*.902f),new(.146f,.073f,.028f),
                    side<0 ? 0x59be92 : 0xe63d26,1);
            }

            // Aft observation window, ventilated engine coaming and grab rail.
            Case(new(-.143f,2.185f,0),new(.052f,.629f,1.296f),Ink);
            Case(new(-.178f,2.185f,0),new(.021f,.544f,1.188f),0x375164,.5f);
            Case(new(-.194f,2.185f,0),new(.026f,.594f,.063f),cream);
            Case(new(-.515f,1.007f,0),new(.645f,.381f,1.207f),0x3e6273);
            Case(new(-.515f,1.223f,0),new(.681f,.075f,1.25f),Slate);
            for(int i=0;i<4;i++)
                Case(new(-.842f,.907f+i*.07f,0),new(.031f,.043f,.808f),Ink);
            foreach(int s in new[]{-1,1})
                Shaft(new(-.608f,1.222f,.481f*s),new(-.608f,1.694f,.481f*s),.026f,Pearl);
            Shaft(new(-.608f,1.694f,-.481f),new(-.608f,1.694f,.481f),.029f,Pearl);

            // Raked mast with welded A-frame, radio whip and a short vent.
            Shaft(new(.864f,2.758f,0),new(.864f,2.911f,0),.148f,Slate);
            Shaft(new(.864f,2.9f,0),new(.711f,4.328f,0),.062f,Graphite,10,.031f);
            foreach(int s in new[]{-1,1})
            {
                Shaft(new(.586f,2.769f,.431f*s),new(.797f,3.496f,0),.021f,Slate,6);
                Shaft(new(.749f,3.955f,.431f*s),new(.745f,3.955f,0),.026f,Graphite,6);
            }
            Shaft(new(.708f,4.293f,0),new(.708f,4.336f,0),.111f,Slate);
            Shaft(new(.708f,4.336f,0),new(.708f,4.471f,0),.066f,Lamp,10,.059f,1);
            Shaft(new(.708f,4.471f,0),new(.708f,4.503f,0),.085f,Ink);
            Shaft(new(.708f,4.5f,0),new(.708f,4.65f,0),.019f,Graphite,6);
            Shaft(new(.139f,2.765f,-.392f),new(.139f,3.351f,-.392f),.039f,Slate,7,.023f);
            Shaft(new(.139f,3.346f,-.392f),new(.139f,3.837f,-.392f),.015f,Ink,6);
            Shaft(new(1.552f,2.759f,0),new(1.552f,2.943f,0),.133f,Graphite,12);
            Shaft(new(1.552f,2.943f,0),new(1.552f,3.02f,0),.197f,Pearl,12,.15f);

            // Short insulated riser at the aft bulkhead, clear of the vent.
            Vector3 collar=new(.06f,2.763f,LaunchOutlet.z);
            Vector3 bend=new(.06f,3.204f,LaunchOutlet.z);
            Vector3 tip=Vector3.Lerp(bend,LaunchOutlet,.78f);
            Shaft(collar,collar+.08f*Vector3.up,.15f,Slate,12);
            Shaft(collar,bend+.027f*Vector3.up,.087f,Graphite,12);
            Shaft(bend,LaunchOutlet,.079f,Graphite,12);
            Shaft(tip,LaunchOutlet,.09f,Ink,12);
            Shaft(tip,LaunchOutlet+.002f*(LaunchOutlet-bend).normalized,.064f,Seal,12);
        }

        static readonly Vector3 LaunchOutlet=new(-.089f,3.392f,.589f);

        void LaunchCrate()
        {
            // The straps, buckles and runners leave with the cargo. Both
            // runners sit directly on the flat stern deck at Y = .82.
            const float x=-2.415f;
            Case(new(x,1.259f,0),new(1.474f,.675f,1.134f),0x765031);
            for(int i=0;i<5;i++)
                Case(new(x, .987f+i*.138f,0),new(1.498f,.135f,1.147f),i%2==0 ? 0xaf7c4c : 0x9d6842);
            Case(new(x,1.644f,0),new(1.518f,.081f,1.192f),0xbc9463);
            foreach(int s in new[]{-1,1})
            {
                float strap=x+s*.511f;
                Case(new(strap,.869f,0),new(.167f,.102f,1.265f),0x624932);
                Case(new(strap,1.692f,0),new(.079f,.025f,1.269f),0x483f33);
                foreach(int j in new[]{-1,1})
                {
                    float side=j*.598f;
                    Case(new(x+.699f*s,1.261f,side),new(.097f,.708f,.069f),0xc39861);
                    Case(new(strap,1.271f,.636f*j),new(.079f,.86f,.029f),0x51493a);
                    Case(new(strap,1.124f,.659f*j),new(.116f,.103f,.027f),Slate);
                    // Cross-braces nailed flat against the planks.
                    int start=positions.Count;
                    Vector3 mid=new(x,1.264f,j*(.592f+s*.002f));
                    Case(mid,new(1.057f,.071f,.042f),0xc99a61);
                    Quaternion turn=Quaternion.AngleAxis(s*34,Vector3.forward);
                    for(int k=start;k<positions.Count;k++)
                        positions[k]=mid+turn*(positions[k]-mid);
                }
            }
        }
    }
}
