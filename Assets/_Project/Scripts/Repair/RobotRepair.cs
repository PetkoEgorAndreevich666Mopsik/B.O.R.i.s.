using System.Collections;
using UnityEngine;

namespace BORis
{
    public enum RobotTestResult { NotTested, Faulty, Passed }
    public enum ArmObservation { NotTested, NoMovement, Stuttering, FullMovement }

    public sealed partial class RobotRepair : MonoBehaviour
    {
        [SerializeField] RepairPart cover;
        [SerializeField] RepairPart[] drives = System.Array.Empty<RepairPart>();
        [SerializeField] RepairConnector connector;
        [SerializeField] Transform shoulder;
        [SerializeField] Transform inspectionPivot;
        [SerializeField] SolderJoint solderJoint;
        [SerializeField, Min(.1f)] float testDuration = 1.8f;
        Coroutine testRoutine;
        Quaternion restingShoulder;
        Transform serviceHead;
        Quaternion restingHead;
        ScrewTray screwTray;

        public bool IsTesting => testRoutine != null;
        public bool IsIntroduction { get; internal set; }
        public bool PowerObserved { get; private set; }
        public RobotPower Power
        {
            get
            {
                // Workshop supply stays on. The yellow plug isolates the arm only.
                var drive = InstalledDrive;
                return new RobotPower(inputConnected: true,
                    armConnected: connector != null && connector.IsConnected,
                    driveReady: drive != null && !drive.Faulty && FullyTightened(drive),
                    service: IsIntroduction && TestResult != RobotTestResult.Passed);
            }
        }
        public bool HasDrivePower => Power.DrivePowered;
        public string PowerStatus => !connector.IsConnected ? "Питание отключено"
            : !HasDrivePower ? "На приводе нет питания" : "Питание есть";
        public DriveTestStand ActiveDriveStand { get; internal set; }
        public bool IsOnDriveStand => ActiveDriveStand != null;
        public ArmObservation LastArmObservation { get; private set; }
        public string ArmObservationText => LastArmObservation == ArmObservation.NoMovement ? "Рука не начинает движение"
            : LastArmObservation == ArmObservation.Stuttering ? "Рука дёргается, полный жест не выполнен"
            : LastArmObservation == ArmObservation.FullMovement ? "Рука плавно выполняет полный жест" : "Рука ещё не проверена";
        public RobotTestResult TestResult { get; private set; }
        public bool IsFunctional => InstalledDrive != null && !InstalledDrive.Faulty
            && (solderJoint == null || solderJoint.IsRepaired);
        public SolderJoint SolderJoint => solderJoint;
        public Transform InspectionPivot => inspectionPivot;
        public bool JointFaultFound { get; private set; }
        public DirtPatch[] DirtPatches { get; private set; }
        public RepairPart InspectedDrive { get; private set; }
        public bool HasInspectedDrive => InspectedDrive != null;
        public bool DriveFaultFound => System.Array.Exists(drives, d => d != null && d.StandResult == DriveTestResult.Interrupted);
        internal SpareDriveDrawer SpareDrawer { get; set; }
        internal string MissingDriveHint => SpareDrawer != null ? SpareDrawer.MissingDriveHint : null;

        public string Findings
        {
            get
            {
                string facts = LastArmObservation != ArmObservation.NotTested ? ArmObservationText : "";
                if (IsMira && (StickerLifted || ShoulderDirt.IsClean))
                    facts = StickerLifted ? "У кораблика отошёл уголок." : "Жёлтый кораблик держится.";
                if (IsMira && TestResult == RobotTestResult.Passed) facts += "\nПлечо осмотрено. Песка нет.";
                if (IsIntroduction)
                {
                    if (!cover.IsInstalled && !(HasDrivePower && LastProbe == ArmProbe.Silent)
                        && !(connector.IsConnected && !HasDrivePower && LastProbe == ArmProbe.NoPower))
                        facts += "\n" + PowerStatus;
                    if (LastProbe != ArmProbe.None && TestResult != RobotTestResult.Passed)
                        facts += "\nПоследняя проба · " + ProbeReading;
                }
                foreach (RepairPart drive in drives)
                    if (drive != null && drive.StandResult != DriveTestResult.NotTested)
                        facts += $"\n{drive.DriveIdentity}: {drive.StandObservation}";
                if (InspectedDrive != null && InspectedDrive == InstalledDrive && InspectedDrive.StandResult == DriveTestResult.NotTested)
                    facts += $"\n{InspectedDrive.DriveIdentity}: видимых повреждений нет";
                if (JointFaultFound && solderJoint != null)
                    facts += solderJoint.IsRepaired ? "\nКонтакт восстановлен" : "\nНа дорожке контакта виден разрыв";
                return facts.Length > 0 ? facts.TrimStart('\n') : "Причина пока неизвестна.";
            }
        }

