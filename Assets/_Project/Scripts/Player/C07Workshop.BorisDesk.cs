using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        Transform ticketTray, ticketStop, pigeonholes, armLamp, taskSpot, lampLens;
        Material deskBrass, deskRed, deskCard;
        UnityEngine.UI.Text ticketHeader;
        OrderDefinition headedOrder;
        int deskCount = int.MinValue, deskDay;
        bool lampLit;
        const float DeskMid = 1.121f;
        static readonly Vector3 TrayOrigin = new(-4.977f,1.007f,1.72f);

        void Receiver()
        {
            BuildPost();
            Block("Рабочее место приёмщика",new(-5.027f,.47f,1.119f),new(.54f,.925f,2.043f));
            deskBrass = Paint("Patinated brass",0xb38956,.58f,.51f);
            deskRed = Paint("Receiver • red enamel",0x983f31,.22f,.39f);
            deskRed.SetTexture("_BaseMap",graphite.GetTexture("_BaseMap"));
            deskCard = Paint("Filing stock",0xe1cda6,0,.21f);
            var timber = new Material(Resources.Load<Material>("C07Surfaces/Oak"))
            {
                name = "Receiver • oiled oak", color = new Color(.77f,.74f,.72f)
            };
            owned.Add(timber);

            // The two red end panels carry the top. Recess the toe kick between
            // their steel shoes and leave a dark reveal around each drawer.
            Fillet(shadow,new(-5.034f,.079f,DeskMid),new(.49f,.154f,1.94f),.012f);
            Fillet(graphite,new(-5.001f,.093f,DeskMid),new(.526f,.081f,1.92f),.01f);
            Box(shadow,new(-5.057f,.53f,DeskMid),new(.465f,.787f,1.818f));
            Fillet(iron,new(-4.78f,.527f,DeskMid),new(.135f,.785f,.022f),.004f);
            foreach (int side in new[]{-1,1})
            {
                float edge = DeskMid + side*.951f;
                Fillet(deskRed,new(-5.005f,.52f,edge),new(.566f,.814f,.126f),.017f);
                Fillet(graphite,new(-5.003f,.078f,edge),new(.585f,.141f,.144f),.014f);
                Fillet(iron,new(-4.72f,.078f,edge),new(.042f,.143f,.145f),.009f);
                DeskScrew(new(-4.7f,.078f,edge),.018f);
                foreach (float y in new[]{.144f,.92f})
                    Fillet(iron,new(-4.76f,y,DeskMid+side*.447f),new(.116f,.026f,.896f),.006f);
                for (int i=0;i<3;i++)
                {
                    if (side<0 && i==2) continue; // live terminal feed in the top-left bay
                    float y = .277f + .258f*i;
                    float z = DeskMid + side*.446f;
                    Fillet(graphite,new(-4.776f,y,z),new(.155f,.241f,.853f),.012f);
                    DrawerPull(y,z);
                }
            }
            Fillet(shadow,new(-4.999f,.93f,DeskMid),new(.603f,.021f,2.047f),.007f);
            OakBoard(timber,new(-4.975f,.966f,DeskMid),new(.646f,.066f,2.138f),.016f);
            ReceiverPanel();
            Flush(IntakeNode("Приёмщик",Vector3.zero));
            BuildTicketTray();
            FilingRack(timber);
            BuildReceiverLamp();
            UpdateDesk();
        }

        // Wrap the long grain around the bullnose instead of restarting the UVs
        // on every facet. Vertical dividers are cut along their height.
        void OakBoard(Material oak,Vector3 centre,Vector3 size,float radius)
        {
            var mesh = Part(oak);
            int start = mesh.vertices.Count;
            Fillet(oak,centre,size,radius);
            bool vertical = size.y>size.z;
            for (int i=start;i<mesh.vertices.Count;i++)
            {
                var p = mesh.vertices[i];
                mesh.uv[i] = vertical
                    ? new Vector2(p.y,p.x+p.z)
                    : new Vector2(p.z*.77f,p.x-p.y);
            }
        }

        void DeskScrew(Vector3 point,float radius)
        {
            Tube(shadow,point,point+Vector3.right*.004f,radius*1.32f,16);
            Tube(deskBrass,point+Vector3.right*.003f,point+Vector3.right*.009f,radius,16,radius*.79f);
            Box(shadow,point+Vector3.right*.009f,new(.001f,radius*.18f,radius*1.32f),
                Quaternion.Euler(point.z*77f+point.y*70f,0,0));
        }

        void DrawerPull(float y,float z)
        {
            // The label frame doubles as a pull, with room for fingertips behind it.
            Fillet(shadow,new(-4.695f,y,z),new(.014f,.107f,.304f),.006f);
            foreach (int side in new[]{-1,1})
            {
                Fillet(iron,new(-4.676f,y,z+side*.131f),new(.063f,.101f,.04f),.007f);
                DeskScrew(new(-4.645f,y,z+side*.133f),.008f);
            }
            Fillet(deskBrass,new(-4.66f,y,z),new(.032f,.105f,.248f),.009f);
            Fillet(shadow,new(-4.643f,y,z),new(.005f,.078f,.213f),.002f);
            Fillet(paper,new(-4.64f,y,z),new(.003f,.062f,.201f),.001f);
            Fillet(steel,new(-4.648f,y+.046f,z),new(.015f,.009f,.214f),.004f);
        }

        void ReceiverPanel()
        {
            // TerminalSupply owns the moving plug, the lamp and the lettering.
            // Keep both the cover and the screw heads behind the travel of the plug.
            Fillet(iron,new(-4.798f,.793f,.675f),new(.108f,.241f,.853f),.012f);
            Fillet(shadow,new(-4.744f,.795f,.877f),new(.011f,.157f,.357f),.005f);
            foreach (float z in new[]{.268f,1.079f})
                foreach (float y in new[]{.704f,.88f}) DeskScrew(new(-4.746f,y,z),.01f);

            // The feed from the lintel drops through a grommet. A small outlet
            // next to it is left empty until Boris brings his own lamp.
            Tube(iron,new(-5.095f,.997f,.43f),new(-5.095f,1.012f,.43f),.063f,24);
            Tube(shadow,new(-5.095f,1.011f,.43f),new(-5.095f,1.027f,.43f),.048f,24,.037f);
            Fillet(graphite,new(-5.242f,1.28f,.637f),new(.124f,.194f,.217f),.016f);
            Fillet(iron,new(-5.18f,1.28f,.637f),new(.024f,.175f,.192f),.008f);
            foreach (float z in new[]{.563f,.711f})
                foreach (float y in new[]{1.214f,1.346f}) DeskScrew(new(-5.168f,y,z),.007f);
            Tube(deskBrass,new(-5.17f,1.28f,.637f),new(-5.153f,1.28f,.637f),.061f,24,.056f);
            Tube(shadow,new(-5.153f,1.28f,.637f),new(-5.149f,1.28f,.637f),.047f,24);
            foreach (float z in new[]{.618f,.656f})
                Tube(iron,new(-5.149f,1.28f,z),new(-5.146f,1.28f,z),.009f);
        }

        void BuildTicketTray()
        {
            archive = IntakeNode("Картотека Бориса",TrayOrigin);
            archiveCollider = archive.gameObject.AddComponent<BoxCollider>();
            ticketTray = IntakeNode("Сменный лоток",TrayOrigin);
            Fillet(shadow,new(0,-.004f,0),new(.369f,.008f,.45f),.003f);
            Fillet(graphite,new(0,.01f,0),new(.392f,.021f,.479f),.006f);
            foreach (int side in new[]{-1,1})
            {
                float z = side*.229f;
                Fillet(iron,new(0,.077f,z),new(.391f,.149f,.02f),.009f);
                Fillet(graphite,new(.187f*side,.049f,0),new(.017f,.094f,.447f),.007f);
                Fillet(iron,new(.188f*side,.095f,0),new(.02f,.009f,.444f),.004f);
                Fillet(steel,new(0,.023f,side*.189f),new(.36f,.008f,.013f),.003f);
                DeskScrew(new(.195f,.046f,z*.89f),.009f);
            }
            Fillet(deskBrass,new(.199f,.054f,0),new(.015f,.068f,.178f),.006f);
            Box(shadow,new(.207f,.054f,0),new(.003f,.055f,.157f));
            Box(paper,new(.209f,.054f,0),new(.002f,.047f,.146f));
            Flush(ticketTray);
            var tag = Sign("АРХИВ",TrayOrigin+new Vector3(.212f,.054f,0),.032f,shadow.color);
            tag.transform.parent.SetParent(ticketTray,true);

            ticketStop = IntakeNode("Подвижный упор",TrayOrigin);
            Fillet(iron,new(0,.075f,0),new(.012f,.115f,.398f),.005f);
            Fillet(steel,new(0,.132f,0),new(.016f,.011f,.385f),.005f);
            foreach (int side in new[]{-1,1})
                Fillet(graphite,new(0,.035f,side*.19f),new(.032f,.022f,.039f),.006f);
            Flush(ticketStop);

            slips = new Transform[files.Length];
            for (int i=0;i<slips.Length;i++)
            {
                var card = slips[i] = IntakeNode("Карточка",TrayOrigin+new Vector3(-.141f+.035f*i,.125f,0));
                card.localRotation = Quaternion.Euler(0,0,6);
                Fillet(deskCard,Vector3.zero,new(.006f,.202f,.335f),.0029f);
                Fillet(i==0 ? deskRed : paper,new(0,.109f,.1f*(i%3-1)),new(.005f,.023f,.082f),.002f);
                // Leave the top 45 mm clear for the client's name and job number.
                for (int line=0;line<6;line++)
                    Box(paper,new(.0035f,.046f-.02f*line,0),new(.001f,.0024f,.278f));
                var stamp = Quaternion.Euler(8,0,0);
                var mark = new Vector3(.0042f,-.037f,.089f);
                foreach (int side in new[]{-1,1})
                {
                    Box(deskRed,mark+stamp*new Vector3(0,.021f*side,0),new(.0008f,.004f,.099f),stamp);
                    Box(deskRed,mark+stamp*new Vector3(0,0,.047f*side),new(.0008f,.04f,.005f),stamp);
                }
                Flush(card);
                card.gameObject.SetActive(false);
            }
            ticketHeader = Sign("Наряд",new(.005f,.072f,0),.032f,shadow.color);
            ticketHeader.transform.parent.SetParent(slips[0],false);
        }

        // Reconstruct the desk from the archived orders, including when a save
        // skips the introduction. No extra save flags or sorting required.
        void UpdateDesk()
        {
            if (deskCount != filed || deskDay != session.Day)
            {
                deskCount = filed;
                deskDay = session.Day;
                int clients = filed-1; // first slot is Boris's own repair
                bool tray = clients>0;
                ticketTray.gameObject.SetActive(tray);
                ticketStop.gameObject.SetActive(clients>=2 || (tray && session.Day>1));
                armLamp.gameObject.SetActive(clients>=2);
                taskSpot.gameObject.SetActive(clients>=2);
                pigeonholes.gameObject.SetActive(clients>=3);
                archiveCollider.enabled = filed>0;
                archiveCollider.size = tray ? new(.47f,.27f,.48f) : new(.227f,.05f,.35f);
                archiveCollider.center = tray ? new(.02f,.121f,0) : new(0,.144f,0);
                archive.localPosition = tray ? TrayOrigin : TrayOrigin-Vector3.up*.128f;
                slips[0].localRotation = tray ? Quaternion.Euler(0,0,6) : Quaternion.Euler(0,-7,90);
                slips[0].localPosition = archive.localPosition+new Vector3(tray ? -.141f : 0,selected==0 ? .251f : .125f,0);
                ticketStop.localPosition = TrayOrigin+Vector3.right*(-.124f+.035f*Mathf.Min(slips.Length-1,filed-1));
            }
            // Only the front or raised card needs typesetting. Reuse one canvas
            // as the player lifts different cards or the history wraps around.
            if (filed>0)
            {
                int slot = selected>=0 ? selected : Mathf.Min(filed,slips.Length)-1;
                var header = ticketHeader.transform.parent;
                if (header.parent!=slips[slot] || headedOrder!=files[slot])
                {
                    header.SetParent(slips[slot],false);
                    headedOrder = files[slot];
                    var number = slot==0 ? "C-07" : headedOrder.OrderId;
                    ticketHeader.text = $"{number}    {headedOrder.ClientName.Replace("Робот ", "")}";
                }
            }
            bool lit = taskSpot.gameObject.activeInHierarchy;
            if (lampLit==lit) return;
            lampLit = lit;
            lampLens.gameObject.SetActive(lit);
        }

        void FilingRack(Material timber)
        {
            // Allow the rear card to clear the shelf even when fully lifted.
            // End straps sit either side of the tray and below the photo mount.
            const float mid = 1.693f;
            OakBoard(timber,new(-5.072f,1.43f,mid),new(.406f,.036f,.992f),.008f);
            OakBoard(timber,new(-5.065f,1.795f,mid),new(.431f,.056f,1.066f),.012f);
            Fillet(graphite,new(-5.222f,1.605f,mid),new(.089f,.326f,1.006f),.012f);
            for (int side=-1;side<=1;side+=2)
            {
                float z = mid+side*.494f;
                Fillet(graphite,new(-5.094f,1.601f,z),new(.347f,.348f,.048f),.012f);
                Fillet(iron,new(-5.235f,1.515f,z),new(.115f,.53f,.057f),.009f);
                Fillet(iron,new(-5.049f,1.362f,z),new(.345f,.038f,.042f),.008f,Quaternion.Euler(0,0,20));
                DeskScrew(new(-5.18f,1.289f,z),.013f);
                foreach (float y in new[]{1.483f,1.722f})
                    DeskScrew(new(-4.923f,y,z),.009f);
            }
            for (int bin=0;bin<5;bin++)
            {
                float z = mid+(bin-2)*.189f;
                if (bin!=4)
                    OakBoard(timber,new(-5.047f,1.608f,z+.0945f),new(.319f,.335f,.017f),.005f);
                int sheets = 4+(bin*3)%5;
                for (int n=0;n<sheets;n++)
                {
                    float x = -5.132f+n*.026f;
                    float h = .147f+.012f*((n+2*bin)%6);
                    float tab = .04f*((n+bin)%3-1);
                    var stock = n%3==0 ? paper : deskCard;
                    var tilt = Quaternion.Euler(0,0,8);
                    var centre = new Vector3(x,1.448f+h*.5f,z);
                    Fillet(stock,centre,new(.018f,h,.15f),.004f,tilt);
                    Fillet(stock,centre+tilt*new Vector3(0,h*.5f+.01f,tab),new(.014f,.026f,.058f),.004f,tilt);
                }
                OakBoard(timber,new(-4.916f,1.488f,z),new(.025f,.084f,.179f),.006f);
                Fillet(deskBrass,new(-4.901f,1.489f,z),new(.012f,.046f,.116f),.004f);
                Box(paper,new(-4.894f,1.489f,z),new(.004f,.032f,.097f));
            }
            pigeonholes = IntakeNode("Разделители и бланки",Vector3.zero);
            Flush(pigeonholes);
        }

        void BuildReceiverLamp()
        {
            armLamp = IntakeNode("Лампа Бориса",Vector3.zero);
            // Cast saddle and knurled screw grip only the overhanging lip.
            const float z = .622f;
            Fillet(graphite,new(-4.74f,1.038f,z),new(.229f,.078f,.181f),.017f);
            Fillet(iron,new(-4.637f,.977f,z),new(.034f,.158f,.066f),.009f);
            Fillet(graphite,new(-4.661f,.904f,z),new(.082f,.027f,.067f),.007f);
            Tube(steel,new(-4.684f,.879f,z),new(-4.684f,.933f,z),.011f);
            Tube(deskBrass,new(-4.684f,.867f,z),new(-4.684f,.887f,z),.024f,20);
            Tube(iron,new(-4.794f,1.073f,z),new(-4.794f,1.116f,z),.063f,24,.049f);
            var basePin = new Vector3(-4.794f,1.132f,z);
            var elbow = new Vector3(-4.794f,1.489f,.384f);
            var hinge = new Vector3(-4.794f,1.686f,.714f);
            LampLink(basePin,elbow);
            LampLink(elbow,hinge);
            foreach (var pin in new[]{basePin,elbow,hinge})
            {
                Tube(graphite,pin-Vector3.right*.048f,pin+Vector3.right*.048f,.055f,24);
                Tube(iron,pin+Vector3.right*.047f,pin+Vector3.right*.052f,.044f,24,.037f);
                DeskScrew(pin+Vector3.right*.051f,.019f);
            }
            Tube(shadow,new(-5.152f,1.28f,.637f),new(-5.072f,1.28f,.637f),.042f,20,.034f);
            LampFlex(new(-5.08f,1.28f,.637f),new(-5.014f,1.28f,.637f),
                new(-5.127f,1.008f,.62f),new(-4.849f,1.038f,.622f),.012f);

            var crown = new Vector3(-4.794f,1.728f,.847f);
            var axis = new Vector3(-.13f,-1,.51f).normalized;
            Tube(iron,hinge,crown+axis*.057f,.02f,16);
            LampFlex(hinge,hinge+new Vector3(0,.166f,-.05f),crown+new Vector3(0,.11f,-.045f),crown,.009f);
            Tube(iron,crown,crown+axis*.11f,.048f,24,.061f);
            Tube(deskBrass,crown+axis*.087f,crown+axis*.1f,.066f,24);
            // Spun steel reflector with an open mouth and a rolled lip.
            Vector2[] profile = {new(.057f,.095f),new(.098f,.108f),new(.137f,.132f),
                new(.169f,.168f),new(.189f,.21f),new(.197f,.246f),new(.2f,.254f)};
            for (int i=1;i<profile.Length;i++)
            {
                var a = profile[i-1]; var b = profile[i];
                var from = crown+axis*a.y; var to = crown+axis*b.y;
                Tube(graphite,from,to,a.x,40,b.x,false);
                Tube(paper,to,from,b.x-.005f,40,a.x-.005f,false);
            }
            var rim = crown+axis*.254f;
            Tube(deskBrass,rim-axis*.006f,rim+axis*.005f,.202f,40,.2f,false);
            Tube(deskBrass,rim+axis*.005f,rim,.2f,40,.194f,false);
            Tube(iron,crown+axis*.1f,crown+axis*.168f,.048f,20);
            Tube(paper,crown+axis*.163f,crown+axis*.223f,.045f,24,.052f);
            Flush(armLamp);

            lampLens = IntakeNode("Колба",Vector3.zero);
            lampLens.SetParent(armLamp,false);
            var lining = Paint("Receiver • warm reflector",0xffbc64,.07f,.32f,.76f);
            for (int i=1;i<profile.Length;i++)
            {
                var a = profile[i-1]; var b = profile[i];
                Tube(lining,crown+axis*b.y,crown+axis*a.y,b.x-.007f,40,a.x-.007f,false);
            }
            Tube(bulb,crown+axis*.164f,crown+axis*.194f,.051f,24,.069f,false);
            Tube(bulb,crown+axis*.194f,crown+axis*.216f,.069f,24,.066f,false);
            Tube(bulb,crown+axis*.216f,crown+axis*.232f,.066f,24,.048f,false);
            Tube(bulb,crown+axis*.232f,crown+axis*.239f,.048f,24,.021f);
            Flush(lampLens);
            lampLens.gameObject.SetActive(false);
            taskSpot = IntakeNode("Свет картотеки",rim);
            var source = taskSpot.gameObject.AddComponent<Light>();
            source.color = new(1,.74f,.47f);
            source.type = LightType.Spot;
            source.intensity = .47f;
            source.range = 1.42f;
            source.spotAngle = 103;
            source.innerSpotAngle = 55;
            taskSpot.localRotation = Quaternion.LookRotation(axis);
            taskSpot.SetParent(room.Find("Intake light"),true);
        }

        void LampLink(Vector3 a,Vector3 b)
        {
            Vector3 delta = b-a;
            var tilt = Quaternion.FromToRotation(Vector3.up,delta);
            Vector3 offset = tilt*Vector3.forward*.035f;
            foreach (int side in new[]{-1,1})
                Fillet(iron,(a+b)*.5f+offset*side,new(.047f,delta.magnitude,.022f),.006f,tilt);
            // The return spring is captured between the two parallel bars.
            var previous = a;
            const int steps = 12*8;
            for (int i=0;i<=steps;i++)
            {
                float angle = i*Mathf.PI/4;
                var coil = a+delta*(.16f+.68f*i/steps)
                    + tilt*new Vector3(.012f*Mathf.Cos(angle),0,.012f*Mathf.Sin(angle));
                Tube(deskBrass,previous,coil,.0035f,6,-1,false);
                previous = coil;
            }
            Tube(deskBrass,previous,b,.0035f,6,-1,false);
        }

        void LampFlex(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float radius)
        {
            Vector3 previous = a;
            for (int i=1;i<=20;i++)
            {
                float t = i/20f, u = 1-t;
                Vector3 next = a*(u*u*u)+b*(3*u*u*t)+c*(3*u*t*t)+d*(t*t*t);
                Tube(shadow,previous,next,radius,10,-1,false);
                previous = next;
            }
        }
    }
}
