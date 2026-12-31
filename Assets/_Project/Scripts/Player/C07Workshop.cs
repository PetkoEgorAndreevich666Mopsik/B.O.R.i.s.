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
            art.InstallGlazing(coast);
            art.InstallHeating(coast);
            art.Receiving();
            if (owner.BenchTarget && owner.BenchTarget.parent) art.joineryParts = LoadJoinery();
            bool openRack = art.joineryParts != null &&
                System.Array.Exists(art.joineryParts, part => part.name == "Stock_oak" && part.sharedMesh);
            WorkshopFurnishing.Build(root.transform,Resources.Load<Material>("C07Surfaces/Oak"),openRack);
            art.Lighting();
            art.MarineFinishes();
            art.Workstations();
            art.InstallNook();
            art.InstallMail();
            art.shop = owner.Window.GetComponentInChildren<EquipmentShop>(true);
            Transform desktop = art.IntakeNode("Место мастера", new(-5.17f,.86f,-3.39f));
            desktop.localRotation = Quaternion.Euler(0, -90, 0);
            art.shop.InstallConsole(desktop);
            art.shop.TicketFiled += art.StoreTicket;
        }

        void LateUpdate()
        {
            UpdateHeating();
            UpdateNook();
            if (ceiling && roof && ceiling.activeSelf == roof.forceRenderingOff)
                ceiling.SetActive(!roof.forceRenderingOff);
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
    }
}
