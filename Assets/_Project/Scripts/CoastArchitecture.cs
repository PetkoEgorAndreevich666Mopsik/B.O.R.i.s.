using UnityEngine;

namespace BORis
{
    internal sealed partial class CoastArchitecture : MonoBehaviour
    {
        Transform coast, bench, lamp, planter, wood, conveyor, arm, car;
        Material mist;
        Texture clouds;
        internal Texture CloudVolume => clouds;
        MeshRenderer outlet;
        Material wall, rib, deck, fresh, iron, steel, zinc, ochre, black, glow, ivory, pane, oak, moss, clay;
        const float JambAxis=5.88f, JambHalf=.878f, JambDepth=1.32f;
        const float RibPitch=36f, RibHalf=1.4f, RibDepth=1.84f;
        const float LowerLanding=24.85f, UpperLanding=51.4f;
        const float HatchX=15.32f, HatchY=1.42f, HatchHalf=1.36f, HatchRise=1.242f;
        const float Front=3.4f, ServiceOffset=8.44f, InspectionX=1.1f-ServiceOffset-1.53f;
        const float WestWidth=4.24f, EastWidth=3.90f, DoorMargin=.81f, WalkDepth=1.15f;
        const float SideLanding=27.12f, DoorFace=Front+.008f;
        // Local offsets in the plane of the sloping replacement slab.
        const float RepairHalfWidth=1.76f;
        static readonly Vector4 RepairSockets=new(-14.55f,1.295f,RepairHalfWidth-.396f,.883f);
        static readonly Vector3 InspectionBay=new(InspectionX,1.68f,Front-.358f);
        static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;
        static readonly Quaternion Slope=Quaternion.Euler(-3,0,0);

        Material FinishCoat(string title,int rgb,float kind,float shine)
        {
            var m = new Material(Resources.Load<Shader>("CoastPatina")){name=title};
            m.SetColor("_BaseColor",new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255));
            m.SetFloat("_Kind",kind);
            m.SetFloat("_ServiceOffset",ServiceOffset);
            m.SetVector("_Walk",new Vector4(WestWidth,EastWidth,DoorMargin,Front+WalkDepth-.043f));
            m.SetFloat("_DoorFace",DoorFace);
            m.SetVector("_RepairSockets",RepairSockets);
            m.SetFloat("_RepairHalfWidth",RepairHalfWidth);
            m.SetVector("_Hatch",new Vector4(HatchX,HatchY,HatchHalf,HatchRise));
            m.SetVector("_Ribs",new Vector4(JambAxis,JambHalf,RibPitch,RibHalf));
            m.SetFloat("_Gloss",shine);
            m.SetTexture("_CloudVolume",clouds);
            string prefix = "CoastPBR/"+(kind<3?"Concrete":"Metal");
            m.SetTexture("_BaseMap",Resources.Load<Texture2D>(prefix+"Color"));
            m.SetTexture("_BumpMap",Resources.Load<Texture2D>(prefix+"Normal"));
            m.SetTexture("_Rough",Resources.Load<Texture2D>(prefix+"Roughness"));
            owned.Add(m);
            return m;
        }
        void Awake()
        {
            coast=transform.Find("Ocean frontage");
            clouds=coast.Find("Dusk").GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_CloudVolume");
            wall=FinishCoat("Weathered graphite concrete",0x5b5f68,0,.19f);
            rib=FinishCoat("Board-formed structural concrete",0x585a63,-1,.21f);
            deck=FinishCoat("Salt stained footing",0x81766b,1,.34f);
            fresh=FinishCoat("New precast",0x77797c,2,.25f);
            iron=FinishCoat("Blackened cast steel",0x474545,3,.37f);
            steel=FinishCoat("Blue steel",0x696d70,3,.47f);
            zinc=FinishCoat("Galvanised steel",0xa09b90,3,.58f);
            ochre=FinishCoat("Oxidised yellow",0xc68636,4,.46f);
            black=FinishCoat("Rubber gaskets",0x212125,3,.08f);
            ivory=FinishCoat("Ceramic cases",0xc4b999,3,.32f);
            clay=FinishCoat("Repainted oxide",0x9d4128,4,.32f);
            moss=FinishCoat("Coastal greens",0x678554,3,.23f);
            oak=new Material(Resources.Load<Material>("C07Surfaces/Oak")){name="Waxed oak"};
            // The source oak is already warm. Keep the grain visible under
            // both the evening sun and the portable light on the seat.
            oak.SetColor("_BaseColor",new Color(.475f,.545f,.61f));
            oak.SetFloat("_Smoothness",.7f);
            owned.Add(oak);
            glow=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Warm diffuser"};
            glow.color=new Color(1,.68f,.27f);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor",new Color(3.7f,1.65f,.49f));
            owned.Add(glow);
            pane=new Material(Resources.Load<Shader>("CoastGlazing")) {name="Marine glazing"};
            owned.Add(pane);
            var frame=transform.Find("Workshop/Panorama");
            foreach(var r in frame.GetComponentsInChildren<MeshRenderer>(true))
                if(r.name=="Pane"||r.name=="Sliding pane") r.sharedMaterial=pane;
            // Preserve all original colliders, circuits and the full slider travel.
            var legacy=coast.Find("Factory");
            foreach(var r in legacy.GetComponentsInChildren<MeshRenderer>()) r.enabled=false;
            foreach(var c in legacy.GetComponentsInChildren<Canvas>()) c.gameObject.SetActive(false);
            foreach(var r in coast.Find("Landing").GetComponentsInChildren<MeshRenderer>()) r.enabled=false;
            Landing();
            Facade();
            Service(-1);Service(1);
            Cabinet();
            Vent();
            BalconyObjects();
        }

        void Vent()
        {
            mist=new Material(Resources.Load<Shader>("CoastCondensation"));
            owned.Add(mist);
            const int count=46;
            var batch=Get(mist);
            for(int i=0;i<count;i++)
            {
                // Vertex shader offsets each puff relative to the valve pulse.
                Vector3 p=new(.47f*Mathf.Sin(i*1.756f),.27f*Mathf.Cos(i*2.387f),(float)i/count);
                batch.Face(p,p+X,p+X+Y,p+Y,Z);
            }
            var vent=Finish("C-06 • сброс пара",coast);
            vent.localPosition=new(-12.1f,1.98f,3.65f);
            outlet=vent.GetComponentInChildren<MeshRenderer>();
            outlet.localBounds=new Bounds(new(-1,1.5f,1.4f),new(8,7,7));
            outlet.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            outlet.enabled=false;
        }

        float release=-100;
        internal void Release()
        {
            release=Time.time;
            mist.SetFloat("_Release",release);
            outlet.enabled=true;
        }

