using UnityEngine;

namespace BORis
{
    public sealed class WorkshopOpening : MonoBehaviour
    {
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
        [SerializeField] Curtain[] curtains;
        [SerializeField] Light daylight;
        [SerializeField, Min(0f)] float daylightIntensity = 1.3f;
        bool curtainsOpen;
        float curtainProgress;

        public Transform CorridorStart => corridorStart;
        public WorkshopDoor EntryDoor => entryDoor;
        public bool HasStartedShift { get; private set; }

        public void Prepare(bool firstArrival)
        {
            gameObject.SetActive(true);
            entryDoor.enabled = true;
            HasStartedShift = !firstArrival;
            mainLight.Set(!firstArrival);
            benchLight.Set(!firstArrival);
            windowLight.Set(!firstArrival);
            if (signs != null)
            {
                calibrationLight.Set(false);
                stockLight.Set(false);
            }
            curtainsOpen = !firstArrival;
            curtainProgress = curtainsOpen ? 1f : 0f;
            ApplyCurtains();
        }

        public string ActionFor(Collider target)
        {
            if (!isActiveAndEnabled || target == null) return "";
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
            if (target == curtainControl) return true;
            foreach (var curtain in curtains)
                if (target.transform == curtain.panel) return true;
            return false;
        }

        public void Interact(Collider target)
        {
            if (target == mainLight.control)
            {
                mainLight.Set(!mainLight.IsOn);
                HasStartedShift |= mainLight.IsOn;
            }
            else if (target == benchLight.control) benchLight.Set(!benchLight.IsOn);
            else if (target == windowLight.control) windowLight.Set(!windowLight.IsOn);
            else if (signs != null && target == calibrationLight.control) calibrationLight.Set(!calibrationLight.IsOn);
            else if (signs != null && target == stockLight.control) stockLight.Set(!stockLight.IsOn);
            else if (IsCurtain(target)) curtainsOpen = !curtainsOpen;
            WorkshopAudio.Play(WorkshopSound.UiClick, .3f, target.transform.position);
        }

        void Update()
        {
            float target = curtainsOpen ? 1f : 0f;
            if (curtainProgress == target) return;
            curtainProgress = Mathf.MoveTowards(curtainProgress, target, Time.deltaTime / .8f);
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
