using UnityEngine;

namespace BORis
{
    public sealed partial class WorkshopSession : MonoBehaviour
    {
        static bool loadIntroduction;
        static string selectedPath;
        [SerializeField] bool standaloneIntroduction;
        bool savedAtWorkbench, savedCoverParked;
        int savedCleanZones;
        IntroductionRepair savedRepair;
        float nextRepairSave;
        [SerializeField] OrderDefinition introductionOrder;
        [SerializeField] Transform introductionStart;
        [SerializeField] GameObject introductionKit;
        [SerializeField] WorkshopOpening opening;
        [SerializeField] Workbench workbench;
        [SerializeField] RobotTransport transport;
        [SerializeField] ServiceWindow serviceWindow;
        public RobotTransport Transport => transport;
        internal bool OnWorkbench => workbench != null && workbench.HasRobot;
        internal Transform BenchTarget => workbench != null ? workbench.transform.Find("ServiceMat") : null;
        public ServiceWindow Window => serviceWindow;
        public WorkshopOpening Opening => opening;
        public FirstArrival Arrival { get; private set; }
        public bool TabletConnected => Arrival == null || Arrival.Connected;
        public string[] CompletedOrderIds { get; private set; } = System.Array.Empty<string>();
        bool visitorCalled;
        internal bool FirstShiftDemo { get; private set; }
        internal ShiftEnding Ending { get; private set; }
        internal ShiftEpilogue Epilogue { get; private set; }

        public string RoomGoal
        {
            get
            {
                if (!IsProgressReady) return "";
                if (serviceWindow == null) return "";
                if (Epilogue != null) return Epilogue.Goal;
                if (IsBorisWalking) return "";
                if (serviceWindow.IsBusy) return serviceWindow.Phase == ServiceWindowPhase.Departing
                    ? "Идёт выдача заказа" : "Лента движется";
                if (VisitorRobot != null) return $"У окна · {OfferedOrder.ClientName}";
                if (ParcelPending) return serviceWindow.ParcelStatus;
                if (ActiveOrder != null)
                {
                    if (transport != null && transport.IsAtDelivery) return IsRepairComplete
                        ? "Лента готова к отправке" : "Обслуживание ещё не закончено";
                    if (workbench.HasRobot && BobState?.table.raised == true) return BobGoal();
                    if (IsRepairComplete) return "Заказ готов к выдаче";
                    if (workbench.HasRobot && BobState != null) return BobGoal();
                    if (workbench.HasRobot && ZhuzhaState != null) return ZhuzhaState.Goal;
                    if (workbench.HasRobot) return RepairChecklistView.GoalFor(ActiveRobot, ActiveOrder,
                        !ActiveOrder.RequiresCleaning || ActiveRobot.CheckCleaning(out _));
                    return "Заказ принят · верстак свободен";
                }
                if (IsIntroductionPending && Arrival != null) return Arrival.Goal;
                if (EquipmentOfferPending) return "На терминале новое предложение";
                if (IsIntroductionPending) return "Борис не отвечает";
                return serviceWindow.CanCallVisitor ? $"Ждёт ответа · {OfferedOrder.ClientName}" : "";
            }
        }
        [SerializeField] OrderDefinition[] orders = System.Array.Empty<OrderDefinition>();
        // shortcut: scene-authored readiness; enable only after the soldering tool and its orders are integrated.
        [SerializeField] bool solderingRepairsReady;
        int nextOrder;
        WorkshopProgressStore progressStore;
        CoastalWeather weather;
        CoastalWeather.State coast;
        WorkshopOpening.SavedState room;
        FirstArrival.State arrivalState;
        EquipmentShop installedConsole;
        internal OrderDefinition FirstRepair => introductionOrder;
        public int Day { get; private set; } = 1;
        public double PlaySeconds { get; private set; }
        public long LastSavedUtcTicks { get; private set; }
        const double AutosaveInterval = 45;
        double nextAutosave;
        bool retryAutosave, leavingWorkshop;

        internal void UpdateWeather(CoastalWeather.State state, bool checkpoint, bool newDay)
        {
            coast = state;
            if (newDay && Day < int.MaxValue)
            {
                Day++;
                // Preserve anyone already called to the belt, even before acceptance.
                if (Day == 2 && ActiveOrder == null && !visitorCalled && VisitorRobot == null && MiraReturnPending)
                    nextOrder = MiraReturnIndex(nextOrder);
            }
            if (checkpoint) nextAutosave = PlaySeconds;
        }

        void CaptureRoom()
        {
            if (opening != null) room = opening.Capture();
            // A quit during the initial fade must not skip the lift on resume.
            if (Arrival != null && !Arrival.InPrelude)
            {
                Arrival.CaptureInk();
                arrivalState = Arrival.Progress;
            }
            if (opening != null && opening.HasStartedShift && !coast.started && weather != null)
            {
                // The light can be switched on and the menu opened before the next weather tick.
                coast = weather.Current;
                coast.started = true;
            }
        }

        void OnDisable()
        {
            // Unity can disable the room and the workbench first. Use the last stable frame.
            if (standaloneIntroduction && IsProgressReady && !leavingWorkshop)
                SaveWorkshop(false, out _);
        }
        string lastDeliveredInstance;
        OrderDefinition visitorOrder;
        RobotRepair visitorRobot;

