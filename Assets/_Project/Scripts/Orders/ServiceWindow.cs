using System.Collections;
using UnityEngine;

namespace BORis
{
    public enum ServiceWindowPhase { Loading, Arriving, AwaitingConversation, AwaitingPickup, InRepair, Departing, WaitingForNext,
        ParcelArriving, ParcelReady, ParcelCarried }

    public sealed class ServiceWindow : MonoBehaviour
    {
        [SerializeField] WorkshopSession session;
        [SerializeField] Workbench workbench;
        [SerializeField] Transform shutter;
        [SerializeField] Transform outside;
        [SerializeField] Transform platform;
        [SerializeField] Collider sendButton;
        [SerializeField] Transform[] beltSlats;
        [SerializeField, Min(0)] float beltExtension;
        [SerializeField] Transform[] rollers;
        [SerializeField] UnityEngine.UI.Text stateLabel;
        [SerializeField] UnityEngine.UI.Text contractLabel;
        [SerializeField] Canvas speech; // Legacy world-space panel in existing scenes.
        [SerializeField] Renderer indicator;
        [SerializeField] AudioSource motor;
        [SerializeField] AudioSource signal;
        [SerializeField] float doorTravel = 1.55f;
        [SerializeField] float doorDuration = .85f;
        [SerializeField] float transitDuration = 2.2f;
        [SerializeField] bool shortenRepeatArrival = true;
        Coroutine sequence;
        Vector3 shutterClosed;
        Vector3[] slatOrigins;
        MaterialPropertyBlock lightProperties;
        OrderDefinition displayedOrder;
        Camera view;
        AudioClip bellClip, motorClip;
        AudioSource gateDrive;
        AudioClip gateOpen, gateClose, fastGateOpen, fastGateClose;
        float beltOffset, speechUntil, gestureStarted = -10f, nextArrival;
        float retryArrivalSave;
        int dialoguePage;
        bool introductionSignalPlayed;
        string lastReceipt = "";
        EquipmentParcel parcel;
        Transform post;
        bool SmallParcel => post && (session.SpareGearOrdered || session.TweezersOrdered);
        internal void Dock(Transform postReceiver)
        {
            post = postReceiver;
            outside.localPosition = new(0,.014f,-5.35f);
            platform.localPosition = new(0,.014f,1.37f);
            transform.Find("WindowPlacementHint").localPosition = platform.localPosition;
            for (int i = 0; i < beltSlats.Length; i++)
            {
                var p = new Vector3(0, -.007f, -.04f - 6f*i/beltSlats.Length);
                beltSlats[i].localPosition = p;
                if (slatOrigins != null) slatOrigins[i] = p;
            }
        }
        EquipmentShop terminal;
        UnityEngine.UI.Text buttonLabel;

        // Only the coastal introduction starts with a loose supply plug. The existing
        // successful reception checkpoint also restores the terminal on older saves.
        public bool TerminalReady => session != null && session.IsProgressReady
            && (session.Arrival == null || !session.IsIntroductionPending);
        internal TerminalSupply Supply { get; private set; }
        public ServiceWindowPhase Phase { get; private set; } = ServiceWindowPhase.Loading;
        public bool IsBusy => sequence != null;
        public bool HasHeardRequest { get; private set; }
        internal event System.Action<OrderDefinition, int> Paid;
        public bool CardAvailable => !IsBusy && Robot != null && IsVisitor(Robot)
            && Phase is ServiceWindowPhase.AwaitingConversation or ServiceWindowPhase.AwaitingPickup;
        public float DoorOpenness { get; private set; }
        public float BeltDirection { get; private set; }
        public Collider SendButton => sendButton;
        public RobotRepair Robot => session != null ? session.ActiveRobot != null ? session.ActiveRobot : session.VisitorRobot : null;
        public string SpeechText { get; private set; } = "";
        internal string CurrentSpeech => isActiveAndEnabled && Robot != null && view != null &&
            Time.time < speechUntil && Vector3.Distance(view.transform.position, Robot.InspectionPivot.position) < 4.5f
            ? SpeechText : "";
        public string StatusText => stateLabel != null ? stateLabel.text : "";
        public bool IsVisitor(RobotRepair robot) => robot != null && robot == session.VisitorRobot;

