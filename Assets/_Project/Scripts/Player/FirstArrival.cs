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
        }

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
        bool inRoom;
        float elapsed, opening;
        Quaternion rotation;
        Vector3 eye;
        float fov;
        string notice;
        float noticeUntil;
        bool moved, looked;
        public State Progress => state;
        public bool InPrelude { get; private set; }
        public bool IsPresenting => InPrelude || page != Page.None;
        public bool BlocksInput => IsPresenting || changedFrame == Time.frameCount;
        public bool Connected => state.connected;
        bool Archive => !session.IsIntroductionPending || state.messageSeen || session.ActiveRobot != null && session.ActiveRobot.HasSpoken;
        bool ShowMail => session.Opening.HasStartedShift && !session.IsBorisWalking &&
            (session.IsIntroductionPending || session.CompletedOrders == 0 && session.Orders.Count > 0 &&
                (session.ActiveOrder ?? session.OfferedOrder) == session.Orders[0]);
        public string Goal
        {
            get
            {
                if (InPrelude) return "";
                if (!session.Opening.HasStartedShift)
                    return player.transform.position.z < session.Opening.EntryDoor.transform.position.z - .2f
                        ? "Найдите мастерскую C-07" : "Включите основной свет слева от двери";
                if (!state.messageSeen) return "Прочтите сообщение Миры у окна приёма";
                if (!state.tabletTaken) return "Достаньте планшет из чемодана у стеллажа";
                if (!Connected) return "Подключите планшет к C-07";
                return "Вызовите Бориса у окна приёма";
            }
        }

        public void Prepare(WorkshopSession owner, PlayerController master, bool prelude, State saved)
        {
            session = owner;
            player = master;
            interaction = player.GetComponent<InteractionController>();
            state = saved;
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
            BuildDisplay();
            if (session.Opening.HasStartedShift) PlaceInRoom();
            PoseCase();
            if (InPrelude)
            {
                PlayLift();
                Prelude();
            }
            else
            {
                curtain.gameObject.SetActive(false);
                needle.localRotation = Quaternion.Euler(0, 0, -65);
            }
        }

        public string ActionFor(Collider target)
        {
            if (BlocksInput || target == null || session.IsBorisWalking || interaction.ReadingCard ||
                interaction.ReadingJournal || interaction.IsAtEquipmentShop || interaction.IsAtOrderDesk) return "";
            if (target == screen && !session.Opening.HasStartedShift) return "Терминал без питания";
            // After the introduction the rest of this screen belongs to the shop.
            if ((target == mailbox || target == screen && session.IsIntroductionPending) && ShowMail)
                return Archive ? "Архив · Письмо Миры" : "Сообщение Миры · склад";
            if (target != caseHandle || Connected) return "";
            if (state.caseOpen && opening < 1) return "";
            return !state.caseOpen ? "Открыть чемодан" : state.tabletTaken
                ? session.Opening.HasStartedShift ? "Подключить планшет" : "Проверить сеть" : "Взять планшет";
        }

        public void Interact(Collider target)
        {
            if (ActionFor(target).Length == 0) return;
            if (target == screen || target == mailbox)
            {
                if (!session.Opening.HasStartedShift)
                {
                    Notify("Включите основной свет слева от двери");
                    return;
                }
                Show(Archive ? Page.Letter : Page.Mail);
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
                tablet.gameObject.SetActive(false);
                WorkshopAudio.Play(WorkshopSound.ToolPickUp, .23f);
                Save();
                Show(Page.Tablet);
            }
        }

        public bool TryTablet()
        {
            if (Connected) return false;
            if (!BlocksInput && !session.IsBorisWalking)
            {
                if (state.tabletTaken) Show(Page.Tablet);
                else Notify(inRoom ? "Планшет в чемодане у стеллажа слева от приёма" : "Планшет в чемодане у лифта");
            }
            return true;
        }

        void Save()
        {
            if (!session.SaveArrival()) Notify(session.SaveStatus);
        }

        void Notify(string message)
        {
            notice = message;
            noticeUntil = Time.time + 4f;
        }

        void PlaceInRoom()
        {
            inRoom = true;
            trolley.position = new(-4.06f, 0, -4.19f);
            if (!state.tabletTaken && session.IsIntroductionPending && session.ActiveOrder == null)
                Notify("Чемодан у стеллажа слева от приёма");
        }

        void Update()
        {
            if (Time.timeScale == 0) return;
            var keys = Keyboard.current;
            if (InPrelude)
            {
                elapsed += Time.deltaTime;
                if (elapsed >= 11 || keys?.escapeKey.wasPressedThisFrame == true ||
                    keys?.spaceKey.wasPressedThisFrame == true || keys?.wKey.isPressed == true ||
                    keys?.aKey.isPressed == true || keys?.sKey.isPressed == true || keys?.dKey.isPressed == true ||
                    Mouse.current?.leftButton.wasPressedThisFrame == true ||
                    session.Opening.HasStartedShift || player.transform.position.z > -11.4f)
                    SkipPrelude();
                else Prelude();
                return;
            }

            if (!inRoom)
            {
                // The door still hides the shelf at the beginning of its swing.
                // Move the one case only once the player has looked away from it.
                var door = session.Opening.EntryDoor;
                bool unobserved = door.OpenFraction > 0 && door.OpenFraction < .32f &&
                    Vector3.Dot(player.View.transform.forward, trolley.position - player.View.transform.position) < 0;
                if (unobserved || session.Opening.HasStartedShift || player.transform.position.z > door.transform.position.z + .05f)
                    PlaceInRoom();
            }
            if (state.caseOpen && opening < 1)
            {
                opening = Mathf.MoveTowards(opening, 1, Time.deltaTime / .48f);
                PoseCase();
            }
            mailbox.gameObject.SetActive(ShowMail);
            if (mailbox.gameObject.activeSelf)
            {
                mailLabel.text = Archive ? "АРХИВ   /   МИРА" : "ПОЧТА    /    01";
                signal.SetColor("_EmissionColor", signal.color * (Archive ? .1f : 1.05f + .83f * Mathf.Sin(Time.time * 4)));
            }
            locator.SetActive(inRoom && !state.tabletTaken);

            if (page != Page.None && changedFrame != Time.frameCount)
            {
                if (keys?.escapeKey.wasPressedThisFrame == true || keys?.tabKey.wasPressedThisFrame == true)
                    Close();
                else if (keys?.enterKey.wasPressedThisFrame == true) Confirm();
            }
            moved |= Vector3.Distance(player.transform.position, session.Opening.CorridorStart.position) > .45f;
            looked |= Vector3.Angle(player.View.transform.forward, session.Opening.CorridorStart.forward) > 8;
            string tip = Time.time < noticeUntil ? notice
                : !RepairHUD.ShowControlHints || inRoom ? ""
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
            Destroy(leftDoor.gameObject);
            Destroy(rightDoor.gameObject);
            lift.Stop();
            Destroy(lift.clip);
            Destroy(lift);
            changedFrame = Time.frameCount;
            player.View.transform.SetLocalPositionAndRotation(eye, rotation);
            player.View.fieldOfView = fov;
            curtain.gameObject.SetActive(false);
            needle.localRotation = Quaternion.Euler(0, 0, -65);
            Save();
        }

        // The low motor harmonics slow before the latch catches. Filtered wash carries
        // the surf through the cut while the outdoor mix is closed behind the doors.
        void PlayLift()
        {
            const int rate = 16000;
            const float cycle = 2 * Mathf.PI;
            var samples = new float[rate * 11];
            var noise = new System.Random(707);
            float phase = 0, wash = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float rpm = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(5.7f, 8.1f, t));
                phase += cycle * (50 + 19 * rpm) / rate;
                float white = (float)noise.NextDouble() * 2 - 1;
                wash += .095f * (white - wash);
                float wave = wash * (.4f + .22f * Mathf.Sin(t * 1.22f));
                float motor = rpm * (.18f * Mathf.Sin(phase) + .067f * Mathf.Sin(phase * 2) +
                    .019f * Mathf.Sin(phase * 5) + .038f * Mathf.Sin(phase + 6 * t));
                float hit = t - 8.14f;
                float brake = hit < 0 ? 0 : Mathf.Exp(-hit * 14) * (.36f * Mathf.Sin(hit * cycle * 84) + .16f * white);
                float ring = t - 8.4f;
                float bell = ring < 0 ? 0 : Mathf.Exp(-ring * 3) *
                    (.08f * Mathf.Sin(cycle * 659 * ring) + .022f * Mathf.Sin(cycle * 1321 * ring));
                samples[i] = (wave + motor + brake + bell) * Mathf.Clamp01(Mathf.Min(t, 11 - t) * 2);
            }
            lift = gameObject.AddComponent<AudioSource>();
            lift.playOnAwake = false;
            lift.clip = AudioClip.Create("Freight lift", samples.Length, 1, rate, false);
            lift.clip.SetData(samples, 0);
            lift.volume = .25f;
            lift.Play();
        }

        void Prelude()
        {
            float away = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.6f, 5, elapsed));
            float settle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(7, 11, elapsed));
            var view = player.View;
            Vector3 focus = Vector3.Lerp(needle.position + Vector3.up * .04f, lid.position - trolley.forward * .23f, away);
            var position = Vector3.Lerp(needle.position - trolley.forward * .83f + Vector3.up * .045f,
                lid.position - trolley.forward * .57f + Vector3.up * .72f, away);
            Vector3 origin = player.transform.TransformPoint(eye);
            // Blend sightlines so the horizon stays level as we look up from the case.
            var forward = Vector3.Slerp((focus - position).normalized, player.transform.rotation * rotation * Vector3.forward, settle);
            float brake = Mathf.Max(0, elapsed - 8.14f);
            float jolt = .018f * Mathf.Sin(brake * 23) * Mathf.Exp(-brake * 7);
            view.transform.SetPositionAndRotation(Vector3.Lerp(position, origin, settle) - Vector3.up * jolt,
                Quaternion.LookRotation(forward));
            view.fieldOfView = Mathf.Lerp(39, fov, settle);
            needle.localRotation = Quaternion.Euler(0, 0, Mathf.SmoothStep(45, -65, elapsed / 3.2f));
            leftDoor.localPosition = new(-Mathf.SmoothStep(.466f, 1.41f, Mathf.InverseLerp(8.95f, 10.74f, elapsed)), 1.17f, .88f);
            rightDoor.localPosition = new(Mathf.SmoothStep(.466f, 1.41f, Mathf.InverseLerp(9.03f, 10.8f, elapsed)), 1.17f, .88f);
            curtain.color = new Color(0, 0, 0, 1 - Mathf.SmoothStep(0, 1, elapsed / 1.6f));
            bool descending = elapsed < 3.8f;
            subtitle.text = descending ? "Прибрежный сектор   /   Технические помещения"
                : "Я вернулся. Теперь у меня будет своя мастерская.";
            float appear = elapsed - (descending ? .5f : 3.8f);
            float fade = (descending ? 3.8f : 8.6f) - elapsed;
            caption.alpha = Mathf.SmoothStep(0, 1, Mathf.Min(appear, fade) / .36f);
        }

        Image curtain;
        CanvasGroup caption;
        Text subtitle, banner, heading, details, action, secondary;
        GameObject modal;
        Button confirm;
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
            var scale = canvas.GetComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new(1280, 720);
            scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            curtain = Block(canvas.transform, "Fade", 0, 0, 5100, 3000, Color.black);
            var strip = Block(curtain.transform, "Subtitle", 0, -285, 674, 58, new(.038f, .064f, .06f, .91f));
            caption = strip.gameObject.AddComponent<CanvasGroup>();
            subtitle = Label(strip.transform, "", 0, 0, 24, Paper, 668);
            var help = Block(canvas.transform, "Arrival hint", 0, -237, 526, 43, new(.038f, .064f, .06f, .87f));
            help.raycastTarget = false;
            banner = Label(help.transform, "", 0, 0, 19, Paper, 512, 64);
            help.gameObject.SetActive(false);
            modal = Block(canvas.transform, "Modal", 0, 0, 5100, 3000, new(0, .02f, .02f, .68f)).gameObject;
            var panel = Block(modal.transform, "Reader", 0, 0, 676, 408, Ink).transform;
            Block(panel, "Line", 0, 197, 676, 3, Gold);
            Label(panel, "C-07    /    МАСТЕРСКАЯ НА БЕРЕГУ", -3, 156, 16, Gold);
            heading = Label(panel, "", 0, 99, 29, Paper);
            details = Label(panel, "", 0, -15, 21, Paper, 606, 160);
            confirm = Block(panel, "Confirm", -137, -142, 314, 55, new(.29f, .23f, .15f)).gameObject.AddComponent<Button>();
            confirm.targetGraphic = confirm.GetComponent<Image>();
            var edge = confirm.gameObject.AddComponent<Outline>();
            edge.effectColor = new(.91f, .63f, .29f, .94f);
            edge.effectDistance = new(1.6f, -1.6f);
            action = Label(confirm.transform, "", 0, 0, 21, Gold, 306);
            confirm.onClick.AddListener(Confirm);
            var close = Block(panel, "Close", 172, -142, 233, 55, new(.18f, .25f, .23f)).gameObject.AddComponent<Button>();
            close.targetGraphic = close.GetComponent<Image>();
            secondary = Label(close.transform, "", 0, 0, 20, Paper, 230);
            close.onClick.AddListener(Close);
            modal.SetActive(false);
        }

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
            heading.text = mail || letter ? "Мира   /   склад" : "Планшет мастера";
            details.text = mail ? "Есть заявка на обслуживание.\nПриём закрыт. Борис не отвечает.\n\nСначала верните приёмщика к работе."
                : letter ? "«Говорят, вы вернулись и снова открываете C-07!\nКогда можно заехать? Песок попал под крышку,\nа на плече наклейка. Я боюсь её задеть.\n\nЕсли увидите Бориса, передайте ему привет!»"
                : online ? "Знакомая сеть   ·   C-07\nПоследнее подключение   ·   14 июня\n\nЗагрузить журнал мастерской?"
                : "Сеть C-07 недоступна.\nВключите основной свет в мастерской.\n\n" + (RepairHUD.ShowControlHints ? "Затем нажмите Tab для подключения." : "Затем откройте планшет.");
            bool choice = mail || !letter && online;
            secondary.transform.parent.gameObject.SetActive(choice);
            ((RectTransform)confirm.transform).anchoredPosition = new(choice ? -137 : 0, -142);
            action.text = mail ? "Прочитать" : letter ? "Закрыть" : online ? "Подключиться" : "Забрать с собой";
            secondary.text = mail ? "Пропустить" : "Закрыть";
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
            }
            Close();
        }

        void Close()
        {
            if (changedFrame == Time.frameCount || page == Page.None) return;
            if (page != Page.Tablet)
            {
                state.messageSeen = true;
                state.messageRead |= page == Page.Letter;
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
