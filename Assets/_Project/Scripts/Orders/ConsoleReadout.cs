using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class EquipmentShop
    {
        // One world-space display on the glass, with room for four lines even at the largest stock count.
        const int VisibleLines = 4;
        static readonly Color Gold = new Color32(255, 199, 103, 255);
        static readonly Color SoftGold = new Color32(255, 185, 92, 255);
        static readonly Color OnGold = new Color32(41, 21, 7, 255);
        readonly Text[] names = new Text[VisibleLines], states = new Text[VisibleLines];
        readonly int[] selected = new int[5];
        readonly int[] firstVisible = new int[5];
        readonly List<(string title, string status, OrderDefinition order, Product item, string id)> rows = new();
        ConsoleState? savedView;
        RectTransform readout;
        Text titleLine, shift, summary, message, footerLeft, footerRight;
        Image highlight;
        RawImage consolePicture;
        OrderDefinition shownOrder;
        int completed, shownBalance;
        bool expanded, deferred, shownParcel, shownTest;
        string command;
        int Selected => selected[(int)page];
        bool PaymentChoice => page == Page.Shop && product == Product.Drive && session.RequiresSpareDrive
            && !session.SpareDriveDelivered && !session.ParcelPending;

        [Serializable]
        public struct ConsoleState
        {
            public string section, record;
            public int first;
            public bool detail;
        }

        public ConsoleState CaptureConsole()
        {
            if (savedView.HasValue) return savedView.Value;
            if (!ConsoleRoot || !powered || Selected < 0 || Selected >= rows.Count) return default;
            return new ConsoleState
            {
                section = page.ToString(), record = rows[Selected].id,
                first = firstVisible[(int)page], detail = expanded
            };
        }

        public void RestoreConsole(ConsoleState state)
        {
            // Loading may precede installation of the model or the return of power.
            page = Page.Reception;
            foreach (var section in Sections)
                if (state.section == section.ToString()) page = section;
            savedView = page.ToString() == state.section ? state : default(ConsoleState);
            expanded = deferred = false;
            feedback = "";
            if (ConsoleRoot && powered && session.Window.TerminalReady) DrawConsole();
        }

        void BuildReadout()
        {
            var canvas = new GameObject("C-07 CRT", typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            readout = (RectTransform)canvas.transform;
            readout.SetParent(ConsoleRoot, false);
            readout.localPosition = new Vector3(-.030f, .268f, -.186f);
            readout.localScale = Vector3.one * .001f;
            readout.sizeDelta = new Vector2(900, 344);

            Image Bar(string name, int y, int height, Color color)
            {
                var bar = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                bar.transform.SetParent(readout, false);
                bar.raycastTarget = false;
                bar.color = color;
                Position(bar.rectTransform, 0, y, 900, height);
                return bar;
            }

            Text Type(string name, int x, int y, int w, int h, int size, Color color, bool right = false)
            {
                var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                text.transform.SetParent(readout, false);
                Position(text.rectTransform, x, y, w, h);
                Style(text, size, color, right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
                var shadow = text.gameObject.AddComponent<Shadow>();
                shadow.effectDistance = new Vector2(1, -1);
                shadow.effectColor = new Color(.75f, .27f, .03f, .28f);
                return text;
            }

            titleLine = Type("CRT heading", 0, 0, 733, 44, 30, Gold);
            titleLine.fontStyle = FontStyle.Bold;
            shift = Type("CRT shift", 740, 0, 160, 44, 26, SoftGold, true);
            var rule = new Color(1, .57f, .15f, .52f);
            Bar("Header rule", 49, 2, rule);
            summary = Type("CRT status", 0, 53, 900, 42, 28, SoftGold);
            highlight = Bar("Selected row", 96, 46, Gold);
            for (int i = 0; i < VisibleLines; i++)
            {
                names[i] = Type($"Row {i}", 9, 96 + 49 * i, 550, 46, 31, Gold);
                states[i] = Type($"State {i}", 566, 96 + 49 * i, 324, 46, 29, Gold, true);
            }
            message = Type("CRT detail", 0, 95, 900, 192, 29, Gold);
            message.alignment = TextAnchor.UpperLeft;
            message.lineSpacing = 1.04f;
            consolePicture = new GameObject("Terminal model projection", typeof(RectTransform),
                typeof(RawImage)).GetComponent<RawImage>();
            consolePicture.transform.SetParent(readout, false);
            Position(consolePicture.rectTransform, 704, 95, 192, 192);
            consolePicture.raycastTarget = false;
            projection = new TerminalProjection(ConsoleRoot, consolePicture, true);
            Bar("Footer rule", 293, 2, rule);
            footerLeft = Type("CRT controls", 0, 298, 482, 44, 29, Gold);
            footerRight = Type("CRT action", 490, 298, 410, 44, 30, Gold, true);
            footerRight.fontStyle = FontStyle.Bold;
        }

        void DrawConsole()
        {
            if (!powered) return;
            shownOrder = Current;
            shownPhase = session.Window.Phase;
            callAvailable = session.Window.CanCallVisitor;
            completed = session.CompletedOrders;
            shownBalance = session.Balance;
            shownParcel = session.ParcelPending;
            shownTest = session.IsRepairComplete;
            int section = Array.IndexOf(Sections, page);
            for (int i = 0; i < indicators.Length; i++)
            {
                var light = indicators[i];
                if (!light) continue;
                light.color = i == section ? Gold : OnGold;
                light.SetColor("_EmissionColor", i == section ? new Color(1.72f, .74f, .08f) : Color.black);
            }
            rows.Clear();
            switch (page)
            {
                case Page.Reception: OrderRows(); break;
                case Page.Shop:
                case Page.Inventory: ProductRows(); break;
                case Page.Accounts: AccountRows(); break;
                case Page.Mail:
                    summary.text = "Склад у причала   ·   Входящие";
                    rows.Add(("Мира", session.Arrival != null && !session.Arrival.Progress.messageRead
                        ? "Новое письмо" : "Прочитано", null, default, "letter"));
                    if (HasThanks) rows.Add(("Мира", "После ремонта", null, default, "thanks"));
                    break;
            }
            if (savedView is ConsoleState saved)
            {
                savedView = null;
                int index = rows.FindIndex(row => row.id == saved.record);
                selected[(int)page] = Mathf.Max(0, index);
                firstVisible[(int)page] = index < 0 ? 0 : saved.first;
                expanded = index >= 0 && saved.detail;
            }
            if (Selected < 0 || Selected >= rows.Count)
            {
                selected[(int)page] = 0;
                expanded = deferred = false;
            }
            if (page is Page.Inventory or Page.Shop) product = rows[Selected].item;
            shift.text = $"СМЕНА  {session.Day:00}";
            titleLine.text = Captions[section].ToUpperInvariant() + "   /   " +
                (expanded ? rows[Selected].title : Headings[section]);
            command = rows.Count > 0 ? "Открыть" : "";
            highlight.enabled = !expanded && rows.Count != 0;
            int first = firstVisible[(int)page] = Mathf.Clamp(firstVisible[(int)page],
                Mathf.Max(0, Selected - VisibleLines + 1), Mathf.Min(Selected, Mathf.Max(0, rows.Count - VisibleLines)));
            for (int i = 0; i < VisibleLines; i++)
            {
                int index = first + i;
                names[i].enabled = states[i].enabled = !expanded && index < rows.Count;
                if (!names[i].enabled) continue;
                bool chosen = index == Selected;
                names[i].text = (chosen ? ">   " : "     ") + rows[index].title;
                states[i].text = rows[index].status;
                states[i].color = names[i].color = chosen ? OnGold : Gold;
                states[i].fontStyle = names[i].fontStyle = chosen ? FontStyle.Bold : FontStyle.Normal;
                if (chosen) Position(highlight.rectTransform, 0, 96 + 49 * i, 900, 46);
            }
            message.enabled = expanded;
            if (expanded)
            {
                command = "К списку";
                summary.text = rows[Selected].status;
                var target = DetailModel();
                Position(message.rectTransform, 0, 95, target ? 678 : 900, 192);
                projection.Show(target);
                if (!IsOpen) freezePreview = Time.frameCount + 1;
            }
            else projection.Hide();
            if (!string.IsNullOrEmpty(feedback)) summary.text = feedback;
            else if (session.ParcelPending && page != Page.Mail) summary.text = session.Window.ParcelStatus;
            else if (page == Page.Reception && !string.IsNullOrEmpty(PaperHint)) summary.text = PaperHint;
            GameplaySettings.FitDocumentText(readout, ref textScale);
            UpdateKeyHints();
        }

        void UpdateKeyHints()
        {
            string left = expanded ? "Назад" : "Прокрутка";
            if (RepairHUD.ShowControlHints)
                left = hover >= 0 && hover < BackKey ? $"{hover + 1}   {Captions[hover]}"
                    : hover == BackKey ? "ПКМ   Назад"
                    : expanded && PaymentChoice ? "Колесо   Оплата    ·    ПКМ   Назад"
                    : expanded ? "ПКМ   Назад    ·    Esc   Отойти"
                    : "Колесо   Строка    ·    Esc   Отойти";
            footerLeft.text = left;
            footerRight.text = string.IsNullOrEmpty(command) ? "" : (RepairHUD.ShowControlHints ? "Enter   " : "") + command;
        }

        void ConfirmConsole()
        {
            if (rows.Count == 0) return;
            var row = rows[Selected];
            if (!expanded)
            {
                expanded = true;
                deferred = false;
                if (page == Page.Mail && session.Arrival != null) session.Arrival.MarkMiraLetterRead();
            }
            else if (page == Page.Reception && row.order == Current && Current != null)
            {
                if (session.Window.CanCallVisitor) { CallVisitor(); return; }
                if (session.Window.CardAvailable && PrintOrder != null) PrintOrder(row.order);
                else expanded = false;
            }
            else if (page == Page.Inventory)
            {
                page = Page.Shop;
                selected[(int)page] = SelectedProductIndex(row.item);
            }
            else if (page == Page.Shop)
            {
                if (CanBuy(out _)) { Purchase(deferred); return; }
                expanded = false;
            }
            else if (page == Page.Mail && Selected == 0 && Current?.OrderId == "A-001")
            {
                page = Page.Reception;
                selected[(int)page] = 0;
            }
            else expanded = false;
            DrawConsole();
        }

        bool HasThanks => session.MiraServiced || Array.IndexOf(session.CompletedOrderIds, "A-001") >= 0;

        void OrderRows()
        {
            summary.text = session.Ending != ShiftEnding.None ? "Приём закрыт" : "Приём открыт   ·   Борис   ·   " +
                (session.OnWorkbench ? "Стол занят" : "Стол свободен");
            void Add(OrderDefinition order, string state)
            {
                if (order == null) return;
                string name = order.ClientName.Replace("Робот ", "");
                rows.Add(($"{order.OrderId}    {name}", state, order, default, order.OrderId));
            }
            Add(Current, session.ActiveOrder != null ? shownTest ? "Проверен" : "В работе"
                : session.Window.CardAvailable ? "У двери" : shownPhase == ServiceWindowPhase.Arriving ? "В пути"
                : callAvailable ? "Ждёт вызова" : "Ожидает");
            var waiting = session.WaitingOrder;
            if (waiting != Current) Add(waiting, "Ожидает");
            foreach (var order in session.Orders)
            {
                if (!order || order == Current || order == waiting) continue;
                bool finished = Array.IndexOf(session.CompletedOrderIds, order.OrderId) >= 0;
                if (finished || session.Ending == ShiftEnding.None && order.OrderId is "A-001" or "B-001" or OrderDefinition.ZhuzhaId)
                    Add(order, finished ? "Выполнено" : "Ожидает");
            }
        }

        void ProductRows()
        {
            bool sale = page == Page.Shop;
            summary.text = sale ? $"На счёте   {session.Balance} ед.   ·   Цена за штуку" : "Наличие и место хранения";
            void Add(Product item, string title, int price, bool ordered, bool owned, string place)
            {
                string info = ordered ? "Заказано" : owned ? place : sale ? $"{price} ед." : "0 шт.";
                rows.Add((title, info, null, item, item.ToString()));
            }
            if (session.OffersTweezers)
                Add(Product.Tweezers, "Пинцет", WorkshopSession.TweezersPrice, session.TweezersOrdered,
                    session.TweezersOnBench, "На верстаке");
            Add(Product.Drive, "Привод ПР-2", WorkshopSession.SpareDrivePrice, session.SpareDriveOrdered,
                session.SpareDriveDelivered, session.SpareDriveOnBench ? "На верстаке" : "А-02   /   Слева");
            if (session.RequiresSpareDrive)
                Add(Product.Gear, "Шестерня ПР-2", WorkshopSession.BobGearPrice, session.SpareGearOrdered,
                    session.SpareGearDelivered, session.SpareGearOnBench ? "На верстаке" : "А-02   /   Справа");
            Add(Product.Station, "Паяльная станция", WorkshopSession.SolderingStationPrice,
                session.SolderingStationOrdered, session.HasSolderingStation, "Установлена");
        }

        int SelectedProductIndex(Product item) => rows.FindIndex(r => r.item == item);

        void AccountRows()
        {
            summary.text = $"Заказов оплачено   {session.CompletedOrders}";
            rows.Add(("Выручка", $"{session.GrossIncome} ед.", null, default, "income"));
            rows.Add(("Расходы", $"{session.EquipmentCost + session.PartsCost} ед.", null, default, "costs"));
            rows.Add(("На счёте", $"{session.Balance} ед.", null, default, "balance"));
            if (session.ActiveOrder != null) rows.Add(("К получению", $"{session.NetReward} ед.", null, default, "due"));
        }

        Transform DetailModel()
        {
            if (page == Page.Accounts)
            {
                message.text = Selected switch
                {
                    0 => $"Оплачено заказов   {session.CompletedOrders}\nПолучено за работу   {session.GrossIncome} ед.",
                    1 => $"Запчасти   {session.PartsCost} ед.\nОборудование   {session.EquipmentCost} ед.",
                    2 => $"Выручка за вычетом расходов   {session.Balance} ед.",
                    _ => $"{Current.ClientName}   ·   {session.ActiveOrderReward} ед.\nПривод   {session.DrivePaymentDue} ед." +
                        $"   ·   Шестерня   {session.GearPaymentDue} ед.   ·   Пинцет   {session.TweezersPaymentDue} ед." +
                        $"\nК получению   {session.NetReward} ед."
                };
                return null;
            }
            if (page == Page.Mail)
            {
                if (Selected == 0 && Current?.OrderId == "A-001") command = "К заявке";
                message.text = Selected == 0 ? FirstArrival.MiraLetter :
                    "Всё работает! Хоть сейчас на смену. Спасибо за помощь!" +
                    (session.MiraStickerKept ? "\n\nP. S. Кораблик тоже держится!" : "");
                return FindMira();
            }
            if (page is Page.Shop or Page.Inventory) return ProductDetail();
            var order = rows[Selected].order;
            if (order == Current)
            {
                if (callAvailable) command = "Вызвать клиента";
                else if (session.Window.CardAvailable && PrintOrder != null && (!ticket || PaidSheet)) command = "Печать заказа";
            }
            bool zhuzha = order.OrderId == OrderDefinition.ZhuzhaId;
            int reward = order == session.ActiveOrder ? session.ActiveOrderReward : order.Reward;
            string tools = zhuzha ? "Отвёртка и пинцет" : order.RequiresCleaning ? "Щётка и отвёртка"
                : order.RequiresSolderingStation ? "Паяльная станция и отвёртка" : "Стенд и отвёртка";
            summary.text += $"   ·   {tools}   ·   {reward} ед.";
            message.text = order.Symptom;
            if (!string.IsNullOrEmpty(order.PersonalRemark)) message.text += $"\n«{order.PersonalRemark.Trim()}»";
            if (zhuzha && !session.TweezersOnBench) message.text += session.TweezersOrdered
                ? "\nПинцет заказан" : "\nПинцет в магазине";
            return zhuzha ? order.ServiceModel.transform : order.PrefabFor(true).transform;
        }

        bool CanBuy(out string reason)
        {
            if (product == Product.Drive) return session.CanOrderSpareDrive(deferred, out reason);
            if (product == Product.Tweezers) return session.CanOrderTweezers(out reason);
            if (product == Product.Gear) return session.CanOrderSpareGear(out reason);
            reason = session.HasSolderingStation ? "Станция установлена" : session.Balance < WorkshopSession.SolderingStationPrice
                ? $"Не хватает {WorkshopSession.SolderingStationPrice - session.Balance} ед." : "";
            return !session.ParcelPending && reason.Length == 0;
        }

        Transform ProductDetail()
        {
            bool sale = page == Page.Shop;
            if (!sale) command = "В магазин";
            else if (CanBuy(out var reason)) command = "Заказать";
            else if (!string.IsNullOrEmpty(reason)) summary.text = reason;
            var bob = session.BobState;
            switch (product)
            {
                case Product.Gear:
                    message.text = "Для ремонта родного привода Боба. Правый отсек А-02 под верстаком.";
                    if (bob?.NewGearInOriginal == true) message.text = "Установлена в родном приводе Боба.";
                    message.text += bob?.GearUsed == true ? $"\nУже учтено   {WorkshopSession.BobGearPrice} ед."
                        : $"\nПри первой установке удержим {WorkshopSession.BobGearPrice} ед. из оплаты заказа. Неиспользованная деталь вернётся поставщику.";
                    return BobRig?.Wheel(BobBenchState.GearKind.New);
                case Product.Tweezers:
                    int price = WorkshopSession.TweezersPrice;
                    message.text = session.TweezersOnBench ? "На верстаке рядом с планшетом."
                        : "Для обслуживания щёток Жужи. После распаковки останется на верстаке.";
                    if (session.TweezersPaymentDue > 0)
                        message.text += $"\nПри выдаче удержим {session.TweezersPaymentDue} ед.";
                    else if (sale && CanBuy(out _))
                    {
                        bool deduct = session.Balance < price;
                        command = deduct ? $"Из оплаты   {price} ед." : $"Купить   {price} ед.";
                        message.text += deduct ? $"\nК получению   {session.NetReward - price} ед."
                            : $"\nОстанется на счёте   {session.Balance - price} ед.";
                    }
                    return TweezersModel();
                case Product.Station:
                    message.text = session.HasSolderingStation ? "Установлена справа на верстаке."
                        : $"Для пайки повреждённых контактов. Цена   {WorkshopSession.SolderingStationPrice} ед.";
                    return installedStation.transform;
                default:
                    const int priceNow = WorkshopSession.SpareDrivePrice, later = WorkshopSession.DeferredDrivePrice;
                    message.text = bob?.Replacement == true && !bob.Off(BobBenchState.Part.Drive) ? "В корпусе Боба"
                        : bob?.Replacement == true && bob.table.onStand ? "На стенде"
                        : session.SpareDriveOnBench ? "На верстаке" : "Запасной привод Боба. Левый отсек А-02 под верстаком.";
                    if (session.DrivePaymentDue > 0)
                        message.text += $"\nПри выдаче удержим {session.DrivePaymentDue} ед.";
                    else if (sale && PaymentChoice)
                    {
                        message.text += $"\n{(deferred ? "   " : "> ")}Сейчас   {priceNow} ед." +
                            $"\n{(deferred ? "> " : "   ")}Из оплаты заказа   {later} ед.   ·   К получению {session.NetReward - later} ед.";
                        if (CanBuy(out _)) command = deferred ? $"Из оплаты   {later} ед." : $"Купить   {priceNow} ед.";
                    }
                    var rig = BobRig;
                    return rig == null ? driveModel : bob?.Replacement == true ? rig.Node("Drive") : rig.StockDrive;
            }
        }
    }
}
