using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // The small goal and the open journal report the same step. Never ask the
    // hint target resolver for a diagnosis: it also knows the hidden fault.
    public sealed class RepairChecklistView : MonoBehaviour
    {
        [SerializeField] Text heading;
        [SerializeField] RectTransform cleaning;
        [SerializeField] Text percentage;
        [SerializeField] Text surface;
        [SerializeField] RectTransform fill;
        [SerializeField] Text[] tasks;
        [SerializeField] RectTransform footer;
        [SerializeField] Text nextStep;

        static readonly Color Ink = new(.99f, .96f, .84f);
        static readonly Color Mint = new(.48f, .85f, .75f);
        static readonly Color Muted = new(.72f, .8f, .77f);
        static readonly Color Amber = new(1f, .76f, .4f);
        static readonly Color Panel = new(.075f, .175f, .17f);
        static readonly Color Rule = new(.22f, .32f, .31f);
        const float Margin = 40, Width = 452, Right = 564;
        const float ScreenWidth = 1056, ScreenHeight = 636;
        RectTransform paper, canvas;
        CanvasGroup strip;
        Text goal, shortcut, request, observations, factsHeading, status, category, advice, source;
        Text hintOption, close, ask;
        Text purpose;
        readonly Text[] tabs = new Text[4];
        RectTransform selection, advicePanel;
        GameObject shade;
        RobotRepair robot;
        WorkshopSession session;
        OrderDefinition order;
        int row, page, level;
        float top, changedAt;
        public bool IsOpen => gameObject.activeSelf;
        internal bool CloseRequested { get; private set; }

        public static string GoalFor(RobotRepair unit, OrderDefinition order, bool clean, bool recentResult)
        {
            if (unit.IsTesting) return "Идёт проверка руки…";
            if (unit.IsOnDriveStand) return unit.ActiveDriveStand.IsTesting
                ? "Стенд проверяет вращение…" : "Проверьте снятый привод на стенде";
            if (unit.HasSpoken)
            {
                var mount = unit.NextMount;
                if (mount == null) return "Проверьте ход Бориса";
                return mount.Seated ? "Завершите шов · " + mount.Label : "Установите деталь · " + mount.Label;
            }
            if (unit.CanTalk) return "Поговорите с Борисом";
            if (recentResult && unit.IsIntroduction && unit.LastProbe != ArmProbe.None)
                return "Проба · " + unit.ProbeReading;
            if (recentResult && unit.TestResult == RobotTestResult.Faulty) return "Рука не прошла проверку";
            if (!clean)
            {
                bool outside = System.Array.Exists(unit.DirtPatches, p => !p.RequiresOpenCover && !p.IsClean);
                return outside ? "Очистите корпус" : unit.Cover.IsInstalled ? "Откройте корпус"
                    : "Очистите поверхность под крышкой";
            }
            if (unit.TestResult == RobotTestResult.Passed) return "Верните робота к окну выдачи";
            var drive = unit.InstalledDrive;
            if (drive == null) return "Установите привод в гнездо";
            if (!RobotRepair.FullyTightened(drive))
                return drive.WasInitiallyInstalled && !unit.Connector.IsConnected
                    ? "Осмотрите привод и его крепления" : "Закрепите привод";
            if (!unit.IsIntroduction)
            {
                bool brokenContact = unit.JointFaultFound && unit.SolderJoint != null && !unit.SolderJoint.IsRepaired;
                bool failedDrive = unit.DriveFaultFound && drive.WasInitiallyInstalled;
                bool serviced = order != null && order.RequiresCleaning || !drive.WasInitiallyInstalled
                    || unit.JointFaultFound && !brokenContact;
                if (unit.Cover.IsInstalled)
                {
                    if (brokenContact || failedDrive || !serviced && unit.TestResult == RobotTestResult.Faulty)
                        return "Осмотрите узел под крышкой";
                    return RobotRepair.FullyTightened(unit.Cover) ? "Проверьте движение руки" : "Закрепите крышку";
                }
                if (brokenContact) return "Восстановите найденный контакт";
                if (failedDrive) return "Замените проверенный привод";
                if (!serviced) return "Установите причину сбоя";
                return unit.Connector.IsConnected ? "Соберите корпус" : "Подключите питание";
            }
            if (unit.Cover.IsInstalled)
            {
                if (unit.NeedsOpenInspection) return "Осмотрите узел под крышкой";
                return RobotRepair.FullyTightened(unit.Cover) ? "Проверьте собранную руку" : "Закрепите крышку";
            }
            if (drive.WasInitiallyInstalled)
            {
                if (unit.DriveFaultFound) return "Замените проверенный привод";
                if (unit.LastProbe == ArmProbe.NoPower || !unit.Connector.IsConnected) return "Сравните приводы на стенде";
                return "Проверьте, поступает ли питание";
            }
            if (unit.JointFaultFound && !unit.SolderJoint.IsRepaired) return "Восстановите найденный контакт";
            if (unit.LastProbe == ArmProbe.Silent && !unit.SolderJoint.IsRepaired)
                return "Выясните, почему рука не отвечает";
            if (!unit.Connector.IsConnected) return "Подключите питание";
            if (unit.LastProbe == ArmProbe.Response) return "Рука отвечает · установите крышку";
            return unit.SolderJoint.IsRepaired ? "Повторите пробу руки" : "Питание есть · проверьте руку";
        }

        public void Configure()
        {
            paper = (RectTransform)transform;
            canvas = (RectTransform)paper.parent;
            paper.anchorMin = paper.anchorMax = paper.pivot = Vector2.one * .5f;
            paper.anchoredPosition = Vector2.zero;
            paper.sizeDelta = new Vector2(ScreenWidth, ScreenHeight);
            GetComponent<Image>().color = Panel;
            GetComponent<CanvasGroup>().blocksRaycasts = GetComponent<CanvasGroup>().interactable = true;
            var headerRule = transform.Find("HeaderRule").GetComponent<Image>();
            headerRule.color = Rule;
            Place(headerRule.rectTransform, Margin, 66, 976, 1);
            var scrim = Line(0, 0, 0, 0, new Color(.01f, .05f, .05f, .65f));
            scrim.SetParent(canvas, false);
            scrim.anchorMin = Vector2.zero;
            scrim.anchorMax = Vector2.one;
            scrim.GetComponent<Image>().raycastTarget = true;
            shade = scrim.gameObject;
            shade.name = "JournalShade";
            for (int i = 0; i < 3; i++)
                Line(Margin + 6 + 11 * i, 26, 7, 14, Amber).localRotation = Quaternion.Euler(0, 0, -24);
            Label(paper, "WorkshopID", 16, Amber, true, 88, 23, 260, 26).text = "МАСТЕРСКАЯ   С-07";
            purpose = Label(paper, "ShiftGoal", 16, Muted, false, 352, 23, 498, 26);
            purpose.alignment = TextAnchor.UpperRight;
            close = Button("CloseJournal", 868, 13, 148, 40, () => CloseRequested = true);
            string[] pages = { "Текущий заказ", "Заявки", "История", "Справка" };
            for (int i = 0; i < pages.Length; ++i)
            {
                int tab = i;
                tabs[i] = Button("JournalTab" + i, Margin + 184 * i, 75, 172, 46, () => { page = tab; DrawPage(); });
                tabs[i].text = pages[i];
                tabs[i].fontSize = 20;
            }
            Line(40, 128, 976, 1, Rule);
            selection = Line(40, 126, 172, 3, Amber);
            Line(528, 158, 1, 438, Rule);
            category = Label(paper, "JournalCategory", 15, Muted, true, Margin, 158, 300, 24);
            status = Label(paper, "JournalStatus", 15, Mint, true, 302, 158, 190, 24);
            status.alignment = TextAnchor.UpperRight;
            Place(heading.rectTransform, Margin, 192, Width, 47);
            heading.color = Ink;
            heading.fontSize = 32;
            heading.fontStyle = FontStyle.Bold;
            request = Label(paper, "JournalRequest", 18, Ink, false, Margin, 245, Width, 260);
            request.lineSpacing = 1.15f;
            var track = cleaning.Find("Track").GetComponent<Image>();
            Place(track.rectTransform, 0, 26, Width, 5);
            track.color = Rule;
            fill.GetComponent<Image>().color = Mint;
            var cleanLabel = cleaning.Find("Label").GetComponent<Text>();
            cleanLabel.color = Muted;
            Place(cleanLabel.rectTransform, 0, 0, Width - 75, 24);
            Place(percentage.rectTransform, Width - 60, 0, 60, 24);
            Place(surface.rectTransform, 0, 35, Width, 24);
            surface.fontSize = 15;
            surface.color = Muted;
            Place(footer, Margin, 519, Width, 100);
            var rule = footer.Find("Rule").GetComponent<Image>();
            Place(rule.rectTransform, 0, 0, Width, 1);
            rule.color = Rule;
            var label = footer.Find("Label").GetComponent<Text>();
            Place(label.rectTransform, 0, 15, Width, 24);
            label.text = "БЛИЖАЙШАЯ ЦЕЛЬ";
            label.color = Muted;
            Place(nextStep.rectTransform, 0, 40, Width, 65);
            nextStep.fontSize = 19;
            nextStep.color = Amber;
            nextStep.fontStyle = FontStyle.Bold;
            factsHeading = Label(paper, "JournalFactsHeading", 15, Muted, true, Right, 158, Width, 24);
            observations = Label(paper, "JournalObservations", 18, Ink, false, Right, 195, Width, 200);
            observations.lineSpacing = 1.15f;
            advicePanel = Line(Right, 368, Width, 230, new Color(.05f, .135f, .13f));
            var marker = Line(Right, 368, 3, 230, Amber);
            marker.SetParent(advicePanel, false);
            marker.anchoredPosition = Vector2.zero;
            source = Label(paper, "JournalSource", 15, Mint, true, Right + 20, 384, Width - 40, 24);
            advice = Label(paper, "JournalAdvice", 17, Ink, false, Right + 20, 415, Width - 40, 132);
            ask = Button("JournalAsk", Right, 554, Width, 44, RequestAdvice);
            hintOption = Button("JournalHints", Right, 554, Width, 44, () =>
            {
                RepairHUD.ShowControlHints = !RepairHUD.ShowControlHints;
                DrawPage();
            });

            var root = new GameObject("CurrentGoal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            root.transform.SetParent(canvas, false);
            strip = root.GetComponent<CanvasGroup>();
            strip.blocksRaycasts = strip.interactable = false;
            var background = root.GetComponent<Image>();
            background.raycastTarget = false;
            background.color = new Color(.035f, .09f, .105f, .93f);
            shortcut = Label(background.rectTransform, "JournalShortcut", 13, Mint, true);
            goal = Label(background.rectTransform, "CurrentGoalText", 17, Ink, true);
            Hide();
        }

        RectTransform Line(float x, float y, float w, float h, Color color)
        {
            var image = new GameObject("Rule", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(paper, false);
            image.raycastTarget = false;
            image.color = color;
            Place(image.rectTransform, x, y, w, h);
            return image.rectTransform;
        }

        Text Button(string name, float x, float y, float w, float h, UnityEngine.Events.UnityAction action)
        {
            var rect = Line(x, y, w, h, Color.white);
            rect.name = name;
            var control = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            control.targetGraphic = rect.GetComponent<Image>();
            control.targetGraphic.raycastTarget = true;
            var colors = control.colors;
            colors.normalColor = Panel;
            colors.highlightedColor = colors.selectedColor = new Color(.18f, .32f, .31f);
            colors.pressedColor = new Color(.26f, .4f, .37f);
            control.colors = colors;
            control.onClick.AddListener(action);
            rect.gameObject.AddComponent<UiSoundFeedback>();
            var text = Label(rect, name + "Text", 18, Amber, true, 0, 0, w, h);
            text.alignment = TextAnchor.MiddleCenter;
            return text;
        }

        static void Place(RectTransform rect, float left, float down, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(left, -down);
            rect.sizeDelta = new Vector2(width, height);
        }

        Text Label(RectTransform parent, string name, int size, Color color, bool bold,
            float x = 0, float y = 0, float w = 0, float h = 0)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = heading.font;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.color = color;
            text.raycastTarget = false;
            text.supportRichText = false;
            Place(text.rectTransform, x, y, w, h);
            return text;
        }

        public void Hide()
        {
            CloseRequested = false;
            gameObject.SetActive(false);
            if (shade != null) shade.SetActive(false);
            if (strip != null) strip.gameObject.SetActive(false);
        }

        internal void ShowGoal(string step, bool connected, int percent = -1)
        {
            gameObject.SetActive(false);
            shade.SetActive(false);
            CloseRequested = false;
            strip.gameObject.SetActive(!string.IsNullOrEmpty(step));
            if (string.IsNullOrEmpty(step)) return;
            float width = Mathf.Min(338, canvas.rect.width * .44f);
            string key = connected && RepairHUD.ShowControlHints ? "TAB    Журнал мастера" : "";
            if (percent >= 0) key += (key.Length > 0 ? "   /   " : "") + $"Очистка  {percent}%";
            if (goal.text != step || key != shortcut.text || !Mathf.Approximately(goal.rectTransform.rect.width, width - 28))
            {
                if (goal.text != step) changedAt = Time.unscaledTime;
                goal.text = step;
                shortcut.text = key;
                Place(shortcut.rectTransform, 14, 9, width - 28, 19);
                float inset = key.Length > 0 ? 29 : 12;
                Place(goal.rectTransform, 14, inset, width - 28, 80);
                float height = Mathf.Ceil(goal.preferredHeight) + 3;
                goal.rectTransform.sizeDelta = new Vector2(width - 28, height);
                Place((RectTransform)strip.transform, 20, 20, width, inset + 11 + height);
            }
            strip.alpha = Mathf.Lerp(1f, .76f, Mathf.SmoothStep(0, 1, Time.unscaledTime - changedAt - 4f));
        }

        void OnRectTransformDimensionsChange()
        {
            if (paper == null || canvas == null || !IsOpen) return;
            paper.localScale = Vector3.one * Mathf.Min(1, (canvas.rect.height - 36) / ScreenHeight,
                (canvas.rect.width - 36) / ScreenWidth);
        }

        internal void Read(WorkshopSession workshop, string step, RobotRepair benchRobot = null)
        {
            var current = workshop != null ? workshop.ActiveRobot : benchRobot;
            if (IsOpen && session == workshop && robot == current && nextStep.text == step
                && (robot == null || !robot.IsOnDriveStand)) return;
            if (!IsOpen || robot != current)
            {
                page = level = 0;
                shade.transform.SetAsLastSibling();
                shade.SetActive(true);
                paper.SetAsLastSibling();
                gameObject.SetActive(true);
                OnRectTransformDimensionsChange();
                strip.gameObject.SetActive(false);
            }
            else if (step != nextStep.text) level = 0;
            session = workshop;
            robot = current;
            order = session != null ? session.ActiveOrder ?? session.OfferedOrder : null;
            nextStep.text = step;
            DrawPage();
        }

        void DrawPage()
        {
            close.text = RepairHUD.ShowControlHints ? "Tab    Закрыть" : "Закрыть";
            purpose.text = session == null ? "Учебный верстак" : session.IsIntroductionPending ? "Цель смены   /   Вернуть мастерскую к работе"
                : "Цель смены   /   Помочь клиентам на побережье";
            for (int i = 0; i < tabs.Length; ++i) tabs[i].color = i == page ? Amber : Muted;
            selection.anchoredPosition = new Vector2(Margin + 184 * page, -126);
            row = 0;
            cleaning.gameObject.SetActive(false);
            hintOption.transform.parent.gameObject.SetActive(page == 3);
            ask.transform.parent.gameObject.SetActive(page == 0 && robot != null);
            source.text = status.text = advice.text = "";
            observations.rectTransform.sizeDelta = new Vector2(Width, page == 0 ? 168 : 340);
            request.lineSpacing = page == 2 ? 1f : 1.15f;
            if (session == null && (page == 1 || page == 2))
            {
                category.text = "УЧЕБНЫЙ ВЕРСТАК";
                heading.text = "Без приёма заказов";
                request.text = factsHeading.text = observations.text = "";
            }
            else switch (page)
            {
                case 0: ShowOrder(); break;
                case 1: ShowQueue(); break;
                case 2: ShowHistory(); break;
                case 3: ShowReference(); break;
            }
            advicePanel.gameObject.SetActive(source.text.Length > 0);
            for (int i = row; i < tasks.Length; i++) tasks[i].gameObject.SetActive(false);
        }

        void ShowOrder()
        {
            bool intro = session != null && session.IsIntroductionPending;
            category.text = session == null ? "ПРАКТИКА" : intro ? "ВНУТРЕННИЙ ЗАКАЗ   /   C-07" : "ПРИЁМ   /   " + order?.OrderId;
            status.text = robot != null ? "В РАБОТЕ" : session == null || session.VisitorRobot == null ? "ЗАЯВКА"
                : session.Window != null && session.Window.IsBusy ? "В ПУТИ" : "НА ЛЕНТЕ";
            heading.text = order != null ? order.ClientName : session == null ? "Проверка руки" : "Приём";
            string complaint = order != null ? order.Symptom : session == null ? "Осмотрите механизм и проверьте его работу." : "Заявок пока нет";
            if (intro)
            {
                int header = complaint.IndexOf("\n\n", System.StringComparison.Ordinal);
                if (header >= 0) complaint = complaint.Substring(header + 2).Replace("\n\n", " ");
            }
            else if (order != null && !string.IsNullOrEmpty(order.PersonalRemark))
                complaint += "\n" + order.PersonalRemark;
            request.text = complaint;
            factsHeading.text = "НАБЛЮДЕНИЯ";
            observations.text = RepairHUD.ObservationsFor(robot, order);
            if (robot == null)
            {
                source.text = "ОКНО ПРИЁМА";
                advice.text = intro ? "Пока Борис не отвечает, приём закрыт. Мира ждёт на складе."
                    : "Вызовите клиента у окна. Когда лента остановится, примите заказ по карточке.";
                return;
            }
            DrawAdvice();
            top = 245 + Mathf.Ceil(request.preferredHeight) + 18;
            bool showCleaning = order != null && order.RequiresCleaning && !robot.HasSpoken;
            cleaning.gameObject.SetActive(showCleaning);
            if (showCleaning)
            {
                Place(cleaning, Margin, top, Width, 58);
                float amount = RepairHUD.CleaningAmount(robot);
                fill.anchorMax = new Vector2(amount, 1f);
                percentage.text = Mathf.RoundToInt(amount * 100f) + "%";
                var remaining = System.Array.Find(robot.DirtPatches, p => p != null && !p.IsClean);
                percentage.color = remaining == null ? Mint : Ink;
                surface.text = remaining == null ? "Все поверхности чистые"
                    : remaining.RequiresOpenCover && robot.Cover.IsInstalled ? "Под крышкой ещё пыль" : remaining.DisplayName;
                top += 66;
            }
            if (robot.IsIntroduction && robot.HasSpoken)
            {
                foreach (var m in robot.GetComponentsInChildren<BorisMount>(true))
                    Task(m.Label + (m.Seated && !m.Welded ? $" · {Mathf.RoundToInt(m.Progress * 100f)}%" : ""), m.Welded);
                Task("Проверить ход", robot.Leaving);
            }
            else
            {
                bool passed = robot.TestResult == RobotTestResult.Passed;
                if (order != null && order.IndependentDiagnosis)
                    Task("Найти неисправность", passed || robot.DriveFaultFound || robot.JointFaultFound);
                var drive = robot.InstalledDrive;
                if (drive != null && !drive.WasInitiallyInstalled)
                    Task("Заменить привод", RobotRepair.FullyTightened(drive));
                if (robot.JointFaultFound && robot.SolderJoint != null)
                    Task("Восстановить контакт", robot.SolderJoint.IsRepaired);
                bool reassembled = passed || robot.JointFaultFound || drive != null && !drive.WasInitiallyInstalled;
                if (row < tasks.Length - 1 && (reassembled || !robot.Cover.IsInstalled))
                    Task("Собрать корпус", robot.Cover.IsInstalled && RobotRepair.FullyTightened(robot.Cover)
                        && drive != null && RobotRepair.FullyTightened(drive) && robot.Connector.IsConnected);
                Task("Итоговая проверка руки", passed);
            }
        }

        void RequestAdvice()
        {
            level = (level + 1) % 4;
            WorkshopAudio.Play(WorkshopSound.Hint, .12f);
            DrawAdvice();
        }

        void DrawAdvice()
        {
            bool boris = session != null && session.Companion != null;
            source.text = boris ? "СОВЕТ БОРИСА" : "ТЕХНИЧЕСКАЯ ДОКУМЕНТАЦИЯ";
            advice.text = level == 0 ? (boris
                ? "«Я у стойки. Если хочешь, обсудим, что у тебя на столе»."
                : "Можно запросить наблюдение, затем способ проверки. Для готового решения понадобится отдельный запрос.")
                : RepairHUD.AdviceFor(robot, session, level);
            ask.text = level switch
            {
                0 => boris ? "Борис, что ты заметил?" : "На что обратить внимание?",
                1 => "Как это проверить?",
                2 => "Что конкретно сделать?",
                _ => "Скрыть совет"
            };
        }

        void ShowQueue()
        {
            bool waiting = session.IsIntroductionPending;
            var pending = waiting && session.Orders.Count > 0 ? session.Orders[0]
                : session.ActiveOrder == null ? session.OfferedOrder : null;
            category.text = waiting ? "ПРИЁМ ЗАКРЫТ" : session.ActiveOrder != null ? "ЗАКАЗ В РАБОТЕ" : "ПРИЁМ ОТКРЫТ";
            heading.text = pending != null ? pending.ClientName : "Нет новых заявок";
            request.text = pending != null ? pending.Symptom + "\n\n" + pending.PersonalRemark : "Новые обращения появятся после выдачи заказа.";
            factsHeading.text = pending != null ? $"ЗАЯВКА    /    {pending.OrderId}     ·     {pending.Reward} ед." : "ВЕРСТАК";
            observations.text = pending != null ? pending.Requirements : "Закончите текущий ремонт и верните робота.";
            if (pending == null) return;
            source.text = waiting ? "В ОЧЕРЕДИ" : session.VisitorRobot != null ? "ВЫЗОВ ПРИНЯТ" : "ДОСТУПНА";
            advice.text = waiting ? "Борис откроет приём, когда сможет вернуться к стойке."
                : session.VisitorRobot != null ? "После остановки ленты прочтите карточку у окна."
                : "Вызвать клиента можно у окна приёма.";
        }

        void ShowHistory()
        {
            category.text = "ЗАКРЫТЫЕ ЗАКАЗЫ";
            heading.text = "Оплачено    /    " + session.CompletedOrders;
            request.text = session.Companion != null ? "Борис   ·   Внутренний заказ выполнен\nСвязь и ход восстановлены. Приём открыт.\n" : "";
            factsHeading.text = "ПОСЛЕДНИЙ ВИЗИТ";
            observations.text = session.CompletedOrders > 0 ? "Нет подробной записи об этом визите." : "Пока нет завершённых заказов клиентов.";
            var ids = session.CompletedOrderIds;
            if (ids == null) return;
            for (int i = ids.Length - 1; i >= 0; --i)
            {
                foreach (var previous in session.Orders)
                {
                    if (previous == null || previous.OrderId != ids[i]) continue;
                    request.text += $"{previous.OrderId}    ·    {previous.ClientName}    /    Выполнено\n";
                    if (i == ids.Length - 1) observations.text = previous.ClientName + "\n\n" + previous.Farewell;
                    break;
                }
            }
            request.text = request.text.TrimEnd();
        }

        void ShowReference()
        {
            category.text = "РУКОВОДСТВО МАСТЕРА";
            heading.text = SettingsMenu.ToggleHoldEnabled ? "Два нажатия" : "Удержание";
            request.text = (SettingsMenu.ToggleHoldEnabled ? "Нажмите ЛКМ, чтобы взять предмет. Нажмите ещё раз, чтобы отпустить."
                : "Удерживайте ЛКМ на предмете. Отпустите, когда метки совпадут.")
                + "\n\nПКМ   ·   Повернуть предмет\nКолесо   ·   Приблизить или отдалить\nR   ·   Выровнять\n1   ·   Взять или убрать щётку\nEsc   ·   Отменить действие или выйти";
            factsHeading.text = "У ВЕРСТАКА";
            observations.text = "Очистка   /   Ведите щёткой по пыли. Поворачивайте корпус, чтобы добраться до краёв.\n\n"
                + "Крепёж   /   Работайте до упора. Для сборки нажмите на пустой силуэт и затяните винт.\n\n"
                + "Проверка   /   Треугольник запускает пробу. Снятый привод можно проверить отдельно на стенде.\n\n"
                + "H   ·   Открыть наблюдения и запросить совет\nF1   ·   Показать доступное действие";
            hintOption.text = "Подсказки клавиш    /    " + (RepairHUD.ShowControlHints ? "Включены" : "Выключены");
        }
        void Task(string label, bool done)
        {
            if (row >= tasks.Length) return;
            var text = tasks[row++];
            text.gameObject.SetActive(true);
            Place(text.rectTransform, Margin, top, Width, 23);
            text.text = (done ? "✓  " : "–  ") + label;
            text.color = done ? Mint : Ink;
            text.fontSize = 16;
            text.fontStyle = done ? FontStyle.Normal : FontStyle.Bold;
            top += 25;
        }
    }
}
