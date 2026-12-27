using UnityEngine;

namespace BORis
{
    internal sealed partial class CoastArchitecture : MonoBehaviour
    {
        Transform coast, bench, lamp, planter, wood, conveyor, arm, car;
        Material mist;
        MeshRenderer outlet;
        Material wall, deck, fresh, iron, steel, zinc, ochre, black, glow, ivory, pane, oak, moss, clay;
        const float Front=3.4f, InspectionX=-7.65f;
        static readonly Vector3 InspectionBay=new(InspectionX,1.68f,Front-.358f);
        static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;
        static readonly Quaternion Slope=Quaternion.Euler(-3,0,0);

        Material FinishCoat(string title,int rgb,float kind,float shine)
        {
            var m = new Material(Resources.Load<Shader>("CoastPatina")){name=title};
            m.SetColor("_BaseColor",new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255));
            m.SetFloat("_Kind",kind);
            m.SetFloat("_Gloss",shine);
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
            wall=FinishCoat("Weathered graphite concrete",0x626571,0,.21f);
            deck=FinishCoat("Salt stained footing",0x81766b,1,.34f);
            fresh=FinishCoat("New precast",0x77797c,2,.25f);
            iron=FinishCoat("Blackened cast steel",0x474545,3,.37f);
            steel=FinishCoat("Blue steel",0x696d70,3,.47f);
            zinc=FinishCoat("Galvanised steel",0xa09b90,3,.58f);
            ochre=FinishCoat("Oxidised yellow",0xc68636,4,.46f);
            black=FinishCoat("Rubber gaskets",0x212125,3,.08f);
            ivory=FinishCoat("Ceramic cases",0xddd4b9,3,.41f);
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
            // The structural envelope is continuous behind the panels. The
            // original full-width backing plinth remains collision-only.
            // A real reveal keeps the station behind glass, even at a grazing
            // view along C-06. The existing physics wall remains continuous.
            void Slab(float l,float r,float b,float t)
                => Box(wall,new((l+r)*.5f,(t+b)*.5f,Front-.11f),new(r-l,t-b,.22f));
            float left=InspectionX-.613f,right=InspectionX+.613f;
            Slab(-423.9f,left,-4.6f,4.4f);
            Slab(right,-3.9f,-4.6f,4.4f);
            Slab(left,right,-4.6f,.23f);
            // The lift parks behind a thin removable apron below the glass.
            Box(wall,new(InspectionX,.68f,Front-.009f),new(right-left,.9f,.018f));
            Slab(left,right,2.23f,4.4f);
            Slab(6.1f,426.1f,-4.6f,4.4f);
            Box(iron,new(1.1f,4.167f,3.156f),new(10.11f,.474f,.568f),.021f);
            for(int i=-11;i<=11;i++)
                Box(wall,new(1.1f+i*36,154.172f,-5.02f),new(36.003f,300,1.14f),0,Slope);
            for(int i=-10;i<=10;i++)
            {
                float x=1.1f+(i+.5f)*36;
                if(i==0||i==-1)continue;
                Buttress(x);
            }
            Buttress(19.1f);Buttress(-16.9f);
            for(int i=0;i<3;i++) Bulkhead(new(-2.9f+4*i,4.162f,3.5f));
            for(int i=-31;i<=31;i++)
            {
                if(Mathf.Abs(i)<=1||i==3) continue;
                float x=1.1f+12*i;
                Box(iron,new(x,3.3f,3.49f),new(.74f,.32f,.23f),.025f);
                Box(glow,new(x,3.28f,3.624f),new(.52f,.067f,.042f));
            }
            Finish("Монолит • плиты и рёбра",coast);
            Ladder(5.36f,4.4f,62,true);
            Platform(6.93f,18.65f,2.45f,1.34f,access:-1);
            Platform(6.86f,42.6f,2.32f,1.28f,access:-1);
            for(int i=0;i<2;i++)Platform(18.94f,12+i*34,2.98f,1.38f,1.17f);
            Finish("Аварийные выходы и верхняя лестница",coast);