        public OrderDefinition DisplayedOrder => displayedOrder;
        public bool IsCarryingParcel => Phase == ServiceWindowPhase.ParcelCarried;
        public bool HasParcel => Phase is ServiceWindowPhase.ParcelArriving or ServiceWindowPhase.ParcelReady
            or ServiceWindowPhase.ParcelCarried;
        bool BeltFree => Robot == null || session.ActiveRobot != null && workbench.HasRobot && !session.Transport.IsCarrying;
        string WalkStatus => session.ActiveRobot.Walk.WaitingForPlayer ? "Освободите проход для Бориса"
            : session.ActiveRobot.Walk.RepairingTerminal ? "Борис проверяет питание терминала" : "Борис идёт к стойке";
        bool CanStartIntroduction => session.Opening == null || session.Opening.HasStartedShift;
        public bool CanCallVisitor => (Phase == ServiceWindowPhase.WaitingForNext
                || Phase == ServiceWindowPhase.Loading
                    && (session.EquipmentOfferPending || session.IsIntroductionPending && CanStartIntroduction))
            && !IsBusy && session.IsProgressReady && Robot == null
            && !session.ParcelPending && session.OfferedOrder != null;
        public string ParcelStatus => Phase switch
        {
            ServiceWindowPhase.ParcelArriving => SmallParcel ? "Посылка идёт по пневмопочте" : "Коробка прибывает к двери",
            ServiceWindowPhase.ParcelReady => SmallParcel ? "Заберите посылку слева от терминала"
                : session.TweezersOrdered ? "Распакуйте пинцет у окна"
                : session.SpareGearOrdered ? "Заберите коробку с ленты · шестерня"
                : session.SpareDriveOrdered
                ? "Заберите коробку с ленты · ПР-2" : "Заберите коробку с ленты",
            ServiceWindowPhase.ParcelCarried => "Поставьте коробку справа на верстаке",
            _ => IsBusy ? "Дождитесь остановки ленты"
                : CardAvailable ? "Откройте карточку у окна и возьмите заказ в работу"
                : !BeltFree ? session.Transport.IsAtDelivery ? "Отправьте робота или верните на верстак"
                    : "Перенесите робота на верстак, чтобы освободить ленту"
                : terminal != null && terminal.IsOpen ? "Закройте терминал, чтобы получить коробку"
                : "Коробка готовится к выдаче"
        };

        public bool IsParcel(Collider target) => parcel != null && Phase == ServiceWindowPhase.ParcelReady && target == parcel.Hitbox;

        public bool TryTakeParcel(Collider target)
        {
            if (!IsParcel(target) || IsBusy || session.Transport.IsCarrying
                || !session.SolderingStationOrdered) return false;
            Phase = ServiceWindowPhase.ParcelCarried;
            parcel.Hitbox.enabled = false;
            WorkshopAudio.Play(WorkshopSound.PaperLift, .35f, parcel.Root.position);
            return true;
        }

        public bool TryOpenDriveParcel(Collider target, out string reason)
            => TryOpenSupplyParcel(target, out reason);

        public bool TryOpenSupplyParcel(Collider target, out string reason)
        {
            reason = "Дождитесь остановки ленты";
            bool gear = session.SpareGearOrdered;
            bool tweezers = session.TweezersOrdered;
            if (!IsParcel(target) || IsBusy || session.Transport.IsCarrying) return false;
            if (!(tweezers ? session.TryUnpackTweezers(out reason) : session.TryUnpackDrive(out reason))) return false;
            WorkshopAudio.Play(WorkshopSound.PaperLift, .52f, parcel.Root.position);
            StartCoroutine(parcel.Unpack(workbench.SpareDrawer));
            Phase = session.ActiveOrder != null ? ServiceWindowPhase.InRepair : ServiceWindowPhase.WaitingForNext;
            lastReceipt = reason = tweezers ? "Пинцет на верстаке рядом с планшетом"
                : gear ? "Шестерня · правый отсек ящика А-02" : "Привод ПР-2 · левый отсек ящика А-02";
            RefreshDisplay();
            return true;
        }

        public void FollowParcel(Camera camera, Ray ray, float reach, int mask)
        {
            parcel.Follow(camera, mask);
            parcel.Preview(ray, reach, mask);
        }