        string announcedRepair;
        public bool IsRepairComplete => !IsIntroductionPending && ActiveRobot != null && (BobState != null
            ? BobState.Finished && BobPartsAvailable(BobState) && !ParcelPending
            : ZhuzhaState != null ? ZhuzhaState.Ready && TweezersOnBench && !ParcelPending
            : ActiveRobot.TestResult == RobotTestResult.Passed
                && (!ActiveOrder.RequiresCleaning || ActiveRobot.CheckCleaning(out _)));

        void Update()
        {
            if (workbench == null || !workbench.RobotOnTable
                || serviceWindow != null && serviceWindow.Phase == ServiceWindowPhase.Departing
                || !IsRepairComplete || announcedRepair == ActiveOrderId) return;
            announcedRepair = ActiveOrderId;
            WorkshopAudio.Play(WorkshopSound.RepairComplete, .55f);
        }

        public const int SolderingStationPrice = 180;
        public bool HasSolderingStation { get; private set; }
        public bool SolderingStationOrdered { get; private set; }
        public bool EquipmentOfferPending { get; private set; }
        public System.Collections.Generic.IReadOnlyList<OrderDefinition> Orders => orders;
        public bool SolderingRepairsReady => solderingRepairsReady;
        public bool CanOfferSolderingOrders => HasSolderingStation && solderingRepairsReady;
        public bool UsesIntroductionProfile { get; private set; }
        public bool IsIntroductionPending => UsesIntroductionProfile && nextOrder == -1;
        public bool IsBorisWalking => IsIntroductionPending && workbench != null && workbench.LeavingBench;
        public RobotRepair Companion { get; private set; }
        public bool IntroductionCheckpointPending { get; private set; }
        internal static void SelectMenuProfile(bool introduction, string path = null)
        {
            loadIntroduction = introduction;
            selectedPath = path;
        }
        public OrderDefinition OfferedOrder
        {
            get
            {
                if (VisitorRobot != null && workbench != null && workbench.Robot == visitorRobot) return visitorOrder;
                if (IsIntroductionPending) return introductionOrder;
                if (Ending != ShiftEnding.None) return null;
                return AvailableOrder(nextOrder);
            }
        }
        public OrderDefinition WaitingOrder => ActiveOrder == null ? OfferedOrder
            : FirstShiftDemo && ZhuzhaState != null ? null : AvailableOrder(FollowingOrderIndex());

        // Only a completed Z-001 defers Mira. Old saves can still have C at the
        // front of the queue or on the bench on day one.
        bool MiraReturnPending => standaloneIntroduction &&
            System.Array.LastIndexOf(CompletedOrderIds, OrderDefinition.ZhuzhaId) > System.Array.LastIndexOf(CompletedOrderIds, "C");

        int MiraReturnIndex(int fallback)
        {
            if (!CanOfferSolderingOrders) return fallback;
            int index = System.Array.FindIndex(orders, order => order != null && order.OrderId == "C");
            return index >= 0 ? index : fallback;
        }

        int FollowingOrderIndex()
        {
            if (orders == null || orders.Length == 0) return 0;
            int index = (System.Array.IndexOf(orders, ActiveOrder) + 1) % orders.Length;
            if (ActiveOrder.OrderId == "C" || ZhuzhaState == null && !MiraReturnPending) return index;
            if (Day > 1) return MiraReturnIndex(index);
            // Keep the rest of the queue open while the player finishes the shift.
            for (int i = 0; i < orders.Length; i++)
            {
                var order = orders[index];
                if (order != null && order.OrderId != "C" && order.OrderId != "A-001"
                    && (!order.RequiresSolderingStation || CanOfferSolderingOrders)) break;
                index = (index + 1) % orders.Length;
            }
            return index;
        }

        OrderDefinition AvailableOrder(int start)
        {
            if (orders == null) return null;
            for (int i = 0; i < orders.Length; i++)
            {
                OrderDefinition order = orders[(start + i) % orders.Length];
                if (order != null && (!order.RequiresSolderingStation || CanOfferSolderingOrders)) return order;
            }
            return null;
        }
        public OrderDefinition ActiveOrder { get; private set; }
        public string ActiveOrderId { get; private set; }
        public int ActiveOrderReward { get; private set; }
        public int Balance { get; private set; }
        public int CompletedOrders { get; private set; }
        public RobotRepair ActiveRobot => ActiveOrder != null && workbench != null ? workbench.Robot : null;
        public RobotRepair VisitorRobot => ActiveOrder == null && visitorRobot != null ? visitorRobot : null;
        public bool IsProgressReady { get; private set; }
        public string SaveStatus { get; private set; } = "Загрузка прогресса…";
        public string SavePath => progressStore != null ? progressStore.FilePath : WorkshopProgressStore.DefaultPath;
        public const string SaveRule = "Деньги и покупки сохраняются. После запуска незавершённый ремонт начинается заново.";

        void Start()
        {
            if (IsProgressReady) return; // Already restored by the title screen.
            if (standaloneIntroduction) weather = FindAnyObjectByType<CoastalWeather>();
            UsesIntroductionProfile = standaloneIntroduction || loadIntroduction;
            loadIntroduction = false;
            string path = standaloneIntroduction
                ? selectedPath ?? WorkshopProgressStore.CoastalPath
                : UsesIntroductionProfile ? WorkshopProgressStore.IntroductionPath : WorkshopProgressStore.DefaultPath;
            selectedPath = null;
            progressStore = new WorkshopProgressStore(path, UsesIntroductionProfile ? 2 : 1);
            PrepareBench();
            TryReloadProgress(out _);
        }

