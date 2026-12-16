using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // The stock record outlives a visit. The drawer shows only its meshes, while
    // the workbench reuses the customer's one RepairPart and its original screw sockets.
    public sealed class SpareDriveDrawer : MonoBehaviour
    {
        WorkshopSession session;
        Workbench bench;
        RobotRepair owner;
        RepairPart spare;
        Collider pull, well;
        GameObject stock;
        Vector3 closed;
        bool open, movingPart;
        float slide;

        internal string MissingDriveHint => !session.RequiresSpareDrive || session.SpareDriveOnBench ? null
            : session.SpareDriveDelivered ? "Привод ПР-2 в ящике А-02 · справа под верстаком"
            : session.SpareDriveOrdered ? "Заберите коробку с ПР-2 у окна"
            : "Проверьте запас ПР-2 на терминале у окна";

        internal static void Prepare(WorkshopSession session, Workbench bench)
        {
            var trim = bench.transform.Find("Joinery");
            if (trim == null || bench.SpareDrawer != null) return;
            Transform face = null, handle = null, label = null;
            foreach (Transform child in trim)
            {
                if (child.localPosition.x <= 0f || child.localPosition.y < .72f) continue;
                if (child.name == "Tool drawer") face = child;
                else if (child.name == "Handle") handle = child;
                else if (child.name == "Label") label = child;
            }
            if (face == null || handle == null || label == null) return;
            var drawer = new GameObject("A-02").AddComponent<SpareDriveDrawer>();
            bench.SpareDrawer = drawer;
            drawer.session = session;
            drawer.bench = bench;
            drawer.transform.SetParent(trim, false);
            drawer.closed = drawer.transform.localPosition = face.localPosition;
            face.SetParent(drawer.transform);
            handle.SetParent(drawer.transform);
            label.SetParent(drawer.transform);
            drawer.BuildDrawer(face, label);
        }

        void BuildDrawer(Transform face, Transform label)
        {
            var enamel = face.GetComponent<Renderer>().sharedMaterial;
            var steel = transform.parent.Find("Drawer case").GetComponent<Renderer>().sharedMaterial;
            void Panel(Vector3 position, Vector3 size, Material material)
            {
                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name = "Tray";
                panel.transform.SetParent(transform, false);
                panel.transform.localPosition = position;
                panel.transform.localScale = size;
                panel.GetComponent<Renderer>().sharedMaterial = material;
                panel.GetComponent<Collider>().enabled = false;
                Destroy(panel.GetComponent<Collider>());
            }
            Panel(new(0, -.079f, .29f), new(.73f, .025f, .56f), steel);
            Panel(new(-.36f, 0, .29f), new(.02f, .16f, .56f), enamel);
            Panel(new(.36f, 0, .29f), new(.02f, .16f, .56f), enamel);
            Panel(new(0, 0, .56f), new(.73f, .16f, .02f), enamel);
            Panel(new(-.218f, -.042f, .26f), new(.035f, .055f, .36f), enamel);
            Panel(new(.218f, -.042f, .26f), new(.035f, .055f, .36f), enamel);
            var front = gameObject.AddComponent<BoxCollider>();
            front.center = new(0, 0, -.03f);
            front.size = new(.78f, .195f, .1f);
            pull = front;
            var inside = gameObject.AddComponent<BoxCollider>();
            inside.center = new(0, 0, .274f);
            inside.size = new(.69f, .155f, .49f);
            inside.enabled = false;
            well = inside;

            var canvas = new GameObject("Index", typeof(Canvas)).GetComponent<Canvas>();
            label.GetComponent<Renderer>().sharedMaterial = steel;
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.transform.SetParent(transform, false);
            canvas.transform.localPosition = label.localPosition + Vector3.back * .007f;
            canvas.transform.localScale = Vector3.one * .0005f;
            var text = new GameObject("Address", typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(canvas.transform, false);
            text.rectTransform.sizeDelta = new(252, 110);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 86;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new(1f, .87f, .56f);
            text.raycastTarget = false;
            text.text = "А-02";
        }

        internal bool InTransit => movingPart;
        bool Fitted => session.BobState?.Replacement ?? (spare != null && spare.IsInstalled);

        internal bool CanInteract(Collider target) => !movingPart && (target == pull ||
            target == well && well.enabled && open && bench.HasRobot && !bench.IsOccupied
            && session.RequiresSpareDrive && session.SpareDriveDelivered && spare != null
            && !Fitted && !spare.IsDragging && !spare.IsStowing && !owner.IsOnDriveStand);

        internal string ActionFor(Collider target)
        {
            if (movingPart) return session.SpareDriveOnBench ? "ПР-2 · на верстак" : "ПР-2 · в ящик";
            if (target == pull) return open ? "Закрыть ящик А-02" : "Открыть ящик А-02";
            if (!session.SpareDriveDelivered) return session.SpareDriveOrdered ? "ПР-2 в пути" : "Ящик А-02 пуст";
            if (!session.RequiresSpareDrive) return "Привод ПР-2 · 1 шт.";
            if (!bench.HasRobot) return "Поставьте Боба на верстак";
            if (Fitted) return "ПР-2 установлен";
            return session.SpareDriveOnBench ? "Убрать ПР-2 в ящик А-02" : "Выложить ПР-2 на верстак";
        }

        public bool Interact(Collider target, out string message)
        {
            message = "";
            if (!CanInteract(target)) return false;
            if (target == pull)
            {
                open = !open;
                WorkshopAudio.Play(WorkshopSound.HingeMotion, .24f, transform.position);
                return true;
            }
            bool take = !session.SpareDriveOnBench;
            if (!session.TryMoveSpareDrive(take, out message)) return false;
            if (stock == null) MakeStockModel();
            if (stock != null) StartCoroutine(Transfer(take));
            else SyncDrive();
            return true;
        }

        // The move is committed first. Only a display mesh crosses the lip of the
        // workbench, so an interrupted gesture reloads directly at its destination.
        IEnumerator Transfer(bool take)
        {
            if (take) SyncDrive();
            var onTable = session.BobState != null
                ? new Pose(bench.transform.TransformPoint(BobServiceRig.StockPlace), bench.transform.rotation * Quaternion.Euler(90,0,0))
                : new Pose(spare.transform.position, spare.transform.rotation);
            var inDrawer = new Pose(stock.transform.position, stock.transform.rotation);
            movingPart = true;
            spare.gameObject.SetActive(false);
            stock.SetActive(true);
            WorkshopAudio.Play(WorkshopSound.PartPickUp, .28f, take ? inDrawer.position : onTable.position);
            for (float elapsed = 0; elapsed < .46f && !bench.IsOccupied && bench.HasRobot; elapsed += Time.deltaTime)
            {
                float t = Mathf.SmoothStep(0, 1, take ? elapsed / .46f : 1 - elapsed / .46f);
                float lift = Mathf.Clamp01(t / .42f);
                var position = Vector3.Lerp(inDrawer.position, onTable.position, Mathf.SmoothStep(0, 1, (t - .29f) / .71f));
                position.y = Mathf.Lerp(inDrawer.position.y, onTable.position.y, lift)
                    + .19f * Mathf.Sin(Mathf.PI * t);
                stock.transform.SetPositionAndRotation(position, Quaternion.Slerp(inDrawer.rotation, onTable.rotation, t));
                yield return null;
            }
            stock.transform.SetPositionAndRotation(inDrawer.position, inDrawer.rotation);
            stock.SetActive(!take);
            movingPart = false;
            SyncDrive();
            WorkshopAudio.Play(WorkshopSound.PartInstall, .21f, take ? onTable.position : inDrawer.position);
        }

        internal void SyncDrive()
        {
            if (movingPart || !session.RequiresSpareDrive || !bench.HasRobot || bench.Robot != session.ActiveRobot) return;
            if (owner != bench.Robot)
            {
                owner = bench.Robot;
                owner.SpareDrawer = this;
                spare = System.Array.Find(owner.GetComponentsInChildren<RepairPart>(true),
                    p => p.Kind == RepairPartKind.Drive && !p.WasInitiallyInstalled);
            }
            if (spare == null || spare.IsInstalled || spare.gameObject.activeSelf == session.SpareDriveOnBench) return;
            spare.gameObject.SetActive(session.SpareDriveOnBench);
            if (session.SpareDriveOnBench) spare.ParkOnTray();
        }

        void LateUpdate()
        {
            if (movingPart) return;
            SyncDrive();
            if (bench.IsOccupied) open = false;
            float goal = open ? 1f : 0f;
            if (slide != goal)
            {
                slide = Mathf.MoveTowards(slide, goal, Time.deltaTime / .32f);
                transform.localPosition = closed + Vector3.back * (.54f * Mathf.SmoothStep(0, 1, slide));
                well.enabled = open && slide > .85f;
                if (slide == goal) WorkshopAudio.Play(WorkshopSound.FrameCatch, .2f, transform.position);
            }
            bool visible = slide > 0 && session.SpareDriveDelivered && !session.SpareDriveOnBench;
            if (visible && stock == null) MakeStockModel();
            if (stock != null && stock.activeSelf != visible) stock.SetActive(visible);
        }

        void MakeStockModel()
        {
            stock = MakeStockModel(session, transform);
            if (stock != null) stock.transform.localPosition = new(0, 0, .26f);
        }

        internal static GameObject MakeStockModel(WorkshopSession session, Transform parent)
        {
            foreach (var order in session.Orders)
            {
                if (order == null || order.OrderId != "B-001") continue;
                var drive = System.Array.Find(order.RobotPrefab.GetComponentsInChildren<RepairPart>(true),
                    p => p.Kind == RepairPartKind.Drive && !p.IsInstalled);
                if (drive == null) return null;
                var stock = new GameObject("ПР-2");
                stock.transform.SetParent(parent, false);
                stock.transform.localRotation = Quaternion.Euler(90, 0, 0);
                foreach (var source in drive.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!source.enabled || source.GetComponentInParent<ScrewFastener>(true) != null
                        || !source.TryGetComponent<MeshFilter>(out var filter)) continue;
                    var item = new GameObject(source.name, typeof(MeshFilter), typeof(MeshRenderer));
                    item.transform.SetParent(stock.transform, false);
                    item.transform.localPosition = drive.transform.InverseTransformPoint(source.transform.position);
                    item.transform.localRotation = Quaternion.Inverse(drive.transform.rotation) * source.transform.rotation;
                    item.transform.localScale = source.transform.lossyScale;
                    item.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    item.GetComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
                }
                return stock;
            }
            return null;
        }
    }
}
