using UnityEngine;
using UnityEngine.InputSystem;

namespace BORis
{
    public sealed class WorkshopOpening : MonoBehaviour
    {
        [System.Serializable]
        public struct SavedState
        {
            // Older profiles use Prepare's stage-specific lighting defaults.
            public bool captured, mainLight, benchLight, windowLight, calibrationLight, stockLight;
            public bool ventilation, curtainsOpen, balconyOpen;
            public int entrance;
        }

        [System.Serializable]
        sealed class Circuit
        {
            public Collider control;
            public Light[] lights;
            public GameObject indicator;
            public GameObject fixtureGlow;
            [System.NonSerialized] public GameObject ceilingGlass;

            public bool IsOn => lights[0].enabled;

            public void Set(bool on)
            {
                foreach (Light light in lights) light.enabled = on;
                if (indicator != null) indicator.SetActive(on);
                if (fixtureGlow != null) fixtureGlow.SetActive(on);
                if (ceilingGlass != null) ceilingGlass.SetActive(on);
            }
        }

        [System.Serializable]
        sealed class Curtain
        {
            public Transform panel;
            public float closedZ;
            public float openZ;
            public float openWidth;
        }

        [SerializeField] Transform corridorStart;
        [SerializeField] WorkshopDoor entryDoor;
        [SerializeField] Circuit mainLight;
        [SerializeField] Circuit benchLight;
        [SerializeField] Circuit windowLight;
        [SerializeField] Circuit calibrationLight;
        [SerializeField] Circuit stockLight;
        [SerializeField] WorkshopSigns signs;
        [SerializeField] Collider curtainControl;
        public float CurtainProgress => curtainProgress;
        public bool MainLightOn => mainLight.IsOn;
        internal Collider MainSwitch => mainLight.control;
        internal Light BenchLamp => benchLight.lights[0];
        internal Collider BenchSwitch => benchLight.control;
        internal bool LightingPowered => !lightingIsolated;
        BenchLampMount lampMount;
        [SerializeField] Curtain[] curtains;
        [SerializeField] Light daylight;
        [SerializeField, Min(0f)] float daylightIntensity = 1.3f;
        bool curtainsOpen;
        float curtainProgress;
        WorkshopDoor balcony;
        VentilationSwitch ventilation;
        internal bool ExtractorRunning => ventilation && ventilation.DrawingPower;
        public bool AwaitingBoris { get; private set; }
        CoastReveal reveal;

        public Transform CorridorStart => corridorStart;
        public WorkshopDoor EntryDoor => entryDoor;
        internal WorkshopDoor Balcony => balcony;
        public bool HasStartedShift { get; private set; }

        internal void CloseReception()
        {
            windowLight.Set(false);
            benchLight.Set(!lightingIsolated);
        }

        bool holdCurtainsOpen;
        bool lightingIsolated;

        internal void RestoreFeeds(bool lighting, bool outlets)
        {
            lightingIsolated = !lighting;
            if (lightingIsolated)
            {
                mainLight.Set(false);
                benchLight.Set(false);
                windowLight.Set(false);
                calibrationLight.Set(false);
                stockLight.Set(false);
                CancelPull();
            }
            SetOutletFeed(outlets);
        }

        internal void SetOutletFeed(bool on)
        {
            if (ventilation) ventilation.SetFeed(on);
        }

        internal void SetLightingFeed(bool on, ref int saved)
        {
            CancelPull();
            lightingIsolated = !on;
            var groups = new[] { mainLight, benchLight, windowLight, calibrationLight, stockLight };
            if (!on) saved = 0;
            for (int i=0; i<groups.Length; i++)
            {
                if (!on && groups[i].IsOn) saved |= 1<<i;
                groups[i].Set(on && (saved & (1<<i)) != 0 && (lampMount == null || groups[i] != calibrationLight));
            }
        }

        internal void ReserveBalcony(bool reserved)
        {
            holdCurtainsOpen = reserved;
            if (reserved) curtainsOpen = true;
        }

        public void Prepare(bool firstArrival, bool introductionPending = false)
        {
            gameObject.SetActive(true);
            entryDoor.enabled = true;
            HasStartedShift = !firstArrival;
            mainLight.Set(!firstArrival);
            benchLight.Set(!firstArrival);
            windowLight.Set(!firstArrival);
            if (signs != null)
            {
                CancelPull();
                calibrationLight.Set(false);
                stockLight.Set(false);
                balcony = System.Array.Find(FindObjectsByType<WorkshopDoor>(), door => door != entryDoor);
                ventilation = FindAnyObjectByType<VentilationSwitch>();
                AwaitingBoris = introductionPending;
                if (balcony != null) balcony.enabled = !AwaitingBoris;
                if (reveal == null)
                {
                    reveal = gameObject.AddComponent<CoastReveal>();
                    reveal.Prepare(this);
                }
            }
            curtainsOpen = !firstArrival && !AwaitingBoris;
            curtainProgress = curtainsOpen ? 1f : 0f;
            ApplyCurtains();
        }