        void PrepareBench()
        {
            if (standaloneIntroduction)
            {
                C07Workshop.Install(weather, this);
                installedConsole = serviceWindow.GetComponentInChildren<EquipmentShop>(true);
            }
            if (workbench != null)
            {
                foreach (var tool in workbench.GetComponentsInChildren<SolderingTool>(true)) tool.Bind(this);
                workbench.ClearRobot();
                if (standaloneIntroduction) SpareDriveDrawer.Prepare(this, workbench);
            }
        }

        // The menu stages one already-validated snapshot. It never owns a save file.
        internal bool StageMenu(WorkshopProgress data)
        {
            if (enabled || progressStore != null || data == null || data.nextOrder == introductionOrder.OrderId)
                return false;
            leavingWorkshop = true;
            UsesIntroductionProfile = true;
            weather = FindAnyObjectByType<CoastalWeather>();
            PrepareBench();
            string reason = "";
            return RestoreSnapshot(data, ref reason);
        }

        // Only a matching, freshly read file may turn the staged room into a writable session.
        internal void ResumeMenu(WorkshopProgressStore store, WorkshopProgress data, PlayerController player)
        {
            progressStore = store;
            PreparePlayer(player, false, data);
            leavingWorkshop = false;
            enabled = true;
            StartEpilogue();
        }

        void PreparePlayer(PlayerController player, bool firstArrival, WorkshopProgress data)
        {
            if (player == null) return;
            Transform start = firstArrival && opening != null ? opening.CorridorStart : introductionStart;
            if (start != null) player.PlaceAt(start);
            if (!standaloneIntroduction) return;
            var arrival = data?.arrival ?? default;
            // Pre-tablet v2 repairs already had access to the repair journal.
            if (!arrival.visited && (!IsIntroductionPending || ActiveOrder != null))
                arrival.visited = arrival.caseOpen = arrival.tabletTaken = arrival.connected = arrival.messageSeen = true;
            Arrival = gameObject.AddComponent<FirstArrival>();
            Arrival.Prepare(this, player, firstArrival && !arrival.visited, arrival);
        }

        public bool TryReloadProgress(out string reason)
        {
            reason = "";
            if (IsProgressReady) { reason = "Прогресс уже загружен"; return false; }
            // The editor can start directly in CoastalWorkshop, bypassing the main menu.
            // Never bind an autosaving session to the original single-playthrough file.
            if (standaloneIntroduction && progressStore?.FilePath == WorkshopProfiles.LegacyPath)
            {
                if (!WorkshopProfiles.TryMigrate(out reason))
                {
                    SaveStatus = reason;
                    return false;
                }
                progressStore = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
            }
            if (progressStore == null || !progressStore.TryLoad(out WorkshopProgress data, out reason))
            {
                SaveStatus = reason;
                return false;
            }
            return RestoreSnapshot(data, ref reason);
        }

