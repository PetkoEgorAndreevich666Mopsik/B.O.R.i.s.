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
        Workbench bench;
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
            bench = installedStation.GetComponentInParent<Workbench>(true);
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
            balance.text = $"БАЛАНС     {session.Balance} ед.";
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
            inventoryLink.gameObject.SetActive(page == Page.Inventory && session.SupportsSpareDrive);
            mailLink.gameObject.SetActive(page == Page.Mail && Current?.OrderId == "A-001");
            sideNote.enabled = false;
            status.text = "";
            category.enabled = !items;
            if (shop && !items) category.text = "Магазин     /     Оборудование";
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
            if (!string.IsNullOrEmpty(feedback)) status.text = feedback;
            else if (session.ParcelPending)
            {
                // Keep the next customer visible while a delivery owns the belt.
                string queue = page == Page.Reception && session.ActiveOrder != null && session.WaitingOrder != null
                    ? $"\nВ очереди   /   {session.WaitingOrder.ClientName}" : "";
                status.text = window.ParcelStatus + queue;
            }
            else if (!session.IsProgressReady) status.text = session.SaveStatus;
        }

        OrderDefinition Current => session.ActiveOrder ?? session.OfferedOrder;

        void Reception()
        {
            bool active = session.ActiveOrder != null;
            bool occupied = bench != null && bench.HasRobot;
            string belt = shownPhase switch
            {
                ServiceWindowPhase.Arriving => "прибытие",
                ServiceWindowPhase.Departing => "выдача",
                ServiceWindowPhase.ParcelArriving => "доставка",
                ServiceWindowPhase.ParcelReady => "коробка",
                _ => session.VisitorRobot != null || active && !occupied ? "занята" : "свободна"
            };
            string attendant = session.Companion != null ? "Борис" : "Мастер";
            category.text = $"Приём открыт  /  {attendant}   •   Лента {belt}   •   Верстак " + (occupied ? "занят" : "свободен");
            var order = Current;
            callButton.interactable = callAvailable && order != null;
            if (order == null)
            {
                heading.text = "Нет обращений";
                description.text = "";
                ShowNote("C-07");
                return;
            }
            int reward = active ? session.ActiveOrderReward : order.Reward;
            heading.text = $"{order.ClientName}     /     {reward} ед.";
            string equipment = order.RequiresCleaning ? "Щётка и отвёртка"
                : order.RequiresSolderingStation ? "Паяльная станция и отвёртка" : "Стенд и отвёртка";
            description.text = order.Symptom + "\n\n" + order.PersonalRemark + "\n\n<b>" + equipment + "</b>\n"
                + order.RequirementsFor(session.SupportsSpareDrive);
            Preview(order.PrefabFor(session.SupportsSpareDrive).transform);
            if (active)
                status.text = session.WaitingOrder != null ? $"В очереди   /   {session.WaitingOrder.ClientName}. Вызов после выдачи."
                    : "Заказ принят. Следующий вызов доступен после выдачи.";
            else if (shownPhase == ServiceWindowPhase.Arriving) status.text = "Клиент в пути. Дождитесь остановки ленты.";
            else if (session.VisitorRobot != null) status.text = "Клиент у окна. Откройте карточку на корпусе.";
            else if (callAvailable) status.text = "После прибытия можно принять заказ по карточке у окна.";
        }

        void Mail()
        {
            category.text = "Входящие     /     Склад у причала";
            heading.text = "Мира";
            description.text = FirstArrival.MiraLetter;
            if (Current?.OrderId != "A-001" &&
                (session.MiraServiced || System.Array.IndexOf(session.CompletedOrderIds, "A-001") >= 0))
            {
                ShowNote("<b>Всё работает!</b>\n\nХоть сейчас на смену.\nСпасибо за помощь!"
                    + (session.MiraStickerKept ? "\n\nP. S. Кораблик\nтоже держится!" : ""));
                status.text = "Обслуживание завершено.";
            }
            else
            {
                Preview(FindMira());
                status.text = session.ActiveOrder?.OrderId == "A-001" ? "Обращение в работе." : "Заявка на обслуживание.";
            }
        }

        Transform FindMira()
        {
            foreach (var order in session.Orders)
                if (order != null && order.OrderId == "A-001") return order.PrefabFor(session.SupportsSpareDrive).transform;
            return null;
        }

        void Inventory()
        {
            category.text = "Склад     /     Исправные детали";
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
                : session.SpareDriveOnBench ? "На верстаке" : "Ящик А-02   /   Справа под верстаком";
            description.text = session.SpareDriveDelivered ? $"<b>1 шт.</b>     /     Исправен\n{location}"
                : "Ящик А-02     /     <b>0 шт.</b>\n" + (session.SpareDriveOrdered ? "Ожидается поставка." : "Сменного привода нет.");
            if (bob != null ? !bob.Replacement && bob.TestedDrive && bob.Installed == BobBenchState.GearKind.Worn
                            : robot != null && robot.DriveFaultFound)
                description.text += "\n\nИсходный привод   /   Заедает на стенде.\nВ запас не входит.";
            Preview(driveModel);
        }

        void DriveOffer()
        {
            const int cash = WorkshopSession.SpareDrivePrice, later = WorkshopSession.DeferredDrivePrice;
            heading.text = "Привод ПР-2";
            description.text = "Сменный модуль для плеча Боба.\nКрепление на два винта.\n\n";
            buyButton.interactable = session.CanOrderSpareDrive(false, out string reason);
            deferredButton.interactable = session.CanOrderSpareDrive(true, out string deferredReason);
            buyLabel.text = $"Оплатить сейчас  ·  {cash} ед.";
            if (session.SpareDriveDelivered) description.text += "Деталь получена. Место указано на складе.";
            else if (session.SpareDriveOrdered) description.text += session.DrivePaymentDue > 0
                ? $"Заказано под ремонт. При выдаче удержим {session.DrivePaymentDue} ед." : "Оплачено. Повторного списания не будет.";
            else
            {
                if (session.RequiresSpareDrive)
                    description.text += $"С вычетом при выдаче   /   {later} ед.\nК получению   <b>{session.NetReward - later} ед.</b> из {session.ActiveOrderReward} ед.";
                else description.text += "Можно купить заранее для ящика А-02.";
                if (!buyButton.interactable) status.text = deferredButton.interactable
                    ? "На покупку сразу средств не хватает. Можно вычесть стоимость из оплаты заказа." : reason;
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
            description.text = "Для ремонта повреждённых контактов.\nУстанавливается справа на верстаке.\n\n"
                + (owned ? "Станция уже установлена." : ordered ? "Посылка оплачена."
                    : $"Стоимость   <b>{price} ед.</b>\n" + (missing > 0 ? $"Не хватает {missing} ед."
                    : $"После покупки останется   <b>{session.Balance - price} ед.</b>"));
            buyButton.interactable = session.IsProgressReady && !owned && !session.ParcelPending && missing == 0;
            buyLabel.text = owned ? "Установлена" : ordered ? "Оплачено" : $"Заказать  ·  {price} ед.";
            Preview(installedStation.transform);
        }

        void Accounts()
        {
            category.text = "Финансы     /     Мастерская";
            heading.text = $"Оплачено заказов     {session.CompletedOrders}";
            description.text = $"Получено за работу     <b>{session.GrossIncome} ед.</b>\n\nЗапчасти     {session.PartsCost} ед.\nОборудование     {session.EquipmentCost} ед.";
            long profit = session.GrossIncome - session.EquipmentCost - session.PartsCost;
            ShowNote($"ПРИБЫЛЬ\n\n<size=36><b>{profit} ед.</b></size>");
            if (session.ActiveOrder != null)
                description.text += $"\n\n<b>{session.ActiveOrder.ClientName}</b>   /   {session.ActiveOrderReward} ед.\n"
                    + $"Удержание   {session.PaymentDue} ед.     •     К получению   {session.NetReward} ед.";
            else if (session.Companion != null) status.text = "Борис   /   Внутренняя работа без оплаты.";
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
