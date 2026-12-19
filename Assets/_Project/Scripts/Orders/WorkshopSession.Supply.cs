using UnityEngine;

namespace BORis
{
    public sealed partial class WorkshopSession
    {
        public const int BobGearPrice = 10;
        public BobBenchState BobState { get; private set; }
        string bobRepair;

        void RestoreBob()
        {
            bobRepair = RequiresSpareDrive ? savedCustomer.bob : null;
            BobState = !RequiresSpareDrive ? null : string.IsNullOrEmpty(bobRepair)
                ? BobBenchState.FromLegacy(savedCustomer) : BobBenchState.Restore(bobRepair, false);
        }

        // Serialize on discrete actions only. Keep the pending string across an I/O failure,
        // so the regular customer checkpoint can retry without touching the live rig.
        public bool SaveBob(BobBenchState state)
        {
            if (state == null || state != BobState || !workbench.HasRobot || transport.IsCarrying
                || state.Replacement && !SpareDriveOnBench) return false;
            bobRepair = state.Save();
            return SaveCustomerIfChanged(true);
        }

        string BobGoal()
        {
            if (BobState.Complete)
            {
                if (BobState.Fixed) return "Проверьте поднос с обедом";
                return BobState.SawFault ? "Осмотрите привод подноса" : "Сравните подъём с чашкой и обедом";
            }
            if (BobState.Off(BobBenchState.Part.DriveLid))
                return BobState.Fixed ? "Закройте редуктор" : "Осмотрите зубья шестерни";
            if (BobState.Fixed) return "Соберите Боба для проверки подноса";
            if (!BobState.Off(BobBenchState.Part.Drive)) return "Перенесите привод на стенд";
            if (SpareDriveDelivered && !SpareDriveOnBench) return "Осмотрите редуктор или возьмите ПР-2 из А-02";
            return "Отремонтируйте родной привод или замените ПР-2";
        }

        public const int SpareDrivePrice = 35;
        public const int DeferredDrivePrice = 45;
        SpareDriveLocation spareDrive;
        CustomerRepair savedCustomer;

        public bool SupportsSpareDrive => standaloneIntroduction;
        public bool RequiresSpareDrive => SupportsSpareDrive && ActiveOrder?.OrderId == "B-001";
        public bool SpareDriveOrdered => spareDrive == SpareDriveLocation.Ordered;
        public bool SpareDriveDelivered => spareDrive is SpareDriveLocation.Drawer or SpareDriveLocation.Bench;
        public bool SpareDriveOnBench => spareDrive == SpareDriveLocation.Bench;
        public bool ParcelPending => SolderingStationOrdered || SpareDriveOrdered;
        public bool ParcelAtWindow { get; private set; }
        public bool CustomerCheckpointPending { get; private set; }
        internal string CheckpointWarning => IntroductionCheckpointPending ? SaveStatus
            : CustomerCheckpointPending ? "Ремонт пока не сохранён. Повторяем запись."
            : retryAutosave ? "Мастерская пока не сохранена. Повторяем запись."
            : ParcelPending && !ParcelAtWindow && serviceWindow?.Phase == ServiceWindowPhase.ParcelReady
                ? "Коробка у окна. Повторяем сохранение." : "";
        public int DrivePaymentDue { get; private set; }
        public int GearPaymentDue => BobState?.GearUsed == true ? BobGearPrice : 0;
        public int PaymentDue => DrivePaymentDue + GearPaymentDue;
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
            DrivePaymentDue = data?.paymentDue ?? 0;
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
            else if (ParcelPending) reason = serviceWindow.ParcelStatus;
            else if (SpareDriveDelivered) reason = SpareDriveOnBench ? "ПР-2 уже на верстаке" : "ПР-2 в ящике A-02";
            else if (deferred && !RequiresSpareDrive) reason = "Вычет доступен после принятия заказа Боба";
            else if (deferred && NetReward < DeferredDrivePrice) reason = "Оплата заказа не покроет поставку";
            else if (!deferred && Balance < SpareDrivePrice) reason = $"Не хватает {SpareDrivePrice - Balance} ед.";
            else if (serviceWindow.IsBusy) reason = "Дождитесь остановки ленты";
            return reason.Length == 0;
        }

        public bool TryOrderSpareDrive(bool deferred, out string reason)
        {
            if (!CanOrderSpareDrive(deferred, out reason)) return false;
            var state = Snapshot();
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

        internal bool ConfirmParcelArrival()
        {
            if (!ParcelPending || ParcelAtWindow) return ParcelAtWindow;
            var state = Snapshot();
            state.parcelAtWindow = true;
            if (ActiveOrder != null && state.customer.location != CustomerLocation.Workbench) return false;
            if (!Save(state, "Коробка у окна.", out _)) return false;
            ParcelAtWindow = true;
            return true;
        }

        internal bool TryUnpackDrive(out string reason)
        {
            reason = "Дождитесь коробки с приводом";
            if (!SpareDriveOrdered || serviceWindow.Phase != ServiceWindowPhase.ParcelReady) return false;
            var state = Snapshot();
            state.parcelAtWindow = false;
            state.spareDrive = SpareDriveLocation.Drawer;
            if (!Save(state, "Привод в ящике A-02.", out reason)) return false;
            RestoreSupply(state);
            return true;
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
        }

        void RestoreCustomer()
        {
            var robot = ActiveRobot;
            PrepareCustomer(robot, ActiveOrder);
            // Legacy saves retain their original observations until the first
            // action on Bob's new bench, when SaveBob commits the migrated state.
            if (string.IsNullOrEmpty(bobRepair))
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
