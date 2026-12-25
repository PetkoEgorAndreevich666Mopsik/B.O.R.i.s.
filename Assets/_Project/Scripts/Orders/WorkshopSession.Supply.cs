using UnityEngine;

namespace BORis
{
    public sealed partial class WorkshopSession
    {
        public const int BobGearPrice = 10;
        public const int TweezersPrice = 15;
        public BobBenchState BobState { get; private set; }
        public ZhuzhaBenchState ZhuzhaState { get; private set; }
        string bobRepair;
        ZhuzhaProgress zhuzhaRepair;

        void RestoreBenchStates()
        {
            bobRepair = RequiresSpareDrive ? savedCustomer.bob : null;
            BobState = !RequiresSpareDrive ? null : string.IsNullOrEmpty(bobRepair)
                ? BobBenchState.FromLegacy(savedCustomer) : BobBenchState.Restore(bobRepair, false);
            zhuzhaRepair = savedCustomer.zhuzha;
            ZhuzhaState = standaloneIntroduction && ActiveOrder?.OrderId == OrderDefinition.ZhuzhaId
                && ZhuzhaBenchState.TryRestore(zhuzhaRepair, out var restored) ? restored : null;
            if (ZhuzhaState != null) ZhuzhaState.NeedsTweezers = !TweezersOnBench;
        }

        // Only a completed gesture may replace the checkpoint. A pause, unload
        // or retry mid-pull keeps the previous length of line on the spindle.
        public void CommitZhuzha()
        {
            if (ZhuzhaState == null || !workbench.HasRobot || transport.IsCarrying) return;
            zhuzhaRepair = ZhuzhaState.Capture();
            SaveCustomerIfChanged(true);
        }

        // Serialize on discrete actions only. Keep the pending string across an I/O failure,
        // so the regular customer checkpoint can retry without touching the live rig.
        public bool SaveBob(BobBenchState state)
        {
            if (state == null || state != BobState || !workbench.HasRobot || transport.IsCarrying
                || !BobPartsAvailable(state)) return false;
            bobRepair = state.Save();
            return SaveCustomerIfChanged(true);
        }

        bool BobPartsAvailable(BobBenchState state) => (!state.Replacement || SpareDriveOnBench)
            && (!WorkshopProgress.HasGearInRepair(state) || SpareGearOnBench);

        internal string BobSupplyHint
        {
            get
            {
                if (SpareGearOrdered || SpareDriveOrdered) return serviceWindow.ParcelStatus;
                if (BobState.Off(BobBenchState.Part.Gear) && SpareDriveOnBench && !SpareGearDelivered)
                    return "Для замены всего ПР-2 верните родную шестерню и закройте крышку.";
                if (SpareGearDelivered && !SpareGearOnBench) return "Шестерня в правом отсеке А-02 под верстаком.";
                if (SpareGearOnBench && !BobState.NewGearInOriginal) return "Поставьте запасную шестерню на ось родного ПР-2.";
                if (SpareDriveDelivered && !SpareDriveOnBench) return "ПР-2 в левом отсеке А-02. Шестерню можно заказать отдельно.";
                if (SpareDriveOnBench) return "Поставьте целый ПР-2 на стенд или закажите шестерню в терминале.";
                return $"В магазине терминала закажите шестерню за {BobGearPrice} ед. или целый ПР-2. После распаковки откройте ящик А-02.";
            }
        }

        string BobGoal()
        {
            if (BobState.Finished)
            {
                var table = BobState.table;
                if (table.meal || table.cup) return "Верните посуду на полку";
                if (table.tray) return "Верните поднос на стол";
                if (table.raised) return "Опустите опору рычагом";
                return "Боб готов к выдаче";
            }
            if (BobState.Fixed) return BobState.Complete
                ? "Проверьте поднос с обедом" : "Соберите Боба для проверки подноса";
            bool gearInDrawer = SpareGearDelivered && !SpareGearOnBench;
            bool driveInDrawer = SpareDriveDelivered && !SpareDriveOnBench;
            if (gearInDrawer && driveInDrawer) return "Выберите запчасть в ящике А-02 под верстаком";
            if (gearInDrawer && !SpareDriveOnBench) return "Ящик А-02 под верстаком · шестерня справа";
            if (driveInDrawer && !SpareGearOnBench) return "Ящик А-02 под верстаком · ПР-2 слева";
            if (BobState.Off(BobBenchState.Part.DriveLid))
                return !BobState.Off(BobBenchState.Part.Gear) ? "Осмотрите передачу"
                    : SpareGearOnBench ? "Соберите передачу"
                    : SpareDriveOnBench ? "Верните шестерню и крышку перед заменой ПР-2"
                    : "Шестерня для ПР-2 есть в магазине терминала";
            if (BobState.TestedDrive) return "Восстановите работу привода";
            if (BobState.Off(BobBenchState.Part.Drive))
                return BobState.table.onStand ? "Проверьте ход привода" : "Осмотрите снятый привод";
            return BobState.SawFault ? "Осмотрите привод руки" : "Выясните, почему Боб уронил обед";
        }

