using UnityEngine;

namespace BORis
{
    public sealed partial class WorkshopSession
    {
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
            : ParcelPending && !ParcelAtWindow && serviceWindow?.Phase == ServiceWindowPhase.ParcelReady
                ? "Коробка у окна. Повторяем сохранение." : "";
        public int PaymentDue { get; private set; }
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
            PaymentDue = data?.paymentDue ?? 0;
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
            else if (deferred && ActiveOrderReward < DeferredDrivePrice) reason = "Оплата заказа не покроет поставку";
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
            else if (!toBench && repair.assembly.drive == IntroductionDrive.Replacement) reason = "Привод установлен";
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
        }

        void RestoreCustomer()
        {
            var robot = ActiveRobot;
            PrepareCustomer(robot, ActiveOrder);
            robot.RestoreIntroductionCleaning(savedCustomer.cleanZones, savedCustomer.coverParked);
            if (robot.IsMira) robot.RestoreSticker(savedCustomer.stickerLifted);
            robot.RestoreIntroductionRepair(savedCustomer.assembly);
            if (savedCustomer.location == CustomerLocation.Return) transport.RestoreReturn();
        }

        bool TryCaptureCustomer(out CustomerRepair repair)
        {
            repair = default;
            if (transport == null || transport.IsCarrying || ActiveRobot == null
                || !workbench.HasRobot && !transport.IsAtDelivery || serviceWindow?.Phase == ServiceWindowPhase.Departing)
                return false;
            var robot = ActiveRobot;
            if (!robot.TryCaptureIntroductionRepair(out repair.assembly)) return false;
            repair.location = workbench.HasRobot ? CustomerLocation.Workbench : CustomerLocation.Return;
            repair.coverParked = !robot.Cover.IsInstalled;
            repair.cleanZones = robot.CompletedIntroductionZones;
            repair.stickerLifted = robot.IsMira && robot.StickerLifted;
            return true;
        }

        void SaveCustomerIfChanged()
        {
            // Keep the legacy prototype's fresh-repair rule except while a parcel shares the window.
            if (ActiveOrder == null || !standaloneIntroduction && !ParcelPending && savedCustomer.location == CustomerLocation.Reception
                || Time.unscaledTime < nextRepairSave || !TryCaptureCustomer(out var repair)) return;
            if (savedCustomer.Matches(repair))
            {
                CustomerCheckpointPending = false;
                return;
            }
            var state = Snapshot();
            state.customer = repair;
            CustomerCheckpointPending = !Save(state, "Ремонт сохранён.", out _);
            if (CustomerCheckpointPending) nextRepairSave = Time.unscaledTime + 3f;
            else savedCustomer = repair;
        }
    }
}