        public bool TryPlaceParcel(Ray ray, float reach, int mask, out string reason)
        {
            reason = "Коробка возвращена на ленту";
            if (!IsCarryingParcel) return false;
            if (!parcel.CanPlace(ray, reach, mask) || !session.TryInstallSolderingStation(out reason))
            {
                CancelParcel();
                return false;
            }
            parcel.Hide();
            WorkshopAudio.Play(WorkshopSound.BoardOnSupports, .3f, parcel.Root.position);
            lastReceipt = "Станция установлена справа на верстаке.\nПайка доступна.";
            Phase = session.ActiveOrder != null ? ServiceWindowPhase.InRepair :
                session.UsesIntroductionProfile ? ServiceWindowPhase.WaitingForNext : ServiceWindowPhase.Loading;
            nextArrival = Time.time + 1.5f;
            reason = "Станция установлена · пайка доступна";
            return true;
        }

        public void CancelParcel()
        {
            if (!IsCarryingParcel) return;
            parcel.SetOn(platform);
            Phase = ServiceWindowPhase.ParcelReady;
        }

        void Awake()
        {
            terminal = GetComponentInChildren<EquipmentShop>();
            buttonLabel = transform.Find("SendRobotLabel")?.GetComponentInChildren<UnityEngine.UI.Text>();
            shutterClosed = shutter.localPosition;
            slatOrigins = new Vector3[beltSlats.Length];
            for (int i = 0; i < beltSlats.Length; i++) slatOrigins[i] = beltSlats[i].localPosition;
            lightProperties = new MaterialPropertyBlock();
            if (speech != null) speech.gameObject.SetActive(false);
            bellClip = MakeSound(false);
            motorClip = MakeSound(true);
            signal.clip = bellClip;
            motor.clip = motorClip;
            WorkshopMix.Set(signal, signal.volume);
            WorkshopMix.Set(motor, motor.volume);
            motor.loop = true;
            // Fixed overhead drive. Its damped stop can overlap the start of the conveyor.
            gateDrive = new GameObject("Service gate drive").AddComponent<AudioSource>();
            gateDrive.transform.SetParent(transform, false);
            gateDrive.transform.localPosition = Vector3.up * 2.7f;
            gateDrive.playOnAwake = false;
            gateDrive.spatialBlend = 1f;
            gateDrive.minDistance = 2f;
            gateDrive.maxDistance = 12f;
            WorkshopMix.Set(gateDrive, .31f);
            gateOpen = Resources.Load<AudioClip>("WorkshopSounds/ServiceGateOpen");
            gateClose = Resources.Load<AudioClip>("WorkshopSounds/ServiceGateClose");
            fastGateOpen = Resources.Load<AudioClip>("WorkshopSounds/ServiceGateOpenFast");
            fastGateClose = Resources.Load<AudioClip>("WorkshopSounds/ServiceGateCloseFast");
            nextArrival = Time.time + .7f;
        }

        void OnEnable() => view = Camera.main;

        void Update()
        {
            if (Time.timeScale == 0) return;
            if (Phase == ServiceWindowPhase.ParcelReady && !session.ParcelAtWindow && Time.time >= retryArrivalSave)
            {
                if (!session.ConfirmParcelArrival()) retryArrivalSave = Time.time + 3f;
            }
            if (session.IsProgressReady && session.IsIntroductionPending && session.ActiveOrder == null
                && CanStartIntroduction && !introductionSignalPlayed)
            {
                introductionSignalPlayed = true;
                Ring();
            }
            if (!HasParcel && Phase != ServiceWindowPhase.Departing && session.ActiveOrder != null && Phase != ServiceWindowPhase.InRepair)
            {
                StopSequence();
                Phase = ServiceWindowPhase.InRepair;
                displayedOrder = session.ActiveOrder;
                HasHeardRequest = true;
                SetDoor(0f);
            }
            if (Phase == ServiceWindowPhase.InRepair && session.ActiveOrder == null)
                Phase = ServiceWindowPhase.WaitingForNext;
            if (!IsBusy && session.IsProgressReady && BeltFree
                && Phase is ServiceWindowPhase.Loading or ServiceWindowPhase.WaitingForNext or ServiceWindowPhase.InRepair)
            {
                if (session.ParcelPending)
                {
                    if (terminal != null && !terminal.IsOpen && parcel?.Unpacking != true)
                    {
                        if (session.ParcelAtWindow) RestoreParcel();
                        else sequence = StartCoroutine(DeliverParcel());
                    }
                }
                else if (Phase == ServiceWindowPhase.Loading && !session.UsesIntroductionProfile
                    && !session.EquipmentOfferPending && Time.time >= nextArrival)
                    sequence = StartCoroutine(Arrive());
            }

            if (!session.IsIntroductionPending && (Phase == ServiceWindowPhase.AwaitingConversation || Phase == ServiceWindowPhase.AwaitingPickup)
                && Robot != null && Time.time - gestureStarted <= 1.3f && !Robot.TryGetComponent<ZhuzhaCustomer>(out _))
                Robot.ShowServiceGesture((Time.time - gestureStarted) / 1.3f);
            RefreshDisplay();
        }