        void Landing()
        {
            Box(iron,new(1.1f,-.294f,4.82f),new(10,.556f,3.66f),.035f);
            for(int i=0;i<7;i++)
            {
                float x=-3.9f+10*(i+.5f)/7;
                Box(deck,new(x,-.088f,4.68f),new(10f/7-.009f,.176f,3.31f),.007f);
                foreach(float dx in new[]{-.66f,.66f})
                foreach(float z in new[]{3.37f,6.285f})
                {
                    Vector3 foot=new(x+dx,0,z);
                    Tube(iron,foot,foot+.001f*Y,.021f,14);
                    Tube(steel,foot+.001f*Y,foot+.002f*Y,.014f,6);
                }
            }
            Box(black,new(1.1f,-.021f,6.46f),new(9.96f,.024f,.27f));
            for(int i=0;i<7;i++)
                Box(steel,new(1.1f,-.005f,6.34f+i*.043f),new(9.98f,.014f,.006f));
            for(int i=0;i<202;i++)
                Box(iron,new(-3.88f+i*.0495f,-.008f,6.47f),new(.006f,.016f,.278f));
            Box(iron,new(1.1f,-.08f,6.625f),new(10,.16f,.052f),.008f);
            for(int i=0;i<=6;i++)
            {
                float x=-3.82f+1.64f*i;
                // Transfer the load across the grate to the slab and the rim.
                Box(iron,new(x,-.051f,6.474f),new(.173f,.094f,.339f),.009f);
                Stud(new(x,-.086f,6.651f),Z,.023f);
                Post(x,6.57f);
            }
            Rail(new(-3.82f,0,6.57f),X,9.84f);
            foreach(float s in new[]{-1f,1f})
            {
                float x=1.1f+4.92f*s;
                Post(x,3.49f);Post(x,5.03f);
                Rail(new(x,0,3.49f),Z,3.08f);
                Bend(ochre,new(x-.108f*s,1.014f,6.462f),X*s*.108f,Z*.108f,.036f);
                Tube(ochre,new(x,1.014f,3.49f),new(x,1.014f,3.605f),.036f);
            }
            for(int i=0;i<4;i++) Box(steel,new(1.1f,.008f,3.074f+i*.055f),new(9.99f,.016f,.014f),.003f);
            Finish("C-07 • тросы, натяжители и водосток",coast);
        }

        void Post(float x,float z)
        {
            var p=new Vector3(x,0,z);
            Box(iron,p+.012f*Y,new(.161f,.025f,.163f),.005f);
            for(int i=-1;i<=1;i+=2)
            for(int j=-1;j<=1;j+=2)Stud(p+new Vector3(i*.055f,.024f,j*.055f),Y,.009f);
            Tube(ochre,p+.024f*Y,p+.072f*Y,.052f,12,.041f);
            Tube(ochre,p+.07f*Y,p+1.014f*Y,.033f,16);
            for(int j=1;j<=3;j++)
            {
                var collar=p+Y*(.253f*j);
                Tube(iron,collar-Y*.017f,collar+Y*.017f,.037f,12);
            }
            Tube(ochre,p+.959f*Y,p+.998f*Y,.039f,16);
            Box(iron,p+new Vector3(0,.87f,-.034f),new(.057f,.102f,.02f),.005f);
            Box(ivory,p+new Vector3(0,.87f,-.045f),new(.041f,.077f,.006f),.002f);
        }
        void Rail(Vector3 start,Vector3 axis,float length)
        {
            var top=start+1.014f*Y;
            Tube(ochre,top+axis*.104f,top+axis*(length-.104f),.036f,20);
            foreach(int s in new[]{0,1})
            {
                Vector3 a=start+axis*(s*length), n=axis*(1-2*s);
                Tube(ochre,a+1.014f*Y+n*.106f,a+1.014f*Y+n*.137f,.039f,16);
                for(int i=1;i<=3;i++)
                {
                    Vector3 p=a+Y*(.253f*i);
                    Tube(ochre,p+n*.022f,p+n*.058f,.021f);
                    Tube(zinc,p+n*.056f,p+n*.084f,.015f,6);
                    Tube(steel,p+n*.082f,p+n*.19f,.01f);
                    Tube(zinc,p+n*.123f,p+n*.167f,.014f,8);
                }
            }
            for(int i=1;i<=3;i++)
            {
                Vector3 p=start+Y*(.253f*i);
                Tube(steel,p,p+axis*length,.007f,8);
            }
        }