        public const int SpareDrivePrice = 35;
        public const int DeferredDrivePrice = 45;
        SpareDriveLocation spareDrive, spareGear;
        CustomerRepair savedCustomer;

        public bool SupportsSpareDrive => standaloneIntroduction;
        public bool RequiresSpareDrive => SupportsSpareDrive && ActiveOrder?.OrderId == "B-001";
        public bool SpareDriveOrdered => spareDrive == SpareDriveLocation.Ordered;
        public bool SpareDriveDelivered => spareDrive is SpareDriveLocation.Drawer or SpareDriveLocation.Bench;
        public bool SpareDriveOnBench => spareDrive == SpareDriveLocation.Bench;
        public bool SpareGearOrdered => spareGear == SpareDriveLocation.Ordered;
        public bool SpareGearDelivered => spareGear is SpareDriveLocation.Drawer or SpareDriveLocation.Bench;
        public bool SpareGearOnBench => spareGear == SpareDriveLocation.Bench;
        public bool RequiresTweezers => standaloneIntroduction && ActiveOrder?.OrderId == OrderDefinition.ZhuzhaId;
        public bool OffersTweezers => TweezersOrdered || TweezersOnBench || RequiresTweezers ||
            (standaloneIntroduction && ActiveOrder == null && OfferedOrder?.OrderId == OrderDefinition.ZhuzhaId);
        public bool TweezersOrdered { get; private set; }
        public bool TweezersOnBench { get; private set; }
        internal TweezersTool BenchTweezers { get; private set; }
        public int TweezersPaymentDue { get; private set; }
        public bool ParcelPending => SolderingStationOrdered || SpareDriveOrdered || SpareGearOrdered || TweezersOrdered;
        public bool ParcelAtWindow { get; private set; }
        public bool CustomerCheckpointPending { get; private set; }
        internal string CheckpointWarning => IntroductionCheckpointPending ? SaveStatus
            : CustomerCheckpointPending ? "Ремонт пока не сохранён. Повторяем запись."
            : retryAutosave ? "Мастерская пока не сохранена. Повторяем запись."
            : ParcelPending && !ParcelAtWindow && serviceWindow?.Phase == ServiceWindowPhase.ParcelReady
                ? "Коробка у окна. Повторяем сохранение." : "";
        public int DrivePaymentDue { get; private set; }
        public int GearPaymentDue => BobState?.GearUsed == true ? BobGearPrice : 0;
        public int PaymentDue => DrivePaymentDue + GearPaymentDue + TweezersPaymentDue;
        public int NetReward => ActiveOrderReward - PaymentDue;
        public long PartsCost { get; private set; }
        public long EquipmentCost { get; private set; }
        // A workshop starts at zero. Both prepaid and deferred costs are booked only when paid.
        public long GrossIncome => Balance + PartsCost + EquipmentCost;
        public bool MiraServiced { get; private set; }
        public bool MiraStickerKept { get; private set; }

        void RestoreSupply(WorkshopProgress data)
        {
            savedCustomer = data?.customer ?? default;
            spareDrive = data?.spareDrive ?? SpareDriveLocation.None;
            spareGear = data?.spareGear ?? SpareDriveLocation.None;
            DrivePaymentDue = data?.paymentDue ?? 0;
            TweezersOrdered = data?.tweezersOrdered ?? false;
            TweezersPaymentDue = data?.tweezersPaymentDue ?? 0;
            TweezersOnBench = data != null && (data.hasTweezers || data.LegacyTweezers);
            if (TweezersOnBench && !BenchTweezers && workbench)
                BenchTweezers = TweezersTool.Build(workbench, new Vector3(-.48f, 1.12f, -.73f));
            if (!TweezersOnBench && BenchTweezers)
            {
                Destroy(BenchTweezers.gameObject);
                BenchTweezers = null;
            }
            if (ZhuzhaState != null) ZhuzhaState.NeedsTweezers = !TweezersOnBench;
            ParcelAtWindow = data?.parcelAtWindow ?? false;
            PartsCost = data?.partsCost ?? 0;
            EquipmentCost = data?.equipmentCost ?? 0;
            // The original workshop charged for its only station. The coastal one starts equipped.
            if (data?.version == 1 && EquipmentCost == 0 && (data.hasSolderingStation || data.solderingStationOrdered))
                EquipmentCost = SolderingStationPrice;
            MiraServiced = data?.miraServiced ?? false;
            MiraStickerKept = data?.miraStickerKept ?? false;
        }

