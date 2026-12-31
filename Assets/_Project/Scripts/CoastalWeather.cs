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
        static readonly int FrontState = Shader.PropertyToID("_BorisFront");
        static readonly int SunDir = Shader.PropertyToID("_BorisSun");
        static readonly float[] Fronts = { 0, .35f, .86f, .52f, 1, .2f, .31f, .58f };
        float hour=18.5f, elapsed, hold;
        int front, sequence;
        float restoredWet, rainBank;
        Light sun, daylight;
        Renderer pendant;
        Color originalAmbient;
        UnityEngine.UI.Text clock;
        WorkshopSession session;
        CoastalGeometry geometry;
        // Ships and their trails are built on first passage, after Start.
        internal void RegisterExterior(Transform root) => geometry?.RegisterExterior(root);
        InteractionController player;
        Light[] ceilingFixtures;
        C07Workshop workshop;
        ParticleSystem rain;
        bool previewFront;
        int minute=-1;
        public float Hour => hour;
        // Only resynchronise machinery when loading or setting the clock.
        // Supper accelerates the sky and the late shift holds it at 23.98,
        // but both drives still run in seconds and stop on the same pause.
        internal float MachineryClock { get; private set; } = 18.5f*115;
        public float Storm { get; private set; }
        public float Swell { get; private set; }
        public float Fog { get; private set; }
        public float Snow { get; private set; }
        // Retained mass on an exposed, cold ledge. Independent of flakes in air.
        public float Snowpack { get; private set; }
        double SeasonalWarmth => System.Math.Sin((session.Day-1)*2*System.Math.PI/365.2422);
        // Dry winter days need heat too. Snow also covers the weather preview and thaw.
        internal float HeatingDemand => Mathf.Max(Mathf.Max(Snow,Snowpack),
            Mathf.InverseLerp(-.25f,-.8f,(float)SeasonalWarmth));
        internal float Thaw => Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.18f,Snowpack))
            * (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.48f,Snow)));
        public float Night => sky.Night;
        internal float LunarDay => sky.LunarDay;
        CoastSky sky;
        CoastShade shade;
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
            public float fog, snow, wet, snowpack;
            // Zero bias gives older saves their original sea surface.
            public float swellBias, rainBank;
            // A missed or interrupted visit must survive a save made after
            // the weather clears. Zero is an undecided visit in older saves.
            public int spurVisit;
            public float spurDeparture;
            public Works works;
        }

        internal int SpurVisit { get; set; }
        internal float SpurDeparture { get; set; }
        bool started;
        public State Current => new State { started=started, hour=hour, elapsed=elapsed, storm=Storm,
            front=front, fog=Fog, snow=Snow, snowpack=Snowpack, works=Progress, sequence=sequence,
            swellBias=Swell-Storm, rainBank=rainBank,
            spurVisit=SpurVisit, spurDeparture=SpurDeparture,
            wet=atmosphere ? atmosphere.Wetness : restoredWet };

        internal State Restore(State state)
        {
            if (state.started && state.hour >= 4 && state.hour < 24 && state.elapsed >= 0
                && state.elapsed < weatherInterval && state.storm >= 0 && state.storm <= 1
                && state.front >= 0 && state.front < Fronts.Length)
            {
                started = true;
                hour = state.hour;
                MachineryClock=hour*115;
                elapsed = state.elapsed;
                front = state.front;
                sequence=state.sequence;
                restoredWet=Mathf.Clamp01(state.wet);
                Storm = state.storm;
                previewFront=false;
                Swell=Mathf.Clamp01(Storm+state.swellBias);
                rainBank=Mathf.Clamp01(state.rainBank);
                SpurVisit=state.spurVisit;
                SpurDeparture=state.spurDeparture;
                Fog = Mathf.Clamp01(state.fog);
                Snow = Mathf.Clamp01(state.snow);
                Snowpack = Mathf.Clamp01(state.snowpack);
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
            workshop=GetComponentInChildren<C07Workshop>(true);
            // Keep the existing switched circuits. Only adjust the colour
            // and contribution of their opal diffusers as daylight recedes.
            ceilingFixtures=System.Array.FindAll(session.Opening.GetComponentsInChildren<Light>(true),
                light=>light.name is "Ceiling downlight" or "Main ceiling light");
            var globe=transform.Find("Workshop/Task lights/Work light");
            if(globe) pendant=globe.GetComponent<Renderer>();
            harbour=HarborModels.Install(this);
            gameObject.AddComponent<TideCoast>();
            architecture=gameObject.AddComponent<CoastArchitecture>();
            shade=new CoastShade(sun,architecture.CloudVolume);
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
            MachineryClock+=Time.deltaTime;
            if(elapsed>=weatherInterval) NextFront();
            AdvanceFront(Time.deltaTime);
            // The cold front builds a layer over several gusts. When it
            // passes, daylight and liquid rain wash off the exposed caps.
            float deposit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.92f,Snow));
            float loss=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,.05f,Snow));
            float thawRate=.018f+.011f*sky.Day+.04f*Mathf.InverseLerp(.5f,.94f,Storm);
            Snowpack=Mathf.Clamp01(Snowpack+Time.deltaTime*(deposit/33f-loss*thawRate));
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
                MachineryClock=hour*115;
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
                MachineryClock=hour*115;
                checkpoint = true;
            }