        bool RestoreSnapshot(WorkshopProgress data, ref string reason)
        {
            bool introduction = UsesIntroductionProfile && introductionOrder != null
                && (data == null || data.nextOrder == introductionOrder.OrderId);
            int restoredNext = introduction ? -1 : data != null && orders != null
                ? System.Array.FindIndex(orders, o => o != null && o.OrderId == data.QueuedOrder) : 0;
            OrderDefinition restoredOrder = data != null && !string.IsNullOrEmpty(data.activeOrder) && orders != null
                ? System.Array.Find(orders, o => o != null && o.OrderId == data.activeOrder) : null;
            if (introduction && data?.activeOrder == introductionOrder.OrderId) restoredOrder = introductionOrder;
            if (data != null && (!introduction && (restoredNext < 0 || data.introductionAtWorkbench)
                || introduction && restoredOrder != null && restoredOrder != introductionOrder
                || !string.IsNullOrEmpty(data.activeOrder)
                && (restoredOrder == null || !restoredOrder.IsValid || restoredOrder.RequiresSolderingStation && !data.hasSolderingStation
                    || restoredOrder.OrderId == OrderDefinition.ZhuzhaId && (!standaloneIntroduction || data.activeReward != restoredOrder.Reward))))
                reason = "Сохранение не подходит текущим заказам. Файл не изменён. Повторите загрузку у окна.";
            else if (UsesIntroductionProfile && (introductionOrder == null || !introductionOrder.IsValid || introductionKit == null))
                reason = "Не удалось найти Бориса и комплект у верстака. Проверьте настройки мастерской.";
            else if (workbench == null || !workbench.isActiveAndEnabled || !workbench.ClearRobot()
                || restoredOrder != null && workbench.LoadRobot(restoredOrder.PrefabFor(standaloneIntroduction)) == null)
                reason = "Не удалось восстановить верстак. Повторите загрузку у окна.";
            else
            {
                Balance = data != null ? data.balance : 0;
                Day = Mathf.Max(1, data?.day ?? 1);
                FirstShiftDemo = data?.firstShiftDemo == true;
#if BORIS_DEMO
                FirstShiftDemo = standaloneIntroduction;
#endif
                Ending = data?.ending ?? ShiftEnding.None;
                PlaySeconds = data?.playSeconds ?? 0;
                LastSavedUtcTicks = data?.savedUtcTicks ?? 0;
                nextAutosave = PlaySeconds + AutosaveInterval;
                HasSolderingStation = introduction || data != null && data.hasSolderingStation;
                SolderingStationOrdered = data != null && data.solderingStationOrdered;
                EquipmentOfferPending = data != null && data.equipmentOfferPending;
                CompletedOrders = data != null ? data.completedOrders : 0;
                CompletedOrderIds = data?.completedOrderIds ?? System.Array.Empty<string>();
                visitorCalled = data != null && data.visitorCalled;
                nextOrder = restoredNext;
                ActiveOrder = restoredOrder;
                ActiveOrderId = data?.activeInstance;
                ActiveOrderReward = data != null ? data.activeReward : 0;
                RestoreSupply(data);
                RestoreBenchStates();
                if (data != null) spareGear = data.GearLocation(BobState);
                if (introductionKit != null) introductionKit.SetActive(UsesIntroductionProfile);
                if (UsesIntroductionProfile) BorisRamp.Prepare(introductionKit.transform);
                if (restoredOrder != null)
                {
                    if (introduction) workbench.PrepareIntroduction(introductionKit.transform);
                    if (introduction && data.introductionAtWorkbench)
                    {
                        savedAtWorkbench = true;
                        savedCoverParked = data.introductionCoverParked;
                        savedCleanZones = data.introductionCleanZones;
                        savedRepair = data.introductionRepair;
                        ActiveRobot.RestoreIntroductionCleaning(savedCleanZones, savedCoverParked);
                        ActiveRobot.RestoreIntroductionRepair(savedRepair);
                    }
                    else if (!introduction && savedCustomer.location != CustomerLocation.Reception)
                        RestoreCustomer();
                    else
                    {
                        PrepareCustomer(ActiveRobot, restoredOrder);
                        if (transport != null) transport.ReceiveRobot();
                    }
                }
                if (UsesIntroductionProfile)
                {
                    if (!introduction)
                    {
                        // The v2 queue is the durable unlock, including saves made before the walk existed.
                        Companion = workbench.InstantiateAtBench(introductionOrder.RobotPrefab);
                        Companion.IsIntroduction = true;
                        Companion.RestoreCompanion(introductionKit.transform);
                        Companion.transform.SetParent(null, true);
                        introductionKit.SetActive(false);
                    }
                    if (weather != null && data != null) coast = weather.Restore(data.coast);
                    bool firstArrival = introduction && restoredOrder == null && !visitorCalled && !coast.started;
                    if (opening != null) opening.Prepare(firstArrival, standaloneIntroduction && introduction);
                    PreparePlayer(FindAnyObjectByType<PlayerController>(), firstArrival, data);
                    if (standaloneIntroduction)
                    {
                        if (opening != null && data != null) opening.Restore(data.room);
                        CaptureRoom();
                    }
                }
                lastDeliveredInstance = data?.lastDeliveredInstance;
                IsProgressReady = true;
                if (ParcelAtWindow && serviceWindow != null)
                    serviceWindow.RestoreParcel();
                else if (visitorCalled && serviceWindow != null && TryPrepareVisitor(out _))
                    serviceWindow.RestoreVisitor();
                else if (Companion != null && ActiveOrder == null && serviceWindow != null)
                    serviceWindow.OpenReception(false);
                if (installedConsole && data != null) installedConsole.RestoreConsole(data.console);
                if (enabled) StartEpilogue();
                SaveStatus = reason.Length > 0 ? reason : savedAtWorkbench ? "Борис на верстаке. Этапы ремонта восстановлены."
                    : introduction ? restoredOrder != null ? "Борис ждёт на ленте." : "Завершённые этапы ремонта Бориса сохраняются."
                    : standaloneIntroduction ? "Состояние мастерской восстановлено."
                    : restoredOrder != null
                    ? "Заказ восстановлен с начала ремонта. Деньги и оборудование загружены."
                    : data != null ? "Прогресс загружен. " + SaveRule : SaveRule;
                return true;
            }
            SaveStatus = reason;
            return false;
        }

        WorkshopProgress Snapshot(bool captureRoom = true)
        {
            if (standaloneIntroduction && captureRoom) CaptureRoom();
            return new WorkshopProgress
            {
                version = UsesIntroductionProfile ? 2 : 1, balance = Balance, hasSolderingStation = HasSolderingStation, completedOrders = CompletedOrders,
                firstShiftDemo = FirstShiftDemo, ending = Ending,
                solderingStationOrdered = SolderingStationOrdered, equipmentOfferPending = EquipmentOfferPending,
                nextOrder = IsIntroductionPending ? introductionOrder.OrderId
                    : orders != null && orders.Length > 0 && orders[nextOrder] != null ? orders[nextOrder].OrderId : "",
                activeOrder = ActiveOrder != null ? ActiveOrder.OrderId : "", activeInstance = ActiveOrderId,
                activeReward = ActiveOrderReward, lastDeliveredInstance = lastDeliveredInstance,
                introductionAtWorkbench = savedAtWorkbench, introductionCoverParked = savedCoverParked,
                introductionCleanZones = savedCleanZones, introductionRepair = savedRepair,
                coast = coast, arrival = arrivalState, room = room, day = Day, playSeconds = PlaySeconds,
                console = installedConsole ? installedConsole.CaptureConsole() : default,
                visitorCalled = visitorCalled, completedOrderIds = CompletedOrderIds,
                customer = savedCustomer, spareDrive = spareDrive, paymentDue = DrivePaymentDue, parcelAtWindow = ParcelAtWindow,
                spareGear = spareGear, gearSupplyVersion = standaloneIntroduction ? 1 : 0,
                tweezersSupplyVersion = standaloneIntroduction ? 1 : 0, hasTweezers = TweezersOnBench,
                tweezersOrdered = TweezersOrdered, tweezersPaymentDue = TweezersPaymentDue,
                miraServiced = MiraServiced, miraStickerKept = MiraStickerKept, partsCost = PartsCost, equipmentCost = EquipmentCost
            };
        }

