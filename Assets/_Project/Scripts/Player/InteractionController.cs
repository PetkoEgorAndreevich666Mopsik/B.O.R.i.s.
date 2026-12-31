using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BORis
{
    [RequireComponent(typeof(PlayerController))]
    public sealed partial class InteractionController : MonoBehaviour
    {
        [SerializeField] InputActionAsset input;
        [SerializeField] float reach = 3f;
        [SerializeField] Text hint;
        [SerializeField] Button exitButton;
        [SerializeField] Button restartButton;
        [SerializeField] Button alignInspectionButton;
        [SerializeField] RepairHUD repairHUD;
        [SerializeField] WorkshopSession session;
        [SerializeField] Text workshopProgress;
        [SerializeField] Text saveStatus;
        PlayerController player;
        MasterPresence master;
        InputActionAsset actions;
        InputActionMap shop;
        InputActionMap bench;
        InputAction move, look, interact, cancel;
        bool waitForPrimaryRelease;
        IntakeCard card;
        public bool ReadingCard => card != null && card.Visible;
        bool ShowingCoast => session != null && session.IsBorisWalking && session.ActiveRobot.Walk.ShowingCoast;
        RobotRepair pointedRobot;
        RobotRepair carryCandidate;
        float carryPressedAt;
        bool carryAttempted;
        ServiceWindow pointedWindow;
        WorkshopDoor pointedDoor;
        VentilationSwitch pointedVentilationSwitch;
        string openingPrompt = "";
        bool pointedSendButton;
        Collider pointedParcel;
        InputAction point, primary, scroll, selectBrush;
        InputAction orbit, orbitDelta, alignInspection;
        Workbench activeWorkbench;
        BobBench bobBench;
        internal BobBench BobStation => bobBench;
        ZhuzhaBench zhuzhaBench;
        internal ZhuzhaBench ZhuzhaStation => zhuzhaBench;
        OrderDesk activeOrderDesk;
        EquipmentShop activeEquipmentShop;
        ScrewdriverTool screwdriver;
        BrushTool brush;
        SolderingTool soldering;
        public WeldingTool Welder { get; private set; }
        public BorisMount HeldLimb { get; private set; }
        public BorisMount PointedMount { get; private set; }
        public bool LimbFits => HeldLimb != null && PointedMount == HeldLimb && !HeldLimb.Blocked;
        public string LimbFeedback { get; private set; } = "";
        float limbFeedbackUntil;
        RepairTool selectedTool;
        RobotRepair robot;
        bool placementArmed, placementDragging, placementReturnOnClick;
        float coverInspectAfter;
        Vector2 placementPointer;
        Pose placementRestPose;
        Plane placementPlane;
        Vector3 localGrip, gripOffset;
        Vector3 guideDirection;
        Quaternion placementRotation;
        PartPlacement placement;
        bool placementConfirmed;
        float seatingTime;
        string feedback;
        bool priorityFeedback;
        float feedbackUntil;
        RepairPart inspectionTarget;
        SolderJoint jointInspectionTarget;
        float observationTime;
        const float ObservationDuration = .5f;
        readonly List<RaycastResult> uiHits = new();
        readonly List<RepairHintView> placementZones = new();

        internal bool AtSpecialBench => bobBench != null || zhuzhaBench != null;
        public bool IsAtWorkbench => activeWorkbench != null && (AtSpecialBench || bench != null && bench.enabled);
        public bool IsAtOrderDesk => activeOrderDesk != null;
        public bool IsAtEquipmentShop => activeEquipmentShop != null;
        public bool CanInteract { get; private set; }
        public bool ShowReticle => player != null && isActiveAndEnabled && !IsAtWorkbench && !IsAtOrderDesk && !IsAtEquipmentShop
            && !player.IsReturning && !ReadingJournal && !ReadingCard && !ShowingCoast
            && (session == null || session.Epilogue == null || !session.Epilogue.ShowingCredits && !session.Epilogue.ReadingNote)
            && (session == null || session.Arrival == null || !session.Arrival.IsPresenting);
        public bool IsInspecting => IsAtWorkbench && activeWorkbench.IsFocused;
        float RepairReach => reach + (activeWorkbench != null ? activeWorkbench.CameraOffset : 0f);
        public string InspectionName => IsInspecting ? activeWorkbench.InspectionName : "";
        public OrderDefinition ActiveOrder => session != null ? session.ActiveOrder : null;
        public WorkshopSession Session => session;
        public OrderDesk PointedOrderDesk { get; private set; }
        public EquipmentShop PointedEquipmentShop { get; private set; }
        public Workbench PointedWorkbench { get; private set; }
        public ScrewFastener PointedScrew { get; private set; }
        public bool ScrewdriverSelected => screwdriver != null && (screwdriver.IsActive || selectedTool == screwdriver);
        public ScrewdriverTool Screwdriver => screwdriver;
        public BrushTool Brush => brush;
        public SolderingTool Soldering => soldering;
        public bool SolderingAvailable => soldering != null && soldering.IsAvailable;
        public bool SolderingSelected => soldering != null && soldering.IsActive;
        public SolderJoint PointedJoint { get; private set; }
        public bool BrushSelected => brush != null && selectedTool == brush;
        public DirtPatch PointedDirt { get; private set; }
        public RobotRepair Robot => robot;
        internal bool ReadingJournal => repairHUD != null && repairHUD.IsJournalOpen;
        internal bool BusyAtBench => robot != null && robot.IsTesting || HeldPart != null || HeldLimb != null
            || Welder != null && Welder.IsActive || screwdriver != null && screwdriver.IsTurning
            || brush != null && brush.IsActive || soldering != null && soldering.IsActive;
        public RepairPart HeldPart { get; private set; }
        internal Vector3? GripPosition => bobBench ? bobBench.GripPosition : zhuzhaBench ? zhuzhaBench.GripPosition
            : HeldLimb ? HeldLimb.Handle
            : HeldPart && (placementArmed || placementDragging || placementConfirmed)
                ? HeldPart.transform.TransformPoint(localGrip) : null;

        internal RepairTool HeldTool
        {
            get
            {
                if (Welder && Welder.IsActive) return Welder;
                if (soldering && soldering.IsActive) return soldering;
                var driver = bobBench ? bobBench.ActiveDriver : zhuzhaBench ? zhuzhaBench.ActiveDriver : screwdriver;
                if (driver && (driver.IsTurning || driver.IsSelected)) return driver;
                if (zhuzhaBench) return zhuzhaBench.HeldTool;
                return selectedTool && selectedTool.IsSelected ? selectedTool : null;
            }
        }
        public bool IsPlacingPart => placementDragging;
        internal Vector3? PlacementContact { get; private set; }
        internal bool SeatingPart => placementConfirmed;
        public float StowProgress => 0f;
        public RepairPart PointedPart { get; private set; }
        public RepairConnector PointedConnector { get; private set; }
        public RepairTool PointedTool { get; private set; }
        public Transform DropAnchor { get; private set; }
        public bool PointedTestButton { get; private set; }
        public Collider PointedLamp { get; private set; }
        public bool PointedBoris { get; private set; }
        public DriveTestStand DriveStand => activeWorkbench != null ? activeWorkbench.DriveStand : null;
        public DriveTestStand PointedStand { get; private set; }
        public Transform PointedObject { get; private set; }
        public bool IsViewMoving { get; private set; }
        public Camera View => player.View;
        public string Feedback => Time.time < feedbackUntil ? feedback : "";
        public float ObservationProgress => inspectionTarget != null || jointInspectionTarget != null
            ? Mathf.Clamp01(observationTime / ObservationDuration) : 0f;

        void Awake()
        {
            player = GetComponent<PlayerController>();
            master = GetComponent<MasterPresence>();
            if (session != null && gameObject.scene.name == "CoastalWorkshop")
                gameObject.AddComponent<WorkshopSaveMenu>().Bind(session);
            if (saveStatus != null) saveStatus.gameObject.SetActive(false);
            if (workshopProgress != null) workshopProgress.gameObject.SetActive(false);
            actions = Instantiate(input);
            shop = actions.FindActionMap("Player", true);
            bench = actions.FindActionMap("Bench", true);
            move = shop.FindAction("Move", true);
            look = shop.FindAction("Look", true);
            interact = shop.FindAction("Interact", true);
            cancel = bench.FindAction("Cancel", true);
            point = bench.FindAction("Point", true);
            primary = bench.FindAction("Primary", true);
            scroll = bench.FindAction("Scroll", true);
            selectBrush = bench.FindAction("Brush", true);
            orbit = bench.FindAction("Orbit", true);
            orbitDelta = bench.FindAction("OrbitDelta", true);
            alignInspection = bench.FindAction("AlignInspection", true);
            // shortcut: mouse-only look for this PC prototype; calibrate sticks when adding gamepad support.
            look.ApplyBindingOverride(new InputBinding { path = "<Gamepad>/rightStick", overridePath = "" });
            if (exitButton != null) exitButton.onClick.AddListener(ExitWorkbench);
            if (restartButton != null) restartButton.onClick.AddListener(ResetRepair);
            if (alignInspectionButton != null) alignInspectionButton.onClick.AddListener(AlignInspection);
        }

        void OnEnable()
        {
            shop.Enable();
            SetCursor(false);
            if (session != null && session.Window != null) session.Window.Paid += ShowReceipt;
        }

        void ShowReceipt(OrderDefinition order, int amount)
        {
            card ??= new IntakeCard(hint, repairHUD);
            StartCoroutine(card.ShowReceipt(order, amount));
        }

        void Update()
        {
            if (Time.timeScale == 0) return;
            if (!AtSpecialBench && session && session.Opening && session.Opening.MoveLampCord()) return;
            // Fit Boris's torch while approaching the bench. The same socket
            // survives inspection, leaving the chair and restarting the repair.
            var introduction = session ? (session.IsIntroductionPending ? session.ActiveRobot : null) : robot;
            if (!Welder && introduction && introduction.IsIntroduction && introduction.NextMount is { } mount)
            {
                var table = introduction.GetComponentInParent<Workbench>();
                if (table) Welder = WeldingTool.Install(table, mount);
            }
            if (Welder) Welder.ShowCradle(introduction && introduction.IsIntroduction);
            CanInteract = false;
            var ending = session != null ? session.Epilogue : null;
            if (ending != null && ending.ShowingCredits) return;
            if (ending != null && ending.ReadingNote)
            {
                if (interact.WasPressedThisFrame() || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                {
                    ending.PutBackNote(out string error);
                    Say(error, error.Length > 0);
                }
                return;
            }
            if (AtSpecialBench)
            {
                if (bobBench && !bobBench.isActiveAndEnabled || zhuzhaBench && !zhuzhaBench.isActiveAndEnabled
                    || activeWorkbench == null || !activeWorkbench.IsOccupied)
                    ExitWorkbench();
                return;
            }
            if (carryCandidate != null && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                carryCandidate = null;
                return;
            }
            openingPrompt = "";
            bool promptIsAction = true;
            var arrival = session != null ? session.Arrival : null;
            if (ShowingCoast || arrival != null && arrival.BlocksInput)
            {
                if (repairHUD != null) repairHUD.ShowShop("");
                return;
            }
            if (card != null && card.BlocksInput)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) card.Close();
                return;
            }
            if (Time.time >= limbFeedbackUntil) LimbFeedback = "";
            if (session != null && session.IsBorisWalking && session.ActiveRobot.Walk.AtCounter)
            {
                var arriving = session.ActiveRobot;
                if (IsAtWorkbench) ExitWorkbench();
                if (session.TryOpenReception(arriving, out string reason)) arriving.AnnounceOpening();
                else
                {
                    arriving.RetryWalk();
                    Say(reason);
                    feedbackUntil = Time.time + 7f;
                }
            }
            if (player.IsReturning) return;
            if (saveStatus != null && session != null)
            {
                saveStatus.gameObject.SetActive(!session.IsProgressReady && !IsAtWorkbench && !IsAtOrderDesk && !IsAtEquipmentShop);
                saveStatus.text = session.SaveStatus;
            }
            if (workshopProgress != null) workshopProgress.gameObject.SetActive(false);
            if (IsAtEquipmentShop)
            {
                if (!activeEquipmentShop.IsOpen || cancel.WasPressedThisFrame()) CloseEquipmentShop();
            }
            else if (IsAtOrderDesk)
            {
                if (!activeOrderDesk.IsOpen || cancel.WasPressedThisFrame()) CloseOrderDesk();
            }
            else if (bench.enabled && activeWorkbench == null) ExitWorkbench();
            else if (IsAtWorkbench)
            {
                if (!activeWorkbench.isActiveAndEnabled || !activeWorkbench.IsOccupied)
                    ExitWorkbench();
                else if (cancel.WasPressedThisFrame())
                {
                    bool closedOverlay = repairHUD != null && repairHUD.CloseOverlay();
                    if (HeldLimb != null || Welder != null && Welder.IsActive) CancelLimb();
                    else if (HeldPart != null || selectedTool != null && selectedTool.IsActive || screwdriver != null && screwdriver.IsTurning
                        || soldering != null && soldering.IsActive)
                    {
                        CancelPart();
                        if (screwdriver != null) screwdriver.End();
                        if (soldering != null) soldering.End();
                        if (selectedTool != null) selectedTool.End();
                    }
                    else if (!closedOverlay && robot != null && robot.IsProbing) robot.CancelTest();
                    else if (!closedOverlay)
                    {
                        if (DriveStand != null && DriveStand.Part != null) DriveStand.Cancel();
                        else ExitWorkbench();
                    }
                }
                else if (HeldPart != null && !placementConfirmed && selectedTool == null
                    && Keyboard.current?.tabKey.wasPressedThisFrame == true && repairHUD != null
                    && (session == null || session.TabletConnected))
                    CancelPart();
                else if (activeWorkbench.LeavingBench)
                {
                    if (move.ReadValue<Vector2>().sqrMagnitude > .01f || Keyboard.current?.wKey.wasPressedThisFrame == true
                        || Keyboard.current?.aKey.wasPressedThisFrame == true || Keyboard.current?.sKey.wasPressedThisFrame == true
                        || Keyboard.current?.dKey.wasPressedThisFrame == true) ExitWorkbench();
                    else activeWorkbench.FollowFirstSteps(orbit.IsPressed() ? orbitDelta.ReadValue<Vector2>() : Vector2.zero);
                }
                else if (repairHUD != null && repairHUD.BlocksWorkbench && !BusyAtBench)
                    ClearObservation();
                else TickBench();
                if (activeWorkbench && !activeWorkbench.LeavingBench)
                {
                    var tool = HeldTool;
                    bool working = tool && tool.IsActive;
                    var weldTarget = working && tool is WeldingTool torch ? torch.Target : null;
                    // Aim at the groove, not at the nozzle floating above it.
                    Vector3? target = weldTarget ? weldTarget.Point(.5f) : working ? tool.WorkPoint : GripPosition;
                    float travel = working && master && master.isActiveAndEnabled ? master.Travel(tool) : 1f;
                    activeWorkbench.FollowReach(IsViewMoving || ReadingJournal ? null : target,
                        point.ReadValue<Vector2>(), travel, weldTarget && weldTarget.IsShoulder);
                }
            }
            else
            {
                if (session != null && session.IsProgressReady && !session.IsBorisWalking && session.Transport?.IsCarrying != true
                    && session.Window?.IsCarryingParcel != true && arrival?.CarryingPhoto != true && carryCandidate == null
                    && (ending == null || !ending.Carrying && !ending.InDialogue))
                {
                    if (Keyboard.current?.tabKey.wasPressedThisFrame == true && arrival != null && arrival.TryTablet()) return;
                    if (repairHUD != null && repairHUD.HandleRoomJournal(this))
                    {
                        SetCursor(repairHUD.IsJournalOpen);
                        return;
                    }
                }
                player.Tick(move.ReadValue<Vector2>(), look.ReadValue<Vector2>());
                PointedWorkbench = null;
                PointedOrderDesk = null;
                PointedEquipmentShop = null;
                pointedRobot = null;
                pointedWindow = null;
                pointedDoor = null;
                pointedVentilationSwitch = null;
                pointedSendButton = false;
                pointedParcel = null;
                Collider openingControl = null;
                Collider arrivalControl = null;
                WorkshopOpening opening = session != null ? session.Opening : null;
                RaycastHit hit = default;
                if (!PointerOverUI() && Physics.Raycast(player.View.transform.position, player.View.transform.forward,
                    out hit, reach, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore))
                {
                    PointedWorkbench = hit.collider.GetComponentInParent<Workbench>();
                    PointedOrderDesk = hit.collider.GetComponentInParent<OrderDesk>();
                    PointedEquipmentShop = hit.collider.GetComponentInParent<EquipmentShop>();
                    if (session != null && session.IsBorisWalking)
                    {
                        PointedOrderDesk = null;
                        PointedEquipmentShop = null;
                    }
                    pointedRobot = hit.collider.GetComponentInParent<RobotRepair>();
                    pointedWindow = hit.collider.GetComponentInParent<ServiceWindow>();
                    pointedDoor = hit.collider.GetComponentInParent<WorkshopDoor>();
                    if (pointedDoor != null && !pointedDoor.isActiveAndEnabled) pointedDoor = null;
                    pointedVentilationSwitch = hit.collider.GetComponentInParent<VentilationSwitch>();
                    pointedSendButton = pointedWindow != null && hit.collider == pointedWindow.SendButton;
                    if (pointedWindow != null && pointedWindow.IsParcel(hit.collider)) pointedParcel = hit.collider;
                    if (opening != null)
                    {
                        openingPrompt = opening.ActionFor(hit.collider);
                        if (openingPrompt.Length > 0) openingControl = hit.collider;
                        else if (pointedVentilationSwitch) openingPrompt = pointedVentilationSwitch.TableAction;
                        else if (pointedDoor != null && pointedDoor == opening.EntryDoor)
                            openingPrompt = pointedDoor.OpenFraction > .5f ? "Закрыть дверь" : "Открыть дверь";
                        else if (ending != null && pointedDoor != null && pointedDoor == opening.Balcony)
                        {
                            if (pointedDoor.BorisCrossing)
                            {
                                pointedDoor = null;
                                openingPrompt = "Пропустите Бориса";
                                promptIsAction = false;
                            }
                            else openingPrompt = pointedDoor.SavedPosition == 0 ? "Открыть балкон" : "Закрыть балкон";
                        }
                    }
                    string arrivalAction = arrival != null ? arrival.ActionFor(hit.collider) : "";
                    if (arrivalAction.Length > 0)
                    {
                        arrivalControl = hit.collider;
                        openingPrompt = arrivalAction;
                    }
                }

                if (arrival != null && arrival.CarryingPhoto)
                {
                    CanInteract = arrivalControl != null;
                    bool cancelPhoto = Keyboard.current?.escapeKey.wasPressedThisFrame == true || Mouse.current?.rightButton.wasPressedThisFrame == true;
                    if (cancelPhoto) arrival.CancelPhoto();
                    else if (CanInteract && interact.WasPressedThisFrame()) arrival.Interact(arrivalControl);
                    if (repairHUD != null) repairHUD.ShowRoom(this, CanInteract ? openingPrompt :
                        RepairHUD.ShowControlHints ? "Место для снимка над картотекой Бориса   ·   ПКМ вернуть" : "");
                    return;
                }

                if (ending != null)
                {
                    string action = ending.ActionFor(player.View, pointedSendButton);
                    CanInteract = action.Length > 0;
                    if (CanInteract || ending.Carrying || ending.InDialogue || pointedSendButton)
                    {
                        if (CanInteract && interact.WasPressedThisFrame())
                        {
                            ending.Interact(player.View, pointedSendButton, out string error);
                            Say(error, error.Length > 0);
                            if (ending.ReadingNote)
                            {
                                if (repairHUD) repairHUD.ShowShop("");
                                return;
                            }
                            action = "";
                        }
                        string prompt = !string.IsNullOrEmpty(Feedback) ? Feedback
                            : action.Length > 0 && RepairHUD.ShowControlHints ? "ЛКМ · " + action : action;
                        if (ending.Speech.Length != 0) prompt = ending.Speech;
                        if (repairHUD) repairHUD.ShowRoom(this, prompt, ending.Speech.Length != 0);
                        return;
                    }
                    pointedWindow = null;
                    PointedWorkbench = null;
                }
                RobotTransport transport = session != null ? session.Transport : null;
                bool carrying = transport != null && transport.IsCarrying;
                bool zhuzhaOrder = session != null && session.ZhuzhaState != null;
                bool specialOrder = zhuzhaOrder || session != null && session.BobState != null;
                ServiceWindow window = session != null ? session.Window : null;
                bool carryingParcel = window != null && window.IsCarryingParcel;
                if (!carrying && !carryingParcel && hit.collider && arrivalControl == null &&
                    (arrival == null || !arrival.Progress.caseCarried))
                {
                    var hatch = hit.collider.GetComponentInParent<ConsoleHatch>();
                    if (hatch)
                    {
                        CanInteract = true;
                        if (interact.WasPressedThisFrame()) hatch.Interact();
                        if (repairHUD) repairHUD.ShowRoom(this,hatch.Prompt);
                        return;
                    }
                    var fittings = hit.collider.GetComponentInParent<CoastFittings>();
                    if (fittings && carryCandidate == null && fittings.TryUse(hit.collider, session, player.View,
                        interact.WasPressedThisFrame(), out bool available, out string fittingsText))
                    {
                        CanInteract = available;
                        if (repairHUD) repairHUD.ShowRoom(this, fittingsText);
                        return;
                    }
                    var reception = hit.collider.GetComponentInParent<C07Workshop>();
                    if (reception && (reception.ReadWorkstation(hit.collider,interact.WasPressedThisFrame(),out string archiveText)
                        || reception.ReadDrive(hit.collider,interact.WasPressedThisFrame(),out archiveText)
                        || reception.ReadArchive(hit.collider,interact.WasPressedThisFrame(),out archiveText)))
                    {
                        CanInteract = true;
                        if (repairHUD) repairHUD.ShowRoom(this,archiveText);
                        return;
                    }
                }
                var drawer = !carrying && !carryingParcel && hit.collider != null
                    ? hit.collider.GetComponentInParent<SpareDriveDrawer>() : null;
                bool companion = ending == null && !carrying && !carryingParcel && pointedParcel == null && session != null && session.Companion != null
                    && session.Companion.FacingCounterGuest(player.View, reach, hit.collider != null ? hit.distance : reach);
                bool readingOffer = window != null && window.CardAvailable && (pointedSendButton || window.IsVisitor(pointedRobot)
                    || pointedWindow == window && arrivalControl == null && PointedEquipmentShop == null && pointedParcel == null);
                if (pointedParcel != null) openingPrompt = session.TweezersOrdered
                    ? "Распаковать пинцет · на верстак" : session.SpareGearOrdered
                    ? "Распаковать шестерню · в ящик А-02" : session.SpareDriveOrdered
                    ? "Распаковать ПР-2 · в ящик A-02" : "Поднять коробку со станцией";
                else if (companion) openingPrompt = "Поговорить с Борисом";
                else if (drawer != null)
                {
                    PointedWorkbench = null;
                    promptIsAction = drawer.CanInteract(hit.collider);
                    openingPrompt = drawer.ActionFor(hit.collider);
                }
                else if (readingOffer) openingPrompt = "Открыть карточку";
                else if (PointedEquipmentShop != null && PointedEquipmentShop.ConsoleRoot != null && window.TerminalReady)
                    openingPrompt = "Подойти к пульту";
                else if (specialOrder && PointedWorkbench != null && PointedWorkbench.HasRobot && RepairHUD.ShowControlHints)
                    openingPrompt = pointedRobot == session.ActiveRobot && session.IsRepairComplete
                        ? (zhuzhaOrder ? "Поднять Жужу" : "Поднять Боба") + (SettingsMenu.ToggleHoldEnabled ? "" : " · удерживайте")
                        : zhuzhaOrder ? "Открыть верстак Жужи" : "Открыть верстак Боба";
                else if (pointedSendButton && window != null && !session.IsProgressReady)
                    openingPrompt = "Повторить загрузку";
                else if (pointedSendButton && window != null && window.CanCallVisitor)
                    openingPrompt = session.IsIntroductionPending ? "Вызвать Бориса" : "Вызвать клиента";
                else if (pointedRobot != null && arrival != null && !session.IsIntroductionPending
                    && pointedRobot == session.ActiveRobot && PointedWorkbench != null && PointedWorkbench.HasRobot
                    && SettingsMenu.ToggleHoldEnabled && RepairHUD.ShowControlHints)
                    openingPrompt = session.IsRepairComplete ? "Поднять корпус" : "Продолжить ремонт";
                else if (pointedRobot != null && session != null && pointedRobot == session.ActiveRobot
                    && (PointedWorkbench == null || !PointedWorkbench.HasRobot) && window != null && !window.IsBusy && RepairHUD.ShowControlHints)
                    openingPrompt = SettingsMenu.ToggleHoldEnabled ? "Поднять корпус" : "Поднять корпус · удерживайте";
                bool enterWorkbench = false;
                if (arrival != null && arrival.Progress.caseCarried && (pointedSendButton || pointedRobot != null))
                {
                    if (interact.WasPressedThisFrame()) arrival.RemindStand();
                    if (repairHUD != null) repairHUD.ShowRoom(this, arrival.SpokenNotice, arrival.SpokenNotice.Length > 0);
                    return;
                }
                CanInteract = !carrying && !carryingParcel && (pointedDoor != null || pointedVentilationSwitch != null
                    || openingControl != null || arrivalControl != null || companion || readingOffer
                    || drawer != null && promptIsAction
                    || PointedEquipmentShop != null || PointedOrderDesk != null
                    || PointedWorkbench != null && PointedWorkbench.HasRobot
                    || pointedParcel != null
                    || pointedSendButton && !pointedWindow.IsBusy
                    || pointedRobot != null && (window == null || !window.IsBusy)
                        && (transport != null && pointedRobot == transport.Robot || window != null && window.IsVisitor(pointedRobot)));
                if (!carrying && !carryingParcel && interact.WasPressedThisFrame() && (companion || readingOffer || arrivalControl != null || drawer != null))
                {
                    carryCandidate = null;
                    if (companion) session.Companion.ChatAtCounter(player.View, session);
                    else if (drawer != null)
                    {
                        bool moved = drawer.Interact(hit.collider, out string message);
                        Say(message, !moved);
                    }
                    else if (readingOffer)
                    {
                        if (window.Talk(out string reason))
                        {
                            if (repairHUD != null) repairHUD.ShowShop("");
                            card ??= new IntakeCard(hint, repairHUD);
                            card.Open(window);
                            SetCursor(true);
                        }
                        else Say(reason);
                    }
                    else arrival.Interact(arrivalControl);
                    return;
                }
                if (carryingParcel)
                {
                    Ray placementRay = new(player.View.transform.position, player.View.transform.forward);
                    int mask = ~(1 << gameObject.layer);
                    window.FollowParcel(player.View, placementRay, reach, mask);
                    if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                    {
                        window.CancelParcel();
                        Say("Коробка возвращена на ленту");
                    }
                    else if (SettingsMenu.ToggleHoldEnabled ? interact.WasPressedThisFrame() : !interact.IsPressed())
                    {
                        window.TryPlaceParcel(placementRay, reach, mask, out string reason);
                        Say(reason);
                    }
                    carryCandidate = null;
                }
                else if (pointedParcel != null && !carrying && interact.WasPressedThisFrame() && !session.SolderingStationOrdered)
                {
                    bool unpacked = window.TryOpenSupplyParcel(pointedParcel, out string reason);
                    Say(reason, !unpacked);
                    carryCandidate = null;
                }
                else if (pointedParcel != null && !carrying && interact.WasPressedThisFrame() && window.TryTakeParcel(pointedParcel))
                {
                    carryingParcel = true;
                    carryCandidate = null;
                }
                else if (carrying)
                {
                    Ray placementRay = new(player.View.transform.position, player.View.transform.forward);
                    if (!transport.Landing)
                    {
                        transport.PreviewDrop(placementRay, reach);
                        transport.Follow(player.View);
                    }
                    if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                    {
                        transport.CancelCarry();
                        Say("Робот возвращён на место");
                    }
                    else if ((transport.Landing || (SettingsMenu.ToggleHoldEnabled ? interact.WasPressedThisFrame() : !interact.IsPressed()))
                        && transport.Settle(placementRay, reach, out bool placed))
                    {
                        if (placed)
                        {
                            // Keep the placement click out of the first repair gesture.
                            if (session.IsIntroductionPending && session.Arrival != null)
                            {
                                PointedWorkbench = session.ActiveRobot.GetComponentInParent<Workbench>();
                                enterWorkbench = PointedWorkbench != null;
                                carrying = false;
                            }
                            else Say("Робот на опоре");
                        }
                        else Say("Мимо опоры. Робот возвращён на место");
                    }
                    carryCandidate = null;
                }
                else if (transport != null)
                {
                    if (interact.WasPressedThisFrame())
                    {
                        carryCandidate = pointedRobot != null && (pointedRobot == transport.Robot
                            || window != null && window.IsVisitor(pointedRobot)) ? pointedRobot : null;
                        carryPressedAt = Time.time;
                        carryAttempted = false;
                    }
                    bool toggle = SettingsMenu.ToggleHoldEnabled;
                    if (carryCandidate != null && !carryAttempted && (toggle
                        || interact.IsPressed() && Time.time - carryPressedAt >= .3f))
                    {
                        carryAttempted = true;
                        if (PointedWorkbench != null && PointedWorkbench.HasRobot && (session.IsIntroductionPending
                            || (specialOrder || toggle && arrival != null) && !session.IsRepairComplete))
                            enterWorkbench = true;
                        else if (pointedRobot != carryCandidate) Say(RepairHUD.ShowControlHints
                            ? "Для подхвата удерживайте ЛКМ на корпусе робота" : "Корпус вне досягаемости");
                        else
                        {
                            string reason = "";
                            bool pickedUp = window != null && window.IsBusy ? false
                                : transport.TryPickUp(out reason);
                            if (pickedUp)
                            {
                                carryCandidate = null;
                                transport.Follow(player.View);
                            }
                            else Say(window != null && window.IsBusy ? "Дождитесь остановки ленты и закрытия двери" : reason,
                                priority: specialOrder);
                        }
                    }
                    if (!interact.IsPressed() && carryCandidate != null)
                    {
                        if (!carryAttempted && PointedWorkbench != null && PointedWorkbench.HasRobot)
                            enterWorkbench = true;
                        else if (!carryAttempted && window != null && transport.IsAtDelivery)
                        {
                            if (!window.Talk(out string reason)) Say(reason);
                        }
                        carryCandidate = null;
                    }
                    carrying = transport.IsCarrying;
                }
                carrying |= carryingParcel;
                if (carrying) openingPrompt = "";
                if (carrying) { PointedWorkbench = null; PointedOrderDesk = null; PointedEquipmentShop = null; }
                if (!enterWorkbench && !carrying && pointedDoor != null && interact.WasPressedThisFrame())
                    pointedDoor.TryToggle(GetComponent<CharacterController>());
                else if (!carrying && openingControl != null && interact.WasPressedThisFrame())
                    opening.PressControl(openingControl, interact.activeControl);
                else if (!carrying && pointedVentilationSwitch != null && interact.WasPressedThisFrame())
                    pointedVentilationSwitch.Toggle();
                else if (!carrying && pointedWindow != null && PointedEquipmentShop == null && pointedParcel == null
                    && (pointedRobot == null || pointedSendButton) && interact.WasPressedThisFrame())
                {
                    bool done = pointedSendButton ? pointedWindow.TrySend(out string reason) : pointedWindow.Talk(out reason);
                    Say(done ? "" : reason);
                }
                else if (!carrying && PointedEquipmentShop != null && interact.WasPressedThisFrame() && PointedEquipmentShop.Open(this))
                {
                    activeEquipmentShop = PointedEquipmentShop;
                    shop.Disable();
                    bench.Enable();
                    SetCursor(true);
                }
                else if (PointedOrderDesk != null && interact.WasPressedThisFrame() && PointedOrderDesk.Open(this))
                {
                    activeOrderDesk = PointedOrderDesk;
                    shop.Disable();
                    bench.Enable();
                    SetCursor(true);
                }
                else if (PointedWorkbench != null && pointedRobot == null && interact.WasPressedThisFrame() && !PointedWorkbench.HasRobot)
                    Say(session != null && session.ActiveOrder != null ? session.RoomGoal
                        : window != null && window.CardAvailable ? "Откройте карточку у окна и возьмите заказ в работу"
                        : session != null && session.IsIntroductionPending ? session.RoomGoal
                        : "Верстак пуст. Дождитесь клиента у окна приёма");
                else if (PointedWorkbench != null && (enterWorkbench
                    || (transport == null || pointedRobot == null) && interact.WasPressedThisFrame())
                    && PointedWorkbench.Enter(player.View, focusRobot: !specialOrder))
                {
                    carryCandidate = null;
                    activeWorkbench = PointedWorkbench;
                    shop.Disable();
                    if (specialOrder)
                    {
                        // The dedicated repair owns the camera, cursor and gestures until exit.
                        CanInteract = false;
                        if (repairHUD != null) repairHUD.ShowShop("");
                        else if (hint != null) hint.text = "";
                        try
                        {
                            bool Journal() => repairHUD != null && repairHUD.HandleRoomJournal(this);
                            if (zhuzhaOrder)
                            {
                                zhuzhaBench = ZhuzhaBench.Open(session, activeWorkbench, player.View, LeaveSpecialBench);
                                zhuzhaBench.GuideHud = repairHUD;
                                zhuzhaBench.HandleJournal = Journal;
                            }
                            else
                            {
                                bobBench = BobBench.Open(session, activeWorkbench, player.View, LeaveSpecialBench);
                                bobBench.GuideHud = repairHUD;
                                bobBench.HandleJournal = Journal;
                            }
                        }
                        finally { if (!AtSpecialBench) ExitWorkbench(); }
                        return;
                    }
                    waitForPrimaryRelease = true;
                    screwdriver = activeWorkbench.GetComponentInChildren<ScrewdriverTool>();
                    brush = activeWorkbench.GetComponentInChildren<BrushTool>();
                    soldering = activeWorkbench.GetComponentInChildren<SolderingTool>(true);
                    robot = activeWorkbench.Robot;
                    bench.Enable();
                    SetCursor(true);
                }
            }
            if (hint != null)
            {
                if (session != null && session.IsBorisWalking && repairHUD != null)
                    repairHUD.ShowShop(session.ActiveRobot.Walk.WaitingForPlayer
                        ? "Освободите проход Борису · отойдите в сторону"
                        : "", bottom: true);
                else if (IsAtWorkbench && repairHUD != null) repairHUD.Show(this);
                else
                {
                    RobotTransport transport = session != null ? session.Transport : null;
                    string carryPrompt = transport != null && transport.IsCarrying
                        ? transport.IsAimingAtSupport
                            ? SettingsMenu.ToggleHoldEnabled ? "ЛКМ · Поставить робота" : "Отпустите ЛКМ · Поставить робота"
                            : (session.BobState != null || session.ZhuzhaState != null) && !session.IsRepairComplete ? "Наведитесь на верстак · Esc отменяет перенос"
                            : session.IsIntroductionPending ? "Наведитесь на отмеченную опору · Esc отменяет перенос"
                            : "Наведитесь на место посадки · Esc отменяет перенос"
                        : session != null && session.Window != null && session.Window.IsCarryingParcel
                            ? session.Window.ParcelStatus : "";
                    if (carryPrompt.Length > 0 && !RepairHUD.ShowControlHints && transport != null && transport.IsCarrying)
                        carryPrompt = transport.IsAimingAtSupport ? "Поставить робота" : "Наведитесь на опору";
                    if (transport != null && transport.Blocked) carryPrompt = "Место занято · освободите опору";
                    if (transport != null && transport.Landing) carryPrompt = "";
                    string message = IsAtOrderDesk || IsAtEquipmentShop ? ""
                        : (pointedSendButton || priorityFeedback) && !string.IsNullOrEmpty(Feedback) ? Feedback
                        : session != null && session.CheckpointWarning.Length > 0 ? session.CheckpointWarning
                        : carryPrompt.Length > 0 ? carryPrompt : openingPrompt.Length > 0 ? (RepairHUD.ShowControlHints && promptIsAction ? "ЛКМ · " : "") + openingPrompt
                        : Feedback;
                    string line = "";
                    if (!IsAtOrderDesk && !IsAtEquipmentShop && carryPrompt.Length == 0 && session != null
                        && !(priorityFeedback && !string.IsNullOrEmpty(Feedback)) && session.CheckpointWarning.Length == 0)
                    {
                        if (ending != null) line = ending.Speech;
                        else if (session.Companion != null) line = session.Companion.VisibleSubtitle;
                        if (line.Length == 0 && arrival != null) line = arrival.SpokenNotice;
                        if (line.Length == 0 && session.Window != null) line = session.Window.CurrentSpeech;
                    }
                    if (line.Length > 0) message = line;
                    if (repairHUD != null && !IsAtOrderDesk && !IsAtEquipmentShop) repairHUD.ShowRoom(this, message, line.Length > 0);
                    else if (repairHUD != null) repairHUD.ShowShop(message);
                    else hint.text = message;
                }
            }
            if (exitButton != null) exitButton.gameObject.SetActive(false);
            if (restartButton != null) restartButton.gameObject.SetActive(false);
            if (alignInspectionButton != null) alignInspectionButton.gameObject.SetActive(false);
        }

        void TickBench()
        {
            if (waitForPrimaryRelease)
            {
                waitForPrimaryRelease = primary.IsPressed();
                IsViewMoving = activeWorkbench.UpdateView(Vector2.zero, 0f);
                ClearObservation();
                return;
            }
            if (PointedScrew != null) PointedScrew.SetHovered(false);
            PointedScrew = null;
            IsViewMoving = false;
            PointedObject = null;
            PointedTestButton = false;
            PointedLamp = null;
            PointedBoris = false;
            PointedMount = null;
            PointedStand = null;
            if (robot != null && robot.IsTesting)
            {
                bool freeView = session != null && session.IsIntroductionPending && !PointerOverUI();
                if (freeView && alignInspection.WasPressedThisFrame()) AlignInspection();
                IsViewMoving = activeWorkbench.UpdateView(freeView && orbit.IsPressed() ? orbitDelta.ReadValue<Vector2>() : Vector2.zero,
                    freeView ? scroll.ReadValue<Vector2>().y : 0f);
                ClearObservation();
                return;
            }
            if (DriveStand != null && DriveStand.Part != null)
            {
                IsViewMoving = activeWorkbench.UpdateView(Vector2.zero, 0f);
                ClearObservation();
                PointedObject = DriveStand.transform;
                PointedStand = DriveStand;
                if (!PointerOverUI() && primary.WasPressedThisFrame()
                    && Physics.Raycast(player.View.ScreenPointToRay(point.ReadValue<Vector2>()), out var standHit, RepairReach,
                        ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore)
                    && (standHit.collider.GetComponentInParent<DriveTestStand>() == DriveStand
                        || standHit.collider.GetComponentInParent<RepairPart>() == DriveStand.Part))
                {
                    if (!DriveStand.RunTest(out string reason)) Say(reason);
                    else Say("");
                }
                return;
            }
            if (!activeWorkbench.IsFocused && !placementDragging) activeWorkbench.Focus(null);
            if (selectBrush.WasPressedThisFrame() && brush != null) ToggleBrush();
            if (Keyboard.current?.gKey.wasPressedThisFrame == true) RecoverLooseParts();
            Vector2 pointer = point.ReadValue<Vector2>();
            PointedPart = null;
            PointedConnector = null;
            PointedDirt = null;
            PointedJoint = null;
            bool overUI = PointerOverUI();
            PointedTool = null;
            if (HeldLimb != null)
            {
                DragLimb(pointer, overUI);
                return;
            }
            RepairTool activeTool = screwdriver != null && screwdriver.IsTurning ? screwdriver
                : Welder != null && Welder.IsActive ? Welder
                : soldering != null && soldering.IsActive ? soldering : selectedTool;
            if (activeTool != null && activeTool.IsActive)
            {
                ClearObservation();
                // RMB always belongs to object rotation. Finish the current tool
                // stroke first so a toggle-hold brush or soldering gesture cannot
                // consume the same mouse movement and make rotation feel broken.
                if (!overUI && orbit.IsPressed())
                {
                    activeTool.End();
                    IsViewMoving = activeWorkbench.UpdateView(orbitDelta.ReadValue<Vector2>(), 0f);
                    if (selectedTool != null) selectedTool.FollowPointer(pointer);
                    return;
                }
                if (overUI || (SettingsMenu.ToggleHoldEnabled ? primary.WasPressedThisFrame() : !primary.IsPressed())) activeTool.End();
                else if (activeTool == screwdriver) screwdriver.HoldFromInput(Time.deltaTime);
                else
                {
                    activeTool.Drag(pointer);
                    if (activeTool == soldering && robot != null && robot.SolderJoint != null && robot.SolderJoint.IsRepaired)
                        Say("Контакт восстановлен");
                }
                if (!activeTool.IsActive && !overUI) activeTool.FollowPointer(pointer);
                return;
            }
            if (HeldPart != null && selectedTool == null)
            {
                TickSelectedPart(pointer, overUI);
                return;
            }
            bool canMoveView = !overUI && !primary.IsPressed();
            if (IsInspecting && canMoveView && alignInspection.WasPressedThisFrame()) AlignInspection();
            bool rotating = IsInspecting && canMoveView && orbit.IsPressed();
            bool viewMoving = !primary.IsPressed() && activeWorkbench.UpdateView(
                rotating ? orbitDelta.ReadValue<Vector2>() : Vector2.zero,
                IsInspecting && canMoveView ? scroll.ReadValue<Vector2>().y : 0f);
            IsViewMoving = viewMoving || rotating;
            if (selectedTool != null && !overUI) selectedTool.FollowPointer(pointer);
            RaycastHit hit = default;
            bool hasHit = !overUI && Physics.Raycast(player.View.ScreenPointToRay(pointer), out hit, RepairReach,
                ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore);
            if (hasHit && !rotating && HeldPart == null && !placementDragging && session != null &&
                session.Opening != null && hit.collider == session.Opening.BenchSwitch)
            {
                PointedLamp = hit.collider;
                ClearObservation();
                if (primary.WasPressedThisFrame()) session.Opening.PressControl(hit.collider);
                return;
            }
            // Restrict tools and focus to this table; the closest collider also blocks hidden screws.
            if (hasHit && robot.IsIntroduction) PointedMount = robot.MountAt(hit.collider);
            hasHit &= PointedMount != null || hit.collider != null && hit.collider.GetComponentInParent<Workbench>() == activeWorkbench;
            if (hasHit)
            {
                PointedObject = hit.transform;
                PointedPart = hit.collider.GetComponentInParent<RepairPart>();
                // Empty screw silhouettes on a loose part should not intercept a pickup.
                PointedScrew = PointedPart != null && !PointedPart.IsInstalled
                    ? null : hit.collider.GetComponentInParent<ScrewFastener>();
                PointedConnector = hit.collider.GetComponentInParent<RepairConnector>();
                PointedDirt = hit.collider.GetComponent<DirtPatch>();
                PointedJoint = hit.collider.GetComponent<SolderJoint>();
                PointedTestButton = hit.collider == activeWorkbench.TestButton;
                PointedBoris = !BrushSelected && session != null && session.IsIntroductionPending
                    && robot != null && robot.IsTalkTarget(hit.collider);
                PointedTool = hit.collider.GetComponentInParent<RepairTool>();
                PointedStand = hit.collider.GetComponentInParent<DriveTestStand>();
            }
            bool canObserve = hasHit && !IsViewMoving && !primary.IsPressed() && !BrushSelected;
            if (canObserve && (selectedTool == null || ScrewdriverSelected) && PointedScrew != null && PointedScrew.IsRemoved
                && robot != null && robot.CanInsertScrew(PointedScrew, out _))
                PointedScrew.SetHovered(true);
            ObserveDrive(canObserve ? PointedPart : null, canObserve && !robot.IsIntroduction ? PointedJoint : null);
            if (rotating || overUI || !hasHit) return;
            if (!primary.WasPressedThisFrame()) return;
            if (PointedMount != null && !BrushSelected)
            {
                SelectTool(null);
                if (!robot.CanAttachLimb)
                    LimbNotice("Сначала проверьте руку и поговорите с Борисом");
                else if (PointedMount.IsPickup(hit.collider))
                {
                    HeldLimb = PointedMount;
                    PointedMount = null;
                    LimbFeedback = "";
                    HeldLimb.BeginPickup(master);
                    DragLimb(pointer, false, true);
                }
                else if (PointedMount.Seated && !PointedMount.Welded)
                {
                    LimbFeedback = "";
                    if (!Welder) Welder = WeldingTool.Install(activeWorkbench, PointedMount);
                    Welder.Begin(PointedMount, player.View, pointer);
                }
                else LimbNotice(PointedMount.Label + (PointedMount.Welded ? " · шов готов" : " · сначала установите деталь"));
            }
            else if (PointedBoris)
            {
                if (robot.TryTalk()) Say("");
            }
            else if (robot.IsMira && PointedDirt == robot.ShoulderDirt && !BrushSelected)
            {
                SelectTool(null);
                if (robot.PressSticker()) Say("Уголок снова держится");
                else if (!robot.RunTest(out string reason)) Say(reason);
                else Say("");
            }
            else if (PointedTestButton)
            {
                SelectTool(null);
                if (!robot.RunTest(out string reason))
                {
                    if (robot.HasSpoken) LimbNotice(reason);
                    Say(reason);
                }
                else Say("");
            }
            else if (PointedStand != null) Say("Выберите снятый привод, затем нажмите на стенд");
            else if (hit.collider.GetComponentInParent<BrushTool>() == brush && brush != null)
                ToggleBrush();
            else if (!BrushSelected && PointedJoint != null && SolderingAvailable)
            {
                if (robot.IsIntroduction && !robot.JointFaultFound)
                {
                    robot.InspectJoint(PointedJoint);
                    // A single inspection click must not latch a hot tool to the cursor.
                    if (SettingsMenu.ToggleHoldEnabled) return;
                }
                if (robot.CanSolder(PointedJoint, session, out string reason)) soldering.Begin(PointedJoint, player.View, pointer);
                else Say(reason);
            }
            else if (BrushSelected && hit.collider.GetComponentInParent<RobotRepair>() == robot)
            {
                if (PointedDirt != null && !robot.CanClean(PointedDirt, out string reason)) Say(reason);
                else brush.Begin(robot, player.View, pointer);
            }
            else if ((selectedTool == null || ScrewdriverSelected) && PointedScrew != null && screwdriver != null)
            {
                if (PointedScrew.IsRemoved)
                {
                    if (robot.TryInsertScrew(PointedScrew, out string reason))
                    {
                        SelectTool(null);
                        screwdriver.Begin(PointedScrew, player.View, pointer);
                        Say("");
                    }
                    else Say(reason);
                }
                else if (robot.CanTurn(PointedScrew, out string reason))
                {
                    screwdriver.Begin(PointedScrew, player.View, pointer);
                    Say("");
                }
                else Say(reason);
            }
            else if (!BrushSelected && !SolderingSelected && robot != null)
            {
                if (PointedConnector != null)
                {
                    if (robot.ToggleConnection(PointedConnector, out string reason, master))
                        Say(PointedConnector.IsConnected ? "Разъём подключён" : "Разъём отключён");
                    else Say(reason);
                }
                else if (PointedPart != null)
                {
                    if (robot.IsIntroduction && PointedPart == robot.Cover && PointedPart.IsInstalled
                        && (robot.LastCoverScrew() != null || robot.CanMove(PointedPart, out _)))
                    {
                        BeginCoverPull(pointer, hit.point, robot.LastCoverScrew());
                        return;
                    }
                    if (!robot.CanMove(PointedPart, out string reason)) { Say(reason); return; }
                    if (PointedPart.IsInstalled)
                    {
                        if (!robot.TryPlace(PointedPart, false, out reason)) { Say(reason); return; }
                        PointedPart.StowOnTray(session != null && session.IsIntroductionPending);
                    }
                    else
                    {
                        HeldPart = PointedPart;
                        activeWorkbench.Focus(HeldPart);
                        ArmPlacement(pointer, hit.point, false);
                    }
                    Say("");
                }
            }
        }

        void LimbNotice(string text)
        {
            LimbFeedback = text;
            limbFeedbackUntil = Time.time + 2.4f;
        }

        void DragLimb(Vector2 pointer, bool overUI, bool pickup = false)
        {
            Ray ray = player.View.ScreenPointToRay(pointer);
            RaycastHit hit = default;
            PointedMount = !overUI && Physics.Raycast(ray, out hit, RepairReach, ~(1 << gameObject.layer),
                QueryTriggerInteraction.Ignore) ? robot.MountAt(hit.collider) : null;
            if (pickup || PointedMount != null && !PointedMount.IsSocket(hit.collider)) PointedMount = null;
            if (HeldLimb.Landing) PointedMount = HeldLimb;
            else if (!overUI && (pickup || (SettingsMenu.ToggleHoldEnabled ? !primary.WasPressedThisFrame() : primary.IsPressed())))
            {
                float depth = Vector3.Dot(HeldLimb.Seam.position - ray.origin, ray.direction);
                HeldLimb.Preview(ray.GetPoint(Mathf.Max(.35f, depth - .2f)), PointedMount == HeldLimb);
                return;
            }
            if (LimbFits && !HeldLimb.Settle()) return;
            if (LimbFits)
            {
                bool first = robot.SeatedLimbs == 0;
                HeldLimb.Seat();
                WorkshopAudio.Play(WorkshopSound.PartInstall, .3f, HeldLimb.Seam.position);
                if (first && robot.CanTalk) LimbNotice(robot.SeatedLimbs == 1
                    ? "Борис · Вот теперь смогу пожать тебе руку."
                    : "Борис · Помню, как мы бегали к последнему парому.");
            }
            else
            {
                HeldLimb.Park();
                LimbNotice(PointedMount == HeldLimb ? "Путь к опоре занят · деталь в лотке"
                    : PointedMount == null ? "Мимо опоры · деталь снова в лотке"
                    : PointedMount.Seated ? "Опора занята · деталь в лотке" : "Другая опора · нужна деталь «" + PointedMount.Label + "»");
            }
            HeldLimb = null;
        }

        void CancelLimb()
        {
            if (HeldLimb != null) HeldLimb.Park();
            HeldLimb = PointedMount = null;
            if (Welder != null && Welder.IsActive) Welder.End();
        }

        void ObserveDrive(RepairPart part, SolderJoint joint)
        {
            if (robot != null && joint != null && !robot.JointFaultFound && !robot.Cover.IsInstalled && !joint.IsRepaired)
            {
                if (jointInspectionTarget != joint) { ClearObservation(); jointInspectionTarget = joint; }
                observationTime += Time.unscaledDeltaTime;
                if (observationTime >= ObservationDuration) robot.InspectJoint(joint);
                return;
            }
            if (robot == null || part == null || part.Kind != RepairPartKind.Drive
                || !part.IsInstalled || robot.Cover.IsInstalled || robot.InspectedDrive == part)
            {
                ClearObservation();
                return;
            }
            if (inspectionTarget != part) { inspectionTarget = part; observationTime = 0f; }
            observationTime += Time.unscaledDeltaTime;
            if (observationTime >= ObservationDuration) robot.InspectDrive(part);
        }

        void ClearObservation()
        {
            inspectionTarget = null;
            jointInspectionTarget = null;
            observationTime = 0f;
        }

        void SelectTool(RepairTool tool)
        {
            // A loose part can stay in inspection for brushing. Cancel only a live drag.
            if (placementDragging) CancelPart();
            else HidePlacementTargets();
            placementArmed = false;
            if (screwdriver != null) screwdriver.End();
            if (soldering != null) soldering.End();
            if (PointedScrew != null) PointedScrew.SetHovered(false);
            if (selectedTool != null) selectedTool.Select(null);
            selectedTool = tool;
            if (HeldPart != null && tool == null) placementPointer = point.ReadValue<Vector2>();
            if (selectedTool != null)
            {
                selectedTool.Select(player.View);
                selectedTool.FollowPointer(PointerOverUI()
                    ? (Vector2)player.View.ViewportToScreenPoint(new Vector3(.62f,.38f))
                    : point.ReadValue<Vector2>());
            }
        }

        public void ToggleBrush()
        {
            if (zhuzhaBench) { zhuzhaBench.ToggleTool(true); return; }
            if (!IsAtWorkbench || robot == null || robot.IsTesting || robot.IsOnDriveStand || robot.Leaving) return;
            CancelLimb();
            SelectTool(BrushSelected ? null : brush);
        }

        public void AlignInspection()
        {
            if (IsInspecting && (selectedTool == null || !selectedTool.IsActive))
                activeWorkbench.AlignInspection();
        }

        Transform FindDropAnchor(Ray ray)
        {
            float installDistance = float.PositiveInfinity;
            Transform target = CanPlaceHeld(HeldPart.InstallationAnchor)
                && CaptureAnchor(HeldPart.InstallationAnchor, ray, out installDistance)
                ? HeldPart.InstallationAnchor : null;
            if (DriveStand != null && HeldPart.Kind == RepairPartKind.Drive
                && CanPlaceHeld(DriveStand.Socket)
                && CaptureAnchor(DriveStand.Socket, ray, out float standDistance)
                && (target == null || standDistance < installDistance)) target = DriveStand.Socket;
            return target;
        }

        bool CaptureAnchor(Transform anchor, Ray ray, out float distance)
        {
            distance = 0f;
            if (anchor == null) return false;
            Collider collider = anchor.GetComponent<Collider>();
            if (collider != null)
            {
                if (!collider.Raycast(ray, out RaycastHit hit, RepairReach)) return false;
                distance = hit.distance;
                return !DropIsBlocked(anchor, ray);
            }
            Bounds bounds = new(anchor.position, Vector3.one * .18f);
            return bounds.IntersectRay(ray, out distance) && distance <= RepairReach && !DropIsBlocked(anchor, ray);
        }

        bool RaycastWithoutHeld(Ray ray, out RaycastHit nearest)
        {
            nearest = default;
            bool found = false;
            foreach (RaycastHit hit in Physics.RaycastAll(ray, RepairReach, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore))
            {
                if (HeldPart != null && hit.collider.GetComponentInParent<RepairPart>() == HeldPart) continue;
                if (!found || hit.distance < nearest.distance) { nearest = hit; found = true; }
            }
            return found;
        }

        bool DropIsBlocked(Transform anchor, Ray ray)
        {
            if (!RaycastWithoutHeld(ray, out RaycastHit obstacle)) return false;
            bool targetHit = obstacle.collider.transform == anchor || obstacle.collider.transform.IsChildOf(anchor)
                || DriveStand != null && anchor == DriveStand.Socket
                    && obstacle.collider.GetComponentInParent<DriveTestStand>() == DriveStand;
            return !targetHit && obstacle.distance < Vector3.Dot(anchor.position - ray.origin, ray.direction) - .12f;
        }

        bool CanPlaceHeld(Transform anchor) => DriveStand != null && anchor == DriveStand.Socket
            ? DriveStand.CanLoad(robot, HeldPart, out _) : robot.CanPlace(HeldPart, true, out _);

        void SetDropAnchor(Transform anchor)
        {
            if (DropAnchor == anchor) return;
            DropAnchor = anchor;
            foreach (var zone in placementZones)
            {
                if (zone == null) continue;
                zone.SnapReady = zone.Target == anchor;
                zone.Tint = zone.SnapReady ? new Color(.36f, 1f, .65f) : new Color(1f, .76f, .3f);
            }
        }

        void ShowPlacementTarget(Transform anchor)
        {
            if (anchor == null || !CanPlaceHeld(anchor)) return;
            Canvas owner = hint != null ? hint.canvas : GetComponentInChildren<Canvas>();
            if (owner == null) return;
            var marker = new GameObject("PlacementZonePreview", typeof(RectTransform), typeof(CanvasRenderer), typeof(RepairHintView));
            marker.transform.SetParent(owner.transform, false);
            var zone = marker.GetComponent<RepairHintView>();
            zone.Tint = new Color(1f, .76f, .3f);
            zone.Show(anchor, player.View, 0f, .18f);
            placementZones.Add(zone);
        }

        void ShowPlacementTargets()
        {
            if (IsBorisLid) return;
            if (placementZones.Count > 0) return;
            ShowPlacementTarget(HeldPart.InstallationAnchor);
            if (HeldPart.Kind == RepairPartKind.Drive && DriveStand != null) ShowPlacementTarget(DriveStand.Socket);
        }

        void HidePlacementTargets()
        {
            SetDropAnchor(null);
            placement = null;
            PlacementContact = null;
            placementConfirmed = false;
            foreach (var zone in placementZones)
                if (zone != null) { zone.Hide(); Destroy(zone.gameObject); }
            placementZones.Clear();
        }

        void ArmPlacement(Vector2 pointer, Vector3 contact, bool returnOnClick)
        {
            placementArmed = true;
            // Allow a direct two-click drag to start at the lip of the tray.
            // Only automatic inspection waits for the hands to close.
            coverInspectAfter = IsBorisLid && HeldPart.IsSupported && SettingsMenu.ToggleHoldEnabled
                ? Time.time + MasterPresence.PanelGripTime : 0;
            placementReturnOnClick = returnOnClick;
            placementPointer = pointer;
            localGrip = HeldPart.transform.InverseTransformPoint(contact);
        }

        void BeginPartMotion()
        {
            clearOfRail = true;
            coverEngaged = false;
            placementRestPose = activeWorkbench.BeginPlacement(HeldPart);
            placementDragging = true;
            placementArmed = false;
            placementRotation = HeldPart.transform.rotation;
            gripOffset = HeldPart.transform.TransformVector(localGrip);
            placementPlane = new Plane(player.View.transform.forward, HeldPart.transform.position + gripOffset);
            guideDirection = Vector3.zero;
            ShowPlacementTargets();
            placement ??= new PartPlacement(HeldPart);
        }

        void MoveSelectedPart(Ray ray, bool confirm)
        {
            if (IsBorisLid)
            {
                MoveLooseCover(ray, confirm);
                return;
            }
            Transform target = placementConfirmed ? DropAnchor : FindDropAnchor(ray);
            bool blocked = target != null && (!CanPlaceHeld(target) || !placement.Fits(target));
            SetDropAnchor(blocked ? null : target);
            foreach (var zone in placementZones)
            {
                zone.Tint = zone.Target == target && blocked ? new Color(1f, .36f, .22f)
                    : zone.SnapReady ? new Color(.36f, 1f, .65f) : new Color(1f, .76f, .3f);
                placement.DrawTarget(zone.Target, zone.Target == target && blocked);
            }
            PlacementContact = null;
            if (blocked)
            {
                if (confirm || placementConfirmed) { RejectPlacement(); return; }
                if (placement.Obstacle) PlacementContact = placement.Contact;
                // A newly obstructed seat must not kick a stationary hand out of hover.
                if (ray.direction == guideDirection) return;
            }
            if (target == null || blocked)
            {
                guideDirection = Vector3.zero;
                if (confirm) PutPartDown(ray);
                else if (placementPlane.Raycast(ray, out float distance))
                {
                    placement.Follow(ray.GetPoint(distance), placementRotation, gripOffset);
                    if (placement.Obstacle) PlacementContact = placement.Contact;
                }
                return;
            }
            guideDirection = ray.direction;
            if (confirm && !placementConfirmed)
            {
                placementConfirmed = true;
                seatingTime = 0f;
            }
            if (placement.Guide(target, placementConfirmed) && placementConfirmed) FinishPlacement(ray);
            else if (placementConfirmed && (seatingTime += Time.deltaTime) > 1.2f) RejectPlacement();
            else if (placement.Obstacle) PlacementContact = placement.Contact;
        }

        void RejectPlacement()
        {
            var obstacle = placement.Obstacle;
            CancelPart();
            if (obstacle != null) GetComponent<RepairFeedback>()?.Pulse(obstacle.transform, false);
            Say("Освободите место у гнезда");
        }

        bool PointsAtBrush(Ray ray) => brush != null && RaycastWithoutHeld(ray, out var hit)
            && hit.collider.GetComponentInParent<BrushTool>() == brush;

        void TickSelectedPart(Vector2 pointer, bool overUI)
        {
            ClearObservation();
            Ray ray = player.View.ScreenPointToRay(pointer);
            bool twoClicks = SettingsMenu.ToggleHoldEnabled;
            // Crossing a tool slot is still part of the drag. Only an actual
            // press on the brush hands the part back to inspection.
            bool pressed = primary.WasPressedThisFrame();
            bool confirm = twoClicks ? pressed : !primary.IsPressed();
            if (twoClicks && pressed && !placementConfirmed && !placementArmed &&
                (overUI ? repairHUD && repairHUD.OverBrush(pointer)
                        : PointsAtBrush(ray)))
            {
                if (placementDragging)
                {
                    var part = HeldPart;
                    CancelPart();
                    if (!part.IsInstalled)
                    {
                        HeldPart = part;
                        activeWorkbench.Focus(part);
                    }
                }
                placementPointer = pointer;
                if (!overUI) ToggleBrush();
                return;
            }
            if (placementDragging)
            {
                if (overUI && confirm && !placementConfirmed) { CancelPart(); return; }
                if (HeldPart.IsInstalled) { TickCoverPull(ray, confirm); return; }
                IsViewMoving = activeWorkbench.UpdateView(Vector2.zero, 0f);
                MoveSelectedPart(ray, confirm);
                return;
            }
            if (placementArmed)
            {
                if (overUI && confirm) { CancelPart(); return; }
                // The last movement and button-up can arrive together.
                if (!twoClicks && (primary.IsPressed() || primary.WasReleasedThisFrame())
                    && Vector2.Distance(pointer, placementPointer) > 12f)
                {
                    BeginPartMotion();
                    MoveSelectedPart(ray, confirm);
                    return;
                }
                if (primary.IsPressed())
                {
                    return;
                }
                placementArmed = false;
                if (placementReturnOnClick) CancelPart();
            }
            if (HeldPart == null) return;
            if (!overUI && alignInspection.WasPressedThisFrame())
            {
                if (session != null && session.IsIntroductionPending) CancelPart();
                activeWorkbench.AlignInspection();
                return;
            }
            bool rotating = !overUI && orbit.IsPressed();
            if (twoClicks && !overUI && !rotating && Vector2.Distance(pointer, placementPointer) > 12f)
            {
                BeginPartMotion();
                MoveSelectedPart(ray, primary.WasPressedThisFrame());
                return;
            }
            float zoom = !overUI ? scroll.ReadValue<Vector2>().y : 0f;
            if (rotating || zoom != 0) coverInspectAfter = 0;
            IsViewMoving = Time.time >= coverInspectAfter && activeWorkbench.UpdateView(
                rotating ? orbitDelta.ReadValue<Vector2>() : Vector2.zero, zoom) || rotating;
            if (twoClicks)
            {
                if (rotating) placementPointer = pointer;
                ShowPlacementTargets();
                placement ??= new PartPlacement(HeldPart);
                if (!overUI && !rotating && pointer != placementPointer && FindDropAnchor(ray) != null)
                {
                    BeginPartMotion();
                    MoveSelectedPart(ray, primary.WasPressedThisFrame());
                    return;
                }
                foreach (var zone in placementZones) placement.DrawTarget(zone.Target);
            }
            if (overUI || rotating || !primary.WasPressedThisFrame()) return;
            if (!twoClicks && Physics.Raycast(ray, out RaycastHit front, RepairReach, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore)
                && front.collider.GetComponentInParent<RepairPart>() == HeldPart)
            {
                ArmPlacement(pointer, front.point, true);
                return;
            }
            if (!twoClicks && PointsAtBrush(ray))
            {
                ToggleBrush();
                return;
            }
            PutPartDown(ray);
        }

        void FinishPlacement(Ray ray)
        {
            Transform destination = DropAnchor;
            if (destination == null || !CanPlaceHeld(destination)) { PutPartDown(ray); return; }
            RepairPart part = HeldPart;
            bool placed = DriveStand != null && destination == DriveStand.Socket
                ? DriveStand.TryLoad(robot, part, out string reason, placementRestPose)
                : robot.TryPlace(part, true, out reason);
            if (!placed)
            {
                CancelPart();
                Say(reason);
                GetComponent<RepairFeedback>()?.Pulse(part.transform, false);
                return;
            }
            placementArmed = placementDragging = false;
            HeldPart = null;
            HidePlacementTargets();
            activeWorkbench.Focus(null);
            GetComponent<RepairFeedback>()?.Pulse(part.transform, true);
            Say("");
        }

        void PutPartDown(Ray ray)
        {
            RepairPart part = HeldPart;
            if (session != null && session.IsIntroductionPending)
            {
                bool canInstall = robot.CanPlace(part, true, out string reason);
                CancelPart();
                part.ParkOnTray();
                Say(canInstall ? "Мимо гнезда · деталь снова в лотке" : reason);
                return;
            }
            bool onTable = RaycastWithoutHeld(ray, out RaycastHit hit)
                && hit.collider.GetComponentInParent<Workbench>() == activeWorkbench
                && (hit.collider.name == "TableTop" || hit.collider.name == "ServiceMat");
            Vector3 point = hit.point;
            CancelPart();
            if (onTable)
            {
                if (!part.PlaceOnTable(point)) Say("Освободите место на столе");
            }
            else if (robot != null && robot.IsMira && hit.collider != null
                && hit.collider.GetComponentInParent<RobotRepair>() == robot
                && !robot.CanPlace(part, true, out string blocked)) Say(blocked);
        }

        void CancelPart()
        {
            if (HeldPart != null && HeldPart.IsInstalled) { EndCoverPull(); return; }
            if (IsBorisLid && placementDragging)
            {
                HeldPart.RailMotion(0);
                HeldPart.ParkOnTray();
                coverEngaged = false;
                placementDragging = false;
            }
            if (HeldPart != null)
            {
                if (placementDragging)
                {
                    HeldPart.transform.SetPositionAndRotation(placementRestPose.position, placementRestPose.rotation);
                    HeldPart.SetSupported(true);
                    HeldPart.SynchronizePhysicsPose();
                }
                activeWorkbench?.ReturnToOverview(true);
                HeldPart = null;
                if (activeWorkbench != null && activeWorkbench.IsOccupied) activeWorkbench.Focus(null);
            }
            placementArmed = placementDragging = false;
            HidePlacementTargets();
        }

        public void RecoverLooseParts()
        {
            if (!IsAtWorkbench || robot == null || robot.IsTesting || robot.IsOnDriveStand) return;
            if (screwdriver != null) screwdriver.End();
            if (soldering != null) soldering.End();
            if (selectedTool != null) selectedTool.End();
            ClearObservation();
            CancelPart();
            activeWorkbench.ReturnToOverview(true);
            foreach (RepairPart part in robot.GetComponentsInChildren<RepairPart>())
            {
                if (part.IsInstalled || part.IsStowing) continue;
                if (robot.IsMira || session != null && session.IsIntroductionPending) part.ParkOnTray();
                else
                {
                    part.SetSupported(false);
                    part.RecoverToTable();
                }
            }
            activeWorkbench.Focus(null);
            Say("Снятые детали возвращены на стол");
        }

        void Say(string message, bool priority = false)
        {
            priorityFeedback = priority;
            feedback = message;
            feedbackUntil = Time.time + 3f;
        }

        // Escape belongs to the topmost interaction. P always bypasses this check.
        internal bool CanPauseWithEscape => !IsAtWorkbench && !IsAtOrderDesk && !IsAtEquipmentShop
            && session?.Epilogue?.ReadingNote != true
            && !ReadingJournal && !ReadingCard && !ShowingCoast && !player.IsReturning && carryCandidate == null
            && session?.Arrival?.BlocksInput != true && session?.Arrival?.CarryingPhoto != true && session?.Window?.IsCarryingParcel != true
            && session?.Transport?.IsCarrying != true;

        // A release over the pause menu must never drop a part or finish a tool stroke.
        internal void InterruptGesture()
        {
            if (session && session.Opening) session.Opening.CancelPull();
            if (activeEquipmentShop != null) activeEquipmentShop.InterruptConsoleGesture();
            if (bobBench) bobBench.InterruptGesture();
            CancelLimb();
            carryCandidate = null;
            if (PointedScrew != null) PointedScrew.SetHovered(false);
            if (session != null && session.Transport != null) session.Transport.CancelCarry();
            if (session != null && session.Window != null) session.Window.CancelParcel();
            ClearObservation();
            if (screwdriver != null) screwdriver.End();
            if (soldering != null) soldering.End();
            if (selectedTool != null) selectedTool.End();
            if (placementDragging) CancelPart();
            else HidePlacementTargets();
            placementArmed = false;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && Time.timeScale != 0)
            {
                InterruptGesture();
                CancelPart();
                if (!AtSpecialBench && activeWorkbench != null) activeWorkbench.AlignInspection();
                if (DriveStand != null) DriveStand.Cancel();
                if (robot != null) robot.CancelTest();
            }
        }

        public bool IsPointerOverUI => ReadingJournal || PointerOverUI();

        bool PointerOverUI()
        {
            if (EventSystem.current == null) return false;
            Vector2 position = Cursor.lockState == CursorLockMode.Locked
                ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
                : Mouse.current?.position.ReadValue() ?? Vector2.zero;
            uiHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, uiHits);
            return uiHits.Count > 0;
        }

        void LeaveSpecialBench()
        {
            if (!AtSpecialBench) return;
            bobBench = null;
            zhuzhaBench = null;
            ExitWorkbench();
        }

        public void ExitWorkbench()
        {
            if (AtSpecialBench)
            {
                MonoBehaviour closing = bobBench ? bobBench : zhuzhaBench;
                bobBench = null;
                zhuzhaBench = null;
                closing.enabled = false;
                Destroy(closing);
            }
            // The debug panel can disable input before the next HUD update.
            if (activeWorkbench != null && repairHUD != null) repairHUD.ShowShop("");
            CancelLimb();
            LimbFeedback = "";
            waitForPrimaryRelease = false;
            PointedStand = null;
            PointedObject = null;
            IsViewMoving = false;
            ClearObservation();
            CancelPart();
            SelectTool(null);
            if (robot != null) robot.CancelTest();
            screwdriver = null;
            brush = null;
            soldering = null;
            PointedScrew = null;
            PointedPart = null;
            PointedConnector = null;
            PointedDirt = null;
            PointedJoint = null;
            PointedTestButton = false;
            PointedBoris = false;
            robot = null;
            PointedTool = null;
            Say("");
            if (activeWorkbench != null) activeWorkbench.Exit(!isActiveAndEnabled || !activeWorkbench.isActiveAndEnabled);
            activeWorkbench = null;
            bench.Disable();
            shop.Enable();
            SetCursor(false);
        }

        public void ResetRepair()
        {
            if (!IsAtWorkbench || AtSpecialBench) return;
            CancelLimb();
            PointedStand = null;
            ClearObservation();
            CancelPart();
            SelectTool(null);
            RobotRepair replacement = activeWorkbench.ResetRobot();
            if (replacement == null) { Say("Повторение недоступно: отсутствует исходный робот"); return; }
            robot = replacement;
            PointedScrew = null;
            PointedPart = null;
            PointedConnector = null;
            PointedDirt = null;
            PointedJoint = null;
            PointedTestButton = false;
            PointedBoris = false;
            Say("Новый ремонт: робот и инструменты готовы");
            PointedTool = null;
            if (ActiveOrder != null) Say("Текущий заказ начат заново");
        }

        public void CloseOrderDesk()
        {
            if (activeOrderDesk != null) activeOrderDesk.Hide();
            activeOrderDesk = null;
            bench.Disable();
            shop.Enable();
            SetCursor(false);
        }

        public void CloseEquipmentShop()
        {
            if (activeEquipmentShop != null) activeEquipmentShop.Hide();
            activeEquipmentShop = null;
            bench.Disable();
            shop.Enable();
            SetCursor(false);
        }

        static void SetCursor(bool atBench)
        {
            Cursor.lockState = atBench ? CursorLockMode.Confined : CursorLockMode.Locked;
            Cursor.visible = atBench;
        }

        void OnDisable()
        {
            if (session && session.Opening) session.Opening.CancelPull();
            if (session != null && session.Window != null) session.Window.Paid -= ShowReceipt;
            card?.Close();
            if (repairHUD != null) repairHUD.ShowShop("");
            if (session != null && session.Transport != null) session.Transport.CancelCarry();
            if (session != null && session.Window != null) session.Window.CancelParcel();
            CloseEquipmentShop();
            CloseOrderDesk();
            ExitWorkbench();
            actions.Disable();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void OnDestroy()
        {
            if (exitButton != null) exitButton.onClick.RemoveListener(ExitWorkbench);
            if (restartButton != null) restartButton.onClick.RemoveListener(ResetRepair);
            if (alignInspectionButton != null) alignInspectionButton.onClick.RemoveListener(AlignInspection);
            Destroy(actions);
        }
    }
}
