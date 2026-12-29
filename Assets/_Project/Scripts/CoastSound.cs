using UnityEngine;

namespace BORis
{
    // The original two ambience channels still supply wind and machinery.
    // These independent close recordings leak through closed glazing.
    [DefaultExecutionOrder(90)] // Sample the C-08 carriage after CoastLife (80).
    internal sealed partial class CoastSound : MonoBehaviour
    {
        const int Surf=0, Machines=1, Pool=2, Rain=3, Vessel=4, Gull=5, Thunder=6, Rattle=7, Valve=8, Drop=9;
        static readonly string[] Clips={"Surf","Machines","Pool","Rain","Vessel","Gull","Thunder","Rattle","Valve","Drip"};
        readonly AudioSource[] track=new AudioSource[Clips.Length];
        readonly AudioLowPassFilter[] filters=new AudioLowPassFilter[Clips.Length];
        WorkshopAmbience listener;
        WorkshopSession session;
        CoastalWeather weather;
        CoastLife life;
        bool bird;
        float launchCursor=-1;
        AudioSource diesel;
        AudioLowPassFilter dieselFilter;
        float nextRattle,nextValve,thunderAt=float.PositiveInfinity;
        float lastFlash, nextDrop;
        AudioClip drip;
        readonly System.Random showerRandom=new(743);
        static readonly int RainState=Shader.PropertyToID("_BorisRain");
        static readonly int Squall=Shader.PropertyToID("_BorisSquall");
        static readonly int Air=Shader.PropertyToID("_BorisAir");
        internal float GullCallTime => track[Gull] && track[Gull].isPlaying ? track[Gull].time : -1;
        void Start()
        {
            weather=GetComponent<CoastalWeather>();
            life=GetComponent<CoastLife>();
            listener=FindAnyObjectByType<WorkshopAmbience>(FindObjectsInactive.Include);
            session=FindAnyObjectByType<WorkshopSession>(FindObjectsInactive.Include);
            if(!listener || !session){enabled=false;return;}
            for(int i=0;i<track.Length;i++)
            {
                var child=new GameObject("C-07 • "+Clips[i]);
                child.transform.SetParent(transform,false);
                var voice=track[i]=child.AddComponent<AudioSource>();
                voice.playOnAwake=false;
                voice.ignoreListenerPause=true;
                voice.dopplerLevel=0;
                voice.loop=i<=Rain;
                voice.spatialBlend=i==Pool||i>=Vessel ? .64f : .08f;
                voice.spread=i==Pool ? 52 : 20;
                voice.minDistance=i==Vessel?70:9;
                voice.maxDistance=420;
                voice.clip=i==Drop ? (drip=MetalDrop()) : Resources.Load<AudioClip>("WorkshopSounds/Coast"+Clips[i]);
                filters[i]=child.AddComponent<AudioLowPassFilter>();
                filters[i].lowpassResonanceQ=1;
                WorkshopMix.Set(voice,0,WorkshopMix.Channel.Ambience);
                if(voice.loop)voice.Play();
            }
            track[Pool].transform.position=new(1.1f,-.87f,9.47f);
            track[Surf].transform.position=new(1,0,10);
            track[Machines].transform.position=new(-4,2,3);
            track[Rain].transform.position=new(1,3,5);
            track[Valve].transform.position=new(-12.1f,1.975f,3.74f);
            track[Rattle].transform.position=new(4.46f,1.02f,6.54f);
            track[Thunder].transform.position=new(-5,8,16);
            SetUpFactorySound();
            nextValve=Time.time+29;
            nextRattle=Time.time+52;
        }
        void LateUpdate()
        {
            if(!listener||!session||!weather){SilenceFactory();return;}
            bool shift=session.isActiveAndEnabled && session.IsProgressReady && session.Opening.HasStartedShift;
            float gain=shift ? listener.CoastalGain : 0;
            float cutoff=Mathf.Lerp(690,18100,listener.Clarity*listener.Clarity);
            var rain=Shader.GetGlobalVector(RainState);
            var front=Shader.GetGlobalVector(Squall);
            float rough=weather.Storm;
            // A heavy fall softens distant high frequencies while leaving
            // the workbench and the near-field tools on their original bus.
            cutoff*=1-.31f*weather.Snow;
            UpdateFactorySound(shift,gain,cutoff);
            bool moving=shift && life && Time.timeScale>0;
            UpdateDiesel(moving,gain,cutoff);
            float engine=UpdateLaunch(moving);
            float late=weather.Night;
            float spill=life && Time.timeScale>0 ? life.SpillAccent : 0;
            for(int i=0;i<track.Length;i++)
            {
                float level=i switch {
                    Surf=>.244f+.125f*rough-.064f*late, Machines=>.126f-.064f*late,
                    Pool=>.132f+.025f*late+.032f*spill, Rain=>Mathf.Sqrt(rain.x)*(.27f+.055f*rain.y+.058f*front.w),
                    Drop=>.14f*(1-.6f*rain.x),
                    Thunder=>.35f, Vessel=>.26f*engine, Gull=>.093f, Valve=>.127f, _=>.072f };
                WorkshopMix.Fade(track[i],level*gain,Time.unscaledDeltaTime*.45f,WorkshopMix.Channel.Ambience);
                if(Mathf.Abs(cutoff-filters[i].cutoffFrequency)>11) filters[i].cutoffFrequency=cutoff;
            }
            if(!shift||Time.timeScale<=0)return;
            float now=Time.time;
            if(now>=nextValve){
                if(rough<.91f)
                {
                    track[Valve].Play();
                    if(factory && factory.isActiveAndEnabled &&
                        (late>.24f || weather.Snow>.1f || weather.Fog>.36f || rough>.48f))
                        factory.Release();
                }
                nextValve=now+72+37*Mathf.Sin(.3f*now);
            }
            if(now>=nextRattle){
                if(rough>.28f)track[Rattle].Play();
                nextRattle=now+49+20*Mathf.Sin(.35f*now);
            }
            if(life.GullPerched&&!bird){
                track[Gull].transform.position=life.GullPosition;
                track[Gull].Play();
            }
            bird=life.GullPerched;
            // Occasional eave drops outlast the continuous rain. Attenuation,
            // occlusion and the player's ambience control are shared by both.
            float drain=Mathf.Max(weather.Thaw*.63f,Mathf.Max(rain.x,rain.w*.86f));
            if(drain>.075f && now>=nextDrop)
            {
                var drop=track[Drop];
                drop.transform.position=new Vector3(-3.4f+8.8f*(float)showerRandom.NextDouble(),.07f,3.55f);
                drop.pitch=.81f+.44f*(float)showerRandom.NextDouble();
                drop.Play();
                float gap=.12f+1.06f*(float)showerRandom.NextDouble();
                nextDrop=now+gap/Mathf.Max(.23f,drain);
            }
            float flash=Shader.GetGlobalVector(Air).w;
            if(flash>.27f&&lastFlash<=.27f)
            {
                // Thunder comes from the same bearing as the visible strike.
                track[Thunder].transform.position=new Vector3(1.1f+front.x*18,8,18);
                thunderAt=now+2.85f+1.84f*Mathf.Repeat(front.y*.51f,1);
            }
            lastFlash=flash;
            if(now>thunderAt){
                track[Thunder].Play();
                thunderAt=float.PositiveInfinity;
            }
        }

