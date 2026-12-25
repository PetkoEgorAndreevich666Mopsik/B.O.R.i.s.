using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using static BORis.MiraMesh.Finish;

namespace BORis
{
    public sealed class DriveTestStand : MonoBehaviour
    {
        [SerializeField] Transform socket;
        [SerializeField] Transform spindle;
        [SerializeField] TextMesh display;
        [SerializeField, Min(.1f)] float duration = 2.4f;
        Workbench workbench;
        RobotRepair robot;
        Coroutine routine;
        Quaternion spindleRest;
        Vector3 returnPosition;
        Quaternion returnRotation;
        Transform adapter;
        Mesh frame, key;
        Material[] finish;
        Text screen;
        bool showingDrive;

        public Transform Socket => socket;
        public Collider StartButton { get; private set; }
        public RepairPart Part { get; private set; }
        public RepairPart LastTestedPart { get; private set; }
        public bool IsTesting => routine != null;
        public string Status => IsTesting ? "Стенд: проверка вращения… · ESC — отменить"
            : Part != null ? "Привод на стенде · ЛКМ по стенду — тест · ESC — вернуть"
            : LastTestedPart != null ? $"{LastTestedPart.DriveIdentity}: {LastTestedPart.StandObservation}"
            : "Стенд питает привод отдельно от робота. Перенесите сюда снятый привод";

        void Awake()
        {
            workbench = GetComponentInParent<Workbench>();
            if (spindle != null) spindleRest = spindle.localRotation;
            if (spindle != null) spindle.gameObject.SetActive(false);
        }

        void Update()
        {
            if (showingDrive) return;
            if (robot != null && (Part == null || !Part.isActiveAndEnabled || !robot.isActiveAndEnabled
                || workbench == null || workbench.Robot != robot || !workbench.IsOccupied)) Cancel();
            if (display != null) display.text = Readout(Part, IsTesting,
                LastTestedPart ? LastTestedPart.StandResult == DriveTestResult.Smooth : null, false);
        }

        static string Readout(bool loaded, bool testing, bool? passed, bool open, bool compact = false) =>
            testing ? "ВРАЩЕНИЕ…" : open ? "РУЧНАЯ ПРОБА"
            : loaded && compact && !RepairHUD.ShowControlHints ? "ГОТОВ К ПУСКУ"
            : loaded ? "ЛКМ — ТЕСТ"
            : compact && passed is true ? "РОВНОЕ\nВРАЩЕНИЕ"
            : compact && passed is false ? "ВРАЩЕНИЕ\nПРЕРЫВАЕТСЯ"
            : passed is true ? "РОВНОЕ ВРАЩЕНИЕ" : passed is false ? "ВРАЩЕНИЕ ПРЕРЫВАЕТСЯ"
            : "СТЕНД ПРИВОДА";

        // An articulated module has its own shaft and stays in its fixture after
        // the run. Use the same instrument without taking ownership of a RepairPart.
        public void ShowDrive(bool onPad, bool spinning, bool? lastPassed, bool open)
        {
            if (!showingDrive)
            {
                if (!adapter) BuildAdapter();
                adapter.gameObject.SetActive(true);
                showingDrive = true;
            }
            screen.text = Readout(onPad && !lastPassed.HasValue, spinning, lastPassed, onPad && open, true);
            StartButton.transform.localPosition = new Vector3(.187f, spinning ? .080f : .089f, 0);
            finish[(int)Copper].color = !onPad || open ? new Color(.46f, .52f, .48f)
                : spinning ? new Color(.93f, .47f, .12f) : new Color(1f, .74f, .31f);
        }

        public void ClearDrive()
        {
            if (!showingDrive) return;
            showingDrive = false;
            if (adapter) adapter.gameObject.SetActive(false);
        }

        void BuildAdapter()
        {
            adapter = new GameObject("Drive stand adapter").transform;
            adapter.SetParent(transform, false);

            // The prefab's front-facing TextMesh is intentionally disabled in
            // CoastalWorkshop. Leave it alone. Face the operator from the top,
            // 6 mm above the glass and to the left of the physical key.
            var panel = new GameObject("Drive stand LCD", typeof(Canvas)).GetComponent<Canvas>();
            panel.renderMode = RenderMode.WorldSpace;
            panel.transform.SetParent(adapter, false);
            panel.transform.SetLocalPositionAndRotation(new Vector3(-.056f, .076f, 0), Quaternion.Euler(90, 0, 0));
            panel.transform.localScale = Vector3.one * .0005f;
            ((RectTransform)panel.transform).sizeDelta = new Vector2(704, 340);
            screen = new GameObject("Drive status", typeof(Text)).GetComponent<Text>();
            screen.transform.SetParent(panel.transform, false);
            screen.rectTransform.sizeDelta = new Vector2(704, 340);
            screen.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            screen.fontStyle = FontStyle.Bold;
            screen.fontSize = 78;
            screen.alignment = TextAnchor.MiddleCenter;
            screen.color = new Color(.035f, .13f, .12f);
            screen.raycastTarget = false;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            finish = new Material[(int)Brass + 1];
            void Paint(MiraMesh.Finish slot, Color color)
            {
                finish[(int)slot] = new Material(shader) { name = slot.ToString(), color = color,
                    hideFlags = HideFlags.HideAndDontSave };
            }
            Paint(Ink, new Color(.07f, .14f, .15f));
            Paint(Copper, Color.white);
            Paint(Brass, new Color(.73f, .52f, .28f));

            // A 55 mm gap separates the rear edge of the instrument from the
            // wider module cradle. Pair the two with short contact rails.
            var fixedParts = new MiraMesh();
            foreach (int sign in new[] { -1, 1 })
            {
                float x = 27 + sign * 171;
                fixedParts.Box(Ink, x, 183, 36, 94, -15, 9, 3);
                fixedParts.Box(Brass, x, 183, 15, 94, 7, 13, 2);
            }
            fixedParts.Turn(Ink, 187, 0, 32, (49, 69), (49, 75), (46, 78), (0, 78));
            fixedParts.Turn(Brass, 187, 0, 32, (46, 78), (45, 80), (40, 80), (39, 78));
            frame = fixedParts.Build(adapter, "Drive stand contacts", finish);
            var cap = new MiraMesh();
            cap.Turn(Copper, 0, 0, 32, (37, -12), (37, -3), (34, 0), (0, 0));
            Vector3 corner = new(-10, 1, 17);
            cap.Quad(Ink, new(-10, 1, -17), corner, corner, new(18, 1, 0));
            key = cap.Build(adapter, "DriveStandStart", finish);
            var button = adapter.GetChild(adapter.childCount - 1).gameObject.AddComponent<BoxCollider>();
            // Rise above the broad hit box used to pick the instrument itself.
            button.center = new Vector3(0, .017f, 0);
            button.size = new Vector3(.107f, .066f, .107f);
            StartButton = button;
        }