        public bool CanOrderSpareDrive(bool deferred, out string reason)
        {
            reason = "";
            if (!SupportsSpareDrive || !isActiveAndEnabled || !IsProgressReady || IsIntroductionPending)
                reason = "Снабжение пока недоступно";
            else if (Ending != ShiftEnding.None) reason = "Поставки на сегодня закончены";
            else if (ParcelPending) reason = serviceWindow.ParcelStatus;
            else if (SpareDriveDelivered) reason = SpareDriveOnBench ? "ПР-2 уже на верстаке" : "ПР-2 в ящике A-02";
            else if (deferred && !RequiresSpareDrive) reason = "Вычет доступен после принятия заказа Боба";
            else if (deferred && NetReward < DeferredDrivePrice + (SpareGearDelivered && !BobState.GearUsed ? BobGearPrice : 0))
                reason = "Оплата заказа не покроет поставку";
            else if (!deferred && Balance < SpareDrivePrice) reason = $"Не хватает {SpareDrivePrice - Balance} ед.";
            else if (serviceWindow.IsBusy) reason = "Дождитесь остановки ленты";
            return reason.Length == 0;
        }

        // A shipment can be ordered immediately after setting the robot down.
        // Persist the latest stable repair with the parcel, before LateUpdate.
        WorkshopProgress SupplySnapshot()
        {
            var state = Snapshot();
            if ((BobState != null || ZhuzhaState != null) && TryCaptureCustomer(out var repair)) state.customer = repair;
            return state;
        }

        public bool TryOrderSpareDrive(bool deferred, out string reason)
        {
            if (!CanOrderSpareDrive(deferred, out reason)) return false;
            var state = SupplySnapshot();
            state.spareDrive = SpareDriveLocation.Ordered;
            if (deferred) state.paymentDue = DeferredDrivePrice;
            else
            {
                state.balance -= SpareDrivePrice;
                state.partsCost += SpareDrivePrice;
            }
            if (!Save(state, "Поставка ПР-2 оформлена.", out reason)) return false;
            Balance = state.balance;
            RestoreSupply(state);
            WorkshopAudio.Play(WorkshopSound.Purchase, .38f);
            return true;
        }

        public bool CanOrderSpareGear(out string reason)
        {
            reason = "";
            if (!isActiveAndEnabled || !IsProgressReady || IsIntroductionPending || Ending != ShiftEnding.None)
                reason = "Снабжение пока недоступно";
            else if (!RequiresSpareDrive || BobState == null) reason = "Шестерня доступна для заказа Боба";
            else if (ParcelPending) reason = serviceWindow.ParcelStatus;
            else if (BobState.GearUsed) reason = "Шестерня уже учтена в ремонте";
            else if (SpareGearDelivered) reason = SpareGearOnBench ? "Шестерня уже на верстаке" : "Шестерня в ящике А-02";
            else if (NetReward < BobGearPrice) reason = "Оплата заказа не покроет шестерню";
            else if (serviceWindow.IsBusy) reason = "Дождитесь остановки ленты";
            return reason.Length == 0;
        }

        public bool TryOrderSpareGear(out string reason)
        {
            if (!CanOrderSpareGear(out reason)) return false;
            var state = SupplySnapshot();
            state.spareGear = SpareDriveLocation.Ordered;
            if (!Save(state, "Шестерня заказана. Оплата при установке.", out reason)) return false;
            RestoreSupply(state);
            WorkshopAudio.Play(WorkshopSound.Purchase, .38f);
            return true;
        }