        void Facade()
        {
            // Keep the original collision envelope for the closed plant. The visible
            // skin has separate door reveals, a machine bay and a continuous plinth.
            void Slab(float l,float r,float b,float t)
                => Box(wall,new((l+r)*.5f,(t+b)*.5f,Front-.11f),new(r-l,t-b,.22f));
            void DoorBay(float l,float x,float r)
            {
                const float jamb=.65f;
                Slab(l,x-jamb,-4.6f,4.4f);
                Slab(x+jamb,r,-4.6f,4.4f);
                Slab(x-jamb,x+jamb,-4.6f,0);
                Slab(x-jamb,x+jamb,2.38f,4.4f);
            }
            Slab(-3.9f,6.1f,-4.6f,-.54f);
            float left=InspectionX-.613f,right=InspectionX+.613f;
            Slab(-423.9f,left,-4.6f,4.4f);
            DoorBay(right,1.1f-ServiceOffset,-3.9f);
            Slab(left,right,-4.6f,.23f);
            // The lift parks behind a thin removable apron below the glass.
            Box(wall,new(InspectionX,.68f,Front-.009f),new(right-left,.9f,.018f));
            Slab(left,right,2.23f,4.4f);
            // A recessed coiling door in an actual opening. The blocking
            // collision wall and the inspector's track above are unchanged.
            const float west=HatchX-HatchHalf, east=HatchX+HatchHalf;
            DoorBay(6.1f,1.1f+ServiceOffset,west);
            Slab(east,426.1f,-4.6f,4.4f);
            Slab(west,east,-4.6f,HatchY-HatchRise);
            Slab(west,east,HatchY+HatchRise,4.4f);
            Box(iron,new(1.1f,4.167f,3.156f),new(10.11f,.474f,.568f),.021f);
            for(int i=-11;i<=11;i++)
                Box(wall,new(1.1f+i*36,154.172f,-5.02f),new(36.003f,300,1.14f),0,Slope);
            for(int i=-11;i<=10;i++)
                Spine(1.1f+(i+.5f)*RibPitch,RibHalf,1.04f,RibDepth);
            for(int s=-1;s<=1;s+=2)
            {
                // Haunch above the canopy. The narrow foot leaves both
                // sight lines along the glass free at eye height.
                Spine(1.1f+JambAxis*s,JambHalf,.45f,JambDepth);
                // Drip flashing turned down over the old glazing seal.
                Box(iron,new(1.1f+s*2.625f,4.042f,3.49f),new(4.638f,.044f,.151f),.011f);
                Box(steel,new(1.1f+s*2.625f,4.021f,3.559f),new(4.638f,.042f,.023f),.006f);
            }
            for(int i=0;i<3;i++) Bulkhead(new(-2.9f+4*i,4.162f,3.5f));
            for(int i=-31;i<=31;i++)
            {
                if(Mathf.Abs(i)<=1||i==3) continue;
                float x=1.1f+12*i;
                Box(iron,new(x,3.3f,3.49f),new(.74f,.32f,.23f),.025f);
                Box(glow,new(x,3.28f,3.624f),new(.52f,.067f,.042f));
            }
            Finish("Монолит • плиты и рёбра",coast);
            Ladder(5.36f,4.4f,UpperLanding+1.2f-4.4f,true);
            // Service light runs on a narrow guide outside the ladder cage.
            // Sloped coordinates keep the carriage at a constant stand-off.
            Vector3 anchor=new(1.1f,4.4f,Front);
            Vector3 Guide(float h)=>anchor+Slope*new Vector3(3.79f,h,.288f);
            Box(iron,Guide(65),new(.057f,130,.115f),.009f,Slope);
            Box(steel,Guide(65)+Slope*Z*.053f,new(.096f,130,.026f),.008f,Slope);
            for(int j=0;j<33;j++)
                Box(iron,Guide(.46f+4*j)-Slope*Z*.139f,new(.074f,.127f,.313f),.009f,Slope);
            // Sealed line from the canopy into the C-07 service bay.
            Vector3 pipe=anchor+Slope*new Vector3(3.218f,1.638f,.119f);
            Vector3 rise=Slope*Y, normal=Slope*Z;
            Vector3 heel=pipe-1.59f*rise;
            Tube(ochre,heel,pipe,.054f,16);
            Bend(steel,heel-.148f*normal,.148f*normal,-.148f*rise,.054f);
            Vector3 inlet=heel-.148f*rise;
            // Seal the return through the vertical face of the canopy.
            Vector3 collar=new(inlet.x,inlet.y,3.44f);
            Box(iron,collar,new(.249f,.211f,.038f),.014f);
            Tube(steel,collar,collar+.052f*Z,.083f,20);
            for(int k=-1;k<=1;k+=2)
                Stud(collar+.098f*k*X+.019f*Z,Z,.012f);
            Bend(ochre,pipe-.182f*X,.182f*X,.182f*rise,.054f);
            Vector3 port=pipe+.182f*rise;
            Tube(ochre,port-.182f*X,port-.521f*X,.054f,16);
            Bend(steel,port-.521f*X-.102f*normal,.102f*normal,-.102f*X,.054f);
            Tube(iron,port-.623f*X-.141f*normal,port-.623f*X-.081f*normal,.1f,16);
            foreach(float dy in new[]{.278f,1.349f})
            {
                Vector3 clamp=pipe-rise*dy;
                Box(iron,clamp-normal*.092f,new(.134f,.09f,.098f),.009f,Slope);
                Tube(steel,clamp-rise*.034f,clamp+rise*.034f,.065f,16);
            }
            Platform(6.93f,LowerLanding,2.45f,1.34f,JambDepth,access:-1);
            Platform(6.86f,UpperLanding,2.32f,1.28f,JambDepth,access:-1);
            for(int i=0;i<2;i++)Platform(18.94f,16+i*39,2.98f,1.38f,RibDepth);
            Finish("Аварийные выходы и верхняя лестница",coast);

            // The repair sits between the cage and the bevel of the first
            // structural rib. Leave the full seal exposed at both ends.
            Vector3 replacement=anchor+Slope*new Vector3(RepairSockets.x,RepairSockets.y,0);
            Box(black,replacement+.014f*normal,new(2*RepairHalfWidth+.087f,2.597f,.046f),.008f,Slope);
            Box(fresh,replacement+.024f*normal,new(2*RepairHalfWidth,2.505f,.116f),.022f,Slope);
            for(int s=-1;s<=1;s+=2)
            for(int t=-1;t<=1;t+=2)
            {
                // An annular ferrule, compressed dark seal and chamfered
                // mineral cap. Keep the edge legible in a raking view.
                var q=replacement+Slope*new Vector3(RepairSockets.z*s,RepairSockets.w*t,.080f);
                Tube(iron,q,q+.026f*normal,.174f,24,.161f);
                Tube(zinc,q+.024f*normal,q+.041f*normal,.151f,24,.142f);
                Tube(black,q+.04f*normal,q+.047f*normal,.129f,24);
                Tube(fresh,q+.046f*normal,q+.071f*normal,.106f,24,.089f);
            }
            Finish("C-06 • заменённая плита",coast);
        }
        // The long cast faces and both arrises share vertices at the spring
        // of the haunch. Keep the reveal continuous over the wall's 3° cant.
        void Spine(float x,float half,float foot,float depth)
        {
            var batch=Get(rib);
            const float bevel=.087f;
            Vector3 Corner(int i,float h,float projection)
            {
                float side=i<3?-1:1;
                int j=i<3?i:5-i;
                float dx=side*(j==2 ? half-bevel : half);
                float z=j==0 ? -.08f : j==1 ? projection-bevel : projection;
                var local=new Vector3(dx,h,z);
                return new Vector3(x,4.4f,Front)+(h<0?local:Slope*local);
            }
            void Course(float bottom,float top,float from,float to)
            {
                var a=Corner(0,bottom,from);
                var b=Corner(0,top,to);
                for(int i=1;i<6;i++)
                {
                    var c=Corner(i,top,to);
                    var d=Corner(i,bottom,from);
                    var normal=Vector3.Cross(d-a,b-a).normalized;
                    batch.Face(a,d,c,b,normal);
                    a=d;b=c;
                }
            }
            Course(-9,0,foot,foot);
            Course(0,3.78f,foot,depth);
            Course(3.78f,300,depth,depth);
        }

