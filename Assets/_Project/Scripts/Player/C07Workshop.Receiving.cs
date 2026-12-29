using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        const float Centre = -1.55f;

        // The model is authored along X with Z across the doors. Mount the
        // entire assembly on the actual service opening, including its triggers.
        Transform intake;
        Transform IntakeNode(string title, Vector3 point)
        {
            var part = new GameObject(title).transform;
            part.SetParent(intake, false);
            part.localPosition = point;
            return part;
        }

        void Receiving()
        {
            var bay = window.transform;
            intake = Node("Приёмная • C", bay.position);
            intake.rotation = bay.rotation * Quaternion.Euler(0, -90, 0);
            intake.position -= intake.TransformVector(new Vector3(-5.3f, 0, Centre));
            int fogLayer = 0;
            var haze = new MaterialPropertyBlock();
            foreach (Transform t in bay)
            {
                switch (t.name)
                {
                    case "TerminalHousing": case "WindowDisplay": case "Terminal supply":
                    case "RobotPlatform": case "OutsideArrival": case "WindowPlacementHint":
                    case "SendRobotButton": case "SendRobotLabel": case "WindowIndicator":
                    case "RobotSpeech": break;
                    case "BeltSlat":
                        t.GetComponent<Renderer>().sharedMaterial = iron;
                        break;
                    case "Dispatch tunnel":
                        foreach (Transform child in t)
                        {
                            if (child.name == "Vapor")
                            {
                                float distance = 1.06f+.59f*fogLayer++;
                                child.localPosition = new(0,1.26f,-distance);
                                child.localScale = new(1.83f,2.4f,1);
                                haze.SetFloat("_Run", distance);
                                child.GetComponent<Renderer>().SetPropertyBlock(haze);
                            }
                            else if (child.name != "Practical") child.gameObject.SetActive(false);
                        }
                        break;
                    default:
                        foreach (var c in t.GetComponentsInChildren<Collider>()) c.enabled = false;
                        foreach (var r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;
                        if (t.name == "WindowTitle") t.gameObject.SetActive(false);
                        break;
                }
            }

            // Keep the factory boundary closed to the player even during transit.
            Block("Граница линии",new(-5.37f,1.24f,Centre),new(.095f,2.48f,2));
            Tunnel();
            Portal();
            Desk();
            Receiver();
            left = Leaf(-1);
            right = Leaf(1);
            var post = IntakeNode("Пневмопочта • приём",new(-4.916f,1.067f,-4.65f));
            post.localRotation = Quaternion.Euler(0,-90,0);
            window.Dock(post);
        }

        void Block(string title, Vector3 centre, Vector3 size)
        {
            IntakeNode(title,centre).gameObject.AddComponent<BoxCollider>().size = size;
        }

        // Bent channel, with a separate radiused lip catching the practicals.
        // Local X points out of the tunnel and local Z runs along the header.
        void TunnelRib(Material finish, float depth, float width, float x, int side, float inner)
        {
            const float turn = .59f, shoulder = 2.084f;
            float radius = inner-turn;
            float bottom = .048f;
            var s = Part(finish);
            Vector3 Corner(float angle, float r) =>
                new(x, shoulder + Mathf.Sin(angle)*r, Centre + side*(turn + Mathf.Cos(angle)*r));
            Vector3 edge = Vector3.left * (side * depth*.5f);
            void Channel(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                s.Quad(a-edge,a+edge,c+edge,c-edge);
                s.Quad(d-edge,d+edge,b+edge,b-edge);
                s.Quad(a+edge,b+edge,d+edge,c+edge);
                s.Quad(b-edge,a-edge,c-edge,d-edge);
            }
            var p = Corner(0,radius);
            var q = Corner(0,radius+width);
            Channel(p-Vector3.up*(shoulder-bottom), q-Vector3.up*(shoulder-bottom), p, q);
            for (int k=1; k<=10; k++)
            {
                float angle = k*Mathf.PI/20;
                var next = Corner(angle,radius);
                var rim = Corner(angle,radius+width);
                Channel(p,q,next,rim);
                p = next;
                q = rim;
            }
            Channel(p,q,p-Vector3.forward*(side*turn),q-Vector3.forward*(side*turn));
        }

        Material amberScatter;
        void LightPool(Vector3 p, Vector3 across, Vector3 up)
        {
            if (!amberScatter)
            {
                amberScatter = new Material(Resources.Load<Shader>("C07Intake/AmberScatter"));
                owned.Add(amberScatter);
            }
            var film = Part(amberScatter);
            film.Quad(p-across-up,p+across-up,p+across+up,p-across+up);
            int n=film.uv.Count;
            film.uv[n-3]=Vector2.right;
            film.uv[n-2]=Vector2.one;
            film.uv[n-1]=Vector2.up;
        }

        void Tunnel()
        {
            var fog = Paint("Рассеянный свет в глубине",0x445560,.04f,.13f,.28f);
            var lens = Paint("Смотровые огни линии",0xff8b2f,.05f,.27f,1.67f);
            var track = Paint("Дорожка тележки",0x948572,.48f,.51f,.058f);
            var web = Paint("Воронёная сталь тоннеля",0x403e3c,.24f,.36f,.14f);
            var lip = Paint("Кромки шпангоутов",0x776a5c,.38f,.48f,.25f);
            Box(fog,new(-14.1f,1.25f,Centre),new(.12f,2.67f,2.25f));
            Box(graphite,new(-9.65f,2.58f,Centre),new(8.8f,.16f,2.16f));
            Box(shadow,new(-9.65f,-.072f,Centre),new(8.8f,.106f,2.16f));
            for (int side=-1;side<=1;side+=2)
            {
                float z = Centre+side*.99f;
                Box(web,new(-9.65f,1.25f,z),new(8.8f,2.5f,.104f));
                Box(graphite,new(-9.65f,.03f,Centre+side*.889f),new(8.8f,.062f,.128f));
                Box(track,new(-9.65f,.066f,Centre+side*.852f),new(8.8f,.013f,.036f));
                Box(yellow,new(-9.65f,.064f,Centre+side*.90f),new(8.8f,.006f,.031f));
                Tube(iron,new(-5.4f,.826f,Centre+side*.812f),new(-14,.826f,Centre+side*.812f),.022f);
                for(int i=0;i<3;i++)
                    Tube(graphite,new(-5.4f,.212f+.079f*i,z-side*.07f),new(-14,.212f+.079f*i,z-side*.07f),.028f);
                for(int i=0;i<9;i++)
                {
                    float x=-5.96f-.965f*i;
                    TunnelRib(web,.111f,.085f,x,side,.853f);
                    TunnelRib(lip,.014f,.017f,x+.055f,side,.844f);
                    Box(iron,new(x,.798f,Centre+side*.853f),new(.062f,.062f,.117f));
                    if(i%2==1)continue;
                    var pivot=new Vector3(x,1.995f,Centre+side*.832f);
                    var tilt=Quaternion.Euler(0,side*39f,0);
                    Vector3 Local(float u, float v, float w=0) => pivot + tilt * new Vector3(u,v,w);
                    Fillet(graphite,Local(0,0),new(.09f,.137f,.259f),.017f,tilt);
                    Fillet(lip,Local(.045f,0),new(.04f,.116f,.232f),.014f,tilt);
                    Fillet(lens,Local(.067f,0),new(.022f,.079f,.191f),.010f,tilt);
                    for(int b=-1;b<=1;b++)
                        Box(iron,Local(.08f,0,b*.054f),new(.008f,.096f,.007f),tilt);
                    Box(iron,Local(.08f,0),new(.009f,.005f,.201f),tilt);
                    LightPool(Local(.087f,0),tilt*Vector3.forward*.369f,Vector3.up*.25f);
                }
            }
            // Slats driven by ServiceWindow end 6 m behind the sill.
            for(int i=0;i<27;i++)
                Box(web,new(-11.35f-i*.1f,-.011f,Centre),new(.083f,.021f,1.64f));
            Flush(IntakeNode("Транспортная линия",Vector3.zero));
        }

        Material doorGlass;
        Transform Leaf(int side)
        {
            // The leading edge is a slim pair of gaskets. The heavy upright
            // stays in the pocket. The moving leaf is entirely behind the reveal.
            if(!doorGlass)
            {
                doorGlass = new Material(glass){name="Закалённое стекло ворот"};
                owned.Add(doorGlass);
                doorGlass.color = new Color(.31f,.39f,.42f,.113f);
                doorGlass.SetFloat("_Metallic",.02f);
                doorGlass.SetFloat("_Smoothness",.58f);
            }
            float z=Centre+side*.5f;
            Box(doorGlass,new(-5.348f,1.248f,z),new(.012f,2.391f,.985f));
            Box(shadow,new(-5.347f,1.25f,Centre+side*.006f),new(.034f,2.45f,.0115f));
            Box(iron,new(-5.331f,1.25f,Centre+side*.011f),new(.009f,2.446f,.006f));
            Fillet(graphite,new(-5.347f,1.25f,z+side*.475f),new(.074f,2.474f,.054f),.009f);
            foreach(float y in new[]{.049f,2.449f})
            {
                Fillet(iron,new(-5.343f,y,z),new(.068f,.079f,.997f),.006f);
                Box(graphite,new(-5.306f,y,z),new(.009f,.041f,.978f));
                foreach(int edge in new[]{-1,1}) Bolt(new(-5.301f,y,z+edge*.408f),.008f);
            }
            var door=IntakeNode(side<0 ? "Левая створка" : "Правая створка",Vector3.zero);
            Flush(door);
            return door;
        }

        void GuardLight()
        {
            var circuit=room.Find("Intake light");
            var model=Resources.Load<GameObject>("C07Intake/Bulkhead");
            if(!model) return;
            room.Find("Intake canopy").gameObject.SetActive(false);
            circuit.GetComponent<Renderer>().enabled=false;
            var housing=IntakeNode("Фонарь над въездом",new(-5.136f,3.058f,Centre));
            var amber=Paint("Опаловое стекло • линия",0xff9733,.05f,.26f,1.34f);
            var darkGlass=Paint("Остывший фонарь",0x887560,.1f,.27f);
            foreach(var part in model.GetComponentsInChildren<MeshFilter>())
            {
                var go=new GameObject(part.name,typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(housing,false);
                go.GetComponent<MeshFilter>().sharedMesh=part.sharedMesh;
                var surface=go.GetComponent<MeshRenderer>();
                surface.sharedMaterial=part.name switch
                {
                    "bolt"=>steel, "cage"=>iron, "reflector"=>iron,
                    "lens"=>darkGlass, _=>graphite
                };
                if(part.name!="lens") continue;
                // Keep the unlit opal diffuser visible with the circuit off.
                var live=new GameObject("Индикатор освещения",typeof(MeshFilter),typeof(MeshRenderer));
                live.transform.SetParent(housing,false);
                live.transform.localPosition=new(.001f,0,0);
                live.GetComponent<MeshFilter>().sharedMesh=part.sharedMesh;
                live.GetComponent<MeshRenderer>().sharedMaterial=amber;
                live.transform.SetParent(circuit,true);
            }
            LightPool(new(.183f,0,0),Vector3.forward*.588f,Vector3.up*.266f);
            var glow = IntakeNode("Свет вокруг плафона",housing.localPosition);
            Flush(glow);
            glow.SetParent(circuit,true);
        }

        void Feed(int side, float drop, float y)
        {
            // Compression nuts, flexible ninety-degree elbow and wall saddles.
            const float x=-5.095f, h=3.058f, r=.104f;
            float start=Centre+side*.338f, bend=drop-side*r;
            Tube(graphite,new(x,h,start),new(x,h,bend),.028f,16);
            var p=new Vector3(x,h,bend);
            for(int i=1;i<=9;i++)
            {
                float t=i*Mathf.PI/18;
                var q=new Vector3(x,h-r+r*Mathf.Cos(t),bend+side*r*Mathf.Sin(t));
                Tube(graphite,p,q,.028f,12,-1,false);
                p=q;
            }
            Tube(graphite,p,new(x,y,drop),.028f,16);
            foreach (float z in new[]{Centre+side*.512f,Centre+side*1.142f})
            {
                Box(graphite,new(x-.103f,h,z),new(.189f,.129f,.058f));
                Tube(iron,new(x,h,z-.023f),new(x,h,z+.023f),.036f,16);
                Bolt(new(x-.012f,h+.047f,z),.009f);
            }
            Tube(steel,new(x,h,bend-side*.01f),new(x,h,bend-side*.046f),.036f,12);
            Tube(iron,new(x,h-r-.006f,drop),new(x,h-r-.043f,drop),.037f,16);
            Tube(iron,new(x,y+.076f,drop),new(x,y,drop),.039f,8);
            for(float t=y+.27f;t<h-r-.07f;t+=.71f)
            {
                Box(graphite,new(x-.103f,t,drop),new(.187f,.04f,.119f));
                Tube(iron,new(x,t-.016f,drop),new(x,t+.016f,drop),.034f);
                Bolt(new(x-.01f,t,drop+.045f),.01f);
            }
        }

        void Portal()
        {
            GateDrive();
            GuardLight();
            Feed(-1,-3.28f,2.315f);
            Feed(1,.43f,.93f);
            Box(shadow,new(-5.1f,2.478f,Centre),new(.28f,.029f,2.05f));
            for(int side=-1;side<=1;side+=2)
            {
                float z=Centre+side*1.04f;
                Fillet(graphite,new(-5.193f,1.25f,z),new(.215f,2.50f,.158f),.014f);
                Fillet(iron,new(-5.073f,1.25f,z),new(.043f,2.49f,.135f),.008f);
                Fillet(graphite,new(-5.047f,1.25f,z),new(.019f,2.46f,.114f),.006f);
                Box(steel,new(-5.179f,1.25f,z-side*.082f),new(.209f,2.465f,.011f));
                Box(shadow,new(-5.269f,1.25f,z-side*.09f),new(.046f,2.476f,.012f));
                Fillet(shadow,new(-5.144f,.122f,z),new(.311f,.244f,.186f),.018f);
                Fillet(iron,new(-4.994f,.133f,z),new(.021f,.156f,.146f),.008f);
                Bolt(new(-4.984f,.128f,z));
                for(int k=0;k<6;k++) Bolt(new(-5.038f,.34f+k*.397f,z),.012f);
                Box(yellow,new(-4.686f,.004f,Centre+side*.946f),new(1.145f,.004f,.049f));
            }
            // Manual release/service key in the fixed jamb, clear of both leaves.
            Tube(shadow,new(-5.042f,1.174f,Centre-1.04f),new(-5.014f,1.174f,Centre-1.04f),.057f,24);
            Tube(iron,new(-5.014f,1.174f,Centre-1.04f),new(-4.996f,1.174f,Centre-1.04f),.047f,24);
            Tube(enamel,new(-4.996f,1.174f,Centre-1.04f),new(-4.983f,1.174f,Centre-1.04f),.034f,24,.028f);
            Box(steel,new(-5.182f,.002f,Centre),new(.28f,.012f,1.89f));
            for(int i=0;i<5;i++)
                Box(iron,new(-5.29f+i*.05f,.01f,Centre),new(.008f,.006f,1.89f));
            for(int i=0;i<44;i++)
            {
                float a=(i+.5f)*Mathf.PI/44;
                if(i is 7 or 26 or 40) continue;
                Box(yellow,new(-4.111f+.946f*Mathf.Sin(a),.004f,Centre+.946f*Mathf.Cos(a)),
                    new(.068f,.004f,.049f),Quaternion.Euler(0,a*Mathf.Rad2Deg,0));
            }
            Fillet(graphite,new(-5.187f,3.445f,Centre),new(.064f,.287f,.81f),.015f);
            Fillet(iron,new(-5.15f,3.445f,Centre),new(.013f,.252f,.768f),.006f);
            Box(shadow,new(-5.141f,3.445f,Centre),new(.009f,.228f,.744f));
            foreach(float side in new[]{-1f,1f}) Bolt(new(-5.136f,3.445f,Centre+side*.332f),.014f);
            Sign("C-07",new(-5.13f,3.445f,Centre),.165f,paper.color);
            Flush(IntakeNode("Въезд",Vector3.zero));
        }
    }
}