        internal bool SaveArrival()
        {
            if (!IsProgressReady || leavingWorkshop) return false;
            if (Save(Snapshot(), "Мастерская · C-07", out _)) return true;
            RetryAutosave();
            return false;
        }

        void RetryAutosave()
        {
            retryAutosave = true;
            nextAutosave = PlaySeconds + 3;
        }

        // Cache the last stable assembly even if storage is temporarily locked.
        // A retry or a scene unload can happen while the next gesture is in progress.
        bool TryCaptureBoris()
        {
            if (ActiveOrder == null || !workbench.HasRobot || IsBorisWalking || transport == null
                || transport.IsCarrying || !ActiveRobot.TryCaptureIntroductionRepair(out var repair)) return false;
            int cleanZones = ActiveRobot.CompletedIntroductionZones;
            bool coverParked = !ActiveRobot.Cover.IsInstalled;
            bool changed = !savedAtWorkbench || savedCoverParked != coverParked
                || savedCleanZones != cleanZones || !savedRepair.Matches(repair);
            savedAtWorkbench = true;
            savedCoverParked = coverParked;
            savedCleanZones = cleanZones;
            savedRepair = repair;
            return changed;
        }

        public bool TrySaveNow(out string reason, bool leaving = false)
        {
            if (!standaloneIntroduction || !IsProgressReady || leavingWorkshop)
            {
                reason = !IsProgressReady ? SaveStatus : "Сохранение мастерской недоступно.";
                return false;
            }
            // A menu click can precede LateUpdate, or come while the last checkpoint
            // is waiting to retry. Write the current stable assembly in the same transaction.
            if (IsIntroductionPending) TryCaptureBoris();
            else if (ActiveOrder != null && TryCaptureCustomer(out var customer)) savedCustomer = customer;
            if (!SaveWorkshop(true, out reason))
            {
                RetryAutosave();
                return false;
            }
            leavingWorkshop = leaving;
            return true;
        }

        internal bool TryLoadSlot(int slot, out string reason)
        {
            // Reloading the current slot discards unsaved changes only after explicit
            // confirmation. When switching, checkpoint the workshop we are leaving.
            bool same = SavePath == WorkshopProfiles.PathFor(slot);
            if (!same && IsProgressReady && !TrySaveNow(out reason)) return false;
            if (!WorkshopProfiles.TrySelect(slot, out reason)) return false;
#if UNITY_EDITOR
            UnityEditor.SessionState.EraseString(WorkshopProgressStore.TrialPathKey);
#endif
            leavingWorkshop = true;
            return true;
        }

        bool SaveWorkshop(bool captureRoom, out string reason)
        {
            var state = Snapshot(captureRoom);
            // A parcel can reach the window while its arrival checkpoint is locked.
            // An earlier manual retry must not send the same box down the belt again.
            if (ParcelPending && serviceWindow != null
                && serviceWindow.Phase is ServiceWindowPhase.ParcelReady or ServiceWindowPhase.ParcelCarried
                && (ActiveOrder == null || state.customer.location == CustomerLocation.Workbench))
                state.parcelAtWindow = true;
            if (!Save(state, "Мастерская сохранена.", out reason)) return false;
            ParcelAtWindow = state.parcelAtWindow;
            return true;
        }

        // Persist intent before the motor starts. Reload always lands at the safe end of travel.
        internal bool TryCallVisitor(out string reason)
        {
            if (!UsesIntroductionProfile) return TryContinueWithoutEquipment(out reason);
            var state = Snapshot();
            state.equipmentOfferPending = false;
            state.visitorCalled = true;
            if (!Save(state, "Вызов сохранён.", out reason)) return false;
            EquipmentOfferPending = false;
            visitorCalled = true;
            return true;
        }

        void LateUpdate()
        {
            if (!IsProgressReady || leavingWorkshop || Time.timeScale == 0) return;
            if (standaloneIntroduction)
            {
                PlaySeconds += Time.unscaledDeltaTime;
                CaptureRoom();
                if (PlaySeconds >= nextAutosave)
                {
                    TrySaveNow(out _);
                    return;
                }
            }
            if (!IsIntroductionPending)
            {
                SaveCustomerIfChanged();
                return;
            }
            if (Time.unscaledTime < nextRepairSave || !TryCaptureBoris() && !IntroductionCheckpointPending) return;
            if (!Save(Snapshot(), "Положение Бориса и этапы ремонта сохранены.", out _))
            {
                IntroductionCheckpointPending = true;
                SaveStatus = "Ремонт Бориса пока не сохранён. Повторяем запись.";
                nextRepairSave = Time.unscaledTime + 3f;
            }
        }