        public string DiagnosisHelp(int level)
        {
            if (level <= 0) return "Помощь открывается только по вашему запросу.";
            if (IsIntroduction) return IntroductionAdvice(level);
            if (level == 1) return "Куда смотреть: сравните движение руки и состояние цепи от платы к мотору. Для осмотра внутренних узлов откройте крышку.";
            if (level == 2) return "Что проверить: стенд питает снятый привод независимо от платы. Ровное вращение исключает заедание этого привода. Осмотрите доступную дорожку контакта.";
            if (InstalledDrive == null && MissingDriveHint != null) return MissingDriveHint;
            if (InstalledDrive == null)
                return "Решение: установите запасной привод и закрепите его винтами. Если на дорожке контакта есть разрыв, восстановите его паяльником при отключённом разъёме. Подключите разъём, соберите корпус и повторите тест руки.";
            if (InstalledDrive != null && InstalledDrive.Faulty)
                return "Решение: отключите разъём, снимите привод и установите запасной. Закрепите его, подключите разъём, соберите корпус и повторите тест руки.";
            if (solderJoint != null && !solderJoint.IsRepaired)
                return "Решение: отключите разъём и проведите паяльником по всей дорожке контакта. Подключите разъём, соберите корпус и повторите тест руки.";
            return "Соберите робота и выполните тест руки. Если заказ требует очистки, очистите все указанные участки до 90%.";
        }

        public string PartLabel(RepairPart part) => part != null
            ? part.Kind == RepairPartKind.Drive ? part.DriveIdentity : part.DisplayName
            : "";

        public bool InspectDrive(RepairPart part)
        {
            if (!Owns(part) || IsTesting || IsOnDriveStand || cover == null || cover.IsInstalled
                || part.Kind != RepairPartKind.Drive || !part.IsInstalled) return false;
            InspectedDrive = part;
            return true;
        }

        public bool InspectJoint(SolderJoint joint)
        {
            if (joint == null || joint != solderJoint || !joint.isActiveAndEnabled || !isActiveAndEnabled
                || IsTesting || IsOnDriveStand || cover == null || cover.IsInstalled) return false;
            JointFaultFound |= !joint.IsRepaired;
            return true;
        }

        void Awake()
        {
            if (inspectionPivot != null)
                foreach (Transform child in inspectionPivot.GetComponentsInChildren<Transform>())
                    if (child.name == "Head") { serviceHead = child; restingHead = child.localRotation; break; }
            if (shoulder != null) restingShoulder = shoulder.localRotation;
            DirtPatches = GetComponentsInChildren<DirtPatch>(true);
        }

        public bool CheckCleaning(out string reason)
        {
            reason = "";
            if (DirtPatches.Length == 0) reason = "Не найдены поверхности для проверки очистки";
            foreach (DirtPatch patch in DirtPatches)
                if (patch == null || !patch.isActiveAndEnabled || !patch.IsClean)
                {
                    reason = patch != null ? $"Завершите очистку: {patch.DisplayName}" : "Поверхность для очистки недоступна";
                    break;
                }
            return reason.Length == 0;
        }

        public RepairPart Cover => cover;