        void LateUpdate()
        {
            RobotRepair robot = Robot;
            if (CurrentSpeech.Length == 0) return;
            if (Phase == ServiceWindowPhase.AwaitingPickup || Phase == ServiceWindowPhase.Departing || session.Transport.IsAtDelivery)
                robot.FaceServiceVisitor(view.transform.position);
        }

        internal void OpenReception(bool justOpened)
        {
            Phase = ServiceWindowPhase.WaitingForNext;
            displayedOrder = null;
            HasHeardRequest = false;
            lastReceipt = justOpened ? "Первый заказ завершён" : "";
            RefreshDisplay();
        }

        internal void RestoreVisitor()
        {
            displayedOrder = session.OfferedOrder;
            introductionSignalPlayed = true;
            Phase = ServiceWindowPhase.AwaitingConversation;
            if (Robot && Robot.TryGetComponent<ZhuzhaCustomer>(out var zhuzha)) zhuzha.Arrive(platform, true);
            RefreshDisplay();
        }

        public bool Talk(out string reason)
        {
            reason = "";
            if (!session.IsProgressReady) return session.TryReloadProgress(out reason);
            if (session.IsBorisWalking) { reason = WalkStatus; return false; }
            if (IsBusy || Robot == null) { reason = "Дождитесь остановки ленты и закрытия двери"; return false; }
            displayedOrder = session.ActiveOrder != null ? session.ActiveOrder : session.OfferedOrder;
            if (displayedOrder == null) { reason = "Сейчас нет посетителя"; return false; }
            HasHeardRequest = true;
            if (Phase == ServiceWindowPhase.AwaitingConversation) Phase = ServiceWindowPhase.AwaitingPickup;
            if (session.IsIntroductionPending)
            {
                RefreshDisplay();
                return true;
            }
            string line = dialoguePage++ % 2 == 0 || string.IsNullOrEmpty(displayedOrder.PersonalRemark)
                ? displayedOrder.Symptom : displayedOrder.PersonalRemark;
            Speak(line, 12f);
            gestureStarted = Time.time;
            return true;
        }

        public bool TryAcceptCard(out string reason)
        {
            reason = "";
            if (IsBusy || Phase != ServiceWindowPhase.AwaitingPickup || !HasHeardRequest)
                reason = session.IsIntroductionPending ? "Сначала прочтите карточку" : "Сначала поговорите с роботом";
            else if (displayedOrder != session.OfferedOrder || !IsVisitor(Robot))
                reason = "Предложение изменилось. Дождитесь посетителя";
            else if (!Robot.TryGetComponent<ZhuzhaCustomer>(out _) &&
                !(session.IsIntroductionPending || Robot.IsMira ? Robot.CanTransport(out reason) : Robot.CanRunTest(out reason))) return false;
            if (reason.Length > 0) return false;
            if (!session.TryAcceptOrder(out reason)) return false;
            Robot.ResetServicePose();
            speechUntil = 0f;
            Phase = ServiceWindowPhase.InRepair;
            RefreshDisplay();
            return true;
        }

        public bool TrySend(out string reason)
        {
            if (!session.IsProgressReady) return session.TryReloadProgress(out reason);
            if (session.Epilogue != null) return session.Epilogue.TryClose(out reason);
            if (CanCallVisitor)
            {
                if (!session.TryCallVisitor(out reason)) return false;
                sequence = StartCoroutine(Arrive());
                return true;
            }
            reason = "";
            if (IsBusy) reason = "Дождитесь окончания отправки";
            else if (HasParcel) reason = ParcelStatus;
            else if (session.IsBorisWalking) reason = WalkStatus;
            else if (session.IsIntroductionPending && !CanStartIntroduction) reason = "Включите основной свет у двери";
            else if (session.IsIntroductionPending && (Phase == ServiceWindowPhase.AwaitingConversation
                || Phase == ServiceWindowPhase.AwaitingPickup)) return Talk(out reason);
            else if (session.IsIntroductionPending) reason = "Верните Борису связь и ход, чтобы открыть приём";
            else if (Phase != ServiceWindowPhase.InRepair) reason = "Сначала примите и выполните заказ";
            else if (!session.CanDeliverOrder(out reason)) { Speak(reason, 7f, true); return false; }
            if (reason.Length > 0) return false;
            displayedOrder = session.ActiveOrder;
            sequence = StartCoroutine(Dispatch());
            return true;
        }