        bool Save(WorkshopProgress progress, string success, out string reason)
        {
            if (leavingWorkshop)
            {
                reason = "Мастерская уже закрыта.";
                return false;
            }
            bool saved = progressStore.TrySave(progress, out reason);
            if (saved)
            {
                LastSavedUtcTicks = progress.savedUtcTicks;
                nextAutosave = PlaySeconds + AutosaveInterval;
                retryAutosave = IntroductionCheckpointPending = CustomerCheckpointPending = false;
            }
            SaveStatus = saved ? success : reason;
            return saved;
        }

        public bool TrySaveDebugCheckpoint(int orderIndex, out string reason)
        {
            reason = "";
            if (UsesIntroductionProfile) reason = "Переход к обычным заказам недоступен на профиле вступления";
            else if (orders == null || orderIndex < 0 || orderIndex >= orders.Length)
                reason = "Такого заказа нет";
            if (reason.Length > 0) return false;
            long balance = 0;
            bool station = false;
            for (int i = 0; i <= orderIndex; i++)
            {
                OrderDefinition order = orders[i];
                if (order == null || !order.IsValid) { reason = "Проверьте данные заказов"; return false; }
                if (i < orderIndex) balance += order.Reward;
                station |= order.RequiresSolderingStation;
            }
            if (station && !solderingRepairsReady) { reason = "Пайка пока недоступна в этой сцене"; return false; }
            if (station) balance -= SolderingStationPrice;
            if (balance < 0 || balance > int.MaxValue) { reason = "Не удалось рассчитать баланс для этого заказа"; return false; }
            return new WorkshopProgressStore(SavePath).TryReset(new WorkshopProgress
            {
                version = 1, nextOrder = orders[orderIndex].OrderId, balance = (int)balance,
                completedOrders = orderIndex, hasSolderingStation = station
            }, out reason);
        }

        public bool TryPrepareVisitor(out string reason)
        {
            reason = "";
            OrderDefinition offered = OfferedOrder;
            if (!IsProgressReady) reason = SaveStatus;
            else if (ActiveOrder != null) reason = "Уже есть активный заказ";
            else if (ParcelPending && !visitorCalled && visitorRobot == null) reason = "Сначала заберите коробку с ленты";
            else if (offered == null || !offered.IsValid || workbench == null || workbench.IsOccupied)
                reason = "Посетитель пока недоступен";
            else if (workbench.HasRobot) reason = "Освободите верстак перед прибытием посетителя";
            if (reason.Length > 0) return false;
            if (visitorOrder == offered && visitorRobot != null && workbench.Robot == visitorRobot) return true;
            visitorRobot = workbench.LoadRobot(offered.PrefabFor(standaloneIntroduction));
            visitorOrder = visitorRobot != null ? offered : null;
            if (visitorRobot == null) { reason = "Не удалось подготовить посетителя"; return false; }
            if (IsIntroductionPending) workbench.PrepareIntroduction(introductionKit.transform);
            PrepareCustomer(visitorRobot, offered);
            if (transport != null) transport.ReceiveRobot();
            return true;
        }

        public bool TryAcceptOrder(out string reason)
        {
            OrderDefinition offeredOrder = OfferedOrder;
            bool prepared = visitorOrder == offeredOrder && visitorRobot != null && workbench != null
                && workbench.Robot == visitorRobot;
            reason = "";
            if (ActiveOrder != null) reason = "Уже есть активный заказ";
            else if (!IsProgressReady) reason = SaveStatus;
            else if (ParcelPending && !prepared) reason = "Сначала заберите коробку с ленты";
            else if (!isActiveAndEnabled || workbench == null || offeredOrder == null || !offeredOrder.IsValid)
                reason = "Заказ недоступен: проверьте его данные и верстак";
            else if (IsIntroductionPending && (!prepared || serviceWindow == null || !serviceWindow.HasHeardRequest))
                reason = "Прочтите карточку Бориса у окна";
            else if (offeredOrder.RequiresSolderingStation && !CanOfferSolderingOrders) reason = "Пайка пока недоступна";
            else if (!prepared && workbench.LoadRobot(offeredOrder.PrefabFor(standaloneIntroduction)) == null)
                reason = "Освободите верстак перед приёмом заказа";
            if (reason.Length > 0) return false;
            var snapshot = Snapshot();
            snapshot.equipmentOfferPending = false;
            snapshot.activeOrder = offeredOrder.OrderId;
            snapshot.visitorCalled = false;
            snapshot.activeInstance = System.Guid.NewGuid().ToString("N");
            snapshot.activeReward = offeredOrder.Reward;
            if (!Save(snapshot, IsIntroductionPending ? "Борис на ленте. Заказ сохранён."
                : standaloneIntroduction ? "Карточка и условия заказа сохранены."
                : "Заказ сохранён. После запуска ремонт начнётся заново.", out reason))
            {
                if (!prepared) workbench.ClearRobot();
                return false;
            }
            ActiveOrder = offeredOrder;
            RestoreBenchStates();
            if (!prepared) PrepareCustomer(ActiveRobot, ActiveOrder);
            visitorCalled = false;
            EquipmentOfferPending = false;
            ActiveOrderId = snapshot.activeInstance;
            ActiveOrderReward = offeredOrder.Reward;
            visitorOrder = null;
            visitorRobot = null;
            if (transport != null) transport.ReceiveRobot();
            WorkshopAudio.Play(WorkshopSound.OrderAccepted, .3f);
            return true;
        }