        // Zone bits follow BorisIntroductionRobot's prefab hierarchy. Keep existing zones in order.
        internal int CompletedIntroductionZones
        {
            get
            {
                int completed = 0;
                for (int i = 0; i < Mathf.Min(31, DirtPatches.Length); i++)
                    if (DirtPatches[i].IsClean) completed |= 1 << i;
                return completed;
            }
        }

        internal void RestoreIntroductionCleaning(int completed, bool coverParked)
        {
            for (int i = 0; i < Mathf.Min(31, DirtPatches.Length); i++)
                if ((completed & (1 << i)) != 0) DirtPatches[i].RestoreClean();
            if (!coverParked) return;
            foreach (ScrewFastener screw in cover.Screws)
                if (screw.Turn(-float.MaxValue) != 0f && screw.IsRemoved) ScrewTray.Collect(screw, playSound: false);
            cover.Place(false, false);
            cover.ParkOnTray();
        }

        public ScrewTray ScrewTray => screwTray != null ? screwTray : screwTray = GetComponentInChildren<ScrewTray>(true);
        public RepairConnector Connector => connector;
        public RepairPart InstalledDrive
        {
            get
            {
                foreach (RepairPart drive in drives)
                    if (drive != null && drive.IsInstalled) return drive;
                return null;
            }
        }

        public bool CanTurn(ScrewFastener screw, out string reason)
        {
            if (!CanAccessScrew(screw, out reason)) return false;
            if (screw.IsRemoved) reason = "Сначала вставьте винт: нажмите на силуэт";
            else if (ScrewTray == null) reason = "Лоток крепежа недоступен";
            return reason.Length == 0;
        }

        bool CanAccessScrew(ScrewFastener screw, out string reason)
        {
            reason = "";
            if (screw == null || !screw.isActiveAndEnabled || !isActiveAndEnabled || screw.GetComponentInParent<RobotRepair>() != this)
                reason = "Винт недоступен";
            else if (IsTesting) reason = "Дождитесь окончания теста руки";
            else if (IsIntroduction && SeatedLimbs != 0) reason = "Корпус собран · завершите наружные швы";
            else if (IsOnDriveStand) reason = "Сначала верните привод со стенда · ESC";
            else
            {
                RepairPart part = screw.GetComponentInParent<RepairPart>();
                if (part != null && !part.IsInstalled) reason = "Сначала установите деталь в робота";
                else if (part != null && part.GuideDepth > 0f) reason = "Совместите отверстия крышки";
                else if (part != null && part.Kind == RepairPartKind.Drive && cover != null && cover.IsInstalled)
                    reason = "Сначала снимите крышку";
                else if (IsIntroduction && part != null && part.Kind == RepairPartKind.Drive && connector.IsConnected)
                    reason = "Сначала отсоедините разъём";
            }
            return reason.Length == 0;
        }

        public bool CanInsertScrew(ScrewFastener screw, out string reason)
        {
            if (!CanAccessScrew(screw, out reason)) return false;
            if (!screw.IsRemoved) reason = "Винт уже установлен";
            else if (ScrewTray == null || ScrewTray.Count == 0) reason = "В лотке нет винтов";
            return reason.Length == 0;
        }

        public bool TryInsertScrew(ScrewFastener screw, out string reason)
        {
            if (!CanInsertScrew(screw, out reason) || !ScrewTray.TryTake()) return false;
            screw.Insert();
            InvalidateTest();
            if (cover != null && screw.GetComponentInParent<RepairPart>() == cover) cover.RefreshRelease();
            return true;
        }

        public float Turn(ScrewFastener screw, float clockwiseDegrees)
        {
            if (!CanTurn(screw, out _)) return 0f;
            float applied = screw.Turn(clockwiseDegrees);
            if (Mathf.Abs(applied) > .0001f)
            {
                if (screw.IsRemoved) ScrewTray.Collect(screw);
                if (screw.IsRemoved || screw.IsTight) WorkshopAudio.Play(WorkshopSound.ScrewComplete, .18f, screw.transform.position);
                InvalidateTest();
                if (cover != null && screw.GetComponentInParent<RepairPart>() == cover) cover.RefreshRelease();
            }
            return applied;
        }

