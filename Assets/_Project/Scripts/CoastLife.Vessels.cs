using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        Transform cargo, motorboat, packet, cargoBox;
        Material vesselPaint, launchPaint, cargoPaint;
        static readonly int RouteFade=Shader.PropertyToID("_RouteFade");
        public float FerryVisibility { get; private set; }
        internal float LaunchVisibility { get; private set; }
        float overtime;
        EveningFerry crossing;
        int lastDay;
        float previousClock=-1000;
        public bool MotorboatPassing { get; private set; }
        public Vector3 MotorboatPosition => motorboat.position;
        public bool FerryPassing { get; private set; }
        public bool FerryDocked { get; private set; }
        public Vector3 FerryPosition => packet ? packet.position : Vector3.zero;
        internal Vector3 FerryAxis => packet ? packet.right : Vector3.right;

        void BuildCraft()
        {
            // The launch is only 8.6 m at the waterline. Its bow and sides
            // flare with the sheer, leaving a flat work deck aft of the pilothouse.
            const int blue=0x215474;
            Loft(blue,13,new(-4.1f,.32f,.72f,1.07f),new(-3.86f,.32f,.82f,1.27f),
                new(-1,.36f,.87f,1.43f),new(1.42f,.4f,.91f,1.46f),
                new(3.48f,.56f,.95f,.83f),new(4.45f,.98f,.62f,.045f));
            Case(new(-.7f,1.02f,0),new(6.4f,.187f,2.14f),Slate);
            Case(new(.43f,1.56f,0),new(2.5f,1.02f,1.98f),Chalk);
            Case(new(.55f,2.42f,0),new(2.18f,.85f,1.91f),0x263d4a,.8f);
            Case(new(.48f,2.9f,0),new(2.63f,.14f,2.09f),Chalk);
            Case(new(-.74f,1.75f,0),new(.18f,1.31f,1.27f),Pearl);
            Shaft(new(-.16f,2.9f,0),new(-.32f,4.61f,0),.078f,Slate,8,.032f);
            Shaft(new(-.25f,3.9f,-.58f),new(-.25f,3.9f,.58f),.044f,Chalk);
            Case(new(-.26f,3.8f,0),new(.37f,.17f,.64f),Pearl);
            Oval(new(-.32f,4.65f,0),Vector3.one*.068f,Lamp,9,1);
            foreach(int s in new[]{-1,1})
            {
                Shaft(new(-4,.59f,s*1.14f),new(1.4f,.73f,s*1.34f),.12f,Ink);
                Shaft(new(1.4f,.73f,s*1.34f),new(3.38f,1,s*.86f),.11f,Ink);
                Shaft(new(3.38f,1,s*.86f),new(4.42f,1.51f,0),.096f,Ink);
                Shaft(new(-4,1.48f,s*.98f),new(-.93f,1.48f,s*.98f),.038f,Pearl);
                for(int j=0;j<4;j++)
                {
                    float x=-3.94f+j*.96f;
                    Shaft(new(x,1,s*.98f),new(x,1.5f,s*.98f),.037f,Pearl);
                }
                for(int i=0;i<3;i++)
                    Shaft(new(-.5f+i*.98f,1.93f,s*.95f),new(-.51f+i*1.05f,2.83f,s*.95f),
                        .064f,Chalk);
                RingBuoy(new(-.32f,1.76f,s*1.085f),.367f);
                for(int k=0;k<2;k++)
                {
                    Vector3 p=new(-2.65f+4.65f*k,.91f,1.32f*s);
                    Shaft(p,p-Vector3.up*.52f,.12f,Ink,10);
                }
            }
            motorboat=Finish(habitat,"Utility launch");
            Case(new(-2.36f,1.439f,0),new(1.46f,.725f,1.4f),0xb28456);
            for(int s=-1;s<=1;s+=2)
                Case(new(-2.36f+.53f*s,1.45f,0),new(.091f,.737f,1.43f),Ink);
            cargoBox=Finish(motorboat,"Parts crate");
            launchPaint=new Material(coating){name="Supply launch"};
            motorboat.GetComponent<MeshRenderer>().sharedMaterial=launchPaint;
            cargoBox.GetComponent<MeshRenderer>().sharedMaterial=launchPaint;

            BuildCoaster();
            LaunchWake();
        }

        void BuildCoaster()
        {
            // 88 m coastal freighter. The entire ship occupies roughly six
            // percent of the panorama. Keep the silhouette low and legible.
            int start=positions.Count;
            void Section(float x,float beam,float sheer,float rake)
            {
                int first=positions.Count;
                void Point(float dx,float y,float z,int paint)
                {
                    positions.Add(new(x+dx*rake,y,z*beam));
                    colours.Add(Tint(paint,.12f));
                }
                const int Oxide=0x7c4236;
                Point(1,sheer,.92f,Ink);
                Point(.92f,sheer-.58f,1,Graphite);
                Point(.78f,sheer-.86f,1,Oxide);
                Point(0,-.35f,.87f,Oxide);
                Point(0,-2.6f,.72f,Ink);
                Point(0,-2.6f,-.72f,Ink);
                Point(0,-.35f,-.87f,Oxide);
                Point(.78f,sheer-.86f,-1,Oxide);
                Point(.92f,sheer-.58f,-1,Graphite);
                Point(1,sheer,-.92f,Ink);
                if(first==start)return;
                for(int j=0;j<10;j++)
                {
                    int k=first+j,l=first+(j+1)%10;
                    Face(k-10,l-10,l);
                    Face(k-10,l,k);
                }
            }
            Section(-41,4.1f,4.62f,-2.2f);
            Section(-36,6.3f,4.26f,-.8f);
            Section(-26,7.14f,4,0);
            Section(19,7.14f,4,0);
            Section(28,6.36f,4.37f,.84f);
            Section(35,4.7f,5.62f,1.68f);
            Section(40,2.12f,6.23f,2.5f);
            Section(41.4f,.14f,6.4f,3.4f);
            Ends(start,10);
            // Cargo hatch, two low tiers, a break between the stacks.
            Case(new(3.2f,4.26f,0),new(50,.86f,10.7f),Slate);
            int[] containers={0x885243,0x496161,0x986544,0x5a616c};
            for(int i=0;i<8;i++)
            {
                float x=-18.6f+i*6.19f;
                Case(new(x,5.98f,0),new(6.05f,2.59f,9.7f),containers[i%4],.12f);
                if(i==1||i==2||i==4)
                    Case(new(x,8.56f,0),new(6.05f,2.59f,7.25f),containers[i-1],.12f);
            }
            // Bridge wings and window band, sloping stack and signal mast.
            Case(new(-31,7.22f,0),new(10.4f,6.4f,10.45f),Pearl);
            Case(new(-30,10.6f,0),new(10,.56f,13.3f),Slate);
            Case(new(-29,11.37f,0),new(7.7f,1.13f,9.62f),Chalk);
            Case(new(-29,12.63f,0),new(8.42f,1.43f,10.16f),Ink);
            Case(new(-29,13.58f,0),new(9.54f,.62f,10.89f),Pearl);
            Shaft(new(-37,4,0),new(-38.2f,11.67f,0),1.8f,Red,10,1.48f);
            Shaft(new(-38.2f,11.67f,0),new(-38.45f,13.23f,0),1.48f,Ink,10,1.36f);
            Shaft(new(-30,13.8f,0),new(-30,19.15f,0),.56f,Slate,7,.17f);
            Shaft(new(-31.96f,17.48f,0),new(-28.16f,17.48f,0),.24f,Pearl,6);
            Shaft(new(35,5.6f,0),new(35,10.4f,0),.33f,Slate,6,.14f);
            cargo=Finish(habitat,"Outer sound • freighter");
            cargoPaint=new Material(coating){name="Outer channel"};
            cargo.GetComponent<MeshRenderer>().sharedMaterial=cargoPaint;
        }

        void RingBuoy(Vector3 p,float radius)
        {
            Vector3 prev=p+radius*Vector3.right;
            for(int i=1;i<=20;i++)
            {
                float a=i*PI/10;
                Vector3 next=p+new Vector3(radius*Cos(a),radius*Sin(a),0);
                Shaft(prev,next,radius*.22f,i%5==0 ? Chalk : 0xee5a24,9);
                prev=next;
            }
        }

        void ScheduledFerry()
        {
            // Reuse the actual silhouette and horn heard on the first evening.
            var owner=Group(habitat,"Island line");
            crossing=owner.gameObject.AddComponent<EveningFerry>();
            vesselPaint=new Material(coating){name="Island line • enamel, bronze and glass"};
            vesselPaint.SetFloat("_Vessel",1);
            packet=crossing.OpenLine(owner,vesselPaint);
            // The first pass only shows the starboard windows. The turn to the
            // old stop exposes the other side and the stowed rescue boats.
            for(int row=0;row<2;row++)
            {
                float z=6.26f-row*.29f, y=7.86f+3.87f*row;
                float length=44-row*6;
                Case(new(-2.3f,y,z),new(length,2.34f,.08f),0x203949);
                Case(new(-2.3f,y+1.15f,z+.06f),new(length,.11f,.32f),0x757974);
                Case(new(-2.3f,y-1.16f,z+.08f),new(length,.12f,.18f),0x435861);
                for(int i=0;i<20-row*2;i++)
                {
                    float at=-22.77f+2.16f*(i+row);
                    float width=i%5==0 ? 1.13f : 1.61f;
                    bool dark=(i+row)%7==0;
                    Case(new(at,y,z+.067f),new(width,1.67f,.078f),
                        dark ? 0x3c5c6d : (i+row)%3==0 ? 0xc98e47 : 0xf7d692,dark ? .72f : .5f);
                    Case(new(at,y+.47f,z+.13f),new(width,.071f,.08f),Ink);
                    if(i%5==0)
                        Case(new(at-.94f,y+.01f,z+.13f),new(.34f,3.47f,.29f),0xcfc4b0);
                    if((i+row*3)%4==1)
                        Case(new(at,y+.31f,z+.16f),new(width,1.04f,.05f),0x867867);
                }
            }
            for(int k=0;k<6;k++)
                Case(new(-5.58f+k*2.14f,15.48f,4.82f),new(1.55f,1.22f,.10f),0xefc477,.5f);
            for(int k=0;k<4;k++)
                Case(new(9.86f+k*2.14f,16.28f,6.23f),new(1.78f,1.41f,.11f),k==2 ? Lamp : 0x326070,k==2 ? .5f : .61f);
            for(int s=-1;s<=1;s+=2)
            {
                for(int i=0;i<21;i++)
                {
                    float x=-25+i*2.16f;
                    Shaft(new(x,6,6.75f*s),new(x,7.16f,6.75f*s),.051f,Slate);
                }
                Shaft(new(-25,7.16f,6.75f*s),new(18.2f,7.16f,6.75f*s),.062f,Pearl);
                Shaft(new(-25,6.52f,6.75f*s),new(18.2f,6.52f,6.75f*s),.038f,Slate);
                for(int i=0;i<4;i++)
                    RingBuoy(new(-21+i*11,6.83f,6.84f*s),.43f);
            }
            for(int i=0;i<2;i++)
            {
                float x=-18.1f+i*8.23f;
                Oval(new(x,12.77f,6.69f),new(3.58f,.74f,.91f),Red);
                Case(new(x,13.43f,6.69f),new(5.95f,.46f,1.24f),Pearl);
                for(int s=-1;s<=1;s+=2)
                    Case(new(x+s*2,13.23f,7.52f),new(.18f,2.11f,.18f),Ink);
            }
            FerryBridge();
            Finish(packet,"Port saloons and davits").GetComponent<Renderer>().sharedMaterial=vesselPaint;
            FerryHull();
            Finish(packet,"Mooring gear and hull fittings").GetComponent<Renderer>().sharedMaterial=vesselPaint;
            FerryWake();
        }

        void FerryBridge()
        {
            // Windows in deeply rebated frames. Lower levels face the foredeck,
            // the wheelhouse above carries a broad visor and individual wipers.
            for(int j=0;j<3;j++)
            {
                bool pilot=j==2;
                float x=pilot ? 17 : 20-2*j;
                float y=pilot ? 16.25f : 7.86f+j*3.87f;
                float step=pilot ? 1.65f : 1.81f;
                Case(new(x+.056f,y,0),new(.18f,pilot ? 2.12f : 2.27f,6.71f*step),0x1a2b33);
                Case(new(x+.16f,y-.99f,0),new(.37f,.14f,step*6.85f),0x617276);
                Case(new(x+.25f,y+.97f,0),new(.65f,.19f,step*6.95f),0x62645f);
                for(int i=-3;i<=3;i++)
                {
                    float z=i*step;
                    bool warm=pilot ? i==-2 : (i+3*j)%3==0;
                    Case(new(x+.15f,y,z),new(.08f,1.66f,step-.21f),
                        warm ? (pilot ? 0x92663b : 0xf5c486) : (i%2==0 ? 0x344d59 : 0x456575),
                        warm ? .5f : .8f);
                    if(i<3) Case(new(x+.18f,y,z+step*.5f),new(.21f,1.98f,.102f),0x899393);
                    if(pilot)
                    {
                        Shaft(new(x+.22f,y-.91f,z+.15f),new(x+.23f,y+.07f,z-.37f),.044f,Ink,6);
                        Shaft(new(x+.23f,y-.55f,z-.37f),new(x+.23f,y+.63f,z-.37f),.042f,Seal,6);
                    }
                    else Case(new(x+.207f,y+.42f,z),new(.068f,.086f,step-.21f),Graphite);
                }
            }
            // Handrails, trim, solid knees underneath the bridge wings.
            for(int s=-1;s<=1;s+=2)
            {
                for(int i=0;i<3;i++)
                {
                    float z=s*(i==0 ? 6.85f : i==1 ? 6.45f : 6.56f);
                    float y=i==0 ? 9.68f : i==1 ? 13.52f : 17.39f;
                    float a=i==0 ? -26 : i==1 ? -23 : 7.5f;
                    float b=i==0 ? 21 : i==1 ? 18.8f : 18.12f;
                    Shaft(new(a,y,z),new(b,y,z),.092f,Graphite,7);
                    Shaft(new(b,y,z),new(b,y,0),.092f,Graphite,7);
                    Shaft(new(a,y+.37f,z),new(b,y+.37f,z),.061f,0xd7d0b9,7);
                    if(i==0) continue;
                    float begin=i==1 ? -22.7f : 7.75f, end=i==1 ? 6.8f : 17.95f;
                    z-=s*.19f;
                    int count=i==1 ? 17 : 7;
                    for(int k=0;k<=count;k++)
                    {
                        float x=Lerp(begin,end,(float)k/count);
                        Shaft(new(x,y+.44f,z),new(x,y+1.53f,z),.044f,0x42515a,6);
                    }
                    for(int k=0;k<2;k++)
                        Shaft(new(begin,y+1.03f+.5f*k,z),new(end,y+1.03f+.5f*k,z),.048f,0x475864,7);
                }
                for(int i=0;i<4;i++)
                {
                    float x=8+i*2.74f;
                    Shaft(new(x,13.93f,s*6.29f),new(x,15.09f,s*6.85f),.085f,0x766f65);
                }
                Case(new(12.18f,15.14f,s*6.54f),new(10.48f,.18f,.72f),0x737978);
                Case(new(16.99f,15.41f,s*6.65f),new(.93f,.51f,.71f),Ink);
                Oval(new(17.34f,15.51f,s*6.89f),new(.19f,.17f,.21f),
                    s>0 ? 0xff4d21 : 0x4cff93,10,.5f);
                Shaft(new(17.8f,17.93f,s*6.36f),new(17.8f,18.87f,s*6.36f),.05f,Graphite,7);
                for(int j=0;j<2;j++) Shaft(new(17.8f,18.42f+j*.45f,s*6.36f),
                    new(17.8f,18.42f+j*.45f,0),.046f,Graphite,6);
                Shaft(new(14.07f,17.92f,s*4.1f),new(14.07f,18.5f,s*4.1f),.23f,Ink,12);
                Oval(new(14.07f,18.77f,s*4.1f),new(.72f,.58f,.72f),0xd5d1bf,14);
                Shaft(new(11,17.9f,s*5.2f),new(10.2f,21.84f,s*5.2f),.066f,Ink,7,.028f);
                Shaft(new(16,17.9f,s*3.51f),new(15.74f,19.51f,s*3.51f),.117f,Slate,8);
                Shaft(new(15.74f,19.51f,s*3.51f),new(16.54f,19.51f,s*3.51f),.11f,Graphite,10,.31f);
                Shaft(new(16.54f,19.51f,s*3.51f),new(16.58f,19.51f,s*3.51f),.265f,Seal,10);
                for(int k=0;k<2;k++)
                {
                    float at=-18.1f+8.23f*k+2*s;
                    Shaft(new(at,14,5.25f),new(at,15.12f,7.28f),.132f,Pearl);
                    Shaft(new(at,15.12f,7.28f),new(at,14.05f,7.52f),.095f,Slate);
                    for(int j=-1;j<=1;j+=2)
                        Shaft(new(at,15.02f,7.31f),new(at+j*.74f,13.45f,7.2f),.038f,Ink,6);
                    Case(new(at,13.44f,7.32f),new(1.22f,.26f,.087f),0x2d4551);
                }
            }
            for(int i=-2;i<=2;i++)
                Shaft(new(17.8f,17.93f,i*2.12f),new(17.8f,18.86f,i*2.12f),.042f,Graphite,6);
        }

        void FerryHull()
        {
            // Same stations as the distant first-shift hull. Follow the flare of
            // each steel strake rather than putting the fittings on a flat wall.
            float[] x={-31,-29,-22,-15,6,14,19,24,28,32};
            float[] width={5,6.5f,7,7,7,7,6.6f,5.1f,3,.07f};
            float[] sheer={0,0,0,0,0,.3f,.74f,1.44f,2.2f,3};
            Vector3 At(int i,float h)
            {
                float u=h/6, d=sheer[i];
                return new(x[i]-(1-u)*(1.36f*d-(i==0?1:0)),h+u*u*d,width[i]*(1-(1-u)*(.11f+.1f*d)));
            }
            Vector3 Skin(float station,float height)
            {
                int i=0;
                while(i<8 && station>x[i+1]) i++;
                float t=InverseLerp(x[i],x[i+1],station);
                float low=height<4.95f ? 1.05f : height<5.43f ? 4.95f : 5.43f;
                float high=height<4.95f ? 4.95f : height<5.43f ? 5.43f : 6;
                float u=InverseLerp(low,high,height);
                Vector3 a=At(i+1,low), b=At(i,high);
                return t+u<1 ? a*t+b*u+At(i,low)*(1-t-u)
                    : a*(1-u)+b*(1-t)+At(i+1,high)*(t+u-1);
            }
            Vector3 up=Vector3.up, outboard=Vector3.forward;
            for(int i=0;i<9;i++)
            {
                Vector3 a=At(i,6), b=At(i+1,6);
                Shaft(a,b,.15f,0x142939,10);
                Shaft(a+up*.087f,b+up*.087f,.097f,0xa0a19b,9);
                Shaft(At(i,1.05f),At(i+1,1.05f),.085f,0x451f19);
                Shaft(At(i,4.95f),At(i+1,4.95f),.079f,0x885025);
                if(i<6)
                {
                    Shaft(At(i,2.15f),At(i+1,2.15f),.18f,0x121921);
                    Shaft(At(i,2.15f)+outboard*.113f,At(i+1,2.15f)+outboard*.113f,.083f,0x48595d);
                }
                if(i>=2 && i<6) continue;
                for(int side=1;side>=-1;side-=2)
                {
                    var p=a; p.z*=side;
                    var q=b; q.z*=side;
                    int count=CeilToInt((p-q).magnitude/1.7f);
                    for(int k=0;k<count;k++)
                    {
                        Vector3 v=Vector3.Lerp(p,q,(float)k/count);
                        Shaft(v,v+up*1.07f,.05f,0x34434c,7);
                        Shaft(v,v+up*.22f,.11f,Graphite,8,.073f);
                    }
                    Shaft(p+up*1.07f,q+up*1.07f,.057f,0x364850);
                    Shaft(p+up*.58f,q+up*.58f,.039f,0x576168,7);
                }
            }
            // Heavy stem bar and the tapered jackstaff in front of the bridge.
            Vector3 tip=At(9,6);
            Shaft(At(9,0),tip,.125f,0x162230,10,.154f);
            Shaft(tip,tip+up*1.08f,.071f,Graphite);
            Vector3 foot=tip-new Vector3(.88f,.18f,.07f);
            Shaft(foot,foot+up*2.97f,.104f,Graphite,8,.048f);
            Shaft(foot,foot+up*.53f,.169f,Slate);
            Oval(foot+up*3,new(.085f,.105f,.085f),Lamp,9,.5f);
            for(int s=-1;s<=1;s+=2)
                Shaft(foot+up*2.24f,new(28,8.15f,s*2.93f),.022f,Ink,6);

            // Porthole coamings, stepped glass and brow plates.
            for(int i=0;i<18;i++)
            {
                float u=-21.2f+2.45f*i;
                Vector3 p=Skin(u,3.55f);
                Vector3 n=Vector3.Cross(Skin(u+.1f,3.55f)-p,Skin(u,3.65f)-p).normalized;
                Shaft(p-n*.06f,p+n*.084f,.405f,0x0c1924,18,.378f);
                Shaft(p+n*.083f,p+n*.135f,.34f,0x8a8677,18);
                Shaft(p+n*.134f,p+n*.145f,.275f,Seal,18);
                bool lit=i%5==0 || i%7==1;
                Shaft(p+n*.145f,p+n*.15f,.224f,lit ? 0xd9a05b : 0x304752,18,-1,lit ? .5f : .78f);
                Vector3 brow=p+n*.15f+up*.388f;
                Shaft(brow-Vector3.right*.39f,brow+Vector3.right*.39f,.052f,0x4b5d63,7);
            }

            for(int i=0;i<6;i++)
            {
                float u=-22+7.3f*i;
                Vector3 top=Skin(u,6), hook=Skin(u,5.65f)+outboard*.17f;
                Case(hook,new(.93f,.41f,.26f),0x354750);
                Case(hook+outboard*.13f,new(.69f,.211f,.06f),Seal);
                Vector3 f=Skin(u,3.06f)+outboard*.367f;
                Shaft(top-up*.035f,hook+outboard*.18f,.053f,0x8f7b5e,8);
                Shaft(hook+outboard*.18f,f+up*.92f,.05f,0xb39b74,8);
                Shaft(f-up*.79f,f+up*.79f,.363f,0x182028,14);
                for(int s=1;s>=-1;s-=2)
                {
                    Shaft(f+up*(s*.78f),f+up*(s*.99f),.356f,Ink,14,.13f);
                    Shaft(f+up*(s*.62f),f+up*(s*.72f),.385f,0x364449,14);
                    Shaft(f+up*(s*.48f),f+up*(s*.53f),.374f,0x536267,14);
                }
            }
            // Recessed hawse with stowed anchor. Basis follows the steep bow.
            Vector3 p0=Skin(25.77f,4.14f);
            Vector3 along=(Skin(26,4.14f)-p0).normalized;
            Vector3 normal=Vector3.Cross(along,Skin(25.77f,4.6f)-p0).normalized;
            Vector3 rise=Vector3.Cross(normal,along);
            Shaft(p0-normal*.12f,p0+normal*.125f,.93f,0x17242a,20,.82f);
            Shaft(p0+normal*.12f,p0+normal*.23f,.77f,0x4b575a,20,.714f);
            Shaft(p0+normal*.23f,p0+normal*.25f,.593f,0x10181d,20);
            Vector3 toe=p0+normal*.34f-rise*1.76f-along*.23f;
            Shaft(toe,p0+normal*.31f,.233f,0x30343a,10,.155f);
            Shaft(toe-along*.61f,toe+along*.61f,.245f,0x1d2329,10);
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 q=toe+along*(s*.38f);
                Shaft(q,q+rise*.46f+along*(s*.34f),.22f,0x383c40,8);
                Shaft(q+rise*.46f+along*(s*.34f),q+rise*1.03f+along*(s*.31f),.32f,Ink,7,.05f);
            }
            for(int i=0;i<12;i++)
            {
                float y=1.18f+i*.173f;
                Vector3 p=Skin(28.81f,y)+normal*.08f;
                Shaft(p,p+along*(i%4==0 ? .46f : .22f),.034f,0xd7c8ad,6);
            }
        }

        // Hull, wake and contact in the swell share one smooth envelope.
        // A seek or restored save samples the same visibility as continuous play.
        static float Visibility(float age,float duration,float ramp)
            => SmoothStep(0,1,Min(age,duration-age)/ramp);

        void Ships(float clock,float local,bool newShift)
        {
            float level=tide.SeaLevel;
            float dt=clock-previousClock;
            bool continuous=!newShift && dt>0 && dt<1;
            // The displayed clock stops just before midnight. Allow ordinary
            // traffic to keep moving until the next shift, without a new ferry.
            overtime=weather.Hour>=23.98f && !newShift ? overtime+Time.deltaTime : 0;
            // Keep the crossing time and speed. At the new distance the
            // field of view spans more water, so the approaches start earlier.
            const float lead=60;
            float c=Repeat(clock+overtime+session.Day*29+lead,593)-lead;
            float far=Visibility(c+lead,203+2*lead,22);
            Show(cargo,far>0);
            if(far>0) cargoPaint.SetFloat(RouteFade,far);
            cargo.SetPositionAndRotation(new(-567+5.43f*c,level,740-.26f*c),Quaternion.Euler(0,2.74f,0));

            float run=Repeat(clock+overtime-13*115+17,485);
            bool reverse=run>=242.5f;
            float along=reverse ? run-242.5f : run;
            // Decide at departure or when restoring a different instant. A
            // front crossing mid-passage must not erase an underway launch.
            if(newShift || dt<0 || dt>=1 || along<=0 || along>=52 || along<=dt)
                moored=weather.Storm>.67f;
            LaunchVisibility=moored ? 0 : Visibility(along,52,5);
            MotorboatPassing=LaunchVisibility>0;
            if(MotorboatPassing)
            {
                launchPaint.SetFloat(RouteFade,LaunchVisibility);
                launchSpray.SetFloat(RouteFade,LaunchVisibility);
            }
            Show(motorboat,MotorboatPassing);
            Show(cargoBox,!reverse);
            Vector3 launch=new((reverse?-1:1)*(along-26)*7.9f,level,41+1.5f*Sin(.29f*along));
            var attitude=Quaternion.identity;
            if(MotorboatPassing) attitude=LaunchSwell(ref launch,weather.Storm,Time.time);
            motorboat.SetPositionAndRotation(launch,attitude*Quaternion.Euler(0,reverse ? 180 : 0,0));
            if(continuous && MotorboatPassing && along>=26 && along-dt<26) tide.Passage(8);
            DrawWake(launchFoam,launch,reverse ? 180 : 0,MotorboatPassing ? 1 : 0);

            // First shift owns its own ferry, right up to the end credits.
            bool morning=weather.Hour<14;
            float passage=clock-(morning ? 8+5/60f : 19)*115;
            bool call=weather.Progress.CanDock(session.Day) && !morning;
            // Continue beyond the old endpoints, keeping the original centre
            // crossing (+20 s), horn (0 s) and tie-up (+85 s) exactly in place.
            FerryVisibility=session.Day>1 ? Visibility(passage+7,call ? 172 : 54,12) : 0;
            FerryPassing=FerryVisibility>0;
            FerryDocked=FerryPassing && call && passage>=85 && passage<108;
            if(FerryPassing && !packet) ScheduledFerry();
            if(packet)
            {
                Show(packet,FerryPassing);
                Show(ferryFoam,FerryPassing);
                if(FerryPassing)
                {
                    vesselPaint.SetFloat(RouteFade,FerryVisibility);
                    ferrySpray.SetFloat(RouteFade,FerryVisibility);
                    crossing.MixHorn(continuous && passage>=0 && passage<dt);
                    if(continuous && passage>=20 && passage-dt<20) tide.Passage(41);
                    Path(passage,morning,call,out Vector3 centre,out float heading,out float speed);
                    centre.y=level;
                    packet.SetPositionAndRotation(centre+Vector3.up*(.058f*Sin(local*.82f)),
                        Quaternion.Euler(.49f*Sin(local*.81f),heading,.15f*Sin(local*1.18f)));
                    DrawWake(ferryFoam,centre,passage>108 ? heading+180 : heading,speed);
                }
            }
            previousClock=clock;
        }

        bool moored;

        // A rigid 8.6 m hull spans the chop. Only the four longest modes in
        // SeaWaves.hlsl lift the whole boat. Damp heel and trim for inertia.
        static Quaternion LaunchSwell(ref Vector3 launch,float storm,float t)
        {
            float wind=storm*(.68f+.32f*storm);
            float gale=SmoothStep(0,1,InverseLerp(.32f,1,storm));
            float radius=Max(.97f*Abs(launch.x-1.1f),launch.z-3.1f);
            float band=(1-.28f*gale)*(1-SmoothStep(0,1,InverseLerp(76,169,radius)));
            float x=launch.x,z=launch.z,h=0,sx=0,sz=0;
            void Mode(float kx,float kz,float speed,float phase,float amplitude)
            {
                float a=kx*x+kz*z+speed*t+phase;
                float rise=amplitude*Cos(a);
                h+=amplitude*Sin(a);
                sx+=kx*rise;
                sz+=kz*rise;
            }
            Mode(-.045f,.191f,1.3874f,.74f,.174f+.164f*wind+.588f*gale);
            Mode(.081f,.224f,1.5287f,4.68f,.107f+.128f*wind+.272f*gale);
            Mode(-.147f,.256f,1.7017f,1.94f,.073f+.104f*wind+.167f*gale);
            Mode(.063f,.384f,1.9538f,5.54f,.048f+.063f*wind+.139f*gale);
            h*=band;
            // Compose the long-swell and 0.64 m bay limits in SeaWaves.hlsl.
            const float offshore=.64f;
            float limit=1/Sqrt(1+(1/(offshore*offshore)+1.65f*gale)*h*h);
            float response=band*limit*limit*limit;
            launch.y+=h*limit;
            return Quaternion.Euler(-Atan(sz*response*.48f)*Rad2Deg,0,Atan(sx*response*.66f)*Rad2Deg);
        }
        // The detour clears the lighthouse islet on its east side.
        // Stop with 0.75 m between the surviving piles and the 14 m beam.
        internal static void Path(float seconds,bool reverse,bool dock,out Vector3 position,
            out float heading,out float speed)
        {
            const float yaw=5.99f;
            if(!dock || seconds<27)
            {
                float along=reverse ? 40-seconds : seconds;
                position=new(-267+13.35f*along,0,318-1.4f*along);
                heading=reverse ? yaw+180 : yaw;
                speed=1;
                return;
            }
            var stop=new Vector3(47,0,34.75f);
            if(seconds<61)
            {
                // Complete the turn to port outside the head of the pier.
                float u=Clamp01((seconds-27)/34), v=1-u;
                var a=new Vector3(93.45f,0,280.2f);
                var b=new Vector3(244.75f,0,264.33f);
                var c=new Vector3(163.67f,0,34.75f);
                var d=new Vector3(107,0,34.75f);
                position=a*(v*v*v)+b*(3*v*v*u)+c*(3*v*u*u)+d*(u*u*u);
                Vector3 tangent=(b-a)*(v*v)+2*(c-b)*(u*v)+(d-c)*(u*u);
                heading=Atan2(-tangent.z,tangent.x)*Rad2Deg;
                speed=Clamp01(tangent.magnitude/151.3f);
                return;
            }
            if(seconds<85)
            {
                // Final 60 m parallel to the piles, from 5 m/s to a dead stop.
                float remain=85-seconds;
                position=stop+Vector3.right*(remain*remain/9.6f);
                heading=180;
                speed=remain/(4.8f*13.35f);
                return;
            }
            // The double-ended shuttle reverses away from the pier.
            float exit=Max(0,seconds-108);
            float dist=exit*exit*.133f;
            // Move away from the piles before swinging the bow around.
            position=stop+new Vector3(dist,0,dist*.35f+SmoothStep(0,11,exit/12));
            heading=180-19.29f*SmoothStep(0,1,(exit-5)/8);
            speed=Clamp01(exit/42);
        }
    }

    // Bridge to the existing first-shift model without touching the epilogue's
    // time, scene ownership or player-gated pass.
    internal sealed partial class EveningFerry
    {
        AudioSource lineHorn;
        WorkshopAmbience room;
        AudioLowPassFilter hornFilter;
        internal Transform OpenLine(Transform root,Material finish)
        {
            Build(root);
            water.enabled=false;
            boat.sharedMaterial=finish;
            lineHorn=Voice(boat.transform);
            lineHorn.spatialBlend=.58f;
            lineHorn.minDistance=210;
            lineHorn.dopplerLevel=0;
            lineHorn.clip=horn=Whistle();
            hornFilter=boat.gameObject.AddComponent<AudioLowPassFilter>();
            room=FindAnyObjectByType<WorkshopAmbience>();
            return boat.transform;
        }
        internal void MixHorn(bool start)
        {
            if(!start && !lineHorn.isPlaying) return;
            // An opening door reveals the rest of the same blast without retriggering.
            float gain=room ? room.CoastalGain : .112f;
            float clarity=room ? room.Clarity : .04f;
            WorkshopMix.Set(lineHorn,.21f*gain,WorkshopMix.Channel.Ambience);
            hornFilter.cutoffFrequency=Mathf.Lerp(540,12500,clarity*clarity);
            if(start) lineHorn.Play();
        }
    }
}