        IEnumerator Arrive()
        {
            Phase = ServiceWindowPhase.Arriving;
            do { yield return null; } while (Time.timeScale == 0);
            HasHeardRequest = false;
            dialoguePage = 0;
            speechUntil = 0f;
            if (!session.TryPrepareVisitor(out _))
            {
                Phase = ServiceWindowPhase.Loading;
                nextArrival = Time.time + 2f;
                sequence = null;
                yield break;
            }
            displayedOrder = session.OfferedOrder;
            float speed = shortenRepeatArrival && session.CompletedOrders > 0 ? 2f : 1f;
            RobotRepair arriving = Robot;
            workbench.PositionRobot(outside);
            yield return MoveDoor(true, speed);
            if (arriving == null || Robot != arriving)
            {
                yield return MoveDoor(false, speed);
                Phase = session.ActiveOrder != null ? ServiceWindowPhase.InRepair : ServiceWindowPhase.Loading;
                nextArrival = Time.time + 2f;
                sequence = null;
                yield break;
            }
            yield return Convey(outside, platform, speed: speed);
            if (arriving && arriving.TryGetComponent<ZhuzhaCustomer>(out var zhuzha)) zhuzha.Arrive(platform);
            yield return MoveDoor(false, speed);
            Phase = arriving != null && Robot == arriving ? ServiceWindowPhase.AwaitingConversation : ServiceWindowPhase.Loading;
            gestureStarted = Time.time;
            sequence = null;
            RefreshDisplay();
        }

        IEnumerator Dispatch()
        {
            Phase = ServiceWindowPhase.Departing;
            string instance = session.ActiveOrderId;
            int reward = session.NetReward;
            RobotRepair departing = session.ActiveRobot;
            departing.TryGetComponent<ZhuzhaCustomer>(out var zhuzha);
            Speak(departing.IsMira ? departing.MiraFarewell : string.IsNullOrEmpty(displayedOrder.Farewell)
                ? "Работает! Спасибо за помощь." : displayedOrder.Farewell, 8f);
            for (float elapsed = 0f; elapsed < 1.3f; elapsed += Time.deltaTime)
            {
                if (zhuzha) zhuzha.Farewell(elapsed / 1.3f);
                else departing.ShowServiceGesture(elapsed / 1.3f);
                yield return null;
            }
            if (zhuzha) zhuzha.Farewell(1);
            else departing.ShowServiceGesture(0f);
            yield return MoveDoor(true);
            yield return Convey(platform, outside);
            yield return MoveDoor(false);
            if (session.TryDeliverOrder(instance, out string reason))
            {
                lastReceipt = $"ВЫПОЛНЕНО  /  ОПЛАЧЕНО  +{reward} ед.";
                Phase = ServiceWindowPhase.WaitingForNext;
                Paid?.Invoke(displayedOrder, reward);
            }
            else
            {
                yield return MoveDoor(true);
                yield return Convey(outside, platform);
                yield return MoveDoor(false);
                Phase = ServiceWindowPhase.InRepair;
                Speak(reason, 10f, true);
            }
            sequence = null;
        }

        internal void Ring() => signal.Play();

        internal IEnumerator BringSupper(SupperGift gift, bool arriving)
        {
            yield return MoveDoor(true);
            float length = Vector3.Dot(platform.position - outside.position, transform.forward);
            float last = arriving ? 0 : 1;
            BeltDirection = arriving ? 1 : -1;
            motor.Play();
            for (float elapsed = 0; ; elapsed += Time.deltaTime)
            {
                float position = Mathf.SmoothStep(arriving ? 0 : 1, arriving ? 1 : 0, elapsed / transitDuration);
                MoveBelt(length * (position - last));
                if (arriving) gift.Present(position, 0);
                else gift.Depart(position);
                last = position;
                if (elapsed >= transitDuration) break;
                yield return null;
            }
            BeltDirection = 0;
            motor.Stop();
            yield return MoveDoor(false);
        }