        public bool CanClean(DirtPatch patch, out string reason)
        {
            reason = "";
            if (!isActiveAndEnabled || patch == null || !patch.isActiveAndEnabled || patch.GetComponentInParent<RobotRepair>() != this)
                reason = "Поверхность недоступна";
            else if (IsTesting) reason = "Дождитесь окончания теста руки";
            else if (IsOnDriveStand) reason = "Сначала верните привод со стенда · ESC";
            else if (patch.RequiresOpenCover && cover != null && cover.IsInstalled)
                reason = "Сначала снимите крышку";
            return reason.Length == 0;
        }

        public bool CanSolder(SolderJoint joint, WorkshopSession session, out string reason)
        {
            reason = "";
            if (!isActiveAndEnabled || joint == null || joint != solderJoint || !joint.isActiveAndEnabled
                || joint.GetComponentInParent<RobotRepair>() != this) reason = "Контакт недоступен";
            else if (session == null || !session.isActiveAndEnabled || !session.CanOfferSolderingOrders)
                reason = "Сначала приобретите паяльную станцию";
            else if (session.ActiveOrder == null || session.ActiveRobot != this) reason = "Этот робот не относится к текущему заказу";
            else if (IsTesting) reason = "Дождитесь окончания теста руки";
            else if (IsOnDriveStand) reason = "Сначала верните привод со стенда · ESC";
            else if (cover == null || cover.IsInstalled) reason = "Сначала снимите крышку";
            else if (connector == null || connector.IsConnected) reason = "Перед пайкой отсоедините разъём";
            else if (joint.IsRepaired) reason = "Контакт уже восстановлен";
            return reason.Length == 0;
        }

        public int SolderStroke(SolderJoint joint, WorkshopSession session, float from, float to)
        {
            if (!CanSolder(joint, session, out _)) return 0;
            int added = joint.ApplyStroke(from, to);
            if (added > 0)
            {
                JointFaultFound = true;
                InvalidateTest();
                if (joint.IsRepaired) WorkshopAudio.Play(WorkshopSound.SolderComplete, .34f);
            }
            return added;
        }

        internal bool Owns(RepairPart part) => part != null && part.isActiveAndEnabled && isActiveAndEnabled
            && part.GetComponentInParent<RobotRepair>() == this
            && (part == cover || System.Array.IndexOf(drives, part) >= 0)
            && part.InstallationAnchor != null && part.TrayAnchor != null;

        internal ScrewFastener LastCoverScrew()
        {
            if (!IsIntroduction || !Owns(cover) || !cover.IsInstalled || IsTesting || IsOnDriveStand || SeatedLimbs != 0) return null;
            ScrewFastener last = null;
            foreach (var screw in cover.Screws)
            {
                if (screw.IsRemoved) continue;
                if (last != null) return null;
                last = screw;
            }
            return last;
        }

        public bool CanMove(RepairPart part, out string reason)
        {
            reason = "";
            if (!Owns(part)) reason = "Деталь недоступна";
            else if (part.IsStowing) reason = "Дождитесь укладки детали";
            else if (IsTesting) reason = "Дождитесь окончания теста руки";
            else if (IsOnDriveStand) reason = "Сначала верните привод со стенда · ESC";
            else if (part.IsInstalled && part.Kind == RepairPartKind.Drive && cover.IsInstalled) reason = "Сначала снимите крышку";
            else if (part.IsInstalled && part.Kind == RepairPartKind.Drive && connector.IsConnected) reason = "Сначала отсоедините разъём";
            else if (part.IsInstalled)
            {
                int remaining = 0;
                foreach (ScrewFastener screw in part.Screws) if (!screw.IsLoose) remaining++;
                if (remaining > 0) reason = $"Освободите винты: осталось {remaining}";
            }
            return reason.Length == 0;
        }

