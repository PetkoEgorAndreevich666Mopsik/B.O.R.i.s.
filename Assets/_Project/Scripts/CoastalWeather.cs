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
        static readonly float[] Fronts = { 0, .35f, .86f, .52f, 1, .2f, .31f, .58f };
        float hour=18.5f, elapsed, hold;
        int front, sequence;
        float restoredWet;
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
        public float Fog { get; private set; }
        public float Snow { get; private set; }
        public float Night => sky.Night;
        internal float LunarDay => sky.LunarDay;
        CoastSky sky;
        HarborModels harbour;
        CoastAtmosphere atmosphere;
        CoastArchitecture architecture;
        public Works Progress { get; private set; }

        [System.Serializable]
        public struct Works
        {
            public bool bench, lamp, plant, oakRail;
            public bool keeper, lantern, inspectorAway, inspectorReturned, newCover;
            public int pierFinishedDay;
            public bool CanDock(int day) => keeper && lantern && pierFinishedDay > 0 && day-pierFinishedDay >= 3;
        }

        // A job owns its result. Watching the event, furnishing the balcony or
        // changing the weather never counts as completing a customer's repair.
        public void SetWorks(Works works)
        {
            Progress=works;
            RefreshWorks();
            if (session && session.IsProgressReady) session.UpdateWeather(Current,true,false);
        }

        void RefreshWorks()
        {
            if (harbour) harbour.SetLights(Progress.keeper,Progress.keeper && Progress.lantern);
            if (architecture) architecture.Furnish(Progress);
        }

        [System.Serializable]
        public struct State
        {
            public bool started;
            public float hour, elapsed, storm;
            public int front, sequence;
            public float fog, snow, wet;
            public Works works;
        }

        bool started;
        public State Current => new State { started=started, hour=hour, elapsed=elapsed, storm=Storm,
            front=front, fog=Fog, snow=Snow, works=Progress, sequence=sequence,
            wet=atmosphere ? atmosphere.Wetness : restoredWet };

        internal State Restore(State state)
        {
            if (state.started && state.hour >= 4 && state.hour < 24 && state.elapsed >= 0
                && state.elapsed < weatherInterval && state.storm >= 0 && state.storm <= 1
                && state.front >= 0 && state.front < Fronts.Length)
            {
                started = true;
                hour = state.hour;
                elapsed = state.elapsed;
                front = state.front;
                sequence=state.sequence;
                restoredWet=Mathf.Clamp01(state.wet);
                Storm = state.storm;
                Fog = Mathf.Clamp01(state.fog);
                Snow = Mathf.Clamp01(state.snow);
                Progress = state.works;
                if (rain) rain.Clear();
                if (atmosphere) atmosphere.RestoreWetness(state.wet);
                RefreshWorks();
                if (sun) Apply();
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
            rain=transform.Find("Ocean frontage/Rain").GetComponent<ParticleSystem>();
            C07Workshop.Install(this,session);
            harbour=HarborModels.Install(this);
            gameObject.AddComponent<TideCoast>();
            architecture=gameObject.AddComponent<CoastArchitecture>();
            gameObject.AddComponent<CoastFittings>();
            atmosphere=gameObject.AddComponent<CoastAtmosphere>();
            atmosphere.RestoreWetness(restoredWet);
            gameObject.AddComponent<CoastLife>();
            gameObject.AddComponent<CoastSound>();
            RefreshWorks();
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
            float mist=front==6 ? 1f : 0f;
            float flakes=front==7 ? 1f : 0f;
            Fog=Mathf.MoveTowards(Fog,mist,Time.deltaTime/(previewFront ? 1.25f : 25f));
            Snow=Mathf.MoveTowards(Snow,flakes,Time.deltaTime/(previewFront ? 1.25f : 15f));
            if (Storm == Fronts[front] && Fog==mist && Snow==flakes) previewFront = false;
            var keys=Keyboard.current;
            bool free=keys!=null && !player.IsAtWorkbench && !player.IsAtEquipmentShop && !player.IsAtOrderDesk
                && !player.ReadingCard && !player.ReadingJournal && session.Arrival?.BlocksInput != true && !session.IsBorisWalking
                && !session.Transport.IsCarrying && !session.Window.IsBusy && !session.Window.IsCarryingParcel;
            hold=free && !session.FirstShiftDemo && keys.nKey.isPressed?hold+Time.deltaTime:0;
            bool newDay = hold >= 1.2f;
            if(newDay)
            {
                hold=-100; // require release before another day can start
                hour=keys.shiftKey.isPressed ? 5 : 8;
                checkpoint = true;
                NextFront();
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(free && keys.f6Key.wasPressedThisFrame)
            {
                NextFront(true);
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
            float natural = (1-sky.Night) * (1 - .63f*Storm);
            daylight.intensity = aperture * (.12f + 4.65f*natural);
            // At night task lights define the work area, with enough bounce to find switches.
            float ceiling = session.Opening.MainLightOn ? Mathf.Lerp(1f,.38f,sky.Night) : 0f;
            float bounce = Mathf.Max(ceiling, aperture * natural);
            RenderSettings.ambientLight = Color.Lerp(new Color(.125f,.131f,.14f), new Color(.361f,.361f,.356f), bounce);
        }

        void NextFront(bool manual=false)
        {
            if(manual) front=(front+1)%Fronts.Length;
            else
            {
                // Forecast progression is reproducible across a save/load. Clear
                // periods can persist, gales arrive through a rain front and ebb.
                int draw=new System.Random(unchecked(7919*session.Day+48611*(++sequence))).Next(100);
                double warmth=System.Math.Sin((session.Day-1)*2*System.Math.PI/365.2422);
                if(front==4) front=2;
                else if(front==2) front=draw<22 ? 4 : 3;
                else if(front==7) front=5;
                else if(draw<9 && (hour<10 || hour>20)) front=6;
                else if(draw<30 && warmth<-.53) front=7;
                else if(draw<28 && (front==1 || front==3)) front=2;
                else front=draw<26 ? 3 : draw<57 ? 1 : draw<73 ? 5 : 0;
            }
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
            sky=new CoastSky(session.Day,hour);
            Vector3 direction=sky.Sun;
            float day=sky.Day, night=sky.Night;
            Shader.SetGlobalVector(SkyState,new Vector4(day,night,Storm,1));
            Shader.SetGlobalVector(SunDir,direction);
            Shader.SetGlobalVector("_BorisMoon",new Vector4(sky.Moon.x,sky.Moon.y,sky.Moon.z,sky.Illumination));
            float beam=harbour ? harbour.Beam : 0;
            Shader.SetGlobalVector("_BorisCoast",new Vector4(sky.LunarDay,beam,Fog,hour));
            sun.transform.rotation=Quaternion.LookRotation(-direction);
            sun.intensity=(1.48f+day*.45f)*Mathf.InverseLerp(-.012f,.041f,direction.y)*(1-.9f*Storm)*(1-.85f*Fog);
            sun.color=Color.Lerp(new Color(1,.64f,.35f),new Color(1,.94f,.82f),day);
            daylight.color=Color.Lerp(sun.color,new Color(.28f,.42f,.66f),Mathf.Max(Storm,night));

            atmosphere.Apply(sky, Storm, Fog, Snow, beam, rain, session.Opening.CurtainProgress);
        }

        void OnDestroy() => geometry?.Dispose();

        void OnDisable()
        {
            Shader.SetGlobalVector(SkyState,Vector4.zero);
            Shader.SetGlobalVector("_BorisMoon",Vector4.zero);
            Shader.SetGlobalVector("_BorisCoast",Vector4.zero);
            Shader.SetGlobalVector("_BorisAir",Vector4.zero);
            Shader.SetGlobalVector("_BorisTower",Vector4.zero);
            if(sun) RenderSettings.ambientLight=originalAmbient;
        }
    }
}