        void Bulkhead(Vector3 p)
        {
            // Bring the back of the cast housing into contact with the
            // concrete. Dome and cage share a continuous compressed seal.
            Box(iron,p-.103f*Z,new(.447f,.207f,.158f),.024f);
            Box(iron,p,new(.58f,.26f,.19f),.052f);
            Box(black,p+.088f*Z,new(.516f,.199f,.032f),.014f);
            Box(glow,p+Z*.107f,new(.47f,.168f,.091f),.038f);
            for(int i=-2;i<=2;i++)
            {
                Vector3 a=p+X*(i*.095f);
                Tube(steel,a+new Vector3(0,-.127f,.068f),a+new Vector3(0,-.087f,.169f),.009f,8);
                Tube(steel,a+new Vector3(0,.127f,.068f),a+new Vector3(0,.087f,.169f),.009f,8);
                Tube(steel,a+new Vector3(0,-.087f,.169f),a+new Vector3(0,.087f,.169f),.009f,8);
            }
            Tube(iron,p+new Vector3(-.27f,0,.176f),p+new Vector3(.27f,0,.176f),.011f);
        }
        void Ladder(float x,float y,float h,bool slope)
        {
            Quaternion tilt=slope ? Slope : Quaternion.identity;
            Vector3 outward=tilt*Z, rise=tilt*Y;
            Vector3 Point(float d,float t,float r) => new Vector3(x,y,Front)+tilt*new Vector3(d,t,r);
            for(int sign=-1;sign<=1;sign+=2)
            {
                float d=sign*.276f;
                Tube(ochre,Point(d,0,.244f),Point(d,h,.244f),.031f);
                for(float t=.4f;t<h;t+=1.8f)
                {
                    Vector3 plate=Point(d,t,.015f);
                    Tube(iron,plate,Point(d,t,.24f),.032f,8,caps:false);
                    if(y+t<9)
                    {
                        Box(iron,plate,new(.119f,.228f,.041f),.009f,tilt);
                        for(int k=-1;k<=1;k+=2)Stud(plate+.021f*outward+.078f*k*rise,outward,.014f);
                        Tube(steel,Point(d,t,.035f),Point(d,t,.095f),.055f,10,.035f);
                        Tube(iron,Point(d,t-.044f,.244f),Point(d,t+.044f,.244f),.042f,10);
                    }
                    else Box(iron,plate,new(.118f,.209f,.044f),0,tilt);
                }
                if(!slope)
                {
                    Vector3 basePlate=Point(d,.012f,.244f);
                    Box(iron,basePlate,new(.121f,.024f,.196f),.005f);
                    for(int k=-1;k<=1;k+=2)Stud(basePlate+.012f*Y+k*.066f*Z,Y,.014f);
                    Tube(steel,Point(d,0,.244f),Point(d,.117f,.244f),.049f,12,.041f);
                    Tube(iron,Point(d,h-.068f,.244f),Point(d,h+.081f,.244f),.04f);
                }
            }
            for(float t=.226f;t<h;t+=.296f)
                Tube(ochre,Point(-.274f,t,.244f),Point(.274f,t,.244f),.021f,y+t<12?8:5,caps:false);

            // Flat bent straps around three continuous staves. The rectangular
            // section catches the sky at grazing angles without a round pipe sweep.
            var hoops=Get(ochre);
            if(!slope)Cage(2.48f,h-.638f,false);
            else if(y+h*rise.y>UpperLanding)
            {
                // An open side exit on both maintenance decks. Neither a
                // hoop nor a vertical strap crosses the step to the landing.
                float t=(LowerLanding-y)/rise.y;
                Cage(.28f,t-.17f,false);
                Cage(t+2.12f,(UpperLanding-y)/rise.y-.17f,false);
            }
            else Cage(.206f,(SideLanding-y)/rise.y-.17f,true);

            void Cage(float first,float last,bool splice)
            {
                int count=Mathf.CeilToInt((last-first)/1.64f);
                for(int ring=0;ring<=count;ring++)
                {
                    float t=Mathf.Lerp(first,last,(float)ring/count);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Box(iron,Point(s*.306f,t,.244f),new(.078f,.065f,.047f),0,tilt);
                        if(y+t<9)Stud(Point(s*.321f,t,.267f),outward,.012f);
                    }
                    int segments=y+t<14?16:8;
                    var centre=Point(0,t,.244f);
                    var half=.026f*rise;
                    var a=centre+.341f*X;
                    var b=centre+.327f*X;
                    for(int j=1;j<=segments;j++)
                    {
                        float theta=Mathf.PI*j/segments;
                        var across=X*Mathf.Cos(theta);
                        var along=outward*Mathf.Sin(theta);
                        var c=centre+.341f*across+.588f*along;
                        var d=centre+.327f*across+.574f*along;
                        var normal=Vector3.Cross(rise,c-a).normalized;
                        hoops.Face(a-half,c-half,c+half,a+half,normal);
                        hoops.Face(b-half,d-half,d+half,b+half,-normal);
                        hoops.Face(a+half,b+half,d+half,c+half,rise);
                        hoops.Face(a-half,b-half,d-half,c-half,-rise);
                        a=c;b=d;
                    }
                }
                for(int i=1;i<=3;i++)
                {
                    float angle=i*Mathf.PI/4;
                    float u=.334f*Mathf.Cos(angle),z=.244f+.581f*Mathf.Sin(angle);
                    if(!slope)
                    {
                        var joint=new Vector3(x,y+h,Front)+Slope*new Vector3(u,0,z);
                        Tube(iron,Point(u,h,z),joint,.018f,6);
                    }
                    Tube(iron,Point(u,splice?0:first,z),Point(u,slope?last:h,z),.015f,6);
                }
            }
        }
        void Platform(float x,float y,float width,float depth,float offset=0,int access=0)
        {
            bool near=y==0;
            Vector3 normal=near ? Z : Slope*Z;
            // Keep decks level and seat anchors on the sloping face of the rib.
            Vector3 p=new(x,y,Front+(offset-normal.y*(y-4.4f))/normal.z);
            if(!near)
            {
                Box(iron,p+Slope*new Vector3(0,1.02f,.008f),new(1.115f,2.035f,.116f),.018f,Slope);
                Box(steel,p+Slope*new Vector3(0,1.01f,.066f),new(1.005f,1.93f,.042f),.013f,Slope);
                var light=p+Slope*new Vector3(0,2.39f,.119f);
                if(y<20)Bulkhead(light);
                else
                {
                    Box(iron,light-.052f*normal,new(.58f,.26f,.19f),0,Slope);
                    Box(glow,light+.067f*normal,new(.47f,.168f,.09f),0,Slope);
                }
            }

            // Recessed channel webs between the top plate and lower flange.
            // Leave the frame open underneath so the braces read against the sea.
            float half=width*.5f;
            Vector3 lip=p+Z*depth;
            float cut=near?.006f:0;
            Box(iron,lip-Y*.09f,new(width,.147f,.067f),cut);
            Box(steel,lip-Y*.17f,new(width+.05f,.022f,.133f),cut);
            Box(iron,p+new Vector3(0,-.084f,.054f),new(width,.143f,.103f),cut);
            if(near)
            {
                // Recessed transverse drainage slot with narrow load-bearing bars.
                Box(steel,p+Z*(depth*.5f-.092f)-Y*.01f,new(width+.05f,.024f,depth-.112f),cut);
                Box(steel,lip-Z*.019f-Y*.01f,new(width+.05f,.024f,.148f),cut);
                Box(black,lip-Z*.12f-Y*.039f,new(width,.014f,.084f));
                for(float u=.03f;u<width;u+=.071f)
                    Box(iron,lip+X*(u-half)-Z*.12f-Y*.01f,new(.012f,.024f,.064f));
            }
            else Box(steel,p+Z*(depth*.5f)-Y*.01f,new(width+.05f,.024f,depth+.11f));
            for(int i=-1;i<=1;i++)
            {
                var rim=p+X*((half-.059f)*i);
                Box(iron,rim+Z*(depth*.5f)-Y*.091f,new(.068f,.144f,depth),cut);
                Box(steel,rim+Z*(depth*.5f-.017f)-Y*.165f,new(.136f,.018f,depth-.047f),cut);
                // On a buttress, keep the anchors inside the face bevels.
                float spread=offset==JambDepth ? .53f : offset==RibDepth ? .96f : half-.095f;
                var a=p+i*spread*X;
                var tilt=near?Quaternion.identity:Slope;
                Box(iron,a+tilt*new Vector3(0,-.671f,.047f),new(.19f,1.22f,.14f),cut,tilt);
                if(offset>0)Box(iron,a+Z*depth*.5f-Y*.106f,new(.093f,.17f,depth));
                var heel=a+tilt*new Vector3(0,-1.097f,.098f);
                var knee=a+new Vector3(0,-.134f,depth-.13f);
                var brace=knee-heel;
                Box(steel,(heel+knee)*.5f,new(.096f,.124f,brace.magnitude),near?.012f:0,
                    Quaternion.LookRotation(brace));
                if(near)
                {
                    // Through bolts, forked gusset plates and a concrete anchor.
                    Stud(a+new Vector3(0,-1.209f,.1165f),Z,.028f);
                    Stud(a+new Vector3(0,-.094f,depth+.034f),Z,.032f);
                    var faces=Get(iron);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Vector3 side=s*X;
                        var q=heel+.058f*side;
                        var bottom=q-.095f*Y;
                        var top=q+.343f*Y;
                        var tip=top+.438f*Z;
                        faces.Face(bottom,top,tip,tip,side);
                        faces.Face(bottom-.012f*side,top-.012f*side,tip-.012f*side,tip-.012f*side,-side);
                        faces.Face(bottom,tip,tip-.012f*side,bottom-.012f*side,(-Y+Z).normalized);
                        faces.Face(top,tip,tip-.012f*side,top-.012f*side,Y);
                        Stud(q+.101f*Y+.109f*Z,side,.026f);
                    }
                }
            }

            int segments=near?10:6;
            // Continuous rails with sleeves at each post and a low folded kerb.
            Vector3 front=lip-Z*.043f;
            float span=half-.056f;
            Box(iron,lip+.027f*Y-.012f*Z,new(width,.057f,.016f),cut);
            void Stanchion(Vector3 foot)
            {
                Box(iron,foot+.014f*Y,new(.132f,.028f,.127f),cut);
                Tube(steel,foot,foot+Y*1.014f,.026f,segments,caps:!near);
                Tube(iron,foot+.026f*Y,foot+.095f*Y,.044f,segments,.034f);
                if(!near)return;
                for(int s=-1;s<=1;s+=2)
                    Stud(foot+.028f*Y+.045f*s*X+.038f*s*Z,Y,.011f);
                for(int j=1;j<=3;j++)
                {
                    var joint=foot+Y*(.077f+.311f*j);
                    Tube(iron,joint-.035f*Y,joint+.03f*Y,.032f,10);
                    Stud(joint+.031f*Z,Z,.01f);
                }
            }
            for(int i=-1;i<=1;i++)Stanchion(front+i*span*X);
            if(offset==JambDepth)
            {
                // A dogleg from the ladder to the seaward face of the rib.
                // The narrow return clears both the cage and the lift guide.
                var corner=p-half*X;
                var rear=corner-X*.68f-Z*(offset-.85f);
                var outer=corner-X*.68f+Z*.802f;
                var stub=corner+X*.056f+Z*.802f;
                Box(steel,(rear+outer)*.5f+X*.328f-Y*.013f,new(.663f,.032f,outer.z-rear.z));
                Box(steel,rear+.887f*X+.209f*Z-.017f*Y,new(.458f,.032f,.418f));
                Box(iron,(rear+outer)*.5f-Y*.1f,new(.079f,.178f,outer.z-rear.z));
                for(int k=0;k<2;k++)
                {
                    var root=(k==0?rear:outer)+.651f*X-Y*.104f;
                    Box(iron,root,new(1.35f,.144f,.107f));
                }
                Stanchion(rear);Stanchion(outer);
                for(int k=1;k<=3;k++)
                {
                    var rail=(.077f+.311f*k)*Y;
                    Tube(steel,outer+rail,rear+rail,.024f,6,caps:false);
                    Tube(steel,outer+rail,stub+rail,.024f,6,caps:false);
                }
            }
            for(int j=1;j<=3;j++)
            {
                Vector3 bar=front+(.077f+.311f*j)*Y;
                Tube(zinc,bar-X*span,bar+X*span,j==3?.026f:.015f,segments,caps:false);
            }
            for(int s=-1;s<=1;s+=2)
            {
                bool open=s==access;
                Vector3 edge=front+span*s*X;
                float length=depth-(open?.845f:.08f);
                Box(iron,edge+.026f*Y-.5f*length*Z+.045f*s*X,new(.017f,.055f,length),cut);
                if(open||!near)Stanchion(edge-length*Z);
                if(near)
                {
                    Stanchion(edge-.5f*length*Z);
                    for(int k=0;k<=2;k++)Stud(edge+new Vector3(.030f*s,-.092f,-k*length*.5f),s*X,.027f);
                }
                for(int j=1;j<=3;j++)
                {
                    var start=edge+Y*(.077f+.311f*j);
                    var end=start-Z*length;
                    if(!open && near)
                    {
                        end-=Z*.037f;
                        Tube(iron,end-.008f*Z,end+.054f*Z,.047f,segments,.038f);
                    }
                    Tube(steel,start,end,j==3?.026f:.015f,segments,caps:false);
                }
            }
        }

        void Service(int sign)
        {
            float x=1.1f+sign*ServiceOffset;
            Vector3 p=new(x,0,Front);
            float width=sign<0?WestWidth:EastWidth;
            Platform(x+sign*(width*.5f-DoorMargin),0,width,WalkDepth);
            // Inward-swinging weather door. The outer stop seals on three sides;
            // the pivots are on the dry side, clear of the narrow access deck.
            Box(steel,p+new Vector3(0,.017f,-.065f),new(1.30f,.034f,.33f),.006f);
            Box(iron,p+new Vector3(0,2.34f,-.093f),new(1.30f,.08f,.258f),.009f);
            Box(iron,p+new Vector3(0,2.39f,.024f),new(1.40f,.102f,.064f),.009f);
            Box(black,p+new Vector3(0,2.304f,.009f),new(1.21f,.036f,.041f),.005f);
            for(int side=-1;side<=1;side+=2)
            {
                Box(iron,p+new Vector3(.623f*side,1.167f,-.093f),new(.054f,2.266f,.258f),.006f);
                Box(iron,p+new Vector3(.652f*side,1.17f,.024f),new(.096f,2.34f,.064f),.009f);
                Box(black,p+new Vector3(.594f*side,1.16f,.009f),new(.029f,2.28f,.041f),.004f);
                for(int i=0;i<5;i++)Stud(p+new Vector3(.657f*side,.16f+.538f*i,.056f),Z,.013f);
            }
            var leaf=new Vector3(x,0,DoorFace);
            Box(steel,leaf+new Vector3(0,1.167f,-.034f),new(1.18f,2.252f,.068f),.009f);
            Box(black,leaf+new Vector3(0,.043f,-.03f),new(1.176f,.018f,.05f),.003f);
            Box(iron,leaf+new Vector3(-.508f,1.01f,.017f),new(.092f,.25f,.035f),.011f);
            Tube(ochre,leaf+new Vector3(-.508f,1.08f,.028f),leaf+new Vector3(-.508f,1.08f,.105f),.023f);
            Tube(ochre,leaf+new Vector3(-.508f,1.08f,.105f),leaf+new Vector3(-.346f,1.08f,.105f),.021f);
            var light=p+new Vector3(0,2.786f,.129f);
            Bulkhead(light);
            // Short lead into a sealed gland. Keep it on the door side
            // of the riser so that a lamp can be changed in place.
            var lead=light-X*(.255f*sign)-Z*.054f;
            Tube(iron,lead,lead-sign*.072f*X,.042f);
            Tube(black,lead-sign*.062f*X,lead-sign*.167f*X,.019f);
            Bend(black,lead-sign*.167f*X-.069f*Z,.069f*Z,-.069f*sign*X,.019f);
            Tube(steel,lead-sign*.236f*X-.036f*Z,lead-sign*.236f*X-.088f*Z,.044f);
            float ladder=x+(sign<0?-2.98f:2.658f);
            Ladder(ladder,0,4.4f,false);
            Ladder(ladder,4.4f,(SideLanding+1.2f-4.4f)/(Slope*Y).y,true);
            // Both landings lie west of their ladder. To the east of C-08
            // the moving seam gauge and its suspension need a clear shaft.
            Platform(ladder-1.62f,SideLanding,2.51f,1.18f,access:1);
            Vector3 elbow=p+new Vector3(sign<0?-2.42f:1.923f,2.72f,.142f);
            // Turn the return into the wall above the deck header and its anchors.
            Vector3 returnBend=elbow-Y*2.39f;
            Tube(ochre,elbow,returnBend,.064f,16);
            Bend(ochre,returnBend-Z*.133f,Z*.133f,-Y*.133f,.064f);
            Tube(iron,returnBend-Y*.133f-Z*.094f,returnBend-Y*.133f-Z*.168f,.113f,16);
            Bend(ochre,elbow-X*(sign*.22f),X*(sign*.22f),Y*.22f,.064f);
            var flange=elbow-X*(sign<0?-1.46f:1.12f)+Y*.22f;
            Tube(ochre,elbow-X*(sign*.22f)+Y*.22f,flange,.064f);
            Tube(steel,flange,flange-Z*.154f,.084f);
            Tube(iron,flange-Z*.145f,flange-Z*.109f,.129f,20);
            for(int i=0;i<6;i++)
                Stud(flange-Z*.109f+Quaternion.AngleAxis(60*i,Z)*X*.106f,Z,.011f);
            // Unpainted replacement spool between the two old pipe ends.
            var spool=flange+X*(sign*.538f);
            Tube(steel,spool-X*.183f,spool+X*.183f,.066f,18);
            for(int k=-1;k<=1;k+=2)
            {
                var ring=spool+X*(k*.192f);
                Tube(iron,ring-X*.026f,ring+X*.026f,.084f,16);
                Tube(zinc,ring-X*.01f,ring+X*.01f,.086f,16);
            }
            for(int j=0;j<3;j++)
            {
                Vector3 at=elbow-Y*(.36f+.876f*j);
                Tube(steel,at,at-Y*.09f,.078f);
                Box(iron,at-Z*.084f,new(.16f,.165f,.156f),.017f);
                Box(iron,at-.045f*Y-.137f*Z,new(.285f,.139f,.047f),.008f);
                for(int k=-1;k<=1;k+=2)
                    Stud(at-.045f*Y-.114f*Z+X*(k*.109f),Z,.016f);
            }
            if(sign==1) EquipmentHatch();
            else
            {
                Vector3 v=new(-12.1f,1.975f,3.47f);
                Box(black,v,new(1.37f,.925f,.146f),.013f);
                Box(steel,v+.481f*Y+.035f*Z,new(1.553f,.062f,.247f),.009f);
                for(int j=-1;j<=1;j+=2)
                {
                    var jamb=v+.702f*j*X+.039f*Z;
                    Box(iron,jamb,new(.072f,.943f,.185f),.012f);
                    for(int k=-1;k<=1;k+=2) Stud(jamb+.349f*k*Y+.093f*Z,Z,.016f);
                }
                for(int i=0;i<7;i++)Box(steel,v+new Vector3(0,.353f-.119f*i,.091f),new(1.291f,.06f,.12f),.006f,Quaternion.Euler(25,0,0));
                foreach(int k in new[]{-1,1})foreach(int h in new[]{0,1})
                    Stud(new(-13.93f+k*.73f,1.22f+h*.56f,3.4f),Z,.044f);
            }
            Finish(sign<0?"C-06 • доступ в цех":"C-08 • пост смены оборудования",coast);
        }

        void EquipmentHatch()
        {
            var a=new Vector3(HatchX,HatchY,Front);
            // Overlapping slats roll up behind the lintel. End guides,
            // rubber wipe and sill keep the bottom rail clear of the spray.
            Box(black,a-.193f*Z,new(2.8f,2.56f,.058f));
            for(int i=-10;i<=10;i++)
            {
                var seam=a+.118f*i*Y-.121f*Z;
                Box(steel,seam,new(2.67f,.117f,.049f),.012f);
                Box(iron,seam-.047f*Y+.026f*Z,new(2.67f,.015f,.014f),.004f);
            }
            Box(iron,a+1.30f*Y-.044f*Z,new(3.06f,.193f,.317f),.022f);
            Box(steel,a+1.389f*Y+.035f*Z,new(3.15f,.03f,.258f),.009f);
            Box(iron,a-1.233f*Y-.046f*Z,new(2.96f,.132f,.345f),.016f);
            Box(zinc,a-1.195f*Y+.134f*Z,new(2.97f,.061f,.053f),.009f);
            for(int k=-1;k<=1;k+=2)
            {
                var rail=a+1.359f*k*X-.064f*Z;
                Box(iron,rail,new(.144f,2.445f,.28f),.016f);
                Box(steel,rail+.138f*Z,new(.121f,2.421f,.026f),.007f);
                for(int i=-3;i<=3;i++) Stud(rail+.355f*i*Y+.152f*Z,Z,.015f);
                // Forged lifting eyes mounted to an independent pair of
                // through-bolted plates in the concrete above the shutter.
                var foot=a+k*1.218f*X+1.672f*Y;
                Box(iron,foot+.024f*Z,new(.297f,.323f,.079f),.016f);
                for(int j=-1;j<=1;j+=2) Stud(foot+j*.113f*Y+.064f*Z,Z,.021f);
                Tube(steel,foot+.061f*Z,foot+.16f*Z,.076f,14,.064f);
                Bend(iron,foot+.29f*Z,.145f*Z,.15f*Y,.037f,2*Mathf.PI,16);
            }
        }

        void Cabinet()
        {
            Vector3 p=InspectionBay;
            Box(black,p-.474f*Y,new(1.393f,2.356f,.065f));
            for(int i=-1;i<=1;i+=2)
            {
                Box(iron,p+X*(i*.638f)+Z*.222f,new(.077f,1.348f,.49f),.018f);
                float reveal=i<0 ? .102f : .49f;
                Box(iron,p+Y*(i*.584f)+Z*(.467f-reveal*.5f),new(1.328f,.078f,reveal),.016f);
                Box(black,p+X*(i*.599f)+Z*.435f,new(.025f,1.12f,.048f),.006f);
                Box(black,p+Y*(i*.534f)+Z*.435f,new(1.189f,.024f,.048f),.006f);
                Box(steel,p+X*(i*.562f)-Y*.451f+Z*.201f,new(.049f,1.998f,.041f),.009f);
                for(int j=-1;j<=1;j++)
                    Stud(p+X*(j*.59f)+Y*(i*.584f)+Z*.468f,Z,.014f);
            }
            Box(pane,p+.445f*Z,new(1.22f,1.126f,.008f));
            var hood=p+new Vector3(.263f,.44f,.256f);
            Tube(iron,hood+.053f*Y,hood+.129f*Y,.036f);
            Tube(steel,hood,hood+.065f*Y,.129f,20,.045f);
            Tube(glow,hood-.02f*Y,hood,.088f,20,.115f);
            // Feed cables terminate beside the casing, clear of the door.
            Vector3 junction=p+.39f*Z;
            Box(iron,junction+new Vector3(0,-.895f,.057f),new(.98f,.346f,.126f),.016f);
            Box(steel,junction+new Vector3(0,-.895f,.131f),new(.928f,.301f,.022f),.009f);
            for(int k=0;k<2;k++)
            {
                var socket=junction+new Vector3(.326f-k*.105f,-1.056f,.069f);
                Tube(steel,socket,socket-Y*.066f,.041f);
                var corner=socket-Y*(.119f+k*.091f);
                Tube(black,socket-Y*.04f,corner,.021f);
                Bend(black,corner+X*.087f,-X*.087f,-Y*.087f,.021f);
                var end=junction+new Vector3(.706f,corner.y-p.y-.087f,.069f);
                Tube(black,corner+X*.087f-Y*.087f,end-X*.074f,.021f);
                Bend(black,end-X*.074f-Z*.074f,Z*.074f,X*.074f,.021f);
                Tube(steel,end-Z*.074f,end-Z*.15f,.042f);
            }
            for(int i=-1;i<=1;i+=2)
            {
                var plug=junction+new Vector3(i*.313f,-.722f,.054f);
                Tube(steel,plug,plug+Y*.114f,.029f);
                for(int j=-1;j<=1;j+=2)Stud(junction+new Vector3(i*.413f,-.895f+.094f*j,.142f),Z,.012f);
            }
            Finish("C-06 • смотровое окно",coast);
            // The lift passes behind the apron (local Z .34). Keep the
            // spindle rim 14 mm inside it, even during the downstroke.
            Box(iron,p+new Vector3(0,-.462f,.185f),new(1.04f,.044f,.272f),.009f);
            for(int k=-1;k<=1;k+=2)
            {
                var q=p+X*(k*.217f-.145f)+Z*.226f;
                // Register the casing on a spindle and leave the side sockets open.
                Tube(steel,q-Y*.441f,q-Y*.389f,.1f,14,.083f);
                Box(ivory,q-Y*.286f,new(.248f,.238f,.152f),.043f);
                Tube(iron,q-Y*.185f,q-Y*.079f,.068f);
                Tube(zinc,q-.149f*Y,q-.125f*Y,.082f,14);
                Box(black,q-.055f*Y,new(.263f,.148f,.141f),.044f);
                Box(ivory,q+.006f*Y,new(.283f,.122f,.163f),.044f);
                Box(steel,q-.123f*Y,new(.222f,.022f,.116f),.006f);
                for(int s=-1;s<=1;s+=2)
                {
                    var hub=q+X*(s*.116f)-Y*.252f;
                    Tube(steel,hub,hub+s*X*.041f,.066f,14);
                    Tube(black,hub+s*X*.04f,hub+s*X*.044f,.045f);
                    Tube(zinc,hub+s*X*.044f,hub+s*X*.05f,.022f);
                    Stud(q+new Vector3(.073f*s,-.322f,.076f),Z,.01f);
                }
                for(int slot=-1;slot<=1;slot++)
                    Box(iron,q+new Vector3(.033f*slot,-.247f,.076f),new(.014f,.061f,.008f));
            }
            conveyor=Finish("C-06 • заготовки",coast,p);
            Vector3 pivot=p+new Vector3(-.202f,.454f,.217f);
            Box(steel,pivot+.064f*Y,new(.119f,.116f,.103f),.01f);
            Tube(iron,pivot-Z*.084f,pivot+Z*.084f,.076f,18);
            Tube(ochre,pivot,pivot+new Vector3(.219f,-.189f,0),.06f);
            Tube(steel,pivot+new Vector3(.219f,-.189f,0),pivot+new Vector3(.222f,-.31f,0),.044f);
            var elbow=pivot+new Vector3(.219f,-.189f,0);
            Tube(iron,elbow-.065f*Z,elbow+.065f*Z,.065f,16);
            Stud(elbow+.065f*Z,Z,.035f);
            for(int i=-1;i<=1;i+=2)
                Tube(iron,elbow+new Vector3(i*.031f,-.106f,0),elbow+new Vector3(i*.061f,-.173f,0),.014f);
            arm=Finish("C-06 • захват",coast,pivot);
            var sled=LiftPosition(14.1f);
            Box(iron,sled,new(.175f,.307f,.133f),.024f,Slope);
            Tube(steel,sled,sled+.111f*Z,.08f,16);
            Tube(glow,sled+.111f*Z,sled+.153f*Z,.062f,16,.053f);
            car=Finish("Лампа обслуживания",coast,sled);
        }

        static Vector3 LiftPosition(float height)=>new Vector3(4.89f,4.4f,Front)+Slope*new Vector3(0,height,.391f);

        void Update()
        {
            if(outlet.enabled && Time.time-release>4.5f)outlet.enabled=false;
            float t=(Time.time+5)%48;
            float travel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,5,t))-Mathf.SmoothStep(0,1,Mathf.InverseLerp(14,18,t));
            if(conveyor.gameObject.activeSelf!=(travel>0))conveyor.gameObject.SetActive(travel>0);
            conveyor.localPosition=InspectionBay-.91f*(1-travel)*Y;
            arm.localRotation=Quaternion.Euler(0,0,t<5||t>14?0:-12f+12*Mathf.Cos((t-5)*Mathf.PI*2/3));
            car.localPosition=LiftPosition(14.1f+Mathf.PingPong(Time.time*.26f,114));
        }

        void BalconyObjects()
        {
            Vector3 p=new(-2.48f,0,3.82f);
            foreach(int s in new[]{-1,1})
            {
                float x=s*.722f;
                foreach(int t in new[]{-1,1})
                {
                    var foot=p+new Vector3(x,0,t*.184f);
                    Box(iron,foot+Y*.227f,new(.056f,.426f,.059f),.008f);
                    Box(iron,foot+Y*.009f,new(.126f,.018f,.092f),.005f);
                    for(int side=-1;side<=1;side+=2)
                        Stud(foot+new Vector3(.046f*side,.018f,0),Y,.008f);
                }
                Box(iron,p+new Vector3(x,.144f,0),new(.034f,.044f,.351f),.004f);
                Box(iron,p+new Vector3(x,.414f,0),new(.064f,.075f,.52f),.006f);
                Box(iron,p+new Vector3(x,.678f,-.193f),new(.044f,.539f,.042f),.007f);
            }
            for(int i=0;i<4;i++) Box(oak,p+new Vector3(0,.48f,.127f*(i-1.5f)),new(1.8f,.054f,.119f),.01f);
            for(int i=0;i<2;i++)
            {
                Box(oak,p+new Vector3(0,.755f+i*.146f,-.156f),new(1.8f,.136f,.048f),.011f);
                foreach(int k in new[]{-1,1})Stud(p+new Vector3(.722f*k,.755f+i*.146f,-.132f),Z,.01f);
            }
            bench=Finish("Скамья мастера",coast);
            var collision=bench.gameObject.AddComponent<BoxCollider>();
            collision.size=new(1.8f,.52f,.49f);collision.center=p+Y*.255f;
            p+=X*.687f;
            Tube(iron,p,p+Y*.053f,.1f,18,.08f);
            Tube(glow,p+Y*.053f,p+Y*.267f,.062f,16);
            Tube(iron,p+Y*.267f,p+Y*.303f,.098f,16,.052f);
            Tube(steel,p+Y*.044f,p+Y*.064f,.084f,18,.074f);
            Tube(iron,p+Y*.249f,p+Y*.269f,.079f,18);
            for(int j=0;j<6;j++)
            {
                var guard=p+Quaternion.Euler(0,60*j,0)*Z*.069f;
                Tube(iron,guard+.06f*Y,guard+.256f*Y,.004f,6);
            }
            Bend(steel,p+Y*.245f,X*.092f,Y*.135f,.008f,Mathf.PI,16);
            foreach(int s in new[]{-1,1})Tube(iron,p+X*.075f*s,p+X*.075f*s+Y*.28f,.008f);
            lamp=Finish("Переносной фонарь",coast);
            var light=new GameObject("Тёплый свет").AddComponent<Light>();
            light.transform.SetParent(lamp,false);light.transform.localPosition=p+.192f*Y+.14f*Z;
            light.type=LightType.Point; light.range=1.7f;light.intensity=.055f;
            light.color=new(1,.61f,.257f);
            p=new(-3.57f,0,3.96f);
            Tube(clay,p,p+.258f*Y,.127f,22,.172f);
            Tube(iron,p+.248f*Y,p+.28f*Y,.176f,22);
            Tube(black,p+.278f*Y,p+.286f*Y,.159f,22);
            for(int j=0;j<29;j++)
            {
                Vector3 dir=Quaternion.Euler(0,137.51f*j,0)*X;
                Vector3 end=p+Y*(.51f+.285f*Mathf.Sin(.271f*j))+.218f*dir;
                Vector3 mid=Vector3.Lerp(p+.282f*Y,end,.53f)+.096f*Y;
                Tube(moss,p+.282f*Y,mid,.006f,6,.023f);
                Tube(moss,mid,end,.023f,6,.001f);
            }
            planter=Finish("Растение в старой банке",coast);
            Box(oak,new(1.1f,1.054f,6.57f),new(2.612f,.052f,.108f),.023f);
            wood=Finish("Деревянная накладка",coast);
        }
        internal void Furnish(CoastalWeather.Works w)
        {
            deck.SetVector("_Fittings",new Vector4(w.bench?1:0,w.lamp?1:0,w.plant?1:0,0));
            bench.gameObject.SetActive(w.bench);
            lamp.gameObject.SetActive(w.lamp);
            lamp.localPosition=Y*(w.bench ? .508f : 0);
            planter.gameObject.SetActive(w.plant);
            wood.gameObject.SetActive(w.oakRail);
        }
    }
}