        public bool CanPlace(RepairPart part, bool inRobot, out string reason)
        {
            if (!CanMove(part, out reason)) return false;
            if (inRobot)
            {
                if (part.Kind == RepairPartKind.Drive && cover.IsInstalled)
                    reason = "Сначала снимите крышку";
                else if (part.Kind == RepairPartKind.Drive && connector.IsConnected)
                    reason = "Сначала отсоедините разъём";
                else if (part.Kind == RepairPartKind.Drive && InstalledDrive != null && InstalledDrive != part)
                    reason = "Место занято: сначала извлеките установленный привод";
                else if (part.Kind == RepairPartKind.Cover && InstalledDrive == null)
                    reason = "Сначала установите привод";
                else if (part.Kind == RepairPartKind.Cover && !FullyTightened(InstalledDrive))
                    reason = "Сначала затяните оба винта привода";
                else if (part.Kind == RepairPartKind.Cover && !connector.IsConnected)
                    reason = "Сначала подключите разъём";
            }
            return reason.Length == 0;
        }

        public bool TryPlace(RepairPart part, bool inRobot, out string reason)
            => TryPlace(part, inRobot, out reason, false);

        internal bool TryPlace(RepairPart part, bool inRobot, out string reason, bool guided)
        {
            if (!CanPlace(part, inRobot, out reason)) return false;
            if (part.IsInstalled != inRobot) InvalidateTest();
            if (IsIntroduction && part.Kind == RepairPartKind.Drive && !inRobot) PowerObserved = false;
            part.Place(inRobot, playSound: !guided, guided: guided);
            return true;
        }

        public bool CanToggleConnection(RepairConnector target, out string reason)
        {
            reason = "";
            if (!isActiveAndEnabled || target == null || target != connector || !target.isActiveAndEnabled)
                reason = "Разъём недоступен";
            else if (IsTesting) reason = "Дождитесь окончания теста руки";
            else if (IsOnDriveStand) reason = "Сначала верните привод со стенда · ESC";
            else if (cover.IsInstalled) reason = "Сначала снимите крышку";
            else if (InstalledDrive == null) reason = "Сначала установите привод";
            else if (!connector.IsConnected && !FullyTightened(InstalledDrive)) reason = "Сначала затяните оба винта привода";
            return reason.Length == 0;
        }

        public bool ToggleConnection(RepairConnector target, out string reason)
            => ToggleConnection(target,out reason,null);

        internal bool ToggleConnection(RepairConnector target, out string reason, MasterPresence hands)
        {
            if (!CanToggleConnection(target, out reason)) return false;
            InvalidateTest();
            connector.SetConnected(!connector.IsConnected);
            if (IsIntroduction && HasDrivePower) PowerObserved = true;
            if (!hands || !hands.BeginPlug(connector)) connector.Click();
            return true;
        }

        public bool CanRunTest(out string reason) => IsIntroduction && TestResult == RobotTestResult.Passed
            ? CanWalk(out reason) : CheckAssembly(true, out reason);

        public bool CanTransport(out string reason) => CheckAssembly(false, out reason);

        bool CheckAssembly(bool forTest, out string reason)
        {
            reason = "";
            if (!isActiveAndEnabled || cover == null || forTest && (shoulder == null || connector == null))
                reason = forTest ? "Тест недоступен" : "Корпус недоступен для переноса";
            else if (IsTesting) reason = "Тест руки уже выполняется";
            else if (IsOnDriveStand) reason = "Сначала верните привод со стенда · ESC";
            else if (InstalledDrive == null) reason = "Сначала установите привод";
            else if (!FullyTightened(InstalledDrive)) reason = "Сначала затяните оба винта привода";
            else if (forTest && !connector.IsConnected) reason = "Сначала подключите разъём";
            else if (forTest && IsIntroduction && !cover.IsInstalled) return true;
            else if (!cover.IsInstalled) reason = "Сначала установите крышку";
            else if (!FullyTightened(cover)) reason = "Сначала затяните четыре винта крышки";
            else if (forTest && (IsIntroduction || IsMira) && !CheckCleaning(out reason)) return false;
            return reason.Length == 0;
        }