            // Service identifiers are painted in the wall shader. They share
            // the same edge loss and mineral runs as the horizontal stripe.
            Vector3 anchor=new(1.1f,4.4f,3.4f);
            Box(black,anchor+Slope*new Vector3(-9,2,.013f),new(6.018f,4.018f,.037f),.008f,Slope);
            Box(fresh,anchor+Slope*new Vector3(-9,2,.027f),new(5.939f,3.94f,.102f),.023f,Slope);
            for(int s=-1;s<=1;s+=2)
            for(int t=-1;t<=1;t+=2)
            {
                var q=anchor+Slope*new Vector3(-9+2.71f*s,2+1.69f*t,.076f);
                Tube(black,q,q+Z*.009f,.117f,16);
                Tube(fresh,q+Z*.009f,q+Z*.015f,.096f,16);
            }
            Finish("C-06 • заменённая плита",coast);
        }
        void Buttress(float x)
        {
            Box(wall,new(x,1.48f,3.93f),new(2.48f,5.84f,1.24f),.078f);
            Vector3 origin=new(x,4.4f,3.4f);
            Box(wall,origin+Slope*new Vector3(0,150,.32f),new(2.48f,300,1.64f),.082f,Slope);
            Box(iron,origin+Slope*new Vector3(0,150,1.09f),new(.11f,300,.14f),.024f,Slope);
        }

        void Bulkhead(Vector3 p)
        {
            Box(iron,p,new(.58f,.26f,.19f),.052f);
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
            Vector3 Point(float d,float t,float r) => new Vector3(x,y,3.4f)+(slope?Slope:Quaternion.identity)*new Vector3(d,t,r);
            foreach(int sign in new[]{-1,1})
            {
                float d=sign*.276f;
                Tube(ochre,Point(d,0,.244f),Point(d,h,.244f),.031f);
                for(float t=.4f;t<h;t+=1.8f)
                {
                    Tube(iron,Point(d,t,0),Point(d,t,.24f),.032f,8);
                    Tube(iron,Point(d,t,-.015f),Point(d,t,.055f),.083f,8);
                }
            }
            for(float t=.226f;t<h;t+=.296f)
                Tube(ochre,Point(-.274f,t,.244f),Point(.274f,t,.244f),.021f,8,-1,false);
            // The straight cage starts above head clearance, then follows
            // the inclined wall without an opening between the two flights.
            float first=slope?1.15f:2.48f;
            Vector3 outward=slope ? Slope*Z : Z;
            for(float t=first;t<h;t+=1.64f)
            {
                foreach(int s in new[]{-1,1})
                    Tube(iron,Point(s*.276f,t,.244f),Point(s*.334f,t,.244f),.029f,8);
                Bend(ochre,Point(0,t,.244f),-X*.333f,outward*.58f,.019f,Mathf.PI,12);
            }
            for(int i=1;i<=3;i++)
            {
                float angle=i*Mathf.PI/4;
                float u=.333f*Mathf.Cos(angle),z=.244f+.58f*Mathf.Sin(angle);
                Vector3 start=Point(u,slope?0:first,z);
                if(!slope)
                {
                    // The next inclined section is rotated around the wall line.
                    Vector3 joint=new Vector3(x,y+h,3.4f)+Slope*new Vector3(u,0,z);
                    Tube(iron,Point(u,h,z),joint,.015f,6);
                }
                Tube(iron,start,Point(u,h,z),.015f,6);
            }
        }
        void Platform(float x,float y,float width,float depth,float offset=0,int access=0)
        {
            Vector3 p=new(x,y,Front+offset-Mathf.Max(0,y-4.4f)*.05241f);
            if(y>0)
            {
                Box(iron,p+Slope*new Vector3(0,1.02f,.008f),new(1.115f,2.035f,.116f),.018f,Slope);
                Box(steel,p+Slope*new Vector3(0,1.01f,.066f),new(1.005f,1.93f,.042f),.013f,Slope);
                Bulkhead(p+Slope*new Vector3(0,2.39f,.119f));
            }
            Box(iron,p+new Vector3(0,-.104f,depth*.5f),new(width,.2f,depth+.08f),.014f);
            Box(steel,p+new Vector3(0,-.01f,depth*.5f),new(width+.05f,.024f,depth+.11f),.006f);
            // Folded toe guard and bolted return plates keep dropped hardware on the walk.
            Vector3 lip=p+(depth-.077f)*Z;
            Box(iron,lip+.067f*Y,new(width,.134f,.018f),.004f);
            Box(steel,lip+.134f*Y,new(width,.011f,.034f),.003f);
            for(int s=-1;s<=1;s+=2)
            {
                float length=depth-(s==access ? .845f : .08f);
                Box(iron,lip+(width*.5f-.087f)*X*s+.067f*Y-.5f*length*Z,new(.017f,.134f,length),.003f);
                foreach(float height in new[]{.036f,.096f})
                    Stud(lip+(width*.5f-.133f)*X*s+height*Y+.012f*Z,Z,.015f);
            }
            for(int i=-1;i<=1;i++)
            {
                Vector3 a=p+i*width*.42f*X;
                Box(iron,a+new Vector3(0,-.477f,.048f),new(.13f,.884f,.162f),.009f);
                Tube(steel,a+new Vector3(0,-.81f,.112f),a+new Vector3(0,-.197f,depth*.87f),.083f,6);
                Stud(a+new Vector3(0,-.114f,depth+.042f),Z,.041f);
                Vector3 edge=p+i*(width*.5f-.056f)*X+Z*(depth-.043f);
                Tube(steel,edge,edge+Y*1.01f,.025f);
                Tube(iron,edge,edge+Y*.098f,.046f);
                foreach(float k in new[]{.39f,.7f,1.01f})
                {
                    if(i==0)Tube(zinc,edge-X*(width*.5f-.04f)+Y*k,edge+X*(width*.5f-.04f)+Y*k,.019f);
                    else
                    {
                        float gap=i==access ? .832f : 0;
                        Tube(steel,edge+Y*k,edge-Z*(depth-gap)+Y*k,.019f);
                        if(gap>0&&k>1)
                            Tube(steel,edge-Z*(depth-gap),edge-Z*(depth-gap)+Y*k,.026f);
                        if(gap==0)Tube(iron,edge-Z*(depth-.086f)+Y*k,edge-Z*(depth+.043f)+Y*k,.043f,10);
                    }
                }
                Tube(iron,edge+Y*.927f,edge+Y*1.026f,.032f);
            }
        }

