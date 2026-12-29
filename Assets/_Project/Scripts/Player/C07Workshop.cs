using UnityEngine;

namespace BORis
{
    // Runtime dressing for the coastal room. The prototype and the bench test scenes
    // deliberately keep their original service window and tutorial route.
    internal sealed partial class C07Workshop : MonoBehaviour
    {
        WorkshopSession session;
        ServiceWindow window;
        EquipmentShop shop;
        Transform room, left, right, shade, archive;
        Renderer lamp;
        Transform[] slips;
        int filed = -1;
        static readonly Vector3 PlugOffset = new(-1.34f, 0, -1.02f);
        internal static Vector3 CounterOffset(Transform part) =>
            part.gameObject.scene.name == "CoastalWorkshop" ? part.TransformDirection(PlugOffset) : Vector3.zero;

        internal static void Install(CoastalWeather coast, WorkshopSession owner)
        {
            if (!coast || !owner || !owner.Window || owner.gameObject.scene.name != "CoastalWorkshop") return;
            var room = coast.transform.Find("Workshop");
            if (!room || room.GetComponentInChildren<C07Workshop>(true)) return;
            var root = new GameObject("C-07 • ремонтная мастерская");
            root.transform.SetParent(room, false);
            var art = root.AddComponent<C07Workshop>();
            art.room = room;
            art.session = owner;
            art.window = owner.Window;
            art.FinishMaterials();
            art.Architecture();
            art.Receiving();
            art.Pendant();
            art.Lighting();
            if (owner.BenchTarget && owner.BenchTarget.parent) art.joineryParts = LoadJoinery();
            bool openRack = art.joineryParts != null &&
                System.Array.Exists(art.joineryParts, part => part.name == "Stock_oak" && part.sharedMesh);
            WorkshopFurnishing.Build(root.transform,Resources.Load<Material>("C07Surfaces/Oak"),openRack);
            art.MarineFinishes();
            art.Workstations();
            art.InstallMail();
            art.shop = owner.Window.GetComponentInChildren<EquipmentShop>(true);
            Transform desktop = art.IntakeNode("Место мастера", new(-5.17f,.86f,-3.39f));
            desktop.localRotation = Quaternion.Euler(0, -90, 0);
            art.shop.InstallConsole(desktop);
            art.shop.TicketFiled += art.StoreTicket;
        }

        void LateUpdate()
        {
            if (!window || !left) return;
            TickMail();
            float opening = window.DoorOpenness * 1.03f;
            AnimateDrive(opening);
            left.localPosition = Vector3.back * opening;
            right.localPosition = Vector3.forward * opening;
            if (shade && lamp && shade.gameObject.activeSelf == lamp.forceRenderingOff)
                shade.gameObject.SetActive(!lamp.forceRenderingOff);
            if (filed < 0 && session.IsProgressReady && !session.IsIntroductionPending)
            {
                filed = 0;
                StoreTicket(session.FirstRepair.OrderId);
                foreach (var id in session.CompletedOrderIds) StoreTicket(id);
            }
            UpdateDesk();
            if (archiveCollider && filed > 0) AnimateArchive();
        }

        BoxCollider archiveCollider;
        int selected = -1;
        readonly OrderDefinition[] files = new OrderDefinition[9];

        void StoreTicket(string id)
        {
            OrderDefinition entry = session.FirstRepair.OrderId == id ? session.FirstRepair : null;
            foreach (var item in session.Orders)
                if (item && item.OrderId == id) entry = item;
            if (!entry) return;
            // Boris has his own divider. The other eight slots follow the save's recent orders.
            int slot = filed <= 0 ? 0 : 1 + (filed-1) % (slips.Length-1);
            files[slot] = entry;
            filed = Mathf.Max(filed,0)+1;
            var slip = slips[slot];
            slip.name = "Заказ " + id;
            slip.gameObject.SetActive(true);
        }

        void AnimateArchive()
        {
            for (int i=0; i<slips.Length; i++)
            {
                if (!files[i]) continue;
                var p = slips[i].localPosition;
                float y = archive.localPosition.y + (selected == i ? .251f : .125f);
                if (p.y == y) continue;
                p.y = Mathf.MoveTowards(p.y,y,.65f*Time.deltaTime);
                slips[i].localPosition = p;
            }
        }

        internal bool ReadArchive(Collider target, bool pressed, out string prompt)
        {
            prompt = "";
            if (!archiveCollider || target != archiveCollider || filed <= 0) return false;
            if (pressed)
            {
                selected++;
                if (selected >= files.Length || !files[selected]) selected = -1;
                WorkshopAudio.Play(WorkshopSound.PaperLift,.32f,archive.position);
            }
            if (selected < 0) prompt = "Картотека Бориса · посмотреть заказы";
            else
            {
                var item = files[selected];
                string name = selected == 0 ? "Первый ремонт" : item.OrderId;
                string next = selected + 1 < Mathf.Min(filed,files.Length) ? "Дальше" : "Убрать";
                prompt = $"{name} · {item.ClientName}  /  Выполнено\n{item.Symptom}\n{next}";
            }
            return true;
        }

