using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class EquipmentShop : MonoBehaviour
    {
        [SerializeField] WorkshopSession session;
        [SerializeField] GameObject panel;
        [SerializeField] Text description;
        [SerializeField] Text status;
        [SerializeField] Button buyButton;
        [SerializeField] Button closeButton;
        [SerializeField] GameObject installedStation;
        [SerializeField] GameObject stationPreview;

        enum Page { Reception, Mail, Inventory, Shop, Accounts }
        Page page;
        InteractionController visitor;
        Transform driveModel;
        TerminalProjection projection;
        bool showDrive;
        string feedback;
        ServiceWindowPhase shownPhase;
        bool callAvailable;

        public bool IsOpen => visitor != null && panel != null && panel.activeSelf;
        public Transform InstallationPoint => stationPreview.transform;

        void Awake()
        {
            panel.SetActive(false);
            foreach (var order in session.Orders)
                if (order != null && order.OrderId == "B-001" && order.RobotPrefab != null)
                {
                    var spare = System.Array.Find(order.RobotPrefab.GetComponentsInChildren<RepairPart>(true),
                        part => part.Kind == RepairPartKind.Drive && !part.IsInstalled);
                    if (spare != null) driveModel = spare.transform;
                    break;
                }
            BuildPanel();
        }

        void Update()
        {
            if (installedStation.activeSelf != session.HasSolderingStation)
                installedStation.SetActive(session.HasSolderingStation);
            if (stationPreview.activeSelf)
                stationPreview.SetActive(false);
            // Only the belt can advance while the terminal owns player input.
            if (IsOpen && (shownPhase != session.Window.Phase || callAvailable != session.Window.CanCallVisitor))
                Refresh();
        }

        public bool Open(InteractionController interaction)
        {
            if (IsOpen || !isActiveAndEnabled || interaction == null || session == null || !session.isActiveAndEnabled
                || session.Window == null || !session.Window.TerminalReady) return false;
            visitor = interaction;
            panel.SetActive(true);
            Canvas.willRenderCanvases += Fit;
            Fit();
            OpenPage(Page.Reception);
            WorkshopAudio.Play(WorkshopSound.UiClick, .15f);
            return true;
        }

        void OpenPage(Page next, bool drive = false)
        {
            page = next;
            feedback = "";
            showDrive = session.SupportsSpareDrive && (drive || next == Page.Shop && session.HasSolderingStation);
            if (next == Page.Mail && session.Arrival != null) session.Arrival.MarkMiraLetterRead();
            Refresh();
            EventSystem.current?.SetSelectedGameObject(tabs[(int)page].gameObject);
        }

        void CallVisitor()
        {
            // TrySend is also the physical dispatch command. A stale click may never dispatch a repair.
            if (!IsOpen || page != Page.Reception || !session.Window.CanCallVisitor) return;
            if (session.Window.TrySend(out feedback)) Close();
            else Refresh();
        }

        void ChooseProduct(bool drive)
        {
            showDrive = drive;
            feedback = "";
            Refresh();
        }

        void Purchase(bool deferred)
        {
            if (!IsOpen || page != Page.Shop) return;
            bool success = showDrive ? session.TryOrderSpareDrive(deferred, out feedback)
                : session.TryBuySolderingStation(out feedback);
            if (success) feedback = "";
            Refresh();
        }

        void Refresh()
        {
            var window = session.Window;
            shownPhase = window.Phase;
            callAvailable = window.CanCallVisitor;
            balance.text = $"Баланс   {session.Balance} ед.";
            Highlight(tabs, (int)page);
            equipmentTabLabel.text = session.EquipmentOfferPending ? "Магазин  •" : "Магазин";
            mailTabLabel.text = session.Arrival != null && !session.Arrival.Progress.messageRead ? "Почта  •" : "Почта";
            bool shop = page == Page.Shop;
            bool items = shop && session.SupportsSpareDrive;
            foreach (var button in products) button.gameObject.SetActive(items);
            if (items) Highlight(products, showDrive ? 0 : 1);
            buyButton.gameObject.SetActive(shop);
            deferredButton.gameObject.SetActive(shop && showDrive && session.RequiresSpareDrive);
            callButton.gameObject.SetActive(page == Page.Reception);
            inventoryLink.gameObject.SetActive(page == Page.Inventory && (session.SupportsSpareDrive ||
                !session.HasSolderingStation && !session.SolderingStationOrdered));
            mailLink.gameObject.SetActive(page == Page.Mail && Current?.OrderId == "A-001");
            sideNote.enabled = false;
            status.text = "";
            category.enabled = !items;
            if (shop && !items) category.text = "Оборудование";
            switch (page)
            {
                case Page.Reception: Reception(); break;
                case Page.Mail: Mail(); break;
                case Page.Inventory: Inventory(); break;
                case Page.Shop:
                    if (showDrive) DriveOffer();
                    else StationOffer();
                    break;
                case Page.Accounts: Accounts(); break;
            }
            status.color = Muted;
            if (!string.IsNullOrEmpty(feedback))
            {
                status.text = feedback;
                status.color = Amber;
            }
            else if (session.ParcelPending)
            {
                // Keep the next customer visible while a delivery owns the belt.
                string queue = page == Page.Reception && session.ActiveOrder != null && session.WaitingOrder != null
                    ? $"\nВ очереди · {session.WaitingOrder.ClientName}" : "";
                status.text = window.ParcelStatus + queue;
            }
            else if (!session.IsProgressReady) { status.text = session.SaveStatus; status.color = Amber; }
        }

        OrderDefinition Current => session.ActiveOrder ?? session.OfferedOrder;

        void Reception()
        {
            bool active = session.ActiveOrder != null;
            var order = Current;
            category.text = order == null ? "" : session.IsIntroductionPending ? "Внутренний заказ"
                : active ? $"В работе · {order.OrderId}" : $"Заявка · {order.OrderId}";
            callButton.interactable = callAvailable && order != null;
            if (order == null)
            {
                heading.text = "Нет обращений";
                description.text = "";
                ShowNote("");
                return;
            }
            int reward = active ? session.ActiveOrderReward : order.Reward;
            heading.text = $"{order.ClientName}  ·  {reward} ед.";
            description.text = order.RequirementsFor(session.SupportsSpareDrive);
            if (!string.IsNullOrWhiteSpace(order.PersonalRemark))
                description.text += $"\n\n<color=#B6C7C4>«{order.PersonalRemark.Trim()}»</color>";
            Preview(order.PrefabFor(session.SupportsSpareDrive).transform);
            if (active)
                status.text = session.WaitingOrder != null ? $"В очереди · {session.WaitingOrder.ClientName}. Вызов после выдачи."
                    : "Завершите текущий заказ, чтобы вызвать клиента.";
            else if (shownPhase == ServiceWindowPhase.Arriving) status.text = "Дождитесь клиента у окна.";
            else if (session.VisitorRobot != null) status.text = "Откройте карточку на корпусе робота у окна.";
            else if (!callAvailable && session.EquipmentOfferPending) status.text = "Откройте магазин оборудования.";
        }

        void Mail()
        {
            category.text = "Письмо со склада у причала";
            heading.text = "Мира";
            description.text = FirstArrival.MiraLetter;
            if (Current?.OrderId != "A-001" &&
                (session.MiraServiced || System.Array.IndexOf(session.CompletedOrderIds, "A-001") >= 0))
            {
                ShowNote("<b>Всё работает!</b>\n\nХоть сейчас на смену.\nСпасибо за помощь!"
                    + (session.MiraStickerKept ? "\n\nP. S. Кораблик\nтоже держится!" : ""));
            }
            else Preview(FindMira());
        }

        Transform FindMira()
        {
            foreach (var order in session.Orders)
                if (order != null && order.OrderId == "A-001") return order.PrefabFor(session.SupportsSpareDrive).transform;
            return null;
        }

        void Inventory()
        {
            category.text = "Запас мастерской";
            if (!session.SupportsSpareDrive)
            {
                heading.text = "Паяльная станция";
                description.text = session.HasSolderingStation ? "1 шт.   /   Установлена на верстаке."
                    : session.SolderingStationOrdered ? "В пути." : "0 шт.   /   Доступна в магазине.";
                Preview(installedStation.transform);
                return;
            }
            heading.text = "Привод ПР-2";
            var robot = session.RequiresSpareDrive ? session.ActiveRobot : null;
            var replacement = robot != null ? robot.InstalledDrive : null;
            var bob = session.BobState;
            bool installed = bob != null ? bob.Replacement && !bob.Off(BobBenchState.Part.Drive)
                : replacement != null && !replacement.WasInitiallyInstalled;
            var tested = robot != null ? robot.ActiveDriveStand?.Part : null;
            bool onStand = bob != null ? bob.Replacement && bob.Off(BobBenchState.Part.Drive)
                : tested != null && !tested.WasInitiallyInstalled;
            string location = installed ? "В корпусе клиента" : onStand ? "На стенде"
                : session.SpareDriveOnBench ? "На верстаке" : "Ящик А-02, справа под верстаком";
            description.text = session.SpareDriveDelivered ? $"<b>1 шт.</b>   {location}"
                : session.SpareDriveOrdered ? "0 шт. · Заказан" : "0 шт. · Ящик А-02 пуст";
            if (bob != null ? !bob.Replacement && bob.TestedDrive && bob.Installed == BobBenchState.GearKind.Worn
                            : robot != null && robot.DriveFaultFound)
                description.text += "\n\nРодной привод заедает на стенде.";
            Preview(driveModel);
        }

        void DriveOffer()
        {
            const int cash = WorkshopSession.SpareDrivePrice, later = WorkshopSession.DeferredDrivePrice;
            heading.text = "Привод ПР-2";
            description.text = "Сменный привод для Боба.\n\n";
            buyButton.interactable = session.CanOrderSpareDrive(false, out string reason);
            deferredButton.interactable = session.CanOrderSpareDrive(true, out string deferredReason);
            buyLabel.text = session.SpareDriveDelivered ? "Получен" : session.SpareDriveOrdered ? "Заказан"
                : $"Купить сейчас · {cash} ед.";
            if (session.SpareDriveDelivered) description.text += "Получен. Место хранения — на складе.";
            else if (session.SpareDriveOrdered) description.text += session.DrivePaymentDue > 0
                ? $"Заказано под ремонт. При выдаче удержим {session.DrivePaymentDue} ед." : "Оплачено.";
            else
            {
                if (session.RequiresSpareDrive)
                    description.text += $"При оплате из заказа останется <b>{session.NetReward - later} ед.</b> из {session.ActiveOrderReward} ед.";
                else description.text += "Можно купить заранее для ящика А-02.";
                if (!buyButton.interactable) status.text = deferredButton.interactable
                    ? "Недостаточно средств для оплаты сейчас." : reason;
                else if (!deferredButton.interactable && session.RequiresSpareDrive) status.text = deferredReason;
            }
            Preview(driveModel);
        }

        void StationOffer()
        {
            bool owned = session.HasSolderingStation;
            bool ordered = session.SolderingStationOrdered;
            const int price = WorkshopSession.SolderingStationPrice;
            int missing = Mathf.Max(0, price - session.Balance);
            heading.text = "Паяльная станция";
            description.text = owned ? "Установлена справа на верстаке." : ordered ? "Посылка оплачена."
                : $"Для пайки повреждённых контактов.\n\nЦена   <b>{price} ед.</b>\n" +
                    (missing > 0 ? $"Не хватает {missing} ед." : $"После покупки останется {session.Balance - price} ед.");
            buyButton.interactable = session.IsProgressReady && !owned && !session.ParcelPending && missing == 0;
            buyLabel.text = owned ? "Установлена" : ordered ? "Оплачено" : $"Заказать  ·  {price} ед.";
            Preview(installedStation.transform);
        }

        void Accounts()
        {
            category.text = "Счёт мастерской";
            heading.text = $"Заказов оплачено: {session.CompletedOrders}";
            description.text = $"Получено за работу   <b>{session.GrossIncome} ед.</b>";
            if (session.PartsCost > 0) description.text += $"\nЗапчасти   {session.PartsCost} ед.";
            if (session.EquipmentCost > 0) description.text += $"\nОборудование   {session.EquipmentCost} ед.";
            long profit = session.GrossIncome - session.EquipmentCost - session.PartsCost;
            ShowNote($"Прибыль\n\n<size=36><b>{profit} ед.</b></size>");
            if (session.ActiveOrder != null)
            {
                description.text += $"\n\n{session.ActiveOrder.ClientName} · к получению <b>{session.NetReward} ед.</b>";
                if (session.PaymentDue > 0)
                    description.text += $"\nУдержание: {session.PaymentDue} из {session.ActiveOrderReward} ед.";
            }
            if (session.GearPaymentDue > 0)
                status.text = $"Шестерня   /   {session.GearPaymentDue} ед."
                    + (session.DrivePaymentDue > 0 ? $"     ПР-2   /   {session.DrivePaymentDue} ед." : "");
        }

        void Close()
        {
            if (visitor != null) visitor.CloseEquipmentShop();
            Hide();
        }

        public void Hide()
        {
            Canvas.willRenderCanvases -= Fit;
            visitor = null;
            projection?.Hide();
            if (panel != null) panel.SetActive(false);
        }

        void OnDisable() => Close();
        void OnDestroy() => projection?.Dispose();
    }
}