        public bool CanOrderTweezers(out string reason)
        {
            reason = "";
            if (!isActiveAndEnabled || !IsProgressReady || IsIntroductionPending || Ending != ShiftEnding.None)
                reason = "Снабжение пока недоступно";
            else if (TweezersOnBench) reason = "Пинцет уже на верстаке";
            else if (!OffersTweezers) reason = "Пинцет поступит к заказу Жужи";
            else if (ParcelPending) reason = serviceWindow.ParcelStatus;
            else if (Balance < TweezersPrice && !RequiresTweezers)
                reason = "Примите заказ Жужи, чтобы вычесть стоимость из оплаты";
            else if (Balance < TweezersPrice && NetReward < TweezersPrice)
                reason = "Оплата заказа не покроет поставку";
            else if (serviceWindow.IsBusy) reason = "Дождитесь остановки ленты";
            return reason.Length == 0;
        }

        public bool TryOrderTweezers(out string reason)
        {
            if (!CanOrderTweezers(out reason)) return false;
            var state = SupplySnapshot();
            state.tweezersOrdered = true;
            if (Balance < TweezersPrice) state.tweezersPaymentDue = TweezersPrice;
            else
            {
                state.balance -= TweezersPrice;
                state.equipmentCost += TweezersPrice;
            }
            if (!Save(state, "Пинцет заказан. Заберите коробку у окна.", out reason)) return false;
            Balance = state.balance;
            RestoreSupply(state);
            WorkshopAudio.Play(WorkshopSound.Purchase, .38f);
            return true;
        }

        internal bool TryUnpackTweezers(out string reason)
        {
            reason = "Дождитесь коробки с пинцетом";
            if (!TweezersOrdered || serviceWindow.Phase != ServiceWindowPhase.ParcelReady) return false;
            var state = SupplySnapshot();
            state.parcelAtWindow = state.tweezersOrdered = false;
            state.hasTweezers = true;
            if (!Save(state, "Пинцет на верстаке.", out reason)) return false;
            RestoreSupply(state);
            return true;
        }

        internal bool ConfirmParcelArrival()
        {
            if (!ParcelPending || ParcelAtWindow) return ParcelAtWindow;
            var state = SupplySnapshot();
            state.parcelAtWindow = true;
            if (ActiveOrder != null && state.customer.location != CustomerLocation.Workbench) return false;
            if (!Save(state, "Коробка у окна.", out _)) return false;
            RestoreSupply(state);
            return true;
        }

        internal bool TryUnpackDrive(out string reason)
        {
            bool gear = SpareGearOrdered;
            reason = gear ? "Дождитесь коробки с шестернёй" : "Дождитесь коробки с приводом";
            if ((!SpareDriveOrdered && !gear) || serviceWindow.Phase != ServiceWindowPhase.ParcelReady) return false;
            var state = SupplySnapshot();
            state.parcelAtWindow = false;
            if (gear) state.spareGear = SpareDriveLocation.Drawer;
            else state.spareDrive = SpareDriveLocation.Drawer;
            if (!Save(state, gear ? "Шестерня в ящике А-02." : "Привод в ящике A-02.", out reason)) return false;
            RestoreSupply(state);
            return true;
        }

        public bool TryMoveSpareGear(bool toBench, out string reason)
        {
            reason = "";
            if (!RequiresSpareDrive || !workbench.HasRobot || transport.IsCarrying)
                reason = "Поставьте Боба на верстак";
            else if (!SpareGearDelivered) reason = SpareGearOrdered ? serviceWindow.ParcelStatus : "Закажите шестерню на терминале";
            else if (SpareGearOnBench == toBench) reason = toBench ? "Шестерня уже на верстаке" : "Шестерня уже в ящике";
            else if (BobState.GearUsed) reason = "Шестерня уже использована в ремонте";
            else if (!TryCaptureCustomer(out var repair)) reason = "Завершите действие с деталью";
            else
            {
                var state = Snapshot();
                state.spareGear = toBench ? SpareDriveLocation.Bench : SpareDriveLocation.Drawer;
                // A loose wheel may be on the mat. Remove that pose from the
                // checkpoint and the live rig only if the move can be saved.
                bool parked = !toBench && BobState.table.Parked(BobBenchState.Part.Gear, BobBenchState.GearKind.New);
                if (parked)
                {
                    if (!BobBenchState.TryRestore(repair.bob, false, out var copy))
                    {
                        reason = "Сначала завершите перенос шестерни";
                        return false;
                    }
                    copy.table.Forget(BobBenchState.Part.Gear, BobBenchState.GearKind.New);
                    repair.bob = copy.Save();
                }
                state.customer = repair;
                if (!Save(state, "Место хранения шестерни сохранено.", out reason)) return false;
                if (parked)
                {
                    BobState.table.Forget(BobBenchState.Part.Gear, BobBenchState.GearKind.New);
                    bobRepair = repair.bob;
                }
                RestoreSupply(state);
                return true;
            }
            return false;
        }

