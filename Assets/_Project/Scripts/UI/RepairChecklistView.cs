using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // The journal keeps the detailed observations. The corner shows one action.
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

        static readonly Color Ink = WorkshopTablet.Ink;
        static readonly Color Mint = new(.06f, .37f, .29f);
        static readonly Color Muted = WorkshopTablet.Muted;
        static readonly Color Amber = WorkshopTablet.Accent;
        static readonly Color Rule = new(.11f, .24f, .21f, .55f);
        const float Margin = 54, Width = 452, Right = 550;
        const float ScreenWidth = 1056, ScreenHeight = 600;
        const float NoticeSeconds = 1.7f, FadeSeconds = .3f;
        RectTransform paper, canvas;
        CanvasGroup strip;
        Text orderName, request, observations, factsHeading, status, category, advice, source;
        Text hintOption, close, ask;
        Text purpose;
        readonly Text[] tabs = new Text[4];
        RectTransform selection, stamp, portrait;
        GameObject shade;
        RobotRepair robot;
        WorkshopSession session;
        OrderDefinition order;
        int row, page, level;
        bool lastHints, lastToggle;
        int lastScale;
        float top, changedAt;
        public bool IsOpen => gameObject.activeSelf;
        internal bool CloseRequested { get; private set; }

        public static string GoalFor(RobotRepair unit, OrderDefinition order, bool clean)
        {
            if (unit.IsTesting) return unit.IsMira ? "Осмотр плеча…" : "Идёт проверка руки…";
            if (unit.IsOnDriveStand) return unit.ActiveDriveStand.IsTesting
                ? "Стенд проверяет вращение…" : "Привод на стенде";
            if (unit.HasSpoken)
            {
                if (unit.NextMount == null) return "Борис готов к первым шагам";
                if (unit.SeatedLimbs != unit.WeldedLimbs) return "Шов ещё не замкнут";
                return unit.WeldedLimbs == 0 ? "Борис пока не может встать" : "Сборка ещё не закончена";
            }
            if (unit.CanTalk) return "Борис проснулся";
            if (!clean)
            {
                bool outside = System.Array.Exists(unit.DirtPatches, p => !p.RequiresOpenCover && !p.IsClean);
                if (unit.IsMira && !outside)
                    return unit.Cover.IsInstalled ? "Пыль осталась под крышкой"
                        : unit.ShelfDirt && !unit.ShelfDirt.IsClean ? "На нижней полке песок" : "На фильтре осталась пыль";
                if (unit.PlinthDirt && unit.NextBodyDust == unit.PlinthDirt) return "Пыль на панели 07";
                return outside ? "На корпусе пыль" : unit.Cover.IsInstalled ? "Снаружи чисто"
                    : "Внутри корпуса пыль";
            }
            if (unit.TestResult == RobotTestResult.Passed) return "Заказ готов к выдаче";
            var drive = unit.InstalledDrive;
            if (drive == null) return unit.MissingDriveHint ?? "Гнездо привода пусто";
            if (!RobotRepair.FullyTightened(drive))
                return "Привод не закреплён";
            if (unit.Cover.IsInstalled && !RobotRepair.FullyTightened(unit.Cover)) return "Крышка не закреплена";
            if (unit.JointFaultFound && unit.SolderJoint != null && !unit.SolderJoint.IsRepaired)
                return "На дорожке виден разрыв";
            if (unit.DriveFaultFound && drive.WasInitiallyInstalled) return "На стенде привод заедал";
            if (unit.IsIntroduction)
            {
                if (!unit.Connector.IsConnected) return unit.PowerStatus;
                if (unit.LastProbe == ArmProbe.Silent && !unit.SolderJoint.IsRepaired && unit.HasDrivePower)
                    return "Рука не отвечает";
                if (unit.Cover.IsInstalled) return "Крышка на месте";
                if (drive.WasInitiallyInstalled) return unit.PowerStatus;
                if (unit.LastProbe == ArmProbe.Response) return "Рука откликнулась";
                return unit.SolderJoint.IsRepaired ? "Контакт восстановлен" : unit.PowerStatus;
            }
            if (unit.TestResult == RobotTestResult.Faulty) return unit.ArmObservationText;
            if (unit.IsMira && unit.Cover.IsInstalled) return unit.StickerLifted
                ? "Уголок наклейки отошёл" : "Осмотрите чистое плечо";
            if (unit.Cover.IsInstalled) return "Как движется рука?";
            if (!unit.Connector.IsConnected) return "Питание отключено";
            return order != null && order.RequiresCleaning || !drive.WasInitiallyInstalled || unit.JointFaultFound
                ? "Корпус открыт" : "Что мешает движению руки?";
        }

        public void Configure()
        {
            paper = (RectTransform)transform;
            canvas = (RectTransform)paper.parent;
            paper.anchorMin = paper.anchorMax = paper.pivot = Vector2.one * .5f;
            paper.anchoredPosition = Vector2.zero;
            paper.sizeDelta = new Vector2(ScreenWidth, ScreenHeight);
            WorkshopTablet.Mount(paper);
            WorkshopTablet.StatusBar(paper);
            GetComponent<CanvasGroup>().blocksRaycasts = GetComponent<CanvasGroup>().interactable = true;
            var headerRule = transform.Find("HeaderRule").GetComponent<Image>();
            headerRule.color = Ink;
            Place(headerRule.rectTransform, 42, 143, 972, 2);
            var scrim = Line(0, 0, 0, 0, new Color(.018f, .032f, .026f, .57f));
            scrim.SetParent(canvas, false);
            scrim.anchorMin = Vector2.zero;
            scrim.anchorMax = Vector2.one;
            scrim.GetComponent<Image>().raycastTarget = true;
            shade = scrim.gameObject;
            shade.name = "JournalShade";
            purpose = Label(paper, "ShiftGoal", 20, Muted, false, 398, 13, 366, 46);
            purpose.alignment = TextAnchor.MiddleLeft;
            close = Button("CloseJournal", 772, 13, 166, 46, () => CloseRequested = true);
            close.color = Ink;
            string[] pages = { "Заказ", "Заявки", "История", "Справка" };
            for (int i = 0; i < pages.Length; ++i)
            {
                int tab = i;
                tabs[i] = Button("JournalTab" + i, 42 + 243 * i, 76, 243, 63, () => { page = tab; DrawPage(); });
                tabs[i].text = pages[i];
                tabs[i].fontSize = 32;
            }
            selection = Line(42, 138, 231, 7, Amber);
            Line(528, 172, 2, 398, Rule);
            category = Label(paper, "JournalCategory", 17, Muted, true, Margin, 216, Width, 26);
            portrait = WorkshopTablet.Portrait(paper);
            Place(portrait, 315, 166, 160, 126);
            stamp = Line(Margin, 254, 206, 48, Color.clear);
            WorkshopTablet.Outline(stamp);
            stamp.localRotation = Quaternion.Euler(0, 0, 5);
            status = Label(stamp, "JournalStatus", 26, Amber, true, 0, 0, 206, 48);
            status.alignment = TextAnchor.MiddleCenter;
            Place(heading.rectTransform, Margin, 158, Width, 55);
            heading.color = Ink;
            heading.fontSize = 40;
            heading.fontStyle = FontStyle.Bold;
            request = Label(paper, "JournalRequest", 20, Ink, false, Margin, 250, Width, 266);
            var track = cleaning.Find("Track").GetComponent<Image>();
            Place(track.rectTransform, 0, 26, Width, 6);
            track.color = Rule;
            fill.GetComponent<Image>().color = Mint;
            var cleanLabel = cleaning.Find("Label").GetComponent<Text>();
            cleanLabel.color = Ink;
            cleanLabel.fontSize = 18;
            Place(cleanLabel.rectTransform, 0, 0, 98, 25);
            Place(percentage.rectTransform, Width - 64, 0, 64, 25);
            Place(surface.rectTransform, 100, 0, Width - 170, 25);
            surface.fontSize = 16;
            surface.alignment = TextAnchor.MiddleCenter;
            surface.color = Muted;
            Place(footer, Margin, 516, Width, 64);
            var rule = footer.Find("Rule").GetComponent<Image>();
            Place(rule.rectTransform, 0, 0, Width, 1);
            rule.color = Rule;
            footer.Find("Label").gameObject.SetActive(false);
            Place(nextStep.rectTransform, 0, 3, Width, 58);
            nextStep.alignment = TextAnchor.MiddleLeft;
            nextStep.fontSize = 22;
            nextStep.color = Amber;
            nextStep.fontStyle = FontStyle.Bold;
            factsHeading = Label(paper, "JournalFactsHeading", 36, Ink, true, Right, 162, Width, 54);
            observations = Label(paper, "JournalObservations", 25, Ink, false, Right, 226, Width, 140);
            source = Label(paper, "JournalSource", 18, Muted, true, Right, 378, Width, 29);
            advice = Label(paper, "JournalAdvice", 20, Ink, false, Right, 405, Width, 94);
            ask = Button("JournalAsk", Right, 506, Width, 64, RequestAdvice);
            ask.fontSize = 27;
            WorkshopTablet.ButtonFrame(ask.GetComponentInParent<Button>(true));
            hintOption = Button("JournalHints", Right, 506, Width, 64, () =>
            {
                RepairHUD.ShowControlHints = !RepairHUD.ShowControlHints;
                DrawPage();
            });
            WorkshopTablet.ButtonFrame(hintOption.GetComponentInParent<Button>(true));

            var root = new GameObject("AcceptedOrder", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            root.transform.SetParent(canvas, false);
            strip = root.GetComponent<CanvasGroup>();
            strip.blocksRaycasts = strip.interactable = false;
            var background = root.GetComponent<Image>();
            background.raycastTarget = false;
            background.color = new Color(.035f, .09f, .105f, .93f);
            orderName = Label(background.rectTransform, "OrderName", 21, new(.99f, .96f, .84f), true);
            orderName.alignment = TextAnchor.MiddleCenter;
            BuildGuide();
            Hide();
        }

        RectTransform guide, meter, track, focus;
        Text stage, action, keys, counter;
        readonly Text[] lines = new Text[7];
        readonly float[] markedAt = new float[7];
        string[] lastList;
        int previousMask;
        float displayedFraction;
        static readonly Color Pencil = new(.08f,.09f,.07f);
        static readonly Color Teal = new(.04f,.28f,.22f);

        RectTransform Strip(string name, Color tint, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(guide, false);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = false;
            image.color = tint;
            Place(rect,x,y,w,h);
            return rect;
        }

        void BuildGuide()
        {
            guide = new GameObject("RepairGuide", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            guide.SetParent(canvas, false);
            guide.anchorMin = guide.anchorMax = guide.pivot = Vector2.one;
            var bg = guide.GetComponent<Image>();
            bg.color = new Color(.96f,.90f,.76f,.99f);
            bg.raycastTarget = false;
            var shadow = guide.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(3,-4);
            shadow.effectColor = new Color(0,0,0,.32f);
            Strip("Bookmark",new Color(.82f,.34f,.15f),16,-3,9,29);
            Strip("Rule",new Color(.34f,.30f,.24f,.35f),14,36,240,1);
            stage = Label(guide,"Stage",18,Pencil,true,34,8,171,24);
            counter = Label(guide,"Count",16,Teal,true,196,8,57,24);
            counter.alignment = TextAnchor.MiddleRight;
            focus = Strip("Highlight",new Color(1,.67f,.18f,.60f),9,42,250,24);
            for (int i=0;i<lines.Length;i++)
                lines[i] = Label(guide,"Item"+i,16,Pencil,false,16,44+24*i,238,23);
            track = Strip("Track",new Color(.33f,.29f,.22f,.19f),15,0,238,4);
            meter = Strip("Progress",Teal,15,0,0,4);
            action = Label(guide,"Action",16,Pencil,true,15,0,238,80);
            keys = Label(guide,"Keys",14,Teal,true,15,0,238,21);
            keys.resizeTextForBestFit = stage.resizeTextForBestFit = true;
            keys.resizeTextMinSize = stage.resizeTextMinSize = 12;
            keys.resizeTextMaxSize = 14;
            stage.resizeTextMaxSize = 18;
        }

        internal void Guide(string title, string task, float fraction, string shortcuts,
            string[] items = null, int completed = 0)
        {
            bool resume = guide.gameObject.activeSelf && items != null && items == lastList;
            guide.gameObject.SetActive(true);
            guide.anchoredPosition = new Vector2(-18,-18);
            stage.text = title;
            int n = items?.Length ?? 0;
            stage.rectTransform.sizeDelta = new Vector2(n>0 ? 171 : 218,24);
            int done = 0, active = -1;
            for (int i=0;i<lines.Length;i++)
            {
                var line = lines[i];
                line.gameObject.SetActive(i<n);
                if (i>=n) continue;
                bool finished = (completed & (1<<i)) != 0;
                if (!resume || !finished) markedAt[i] = -1;
                else if ((previousMask & (1<<i)) == 0) markedAt[i] = Time.time;
                float phase = Mathf.Clamp01((Time.time-markedAt[i])/.38f);
                line.rectTransform.localScale = Vector3.one * (1 + .055f*Mathf.Sin(phase*Mathf.PI));
                if (finished) done++;
                else if (active<0) active=i;
                line.text = (finished ? "✓  " : active==i ? "›   " : "·   ") + items[i];
                line.fontStyle = active==i ? FontStyle.Bold : FontStyle.Normal;
                line.color = finished ? Teal : active==i ? Pencil : new Color(.22f,.20f,.17f);
            }
            focus.gameObject.SetActive(active>=0);
            focus.anchoredPosition = new Vector2(9,-42-24*active);
            counter.text = n>0 ? $"{done}/{n}" : "";
            float y = n>0 ? 47+24*n : 42;
            track.anchoredPosition = new Vector2(15,-y);
            lastList = items;
            previousMask = completed;
            displayedFraction = resume ? Mathf.MoveTowards(displayedFraction,fraction,Time.deltaTime*1.6f) : fraction;
            Place(meter,15,y,238*Mathf.Clamp01(displayedFraction),4);
            guide.localScale = Vector3.one * Mathf.Min(1,canvas.rect.height/590f);
            if (n>0 && done==n)
            {
                float t = Mathf.Clamp01((Time.time-markedAt[n-1])/.65f);
                guide.anchoredPosition += Vector2.up * (5*Mathf.Sin(t*Mathf.PI));
                stage.color = Teal;
            }
            else stage.color = Pencil;
            y+=11;
            action.text = task;
            float h = string.IsNullOrEmpty(task) ? 0 : Mathf.Ceil(action.preferredHeight)+3;
            Place(action.rectTransform,15,y,238,h);
            y+=h;
            keys.text = shortcuts.Trim();
            keys.rectTransform.anchoredPosition = new Vector2(15,-y);
            guide.sizeDelta = new Vector2(268,y+(keys.text.Length>0 ? 29 : 9));
        }

        internal void HideGuide() => guide.gameObject.SetActive(false);
        internal bool OverGuide(Vector2 pointer) => guide && guide.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(guide,pointer);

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
            colors.normalColor = Color.clear;
            colors.highlightedColor = colors.selectedColor = new Color(.9f, .52f, .14f, .14f);
            colors.pressedColor = new Color(.88f, .45f, .08f, .25f);
            control.colors = colors;
            control.onClick.AddListener(action);
            rect.gameObject.AddComponent<UiSoundFeedback>();
            var text = Label(rect, name + "Text", 20, Amber, true, 0, 0, w, h);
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
            if (guide != null) HideGuide();
            CloseRequested = false;
            gameObject.SetActive(false);
            if (shade != null) shade.SetActive(false);
            if (strip != null) strip.gameObject.SetActive(false);
        }

        internal void ShowAcceptedOrder(string client)
        {
            if (string.IsNullOrEmpty(client)) return;
            changedAt = Time.time;
            orderName.text = client;
            strip.alpha = 1;
            strip.gameObject.SetActive(true);
            float width = Mathf.Ceil(orderName.preferredWidth) + 36;
            Place((RectTransform)strip.transform, 20, 20, width, 46);
            Place(orderName.rectTransform, 0, 0, width, 46);
        }

        internal void FadeAcceptedOrder()
        {
            if (!strip.gameObject.activeSelf) return;
            strip.alpha = 1f - Mathf.SmoothStep(0, 1, (Time.time - changedAt - NoticeSeconds) / FadeSeconds);
            strip.gameObject.SetActive(strip.alpha > 0f);
        }

        internal void Read(WorkshopSession workshop, string step, RobotRepair benchRobot = null)
        {
            HideGuide();
            var current = workshop != null ? workshop.ActiveRobot : benchRobot;
            if (IsOpen && session == workshop && robot == current && nextStep.text == step
                && lastHints == RepairHUD.ShowControlHints && lastToggle == SettingsMenu.ToggleHoldEnabled
                && lastScale == GameplaySettings.UiScale
                && (robot == null || !robot.IsOnDriveStand)) return;
            if (!IsOpen || robot != current)
            {
                page = level = 0;
                shade.transform.SetAsLastSibling();
                shade.SetActive(true);
                paper.SetAsLastSibling();
                gameObject.SetActive(true);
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
            lastHints = RepairHUD.ShowControlHints;
            lastToggle = SettingsMenu.ToggleHoldEnabled;
            lastScale = GameplaySettings.UiScale;
            close.text = lastHints ? "Tab   Закрыть" : "Закрыть";
            purpose.text = session == null ? "Учебный верстак"
                : page == 0 && session.ActiveOrder != null && !session.IsIntroductionPending
                    ? session.PaymentDue > 0 ? $"К выплате {session.NetReward} ед.  /  Вычет {session.PaymentDue}"
                        : $"К выплате {session.NetReward} ед."
                    : "";
            for (int i = 0; i < tabs.Length; ++i) tabs[i].color = i == page ? Amber : Ink;
            selection.anchoredPosition = new Vector2(48 + 243 * page, -138);
            bool boris = page == 0 && session != null && session.IsIntroductionPending;
            footer.gameObject.SetActive(page == 0 && !boris);
            portrait.gameObject.SetActive(boris);
            stamp.gameObject.SetActive(page == 0);
            Place(stamp, boris ? Margin : 296, boris ? 252 : 188, 206, 48);
            Place(heading.rectTransform, Margin, 158, page == 0 ? 239 : Width, 55);
            Place(category.rectTransform, Margin, 216, page == 0 ? 239 : Width, 26);
            Place(request.rectTransform, Margin, boris ? 324 : 250, Width, boris ? 178 : 260);
            row = 0;
            cleaning.gameObject.SetActive(false);
            hintOption.transform.parent.gameObject.SetActive(page == 3);
            ask.transform.parent.gameObject.SetActive(page == 0 && robot != null);
            source.text = status.text = advice.text = "";
            Place(source.rectTransform, Right, 374, Width, 27);
            Place(advice.rectTransform, Right, 405, Width, 162);
            observations.rectTransform.sizeDelta = new Vector2(Width, page <= 1 ? 142 : page == 3 ? 273 : 344);
            request.lineSpacing = page == 2 ? 1f : 1.04f;
            request.fontSize = boris ? 23 : page == 2 ? 19 : 20;
            if (session == null && (page == 1 || page == 2))
            {
                category.text = "УЧЕБНЫЙ ВЕРСТАК";
                heading.text = "Без приёма заказов";
                request.text = factsHeading.text = observations.text = "";
            }
            else if (page <= 1 && session != null && session.Ending != ShiftEnding.None)
            {
                category.text = "МАСТЕРСКАЯ    /    C-07";
                status.text = "СДАНО";
                heading.text = "Первая смена";
                request.text = "Все три заказа выданы.\nМира, Боб и Жужа снова в строю.";
                factsHeading.text = ShiftEpilogue.Activity(session.Ending);
                observations.text = session.RoomGoal;
            }
            else switch (page)
            {
                case 0: ShowOrder(); break;
                case 1: ShowQueue(); break;
                case 2: ShowHistory(); break;
                case 3: ShowReference(); break;
            }
            FitText(heading, boris ? 44 : 39);
            FitText(category, 17);
            FitText(request, request.fontSize);
            FitText(factsHeading, 36);
            FitText(observations, page == 3 ? 20 : 27);
            FitText(advice, 21);
            FitText(nextStep, 22);
            for (int i = row; i < tasks.Length; i++) tasks[i].gameObject.SetActive(false);
        }

        static void FitText(Text label, int size)
        {
            label.fontSize = size;
            while (label.fontSize > 15 && label.preferredHeight > label.rectTransform.rect.height)
                label.fontSize--;
        }

        void ShowOrder()
        {
            bool intro = session != null && session.IsIntroductionPending;
            category.text = session == null ? "ПРАКТИКА" : intro ? "ВНУТРЕННИЙ ЗАКАЗ" : "ПРИЁМ   /   " + order?.OrderId;
            status.text = robot != null ? "В РАБОТЕ" : session == null || session.VisitorRobot == null ? "ЗАЯВКА"
                : session.Window != null && session.Window.IsBusy ? "В ПУТИ" : "НА ЛЕНТЕ";
            heading.text = order != null ? order.ClientName : session == null ? "Проверка руки" : "Приём";
            string complaint = order != null ? order.Symptom : session == null ? "Осмотрите механизм и проверьте его работу." : "Заявок пока нет";
            if (intro) complaint = robot != null && robot.TestResult == RobotTestResult.Passed
                ? robot.HasSpoken ? "Борис на связи." : "Борис проснулся." : "На вызов не отвечает. Не ходит.";
            else if (order != null && !string.IsNullOrEmpty(order.PersonalRemark))
                complaint += "\n" + order.PersonalRemark;
            request.text = complaint;
            factsHeading.text = "Наблюдения";
            var bob = session != null ? session.BobState : null;
            var zhuzha = session != null ? session.ZhuzhaState : null;
            observations.text = zhuzha != null ? ZhuzhaObservation(zhuzha)
                : bob != null ? BobObservation(bob) : RepairHUD.ObservationsFor(robot, order);
            if (robot == null)
            {
                source.text = "ОКНО ПРИЁМА";
                advice.text = intro ? "Приём закрыт. Мира ждёт на складе." : "Карточка у окна приёма.";
                return;
            }
            DrawAdvice();
            top = -request.rectTransform.anchoredPosition.y + Mathf.Ceil(request.preferredHeight) + (intro ? 22 : 10);
            bool showCleaning = order != null && order.RequiresCleaning && !robot.HasSpoken;
            cleaning.gameObject.SetActive(showCleaning);
            if (showCleaning)
            {
                Place(cleaning, Margin, top, Width, 34);
                float amount = RepairHUD.CleaningAmount(robot);
                fill.anchorMax = new Vector2(amount, 1f);
                percentage.text = Mathf.RoundToInt(amount * 100f) + "%";
                bool clean = robot.CheckCleaning(out _);
                percentage.color = clean ? Mint : Ink;
                surface.text = clean ? intro ? "" : "Все поверхности чистые"
                    : robot.ShelfDirt && !robot.Cover.IsInstalled ? GoalFor(robot, order, false)
                    : robot.Cover.IsInstalled && !System.Array.Exists(robot.DirtPatches, p => !p.RequiresOpenCover && !p.IsClean)
                        ? "Все видимые поверхности чистые" : "Осталась пыль";
                top += intro ? 52 : 41;
            }
            if (zhuzha != null)
            {
                var items = ZhuzhaTasks(zhuzha,out int done);
                for (int i = 0; i < items.Length; i++) Task(items[i], i < done);
            }
            else if (bob != null)
            {
                var items = BobTasks(bob, out int done);
                for (int i = 0; i < items.Length; i++) Task(items[i], i < done);
            }
            else if (robot.IsIntroduction && robot.HasSpoken)
            {
                foreach (var m in robot.GetComponentsInChildren<BorisMount>(true))
                    Task(m.Label + (m.Seated && !m.Welded ? $" · {Mathf.RoundToInt(m.Progress * 100f)}%" : ""), m.Welded);
                if (robot.Leaving) Task("Проверка хода", true);
            }
            else if (robot.IsIntroduction)
            {
                var drive = robot.InstalledDrive;
                if (drive != null && !drive.WasInitiallyInstalled && RobotRepair.FullyTightened(drive))
                    Task("Новый привод", true);
                if (robot.TestResult == RobotTestResult.Passed) Task("Проверка руки", true);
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
                Task(robot.IsMira ? "Осмотреть плечо" : "Итоговая проверка руки", passed);
            }
        }

        static readonly string[] cleanerRequest = { "Найти причину полосы", "Проверить уборку" };
        static readonly string[] cleanerSnag = { "Заметить заедание", "Осмотреть привод", "Проверить уборку" };
        static readonly string[] cleanerLine = { "Найти причину полосы", "Освободить вал", "Проверить уборку" };
        static readonly string[] cleanerTool = { "Найти причину полосы", "Получить пинцет", "Освободить вал" };
        static readonly string[] cleanerRebuild = { "Освободить вал", "Собрать щётки", "Проверить уборку" };
        static readonly string[] cleanerTrial = { "Собрать щётки", "Проверить ход", "Проверить уборку" };
        static readonly string[] cleanerDone = { "Собрать щётки", "Чистый след", "Убрать принадлежности" };

        internal static string[] ZhuzhaTasks(ZhuzhaBenchState state,out int done)
        {
            if (state.Finished) { done = state.Ready ? 3 : 2; return cleanerDone; }
            if (state.Fixed && state.Complete && state.Inverted)
            { done = state.CheckedFree ? 2 : 1; return cleanerTrial; }
            if (state.Fixed) { done = state.Complete ? 2 : 1; return cleanerRebuild; }
            if (state.AwaitingTool) { done = 1; return cleanerTool; }
            if (state.LineSeen && state.Left == 3) { done = 1; return cleanerLine; }
            done = state.SawFault ? 1 : 0;
            return state.SawFault ? cleanerSnag : cleanerRequest;
        }

        static string ZhuzhaObservation(ZhuzhaBenchState state)
        {
            if (state.Finished) return "Все три дорожки чистые. " + state.Goal + ".";
            if (state.CheckedFree) return "Вал вращается свободно.";
            if (state.Fixed) return "Последний виток снят с вала.";
            if (state.LineSeen) return "У сальника намотана рыболовная леска.";
            if (state.SawFault) return "Одна щётка заедает при вращении.";
            return state.Right == 3 ? "Правый вал чистый." : "Жужа убирает песок у причалов.";
        }

        string ZhuzhaAdvice(ZhuzhaBenchState state, int level)
        {
            if (state.Finished || state.Fixed && state.Complete) return state.Goal;
            if (state.Fixed) return "Верните снятый диск, затяните винт и защёлкните колпачок. Детали лежат на верстаке.";
            if (state.AwaitingTool) return session.TweezersOrdered ? session.Window.ParcelStatus
                : "Оставьте Жужу на верстаке. Закажите пинцет в магазине терминала и распакуйте коробку у окна.";
            if (state.Left == 3) return state.LineSeen ? "Подцепите голубой конец пинцетом и потяните от вала. Можно перехватить леску."
                : "Рассмотрите вал под снятым диском.";
            return level switch
            {
                1 => "Где остаётся песок после прохода? Сравните следы обеих щёток.",
                2 => "Переверните Жужу. Отключите привод и покрутите каждый диск рукой.",
                _ => "Слева снимите колпачок, выверните винт и поднимите диск. Осмотрите вал у сальника."
            };
        }

        static readonly string[] bobRequest = { "Почему упал обед?", "Устранить неполадку", "Проверить работу Боба" };
        static readonly string[] bobSymptom = { "Проба с обедом", "Осмотреть привод руки", "Проверить работу Боба" };
        static readonly string[] bobRepair = { "Найти причину", "Восстановить привод", "Собрать корпус", "Проверка с обедом" };

        // Opening the vest is not a diagnosis. Only report evidence that the
        // player has seen, including when they went straight to the drive.
        internal static string[] BobTasks(BobBenchState bob, out int done)
        {
            if (bob.Fixed || bob.TestedDrive || bob.Off(BobBenchState.Part.Gear) || bob.GearUsed)
            {
                done = bob.Finished ? 4 : !bob.Fixed ? 1 : bob.Complete ? 3 : 2;
                return bobRepair;
            }
            done = bob.SawFault ? 1 : 0;
            return bob.SawFault ? bobSymptom : bobRequest;
        }

        static string BobObservation(BobBenchState bob)
        {
            if (bob.Finished) return "Поднос поднялся ровно. Обед на месте.";
            if (bob.TestedDrive) return bob.Installed == BobBenchState.GearKind.Worn
                ? "На стенде вал заедает даже без ремня." : "На стенде вал вращается без рывков.";
            if (bob.Off(BobBenchState.Part.Gear)) return "Ось в редукторе свободна.";
            if (bob.Replacement) return "Вместо родного привода выбран сменный ПР-2.";
            if (bob.GearUsed && bob.Fixed) return "В родном приводе новая шестерня.";
            return bob.SawFault ? "При подъёме обеда поднос дёрнулся." : "Боб принёс поднос, чашку и обед.";
        }

        string BobAdvice(BobBenchState bob, int level)
        {
            if (bob.Finished) return bob.table.raised
                ? "Верните посуду и поднос на место. Опустите опору рычагом."
                : "Теперь Боба можно отнести к окну выдачи.";
            if (bob.Fixed) return bob.Complete ? "Поднимите обед. С одной чашкой поднос и раньше держался ровно."
                : "Соберите привод и закройте корпус. Затем повторите пробу с обедом.";
            if (!bob.SawFault && bob.Complete) return level switch
            {
                1 => "Когда Боб уронил обед, поднос был тяжёлым.",
                2 => "Сравните подъём чашки и обеда.",
                _ => "Поднимите опору рычагом. Положите поднос в руку Боба, поставьте чашку и нажмите треугольник. Повторите с обедом."
            };
            if (!bob.Off(BobBenchState.Part.Drive)) return level switch
            {
                1 => "Что мешает руке держать поднос ровно?",
                2 => "Проверьте ПР-2 без ремня на стенде.",
                _ => "Отключите вилку и отведите ролик. Снимите ремень, малый шкив и два винта привода."
            };
            if (!bob.table.onStand) return "Перенесите снятый привод в крепление стенда слева.";
            if (level == 1) return "Проверьте, на каком участке заедает вал.";
            if (level == 2) return "Снимите крышку редуктора и проведите мышью по окружности шестерни.";
            return session.BobSupplyHint;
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
            source.text = boris ? "СОВЕТ БОРИСА" : "ТЕХДОКУМЕНТАЦИЯ";
            Place(source.rectTransform, Right, level == 0 ? 465 : 374, Width, 27);
            Place(advice.rectTransform, Right, 402, Width, 100);
            advice.text = level == 0 ? "" : session != null && session.ZhuzhaState != null
                ? ZhuzhaAdvice(session.ZhuzhaState, level) : session != null && session.BobState != null
                ? BobAdvice(session.BobState, level) : RepairHUD.AdviceFor(robot, session, level);
            FitText(advice, 21);
            ask.text = level switch
            {
                0 => boris ? "Спросить Бориса" : "Куда смотреть?",
                1 => "Как проверить?",
                2 => "Что сделать?",
                _ => "Скрыть совет"
            };
        }

        void ShowQueue()
        {
            bool waiting = session.IsIntroductionPending;
            var pending = waiting && session.Orders.Count > 0 ? session.Orders[0] : session.WaitingOrder;
            if (pending == null && session.FirstShiftDemo)
            {
                category.text = "ВЕРСТАК ЗАНЯТ";
                heading.text = "Нет новых заявок";
                request.text = "Жужа — последняя на сегодня.";
                factsHeading.text = observations.text = "";
                return;
            }
            category.text = waiting ? "ПРИЁМ ЗАКРЫТ" : session.ActiveOrder != null ? "ВЕРСТАК ЗАНЯТ" : "ПРИЁМ ОТКРЫТ";
            heading.text = pending != null ? pending.ClientName : "Нет новых заявок";
            request.text = pending != null ? pending.Symptom + "\n\n" + pending.PersonalRemark : "Новые обращения появятся после выдачи заказа.";
            factsHeading.text = pending != null ? $"Заявка {pending.OrderId}   ·   {pending.Reward} ед." : "Верстак";
            observations.text = pending != null ? pending.RequirementsFor(session.SupportsSpareDrive) : "Верстак занят текущим заказом.";
            if (pending == null) return;
            source.text = waiting || session.ActiveOrder != null ? "В ОЧЕРЕДИ" : session.VisitorRobot != null ? "ВЫЗОВ ПРИНЯТ" : "ДОСТУПНА";
            advice.text = waiting ? "Борис откроет приём, когда сможет вернуться к стойке."
                : session.ActiveOrder != null ? "Посетитель ждёт выдачи текущего заказа."
                : session.VisitorRobot != null ? "Карточка доступна у окна после остановки ленты."
                : "Вызвать клиента можно у окна приёма.";
        }

        void ShowHistory()
        {
            category.text = "ЗАКРЫТЫЕ ЗАКАЗЫ";
            heading.text = "Оплачено    /    " + session.CompletedOrders;
            request.text = session.Companion != null ? "Борис   ·   Внутренний заказ выполнен\nСвязь и ход восстановлены. Приём открыт.\n" : "";
            factsHeading.text = "Последний визит";
            observations.text = session.CompletedOrders > 0 ? "Нет подробной записи об этом визите." : "Пока нет завершённых заказов клиентов.";
            var ids = session.CompletedOrderIds;
            if (ids == null) return;
            for (int i = ids.Length - 1; i >= 0; --i)
            {
                foreach (var previous in session.Orders)
                {
                    if (previous == null || previous.OrderId != ids[i]) continue;
                    request.text += $"{previous.OrderId}    ·    {previous.ClientName}    /    Выполнено\n";
                    if (i == ids.Length - 1)
                        observations.text = previous.ClientName + "\n\n" + (previous.OrderId == "A-001" && session.MiraServiced
                            ? RobotRepair.MiraThanks(session.MiraStickerKept) : previous.Farewell);
                    break;
                }
            }
            request.text = request.text.TrimEnd();
        }

        void ShowReference()
        {
            category.text = "РУКОВОДСТВО МАСТЕРА";
            factsHeading.text = "У верстака";
            hintOption.text = "Подсказки клавиш    /    " + (RepairHUD.ShowControlHints ? "Включены" : "Выключены");
            if (session != null && session.ZhuzhaState != null)
            {
                heading.text = "Щётки Жужи";
                request.text = "Потяните за ручку в сторону, чтобы перевернуть Жужу. Обратно — за колесо. Треугольник запускает проверку. Для пробы на песке разложите настил и возьмите банку справа.";
                observations.text = (SettingsMenu.ToggleHoldEnabled ? "ЛКМ   ·   Взять и отпустить двумя нажатиями" : "ЛКМ   ·   Взять и перенести")
                    + "\nПКМ   ·   Вращать деталь или камеру\nКолесо   ·   Масштаб       R   ·   Выровнять\n1   ·   Щётка"
                    + (session.TweezersOnBench ? "      3   ·   Пинцет" : "")
                    + "       F1   ·   Совет\nНажмите на гнездо, чтобы вернуть винт.\nEsc   ·   Отменить действие или выйти";
                return;
            }
            if (session != null && session.BobState != null)
            {
                heading.text = "Поднос Боба";
                request.text = "Рычаг меняет наклон опоры. Переложите поднос в руку Боба. Посуду можно взять с полки.\n\n"
                    + "Треугольник запускает пробу. Сравните, как Боб держит поднос под разной нагрузкой.";
                observations.text = (SettingsMenu.ToggleHoldEnabled
                    ? "ЛКМ   ·   Взять и поставить двумя нажатиями"
                    : "ЛКМ   ·   Удерживать для переноса")
                    + "\nПКМ   ·   Повернуть деталь в руке\nКолесо   ·   Масштаб\nEsc   ·   Отменить действие или выйти"
                    + "\n\nВинты возвращаются из лотка при нажатии на свободное гнездо. Снятый привод можно закрепить на стенде слева.";
                return;
            }
            heading.text = SettingsMenu.ToggleHoldEnabled ? "Два нажатия" : "Удержание";
            request.text = (SettingsMenu.ToggleHoldEnabled ? "Нажмите ЛКМ, чтобы взять предмет. Нажмите ещё раз, чтобы отпустить."
                : "Удерживайте ЛКМ на предмете. Отпустите, когда метки совпадут.")
                + "\n\nПКМ   ·   Повернуть предмет\nКолесо   ·   Приблизить или отдалить\nR   ·   Выровнять\n1   ·   Взять или убрать щётку\nEsc   ·   Отменить действие или выйти";
            observations.text = "Очистка   /   Ведите щёткой по пыли. Поверните корпус, чтобы достать до краёв.\n\n"
                + "Крепёж   /   Нажмите на силуэт винта и затяните его до упора.\n\n"
                + "Проверка   /   Треугольник запускает пробу. Для снятого привода есть стенд.\n\n"
                + "H   ·   Наблюдения и совет\nF1   ·   Доступное действие";
        }
        void Task(string label, bool done)
        {
            if (row >= tasks.Length) return;
            var text = tasks[row++];
            text.gameObject.SetActive(true);
            int lineHeight = robot.IsIntroduction ? 32 : 23;
            Place(text.rectTransform, Margin, top, Width, lineHeight);
            text.text = (done ? "✓  " : "–  ") + label;
            text.color = done ? Mint : Ink;
            text.fontSize = robot.IsIntroduction ? 21 : 18;
            text.fontStyle = FontStyle.Bold;
            top += lineHeight;
        }
    }
}
