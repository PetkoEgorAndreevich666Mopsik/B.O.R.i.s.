using UnityEngine;
using UnityEngine.InputSystem;

namespace BORis
{
    // One instance per coastal scene. The shared materials are never edited at runtime.
    public sealed class CoastalWeather : MonoBehaviour
    {
        [SerializeField, Min(1)] float secondsPerHour = 115;
        [SerializeField, Min(10)] float weatherInterval = 110;
        static readonly int SkyState = Shader.PropertyToID("_BorisSky");
        static readonly int SunDir = Shader.PropertyToID("_BorisSun");
        static readonly float[] Fronts = { 0, .35f, .86f, .52f, 1, .2f };
        float hour=18.5f, elapsed, hold;
        int front;
        Light sun, daylight;
        Color originalAmbient;
        UnityEngine.UI.Text clock;
        WorkshopSession session;
        CoastalGeometry geometry;
        InteractionController player;
        ParticleSystem rain;
        bool previewFront;
        int minute=-1;
        public float Hour => hour;
        public float Storm { get; private set; }

        [System.Serializable]
        public struct State
        {
            public bool started;
            public float hour, elapsed, storm;
            public int front;
        }

        bool started;
        public State Current => new State { started=started, hour=hour, elapsed=elapsed, storm=Storm, front=front };

        internal State Restore(State state)
        {
            if (state.started && state.hour >= 8 && state.hour < 24 && state.elapsed >= 0
                && state.elapsed < weatherInterval && state.storm >= 0 && state.storm <= 1
                && state.front >= 0 && state.front < Fronts.Length)
            {
                started = true;
                hour = state.hour;
                elapsed = state.elapsed;
                front = state.front;
                Storm = state.storm;
            }
            return Current;
        }

        void Start()
        {
            sun=RenderSettings.sun;
            originalAmbient=RenderSettings.ambientLight;
            clock=transform.Find("Workshop/Shift clock").GetComponentInChildren<UnityEngine.UI.Text>();
            session=FindAnyObjectByType<WorkshopSession>();
            // In the title scene the workshop player stays inactive until Continue.
            player=FindAnyObjectByType<InteractionController>(FindObjectsInactive.Include);
            daylight=session.Opening.transform.Find("Diffuse daylight from glazing").GetComponent<Light>();
            rain=GetComponentInChildren<ParticleSystem>();
            C07Workshop.Install(this,session);
            geometry = new CoastalGeometry(transform,session.Opening);
            Apply();
        }

        void Update()
        {
            if (!session.isActiveAndEnabled || !session.IsProgressReady || !session.Opening.HasStartedShift || Time.timeScale==0) return;
            bool checkpoint = !started;
            started = true;
            // Let dusk settle over the quay during the last delivery, even in a short trial.
            float rate = session.Ending >= ShiftEnding.Supper && hour < 19.75f ? .045f : 1f / secondsPerHour;
            hour=Mathf.Min(23.98f,hour+Time.deltaTime*rate);
            elapsed+=Time.deltaTime;
            if(elapsed>=weatherInterval) NextFront();
            Storm=Mathf.MoveTowards(Storm,Fronts[front],Time.deltaTime/(previewFront ? 1.25f : 22f));
            if (Storm == Fronts[front]) previewFront = false;
            var keys=Keyboard.current;
            bool free=keys!=null && !player.IsAtWorkbench && !player.IsAtEquipmentShop && !player.IsAtOrderDesk
                && !player.ReadingCard && !player.ReadingJournal && session.Arrival?.BlocksInput != true && !session.IsBorisWalking
                && !session.Transport.IsCarrying && !session.Window.IsBusy && !session.Window.IsCarryingParcel;
            hold=free && !session.FirstShiftDemo && keys.nKey.isPressed?hold+Time.deltaTime:0;
            bool newDay = hold >= 1.2f;
            if(newDay)
            {
                hold=-100; // require release before another day can start
                hour=8;
                checkpoint = true;
                NextFront();
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(free && keys.f6Key.wasPressedThisFrame)
            {
                NextFront();
                previewFront = true;
                checkpoint = true;
            }
            if(free && keys.f7Key.wasPressedThisFrame)
            {
                hour=hour<12?13:hour<17?18.5f:hour<20?22:8;
                checkpoint = true;
            }
#endif
            session.UpdateWeather(Current, checkpoint, newDay);
            Apply();
        }

        void LateUpdate()
        {
            // The curtain motor also runs before the shift starts.
            if (session == null || !session.IsProgressReady) return;
            float aperture = session.Opening.CurtainProgress;
            float natural = Mathf.Clamp01(1 - Mathf.InverseLerp(18.5f,20.6f,hour)) * (1 - .63f*Storm);
            daylight.intensity = aperture * (.12f + 4.65f*natural);
            float bounce = Mathf.Max(session.Opening.MainLightOn ? 1f : 0f, aperture * natural);
            RenderSettings.ambientLight = Color.Lerp(new Color(.125f,.131f,.14f), new Color(.361f,.361f,.356f), bounce);
        }

        void NextFront()
        {
            front=(front+1)%Fronts.Length;
            elapsed=0;
            previewFront=false;
        }

        void Apply()
        {
            int m=(int)(hour*60);
            if(m!=minute)
            {
                minute=m;
                clock.text=$"{m/60:00}:{m%60:00}";
            }
            // The strip of sea framed by the glazing is to the west. Grazing
            // sunlight reaches the bench well before the last minutes of dusk.
            float sunAngle=(19.12f-hour)*.095f;
            Vector3 direction=new Vector3(-.413f,Mathf.Sin(sunAngle),.907f*Mathf.Cos(sunAngle)).normalized;
            float day=Mathf.InverseLerp(18.5f,14,hour);
            float night=Mathf.SmoothStep(0,1,Mathf.InverseLerp(18.5f,20.6f,hour));
            Shader.SetGlobalVector(SkyState,new Vector4(day,night,Storm,1));
            Shader.SetGlobalVector(SunDir,direction);
            sun.transform.rotation=Quaternion.LookRotation(-direction);
            sun.intensity=(1.48f+day*.45f)*(1-night)*(1-.9f*Storm);
            sun.color=Color.Lerp(new Color(1,.64f,.35f),new Color(1,.94f,.82f),day);
            daylight.color=Color.Lerp(sun.color,new Color(.28f,.42f,.66f),Mathf.Max(Storm,night));

            var emission=rain.emission;
            emission.rateOverTime=1150*Mathf.InverseLerp(.4f,1,Storm);
        }

        void OnDestroy() => geometry?.Dispose();

        void OnDisable()
        {
            Shader.SetGlobalVector(SkyState,Vector4.zero);
            if(sun) RenderSettings.ambientLight=originalAmbient;
        }
    }
}
