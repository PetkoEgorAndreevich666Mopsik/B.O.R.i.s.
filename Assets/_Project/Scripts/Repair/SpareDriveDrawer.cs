using System.Collections;
using System.Collections.Generic;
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
        Collider pull, well, gearPocket;
        GameObject stock, wheel;
        Mesh wheelMesh, caseMesh;
        readonly Dictionary<string, Material> finishes = new();
        Vector3 closed;
        bool open, movingPart, movingGear;
        float slide;

        internal string MissingDriveHint => !session.RequiresSpareDrive || session.SpareDriveOnBench ? null
            : session.SpareDriveDelivered ? "ПР-2 в левом отсеке А-02 под верстаком"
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
            // A 380 mm drive and a 180 mm gear must fit side by side. Each
            // empty recess stays selectable for returning its own part.
            Panel(new(.078f, -.008f, .28f), new(.014f, .117f, .52f), enamel);
            Panel(new(.216f, -.062f, .26f), new(.223f, .009f, .27f), enamel);
            var front = gameObject.AddComponent<BoxCollider>();
            front.center = new(0, 0, -.03f);
            front.size = new(.78f, .195f, .1f);
            pull = front;
            var inside = gameObject.AddComponent<BoxCollider>();
            inside.center = new(-.138f, 0, .274f);
            inside.size = new(.418f, .155f, .49f);
            inside.enabled = false;
            well = inside;
            var pocket = new GameObject("Gear pocket").AddComponent<BoxCollider>();
            pocket.transform.SetParent(transform, false);
            pocket.transform.localPosition = new(.216f, 0, .274f);
            pocket.size = new(.258f, .155f, .49f);
            pocket.enabled = false;
            gearPocket = pocket;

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

            void Stencil(float x, string title)
            {
                var stamp = Instantiate(canvas, transform, false);
                stamp.name = title + " · маркировка";
                stamp.transform.SetLocalPositionAndRotation(new(x, -.065f, .483f), Quaternion.Euler(90, 0, 0));
                var print = stamp.GetComponentInChildren<Text>();
                print.rectTransform.sizeDelta = new(460, 104);
                print.fontSize = 66;
                print.text = title;
            }
            Stencil(-.138f, "ПР-2");
            Stencil(.216f, "ШЕСТЕРНЯ");
        }

        internal bool InTransit => movingPart;
        internal bool GearInTransit => movingGear;
        bool Fitted => session.BobState?.Replacement ?? (spare != null && spare.IsInstalled);
        bool GearFitted => session.BobState?.GearUsed == true;

        internal bool CanInteract(Collider target)
        {
            if (movingPart || movingGear) return false;
            if (target == pull) return true;
            if (!open || !well.enabled || !bench.HasRobot || bench.IsOccupied || !session.RequiresSpareDrive) return false;
            if (target == gearPocket) return session.SpareGearDelivered && !GearFitted;
            return target == well && session.SpareDriveDelivered && spare != null &&
                !Fitted && !spare.IsDragging && !spare.IsStowing && !owner.IsOnDriveStand;
        }

        internal string ActionFor(Collider target)
        {
            if (movingPart) return session.SpareDriveOnBench ? "ПР-2 · на верстак" : "ПР-2 · в ящик";
            if (movingGear) return session.SpareGearOnBench ? "Шестерня · на верстак" : "Шестерня · в ящик";
            if (target == pull) return open ? "Закрыть ящик А-02" : "Открыть ящик А-02";
            if (target == gearPocket)
            {
                if (GearFitted) return "Шестерня уже использована";
                if (session.SpareGearOrdered) return "Шестерня в пути";
                if (!session.SpareGearDelivered) return "Шестерни нет · закажите в терминале";
                if (!session.RequiresSpareDrive) return "Шестерня ПР-2 · 1 шт.";
                if (!bench.HasRobot) return "Поставьте Боба на верстак";
                return session.SpareGearOnBench ? "Убрать шестерню в ящик А-02" : "Выложить шестерню на верстак";
            }
            if (!session.SpareDriveDelivered) return session.SpareDriveOrdered ? "ПР-2 в пути" : "Привода нет · закажите в терминале";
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
            if (target == gearPocket)
            {
                bool toBench = !session.SpareGearOnBench;
                var gear = GearModel();
                if (!gear) { message = "Шестерня недоступна"; return false; }
                var place = OnTable(BobServiceRig.SpareGearPlace);
                if (!toBench && bench.Robot.TryGetComponent<BobCustomer>(out var bob))
                {
                    var loose = bob.Rig.Wheel(BobBenchState.GearKind.New);
                    if (loose.gameObject.activeInHierarchy) place = new Pose(loose.position, loose.rotation);
                }
                if (!session.TryMoveSpareGear(toBench, out message)) return false;
                movingGear = true;
                StartCoroutine(Transfer(gear, toBench, place));
                return true;
            }
            bool take = !session.SpareDriveOnBench;
            if (!session.TryMoveSpareDrive(take, out message)) return false;
            if (stock == null) DriveModel();
            if (take) SyncDrive();
            if (stock != null)
            {
                var place = session.BobState != null ? OnTable(BobServiceRig.StockPlace)
                    : new Pose(spare.transform.position, spare.transform.rotation);
                movingPart = true;
                spare.gameObject.SetActive(false);
                StartCoroutine(Transfer(stock, take, place));
            }
            else SyncDrive();
            return true;
        }

        Pose OnTable(Vector3 point) => new(bench.transform.TransformPoint(point),
            bench.transform.rotation * Quaternion.Euler(90, 0, 0));

        // The move is committed first. Only a display mesh crosses the lip of the
        // workbench, so an interrupted gesture reloads directly at its destination.
        IEnumerator Transfer(GameObject model, bool take, Pose onTable)
        {
            var inDrawer = new Pose(model.transform.position, model.transform.rotation);
            model.SetActive(true);
            WorkshopAudio.Play(WorkshopSound.PartPickUp, .28f, take ? inDrawer.position : onTable.position);
            for (float elapsed = 0; elapsed < .46f && !bench.IsOccupied && bench.HasRobot; elapsed += Time.deltaTime)
            {
                float t = Mathf.SmoothStep(0, 1, take ? elapsed / .46f : 1 - elapsed / .46f);
                float lift = Mathf.Clamp01(t / .42f);
                var position = Vector3.Lerp(inDrawer.position, onTable.position, Mathf.SmoothStep(0, 1, (t - .29f) / .71f));
                position.y = Mathf.Lerp(inDrawer.position.y, onTable.position.y, lift)
                    + .19f * Mathf.Sin(Mathf.PI * t);
                model.transform.SetPositionAndRotation(position, Quaternion.Slerp(inDrawer.rotation, onTable.rotation, t));
                yield return null;
            }
            model.transform.SetPositionAndRotation(inDrawer.position, inDrawer.rotation);
            model.SetActive(!take);
            movingPart = movingGear = false;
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
            if (movingPart || movingGear) return;
            SyncDrive();
            if (bench.IsOccupied) open = false;
            float goal = open ? 1f : 0f;
            if (slide != goal)
            {
                slide = Mathf.MoveTowards(slide, goal, Time.deltaTime / .32f);
                transform.localPosition = closed + Vector3.back * (.54f * Mathf.SmoothStep(0, 1, slide));
                well.enabled = gearPocket.enabled = open && slide > .85f;
                if (slide == goal) WorkshopAudio.Play(WorkshopSound.FrameCatch, .2f, transform.position);
            }
            bool visible = slide > 0 && session.SpareDriveDelivered && !session.SpareDriveOnBench;
            if (visible && stock == null) DriveModel();
            if (stock != null && stock.activeSelf != visible) stock.SetActive(visible);
            bool showGear = slide > 0 && session.SpareGearDelivered && !session.SpareGearOnBench && !GearFitted;
            if (showGear && !wheel) GearModel();
            if (wheel && wheel.activeSelf != showGear) wheel.SetActive(showGear);
        }

        // The drawer outlives the customer. Its display meshes and the parcel
        // must not reference materials destroyed when Bob leaves the workshop.
        Material Finish(string name, Color color)
        {
            if (!finishes.TryGetValue(name, out var material))
                finishes.Add(name, material = BobServiceRig.MakeSurface(name, color));
            return material;
        }

        MeshFilter[] Parts()
        {
            foreach (var order in session.Orders)
                if (order && order.OrderId == "B-001" && order.ServiceModel)
                    return order.ServiceModel.GetComponentsInChildren<MeshFilter>(true);
            return System.Array.Empty<MeshFilter>();
        }

        Transform Display(MeshFilter part, Transform parent)
        {
            var item = new GameObject(part.name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(parent, false);
            var mesh = part.sharedMesh;
            if (part.name == "Gear") mesh = wheelMesh ??= BobGearMesh.Replacement(mesh);
            if (part.name == "Drive") mesh = caseMesh ??= BobGearMesh.WithoutChip(mesh);
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            item.GetComponent<MeshRenderer>().sharedMaterials = System.Array.ConvertAll(
                part.GetComponent<MeshRenderer>().sharedMaterials, paint => Finish(paint.name, paint.color));
            return item.transform;
        }

        GameObject DriveModel()
        {
            if (stock) return stock;
            var parts = Parts();
            var drive = System.Array.Find(parts, part => part.name == "Drive");
            if (!drive) return null;
            var body = Display(drive, transform);
            body.name = "ПР-2";
            body.SetLocalPositionAndRotation(new(-.138f, -.005f, .245f), Quaternion.Euler(90, 0, 0));
            foreach (var source in parts)
            {
                if (source.name is not ("Gear" or "Pinion" or "DriveLid")) continue;
                var child = Display(source, body);
                child.SetLocalPositionAndRotation(drive.transform.InverseTransformPoint(source.transform.position),
                    Quaternion.Inverse(drive.transform.rotation) * source.transform.rotation);
                if (source.name == "DriveLid")
                    BobServiceRig.AttachSeal(child, Finish("Seal", BobServiceRig.SealColor));
            }
            stock = body.gameObject;
            stock.SetActive(false);
            return stock;
        }

        GameObject GearModel()
        {
            if (wheel) return wheel;
            var source = System.Array.Find(Parts(), part => part.name == "Gear");
            if (!source) return null;
            wheel = Display(source, transform).gameObject;
            wheel.name = "Шестерня";
            wheel.transform.SetLocalPositionAndRotation(new(.216f, -.033f, .26f), Quaternion.Euler(90, 0, 0));
            wheel.SetActive(false);
            return wheel;
        }

        internal GameObject MakeParcelPart(Transform parent, bool gear)
        {
            var model = gear ? GearModel() : DriveModel();
            return model ? Instantiate(model, parent, false) : null;
        }

        void OnDestroy()
        {
            if (wheelMesh) Destroy(wheelMesh);
            if (caseMesh) Destroy(caseMesh);
            foreach (var paint in finishes.Values) Destroy(paint);
        }
    }
}