        void PrepareParcel()
        {
            parcel ??= new EquipmentParcel(transform, terminal.InstallationPoint);
            parcel.Label(session.SpareDriveOrdered, session.SpareGearOrdered, session.TweezersOrdered);
        }

        internal void RestoreParcel()
        {
            PrepareParcel();
            displayedOrder = session.ActiveOrder;
            HasHeardRequest = displayedOrder != null;
            parcel.SetOn(SmallParcel ? post : platform);
            Phase = ServiceWindowPhase.ParcelReady;
        }

        IEnumerator DeliverParcel()
        {
            Phase = ServiceWindowPhase.ParcelArriving;
            PrepareParcel();
            if (SmallParcel)
            {
                motor.Play();
                yield return new WaitForSeconds(.62f);
                parcel.SetOn(post);
                parcel.Hitbox.enabled = false;
                for (float t = 0; t < 1; t += Time.deltaTime * 2.8f)
                {
                    parcel.Root.position = post.position + Vector3.up * (.39f * (1 - t*t));
                    yield return null;
                }
                motor.Stop();
                parcel.SetOn(post);
                WorkshopAudio.Play(WorkshopSound.ModuleOnMat, .43f, post.position);
            }
            else
            {
                parcel.SetOn(outside);
                parcel.Hitbox.enabled = false;
                yield return MoveDoor(true);
                yield return Convey(outside, platform, parcel.Root);
                yield return MoveDoor(false);
                parcel.SetOn(platform);
            }
            Phase = ServiceWindowPhase.ParcelReady;
            if (!session.ConfirmParcelArrival()) retryArrivalSave = Time.time + 3f;
            sequence = null;
        }

        IEnumerator MoveDoor(bool open, float speed = 1f)
        {
            // Rendered for 0.85 s and 0.425 s travel, each with its own unscaled stop.
            bool fast = speed == 2f;
            gateDrive.clip = fast ? (open ? fastGateOpen : fastGateClose) : (open ? gateOpen : gateClose);
            gateDrive.pitch = (fast ? .425f : .85f) * speed / doorDuration;
            gateDrive.Play();
            float start = DoorOpenness;
            for (float elapsed = 0f; elapsed < doorDuration; elapsed += Time.deltaTime * speed)
            {
                SetDoor(Mathf.Lerp(start, open ? 1f : 0f, Mathf.SmoothStep(0f, 1f, elapsed / doorDuration)));
                yield return null;
            }
            SetDoor(open ? 1f : 0f);
        }

        IEnumerator Convey(Transform from, Transform to, Transform cargo = null, float speed = 1f)
        {
            bool movingRobot = cargo == null;
            if (movingRobot)
            {
                if (Robot == null) yield break;
                workbench.PositionRobot(from);
                cargo = Robot.transform;
            }
            Vector3 start = cargo.position;
            Vector3 travel = to.position - from.position;
            BeltDirection = Vector3.Dot(travel, transform.forward) >= 0f ? 1f : -1f;
            motor.Play();
            for (float elapsed = 0f; elapsed < transitDuration; elapsed += Time.deltaTime * speed)
            {
                if (cargo == null) { BeltDirection = 0f; motor.Stop(); yield break; }
                Vector3 position = start + travel * Mathf.SmoothStep(0f, 1f, elapsed / transitDuration);
                MoveBelt(Vector3.Dot(position - cargo.position, transform.forward));
                cargo.position = position;
                if (movingRobot) workbench.SynchronizeRobotPhysics();
                yield return null;
            }
            if (cargo != null)
            {
                MoveBelt(Vector3.Dot(start + travel - cargo.position, transform.forward));
                if (movingRobot) workbench.PositionRobot(to);
                else cargo.position = start + travel;
            }
            BeltDirection = 0f;
            motor.Stop();
        }

        void MoveBelt(float distance)
        {
            beltOffset += distance;
            for (int i = 0; i < beltSlats.Length; i++)
            {
                Vector3 p = slatOrigins[i];
                float rear = -1f - beltExtension;
                p.z = post ? Mathf.Repeat(p.z + beltOffset, 6f) - 6f
                    : Mathf.Repeat(p.z + beltOffset - rear, 2.2f + beltExtension) + rear;
                beltSlats[i].localPosition = p;
            }
            foreach (Transform roller in rollers) roller.Rotate(Vector3.up, distance / .11f * Mathf.Rad2Deg);
        }