        internal SavedState Capture() => new()
        {
            captured = true,
            mainLight = mainLight.IsOn, benchLight = benchLight.IsOn, windowLight = windowLight.IsOn,
            calibrationLight = calibrationLight.IsOn, stockLight = stockLight.IsOn,
            ventilation = ventilation != null && ventilation.SwitchOn,
            entrance = entryDoor.SavedPosition,
            // Even during the reveal, the view is locked until reception is committed.
            curtainsOpen = !AwaitingBoris && curtainsOpen,
            balconyOpen = !AwaitingBoris && balcony != null && balcony.SavedPosition != 0
        };

        internal void Restore(SavedState state)
        {
            if (!state.captured) return;
            mainLight.Set(!lightingIsolated && state.mainLight);
            benchLight.Set(!lightingIsolated && state.benchLight);
            windowLight.Set(!lightingIsolated && state.windowLight);
            CancelPull();
            calibrationLight.Set(lampMount == null && !lightingIsolated && state.calibrationLight);
            stockLight.Set(!lightingIsolated && state.stockLight);
            if (ventilation != null) ventilation.SetPower(state.ventilation);
            entryDoor.RestorePosition(state.entrance);
            if (balcony != null) balcony.RestorePosition(!AwaitingBoris && state.balconyOpen ? 1 : 0);
            curtainsOpen = !AwaitingBoris && state.curtainsOpen;
            curtainProgress = curtainsOpen ? 1f : 0f;
            ApplyCurtains();
        }

        // Preserve the serialized circuit roots so old profiles, ambience,
        // inspection occluders and weather still refer to the same instances.
        internal void InstallFixtures(BenchLampMount mount, Transform grip, Light[] extraMain,
            Transform ceilingGlass, Transform strip)
        {
            lampMount = mount;
            var housing = benchLight.control.transform.parent;
            var handle = benchLight.control.transform;
            handle.SetParent(grip, false);
            handle.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            handle.localScale = Vector3.one;
            handle.GetComponent<Renderer>().enabled = false;
            ((BoxCollider)benchLight.control).size = new(.094f,.152f,.094f);
            housing.gameObject.SetActive(false);
            benchLight.indicator = null;

            // Keep just the task lamp on the pull. The under-shelf source
            // and its luminous lens now follow the stock switch together.
            int n = mainLight.lights.Length;
            System.Array.Resize(ref mainLight.lights, n + extraMain.Length);
            extraMain.CopyTo(mainLight.lights, n);
            mainLight.ceilingGlass = ceilingGlass.gameObject;
            mainLight.Set(mainLight.IsOn);
            strip.SetParent(stockLight.fixtureGlow.transform, true);
            System.Array.Resize(ref stockLight.lights, stockLight.lights.Length + 1);
            stockLight.lights[^1] = benchLight.lights[1];
            System.Array.Resize(ref benchLight.lights, 1);
            stockLight.Set(stockLight.IsOn);
            calibrationLight.Set(false);
        }

        internal Light ShelfSource => lampMount == null ? benchLight.lights[1] : stockLight.lights[^1];

        internal void PressControl(Collider target, InputControl source = null)
        {
            if (target != benchLight.control || lampMount == null) Interact(target);
            else if (!lightingIsolated) lampMount.Grab(source);
        }

        internal bool MoveLampCord()
        {
            if (lampMount == null || !lampMount.Held) return false;
            if (lampMount.Pull()) Interact(benchLight.control);
            return true;
        }

        internal void CancelPull() => lampMount?.Reset();

        void OnDisable() => CancelPull();

        internal void RevealCoast()
        {
            if (!AwaitingBoris || curtainsOpen) return;
            curtainsOpen = true;
            WorkshopAudio.Play(WorkshopSound.UiClick, .47f, reveal.Button);
            reveal.RunMotor();
        }

        // Opening the curtains and opening reception share a single durable
        // checkpoint. A failed final write must leave the original repair playable.
        internal void ResetCoast()
        {
            if (!AwaitingBoris) return;
            curtainsOpen = false;
            curtainProgress = 0f;
            ApplyCurtains();
        }