        public bool RunTest(out string reason)
        {
            if (IsIntroduction && TestResult == RobotTestResult.Passed) return TryWalk(out reason);
            if (!CanRunTest(out reason)) return false;
            InvalidateTest();
            if (IsMira)
            {
                testRoutine = StartCoroutine(InspectShoulder());
                return true;
            }
            WorkshopAudio.Play(WorkshopSound.TestStart, .24f);
            testRoutine = StartCoroutine(IsIntroduction && (!cover.IsInstalled || !IsFunctional) ? ProbeArm() : TestArm());
            return true;
        }

        public void ShowServiceGesture(float progress)
        {
            if (shoulder == null || IsTesting) return;
            if (IsMira)
            {
                PoseMiraArm(progress, true);
                return;
            }
            float gesture = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);
            float angle = IsFunctional ? 55f * gesture
                : solderJoint == null || solderJoint.IsRepaired ? 7f * Mathf.Sin(progress * 45f) * gesture : 0f;
            shoulder.localRotation = restingShoulder * Quaternion.AngleAxis(angle, Vector3.forward);
        }

        public void FaceServiceVisitor(Vector3 position)
        {
            if (serviceHead == null) return;
            Vector3 direction = serviceHead.parent.InverseTransformDirection(position - serviceHead.position);
            float yaw = Mathf.Clamp(-Mathf.Atan2(direction.x, -direction.z) * Mathf.Rad2Deg, -28f, 28f);
            float pitch = Mathf.Clamp(Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg, -14f, 14f);
            serviceHead.localRotation = Quaternion.Slerp(serviceHead.localRotation, Quaternion.Euler(pitch, yaw, 0f) * restingHead,
                1f - Mathf.Exp(-7f * Time.deltaTime));
        }

        public void ResetServicePose()
        {
            ShowServiceGesture(0f);
            if (serviceHead != null) serviceHead.localRotation = restingHead;
        }