        void SetDoor(float amount)
        {
            DoorOpenness = amount;
            shutter.localPosition = shutterClosed + Vector3.up * (amount * doorTravel);
        }

        void Speak(string line, float duration, bool service = false)
        {
            SpeechText = (service ? "C-07" : displayedOrder?.ClientName) + " · " + line;
            speechUntil = Time.time + duration;
        }

        void RefreshDisplay()
        {
            string state, details;
            Color light = new(.24f, .8f, .8f);
            if (!session.IsProgressReady)
            {
                state = "ЗАГРУЗКА ПРИОСТАНОВЛЕНА";
                details = session.SaveStatus + "\nНажмите на кнопку, чтобы повторить загрузку";
                light = new Color(1f, .35f, .12f);
            }
            else if (session.IsBorisWalking)
            {
                state = "ПОДГОТОВКА К ОТКРЫТИЮ";
                details = WalkStatus;
                light = new Color(1f, .65f, .22f);
            }
            else if (session.IsIntroductionPending)
            {
                state = Phase is ServiceWindowPhase.Loading or ServiceWindowPhase.InRepair ? "ПРИЁМ ЗАКРЫТ" : "ДОСТАВКА";
                details = Phase switch
                {
                    ServiceWindowPhase.Loading => CanStartIntroduction
                        ? "Борис · нет связи" : "Включите основной свет у двери.",
                    ServiceWindowPhase.Arriving => "Дождитесь остановки ленты.",
                    ServiceWindowPhase.AwaitingConversation or ServiceWindowPhase.AwaitingPickup
                        => "Борис прибыл · откройте карточку",
                    _ => "Борис · в работе\nСтанция и комплект у верстака."
                };
            }
            else if (Phase == ServiceWindowPhase.Arriving || Phase == ServiceWindowPhase.Departing)
            {
                state = Phase == ServiceWindowPhase.Arriving ? "ПРИБЫВАЕТ ПОСЕТИТЕЛЬ" : "СЧАСТЛИВОГО ПУТИ!";
                details = "";
                light = new Color(1f, .6f, .15f);
            }
            else if (Phase == ServiceWindowPhase.ParcelArriving || Phase == ServiceWindowPhase.ParcelReady || IsCarryingParcel)
            {
                state = session.TweezersOrdered ? session.TweezersPaymentDue > 0
                    ? $"ПИНЦЕТ · ВЫЧЕТ {session.TweezersPaymentDue}" : "ПИНЦЕТ · ОПЛАЧЕНО"
                    : session.SpareGearOrdered ? $"ШЕСТЕРНЯ · {WorkshopSession.BobGearPrice} ПРИ УСТАНОВКЕ"
                    : session.SpareDriveOrdered && session.DrivePaymentDue > 0
                    ? $"СНАБЖЕНИЕ · ВЫЧЕТ {session.DrivePaymentDue}" : "СНАБЖЕНИЕ · ОПЛАЧЕНО";
                details = ParcelStatus;
                light = new Color(1f, .65f, .22f);
            }
            else if (session.Ending != ShiftEnding.None)
            {
                bool open = session.Ending == ShiftEnding.Close;
                state = open ? "ПРИЁМ ОТКРЫТ" : "ПРИЁМ ЗАКРЫТ";
                details = open ? lastReceipt : "До завтра!";
                light = open ? new Color(.35f, 1, .5f) : new Color(.43f, .21f, .08f);
            }
            else if (Phase == ServiceWindowPhase.WaitingForNext || Phase == ServiceWindowPhase.Loading)
            {
                state = session.UsesIntroductionProfile ? "ПРИЁМ ОТКРЫТ" : "ОКНО СВОБОДНО";
                if (session.UsesIntroductionProfile) light = new Color(.35f, 1f, .5f);
                details = session.EquipmentOfferPending
                    ? lastReceipt + "\nДоступна паяльная станция"
                    : lastReceipt;
                if (CanCallVisitor) details += "\nВызвать · " + session.OfferedOrder.ClientName;
            }
            else
            {
                bool onPlatform = session.ActiveOrder != null && session.Transport.IsAtDelivery && !session.Transport.IsCarrying;
                bool ready = session.CanDeliverOrder(out string reason);
                state = session.ActiveOrder == null ? "ПОСЕТИТЕЛЬ ЖДЁТ" : ready ? "ГОТОВ К ВЫДАЧЕ" : "НА ОБСЛУЖИВАНИИ";
                details = displayedOrder == null ? "" : $"{displayedOrder.ClientName}  /  {displayedOrder.Reward} ед.\n\n"
                    + (HasHeardRequest ? displayedOrder.Symptom : "Откройте карточку");
                if (onPlatform) details = ready ? "Готов к выдаче"
                    : reason;
                if (ready) light = new Color(.35f, 1f, .5f);
            }
            if (session.ParcelPending && !HasParcel && !IsBusy && session.IsProgressReady)
                details = ParcelStatus;
            if (stateLabel.text != state) stateLabel.text = state;
            if (contractLabel.text != details) contractLabel.text = details;
            if (session.Arrival != null)
            {
                Supply ??= new TerminalSupply(transform, stateLabel, contractLabel, indicator);
                Supply.Display(TerminalReady, session.IsBorisWalking);
                if (!TerminalReady) light = Supply.Signal;
            }
            if (buttonLabel != null)
            {
                string action = CardAvailable ? "КАРТОЧКА"
                    : session.Ending == ShiftEnding.Close ? session.Epilogue != null && session.Epilogue.CanClose ? "ЗАКРЫТЬ" : "ОЖИДАНИЕ"
                    : session.Ending != ShiftEnding.None ? "ЗАКРЫТО"
                    : HasParcel ? "ПОСТАВКА"
                    : Supply != null && !TerminalReady && Phase == ServiceWindowPhase.Loading ? "ВЫДАЧА"
                    : CanCallVisitor ? "ВЫЗВАТЬ"
                    : session.IsBorisWalking || IsBusy ? "ОЖИДАНИЕ" : session.IsIntroductionPending ? "РЕМОНТ" : "ОТПРАВИТЬ";
                if (buttonLabel.text != action) buttonLabel.text = action;
            }
            lightProperties.SetColor("_BaseColor", light);
            lightProperties.SetColor("_EmissionColor", light * 1.5f);
            indicator.SetPropertyBlock(lightProperties);
        }