        public bool TryBuySolderingStation(out string reason)
        {
            reason = "";
            if (!isActiveAndEnabled) reason = "Мастерская недоступна";
            else if (!IsProgressReady) reason = SaveStatus;
            else if (HasSolderingStation) reason = "Паяльная станция уже установлена";
            else if (SolderingStationOrdered) reason = "Станция уже оплачена";
            else if (SpareDriveOrdered) reason = "Сначала заберите привод";
            else if (SpareGearOrdered) reason = "Сначала заберите шестерню";
            else if (TweezersOrdered) reason = "Сначала заберите пинцет";
            else if (Balance < SolderingStationPrice) reason = $"Не хватает {SolderingStationPrice - Balance} ед. Выполняйте заказы у окна";
            if (reason.Length > 0) return false;
            var snapshot = Snapshot();
            snapshot.balance -= SolderingStationPrice;
            snapshot.equipmentCost += SolderingStationPrice;
            snapshot.solderingStationOrdered = true;
            snapshot.equipmentOfferPending = false;
            if (!Save(snapshot, "Заказ оборудования и баланс сохранены.", out reason)) return false;
            Balance = snapshot.balance;
            EquipmentCost = snapshot.equipmentCost;
            SolderingStationOrdered = true;
            EquipmentOfferPending = false;
            WorkshopAudio.Play(WorkshopSound.Purchase, .4f);
            return true;
        }

        public bool TryInstallSolderingStation(out string reason)
        {
            reason = "Сначала закажите станцию";
            if (!isActiveAndEnabled || !IsProgressReady || !SolderingStationOrdered) return false;
            var snapshot = Snapshot();
            snapshot.solderingStationOrdered = false;
            snapshot.parcelAtWindow = false;
            snapshot.hasSolderingStation = true;
            if (!Save(snapshot, "Установка оборудования сохранена.", out reason)) return false;
            SolderingStationOrdered = false;
            ParcelAtWindow = false;
            HasSolderingStation = true;
            return true;
        }

        public bool TryContinueWithoutEquipment(out string reason)
        {
            reason = "";
            if (!EquipmentOfferPending) return true;
            var snapshot = Snapshot();
            snapshot.equipmentOfferPending = false;
            if (!Save(snapshot, "Очередь продолжена.", out reason)) return false;
            EquipmentOfferPending = false;
            return true;
        }

        public bool TryOpenReception(RobotRepair robot, out string reason)
        {
            reason = "";
            if (!IsProgressReady || !IsIntroductionPending || ActiveOrder != introductionOrder
                || robot == null || robot != ActiveRobot || !robot.IsIntroduction)
                reason = "Нет действующей заявки Бориса";
            else if (robot.Walk == null || !robot.Walk.AtCounter || !robot.HasSpoken
                || robot.TestResult != RobotTestResult.Passed || robot.SeatedLimbs != IntroductionRepair.AllLimbs
                || robot.WeldedLimbs != IntroductionRepair.AllLimbs)
                reason = "Борис должен закончить проверку хода у стойки";
            else if (workbench.IsOccupied || transport != null && transport.IsCarrying)
                reason = "Завершите работу у верстака";
            else if (serviceWindow == null || orders == null || orders.Length == 0
                || orders[0] == null || !orders[0].IsValid || orders[0] == introductionOrder)
                reason = "Проверьте окно и первый заказ мастерской";
            if (reason.Length > 0) return false;

            // Write the whole transition before changing the bench, window or queue. An interrupted
            // walk resumes at the last stable assembly and never counts as a paid client order.
            var snapshot = Snapshot();
            snapshot.nextOrder = orders[0].OrderId;
            snapshot.activeOrder = snapshot.activeInstance = "";
            snapshot.activeReward = 0;
            snapshot.lastDeliveredInstance = ActiveOrderId;
            snapshot.introductionAtWorkbench = snapshot.introductionCoverParked = false;
            snapshot.introductionCleanZones = 0;
            snapshot.introductionRepair = default;
            snapshot.room.curtainsOpen = true;
            if (!Save(snapshot, "Первый заказ завершён. Приём открыт.", out reason))
            {
                SaveStatus = reason = "Не удалось сохранить открытие. Повторите проверку хода на верстаке.";
                return false;
            }

            lastDeliveredInstance = ActiveOrderId;
            ActiveOrder = null;
            ActiveOrderId = null;
            ActiveOrderReward = 0;
            nextOrder = 0;
            savedAtWorkbench = savedCoverParked = IntroductionCheckpointPending = false;
            savedCleanZones = 0;
            savedRepair = default;
            Companion = robot;
            if (opening != null) opening.CompleteIntroduction();
            room = snapshot.room;
            workbench.ReleaseCompanion();
            introductionKit.SetActive(false);
            serviceWindow.OpenReception(true);
            return true;
        }