        public bool TryMoveSpareDrive(bool toBench, out string reason)
        {
            reason = "";
            if (!RequiresSpareDrive || !workbench.HasRobot || transport.IsCarrying)
                reason = "Поставьте Боба на верстак";
            else if (!SpareDriveDelivered) reason = SpareDriveOrdered ? serviceWindow.ParcelStatus : "Закажите ПР-2 в магазине";
            else if (SpareDriveOnBench == toBench) reason = toBench ? "Привод уже на верстаке" : "Привод уже в ящике";
            else if (!TryCaptureCustomer(out var repair)) reason = "Завершите действие с деталью";
            else if (!toBench && (BobState.Replacement || repair.assembly.drive == IntroductionDrive.Replacement))
                reason = "Привод установлен";
            else
            {
                var state = Snapshot();
                state.customer = repair;
                state.spareDrive = toBench ? SpareDriveLocation.Bench : SpareDriveLocation.Drawer;
                if (!Save(state, "Место хранения ПР-2 сохранено.", out reason)) return false;
                RestoreSupply(state);
                return true;
            }
            return false;
        }

        void PrepareCustomer(RobotRepair robot, OrderDefinition order)
        {
            if (standaloneIntroduction && order.OrderId == "A-001") robot.PrepareMira();
            if (standaloneIntroduction && order.OrderId == "B-001") BobCustomer.Prepare(robot, this, workbench, order.ServiceModel);
            if (standaloneIntroduction && order.OrderId == OrderDefinition.ZhuzhaId)
                ZhuzhaCustomer.Prepare(robot, this, workbench, order.ServiceModel);
        }

        void RestoreCustomer()
        {
            var robot = ActiveRobot;
            PrepareCustomer(robot, ActiveOrder);
            // Legacy saves retain their original observations until the first
            // action on Bob's new bench, when SaveBob commits the migrated state.
            if (ZhuzhaState == null && string.IsNullOrEmpty(bobRepair))
            {
                int completed = savedCustomer.cleanZones;
                if (robot.IsMira && !savedCustomer.warehouseDust) completed |= CustomerRepair.ExtraMiraZones;
                robot.RestoreIntroductionCleaning(completed, savedCustomer.coverParked);
                if (robot.IsMira) robot.RestoreSticker(savedCustomer.stickerLifted);
                robot.RestoreIntroductionRepair(savedCustomer.assembly);
            }
            if (savedCustomer.location == CustomerLocation.Return) transport.RestoreReturn();
        }

        bool TryCaptureCustomer(out CustomerRepair repair)
        {
            repair = default;
            if (transport == null || transport.IsCarrying || ActiveRobot == null
                || !workbench.HasRobot && !transport.IsAtDelivery || serviceWindow?.Phase == ServiceWindowPhase.Departing)
                return false;
            repair.location = workbench.HasRobot ? CustomerLocation.Workbench : CustomerLocation.Return;
            if (ZhuzhaState != null)
            {
                repair.zhuzha = zhuzhaRepair;
                return true;
            }
            if (!string.IsNullOrEmpty(bobRepair))
            {
                repair.bob = bobRepair;
                return true;
            }
            var robot = ActiveRobot;
            if (!robot.TryCaptureIntroductionRepair(out repair.assembly)) return false;
            repair.coverParked = !robot.Cover.IsInstalled;
            repair.cleanZones = robot.CompletedIntroductionZones;
            repair.warehouseDust = robot.ShelfDirt != null;
            repair.stickerLifted = robot.IsMira && robot.StickerLifted;
            return true;
        }

        bool SaveCustomerIfChanged(bool immediately = false)
        {
            // Keep the legacy prototype's fresh-repair rule except while a parcel shares the window.
            if (ActiveOrder == null || !standaloneIntroduction && !ParcelPending && savedCustomer.location == CustomerLocation.Reception
                || !immediately && Time.unscaledTime < nextRepairSave || !TryCaptureCustomer(out var repair)) return false;
            if (savedCustomer.Matches(repair) && !CustomerCheckpointPending) return true;
            savedCustomer = repair;
            CustomerCheckpointPending = !Save(Snapshot(), "Ремонт сохранён.", out _);
            if (CustomerCheckpointPending) nextRepairSave = Time.unscaledTime + 3f;
            return !CustomerCheckpointPending;
        }
    }
}