        void Concrete(Transform part, Material source, float scale)
        {
            Vector3 s = part.lossyScale;
            var tiling = new Vector2((s.x < .4f ? s.z : s.x) / scale, (s.y < .4f ? s.z : s.y) / scale);
            var surface = part.GetComponent<Renderer>();
            var properties = new MaterialPropertyBlock();
            surface.GetPropertyBlock(properties);
            properties.SetVector("_BaseMap_ST", new(tiling.x,tiling.y,part.position.x*.47f,part.position.z*.32f));
            surface.sharedMaterial = source;
            surface.SetPropertyBlock(properties);
        }

        void Architecture()
        {
            var wall = new Material(Resources.Load<Material>("C07Surfaces/Wall")) { color = new Color(.97f,.96f,.91f) };
            var floor = new Material(Resources.Load<Material>("C07Surfaces/Floor")) { color = new Color(.78f,.81f,.84f) };
            owned.Add(wall);
            owned.Add(floor);
            var seam = Paint("Expansion joints",0x544c44,.06f,.31f);
            foreach (Transform t in room)
            {
                switch (t.name)
                {
                    case "Under belt": case "Stencil intake": case "Suspension":
                        t.gameObject.SetActive(false); break;
                    case "East wall": case "Service wall": case "Tool wall": case "Entry header":
                    case "West return": case "East return": case "Above service bay":
                        Concrete(t, wall,1.8f); break;
                    case "Floor": Concrete(t, floor,2.1f); break;
                    case "Floor joint": t.GetComponent<Renderer>().sharedMaterial = seam; break;
                    case "Column": case "Wall rib": case "Kick rail": case "Skirting":
                    case "Channel": case "Roof truss": case "Intake canopy":
                        t.GetComponent<Renderer>().sharedMaterial = graphite; break;
                    case "Conduit": case "Overhead conduit":
                        t.GetComponent<Renderer>().sharedMaterial = iron; break;
                }
            }
            foreach (Transform t in room.Find("Panorama"))
                if (t.name is "Mullion" or "Sill" or "Reveal" or "Curtain pocket" or "Curtain valance" or "Sliding track")
                    t.GetComponent<Renderer>().sharedMaterial = graphite;

            // Riveted uprights and knee braces stop short of the door pockets.
            foreach (float z in new[] { -6.31f,-4.12f,-.46f,2.59f })
            {
                Box(graphite, new(-5.215f,2,z), new(.17f,4,.106f));
                Box(iron, new(-5.126f,2,z), new(.021f,4,.166f));
                foreach (float y in new[] {.22f,2.575f,3.48f})
                {
                    Box(iron, new(-5.195f,y,z), new(.219f,.2f,.21f));
                    foreach (float dy in new[]{-.062f,.062f})
                        foreach (float dz in new[] {-.067f,.067f}) Bolt(new(-5.085f,y+dy,z+dz));
                }
                var tilt = Quaternion.Euler(0,0,42);
                Box(graphite,new(-4.77f,3.51f,z),new(1.14f,.109f,.125f),tilt);
                Box(iron,new(-4.81f,3.56f,z),new(1.14f,.013f,.17f),tilt);
                Box(graphite,new(.68f,3.886f,z),new(11.93f,.19f,.127f));
                Box(iron,new(.68f,3.783f,z),new(11.93f,.025f,.2f));
                Box(graphite,new(6.22f,3.51f,z),new(1.14f,.13f,.125f),Quaternion.Euler(0,0,-42));
            }
            foreach (float y in new[] {3.24f,3.315f,3.66f})
            {
                Tube(iron, new(-5.226f,y,-6.59f), new(-5.226f,y,2.98f), .025f);
                for (int i=0;i<7;i++)
                {
                    float z=-5.9f+i*1.35f;
                    Box(graphite,new(-5.248f,y,z),new(.104f,.082f,.055f));
                    Tube(steel,new(-5.226f,y,z-.02f),new(-5.226f,y,z+.02f),.033f);
                }
            }
            Flush(Node("Несущая рама",Vector3.zero));
        }

        void Pendant()
        {
            var fixture = room.Find("Suspended bench luminaire/TaskPendant");
            foreach (var r in fixture.GetComponentsInChildren<Renderer>()) r.enabled = false;
            lamp = room.Find("Task lights/Work light").GetComponent<Renderer>();
            var light = lamp.transform;
            light.localScale = new Vector3(.24f,.024f,.24f);
            shade = Node("Эмалированный подвес",fixture.position);
            Tube(shadow,new(0,.31f,0),new(0,1.14f,0),.014f);
            Tube(graphite,new(0,1.07f,0),new(0,1.157f,0),.089f,24,.12f);
            Tube(iron,new(0,.17f,0),new(0,.345f,0),.071f,24);
            for (int i=0;i<4;i++) Tube(steel,new(0,.201f+.025f*i,0),new(0,.212f+.025f*i,0),.076f,24);
            Vector2[] profile = { new(.319f,0), new(.319f,.018f), new(.296f,.028f),
                new(.289f,.066f),new(.231f,.14f),new(.158f,.191f),new(.086f,.208f),new(.07f,.222f) };
            for (int i=1;i<profile.Length;i++)
            {
                var a = profile[i-1]; var b = profile[i];
                Tube(enamel,Vector3.up*a.y,Vector3.up*b.y,a.x,40,b.x,false);
                Tube(paper,Vector3.up*b.y,Vector3.up*a.y,b.x-.003f,40,a.x-.003f,false);
            }
            Tube(iron,new(0,-.006f,0),new(0,.002f,0),.322f,40,.322f,false);
            Flush(shade);
        }
    }
}