        static AudioClip MakeSound(bool loop)
        {
            const int rate = 16000;
            float[] samples = new float[loop ? rate : rate / 2];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                samples[i] = loop ? .09f * Mathf.Sin(2f * Mathf.PI * 80f * t)
                    + .025f * Mathf.Sin(2f * Mathf.PI * 240f * t) * Mathf.Sin(2f * Mathf.PI * 32f * t)
                    : .22f * Mathf.Sin(2f * Mathf.PI * (t < .16f ? 660f : 880f) * t)
                        * Mathf.Exp(-12f * (t < .16f ? t : t - .16f));
            }
            AudioClip clip = AudioClip.Create(loop ? "Window motor" : "Window bell", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void StopSequence()
        {
            if (sequence != null) StopCoroutine(sequence);
            sequence = null;
            BeltDirection = 0f;
            if (motor != null) motor.Stop();
            if (gateDrive != null) gateDrive.Stop();
        }

        void OnDisable()
        {
            if (!Application.isPlaying) return;
            StopSequence();
            parcel?.Hide();
            if (Robot != null)
            {
                Robot.ResetServicePose();
                if (Phase == ServiceWindowPhase.Arriving || Phase == ServiceWindowPhase.Departing)
                    workbench.PositionRobot(platform);
            }
            if (shutter != null) SetDoor(0f);
            speechUntil = 0;
            if (session != null && session.ActiveOrder != null)
                Phase = ServiceWindowPhase.InRepair;
            else if (Phase == ServiceWindowPhase.Arriving && Robot != null)
                Phase = ServiceWindowPhase.AwaitingConversation;
            else if (Phase == ServiceWindowPhase.Arriving || Phase == ServiceWindowPhase.Departing
                     || Phase == ServiceWindowPhase.ParcelArriving || Phase == ServiceWindowPhase.ParcelReady
                     || Phase == ServiceWindowPhase.ParcelCarried)
                Phase = ServiceWindowPhase.Loading;
        }

        void OnDestroy()
        {
            if (bellClip != null) Destroy(bellClip);
            if (motorClip != null) Destroy(motorClip);
            parcel?.Dispose();
            Supply?.Dispose();
        }
    }
}