        // Centre the recording on the closest pass. Seek on load or a clock
        // jump, not on every tick (the compressed clip seeks by packet).
        float UpdateLaunch(bool moving)
        {
            var source=track[Vessel];
            float length=source.clip ? source.clip.length : 0;
            float cursor=moving && life.MotorboatPassing ? life.LaunchPhase-26+.5f*length : -1;
            if(cursor<0 || cursor>=length)
            {
                if(launchCursor>=0) source.Stop();
                launchCursor=-1;
                return 0;
            }
            source.transform.position=life.MotorboatPosition;
            if(launchCursor<0 || Mathf.Abs(cursor-launchCursor)>.75f)
            {
                source.timeSamples=Mathf.Min(source.clip.samples-1,(int)(cursor*source.clip.frequency));
                source.Play();
            }
            launchCursor=cursor;
            return Mathf.SmoothStep(0,1,Mathf.Min(cursor,length-cursor)/2.35f);
        }

        void UpdateDiesel(bool moving,float gain,float cutoff)
        {
            // Only the evening harbour call comes close enough for machinery
            // to carry over the surf. Keep the first evening's horn isolated.
            float near=moving && life.FerryPassing ?
                Mathf.InverseLerp(205,52,life.FerryPosition.magnitude) : 0;
            if(!diesel)
            {
                if(near<=0) return;
                var engine=new GameObject("Island line • engine room");
                engine.transform.SetParent(transform,false);
                diesel=engine.AddComponent<AudioSource>();
                dieselFilter=engine.AddComponent<AudioLowPassFilter>();
                diesel.playOnAwake=false;
                diesel.loop=true;
                diesel.dopplerLevel=0;
                diesel.spatialBlend=1;
                diesel.spread=25;
                diesel.minDistance=58;
                diesel.maxDistance=235;
                diesel.clip=EngineRoom();
                WorkshopMix.Set(diesel,0,WorkshopMix.Channel.Ambience);
            }
            if(near>0)
            {
                diesel.transform.position=life.FerryPosition-11*life.FerryAxis;
                diesel.pitch=.71f+.42f*Mathf.Sqrt(life.FerryPower);
                dieselFilter.cutoffFrequency=Mathf.Lerp(220,780,Mathf.Clamp01(cutoff/18100));
            }
            float level=near*gain*(.056f+.143f*Mathf.Sqrt(life.FerryPower));
            float volume=WorkshopMix.Fade(diesel,level,Time.unscaledDeltaTime*.42f,WorkshopMix.Channel.Ambience);
            if(volume>0 && !diesel.isPlaying) diesel.Play();
            if(volume<=0 && diesel.isPlaying) diesel.Stop();
        }

