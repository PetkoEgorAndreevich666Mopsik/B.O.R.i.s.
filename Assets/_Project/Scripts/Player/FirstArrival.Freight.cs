using UnityEngine;
using static BORis.FirstArrival.Coat;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        Material freightSteel, wireGlass;
        readonly Transform[] drums = new Transform[3];
        Transform shaft, girders, shaftLamp, landingSignal;
        Light[] carLights;
        const float DialHeight = 2.302f;
        const float PanelX = 1.755f;

        void Cabin(Transform hall)
        {
            float cabinZ = hall.InverseTransformPoint(session.Opening.CorridorStart.position).z+RiderSetback;
            var car = Group("Lift cabin", hall, new(0, 0, cabinZ));
            freightSteel = Paint(0xffffff, 1.54f);
            freightSteel.name = "МШ 21 • патинированная сталь";
            freightSteel.SetTexture("_BaseMap", Resources.Load<Texture2D>("C07Freight/Foundry"));
            freightSteel.SetTexture("_BumpMap", Resources.Load<Texture2D>("C07Freight/Stamping"));
            freightSteel.SetTexture("_MetallicGlossMap", Resources.Load<Texture2D>("C07Freight/Finish"));
            freightSteel.SetTexture("_EmissionMap", Resources.Load<Texture2D>("C07Freight/Pilot"));
            freightSteel.SetFloat("_Smoothness", .94f);
            freightSteel.EnableKeyword("_METALLICSPECGLOSSMAP");
            freightSteel.EnableKeyword("_NORMALMAP");
            wireGlass = Paint(0x886b4f);
            wireGlass.color = new Color(.31f,.285f,.251f,.16f);
            wireGlass.SetFloat("_Surface",1);
            wireGlass.SetFloat("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            wireGlass.SetFloat("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            wireGlass.SetFloat("_ZWrite",0);
            wireGlass.SetFloat("_Smoothness",.68f);
            wireGlass.SetOverrideTag("RenderType","Transparent");
            wireGlass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            wireGlass.SetShaderPassEnabled("ShadowCaster",false);
            wireGlass.renderQueue=3000;

            var m = new Mould(true);
            Quaternion ceiling = Quaternion.Euler(90, 0, 0);
            Quaternion floor = Quaternion.Euler(-90, 0, 0);
            m.Panel(0, 2.848f, -1.2f, 4.21f, 4.19f, .068f, Iron, 0, ceiling);
            m.Panel(0, 2.518f, .796f, 4.21f, .62f, .06f, Tile);
            m.Panel(0, 2.189f, .774f, 3.137f, .131f, .127f, Iron, .011f);
            m.Panel(0, 2.126f, .824f, 2.81f, .028f, .075f, Dark);
            m.Panel(0, 2.517f, 1.041f, 3.511f, .614f, .087f, Iron);
            m.Panel(0, 2.177f, 1.04f, 3.11f, .154f, .12f, Alloy, .012f);
            m.Panel(0, 2.55f, .934f, 6.014f, .071f, .233f, Iron);
            m.Panel(0, .001f, -1.059f, 4.21f, .021f, 4.35f, Rubber);
            // Individual tread plates keep the same size of the raised diamonds.
            for (int x = 0; x < 6; x++)
            for (int z = 0; z < 6; z++)
                m.Panel((x - 2.5f) * .69f, .012f, (z - 2.5f) * .648f - 1.269f, .69f, .648f, .009f, Grip, 0, floor);
            m.Panel(0, .011f, .738f, 3.095f, .017f, .132f, Alloy);
            for (int i = 0; i < 5; i++)
                m.Panel(0, .011f, .832f + i * .058f, 3.08f, .022f, .05f, Alloy);
            for (int side = -1; side <= 1; side += 2)
            {
                GatePocket(m, side);
                Lamp(m, side, ceiling);
                m.Stud(side*1.487f, 2.19f, .707f, .022f, Alloy, 6);
                m.Panel(.904f*side, 2.79f, -1.19f, .062f, .068f, 3.98f, Iron);
                for (int k=0;k<4;k++)
                {
                    float z = .169f-k*.91f;
                    m.Panel(.532f*side,2.764f,z,.060f,.045f,1.04f,Iron,0,Quaternion.Euler(0,side*39,0));
                    m.Tube(new(.809f*side,2.723f,z+.346f),new(.809f*side,2.749f,z+.346f),.013f,Alloy,6);
                }
            }
            for (int k=0; k<5; k++)
            {
                float z=.648f-k*.91f;
                m.Panel(0,2.773f,z,4.118f,.074f,.068f,Iron);
                for (int side=-1;side<=1;side+=2)
                    m.Tube(new(.904f*side,2.719f,z),new(.904f*side,2.751f,z),.016f,Alloy,6);
            }
            m.Panel(0,2.738f,.174f,.93f,.66f,.065f,Iron,.031f,ceiling);
            m.Panel(0,2.70f,.174f,.834f,.571f,.023f,Dark,.014f,ceiling);
            for (int k=0;k<5;k++)
                m.Panel(0,2.678f,.022f+k*.076f,.69f,.008f,.041f,Jade,0,Quaternion.Euler(-16,0,0));
            foreach(int i in new[]{-1,1})
            foreach(int j in new[]{-1,1})
                m.Tube(new(.44f*i,2.704f,.174f+.289f*j),new(.44f*i,2.692f,.174f+.289f*j),.012f,Alloy,6);
            m.Bake(this, car);

            CarWall(car, -1);
            CarWall(car, 1);
            CarWall(car, 0);
            CartFittings();
            CartContact();
            WarmPool(car, new(-1.125f, 2.42f, -.25f), 1.15f, 4.39f);
            WarmPool(car, new(1.125f, 2.42f, -.25f), 1.15f, 4.39f);
            WarmPool(car, new(0, 1.46f, -1.99f), .81f, 3.74f);
            // Fill on the kick plates, tied to the same supply as the ceiling fixtures.
            WarmPool(car, new(0, .412f, -.34f), .39f, 2.34f);
            carLights = car.GetComponentsInChildren<Light>();
            foreach (var light in carLights) light.color=new Color(1,.883f,.782f);
            Instruments(car);
            Shaft(car);
            LandingCall(car);
        }

        const float CartDeck = .215f;

        void CartFittings()
        {
            // Folded enamel apron, rolled corner lips and a replaceable load mat.
            var m = new Mould(true);
            var up = Quaternion.Euler(-90,0,0);
            m.Panel(0,.173f,0,.86f,.49f,.063f,CartEnamel,.041f,up);
            m.Panel(0,.207f,0,.845f,.477f,.006f,Alloy,.037f,up);
            m.Panel(0,CartDeck-.003f,0,.764f,.458f,.006f,GraphiteRubber,.019f,up);
            m.Panel(0,.142f,0,.816f,.464f,.013f,Iron,.031f,up);
            foreach(int side in new[]{-1,1})
            {
                float z=.151f*side;
                m.Tube(new(-.397f,.18f,z),new(-.397f,.241f,z),.032f,Bronze,12,.026f);
                m.Tube(new(-.397f,.239f,z),new(-.397f,.957f,z),.018f,Alloy,12);
                m.Tube(new(-.397f,.258f,z),new(-.397f,.274f,z),.022f,Iron,12);
                Vector3 Bend(int step)
                {
                    float a=step*Mathf.PI/16;
                    return new(-.397f,.957f+.064f*Mathf.Sin(a),side*(.087f+.064f*Mathf.Cos(a)));
                }
                for(int j=0;j<8;j++) m.Tube(Bend(j),Bend(j+1),.018f,Alloy,12);
                for(int j=-2;j<=2;j++)m.Stud(.186f*j,.174f,.243f*side,.009f,Bronze,8);

                // A swivelling fork straddles each tyre. The pin is behind the pivot.
                foreach(int end in new[]{-1,1})
                {
                    float x=.334f*end;
                    float track=.18f*side;
                    m.Tube(new(x,.115f,track),new(x,.138f,track),.044f,Iron,16);
                    m.Tube(new(x,.118f,track),new(x,.124f,track),.046f,Alloy,16);
                    float axle=x-.02f;
                    m.Tube(new(axle,.077f,track-.022f),new(axle,.077f,track+.022f),.06f,GraphiteRubber,20);
                    for(int s=-1;s<=1;s+=2)
                    {
                        m.Stud(axle,.077f,track+s*.019f,.042f,Iron,20);
                        m.Stud(axle,.077f,track+s*.022f,.032f,Alloy,16);
                        m.Panel(x-.014f,.093f,track+s*.037f,.04f,.075f,.009f,Iron,.013f,Quaternion.Euler(0,0,-19));
                        m.Stud(axle,.077f,track+s*.041f,.014f,Bronze,8);
                        m.Stud(axle,.077f,track+s*.045f,.009f,Iron,6);
                    }
                }
            }
            m.Tube(new(-.397f,1.021f,-.087f),new(-.397f,1.021f,.087f),.018f,Alloy,12);
            m.Tube(new(-.397f,1.021f,-.08f),new(-.397f,1.021f,.08f),.022f,GraphiteRubber,16);
            m.Bake(this, Group("Грузовая платформа",trolley,Vector3.zero));
        }

        Texture2D cartShade;

        void CartContact()
        {
            // One soft contact on the tread for the fixed deck and all four tyres.
            // The case can be picked up, so its silhouette is absent from this mask.
            cartShade = new Texture2D(128, 96, TextureFormat.RGBA32, true)
                { name = "Тень платформы", wrapMode = TextureWrapMode.Clamp };
            for (int j=0; j<96; j++)
            for (int i=0; i<128; i++)
            {
                float x=(i-63.5f)*.010f, z=(j-47.5f)*.010f;
                float dx=(Mathf.Abs(x+.02f)-.334f)/.09f;
                float dz=(Mathf.Abs(z)-.18f)/.069f;
                float tyre = Mathf.SmoothStep(.73f,0,dx*dx+dz*dz);
                float u=x/.615f, v=z/.433f;
                float deck = Mathf.SmoothStep(.49f,0,u*u*u*u+v*v*v*v);
                cartShade.SetPixel(i,j,new Color(1,1,1,deck+(1-deck)*tyre));
            }
            cartShade.Apply(true,true);
            var shadow = new Material(wireGlass) { name = cartShade.name, color = new Color(.04f,.026f,.019f,1) };
            shadow.SetFloat("_Smoothness",0);
            shadow.SetTexture("_BaseMap",cartShade);
            shadow.renderQueue = 2980;
            palette.Add(shadow);
            var contact = Group("Контакт колёс",trolley,new(0,.018f,0));
            contact.localRotation = Quaternion.Euler(90,0,0);
            contact.localScale = new(1.28f,.96f,1);
            contact.gameObject.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = contact.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=shadow;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void LandingCall(Transform car)
        {
            // The return projects clear of the hall lining. Both call buttons
            // and indicators face the viewer in their respective spaces.
            var front=Group("Площадка 001 • вызов",car,new(0,0,1.085f));
            front.localRotation=Quaternion.Euler(0,180,0);
            var m=new Mould(true);
            m.Panel(0,2.446f,-.028f,3.39f,.454f,.064f,Jade,.031f);
            m.Panel(0,2.658f,-.066f,3.423f,.058f,.054f,Alloy,.009f);
            m.Panel(0,2.179f,-.042f,3.399f,.13f,.077f,Iron,.014f);
            m.Panel(0,2.204f,-.086f,2.708f,.019f,.016f,Alloy);
            for(int i=-1;i<=1;i+=2)
            {
                m.Panel(i*1.57f,1.121f,-.005f,.235f,2.235f,.067f,Jade);
                m.Panel(i*1.694f,1.342f,-.014f,.043f,2.679f,.082f,Alloy);
                m.Panel(i*1.464f,1.058f,-.053f,.103f,2.116f,.076f,Iron,.008f);
                m.Panel(i*1.466f,1.052f,-.093f,.024f,2.085f,.014f,Alloy);
                m.Panel(i*1.558f,.135f,-.068f,.294f,.261f,.112f,Iron,.019f);
                m.Panel(i*1.57f,.165f,-.125f,.189f,.021f,.014f,Ochre);
                for(int k=0;k<6;k++)
                {
                    m.Stud(i*1.693f,.156f+k*.485f,-.056f,.014f,Iron,6);
                    m.Stud(i*1.428f,.276f+k*.369f,-.095f,.012f,Alloy,6);
                }
                for(int j=0;j<5;j++)
                {
                    m.Panel(i*.982f,2.376f+j*.044f,-.065f,1.013f,.037f,.015f,Dark,.008f);
                    m.Panel(i*.982f,2.386f+j*.044f,-.081f,1.033f,.021f,.033f,Iron,.005f,Quaternion.Euler(-15,0,0));
                }
                foreach(float x in new[]{.408f,1.619f})
                foreach(float y in new[]{2.286f,2.568f}) m.Stud(x*i,y,-.065f,.015f,Alloy,6);
            }
            const float h=2.318f;
            m.Dial(h,-.076f,.322f,Iron);
            m.Dial(h,-.095f,.307f,Bronze);
            m.Dial(h,-.114f,.291f,GaugeFace);
            m.Panel(0,h-.036f,-.103f,.677f,.083f,.081f,Iron,.009f);
            m.Tube(new(0,h,-.144f),new(-.264f,h+.016f,-.144f),.013f,Cord,10,.003f);
            m.Stud(0,h,-.157f,.026f,Bronze,16);
            m.Panel(0,2.237f,-.114f,.168f,.086f,.077f,Alloy,.009f);
            for(int i=0;i<3;i++)
                m.Panel((i-1)*.049f,2.238f,-.154f,.045f,.061f,.009f,(Coat)((int)DrumFace+(i==2?1:0)));
            const float callX=1.595f;
            m.Panel(callX,1.274f,-.059f,.161f,.334f,.061f,Iron,.014f);
            m.Panel(callX,1.274f,-.093f,.137f,.304f,.017f,Alloy,.011f);
            m.Stud(callX,1.245f,-.109f,.061f,Dark,28);
            m.Stud(callX,1.245f,-.118f,.051f,Honey,28);
            m.Stud(callX,1.245f,-.129f,.042f,Alloy,28);
            for(int i=-1;i<=1;i+=2)
            {
                m.Panel(callX+i*.014f,1.353f,-.106f,.046f,.011f,.01f,Honey,0,Quaternion.Euler(0,0,-40*i));
                m.Stud(callX,1.274f+i*.134f,-.102f,.006f,Dark,6);
            }
            // Recessed landing lights remain visible below the call station.
            for (int s=-1; s<=1; s+=2)
            {
                float x=s*1.563f;
                m.Panel(x,.181f,-.133f,.178f,.226f,.055f,Iron,.022f);
                m.Panel(x,.181f,-.164f,.137f,.19f,.028f,Bronze,.035f);
                m.Panel(x,.181f,-.182f,.11f,.164f,.038f,Honey,.033f);
                foreach(int i in new[]{-1,1})
                {
                    m.Panel(x+i*.032f,.181f,-.205f,.008f,.177f,.012f,Iron);
                    m.Panel(x,.181f+i*.042f,-.205f,.13f,.008f,.012f,Iron);
                }
                // Light on the landing is confined to the hall in ServiceHall.shader.
                // A point light here would illuminate the car through closed doors.
            }
            m.Bake(this,front);
            var spill=Group("Свет на портале",front,new(.42f,2.356f,-.876f)).gameObject.AddComponent<Light>();
            spill.type=LightType.Point;
            spill.color=new(1f,.881f,.734f);
            spill.range=2.76f;
            spill.intensity=.72f;
        }

        // Light concrete liners are captured between the steel corner posts. The
        // graphite rub rail wraps the three walls and returns onto the door pockets.
        static void RubRail(Mould m, float x, float z, float length)
        {
            m.Panel(x,.835f,z,length,.228f,.046f,Iron,.013f);
            m.Panel(x,.835f,z-.052f,length-.012f,.201f,.09f,GraphiteRubber,.023f);
            m.Panel(x,.924f,z-.094f,length-.048f,.008f,.012f,StoneB,.003f);
            m.Panel(x,.823f,z-.097f,length-.054f,.011f,.005f,Rubber,.004f);
            int count = Mathf.Max(2, Mathf.CeilToInt(length/.78f));
            for(int k=0;k<count;k++)
            {
                float screw = x + (length-.162f) * (k/(float)(count-1)-.5f);
                m.Stud(screw,.852f,z-.091f,.025f,Dark,16);
                m.Stud(screw,.852f,z-.096f,.014f,Alloy,6);
            }
        }

        void CarWall(Transform car, int side)
        {
            var wall = Group(side == 0 ? "Спинка" : "Борт", car,
                new(2.05f * side, 0, side == 0 ? -3.2f : -1.20f));
            wall.localRotation = Quaternion.Euler(0, side == 0 ? 180 : side * 90, 0);
            float w = side == 0 ? 4.10f : 4.02f;
            var m = new Mould(true);
            m.Panel(0,1.41f,.023f,w,2.9f,.048f,Dark);
            // Two courses, aligned with the door head and trolley buffer.
            for(int i=0;i<3;i++)
            {
                float cx=(i-1)*w/3;
                for(int row=0;row<2;row++)
                {
                    var mix=(Coat)((int)StoneC+(i+row+side+1)%4);
                    m.Panel(cx,row==0?1.077f:2.444f,-.014f,w/3-.004f,row==0?1.987f:.738f,.027f,mix);
                }
                foreach(int s in new[]{-1,1})
                {
                    float seam = cx+s*(w/6-.04f);
                    foreach(float y in new[]{.238f,1.995f,2.145f,2.608f})
                        m.Stud(seam,y,-.029f,.009f,Iron,6);
                }
            }
            m.Panel(0,.105f,-.052f,w,.192f,.066f,Iron);
            m.Panel(0,.194f,-.084f,w,.016f,.012f,Alloy);
            m.Panel(0,2.706f,-.059f,w,.132f,.114f,Iron);
            for(int j=-1;j<=1;j+=2)
            {
                float end=j*(w*.5f-.056f);
                m.Panel(end,1.398f,-.064f,.111f,2.765f,.091f,Iron,.008f);
                for(int k=0;k<6;k++)
                    m.Stud(end,.137f+k*.502f,-.109f,.014f,Alloy,6);
            }
            for(int i=-2;i<=2;i++)
            {
                m.Stud(.801f*i,.101f,-.085f,.014f,Alloy,6);
                m.Stud(.801f*i,2.709f,-.116f,.013f,Alloy,6);
            }
            RubRail(m,0,-.05f,w-.226f);
            if(side==1)
            {
                const float cx=-1.286f;
                m.Panel(cx,1.493f,-.044f,.458f,.619f,.042f,Iron,.018f);
                m.Panel(cx,1.493f,-.066f,.42f,.582f,.018f,Jade,.012f);
                foreach (int x in new[]{-1,1})
                foreach (int y in new[]{-1,1})
                    m.Stud(cx+x*.164f,1.493f+y*.249f,-.078f,.014f,Alloy,6);
            }
            m.Bake(this, wall);
        }

        static void Lamp(Mould m, int side, Quaternion ceiling)
        {
            float x = side*1.389f;
            const float z=.059f;
            m.Panel(x,2.777f,z,.972f,.43f,.087f,Iron,.194f,ceiling);
            m.Panel(x,2.729f,z,.925f,.392f,.042f,Bronze,.186f,ceiling);
            m.Panel(x,2.705f,z,.87f,.332f,.067f,Bulb,.161f,ceiling);
            for (int k=-3; k<=3; k++)
            {
                float rail=x+k*.112f;
                float reach=Mathf.Abs(k)==3 ? .135f : .175f;
                m.Tube(new(rail,2.641f,z-reach+.039f),new(rail,2.641f,z+reach-.039f),.008f,Iron);
                foreach (int s in new[]{-1,1})
                {
                    var bend = new Vector3(rail,2.674f,z+s*reach);
                    m.Tube(new(rail,2.641f,z+s*(reach-.039f)),bend,.008f,Iron);
                    m.Tube(bend,new(rail,2.732f,z+s*reach),.008f,Iron);
                }
            }
            for(int i=-1;i<=1;i++)
            {
                float reach=i==0?.433f:.405f;
                m.Tube(new(x-reach,2.644f,z+i*.092f),new(x+reach,2.644f,z+i*.092f),.007f,Iron);
                foreach(int s in new[]{-1,1})
                    m.Tube(new(x+s*reach,2.644f,z+i*.092f),new(x+s*(reach+.018f),2.738f,z+i*.092f),.007f,Iron);
            }
        }

        static void GatePocket(Mould m, int side)
        {
            // Leaves slide into the wall beyond the inner liner. The outer jamb
            // covers the slot at the corridor side even when viewed obliquely.
            m.Panel(side*2.194f,1.41f,.816f,1.59f,2.82f,.042f,TileB);
            m.Panel(side*2.194f,1.41f,1.039f,1.59f,2.82f,.048f,Iron);
            m.Panel(side*2.969f,1.214f,.924f,.045f,2.43f,.231f,Iron);
            m.Panel(side*2.194f,.007f,.924f,1.59f,.022f,.227f,Iron);
            m.Panel(side*1.473f,1.073f,.777f,.151f,2.145f,.097f,Iron,.01f);
            m.Panel(side*1.473f,1.073f,1.056f,.151f,2.145f,.091f,Alloy,.01f);
            m.Panel(side*(GateJamb+.022f),1.069f,.817f,.044f,2.138f,.048f,Dark);
            m.Panel(side*(GateJamb+.022f),1.069f,1.037f,.044f,2.138f,.063f,Iron);
            // Two seals leave a continuous slot for the glazing frames and kick plates.
            m.Panel(side*1.405f,1.215f,.862f,.025f,2.43f,.066f,Dark);
            m.Panel(side*1.405f,1.215f,1.029f,.025f,2.43f,.018f,Dark);
            m.Panel(side*1.795f,.107f,.766f,.501f,.196f,.068f,Iron);
            RubRail(m,side*1.775f,.775f,.449f);
            for(int k=0;k<4;k++)
            {
                m.Stud(side*1.473f,.064f+k*.66f,.727f,.016f,Alloy,6);
                m.Stud(side*1.473f,.064f+k*.66f,1.101f,.016f,Iron,6);
            }
        }

        void Gate(Transform leaf, int side)
        {
            var m = new Mould(true);
            // One vertical light per leaf. The outer edge of the leaf tucks
            // behind the jamb, keeping both kick plates centred in the opening.
            const float radius=.122f, low=-.758f, high=.694f;
            float x = -.345f*side;
            float l=x-radius, r=x+radius;
            m.Panel((l-LeafHalf)/2,0,0,l+LeafHalf,2.382f,.058f,Jade);
            m.Panel((r+LeafHalf)/2,0,0,LeafHalf-r,2.382f,.058f,Jade);
            m.Panel(x,(low-1.191f)/2,0,2*radius,1.191f+low,.058f,Jade);
            m.Panel(x,(high+1.191f)/2,0,2*radius,1.191f-high,.058f,Jade);
            m.Panel(-side*LeafHalf,0,0,.007f,2.383f,.065f,Rubber);
            const float cy=(low+high)/2, half=(high-low)/2, curve=.069f;
            for (int sign=-1;sign<=1;sign+=2)
            {
                float z=.033f*sign;
                m.WindowRim(x,cy,radius,half,curve,sign);
                m.Panel(-side*.049f,-1.019f,z,1.305f,.226f,.01f,Dark,.014f);
                m.Panel(-side*.049f,-1.019f,z*1.30f,1.29f,.212f,.014f,Alloy,.013f);
                for(int j=-1;j<=1;j+=2)
                {
                    m.Panel(-side*.049f+j*.661f,-.08f,z,.012f,2.068f,.009f,Iron);
                    m.Panel(-side*.049f,j*1.035f-.08f,z,1.328f,.014f,.009f,Iron);
                    for(int k=-1;k<=1;k+=2)
                    {
                        m.Stud(x+j*(radius+.005f),k*.604f+cy,z*1.17f,.006f,Iron,6);
                        m.Stud(-side*.049f+j*.598f,-1.019f+k*.069f,z*1.38f,.012f,Iron,8);
                    }
                }
            }
            for(int j=-1;j<=1;j+=2)
            for(float mid=low-radius;mid<=high+radius;mid+=.062f)
            {
                float a=Mathf.Max(-radius,low-mid), b=Mathf.Min(radius,high-mid);
                if(b-a>.001f)
                    m.Tube(new(x+j*a,mid+a,-.015f),new(x+j*b,mid+b,-.015f),.0014f,Iron,4);
            }
            m.Bake(this,leaf);
            var pane=Group("Армированное стекло",leaf,Vector3.zero);
            var glass = new Mould(true);
            glass.Panel(x,cy,0,2*radius+.002f,2*half+.001f,.009f,Iron,.016f);
            glass.Bake(this,pane);
            var renderer=pane.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=wireGlass;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
