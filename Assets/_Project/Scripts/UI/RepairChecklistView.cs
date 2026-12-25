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
        static readonly Color Muted = new Color32(83, 87, 77, 255);
        static readonly Color BodyInk = new Color32(52, 59, 54, 255);
        static readonly Color Amber = WorkshopTablet.Accent;
        static readonly Color Rule = new(.11f, .24f, .21f, .55f);
        const float Margin = 54, Width = 430, Right = 550;
        const float ContentLeft = 12, ContentRight = 508;
        const float ScreenWidth = 1056, ScreenHeight = 600;
        const float NoticeSeconds = 1.7f, FadeSeconds = .3f;
        RectTransform paper, canvas, content, scrollTrack;
        ScrollRect pageScroll;
        CanvasGroup strip;
        Text orderName, request, observations, factsHeading, status, category, advice, source;
        Text hintOption, close, ask, notesButton;
        bool readingNotes;
        string journalGoal;
        Text purpose;
        readonly Text[] tabs = new Text[4];
        RectTransform selection, stamp, portrait, columnRule;
        Text priorityTask;
        readonly Text[] controlNames = new Text[7], controlKeys = new Text[7];
        GameObject shade;
        RobotRepair robot;
        WorkshopSession session;
        OrderDefinition order;
        int row, page, level;
        bool lastHints, lastToggle;
        int lastScale;
        float top, orderBodyStart, changedAt;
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
            WorkshopTablet.Mount(paper, reinforceText: false);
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
                tabs[i].fontSize = 25;
            }
            selection = Line(42, 138, 231, 7, Amber);
            columnRule = Line(528, 164, 2, 332, Rule);
            var viewport = Line(42, 154, 958, 352, Color.clear);
            viewport.name = "JournalScroll";
            viewport.GetComponent<Image>().raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            pageScroll = viewport.gameObject.AddComponent<ScrollRect>();
            pageScroll.horizontal = false;
            pageScroll.vertical = true;
            pageScroll.movementType = ScrollRect.MovementType.Clamped;
            pageScroll.scrollSensitivity = 32;
            content = new GameObject("JournalContent", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(958, 352);
            pageScroll.content = content;
            pageScroll.viewport = viewport;
            scrollTrack = Line(1005, 164, 4, 332, Rule);
            scrollTrack.name = "ScrollTrack";
            var scrollHandle = Line(1001, 164, 12, 72, Amber);
            scrollHandle.name = "ScrollHandle";
            scrollHandle.SetParent(scrollTrack, false);
            var scrollbar = scrollTrack.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = scrollHandle;
            scrollbar.targetGraphic = scrollHandle.GetComponent<Image>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            pageScroll.verticalScrollbar = scrollbar;
            scrollHandle.GetComponent<Image>().raycastTarget = true;
            scrollHandle.offsetMin = new Vector2(-1, 0);
            scrollHandle.offsetMax = new Vector2(1, 0);
            scrollHandle.GetComponent<Image>().color = Muted;
            category = Label(content, "JournalCategory", 17, Muted, true);
            portrait = WorkshopTablet.Portrait(content);
            stamp = Line(0, 0, 206, 48, Color.clear);
            stamp.SetParent(content, false);

            status = Label(stamp, "JournalStatus", 17, Muted, false, 0, 0, 206, 48);
            status.alignment = TextAnchor.MiddleCenter;
            heading.transform.SetParent(content, false);
            Place(heading.rectTransform, ContentLeft, 40, Width, 55);
            heading.color = Ink;
            heading.fontSize = 40;
            heading.fontStyle = FontStyle.Bold;
            request = Label(content, "JournalRequest", 20, BodyInk, false);
            for (int i = 0; i < controlNames.Length; i++)
            {
                controlNames[i] = Label(content, "ControlAction" + i, 20, BodyInk, false);
                controlKeys[i] = Label(content, "ControlKey" + i, 18, Mint, true);
                controlKeys[i].alignment = TextAnchor.MiddleRight;
            }
            cleaning.SetParent(content, false);
            foreach (var task in tasks) task.transform.SetParent(content, false);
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
            Place(footer, Margin, 514, Width, 67);
            var rule = footer.Find("Rule").GetComponent<Image>();
            Place(rule.rectTransform, 0, 0, Width, 1);
            rule.color = Rule;
            footer.Find("Label").gameObject.SetActive(false);
            Place(nextStep.rectTransform, 0, 5, Width, 56);
            nextStep.alignment = TextAnchor.MiddleLeft;
            nextStep.fontSize = 22;
            nextStep.color = Muted;
            nextStep.fontStyle = FontStyle.Normal;
            factsHeading = Label(content, "JournalFactsHeading", 30, Ink, true);
            observations = Label(content, "JournalObservations", 23, BodyInk, false);
            source = Label(content, "JournalSource", 17, Muted, true);
            advice = Label(content, "JournalAdvice", 21, Ink, false);
            ask = Button("JournalAsk", Right, 520, Width, 56, RequestAdvice);
            notesButton = Button("JournalNotes", Margin, 520, Width, 56, () =>
            {
                readingNotes = !readingNotes;
                DrawPage();
                pageScroll.verticalNormalizedPosition = 1;
            });
            notesButton.color = Muted;
            notesButton.fontStyle = FontStyle.Normal;
            ask.fontSize = 22;
            ask.fontStyle = FontStyle.Normal;
            ask.color = Ink;
            WorkshopTablet.ButtonFrame(ask.GetComponentInParent<Button>(true));
            hintOption = Button("JournalHints", Right, 520, Width, 56, () =>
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

        internal void Read(WorkshopSession workshop, string step, RobotRepair benchRobot = null, string benchAction = null)
        {
            string instruction = benchAction ?? (guide.gameObject.activeSelf ? action.text
                : IsOpen && journalGoal == step ? nextStep.text : step);
            HideGuide();
            var current = workshop != null ? workshop.ActiveRobot : benchRobot;
            if (IsOpen && session == workshop && robot == current && journalGoal == step && nextStep.text == instruction
                && lastHints == RepairHUD.ShowControlHints && lastToggle == SettingsMenu.ToggleHoldEnabled
                && lastScale == GameplaySettings.UiScale
                && (robot == null || !robot.IsOnDriveStand)) return;
            if (!IsOpen || robot != current)
            {
                page = level = 0;
                readingNotes = false;
                lastPage = -1;
                shade.transform.SetAsLastSibling();
                shade.SetActive(true);
                paper.SetAsLastSibling();
                gameObject.SetActive(true);
                strip.gameObject.SetActive(false);
            }
            else if (step != journalGoal) level = 0;
            session = workshop;
            robot = current;
            order = session != null ? session.ActiveOrder ?? session.OfferedOrder : null;
            journalGoal = step;
            nextStep.text = string.IsNullOrEmpty(instruction) ? step : instruction;
            DrawPage();
        }

        void DrawPage()
        {
            int previousPage = lastPage;
            foreach (var label in new[] { category, heading, request, factsHeading, observations, advice })
                label.gameObject.SetActive(true);
            Place(pageScroll.viewport, 42, 154, 958, 352);
            Place(scrollTrack, 1005, 164, 4, 332);
            lastHints = RepairHUD.ShowControlHints;
            lastToggle = SettingsMenu.ToggleHoldEnabled;
            lastScale = GameplaySettings.UiScale;
            close.text = lastHints ? "Tab   Закрыть" : "Закрыть";
            purpose.text = session == null ? "Учебный верстак"
                : page == 0 && session.ActiveOrder != null && !session.IsIntroductionPending
                    ? session.PaymentDue > 0 ? $"К выплате {session.NetReward} ед.  /  Вычет {session.PaymentDue}"
                        : $"К выплате {session.NetReward} ед."
                    : "";
            for (int i = 0; i < tabs.Length; ++i)
            {
                tabs[i].color = i == page ? Amber : Muted;
                tabs[i].fontStyle = i == page ? FontStyle.Bold : FontStyle.Normal;
            }
            selection.anchoredPosition = new Vector2(48 + 243 * page, -138);
            bool boris = page == 0 && session != null && session.IsIntroductionPending;
            footer.gameObject.SetActive(page == 0 && !boris);
            portrait.gameObject.SetActive(boris);
            stamp.gameObject.SetActive(page == 0 && robot == null);
            Place(stamp, 234, 2, 188, 43);
            Place(portrait, 278, 45, 136, 108);
            Place(category.rectTransform, ContentLeft, 5, 212, 25);
            Place(heading.rectTransform, ContentLeft, 40, boris ? 255 : Width, 55);
            Place(request.rectTransform, ContentLeft, boris ? 160 : 105, Width, 1);
            row = 0;
            priorityTask = null;
            cleaning.gameObject.SetActive(false);
            hintOption.transform.parent.gameObject.SetActive(page == 3);
            ask.transform.parent.gameObject.SetActive(page == 0 && robot != null);
            source.text = status.text = advice.text = "";
            request.lineSpacing = page == 2 ? 1f : 1.04f;
            request.fontSize = boris ? 23 : page == 2 ? 20 : 21;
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
            columnRule.gameObject.SetActive(page != 1 && (page != 2 || !string.IsNullOrEmpty(observations.text)));
            foreach (var label in controlNames) label.gameObject.SetActive(page == 3 && label.text.Length > 0);
            foreach (var label in controlKeys) label.gameObject.SetActive(page == 3 && label.text.Length > 0);
            if (page == 0) LayoutOrder();
            else LayoutContent(boris);
            notesButton.transform.parent.gameObject.SetActive(page == 0);
            for (int i = row; i < tasks.Length; i++) tasks[i].gameObject.SetActive(false);
            if (previousPage != page) pageScroll.verticalNormalizedPosition = 1;
            lastPage = page;
        }

        int lastPage = -1;

        void LayoutContent(bool boris)
        {
            heading.fontSize = boris ? 41 : 36;
            category.fontSize = 17;
            factsHeading.fontSize = 24;
            observations.fontSize = page == 3 ? 21 : 23;
            advice.fontSize = 21;
            foreach (var label in new[] { heading, category, request, factsHeading, observations, source, advice })
                label.verticalOverflow = VerticalWrapMode.Overflow;
            float headerHeight = Mathf.Max(55, Mathf.Ceil(heading.preferredHeight) + 4);
            Place(heading.rectTransform, ContentLeft, 40, boris ? 255 : Width, headerHeight);
            float requestY = Mathf.Max(boris ? 160 : 105, 40 + headerHeight + 10);
            if (priorityTask != null)
            {
                priorityTask.fontSize = 25;
                float size = Mathf.Max(36, Mathf.Ceil(priorityTask.preferredHeight) + 6);
                Place(priorityTask.rectTransform, ContentLeft, requestY, Width, size);
                requestY += size + 8;
            }
            if (page == 1) request.rectTransform.sizeDelta = new Vector2(796, 1);
            float requestHeight = Mathf.Max(32, Mathf.Ceil(request.preferredHeight) + 4);
            Place(request.rectTransform, ContentLeft, requestY, page == 1 ? 796 : Width, requestHeight);
            float leftEnd = requestY + requestHeight + 16;
            if (page == 3)
            {
                for (int i = 0; i < controlNames.Length && controlNames[i].gameObject.activeSelf; i++)
                {
                    Place(controlNames[i].rectTransform, ContentLeft, leftEnd, Width - 98, 30);
                    Place(controlKeys[i].rectTransform, ContentLeft + Width - 96, leftEnd, 96, 30);
                    leftEnd += 32;
                }
            }
            if (page == 0 && robot != null)
            {
                float shift = leftEnd - orderBodyStart;
                if (Mathf.Abs(shift) > .1f)
                {
                    if (cleaning.gameObject.activeSelf)
                        cleaning.anchoredPosition += Vector2.down * shift;
                    for (int i = 0; i < row; i++)
                        if (tasks[i] != priorityTask) tasks[i].rectTransform.anchoredPosition += Vector2.down * shift;
                    top += shift;
                    orderBodyStart = leftEnd;
                }
                leftEnd = top;
            }
            float rightX = page == 1 ? ContentLeft : ContentRight;
            float rightWidth = page == 1 ? 796 : Width;
            float rightY = page == 1 ? leftEnd + 4 : 12;
            foreach (var label in new[] { factsHeading, observations, source, advice })
                label.rectTransform.sizeDelta = new Vector2(rightWidth, 1);
            float factsHeight = Mathf.Max(42, Mathf.Ceil(factsHeading.preferredHeight) + 4);
            Place(factsHeading.rectTransform, rightX, rightY, rightWidth, factsHeight);
            rightY += factsHeight + 12;
            float observationHeight = Mathf.Max(35, Mathf.Ceil(observations.preferredHeight) + 4);
            Place(observations.rectTransform, rightX, rightY, rightWidth, observationHeight);
            rightY += observationHeight + 20;
            source.gameObject.SetActive(!string.IsNullOrEmpty(source.text));
            advice.gameObject.SetActive(!string.IsNullOrEmpty(advice.text));
            if (source.gameObject.activeSelf)
            {
                Place(source.rectTransform, rightX, rightY, rightWidth, 25);
                rightY += 30;
            }
            if (advice.gameObject.activeSelf)
            {
                float adviceHeight = Mathf.Max(35, Mathf.Ceil(advice.preferredHeight) + 4);
                Place(advice.rectTransform, rightX, rightY, rightWidth, adviceHeight);
                rightY += adviceHeight + 12;
            }
            float visibleHeight = page == 1 || page == 2 ? 418 : 352;
            pageScroll.viewport.sizeDelta = new Vector2(958, visibleHeight);
            scrollTrack.sizeDelta = new Vector2(4, visibleHeight - 20);
            content.sizeDelta = new Vector2(958, Mathf.Max(visibleHeight, Mathf.Max(leftEnd, rightY) + 12));
            scrollTrack.gameObject.SetActive(content.sizeDelta.y > visibleHeight + 1);
        }

        void LayoutOrder()
        {
            columnRule.gameObject.SetActive(false);
            footer.gameObject.SetActive(!string.IsNullOrEmpty(nextStep.text));
            Place(footer, Margin, 154, 938, 96);
            var caption = footer.Find("Label").GetComponent<Text>();
            caption.gameObject.SetActive(true);
            caption.text = "СЕЙЧАС";
            caption.color = Amber;
            caption.fontSize = 16;
            Place(caption.rectTransform, 0, 5, 930, 24);
            Place(nextStep.rectTransform, 0, 29, 930, 64);
            nextStep.color = Ink;
            nextStep.fontStyle = FontStyle.Bold;
            FitText(nextStep, 32);

            float start = footer.gameObject.activeSelf ? 256 : 154;
            float height = 506 - start;
            Place(pageScroll.viewport, 42, start, 958, height);
            Place(scrollTrack, 1005, start + 5, 4, height - 10);
            notesButton.text = readingNotes ? "Вернуться к заказу" : "Наблюдения";
            float y = 8;
            void Entry(Text label, bool visible, float width = 905)
            {
                label.gameObject.SetActive(visible && !string.IsNullOrEmpty(label.text));
                if (!label.gameObject.activeSelf) return;
                label.rectTransform.sizeDelta = new Vector2(width, 1);
                float h = Mathf.Ceil(label.preferredHeight) + 6;
                Place(label.rectTransform, ContentLeft, y, width, h);
                y += h + 5;
            }
            portrait.gameObject.SetActive(false);
            stamp.gameObject.SetActive(!readingNotes && robot == null);
            Place(stamp, 660, 0, 220, 40);
            Entry(category, !readingNotes);
            heading.fontSize = 26;
            Entry(heading, !readingNotes);
            Entry(request, !readingNotes, 840);
            bool showCleaning = !readingNotes && robot != null && order != null && order.RequiresCleaning && !robot.HasSpoken;
            cleaning.gameObject.SetActive(showCleaning);
            if (showCleaning)
            {
                Place(cleaning, ContentLeft, y, Width, 34);
                y += 42;
            }
            for (int i = 0; i < row; i++)
            {
                tasks[i].fontSize = 18;
                tasks[i].fontStyle = FontStyle.Normal;
                Entry(tasks[i], !readingNotes && tasks[i].text != nextStep.text);
            }
            Entry(factsHeading, readingNotes);
            Entry(observations, readingNotes);
            Entry(source, !string.IsNullOrEmpty(advice.text));
            Entry(advice, true);
            content.sizeDelta = new Vector2(958, Mathf.Max(height, y + 8));
            scrollTrack.gameObject.SetActive(content.sizeDelta.y > height + 1);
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
                advice.text = intro ? "Приём закрыт." : "Карточка у окна приёма.";
                return;
            }
            DrawAdvice();
            top = -request.rectTransform.anchoredPosition.y + Mathf.Ceil(request.preferredHeight) + 16;
            orderBodyStart = top;
            bool showCleaning = order != null && order.RequiresCleaning && !robot.HasSpoken;
            cleaning.gameObject.SetActive(showCleaning);
            if (showCleaning)
            {
                Place(cleaning, ContentLeft, top, Width, 34);
                float amount = RepairHUD.CleaningAmount(robot);
                fill.anchorMax = new Vector2(amount, 1f);
                percentage.text = Mathf.RoundToInt(amount * 100f) + "%";
                bool clean = robot.CheckCleaning(out _);
                percentage.gameObject.SetActive(!clean);
                cleaning.Find("Track").gameObject.SetActive(!clean);
                cleaning.Find("Label").gameObject.SetActive(!clean);
                surface.alignment = TextAnchor.MiddleLeft;
                Place(surface.rectTransform, clean ? 0 : 100, 0, clean ? Width : Width - 170, 25);
                surface.color = clean ? Mint : Muted;
                surface.text = clean ? "✓  Очистка завершена"
                    : robot.ShelfDirt && !robot.Cover.IsInstalled ? GoalFor(robot, order, false)
                    : robot.Cover.IsInstalled && !System.Array.Exists(robot.DirtPatches, p => !p.RequiresOpenCover && !p.IsClean)
                        ? "Все видимые поверхности чистые" : "Осталась пыль";
                top += clean ? 29 : 46;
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
            readingNotes = level > 0;
            DrawPage();
            pageScroll.verticalNormalizedPosition = level > 0 ? 0 : 1;
        }

        void DrawAdvice()
        {
            bool boris = session != null && session.Companion != null;
            source.text = boris ? "СОВЕТ БОРИСА" : "ТЕХДОКУМЕНТАЦИЯ";
            advice.text = level == 0 ? "" : session != null && session.ZhuzhaState != null
                ? ZhuzhaAdvice(session.ZhuzhaState, level) : session != null && session.BobState != null
                ? BobAdvice(session.BobState, level) : RepairHUD.AdviceFor(robot, session, level);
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
            if (session.IsIntroductionPending)
            {
                category.text = "ПРИЁМ ЗАКРЫТ";
                heading.text = "Нет новых заявок";
                request.text = factsHeading.text = observations.text = "";
                return;
            }
            var pending = session.WaitingOrder;
            if (pending == null && session.FirstShiftDemo)
            {
                category.text = "ВЕРСТАК ЗАНЯТ";
                heading.text = "Нет новых заявок";
                request.text = "Жужа — последняя на сегодня.";
                factsHeading.text = observations.text = "";
                return;
            }
            category.text = pending != null ? $"{pending.OrderId}   ·   {pending.Reward} ед." : "ОЧЕРЕДЬ";
            heading.text = pending != null ? pending.ClientName : "Нет новых заявок";
            request.text = pending != null ? pending.Symptom + " " + pending.PersonalRemark : "Новые обращения появятся после выдачи заказа.";
            factsHeading.text = pending != null ? "Что нужно сделать" : "";
            observations.text = pending != null ? pending.RequirementsFor(session.SupportsSpareDrive) : "";
            if (pending == null) return;
            source.text = session.ActiveOrder != null ? "В ОЧЕРЕДИ" : session.VisitorRobot != null ? "ВЫЗОВ ПРИНЯТ" : "ДОСТУПНА";
            advice.text = session.ActiveOrder != null ? "Посетитель ждёт выдачи текущего заказа."
                : session.VisitorRobot != null ? "Карточка доступна у окна после остановки ленты."
                : "Вызвать клиента можно у окна приёма.";
        }

        void ShowHistory()
        {
            category.text = "ЗАКРЫТЫЕ ЗАКАЗЫ";
            heading.text = "Заказов клиентов: " + session.CompletedOrders;
            request.text = session.Companion != null ? "Внутренняя работа · Борис\nСвязь и ход восстановлены. Приём открыт.\n\n" : "";
            factsHeading.text = session.CompletedOrders > 0 ? "Последний визит" : "";
            observations.text = session.CompletedOrders > 0 ? "Нет подробной записи об этом визите." : "";
            var ids = session.CompletedOrderIds;
            if (ids == null) return;
            for (int i = ids.Length - 1; i >= 0; --i)
            {
                foreach (var previous in session.Orders)
                {
                    if (previous == null || previous.OrderId != ids[i]) continue;
                    request.text += $"{previous.OrderId}    ·    {previous.ClientName}\n";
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
            category.text = "УПРАВЛЕНИЕ";
            factsHeading.text = "У верстака";
            hintOption.text = "Подсказки клавиш    /    " + (RepairHUD.ShowControlHints ? "Включены" : "Выключены");
            for (int i = 0; i < controlNames.Length; i++)
                controlNames[i].text = controlKeys[i].text = "";
            void Control(int i, string action, string key)
            {
                controlNames[i].text = action;
                controlKeys[i].text = key;
            }
            if (session != null && (session.ZhuzhaState != null || session.BobState != null))
            {
                bool zhuzha = session.ZhuzhaState != null;
                heading.text = zhuzha ? "Щётки Жужи" : "Поднос Боба";
                request.text = SettingsMenu.ToggleHoldEnabled ? "Нажмите ЛКМ, чтобы взять предмет. Нажмите ещё раз, чтобы отпустить."
                    : "Удерживайте ЛКМ для переноса.";
                Control(0, zhuzha ? "Вращать деталь или камеру" : "Повернуть деталь в руке", "ПКМ");
                Control(1, "Изменить масштаб", "Колесо");
                Control(2, "Отменить или выйти", "Esc");
                if (zhuzha)
                {
                    Control(3, "Выровнять", "R");
                    Control(4, "Взять или убрать щётку", "1");
                    Control(5, "Совет", "F1");
                    if (session.TweezersOnBench) Control(6, "Пинцет", "3");
                    observations.text = "Потяните за ручку в сторону, чтобы перевернуть Жужу. Обратно — за колесо.\n\nТреугольник запускает проверку. Для пробы на песке разложите настил и возьмите банку справа.\n\nНажмите на гнездо, чтобы вернуть винт.";
                }
                else
                {
                    observations.text = "Рычаг меняет наклон опоры. Переложите поднос в руку Боба. Посуду можно взять с полки.\n\nТреугольник запускает пробу. Сравните, как Боб держит поднос под разной нагрузкой.\n\nВинты возвращаются из лотка при нажатии на свободное гнездо. Снятый привод можно закрепить на стенде слева.";
                }
                return;
            }
            heading.text = SettingsMenu.ToggleHoldEnabled ? "Два нажатия" : "Удержание";
            request.text = (SettingsMenu.ToggleHoldEnabled ? "Нажмите ЛКМ, чтобы взять предмет. Нажмите ещё раз, чтобы отпустить."
                : "Удерживайте ЛКМ на предмете. Отпустите, когда метки совпадут.");
            Control(0, "Повернуть предмет", "ПКМ");
            Control(1, "Изменить масштаб", "Колесо");
            Control(2, "Выровнять", "R");
            Control(3, "Взять или убрать щётку", "1");
            Control(4, "Отменить или выйти", "Esc");
            Control(5, "Наблюдения и совет", "H");
            Control(6, "Доступное действие", "F1");
            observations.text = "Очистка   /   Ведите щёткой по пыли. Поверните корпус, чтобы достать до краёв.\n\n"
                + "Крепёж   /   Нажмите на силуэт винта и затяните его до упора.\n\n"
                + "Проверка   /   Треугольник запускает пробу. Для снятого привода есть стенд.";
        }


        void Task(string label, bool done)
        {
            if (row >= tasks.Length) return;
            var text = tasks[row++];
            text.gameObject.SetActive(true);
            int lineHeight = robot.IsIntroduction ? 32 : 23;
            Place(text.rectTransform, ContentLeft, top, Width, lineHeight);
            text.text = (done ? "✓  " : "–  ") + label;
            bool current = !done && priorityTask == null && (session == null || session.OnWorkbench)
                && (order == null || !order.RequiresCleaning || robot.CheckCleaning(out _));
            if (current) priorityTask = text;
            text.color = current ? Amber : done ? Mint : BodyInk;
            text.fontSize = robot.IsIntroduction ? 21 : 18;
            text.fontStyle = current ? FontStyle.Bold : FontStyle.Normal;
            if (current)
            {
                text.text = label;
                footer.gameObject.SetActive(false);
            }
            else top += lineHeight;
        }
    }
}
