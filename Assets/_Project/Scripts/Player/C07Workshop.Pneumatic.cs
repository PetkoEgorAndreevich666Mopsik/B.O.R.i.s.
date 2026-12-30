using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        const float MailZ = -4.65f, PipeX = -4.967f;
        static readonly Vector3 Trunnion = new(-4.797f, 1.069f, MailZ);
        static readonly Vector3 Bleed = new(-4.901f, 1.647f, MailZ-.269f);
        Transform cradle, mailDock, pressureArm, postSeat, postPiston;
        Material postLens;
        Light postLight;
        AudioSource air;
        AudioClip approach, hiss;
        Transform[] mist;
        Material mistFilm;
        float ventTime = -1;

        void BuildPost()
        {
            var bronze = Paint("Почта • оловянная бронза",0xa27c5b,.58f,.49f);
            var casting = Paint("Почта • литой корпус",0x635e5b,.34f,.42f);
            casting.SetTexture("_BaseMap",Resources.Load<Texture2D>("C07Console/Enamel"));
            var edge = Paint("Почта • обкатанный бурт",0xa7a19a,.56f,.54f);
            PostCabinet(casting,edge,bronze);
            PostLine(casting,edge,bronze);
            PostBasket(casting,edge,bronze);
            PostIndicator(casting,edge,bronze);
            PostShelf();
        }

        void PostBasket(Material casting, Material edge, Material bronze)
        {
            cradle = IntakeNode("Откидная колыбель",Trunnion);
            Vector3 centre = new(0,.269f,0);
            void Frame(Material m, params (float,float)[] rows) =>
                PostProfile(m,centre,Quaternion.identity,new(.26f,.124f),false,false,rows);

            Frame(casting,(-.03f,.072f),(.019f,.072f),(.027f,.07f));
            Frame(edge,(.027f,.07f),(.031f,.067f),(.033f,.063f));
            Frame(casting,(.033f,.063f),(.033f,.047f),(.031f,.043f),(.025f,.041f));
            Frame(shadow,(.025f,.041f),(.023f,.04f),(.023f,.036f));
            Frame(bronze,(.023f,.036f),(.025f,.034f),(.025f,.031f),(.023f,.029f));
            Frame(shadow,(.023f,.029f),(-.026f,.029f),(-.03f,.032f),(-.03f,.072f));

            // Keep the label clear behind the flat centre. The radiused
            // shoulder catches the window, including at grazing angles.
            var pane = new Material(glass){ name = "Почта • гнутое стекло" };
            owned.Add(pane);
            pane.color = new Color(.31f,.36f,.38f,.10f);
            pane.SetFloat("_Smoothness",.91f);
            pane.SetFloat("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.One);
            pane.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            PostProfile(pane,centre,Quaternion.identity,new(.26f,.124f),true,false,
                (-.015f,.031f),(.002f,.028f),(.01f,.025f),(.015f,.019f),(.017f,.01f),(.018f,.004f));

            // Roll a U-shaped liner around the delivery axis. Its open top
            // never intrudes into the throat, even at the peak of the tilt.
            Vector3 Liner(int i,float y,float radius)
            {
                float theta = i*Mathf.PI/32;
                return new(-.17f-radius*Mathf.Sin(theta),y,radius*Mathf.Cos(theta));
            }
            for(int i=0;i<32;i++)
            {
                Part(graphite).Quad(Liner(i,.008f,.129f),Liner(i+1,.008f,.129f),
                    Liner(i+1,.541f,.129f),Liner(i,.541f,.129f));
                Part(iron).Quad(Liner(i,.008f,.137f),Liner(i,.541f,.137f),
                    Liner(i+1,.541f,.137f),Liner(i+1,.008f,.137f));
                Part(edge).Quad(Liner(i,.541f,.137f),Liner(i,.541f,.129f),
                    Liner(i+1,.541f,.129f),Liner(i+1,.541f,.137f));
            }
            for(int s=-1; s<=1; s+=2)
            {
                Fillet(casting,new(-.156f,.265f,s*.174f),new(.278f,.549f,.039f),.016f);
                Fillet(shadow,new(-.143f,.272f,s*.143f),new(.159f,.522f,.041f),.018f);
                Fillet(iron,new(-.216f,.256f,s*.142f),new(.067f,.492f,.032f),.01f);
                // Arc slot in the outside cheek and rubbed lip around it.
                Vector3 Slot(int i,float r,float z)
                {
                    float theta = (i-8)*.044f;
                    return new(.317f-r*Mathf.Cos(theta),.272f+r*Mathf.Sin(theta),s*z);
                }
                for(int i=0;i<16;i++)
                {
                    int a=s>0?i:i+1, b=s>0?i+1:i;
                    Part(edge).Quad(Slot(a,.441f,.194f),Slot(a,.415f,.194f),
                        Slot(b,.415f,.194f),Slot(b,.441f,.194f));
                    Part(shadow).Quad(Slot(a,.439f,.195f),Slot(a,.417f,.195f),
                        Slot(b,.417f,.195f),Slot(b,.439f,.195f));
                }
                foreach(int end in new[]{0,16})
                    Tube(shadow,Slot(end,.428f,.194f),Slot(end,.428f,.195f),.011f,16);
            }
            Fillet(iron,new(-.164f,-.009f,0),new(.296f,.031f,.34f),.012f);
            Fillet(shadow,new(.033f,-.04f,0),new(.007f,.014f,.194f),.004f);
            Flush(cradle);

            postSeat = new GameObject("Амортизатор приёмника").transform;
            postSeat.SetParent(cradle,false);
            PostTurn(iron,Vector3.zero,Vector3.up,false,(-.035f,.087f),(-.028f,.103f),(-.023f,.104f));
            PostTurn(shadow,Vector3.zero,Vector3.up,true,(-.023f,.104f),(-.019f,.107f),
                (-.008f,.107f),(-.002f,.104f),(0,.099f),(0,.091f));
            Flush(postSeat);
            postPiston = new GameObject("Шток подачи").transform;
            postPiston.SetParent(cradle,false);
            postPiston.localPosition = new(-.17f,.006f,0);
            PostTurn(edge,Vector3.zero,Vector3.up,false,(0,.047f),(1,.047f));
            Flush(postPiston);
        }

        void PostIndicator(Material casting, Material edge, Material bronze)
        {
            // The amber fluted lens stays with the fixed lintel.
            postLens = Paint("Янтарный индикатор",0xec8024,.19f,.54f,.04f);
            var telltale = IntakeNode("Капсула в линии",new(-4.814f,1.706f,MailZ));
            void Rim(Material m,bool fill,params (float,float)[] rows) =>
                PostProfile(m,Vector3.zero,Quaternion.identity,new(.001f,.067f),fill,false,rows);
            Rim(casting,false,(-.017f,.027f),(.037f,.027f),(.043f,.026f));
            Rim(edge,false,(.043f,.026f),(.046f,.023f),(.046f,.021f));
            Rim(bronze,false,(.046f,.021f),(.046f,.018f),(.044f,.016f));
            Rim(shadow,true,(.044f,.016f),(.039f,.016f));
            Rim(postLens,true,(.039f,.013f),(.045f,.011f),(.048f,.006f));
            for(int i=-4;i<=4;i++)
                Tube(bronze,new(.046f,-.011f,i*.015f),new(.046f,.011f,i*.015f),.0009f,6);
            Flush(telltale);

            var downlight = new GameObject("Подсветка капсулы").transform;
            downlight.SetParent(cradle,false);
            downlight.SetLocalPositionAndRotation(new(-.011f,.549f,0),
                Quaternion.LookRotation(new(-.48f,-1,0), Vector3.forward));
            postLight = downlight.gameObject.AddComponent<Light>();
            postLight.type=LightType.Spot;
            postLight.spotAngle=54f;
            postLight.innerSpotAngle=30f;
            postLight.color=new(1,.573f,.192f);
            postLight.range=.57f;
            postLight.intensity=.052f;
            postLight.enabled=false;
            var returnLight=IntakeNode("Свет пульта",new(-4.32f,1.91f,MailZ-.274f)).gameObject.AddComponent<Light>();
            returnLight.type=LightType.Point;
            returnLight.color=new Color(1,.867f,.714f);
            returnLight.intensity=.23f;
            returnLight.range=1.63f;
        }

        void PostShelf()
        {
            // The return column starts at world X 6.570. Leave a 12 mm
            // reveal and support all 728 mm of the open carrier.
            const float centre = -5.389f;
            var top = new Vector3(-4.979f,.95f,centre);
            var size = new Vector3(.598f,.047f,.838f);
            var wood=Resources.Load<Material>("C07Surfaces/Oak");
            Fillet(wood,top,size,.009f);
            Block("Полка пневмопочты",top,size);
            Fillet(shadow,new(-4.946f,.979f,centre),new(.433f,.013f,.782f),.005f);
            // Leave the middle of the rubber mat at the height of the two
            // carrier seals. Outer ribs catch loose parts beside the drawer.
            for(int s=-1;s<=1;s+=2)
            {
                for(int j=0;j<4;j++)
                {
                    float x=-4.946f+s*(.154f+.014f*j);
                    Fillet(shadow,new(x,.986f,centre),new(.008f,.004f,.760f),.002f);
                }
                float edge = centre+s*.339f;
                Fillet(graphite,new(-4.986f,.914f,edge),new(.587f,.031f,.041f),.004f);
                Fillet(iron,new(-5.26f,.751f,edge),new(.080f,.345f,.044f),.004f);
                Fillet(iron,new(-5.043f,.765f,edge),new(.516f,.026f,.031f),.005f,Quaternion.Euler(0,0,35));
                PostRivet(new(-5.22f,.614f,edge),Vector3.right,.012f);
                Fillet(iron,new(-4.68f,.95f,edge),new(.012f,.046f,.066f),.005f);
                PostRivet(new(-4.674f,.95f,edge),Vector3.right,.009f);
            }
            Flush(IntakeNode("Полка для распаковки",Vector3.zero));
        }

        void InstallMail()
        {
            mailDock=intake.Find("Пневмопочта • приём");
            mailDock.SetParent(cradle,false);
            mailDock.localRotation=Quaternion.identity;
            PositionSeat(0);
            MakeBleedValve();
        }
    }
}