        IEnumerator TestArm()
        {
            bool functional = IsFunctional;
            bool powered = solderJoint == null || solderJoint.IsRepaired;
            float elapsed = 0f;
            while (elapsed < testDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / testDuration);
                float angle = functional ? 65f * Mathf.SmoothStep(0f, 1f, progress)
                    : powered ? 7f * Mathf.Sin(elapsed * 32f) * Mathf.Sin(progress * Mathf.PI) : 0f;
                shoulder.localRotation = restingShoulder * Quaternion.AngleAxis(angle, Vector3.forward);
                yield return null;
            }
            shoulder.localRotation = restingShoulder * Quaternion.AngleAxis(functional ? 65f : 0f, Vector3.forward);
            if (IsIntroduction && functional) yield return Awaken();
            TestResult = functional ? RobotTestResult.Passed : RobotTestResult.Faulty;
            LastArmObservation = functional ? ArmObservation.FullMovement : powered ? ArmObservation.Stuttering : ArmObservation.NoMovement;
            testRoutine = null;
            if (!functional) WorkshopAudio.Play(WorkshopSound.TestFailed, .26f);
        }

        void InvalidateTest()
        {
            if (IsIntroduction) ResetAwakening();
            TestResult = RobotTestResult.NotTested;
            // Keep a visitor's failed measurement in the journal while trying a different assembly.
            if (IsIntroduction || LastArmObservation == ArmObservation.FullMovement)
                LastArmObservation = ArmObservation.NotTested;
            if (shoulder != null) shoulder.localRotation = restingShoulder;
            if (IsMira) ResetServicePose();
        }

        public void CancelTest()
        {
            if (!IsTesting) return;
            StopCoroutine(testRoutine);
            ResetProbeWrist();
            IsProbing = false;
            testRoutine = null;
            InvalidateTest();
        }

        void OnDisable()
        {
            if (IsIntroduction) EndBorisSpeech();
            if (ActiveDriveStand != null) ActiveDriveStand.Cancel();
            CancelTest();
        }

        public static bool FullyTightened(RepairPart part)
        {
            if (part == null) return false;
            foreach (ScrewFastener screw in part.Screws) if (!screw.IsTight) return false;
            return true;
        }

        public string IntroductionHint
        {
            get
            {
                if (IsTesting) return "Проверка руки…";
                if (speaking != null) return VisibleSubtitle;
                if (HasSpoken) return AssemblyPrompt;
                if (CanTalk) return "ЛКМ по голове · Поговорить";
                if (!CheckCleaning(out string cleaning)) return cleaning;
                var drive = InstalledDrive;
                if (cover.IsInstalled)
                {
                    if (NeedsOpenInspection)
                        return cover.IsReleased ? "Снимите крышку" : "Осмотрите узел под крышкой";
                    return FullyTightened(cover) ? "Нажмите треугольник · Проверить руку" : "Вставьте и затяните винты крышки";
                }
                if (drive == null) return "Установите привод в гнездо";
                if (drive.WasInitiallyInstalled && !connector.IsConnected)
                    return CanMove(drive, out _) ? "ЛКМ · Снять привод" : "Для снятия освободите оба винта";
                if (!FullyTightened(drive)) return "Привод на месте · вставьте и затяните оба винта";
                if (!connector.IsConnected)
                    return LastProbe == ArmProbe.Silent && !solderJoint.IsRepaired
                        ? "Питание отключено · выясните причину сбоя" : "Подключите жёлтый разъём";
                if (!HasDrivePower) return "На приводе нет питания · сравните приводы";
                if (LastProbe == ArmProbe.Response) return "Рука отвечает · верните крышку";
                if (LastProbe == ArmProbe.Silent && !solderJoint.IsRepaired)
                    return "Питание есть · рука не отвечает\nВыясните, почему нет связи";
                return "Питание есть · треугольник — проба руки";
            }
        }

        public string AssemblyHint
        {
            get
            {
                if (IsMira && IsTesting) return "Мира осматривает плечо…";
                if (IsTesting) return "Проверка руки… дождитесь результата";
                if (IsOnDriveStand) return ActiveDriveStand.Status;
                if (IsIntroduction) return IntroductionHint;
                if (IsMira && CanRunTest(out _)) return TestResult == RobotTestResult.Passed
                    ? "Плечо осмотрено. Можно нести Миру к окну." : ShoulderHint(false);
                if (TestResult == RobotTestResult.Passed) return "РЕМОНТ ЗАВЕРШЁН: рука исправна. Можно начать новый ремонт";
                if (TestResult == RobotTestResult.Faulty && !DriveFaultFound && !JointFaultFound)
                    return "Тест не пройден. Снимите крышку и осмотрите узел";
                RepairPart drive = InstalledDrive;
                if (cover.IsInstalled)
                    return cover.IsReleased ? "Вытяните свободную крышку рукой и отпустите на стол"
                        : drive != null && !drive.Faulty && (solderJoint == null || solderJoint.IsRepaired)
                        ? FullyTightened(cover) ? "Сборка завершена: нажмите кнопку с треугольником" : "Вставьте винты крышки по силуэтам и затяните их"
                        : "Освободите винты сервисной крышки, чтобы осмотреть узел";
                if (drive == null) return MissingDriveHint ?? "Установите подходящий привод со стола в робота";
                if (drive.Faulty && drive.StandResult == DriveTestResult.NotTested)
                    return "Проверьте снятый привод на стенде: отключите разъём и освободите оба винта";
                if (drive.Faulty) return connector.IsConnected ? "Рукой отсоедините разъём справа от привода"
                    : "Освободите оба винта привода и извлеките его рукой";
                if (solderJoint != null && !solderJoint.IsRepaired)
                    return !JointFaultFound ? "Осмотрите открытый узел: привод и дорожку контакта под ним"
                        : connector.IsConnected ? "Отсоедините разъём перед пайкой"
                        : "Удерживайте ЛКМ и проведите по всей дорожке";
                if (!FullyTightened(drive)) return "Вставьте оба винта привода по силуэтам и затяните их";
                return connector.IsConnected ? "Верните крышку со стола на робота" : "Рукой подключите разъём";
            }
        }
    }
}