        internal void CompleteIntroduction()
        {
            if (!AwaitingBoris) return;
            AwaitingBoris = false;
            if (balcony != null) balcony.enabled = true;
        }

        public string ActionFor(Collider target)
        {
            if (!isActiveAndEnabled || target == null) return "";
            if (lightingIsolated && IsLight(target)) return "Нет питания · C-07";
            if (Locked(target) || holdCurtainsOpen && IsCurtain(target)) return "";
            if (signs != null)
            {
                if (target == mainLight.control) return signs.Read(mainLight.IsOn ? "main.off" : "main.on");
                if (target == benchLight.control && lampMount != null)
                    return benchLight.IsOn ? "Потянуть шнур вниз · погасить лампу" : "Потянуть шнур вниз · зажечь лампу";
                if (target == benchLight.control) return signs.Read(benchLight.IsOn ? "bench.off" : "bench.on");
                if (target == windowLight.control) return signs.Read(windowLight.IsOn ? "window.off" : "window.on");
                if (target == calibrationLight.control && lampMount == null) return signs.Read(calibrationLight.IsOn ? "tools.off" : "tools.on");
                if (target == stockLight.control) return signs.Read(stockLight.IsOn ? "stock.off" : "stock.on");
                return IsCurtain(target) ? signs.Read(curtainsOpen ? "curtains.off" : "curtains.on") : "";
            }
            if (target == mainLight.control) return mainLight.IsOn ? "Выключить основной свет" : "Включить основной свет";
            if (target == benchLight.control) return benchLight.IsOn ? "Выключить лампу верстака" : "Включить лампу верстака";
            if (target == windowLight.control) return windowLight.IsOn ? "Выключить лампу окна" : "Включить лампу окна";
            if (IsCurtain(target)) return curtainsOpen ? "Закрыть шторы" : "Открыть шторы";
            return "";
        }

        bool IsCurtain(Collider target)
        {
            if (target == curtainControl || reveal != null && target == reveal.Pendant) return true;
            foreach (var curtain in curtains)
                if (target.transform == curtain.panel) return true;
            return false;
        }

        bool IsLight(Collider target) => target==mainLight.control || target==benchLight.control ||
            target==windowLight.control || target==calibrationLight.control || target==stockLight.control;

        bool Locked(Collider target) => lightingIsolated && IsLight(target) || AwaitingBoris && (IsCurtain(target)
            || balcony != null && target.GetComponentInParent<WorkshopDoor>() == balcony);

        public void Interact(Collider target)
        {
            if (Locked(target) || holdCurtainsOpen && IsCurtain(target)) return;
            if (target == mainLight.control)
            {
                mainLight.Set(!mainLight.IsOn);
                HasStartedShift |= mainLight.IsOn;
            }
            else if (target == benchLight.control)
            {
                benchLight.Set(!benchLight.IsOn);
                if (lampMount != null)
                {
                    WorkshopAudio.Play(WorkshopSound.LatchSnap, .32f, target.transform.position);
                    return;
                }
            }
            else if (target == windowLight.control) windowLight.Set(!windowLight.IsOn);
            else if (signs != null && lampMount == null && target == calibrationLight.control) calibrationLight.Set(!calibrationLight.IsOn);
            else if (signs != null && target == stockLight.control) stockLight.Set(!stockLight.IsOn);
            else if (IsCurtain(target))
            {
                curtainsOpen = !curtainsOpen;
                if (reveal) reveal.PressSwitch();
            }
            WorkshopAudio.Play(WorkshopSound.UiClick, .3f, target.transform.position);
        }

        void Update()
        {
            if (Time.timeScale == 0 && lampMount != null && lampMount.Held) CancelPull();
            lampMount?.Tick();
            float target = curtainsOpen ? 1f : 0f;
            if (curtainProgress == target) return;
            curtainProgress = Mathf.MoveTowards(curtainProgress, target, Time.deltaTime / (AwaitingBoris ? 2.6f : .8f));
            ApplyCurtains();
        }

        void ApplyCurtains()
        {
            float progress = Mathf.SmoothStep(0f, 1f, curtainProgress);
            foreach (Curtain curtain in curtains)
            {
                Vector3 position = curtain.panel.localPosition;
                position.z = Mathf.Lerp(curtain.closedZ, curtain.openZ, progress);
                curtain.panel.localPosition = position;
                curtain.panel.localScale = new Vector3(1f, 1f, Mathf.Lerp(1f, curtain.openWidth, progress));
            }
            daylight.intensity = daylightIntensity * progress;
            daylight.enabled = progress > 0f;
        }
    }
}
