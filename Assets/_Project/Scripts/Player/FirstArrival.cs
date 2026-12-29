using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class FirstArrival : MonoBehaviour
    {
        [System.Serializable]
        public struct State
        {
            public bool visited, caseOpen, tabletTaken, connected, messageSeen, messageRead;
            public bool packedByHand, photoTaken, leaseTaken, keyTaken, caseCarried, unlocked, casePlaced, buzzPending;
            public bool photoHanging;
            public int isolatedFeeds, suspendedLights;
            public string panelInk, boardInk;
        }

        internal const string MiraLetter = "«Вы вернулись! Когда можно заехать?\nПод крышкой песок. Только бы не задеть\nнаклейку на плече…\n\nБорису привет!»";
        enum Page { None, Mail, Letter, Tablet }
        State state;
        WorkshopSession session;
        PlayerController player;
        InteractionController interaction;
        Collider screen;
        Page page;
        CursorLockMode previousCursor;
        bool previousVisibility;
        AudioSource lift;
        int changedFrame = -1;
        bool inRoom => state.casePlaced;
        float elapsed, opening;
        Quaternion rotation;
        Vector3 eye;
        float fov;
        string notice;
        float noticeUntil;
        bool masterSpeaking;
        internal string SpokenNotice => masterSpeaking && Time.time < noticeUntil ? notice : "";
        bool moved, looked;
        public State Progress => state;
        public bool InPrelude { get; private set; }
        public bool IsPresenting => InPrelude || page != Page.None || handling;
        public bool BlocksInput => IsPresenting || changedFrame == Time.frameCount;
        public bool Connected => state.connected;
        bool Archive => !session.IsIntroductionPending || state.messageSeen || session.ActiveRobot != null && session.ActiveRobot.HasSpoken;
        bool ShowMail => !session.IsIntroductionPending && !session.IsBorisWalking &&
            session.CompletedOrders == 0 && session.Orders.Count > 0 &&
            (session.ActiveOrder ?? session.OfferedOrder) == session.Orders[0];
        public string Goal
        {
            get
            {
                if (InPrelude || Riding) return "";
                if (!Circuit(0) && !session.Opening.HasStartedShift) return "В C-07 нет света · щиток в диспетчерской";
                if (!session.Opening.HasStartedShift)
                    return player.transform.position.z < session.Opening.EntryDoor.transform.position.z - .2f
                        ? "На ключе — C-07" : "В мастерской темно";
                if (state.caseCarried) return "Чемодан в руках";
                if (!state.messageSeen && state.connected) return "Мира оставила сообщение";
                if (!state.tabletTaken) return "Планшет в чемодане";
                if (!Connected) return "Сеть C-07 доступна";
                return "Борис не отвечает";
            }
        }

        public void Prepare(WorkshopSession owner, PlayerController master, bool prelude, State saved)
        {
            session = owner;
            player = master;
            interaction = player.GetComponent<InteractionController>();
            state = saved;
            owner.Opening.RestoreFeeds(Circuit(0),Circuit(2));
            state.visited = true;
            state.tabletTaken |= state.connected;
            state.caseOpen |= state.tabletTaken;
            state.messageSeen |= state.messageRead;
            screen = session.Window.transform.Find("TerminalHousing").GetComponent<Collider>();
            eye = player.View.transform.localPosition;
            rotation = player.View.transform.localRotation;
            fov = player.View.fieldOfView;
            opening = state.caseOpen ? 1 : 0;
            InPrelude = prelude;
            BuildSet();
            PrepareInterior();
            BuildDisplay();
            InitInk();
            PrepareLuggage();
            PoseCase();
            if (Riding) PlayLift();
            if (InPrelude)
            {
                // End the look up at the dial in the same pose used by mouse look.
                var cabin = session.Opening.CorridorStart;
                // Let the case sit below centre with the doors still in view.
                player.FaceObject(Vector3.Lerp(lid.position - trolley.forward * .2f, cabin.TransformPoint(0,1.04f,2.38f), .25f));
                rotation = player.View.transform.localRotation;
                Prelude();
            }
            else curtain.gameObject.SetActive(false);
        }

        public string ActionFor(Collider target)
        {
            if (BlocksInput || target == null || session.IsBorisWalking || interaction.ReadingCard ||
                interaction.ReadingJournal || interaction.IsAtEquipmentShop || interaction.IsAtOrderDesk) return "";
            if (CarryingPhoto) return target == photoMount ? "Повесить фотографию"
                : target == caseHandle ? "Вернуть снимок в чемодан" : "";
            if (HallPrompt(target) is string prompt) return prompt;
            if (target == screen && !Circuit(1)) return "Терминал обесточен";
            if (target == screen && session.IsIntroductionPending) return "Терминал неисправен";
            if (target == mailbox && ShowMail) return "Архив · Письмо Миры";
            if (target == photoHit) return inRoom ? "Взять фотографию парома" : "Рассмотреть снимок";
            if (target == photoMount && state.photoHanging) return "Снять фотографию";
            if (target == leaseHit) return "Прочитать договор";
            if (target == keyHit) return "Осмотреть ключ";
            if (target == placement && state.caseCarried) return "Поставить чемодан";
            if (target.GetComponentInParent<WorkshopDoor>() == session.Opening.EntryDoor && !state.unlocked)
                return "Отпереть дверь · C-07";
            if (target != caseHandle || Connected) return "";
            if (Riding) return Packed ? "Взять чемодан" : "На крышке ещё лежат вещи";
            if (!inRoom) return "";
            if (state.caseOpen && opening < 1) return "";
            return !state.caseOpen ? "Открыть чемодан" : state.tabletTaken
                ? session.Opening.HasStartedShift ? "Подключить планшет" : "Проверить сеть" : "Взять планшет";
        }

        public void Interact(Collider target)
        {
            if (ActionFor(target).Length == 0) return;
            noticeUntil = 0;
            if (UseHall(target)) return;
            if (target == screen)
            {
                if (!Circuit(1)) { Say("Надо проверить щиток в диспетчерской."); return; }
                Say(session.Opening.HasStartedShift ? "Ручная выдача ещё работает." : "Терминал не работает.");
                return;
            }
            if (target == mailbox) { Show(Page.Letter); return; }
            if (CarryingPhoto)
            {
                StartCoroutine(PlacePhoto(target == photoMount));
                return;
            }
            if (target == photoMount || target == photoHit && inRoom)
            {
                StartCoroutine(LiftPhoto());
                return;
            }
            if (target == photoHit || target == leaseHit || target == keyHit)
            {
                StartCoroutine(Inspect(target));
                return;
            }
            if (target == placement) { StartCoroutine(SetDown()); return; }
            if (target != caseHandle) { StartCoroutine(TurnKey()); return; }
            if (Riding)
            {
                if (Packed) StartCoroutine(TakeCase());
                else Say("Сначала уберу вещи в карман.");
                return;
            }
            if (!state.caseOpen)
            {
                state.caseOpen = true;
                WorkshopAudio.Play(WorkshopSound.PartInstall, .25f, caseHandle.bounds.center);
                Save();
            }
            else
            {
                state.tabletTaken = true;
                StopBuzz();
                tablet.gameObject.SetActive(false);
                WorkshopAudio.Play(WorkshopSound.ToolPickUp, .23f);
                Save();
                Show(Page.Tablet);
            }
        }

        public bool TryTablet()
        {
            if (Connected)
            {
                // A reload can land between connecting and acknowledging the first letter.
                if (Archive || interaction.IsAtWorkbench || session.ActiveOrder != null || session.IsBorisWalking)
                    return false;
                if (!BlocksInput) Show(Page.Mail);
                return true;
            }
            if (!BlocksInput && !session.IsBorisWalking)
            {
                if (state.tabletTaken) Show(Page.Tablet);
                else Say(inRoom ? "Планшет остался в чемодане слева от входа." : "Планшет в чемодане.");
            }
            return true;
        }

        void Save()
        {
            if (!session.SaveArrival()) Notify(session.SaveStatus);
        }

        internal void RemindStand() => Say("Руки заняты. Оставлю чемодан на тележке слева от входа.");

        void Say(string message)
        {
            Notify("Мастер · " + message);
            masterSpeaking = true;
        }

        void Notify(string message)
        {
            masterSpeaking = false;
            notice = message;
            noticeUntil = Time.time + 4f;
        }

        void Update()
        {
            TickInk();
            if (Time.timeScale == 0) return;
            TickLuggage();
            TickHall();
            var keys = Keyboard.current;
            if (InPrelude)
            {
                // Scene load can consume most of the first frame. Always show the initial darkness.
                elapsed += Mathf.Min(Time.deltaTime, .08f);
                if (elapsed >= 5.6f || keys?.escapeKey.wasPressedThisFrame == true ||
                    keys?.spaceKey.wasPressedThisFrame == true || keys?.wKey.isPressed == true ||
                    keys?.aKey.isPressed == true || keys?.sKey.isPressed == true || keys?.dKey.isPressed == true ||
                    Mouse.current?.leftButton.wasPressedThisFrame == true ||
                    session.Opening.HasStartedShift || player.transform.position.z > session.Opening.CorridorStart.position.z + RiderSetback + 1f)
                    SkipPrelude();
                else Prelude();
                return;
            }

            if (state.caseOpen && opening < 1)
            {
                opening = Mathf.MoveTowards(opening, 1, Time.deltaTime / .48f);
                PoseCase();
                if (opening == 1 && state.casePlaced) RestorePhoto();
            }
            mailbox.gameObject.SetActive(ShowMail);
            if (mailbox.gameObject.activeSelf)
            {
                mailLabel.text = "АРХИВ   /   МИРА";
                signal.SetColor("_EmissionColor", signal.color * .1f);
            }
            locator.SetActive(!state.tabletTaken && !Riding);

            if (page != Page.None && changedFrame != Time.frameCount)
            {
                if (keys?.escapeKey.wasPressedThisFrame == true || keys?.tabKey.wasPressedThisFrame == true)
                    Close();
                else if (keys?.enterKey.wasPressedThisFrame == true) Confirm();
            }
            moved |= Vector3.Distance(player.transform.position, session.Opening.CorridorStart.position) > .45f;
            looked |= Vector3.Angle(player.View.transform.forward, session.Opening.CorridorStart.forward) > 8;
            string tip = Time.time < noticeUntil ? masterSpeaking ? "" : notice
                : !RepairHUD.ShowControlHints || inRoom || Riding ? ""
                : !moved && !looked ? "WASD   ·   движение       /       Мышь   ·   обзор"
                : !moved ? "WASD   ·   движение" : !looked ? "Мышь   ·   обзор" : "";
            banner.transform.parent.gameObject.SetActive(!IsPresenting && tip.Length > 0 &&
                !interaction.ReadingJournal && !interaction.ReadingCard && !session.IsBorisWalking);
            if (banner.text != tip) banner.text = tip;
        }

        public void SkipPrelude()
        {
            if (!InPrelude) return;
            InPrelude = false;
            changedFrame = Time.frameCount;
            player.View.transform.SetLocalPositionAndRotation(eye, rotation);
            player.View.fieldOfView = fov;
            curtain.gameObject.SetActive(false);
            eyelids.gameObject.SetActive(false);
            Save();
        }

        void Prelude()
        {
            var cabin = session.Opening.CorridorStart;
            var view = player.View;
            float gaze = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.82f, 2.48f, elapsed));
            float settle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.6f, 5.6f, elapsed));
            var start = cabin.TransformPoint(0, 1.45f, -.79f);
            var focus = needle.position + Vector3.up * .18f;
            var dial = Quaternion.LookRotation(focus - start);
            var glance = Quaternion.Slerp(cabin.rotation * Quaternion.Euler(-11, 0, 0), dial, gaze);
            view.transform.SetPositionAndRotation(Vector3.Lerp(start, player.transform.TransformPoint(eye), settle),
                Quaternion.Slerp(glance, player.transform.rotation * rotation, settle));
            view.fieldOfView = Mathf.Lerp(Mathf.Lerp(63, 15.5f, gaze), fov, settle);
            curtain.color = Color.Lerp(Color.black, new Color(.25f, .12f, .025f, 0),
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.18f, 1.32f, elapsed)));
            eyelids.Open(Mathf.SmoothStep(0, 1, elapsed / 1.55f));
        }

        Image curtain;
        ArrivalEyelids eyelids;
        DialogueCaption caption;
        Text banner, heading, details, action, secondary;
        GameObject modal;
        Button confirm;
        CanvasScaler arrivalScale;
        static readonly Color Gold = new(.98f, .74f, .35f);
        static readonly Color Paper = new(.94f, .89f, .78f);
        static readonly Color Ink = new(.067f, .137f, .125f);

        void BuildDisplay()
        {
            Canvas canvas = new GameObject("Arrival", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 40;
            arrivalScale = canvas.GetComponent<CanvasScaler>();
            arrivalScale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            GameplaySettings.ScaleChanged += ApplyScale;
            ApplyScale();
            curtain = Block(canvas.transform, "Fade", 0, 0, 0, 0, Color.black);
            curtain.rectTransform.anchorMin = Vector2.zero;
            curtain.rectTransform.anchorMax = Vector2.one;
            if (InPrelude)
            {
                eyelids = new GameObject("Waking up", typeof(RectTransform), typeof(ArrivalEyelids)).GetComponent<ArrivalEyelids>();
                eyelids.transform.SetParent(curtain.transform, false);
                eyelids.rectTransform.anchorMin = Vector2.zero;
                eyelids.rectTransform.anchorMax = Vector2.one;
                eyelids.rectTransform.sizeDelta = Vector2.zero;
                eyelids.raycastTarget = false;
            }
            caption = DialogueCaption.Create(curtain.transform, true);
            var help = Block(canvas.transform, "Arrival hint", 0, -237, 526, 43, new(.038f, .064f, .06f, .87f));
            help.rectTransform.anchorMin = help.rectTransform.anchorMax = new Vector2(.5f, .17f);
            help.rectTransform.anchoredPosition = Vector2.zero;
            help.raycastTarget = false;
            banner = Label(help.transform, "", 0, 0, 19, Paper, 512, 64);
            help.gameObject.SetActive(false);
            modal = Block(canvas.transform, "Modal", 0, 0, 5100, 3000, new(0, .02f, .02f, .68f)).gameObject;
            var panel = Block(modal.transform, "Reader", 0, 0, 1056, 600, Color.clear).rectTransform;
            WorkshopTablet.Mount(panel);
            WorkshopTablet.StatusBar(panel);
            heading = Label(panel, "", 0, 145, 42, WorkshopTablet.Ink, 930, 69);
            heading.fontStyle = FontStyle.Bold;
            details = Label(panel, "", 0, -20, 28, WorkshopTablet.Ink, 934, 240);
            confirm = Block(panel, "Confirm", -185, -203, 335, 68, WorkshopTablet.Paper).gameObject.AddComponent<Button>();
            WorkshopTablet.ButtonFrame(confirm);
            action = Label(confirm.transform, "", 0, 0, 26, WorkshopTablet.Accent, 320);
            confirm.onClick.AddListener(Confirm);
            var close = Block(panel, "Close", 185, -203, 295, 68, WorkshopTablet.Paper).gameObject.AddComponent<Button>();
            WorkshopTablet.ButtonFrame(close);
            secondary = Label(close.transform, "", 0, 0, 26, WorkshopTablet.Accent, 270);
            close.onClick.AddListener(Close);
            modal.SetActive(false);
        }

        void ApplyScale() => GameplaySettings.ScaleHud(arrivalScale);

        static Image Block(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var graphic = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            graphic.transform.SetParent(parent, false);
            graphic.rectTransform.sizeDelta = new(w, h);
            graphic.rectTransform.anchoredPosition = new(x, y);
            graphic.color = color;
            return graphic;
        }

        static Text Label(Transform parent, string value, float x, float y, int size, Color color, float w = 610, float h = 54)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.rectTransform.sizeDelta = new(w, h);
            label.rectTransform.anchoredPosition = new(x, y);
            label.text = value;
            label.color = color;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return label;
        }

        void Show(Page next)
        {
            if (page == Page.None)
            {
                previousCursor = Cursor.lockState;
                previousVisibility = Cursor.visible;
            }
            changedFrame = Time.frameCount;
            page = next;
            modal.SetActive(true);
            banner.transform.parent.gameObject.SetActive(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            bool online = session.Opening.HasStartedShift;
            bool mail = page == Page.Mail;
            bool letter = page == Page.Letter;
            heading.text = mail ? "Письмо от Миры" : letter ? "Мира   /   склад" : "Сеть C-07";
            details.text = mail ? "Борис не отвечает.\nВыдача вручную."
                : letter ? session.IsIntroductionPending ? "«Вы вернулись!\nБорису привет!»" : MiraLetter
                : online ? "Знакомая сеть\nПоследний вход   ·   14 июня"
                : "Нет питания в мастерской";
            bool choice = mail || !letter && online;
            secondary.transform.parent.gameObject.SetActive(choice);
            ((RectTransform)confirm.transform).anchoredPosition = new(choice ? -185 : 0, -203);
            action.text = mail ? "Прочитать" : letter ? "Закрыть" : online ? "Подключиться" : "Убрать";
            secondary.text = mail ? "Позже" : "Закрыть";
        }

        void Confirm()
        {
            if (changedFrame == Time.frameCount || page == Page.None) return;
            WorkshopAudio.Play(WorkshopSound.UiClick);
            if (page == Page.Mail) { Show(Page.Letter); return; }
            if (page == Page.Tablet && session.Opening.HasStartedShift)
            {
                state.connected = true;
                if (RepairHUD.ShowControlHints) Notify("Tab   ·   Журнал мастера");
                Save();
                WorkshopAudio.Play(WorkshopSound.ConnectorOn, .19f);
                if (!Archive && !interaction.IsAtWorkbench && session.ActiveOrder == null)
                {
                    Show(Page.Mail);
                    return;
                }
            }
            Close();
        }

        internal void MarkMiraLetterRead()
        {
            if (state.messageRead) return;
            state.messageSeen = state.messageRead = true;
            Save();
        }

        void Close()
        {
            if (changedFrame == Time.frameCount || page == Page.None) return;
            if (page == Page.Letter) MarkMiraLetterRead();
            else if (page == Page.Mail)
            {
                state.messageSeen = true;
                Save();
            }
            changedFrame = Time.frameCount;
            page = Page.None;
            modal.SetActive(false);
            Cursor.lockState = previousCursor;
            Cursor.visible = previousVisibility;
        }
    }
}