#endif
            session.UpdateWeather(Current, checkpoint, newDay);
            Apply(Time.deltaTime);
        }

        // One sample per frame, after both the curtain motor and repair rig have
        // moved. Every room light uses the same view of the western sky.
        internal readonly struct WindowLight
        {
            internal readonly float aperture, direct, diffuse, amber, night, cloud;
            internal readonly Color skyTint;
            internal readonly Vector3 shadow;
            internal readonly float clearAmber, clearDiffuse;

            internal WindowLight(CoastSky sky,float storm,float fog,float opening,Vector3 shadow)
            {
                aperture=Mathf.SmoothStep(0,1,opening);
                night=sky.Night;
                cloud=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.49f,storm));
                float clear=(1-storm)*(1-fog);
                this.shadow=shadow;
                float light=1-shadow.y;
                direct=aperture*clear*clear*light;
                float west=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,.87f,sky.Sun.z));
                float altitude=sky.Sun.y;
                clearAmber=west*Mathf.InverseLerp(.39f,.156f,altitude)*Mathf.InverseLerp(-.021f,.075f,altitude)*aperture*clear*clear;
                amber=clearAmber*light;
                // Fog removes the solar disc but leaves a broad luminous opening.
                float coverage=Mathf.Lerp((1-.68f*storm)*(1-.21f*cloud),.91f,fog);
                clearDiffuse=aperture*(1-night)*Mathf.Lerp(.64f,1,sky.Day)*coverage;
                diffuse=clearDiffuse*(1-.29f*shadow.y);
                Color blue=Color.Lerp(new(.61f,.772f,1),new(.706f,.84f,1),sky.Day);
                Color grey=Color.Lerp(new(.78f,.846f,.947f),new(.41f,.59f,.84f),storm*storm);
                Color skyColour=Color.Lerp(Color.Lerp(blue,grey,cloud),new(.863f,.943f,1),fog);
                skyTint=Color.Lerp(skyColour,new(.545f,.735f,1),.72f*shadow.y);
            }
        }

        void LateUpdate()
        {
            if (session == null || !session.IsProgressReady) return;
            var opening=session.Opening;
            Vector3 shadow=shade.Update(sky.Sun,Storm,Fog);
            shade.UpdateMoon(sky,Storm);
            Shader.SetGlobalFloat("_BorisCloudShadow",shadow.y);
            var window=new WindowLight(sky,Storm,Fog,opening.CurtainProgress,shadow);
            float ceiling=opening.MainLightOn ? 1 : 0;
            var task=opening.BenchLamp;
            bool mounted=task && pendant && !pendant.forceRenderingOff &&
                (task.transform.position-pendant.transform.position).sqrMagnitude<.09f;
            bool lit=mounted && task.isActiveAndEnabled;
            bool inspecting=player && player.IsAtWorkbench;
            float moon=sky.Illumination*Mathf.InverseLerp(0,.33f,sky.Moon.y)*(1-Storm)*(1-Fog);
            float flash=atmosphere.Flash*window.aperture*(inspecting ? .38f : 1);
            float warmth=Mathf.Clamp01(window.aperture*
                (sky.Night+.67f*Storm*Storm*(1-Fog))+window.clearAmber);

            daylight.color=Color.Lerp(window.skyTint,new Color(1,.673f,.41f),window.amber);
            daylight.intensity=window.aperture*(.13f+.46f*moon)+(inspecting ? 1.7f : 4.15f)*window.diffuse+2.85f*flash;

            // Combine bounced electric and window light. A ceiling switch must
            // never cancel changes in the light from outside, or vice versa.
            var electric=Color.Lerp(new Color(.118f,.115f,.106f),new Color(.086f,.058f,.042f),warmth);
            var ambient=Color.Lerp(window.skyTint,new Color(1,.706f,.533f),window.amber);
            // At grazing angles the lit sill and floor still bounce light
            // upward even as the horizontal sky contribution falls away.
            float reflected=window.diffuse*(.258f-.093f*ceiling)+.039f*window.amber;
            // Keep the overcast sky fill when the direct beam is lost.
            reflected+=.046f*window.clearDiffuse*shadow.y;
            var fill=new Color(.125f,.131f,.14f)+electric*ceiling+
                ambient*(reflected+.039f*flash);
            fill.a=1;
            if(inspecting)
            {
                // A soft neutral return under the camera. Keep a little of
                // the sky on the metal without tinting the diagnostic colours.
                fill=Color.Lerp(fill,new Color(.32f,.328f,.341f),.79f);
            }
            RenderSettings.ambientLight=fill;

            Color enamel=Color.Lerp(new Color(1,.918f,.81f),new Color(1,.733f,.508f),inspecting ? .22f*warmth : warmth);
            foreach(var fixture in ceilingFixtures)
            {
                fixture.color=enamel;
                fixture.intensity=inspecting ? 4.26f-.6f*warmth-.31f*window.clearDiffuse : 4.45f-warmth*(lit ? 2.06f : .96f)-.86f*window.clearDiffuse;
            }
            if(workshop) workshop.BounceFromWindow(window,mounted,inspecting,flash);
            atmosphere.GlassLight(sky,window,ceiling,lit,inspecting);
        }

        void AdvanceFront(float dt)
        {
            // Ease into the new forecast, then brake over its last few percent.
            // The editor's weather key still cycles through previews quickly.
            float step=dt*Mathf.SmoothStep(0,1,elapsed/2);
            float Follow(float value,float target,float seconds)
            {
                float brake=Mathf.Sqrt(Mathf.Clamp01(Mathf.Abs(target-value)/.06f));
                return Mathf.MoveTowards(value,target,previewFront ? dt/1.25f : step*brake/seconds);
            }
            float mist=front==6 ? 1 : 0, flakes=front==7 ? 1 : 0;
            Storm=Follow(Storm,Fronts[front],22);
            Fog=Follow(Fog,mist,25);
            Snow=Follow(Snow,flakes,15);

            // A short gust ruffles the surface first. Old wave trains carry on
            // after the wind drops. Only their amplitude changes, never phase.
            float response=Swell<Storm ? 3.4f : 10f;
            Swell=Mathf.MoveTowards(Mathf.Lerp(Swell,Storm,1-Mathf.Exp(-dt/response)),
                Storm,dt*(previewFront ? 1 : .0025f));

            // Surface water can also come from melting snow. Only local rain
            // leaves the low, receding shelf behind the harbour.
            float rain=CoastRain.Local(Storm,Snow);
            rainBank=Mathf.MoveTowards(rainBank,rain,dt*(previewFront ? 3 : rain>rainBank ? .24f : .028f));
            if (Storm==Fronts[front] && Fog==mist && Snow==flakes) previewFront=false;
        }

        void NextFront(bool manual=false)
        {
            if(manual) front=(front+1)%Fronts.Length;
            else
            {
                // Forecast progression is reproducible across a save/load. Clear
                // periods can persist, gales arrive through a rain front and ebb.
                int draw=new System.Random(unchecked(7919*session.Day+48611*(++sequence))).Next(100);
                if(front==4) front=2;
                else if(front==2) front=draw<22 ? 4 : 3;
                else if(front==7) front=5;
                else if(draw<9 && (hour<10 || hour>20)) front=6;
                else if(draw<30 && SeasonalWarmth<-.53) front=7;
                else if(draw<28 && (front==1 || front==3)) front=2;
                else front=draw<26 ? 3 : draw<57 ? 1 : draw<73 ? 5 : 0;
            }
            elapsed=0;
            previewFront=false;
        }

        void Apply(float dt=0)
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
            float visibility=(1-Fog)*(1-Snow);
            float leading=visibility*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.01f,.095f,Storm-Swell));
            float opening=visibility*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.46f,rainBank))
                *Mathf.SmoothStep(0,1,Mathf.InverseLerp(.76f,.37f,Storm));
            Shader.SetGlobalVector(FrontState,new Vector4(Swell-Storm,rainBank,leading,opening));
            CoastOptics.Apply(session.Day,hour,sky,Storm,Fog,Snow,rainBank);
            Shader.SetGlobalVector(SunDir,direction);
            Shader.SetGlobalVector("_BorisMoon",new Vector4(sky.Moon.x,sky.Moon.y,sky.Moon.z,sky.Illumination));
            // Sample the lens and the whole harbour once, after this frame's
            // sun and accumulation are known, including a shuttered station.
            if(harbour) harbour.Illuminate(Time.deltaTime);
            float beam=harbour ? harbour.Beam : 0;
            Shader.SetGlobalVector("_BorisCoast",new Vector4(sky.LunarDay,beam,Fog,hour));
            sun.transform.rotation=Quaternion.LookRotation(-direction);
            sun.intensity=(1.48f+day*.45f)*Mathf.InverseLerp(-.012f,.041f,direction.y)*(1-.9f*Storm)*(1-.85f*Fog);
            sun.color=Color.Lerp(new Color(1,.64f,.35f),new Color(1,.94f,.82f),day);

            Shader.SetGlobalVector("_BorisWinter",new Vector4(Snow,Snowpack,Thaw,0));
            atmosphere.Apply(sky, Storm, Fog, Snow, Snowpack, Thaw, beam, rain, session.Opening.CurtainProgress,dt);
            architecture.WeatherTimber(atmosphere.Wetness);
        }

        void OnDestroy()
        {
            shade?.Dispose();
            geometry?.Dispose();
        }

        void OnDisable()
        {
            CoastOptics.Clear();
            Shader.SetGlobalVector(SkyState,Vector4.zero);
            Shader.SetGlobalVector(FrontState,Vector4.zero);
            Shader.SetGlobalVector("_BorisMoon",Vector4.zero);
            Shader.SetGlobalTexture("_BorisLunarTransmission",null);
            Shader.SetGlobalVector("_BorisCoast",Vector4.zero);
            Shader.SetGlobalVector("_BorisAir",Vector4.zero);
            Shader.SetGlobalVector("_BorisWinter",Vector4.zero);
            Shader.SetGlobalVector("_BorisRoom",Vector4.zero);
            Shader.SetGlobalVector("_BorisTower",Vector4.zero);
            Shader.SetGlobalVector("_BorisAnnex",Vector4.zero);
            shade?.Clear();
            Shader.SetGlobalFloat("_BorisCloudShadow",0);
            if(sun) RenderSettings.ambientLight=originalAmbient;
        }
    }
}
