using UnityEngine;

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

            public bool IsOn => lights[0].enabled;

            public void Set(bool on)
            {
                foreach (Light light in lights) light.enabled = on;
                if (indicator != null) indicator.SetActive(on);
                if (fixtureGlow != null) fixtureGlow.SetActive(on);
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
        Transform benchRocker;
        Material switchInk;
        BenchLampMount lampMount;
        float flick;
        [SerializeField] Curtain[] curtains;
        [SerializeField] Light daylight;
        [SerializeField, Min(0f)] float daylightIntensity = 1.3f;
        bool curtainsOpen;
        float curtainProgress;
        WorkshopDoor balcony;
        VentilationSwitch ventilation;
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
            SetRocker();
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
                SetRocker();
            }
            SetOutletFeed(outlets);
        }

        internal void SetOutletFeed(bool on)
        {
            if (ventilation) ventilation.SetFeed(on);
        }

        internal void SetLightingFeed(bool on, ref int saved)
        {
            lightingIsolated = !on;
            var groups = new[] { mainLight, benchLight, windowLight, calibrationLight, stockLight };
            if (!on) saved = 0;
            for (int i=0; i<groups.Length; i++)
            {
                if (!on && groups[i].IsOn) saved |= 1<<i;
                groups[i].Set(on && (saved & (1<<i)) != 0);
            }
            SetRocker();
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
                PlaceBenchSwitch();
                calibrationLight.Set(false);
                stockLight.Set(false);
                balcony = System.Array.Find(FindObjectsByType<WorkshopDoor>(), door => door != entryDoor);
                ventilation = FindAnyObjectByType<VentilationSwitch>();
                AwaitingBoris = introductionPending;
                if (balcony != null) balcony.enabled = !AwaitingBoris;
                if (reveal == null)
                {
                    reveal = gameObject.AddComponent<CoastReveal>();
                    reveal.Prepare(this, curtainControl.GetComponent<Renderer>().sharedMaterial);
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
            calibrationLight.Set(!lightingIsolated && state.calibrationLight);
            stockLight.Set(!lightingIsolated && state.stockLight);
            SetRocker();
            if (ventilation != null) ventilation.SetPower(state.ventilation);
            entryDoor.RestorePosition(state.entrance);
            if (balcony != null) balcony.RestorePosition(!AwaitingBoris && state.balconyOpen ? 1 : 0);
            curtainsOpen = !AwaitingBoris && state.curtainsOpen;
            curtainProgress = curtainsOpen ? 1f : 0f;
            ApplyCurtains();
        }

        void PlaceBenchSwitch()
        {
            if (lampMount != null) { SetRocker(); return; }
            var housing = benchLight.control.transform.parent;
            var table = FindAnyObjectByType<Workbench>().transform;
            var roof = GameObject.Find("Roof").GetComponent<Renderer>();
            lampMount = new BenchLampMount(table, roof, housing);
            GameObject.Find("Switch legend bench").SetActive(false);
            benchRocker = housing.Find("Rocker");
            benchRocker.localScale = new(.09f, .097f, .027f);
            var mark = new GameObject("Lamp symbol").AddComponent<LineRenderer>();
            mark.transform.SetParent(benchRocker, false);
            mark.useWorldSpace = false;
            mark.transform.localScale = new(1f / .09f, 1f / .097f, 1f / .027f);
            switchInk = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            switchInk.EnableKeyword("_EMISSION");
            switchInk.SetFloat("_Cull", 0);
            switchInk.SetFloat("_Smoothness", .27f);
            mark.sharedMaterial = switchInk;
            var paint = new MaterialPropertyBlock();
            paint.SetColor("_BaseColor", new Color(.99f, .42f, .065f));
            paint.SetColor("_EmissionColor", new Color(.12f, .027f, .002f));
            benchRocker.GetComponent<Renderer>().sharedMaterial = switchInk;
            benchRocker.GetComponent<Renderer>().SetPropertyBlock(paint);
            paint.SetColor("_BaseColor", new Color(1, .72f, .19f));
            paint.SetColor("_EmissionColor", new Color(1.2f, .82f, .36f));
            mark.SetPropertyBlock(paint);
            mark.widthMultiplier = .0056f;
            mark.numCornerVertices = 3;
            mark.numCapVertices = 2;
            mark.positionCount = 17;
            for (int i = 0; i <= 12; i++)
            {
                float angle = Mathf.Lerp(-2.34f, 2.34f, i / 12f);
                mark.SetPosition(i, new(.019f * Mathf.Sin(angle), .007f + .019f * Mathf.Cos(angle), .018f));
            }
            mark.SetPosition(13, new(.009f, -.015f, .015f));
            mark.SetPosition(14, new(-.009f, -.015f, .015f));
            mark.SetPosition(15, new(-.009f, -.024f, .015f));
            mark.SetPosition(16, new(.009f, -.024f, .015f));
            SetRocker();
        }

        void OnDestroy()
        {
            lampMount?.Dispose();
            if (switchInk != null) Destroy(switchInk);
        }

        void SetRocker()
        {
            if (benchRocker != null)
                benchRocker.localRotation = Quaternion.Euler(benchLight.IsOn ? 13 : -13, 0, 0);
        }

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
                if (target == benchLight.control) return signs.Read(benchLight.IsOn ? "bench.off" : "bench.on");
                if (target == windowLight.control) return signs.Read(windowLight.IsOn ? "window.off" : "window.on");
                if (target == calibrationLight.control) return signs.Read(calibrationLight.IsOn ? "tools.off" : "tools.on");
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
                SetRocker();
                if (lampMount != null) flick = .86f;
            }
            else if (target == windowLight.control) windowLight.Set(!windowLight.IsOn);
            else if (signs != null && target == calibrationLight.control) calibrationLight.Set(!calibrationLight.IsOn);
            else if (signs != null && target == stockLight.control) stockLight.Set(!stockLight.IsOn);
            else if (IsCurtain(target)) curtainsOpen = !curtainsOpen;
            WorkshopAudio.Play(WorkshopSound.UiClick, .3f, target.transform.position);
        }

        void Update()
        {
            if (flick > 0f)
            {
                flick = Mathf.Max(0, flick - Time.deltaTime);
                float t = .86f - flick;
                lampMount.Swing(-1.05f * Mathf.Sin(t * 9) * flick * flick);
            }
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
