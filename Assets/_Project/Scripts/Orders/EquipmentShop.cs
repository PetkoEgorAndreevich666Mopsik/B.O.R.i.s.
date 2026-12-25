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
        enum Product { Drive, Gear, Tweezers, Station }
        Page page;
        InteractionController visitor;
        Transform driveModel, tweezersModel;
        TerminalProjection projection;
        Product product;
        string feedback;
        ServiceWindowPhase shownPhase;
        bool callAvailable;

        public bool IsOpen => visitor != null && (ConsoleRoot != null || panel != null && panel.activeSelf);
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
            if (gameObject.scene.name != "CoastalWorkshop") BuildPanel();
        }

        void Update()
        {
            if (installedStation.activeSelf != session.HasSolderingStation)
                installedStation.SetActive(session.HasSolderingStation);
            if (stationPreview.activeSelf)
                stationPreview.SetActive(false);
            if (ConsoleRoot != null)
            {
                UpdateConsole();
                return;
            }
            // Only the belt can advance while the terminal owns player input.
            if (IsOpen && (shownPhase != session.Window.Phase || callAvailable != session.Window.CanCallVisitor))
                Refresh();
        }

        public bool Open(InteractionController interaction)
        {
            if (IsOpen || !isActiveAndEnabled || interaction == null || session == null || !session.isActiveAndEnabled
                || session.Window == null || !session.Window.TerminalReady) return false;
            visitor = interaction;
            if (ConsoleRoot != null)
            {
                ApproachConsole();
                return true;
            }
            if (tabs == null) BuildPanel();
            panel.SetActive(true);
            Canvas.willRenderCanvases += Fit;
            Fit();
            OpenPage(Page.Reception);
            WorkshopAudio.Play(WorkshopSound.UiClick, .15f);
            return true;
        }

        void OpenPage(Page next)
        {
            // The stock card and its shop offer show the same part.
            bool keepPart = page == Page.Inventory && next == Page.Shop
                || page == Page.Shop && next == Page.Inventory && product != Product.Station;
            if (!keepPart)
                product = ShowTweezersFirst ? Product.Tweezers
                    : session.SupportsSpareDrive && (next == Page.Inventory || session.HasSolderingStation)
                    ? Product.Drive : Product.Station;
            page = next;
            feedback = "";
            if (next == Page.Mail && session.Arrival != null) session.Arrival.MarkMiraLetterRead();
            Refresh();
            EventSystem.current?.SetSelectedGameObject(tabs[(int)page].gameObject);
        }

        void CallVisitor()
        {
            // TrySend is also the physical dispatch command. A stale click may never dispatch a repair.
            if (!IsOpen || page != Page.Reception || !session.Window.CanCallVisitor) return;
            if (session.Window.TrySend(out feedback)) Close();
            else if (ConsoleRoot != null) DrawConsole();
            else Refresh();
        }

        void ChooseProduct(Product selection)
        {
            product = selection;
            feedback = "";
            Refresh();
        }

        void Purchase(bool deferred)
        {
            if (!IsOpen || page != Page.Shop) return;
            if (deferred && product != Product.Drive) return;
            bool success = product switch
            {
                Product.Drive => session.TryOrderSpareDrive(deferred, out feedback),
                Product.Gear => session.TryOrderSpareGear(out feedback),
                Product.Tweezers => session.TryOrderTweezers(out feedback),
                _ => session.TryBuySolderingStation(out feedback)
            };
            if (success) feedback = "";
            if (ConsoleRoot != null) DrawConsole();
            else Refresh();
        }

        void Refresh()
        {
            var window = session.Window;
            shownPhase = window.Phase;
            callAvailable = window.CanCallVisitor;
            balance.text = $"Баланс   {session.Balance} ед.";
            Highlight(tabs, (int)page);
            bool needsTool = ShowTweezersFirst && !session.TweezersOrdered && !session.TweezersOnBench;
            equipmentTabLabel.text = session.EquipmentOfferPending || needsTool ? "Магазин  •" : "Магазин";
            mailTabLabel.text = session.Arrival != null && !session.Arrival.Progress.messageRead ? "Почта  •" : "Почта";
            bool shop = page == Page.Shop;
            bool items = shop && session.SupportsSpareDrive
                || page == Page.Inventory && (session.RequiresSpareDrive || session.OffersTweezers);
            if (product == Product.Gear && !session.RequiresSpareDrive) product = Product.Drive;
            if (product == Product.Tweezers && !session.OffersTweezers) product = Product.Drive;
            ShowProducts(items, shop, session.RequiresSpareDrive, session.OffersTweezers);
            buyButton.gameObject.SetActive(shop);
            deferredButton.gameObject.SetActive(shop && product == Product.Drive && session.RequiresSpareDrive);
            callButton.gameObject.SetActive(page == Page.Reception && session.Ending == ShiftEnding.None);
            inventoryLink.gameObject.SetActive(page == Page.Inventory && (session.SupportsSpareDrive
                || !session.HasSolderingStation && !session.SolderingStationOrdered));
            mailLink.gameObject.SetActive(page == Page.Mail && Current?.OrderId == "A-001");
            sideNote.enabled = false;
            status.text = "";
            category.enabled = !items;
            if (shop && !items) category.text = "Оборудование";
            switch (page)
            {
                case Page.Reception: Reception(); break;
                case Page.Mail: Mail(); break;
                case Page.Inventory:
                    if (product == Product.Gear) GearCard(false);
                    else if (product == Product.Tweezers) TweezersCard(false);
                    else Inventory();
                    break;
                case Page.Shop:
                    if (product == Product.Gear) GearCard(true);
                    else if (product == Product.Tweezers) TweezersCard(true);
                    else if (product == Product.Drive) DriveOffer();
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
        bool ShowTweezersFirst => session.OffersTweezers && Current?.OrderId == OrderDefinition.ZhuzhaId;

        void Reception()
        {
            if (session.Ending != ShiftEnding.None)
            {
                category.text = "C-07   /   Первая смена";
                heading.text = session.Ending == ShiftEnding.Close ? "Все заказы выданы" : "Приём закрыт";
                description.text = session.RoomGoal;
                ShowNote("C-07");
                return;
            }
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
            bool zhuzha = order.OrderId == OrderDefinition.ZhuzhaId;
            string equipment = zhuzha ? "Отвёртка и пинцет"
                : order.RequiresCleaning ? "Щётка и отвёртка"
                : order.RequiresSolderingStation ? "Паяльная станция и отвёртка" : "Стенд и отвёртка";
            if (zhuzha && session.OffersTweezers && !session.TweezersOnBench)
                equipment += session.TweezersOrdered ? "   /   Пинцет заказан" : "   /   Пинцет в магазине";
            string remark = string.IsNullOrWhiteSpace(order.PersonalRemark) ? ""
                : $"\n<color=#B6C7C4>«{order.PersonalRemark.Trim()}»</color>";
            description.text = order.Symptom + remark + "\n\n<b>" + equipment + "</b>\n"
                + order.RequirementsFor(session.SupportsSpareDrive);
            Preview(zhuzha ? order.ServiceModel.transform : order.PrefabFor(session.SupportsSpareDrive).transform);
            if (active)
                status.text = session.WaitingOrder != null ? $"В очереди   /   {session.WaitingOrder.ClientName}. Вызов после выдачи."
                    : session.FirstShiftDemo ? "Последний заказ смены." : "Заказ принят. Следующий вызов доступен после выдачи.";
            else if (shownPhase == ServiceWindowPhase.Arriving) status.text = "Клиент в пути. Дождитесь остановки ленты.";
            else if (session.VisitorRobot != null) status.text = "Клиент у окна. Откройте карточку на корпусе.";
            else if (!callAvailable && session.EquipmentOfferPending) status.text = "Откройте магазин оборудования.";
            else if (callAvailable) status.text = "После прибытия можно принять заказ по карточке у окна.";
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
            bool onStand = bob != null ? bob.Replacement && bob.table.onStand
                : tested != null && !tested.WasInitiallyInstalled;
            string location = installed ? "В корпусе клиента" : onStand ? "На стенде"
                : session.SpareDriveOnBench ? "На верстаке" : "Ящик А-02 под верстаком   /   Левый отсек";
            description.text = session.SpareDriveDelivered ? $"<b>1 шт.</b>     /     Исправен\n{location}"
                : "Ящик А-02     /     <b>0 шт.</b>\n" + (session.SpareDriveOrdered ? "Ожидается поставка." : "Сменного привода нет.");
            if (bob != null ? !bob.Replacement && bob.TestedDrive && bob.Installed == BobBenchState.GearKind.Worn
                            : robot != null && robot.DriveFaultFound)
                description.text += "\n\nИсходный привод   /   Заедает на стенде.\nВ запас не входит.";
            PreviewDrive();
        }

        BobServiceRig BobRig => session.RequiresSpareDrive && session.ActiveRobot
            ? session.ActiveRobot.GetComponent<BobCustomer>()?.Rig : null;

        void PreviewDrive()
        {
            // The sealed unit and the original trade places on the stand.
            var rig = BobRig;
            Preview(rig == null ? driveModel : session.BobState?.Replacement == true ? rig.Node("Drive") : rig.StockDrive);
        }

        void GearCard(bool shop)
        {
            const int price = WorkshopSession.BobGearPrice;
            heading.text = "Шестерня ПР-2";
            var bob = session.BobState;
            bool used = bob?.GearUsed == true;
            string location = bob?.NewGearInOriginal == true ? "В родном приводе"
                : session.SpareGearOnBench ? "На верстаке" : "Ящик А-02 под верстаком   /   Правый отсек";
            if (shop)
            {
                buyButton.interactable = session.CanOrderSpareGear(out string reason);
                buyLabel.text = used ? "Учтена в ремонте" : session.SpareGearDelivered ? "Получена"
                    : session.SpareGearOrdered ? "Заказана" : $"Заказать  ·  {price} ед.";
                description.text = "Для ремонта родного привода Боба.";
                if (!buyButton.interactable && !used && !session.SpareGearDelivered) status.text = reason;
            }
            else
            {
                description.text = session.SpareGearDelivered || used ? "<b>1 шт.</b>     /     Для заказа Боба"
                    : "Ящик А-02     /     <b>0 шт.</b>";
            }

            description.text += session.SpareGearDelivered || used ? $"\n{location}"
                : session.SpareGearOrdered ? "\nЗаказана. После распаковки проверьте правый отсек А-02."
                : shop ? "\nРаспакуйте коробку у окна. Заберите деталь справа в А-02." : "\nМожно заказать в магазине.";
            if (used)
                description.text += $"\n\nВ расчёте уже учтены <b>{price} ед.</b>\nПри повторной установке доплаты нет.";
            else
            {
                description.text += $"\n\nПри первой установке вычтем <b>{price} ед.</b> из оплаты заказа.";
                if (shop && session.NetReward >= price)
                    description.text += $"\nК получению после установки   <b>{session.NetReward - price} ед.</b>";
                description.text += "\nНеиспользованная деталь вернётся поставщику.";
            }
            Preview(BobRig?.Wheel(BobBenchState.GearKind.New));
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
            PreviewDrive();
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

        void TweezersCard(bool shop)
        {
            const int price = WorkshopSession.TweezersPrice;
            bool owned = session.TweezersOnBench, ordered = session.TweezersOrdered;
            bool fromReward = session.RequiresTweezers && session.Balance < price;
            heading.text = "Пинцет";
            if (shop)
            {
                buyButton.interactable = session.CanOrderTweezers(out string reason);
                buyLabel.text = owned ? "На верстаке" : ordered ? "Заказан"
                    : fromReward ? $"Из оплаты  ·  {price} ед." : $"Заказать  ·  {price} ед.";
                if (!buyButton.interactable && !owned && !ordered) status.text = reason;
                description.text = "Для обслуживания щёток Жужи.\nТонкими губками удобно захватывать мелкие предметы.";
            }
            else description.text = $"<b>{(owned ? 1 : 0)} шт.</b>     /     Инструменты мастерской";

            if (owned)
            {
                description.text += "\n\nНа верстаке рядом с планшетом.";
                if (session.RequiresTweezers && RepairHUD.ShowControlHints)
                    description.text += "\n<b>3</b>   Взять или убрать пинцет.";
            }
            else if (ordered)
                description.text += "\n\nРаспакуйте коробку у окна. Пинцет появится на верстаке рядом с планшетом.";
            else if (!shop) description.text += "\n\nМожно заказать в магазине.";
            else
            {
                description.text += "\n\nДоставка через окно. Инструмент останется в мастерской.";
                if (buyButton.interactable)
                    description.text += fromReward
                        ? $"\n\nПри выдаче Жужи удержим <b>{price} ед.</b>\nК получению   <b>{session.NetReward - price} ед.</b>"
                        : $"\n\nПосле покупки останется   <b>{session.Balance - price} ед.</b>";
            }
            if (session.TweezersPaymentDue > 0)
                description.text += $"\n\nПри выдаче Жужи удержим <b>{session.TweezersPaymentDue} ед.</b>";

            Preview(TweezersModel());
        }

        Transform TweezersModel()
        {
            if (!tweezersModel)
            {
                // Tilt the jaws towards the projection camera so the two tips read separately.
                tweezersModel = new GameObject("Tweezers catalogue model").transform;
                tweezersModel.SetParent(transform, false);
                var tool = TweezersTool.BuildPreview(tweezersModel);
                tool.localRotation = Quaternion.Euler(-55, -40, 0) * Quaternion.AngleAxis(-26, Vector3.up);
                tweezersModel.gameObject.SetActive(false);
            }
            return tweezersModel;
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
            else if (session.TweezersPaymentDue > 0)
                status.text = $"Пинцет   /   {session.TweezersPaymentDue} ед.";
        }

        void Close()
        {
            if (visitor != null) visitor.CloseEquipmentShop();
            Hide();
        }

        public void Hide()
        {
            if (ConsoleRoot != null && visitor != null)
            {
                RetreatFromConsole();
                visitor = null;
                return;
            }
            Canvas.willRenderCanvases -= Fit;
            visitor = null;
            projection?.Hide();
            if (panel != null) panel.SetActive(false);
        }

        void OnDisable() => Close();
        void OnDestroy()
        {
            projection?.Dispose();
            DisposeConsole();
        }
    }
}