        public bool CanDeliverOrder(out string reason)
        {
            reason = "";
            RobotRepair robot = ActiveRobot;
            if (ActiveOrder == null) reason = "Нет активного заказа для выдачи";
            else if (IsBorisWalking) reason = "Борис сам идёт к стойке";
            else if (IsIntroductionPending) reason = "Верните Борису связь и ход, чтобы открыть приём";
            else if (!IsProgressReady) reason = SaveStatus;
            else if (serviceWindow != null && serviceWindow.HasParcel) reason = serviceWindow.ParcelStatus;
            else if ((BobState != null || ZhuzhaState != null) && ParcelPending) reason = "Сначала заберите коробку с ленты";
            else if (BobState != null && !IsRepairComplete) reason = BobGoal();
            else if (ZhuzhaState != null && !IsRepairComplete) reason = ZhuzhaState.Goal;
            else if (!isActiveAndEnabled || workbench == null || !workbench.isActiveAndEnabled || robot == null || !robot.isActiveAndEnabled)
                reason = "Робот недоступен для выдачи";
            else if (workbench.IsOccupied) reason = "Сначала выйдите из режима верстака и вернитесь к окну";
            else if (BobState == null && ZhuzhaState == null)
            {
                if (!robot.CanRunTest(out reason)) return false;
                if (!robot.IsFunctional) reason = "Неисправность не устранена: проверьте привод и контакты";
                else if (robot.TestResult != RobotTestResult.Passed) reason = robot.IsMira
                    ? "Осмотрите чистое плечо Миры" : "Соберите робота и завершите успешный тест руки";
                else if (ActiveOrder.RequiresCleaning && !robot.CheckCleaning(out reason)) return false;
            }
            if (reason.Length == 0 && transport != null && (!transport.IsAtDelivery || transport.IsCarrying))
                reason = "Отнесите робота в зону выдачи на ленте окна";
            return reason.Length == 0;
        }

        public bool TryDeliverOrder(string orderInstanceId, out string reason)
        {
            if (string.IsNullOrEmpty(orderInstanceId) || orderInstanceId != ActiveOrderId)
            {
                reason = "Этот заказ уже выдан или больше не активен";
                return false;
            }
            if (!CanDeliverOrder(out reason)) return false;
            if (NetReward > int.MaxValue - Balance || CompletedOrders == int.MaxValue)
            {
                reason = "Невозможно начислить награду: достигнут предел баланса";
                return false;
            }
            int followingOrder = FollowingOrderIndex();
            var snapshot = Snapshot();
            snapshot.balance += NetReward;
            snapshot.partsCost += DrivePaymentDue + GearPaymentDue;
            snapshot.equipmentCost += TweezersPaymentDue;
            snapshot.tweezersPaymentDue = 0;
            snapshot.paymentDue = 0;
            snapshot.customer = default;
            if (BobState != null && SpareDriveOnBench)
                snapshot.spareDrive = BobState.Replacement ? SpareDriveLocation.None : SpareDriveLocation.Drawer;
            // The wheel is supplied on approval for B-001. Unused stock goes
            // back to the supplier. Only a first fitting incurs GearPaymentDue.
            if (BobState != null) snapshot.spareGear = SpareDriveLocation.None;
            if (ActiveRobot.IsMira)
            {
                snapshot.miraServiced = true;
                snapshot.miraStickerKept = ActiveRobot.StickerKept;
            }
            snapshot.equipmentOfferPending = !HasSolderingStation && !SolderingStationOrdered && solderingRepairsReady
                && Balance < SolderingStationPrice && snapshot.balance >= SolderingStationPrice;
            snapshot.completedOrders++;
            int keep = Mathf.Min(CompletedOrderIds.Length, 7);
            snapshot.completedOrderIds = new string[keep + 1];
            System.Array.Copy(CompletedOrderIds, CompletedOrderIds.Length - keep, snapshot.completedOrderIds, 0, keep);
            snapshot.completedOrderIds[keep] = ActiveOrder.OrderId;
            snapshot.activeOrder = snapshot.activeInstance = "";
            snapshot.activeReward = 0;
            snapshot.lastDeliveredInstance = ActiveOrderId;
            snapshot.nextOrder = orders != null && orders.Length > 0 ? orders[followingOrder].OrderId : "";
            if (FirstShiftDemo && ActiveOrder.OrderId == OrderDefinition.ZhuzhaId)
                snapshot.ending = ShiftEnding.Close;
            if (!Save(snapshot, "Оплата и прогресс сохранены.", out reason)) return false;
            // CanDeliverOrder checked occupancy; no frame or callback runs between validation and this commit.
            workbench.ClearRobot();
            lastDeliveredInstance = ActiveOrderId;
            Balance = snapshot.balance;
            RestoreSupply(snapshot);
            CustomerCheckpointPending = false;
            EquipmentOfferPending = snapshot.equipmentOfferPending;
            CompletedOrders++;
            CompletedOrderIds = snapshot.completedOrderIds;
            ActiveOrder = null;
            ActiveOrderId = null;
            ActiveOrderReward = 0;
            RestoreBenchStates();
            nextOrder = followingOrder;
            Ending = snapshot.ending;
            StartEpilogue();
            WorkshopAudio.Play(WorkshopSound.Payment, .55f);
            return true;
        }

        void StartEpilogue()
        {
            if (Ending == ShiftEnding.None || Epilogue != null) return;
            Epilogue = gameObject.AddComponent<ShiftEpilogue>();
            Epilogue.Begin(this);
        }

        internal bool AdvanceEnding(ShiftEnding target, out string reason)
        {
            if (!FirstShiftDemo || !ShiftEpilogue.CanAdvance(Ending, target))
            {
                reason = "Этот этап смены уже завершён.";
                return false;
            }
            var snapshot = Snapshot();
            snapshot.ending = target;
            if (!Save(snapshot, "Первая смена сохранена.", out reason)) return false;
            Ending = target;
            return true;
        }
    }
}