        public bool CanLoad(RobotRepair owner, RepairPart part, out string reason)
        {
            reason = "";
            if (!isActiveAndEnabled || socket == null || workbench == null || !workbench.isActiveAndEnabled
                || !workbench.IsOccupied || owner == null || workbench.Robot != owner
                || !owner.Owns(part)) reason = "Стенд принимает только деталь текущего робота";
            else if (part.Kind != RepairPartKind.Drive) reason = "Стенд предназначен для привода";
            else if (Part != null || owner.IsOnDriveStand || owner.IsTesting) reason = "Дождитесь завершения текущей проверки";
            else if (part.IsInstalled && !owner.CanMove(part, out reason)) return false;
            else
                foreach (RepairTool tool in workbench.GetComponentsInChildren<RepairTool>())
                    if (tool.IsActive) { reason = "Сначала закончите работу инструментом"; break; }
            return reason.Length == 0;
        }

        public bool TryLoad(RobotRepair owner, RepairPart part, out string reason, Pose? pickup = null)
        {
            if (!CanLoad(owner, part, out reason)) return false;
            workbench.ReleaseInspectionPart(part);
            if (part.IsInstalled && !owner.TryPlace(part, false, out reason)) return false;
            Pose returnPose = pickup ?? (part.IsDragging ? part.PickupPose : new Pose(part.transform.position, part.transform.rotation));
            returnPosition = returnPose.position;
            returnRotation = returnPose.rotation;
            robot = owner;
            Part = part;
            owner.ActiveDriveStand = this;
            if (spindle != null) spindle.gameObject.SetActive(true);
            part.SetDragging(false);
            part.SetSupported(true);
            part.transform.SetPositionAndRotation(socket.position, socket.rotation);
            if (pickup.HasValue) WorkshopAudio.Play(WorkshopSound.PartInstall, .18f, socket.position);
            return true;
        }

        public bool RunTest(out string reason)
        {
            reason = "";
            if (!isActiveAndEnabled || Part == null || robot == null || !Part.isActiveAndEnabled
                || !robot.isActiveAndEnabled || robot.ActiveDriveStand != this) reason = "Перенесите снятый привод в гнездо стенда";
            else if (IsTesting) reason = "Проверка уже выполняется";
            if (reason.Length > 0) return false;
            WorkshopAudio.Play(WorkshopSound.StandStart, .22f, transform.position);
            routine = StartCoroutine(TestDrive());
            return true;
        }

        IEnumerator TestDrive()
        {
            float elapsed = 0f;
            float angle = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                bool turning = !Part.Faulty || Mathf.Repeat(elapsed, .8f) < .22f;
                if (turning) angle += Time.deltaTime * 240f;
                if (spindle != null) spindle.localRotation = spindleRest * Quaternion.AngleAxis(angle, Vector3.forward);
                Part.transform.position = socket.position + (Part.Faulty ? socket.right * Mathf.Sin(elapsed * 45f) * .004f : Vector3.zero);
                yield return null;
            }
            Part.StandResult = Part.Faulty ? DriveTestResult.Interrupted : DriveTestResult.Smooth;
            WorkshopAudio.Play(Part.Faulty ? WorkshopSound.StandFailed : WorkshopSound.StandPassed, .25f, transform.position);
            LastTestedPart = Part;
            routine = null;
            ReleasePart();
        }

        void ReleasePart()
        {
            if (Part != null)
            {
                Part.transform.SetPositionAndRotation(returnPosition, returnRotation);
                Part.RestorePose();
            }
            if (robot != null && robot.ActiveDriveStand == this) robot.ActiveDriveStand = null;
            Part = null;
            robot = null;
            if (spindle != null)
            {
                spindle.localRotation = spindleRest;
                spindle.gameObject.SetActive(false);
            }
        }

        public void Cancel()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            ReleasePart();
        }

        void OnApplicationFocus(bool focused) { if (!focused) Cancel(); }
        void OnDisable() { ClearDrive(); Cancel(); }

        void OnDestroy()
        {
            if (frame) Destroy(frame);
            if (key) Destroy(key);
            if (finish != null) foreach (var paint in finish) if (paint) Destroy(paint);
        }
    }
}
