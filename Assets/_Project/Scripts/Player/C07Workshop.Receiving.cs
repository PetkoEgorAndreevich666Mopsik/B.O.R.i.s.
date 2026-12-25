using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        const float Centre = -1.55f;

        void Receiving()
        {
            var bay = window.transform;
            int fogLayer = 0;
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
                                child.localPosition = new(0,1.26f,-1.06f-.59f*fogLayer++);
                                child.localScale = new(1.83f,2.4f,1);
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
            var post = Node("Пневмопочта • приём",new(-4.916f,1.067f,-4.65f));
            post.rotation = Quaternion.Euler(0,-90,0);
            window.Dock(post);
        }

        void Block(string title, Vector3 centre, Vector3 size)
        {
            Node(title,centre).gameObject.AddComponent<BoxCollider>().size = size;
        }

        void Tunnel()
        {
            var fog = Paint("Factory dusk",0x393536,.11f,.2f,.22f);
            var rim = Paint("Tunnel guides",0xc1d0d5,.11f,.31f,1.6f);
            Box(fog,new(-14.1f,1.25f,Centre),new(.12f,2.67f,2.25f));
            Box(graphite,new(-9.65f,2.58f,Centre),new(8.8f,.16f,2.16f));
            Box(shadow,new(-9.65f,-.072f,Centre),new(8.8f,.106f,2.16f));
            for (int side = -1;side<=1;side+=2)
            {
                float z = Centre + side * .99f;
                Box(iron,new(-9.65f,1.25f,z),new(8.8f,2.5f,.104f));
                Box(steel,new(-9.65f,.015f,Centre+side*.864f),new(8.8f,.036f,.085f));
                for (int i=0;i<3;i++)
                    Tube(graphite,new(-5.4f,.27f+.098f*i,z-side*.078f),new(-14,.27f+.098f*i,z-side*.078f),.032f);
            }
            for (int i=0;i<10;i++)
            {
                float x = -5.83f - .89f*i;
                Box(graphite,new(x,2.444f,Centre),new(.145f,.116f,1.86f));
                Box(rim,new(x,2.374f,Centre),new(.083f,.031f,.65f));
                foreach (int side in new[]{-1,1})
                {
                    float z = Centre + side*.89f;
                    Box(graphite,new(x,1.193f,z),new(.146f,2.386f,.103f));
                    Box(iron,new(x,2.223f,Centre+side*.681f),new(.15f,.567f,.105f),Quaternion.Euler(-45*side,0,0));
                    Box(steel,new(x,1.126f,z-side*.053f),new(.056f,2.06f,.016f));
                    Box(bulb,new(x,1.28f,z-side*.074f),new(.067f,.181f,.035f));
                    Box(bulb,new(x,2.215f,Centre+side*.626f),new(.066f,.27f,.024f),Quaternion.Euler(-45*side,0,0));
                }
            }
            Flush(Node("Транспортная линия", Vector3.zero));
        }

        Transform Leaf(int side)
        {
            float z = Centre + side*.5f;
            Box(glass,new(-5.325f,1.26f,z), new(.024f,2.32f,.916f));
            foreach (int edge in new[]{-1,1})
            {
                float border = z + .46f*edge;
                Box(graphite,new(-5.321f,1.25f,border),new(.08f,2.49f,.076f));
                Box(iron,new(-5.273f,1.25f,border),new(.022f,2.442f,.046f));
                Box(shadow,new(-5.299f,1.25f,border-edge*.044f),new(.04f,2.368f,.016f));
                Box(yellow,new(-5.258f,1.234f,border),new(.008f,.231f,.041f));
                foreach(float y in new[]{.12f,2.395f,1.053f,1.416f}) Bolt(new(-5.26f,y,border),.011f);
            }
            foreach(float y in new[]{.076f,2.44f})
            {
                Box(graphite,new(-5.32f,y,z),new(.077f,.131f,1f));
                Box(iron,new(-5.275f,y,z),new(.022f,.045f,.87f));
            }
            for (int i=0;i<8;i++) Box(paper,new(-5.31f,1.236f,z-.35f+.1f*i),new(.004f,.017f,.065f));
            var door = Node(side<0 ? "Левая створка" : "Правая створка",Vector3.zero);
            Flush(door);
            return door;
        }

        void Portal()
        {
            Box(graphite,new(-5.158f,2.601f,Centre),new(.32f,.224f,2.316f));
            Box(iron,new(-4.992f,2.612f,Centre),new(.024f,.155f,2.34f));
            Box(shadow,new(-5.1f,2.478f,Centre),new(.28f,.029f,2.05f));
            foreach (int side in new[]{-1,1})
            {
                float z = Centre + side*1.027f;
                Box(graphite,new(-5.193f,1.25f,z),new(.246f,2.50f,.126f));
                Box(iron,new(-5.059f,1.25f,z),new(.052f,2.50f,.085f));
                Box(steel,new(-5.09f,1.25f,z-side*.06f),new(.174f,2.48f,.017f));
                Box(shadow,new(-5.139f,.145f,z),new(.312f,.29f,.155f));
                for (int k=0;k<6;k++) Bolt(new(-5.033f,.37f+k*.389f,z));
                for (int k=0;k<5;k++) Bolt(new(-4.98f,2.61f,Centre+side*(.15f+.232f*k)));
                Box(yellow,new(-4.686f,.004f,Centre+side*.946f),new(1.145f,.004f,.049f));
            }
            Box(steel,new(-5.182f,.002f,Centre),new(.28f,.012f,1.89f));
            for(int i=0;i<5;i++)
                Box(iron,new(-5.29f+i*.05f,.01f,Centre),new(.008f,.006f,1.89f));
            for (int i=0;i<44;i++)
            {
                float a = (i+.5f)*Mathf.PI/44;
                if(i is 7 or 26 or 40) continue;
                Box(yellow,new(-4.111f+.946f*Mathf.Sin(a),.004f,Centre+.946f*Mathf.Cos(a)),
                    new(.068f,.004f,.049f),Quaternion.Euler(0,a*Mathf.Rad2Deg,0));
            }
            for (int i=0;i<3;i++)
            {
                float y = 2.771f+i*.047f;
                Tube(iron,new(-5.095f,y,-3.28f),new(-5.095f,y,.43f),.019f);
                foreach (float z in new[]{-3.28f,.43f})
                    Tube(iron,new(-5.095f,y,z),new(-5.095f,z>0 ?.93f:2.31f,z),.025f);
            }
            foreach (float z in new[]{-3.18f,-2.42f,-.7f,.31f})
            {
                Box(steel,new(-5.067f,2.814f,z),new(.025f,.162f,.039f));
                Bolt(new(-5.05f,2.813f,z),.009f);
            }
            for(int i=0;i<12;i++)
                Tube(iron,new(-4.757f,2.935f,-2.4f+i*.154f),new(-4.635f,2.872f,-2.4f+i*.154f),.007f,6);
            Tube(iron,new(-4.635f,2.872f,-2.42f),new(-4.635f,2.872f,-.68f),.011f);
            Sign("C-07",new(-5.263f,3.498f,Centre),.19f,paper.color);
            Flush(Node("Въезд", Vector3.zero));
        }

        void Desk()
        {
            Block("Основание пульта",new(-5.112f,.4f,-3.39f),new(.375f,.8f,1.365f));
            Box(graphite,new(-5.207f,1.179f,-3.39f),new(.174f,2.356f,1.388f));
            Box(iron,new(-5.087f,.392f,-3.39f),new(.31f,.775f,1.342f));
            Box(shadow,new(-4.929f,.4f,-3.39f),new(.018f,.69f,1.212f));
            Box(graphite,new(-4.913f,.4f,-3.39f),new(.027f,.663f,1.182f));
            Box(graphite,new(-5.073f,2.111f,-3.39f),new(.342f,.464f,1.33f));
            for (int i=0;i<8;i++)
            {
                float y = 1.964f+i*.042f;
                Box(shadow,new(-4.9f,y,-3.697f),new(.019f,.024f,.42f));
                Box(iron,new(-4.882f,y+.013f,-3.697f),new(.022f,.016f,.425f));
            }
            foreach(float z in new[]{-4f,-2.786f})
                foreach(float y in new[]{.093f,.703f,1.931f,2.286f}) Bolt(new(-4.896f,y,z),.014f);
            Box(shadow,new(-4.885f,2.12f,-3.065f),new(.043f,.265f,.45f));
            Box(steel,new(-4.86f,2.075f,-3.065f),new(.024f,.12f,.366f));
            var button = window.SendButton.transform;
            button.position = new(-4.821f,2.075f,-3.065f);
            button.localScale = new(.321f,.09f,.064f);
            button.GetComponent<Renderer>().sharedMaterial = oxide;
            var label = window.transform.Find("SendRobotLabel");
            var text = label.GetComponentInChildren<UnityEngine.UI.Text>();
            label.localScale = Vector3.one*.00175f;
            text.rectTransform.anchoredPosition = Vector2.zero;
            label.position = new(-4.785f,2.196f,-3.065f);
            var light = window.transform.Find("WindowIndicator");
            light.position = new(-4.844f,2.091f,-3.365f);
            light.localScale = Vector3.one*.09f;
            Tube(shadow,new(-4.91f,2.091f,-3.365f),new(-4.85f,2.091f,-3.365f),.062f);
            Flush(Node("Заводской шкаф управления", Vector3.zero));
            ConsoleHatch.Build(transform);
        }

        void Receiver()
        {
            const float z = -4.65f;
            Tube(iron,new(-5.036f,1.698f,z),new(-5.036f,4,z),.166f,28);
            foreach (float y in new[]{1.741f,2.274f,2.981f,3.756f})
            {
                Tube(graphite,new(-5.036f,y-.048f,z),new(-5.036f,y+.048f,z),.193f,28);
                Tube(steel,new(-5.036f,y-.01f,z),new(-5.036f,y+.012f,z),.196f,28);
                Box(iron,new(-5.095f,y,z),new(.37f,.103f,.437f));
                foreach (int side in new[]{-1,1}) Bolt(new(-4.91f,y,z+side*.198f),.012f);
            }
            Box(graphite,new(-5.16f,1.362f,z),new(.28f,.884f,.726f));
            Box(iron,new(-5.019f,1.348f,z),new(.041f,.59f,.595f));
            for(int i=0;i<8;i++)
                Box(graphite,new(-4.989f,1.128f+.06f*i,z),new(.02f,.033f,.573f));
            Box(iron,new(-4.992f,1.018f,z),new(.575f,.097f,.716f));
            Block("Почтовый пост",new(-5.051f,1.004f,z),new(.433f,.11f,.719f));
            Box(graphite,new(-4.985f,1.729f,z),new(.516f,.143f,.705f));
            Box(bulb,new(-4.935f,1.646f,z),new(.272f,.023f,.49f));
            foreach(int s in new[]{-1,1})
            {
                Box(iron,new(-4.98f,1.366f,z+s*.333f),new(.463f,.635f,.07f));
                Box(steel,new(-4.741f,1.366f,z+s*.332f),new(.02f,.635f,.025f));
                foreach(float h in new[]{1.025f,1.727f}) Bolt(new(-4.712f,h,z+s*.317f));
            }
            Tube(graphite,new(-4.93f,2.007f,z),new(-4.793f,2.007f,z),.154f,32);
            Tube(steel,new(-4.801f,2.007f,z),new(-4.768f,2.007f,z),.142f,32);
            Tube(paper,new(-4.768f,2.007f,z),new(-4.759f,2.007f,z),.126f,32);
            for(int i=-8;i<=8;i++)
            {
                float a=i*.286f;
                Box(shadow,new(-4.755f,2.007f+.105f*Mathf.Cos(a),z+.105f*Mathf.Sin(a)),
                    new(.005f,i%4==0?.025f:.013f,.006f),Quaternion.Euler(a*Mathf.Rad2Deg,0,0));
            }
            Box(oxide,new(-4.75f,2.043f,z-.032f),new(.009f,.126f,.011f),Quaternion.Euler(-42,0,0));
            Box(steel,new(-4.719f,1.727f,z),new(.022f,.097f,.527f));
            Box(shadow,new(-4.704f,1.727f,z),new(.014f,.076f,.501f));
            Box(oxide,new(-4.695f,1.021f,z),new(.034f,.083f,.57f));
            foreach (int side in new[]{-1,1})
            {
                float rail=z+side*.226f;
                Tube(steel,new(-4.929f,1.077f,rail),new(-4.749f,1.077f,rail),.017f);
                Tube(steel,new(-4.762f,1.083f,rail),new(-4.762f,1.148f,rail),.017f);
                Tube(steel,new(-4.977f,1.082f,rail),new(-4.977f,1.606f,rail),.017f);
                Box(oxide,new(-4.97f,1.557f,rail),new(.092f,.057f,.078f));
                Bolt(new(-4.92f,1.553f,rail),.012f);
            }
            Tube(iron,new(-5.05f,1.86f,z-.225f),new(-5.05f,2.76f,z-.225f),.023f);
            Tube(steel,new(-5.05f,2.758f,z-.225f),new(-5.05f,2.758f,z),.02f);
            Tube(oxide,new(-5.05f,2.332f,z-.248f),new(-5.05f,2.332f,z-.20f),.043f);
            Tube(oxide,new(-5.05f,2.332f,z-.225f),new(-4.918f,2.332f,z-.225f),.014f);
            Tube(oxide,new(-4.918f,2.265f,z-.225f),new(-4.918f,2.398f,z-.225f),.019f);
            Sign("ПНЕВМОПОЧТА",new(-4.694f,1.73f,z),.058f,paper.color);
            Flush(Node("Пневмопочта",Vector3.zero));
            Block("Рабочее место приёмщика",new(-5.027f,.47f,1.119f),new(.54f,.925f,2.043f));
            Box(graphite,new(-5.04f,.503f,1.12f),new(.505f,.912f,2.07f));
            Box(iron,new(-4.77f,.738f,.701f),new(.091f,.378f,1.145f));
            Box(graphite,new(-4.73f,.79f,.692f),new(.09f,.23f,1.08f));
            Box(iron,new(-5.035f,.963f,1.121f),new(.676f,.064f,2.138f));
            Box(oxide,new(-4.77f,.482f,1.73f),new(.08f,.841f,.73f));
            for(int i=0;i<4;i++)
            {
                float y=.193f+.193f*i;
                Box(shadow,new(-4.72f,y,1.73f),new(.022f,.185f,.668f));
                Box(oxide,new(-4.695f,y,1.73f),new(.04f,.168f,.652f));
                Box(steel,new(-4.661f,y,1.73f),new(.049f,.042f,.267f));
                Box(paper,new(-4.671f,y+.05f,1.73f),new(.013f,.047f,.146f));
            }
            foreach (float z0 in new[]{.323f,.98f})
            {
                Box(iron,new(-4.771f,.305f,z0),new(.06f,.363f,.614f));
                Box(shadow,new(-4.73f,.426f,z0),new(.022f,.058f,.18f));
            }
            Flush(Node("Приёмщик",Vector3.zero));
            ReceiverPanel();
            archive = Node("Картотека Бориса",new(-4.977f,1.007f,1.72f));
            Box(graphite,new(0,.01f,0),new(.37f,.021f,.475f));
            foreach(int side in new[]{-1,1})
            {
                Box(iron,new(0,.083f,side*.227f),new(.373f,.163f,.018f));
                Box(iron,new(.182f*side,.054f,0),new(.012f,.109f,.454f));
            }
            Box(steel,new(.196f,.062f,0),new(.019f,.066f,.172f));
            Box(paper,new(.208f,.062f,0),new(.006f,.047f,.151f));
            Flush(archive);
            Sign("АРХИВ",new(-4.764f,1.068f,1.72f),.033f,shadow.color);
            archiveCollider = archive.gameObject.AddComponent<BoxCollider>();
            archiveCollider.size = new(.47f,.27f,.48f);
            archiveCollider.center = new(.02f,.121f,0);
            slips = new Transform[9];
            for (int i=0;i<slips.Length;i++)
            {
                slips[i]=Node("Карточка",archive.position+new Vector3(-.141f+.035f*i,.125f,0));
                Box(paper,Vector3.zero,new(.007f,.197f,.317f),Quaternion.Euler(0,0,6));
                Box(oxide,new(.001f,.103f,.054f*(i%3-1)),new(.007f,.022f,.067f));
                Flush(slips[i]);
                slips[i].gameObject.SetActive(false);
            }
        }
        void ReceiverPanel()
        {
            Box(graphite,new(-5.217f,1.253f,.751f),new(.132f,.51f,1.073f));
            Box(iron,new(-5.137f,1.257f,.746f),new(.042f,.471f,1.021f));
            foreach(float y in new[]{1.081f,1.437f})
                foreach(float z in new[]{.308f,1.177f}) Bolt(new(-5.114f,y,z),.012f);
            Box(shadow,new(-5.096f,1.354f,.779f),new(.044f,.103f,.624f));
            Sign("ПРИЁМЩИК",new(-5.07f,1.354f,.779f),.071f,paper.color);
            for(int j=0;j<7;j++)
                Box(graphite,new(-5.096f,1.164f,.884f+j*.034f),new(.023f,.113f,.012f));
            foreach(float z in new[]{.594f,.703f})
            {
                Tube(shadow,new(-5.109f,1.171f,z),new(-5.054f,1.171f,z),.048f);
                Tube(steel,new(-5.048f,1.171f,z),new(-5.023f,1.171f,z),.039f);
                Tube(shadow,new(-5.02f,1.171f,z),new(-4.999f,1.171f,z),.019f);
            }
            Box(iron,new(-5.074f,1.161f,.427f),new(.109f,.132f,.14f));
            Tube(steel,new(-5.018f,1.171f,.427f),new(-4.93f,1.171f,.427f),.042f);
            var cable=new Vector3(-4.93f,1.171f,.427f);
            for(int j=1;j<=24;j++)
            {
                float t=j/24f;
                var to=new Vector3(-4.93f+.281f*t+.1f*Mathf.Sin(t*Mathf.PI),
                    1.171f-.595f*t+.032f*Mathf.Sin(2*Mathf.PI*t),.427f+.047f*t);
                Tube(shadow,cable,to,.021f,10,-1,false);
                cable=to;
            }
            Tube(iron,cable,new(-4.649f,.691f,.474f),.029f);
            Box(steel,new(-4.699f,.576f,.475f),new(.121f,.066f,.087f));
            foreach(float y in new[]{1.29f,1.63f})
            {
                Box(graphite,new(-5.114f,y,1.943f),new(.369f,.05f,.901f));
                foreach(int side in new[]{-1,1})
                {
                    Box(iron,new(-5.18f,y+.157f,1.943f+.43f*side),new(.21f,.314f,.03f));
                    Box(steel,new(-5.109f,y,1.943f+.393f*side),new(.306f,.083f,.036f));
                }
            }
            for(int i=0;i<3;i++)
            {
                float z=1.81f+i*.159f;
                Box(i==0?oxide:iron,new(-5.115f,1.438f,z),new(.342f,.24f,.149f));
                Box(steel,new(-4.938f,1.481f,z),new(.014f,.081f,.11f));
                Box(paper,new(-4.927f,1.481f,z),new(.013f,.057f,.091f));
                Box(shadow,new(-4.921f,1.371f,z),new(.056f,.028f,.089f));
            }
            Flush(Node("Пульт приёмщика и архив",Vector3.zero));
        }
    }
}