        static AudioClip EngineRoom()
        {
            // Two slightly different firing rates. Whole cycles across the
            // loop keep the exhaust pulses and their steel resonance continuous.
            const int rate=16000;
            var samples=new float[rate*4];
            var rng=new System.Random(730);
            for(int i=0;i<samples.Length;i++)
            {
                float t=i*(2*Mathf.PI/rate);
                float bank=24*t+.081f*Mathf.Sin(2*t);
                float other=24.25f*t+.11f*Mathf.Sin(1.25f*t);
                float pulse=.36f*Mathf.Sin(2*bank)+.22f*Mathf.Sin(2*other)+.16f*Mathf.Sin(4*bank)
                    +.1f*Mathf.Sin(5*other)+.047f*Mathf.Sin(9*bank);
                samples[i]=pulse+(.031f+.03f*Mathf.Sin(bank))*((float)rng.NextDouble()-.5f);
            }
            var clip=AudioClip.Create("Island line • twin diesels",samples.Length,1,rate,false);
            clip.SetData(samples,0);
            return clip;
        }

        // A short pressure impulse and the decaying resonances of a thin
        // steel lip. Synthesize once per room and reuse the clip.
        static AudioClip MetalDrop()
        {
            const int rate=32000;
            float[] samples=new float[rate/6];
            var rng=new System.Random(16);
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/rate;
                float phase=t*(2*Mathf.PI);
                float tap=((float)rng.NextDouble()-.5f)*Mathf.Exp(-236*t);
                float tail=.27f*Mathf.Sin(phase*932)*Mathf.Exp(-39*t)
                          +.164f*Mathf.Sin(phase*2167)*Mathf.Exp(-61*t)
                          +.19f*Mathf.Sin(phase*(1546+5900*t))*Mathf.Exp(-112*t);
                samples[i]=Mathf.Min(1,3000*t)*(tap+tail);
            }
            var clip=AudioClip.Create("C-07 • water on the drip edge",samples.Length,1,rate,false);
            clip.SetData(samples,0);
            return clip;
        }

        void OnDisable()
        {
            SilenceFactory();
            if(diesel) diesel.Stop();
            if(track[Vessel]) track[Vessel].Stop();
            launchCursor=-1;
        }

        void OnDestroy()
        {
            if(drip) Destroy(drip);
            if(diesel) Destroy(diesel.clip);
            assembly?.Dispose();
            inspector?.Dispose();
        }
    }
}