        void Service(int sign)
        {
            float x=1.1f+sign*7.22f;
            Vector3 p=new(x,0,Front);
            if(sign<0) Platform(x-1.26f,0,4.14f,1.36f);
            else Platform(x+1.1f,0,3.85f,1.36f);
            Box(iron,p+new Vector3(0,1.207f,.062f),new(1.4f,2.47f,.15f),.022f);
            Box(black,p+new Vector3(0,1.16f,.14f),new(1.262f,2.34f,.027f),.007f);
            Box(steel,p+new Vector3(0,1.16f,.163f),new(1.21f,2.299f,.041f),.012f);
            foreach(float y in new[]{.25f,1.184f,2.082f})
            {
                var hinge=p+new Vector3(.605f,y,.196f);
                Box(iron,hinge+new Vector3(-.025f,.059f,-.009f),new(.184f,.089f,.022f),.005f);
                Tube(iron,hinge,hinge+Y*.127f,.026f);
                Tube(zinc,hinge+Y*.052f,hinge+Y*.061f,.027f);
                Stud(hinge+new Vector3(-.078f,.057f,.002f),Z,.013f);
            }
            for(int side=-1;side<=1;side+=2)
                for(int i=0;i<5;i++) Stud(p+new Vector3(.657f*side,.16f+.546f*i,.138f),Z,.013f);
            Box(iron,p+new Vector3(-.508f,1.01f,.202f),new(.092f,.25f,.032f),.011f);
            Tube(ochre,p+new Vector3(-.508f,1.08f,.21f),p+new Vector3(-.508f,1.08f,.285f),.023f);
            Tube(ochre,p+new Vector3(-.508f,1.08f,.285f),p+new Vector3(-.346f,1.08f,.285f),.021f);
            Bulkhead(p+new Vector3(0,2.786f,.129f));
            float ladder=x+(sign<0?-2.98f:2.658f);
            Ladder(ladder,0,4.4f,false);
            Ladder(ladder,4.4f,22.8f,true);
            Platform(ladder+sign*1.62f,27.12f,2.51f,1.18f,access:-sign);
            Vector3 elbow=p+new Vector3(sign<0?-2.42f:1.923f,2.72f,.142f);
            Tube(ochre,elbow,elbow-Y*3.51f,.064f);
            Bend(ochre,elbow-X*(sign*.22f),X*(sign*.22f),Y*.22f,.064f);
            Tube(ochre,elbow-X*(sign*.22f)+Y*.22f,elbow-X*(sign*1.46f)+Y*.22f,.064f);
            Tube(steel,elbow-X*(sign*1.46f)+Y*.22f,elbow-X*(sign*1.46f)+Y*.22f-Z*.154f,.084f);
            for(int j=0;j<3;j++)
            {
                Vector3 at=elbow-Y*(.36f+.985f*j);
                Tube(steel,at,at-Y*.09f,.078f);
                Box(iron,at-Z*.084f,new(.16f,.165f,.156f),.017f);
            }
            if(sign==1)
            {
                var a=new Vector3(14.8f,1.32f,3.49f);
                Box(iron,a,new(2.91f,2.69f,.208f),.027f);
                Box(black,a+.11f*Z,new(2.72f,2.51f,.025f));
                for(int i=0;i<21;i++)Box(steel,a+new Vector3(0,(i-10)*.118f,.129f),new(2.64f,.105f,.044f),.012f);
                Box(iron,a-1.168f*Y+.19f*Z,new(2.91f,.123f,.23f),.018f);
                foreach(int k in new[]{-1,1})
                    Bend(steel,a+X*(k*1.23f)+Y*1.48f+Z*.069f,X*.129f,Y*.166f,.034f,6.283185f,20);
            }
            else
            {
                Vector3 v=new(-12.1f,1.975f,3.47f);
                Box(black,v,new(1.37f,.925f,.146f),.013f);
                for(int i=0;i<7;i++)Box(steel,v+new Vector3(0,.353f-.119f*i,.091f),new(1.291f,.06f,.12f),.006f,Quaternion.Euler(25,0,0));
                foreach(int k in new[]{-1,1})foreach(int h in new[]{0,1})
                    Stud(new(-13.93f+k*.73f,1.22f+h*.56f,3.4f),Z,.044f);
            }
            Finish(sign<0?"C-06 • доступ в цех":"C-08 • пост смены оборудования",coast);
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
                Box(steel,p+X*(i*.548f)-Y*.451f+Z*.201f,new(.049f,1.998f,.041f),.009f);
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
            Box(iron,p+new Vector3(0,-.462f,.19f),new(1.04f,.044f,.289f),.009f);
            for(int k=-1;k<=1;k+=2)
            {
                Vector3 q=p+X*(k*.236f-.055f)+Z*.19f;
                Box(ivory,q-Y*.309f,new(.278f,.281f,.232f),.055f);
                Tube(iron,q-Y*.192f,q-Y*.112f,.082f);
                Box(ivory,q-Y*.038f,new(.318f,.228f,.264f),.061f);
                Box(black,q-Y*.041f+Z*.121f,new(.243f,.104f,.038f),.017f);
                foreach(int s in new[]{-1,1})
                {
                    Tube(steel,q+X*(s*.116f)-Y*.25f,q+X*(s*.197f)-Y*.25f,.069f);
                    Tube(zinc,q+X*(s*.116f)-Y*.035f,q+X*(s*.173f)-Y*.035f,.046f);
                }
            }
            conveyor=Finish("C-06 • заготовки",coast,p);
            Vector3 pivot=p+new Vector3(-.302f,.454f,.19f);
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
            Tube(glow,new(4,19,4.3f),new(4,19.09f,4.3f),.081f);
            car=Finish("Лампа обслуживания",coast,new(4,19,4.3f));
        }

        void Update()
        {
            if(outlet.enabled && Time.time-release>4.5f)outlet.enabled=false;
            float t=(Time.time+5)%48;
            float travel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,5,t))-Mathf.SmoothStep(0,1,Mathf.InverseLerp(14,18,t));
            if(conveyor.gameObject.activeSelf!=(travel>0))conveyor.gameObject.SetActive(travel>0);
            conveyor.localPosition=InspectionBay-.91f*(1-travel)*Y;
            arm.localRotation=Quaternion.Euler(0,0,t<5||t>14?0:-12f+12*Mathf.Cos((t-5)*Mathf.PI*2/3));
            float h=18.5f+(Time.time*.26f)%114;
            car.localPosition=new(5.36f,h,4.32f-(h-4.4f)*.0524f);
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
