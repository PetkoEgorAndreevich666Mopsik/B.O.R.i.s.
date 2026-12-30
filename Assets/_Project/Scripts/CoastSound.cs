using UnityEngine;

namespace BORis
{
    // C-07. Broad stereo beds share the opening, while short sounds stay
    // attached to the actual water, hardware, birds and traffic.
    [DefaultExecutionOrder(90)] // Sample the C-08 carriage after CoastLife (80).
    internal sealed partial class CoastSound : MonoBehaviour
    {
        const int Surf=0, Machines=1, Pool=2, Rain=3, Vessel=4, Gull=5, Thunder=6, Rattle=7, Valve=8, Drop=9;
        const int Gale=10, Strain=11, Passing=12, Grille=13;
        static readonly string[] Clips={"Surf","Machines","Pool","Rain","Vessel","Gull","Thunder","Rattle","Valve","Drip",
            "Gale","Strain","Passing","Grille"};
        readonly AudioSource[] track=new AudioSource[Clips.Length];
        readonly AudioLowPassFilter[] filters=new AudioLowPassFilter[Clips.Length];
        WorkshopAmbience listener;
        WorkshopSession session;
        CoastalWeather weather;
        CoastLife life;
        bool bird, passing, stopped;
        int soundDay;
        float lastHour=-1, nextPassing, lastGust, nextStrain, nextWhistle;
        static float MixStep => Time.timeScale>0 && !AudioListener.pause ? Time.deltaTime : Time.unscaledDeltaTime;
        float launchCursor=-1;
        AudioSource diesel;
        AudioLowPassFilter dieselFilter;
        float nextRattle,nextValve,thunderAt=float.PositiveInfinity;
        float lastFlash, nextDrop;
        AudioClip drip, whistle;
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
                voice.dopplerLevel=0;
                voice.loop=i<=Rain || i==Gale;
                voice.ignoreListenerPause=voice.loop;
                voice.priority=voice.loop ? 173 : 147;
                voice.spatialBlend=i==Pool||i>=Vessel ? .64f : .08f;
                voice.spread=i==Pool ? 52 : 20;
                voice.minDistance=i==Vessel?70:i==Passing?32:i==Thunder?22:9;
                voice.maxDistance=420;
                voice.clip=i switch {
                    Drop => drip=MetalDrop(), Grille => whistle=WindAcrossSlats(),
                    _ => Resources.Load<AudioClip>("WorkshopSounds/Coast"+Clips[i]) };
                filters[i]=child.AddComponent<AudioLowPassFilter>();
                filters[i].lowpassResonanceQ=1;
                WorkshopMix.Set(voice,0,WorkshopMix.Channel.Ambience);
                if(voice.loop && i!=Gale)voice.Play();
            }
            track[Pool].transform.position=new(1.1f,-.87f,9.47f);
            track[Surf].transform.position=new(1,0,10);
            track[Machines].transform.position=new(-4,2,3);
            track[Rain].transform.position=new(1,3,5);
            track[Valve].transform.position=new(-12.1f,1.975f,3.74f);
            track[Grille].transform.position=track[Valve].transform.position;
            track[Grille].spatialBlend=.98f;
            track[Rattle].transform.position=new(4.46f,1.02f,6.54f);
            track[Thunder].transform.position=new(-5,8,16);
            track[Gale].transform.position=new(-3,4,6);
            track[Strain].transform.position=new(10.87f,2.85f,3.75f);
            track[Passing].spread=18;
            track[Passing].spatialBlend=.95f;
            track[Passing].maxDistance=135;
            SetUpFactorySound();
            SetUpNotch();
            nextValve=Time.time+29;
            nextRattle=Time.time+52;
        }
        void LateUpdate()
        {
            if(!listener || !session || !weather || !weather.isActiveAndEnabled)
            {
                if(!stopped) StopSounds();
                return;
            }
            if(stopped)
            {
                stopped=false;
                foreach(var s in track) if(s && s.loop && s!=track[Gale])s.Play();
            }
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
            bool moving=shift && life && life.isActiveAndEnabled && Time.timeScale>0 && !AudioListener.pause;
            UpdateNotch(moving,gain,cutoff);
            UpdateDiesel(moving,gain,cutoff);
            float engine=UpdateLaunch(moving || (shift && life && AudioListener.pause));
            float late=weather.Night;
            float morning=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(8,10,weather.Hour));
            float rainBed=Mathf.Min(1,Mathf.Sqrt(rain.x)*1.81f);
            float gale=rain.y*(.67f+.42f*front.w);
            float motorBed=Mathf.Lerp(.115f,.05f,morning);
            float edge=life && moving ? life.SpillAccent : 0;
            float pan=listener.OpeningPan;
            float shelter=1-listener.Clarity;
            for(int i=0;i<track.Length;i++)
            {
                float level=i switch {
                    Surf=>(.48f+.135f*weather.Swell-.112f*late)*(1-.29f*rainBed),
                    Machines=>Mathf.Lerp(motorBed,.058f,late)*(1-.47f*rainBed),
                    Pool=>(.221f+.058f*late+.092f*edge)*(1-.47f*NotchDrain),
                    Rain=>rainBed*(.47f-.12f*rain.y+.058f*front.w),
                    Gale=>gale*.54f, Strain=>.108f, Passing=>.123f, Grille=>.105f,
                    Drop=>.119f*(1-.6f*rain.x),
                    Thunder=>.29f, Vessel=>.325f*engine, Gull=>.093f, Valve=>.154f, _=>.072f };
                var source=track[i];
                if(i==Surf || i==Rain || i==Machines || i==Gale)
                {
                    source.panStereo=pan;
                    source.spatialBlend=(i==Machines ? .28f : .038f)+.26f*shelter;
                    source.spread=40+60*listener.Clarity;
                }
                float vol=WorkshopMix.Fade(source,level*gain,1.3f*MixStep,WorkshopMix.Channel.Ambience);
                if(i==Gale)
                {
                    if(vol>0 && !source.isPlaying) source.Play();
                    if(vol==0 && source.isPlaying) source.Stop();
                }
                float limit=i switch{
                    Machines=>Mathf.Lerp(2800,5400,1-late), Passing=>4300, Vessel=>6200,
                    Thunder=>7800, Pool=>10700, _=>18100};
                float hz=Mathf.Min(limit,cutoff);
                if(Mathf.Abs(hz-filters[i].cutoffFrequency)>11) filters[i].cutoffFrequency=hz;
            }
            if(!moving)return;
            float now=Time.time;
            bool seek=soundDay!=session.Day || weather.Hour<lastHour || weather.Hour-lastHour>.074f;
            if(seek)
            {
                thunderAt=float.PositiveInfinity;
                track[Thunder].Stop();
                track[Passing].Stop();
                lastGust=front.w;
                soundDay=session.Day;
            }
            lastHour=weather.Hour;
            // Wind reaches the exposed grating before loading the pipe
            // mount. Leave the steam release and the metal room to decay.
            if(lastGust<.68f && front.w>=.68f && rough>.26f && now>nextWhistle
                && !track[Valve].isPlaying && nextValve-now>4)
            {
                track[Grille].pitch=.78f+.23f*rough;
                track[Grille].Play();
                nextWhistle=now+26+22*front.w;
                nextStrain=Mathf.Max(nextStrain,now+5);
            }
            if(lastGust<.76f && front.w>=.76f && rough>.39f && now>=nextStrain)
            {
                track[Strain].pitch=.86f+.21f*rough;
                track[Strain].Play();
                nextStrain=now+34+17*front.w;
            }
            lastGust=front.w;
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
                track[Passing].Stop();
                track[Gull].transform.position=life.GullPosition;
                track[Gull].Play();
            }
            bird=life.GullPerched;
            var wing=life.PassingGull;
            bool near=wing && (wing.position-track[Pool].transform.position).sqrMagnitude<51*51;
            if(near && !passing && !seek && !bird && !track[Gull].isPlaying && now>=nextPassing &&
                rough<.48f && late<.32f && weather.Fog<.45f)
            {
                track[Passing].pitch=1+.054f*Mathf.Sin(now);
                track[Passing].Play();
                nextPassing=now+182;
            }
            if(wing)track[Passing].transform.position=wing.position;
            passing=near;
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
            if(!seek && flash>.27f&&lastFlash<=.27f)
            {
                // Thunder comes from the same bearing as the visible strike.
                track[Thunder].transform.position=new Vector3(1.1f+front.x*18,8,18);
                thunderAt=now+2.2f+1.33f*Mathf.Repeat(front.y*.51f,1);
            }
            lastFlash=flash;
            if(now>thunderAt){
                // Skip the quiet wind pre-roll already supplied by the gale.
                track[Thunder].time=2.1f;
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
            float volume=WorkshopMix.Fade(diesel,level,MixStep*.42f,WorkshopMix.Channel.Ambience);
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

        static AudioClip WindAcrossSlats()
        {
            // Excite two lossy air resonances with the same turbulent
            // stream. The pitch bows slightly over the life of the gust.
            const int rate=16000;
            var data=new float[rate*3];
            var rng=new System.Random(406);
            float low=0,prev=0,high=0,tail=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=i/(float)rate;
                float gust=Mathf.Sin(t*Mathf.PI/3);
                float air=(float)rng.NextDouble()-.5f;
                float w=2*Mathf.PI*(417+47*gust+6*Mathf.Sin(7*t))/rate;
                float a=1.961f*Mathf.Cos(w)*low-.96138f*prev+.012f*air;
                float b=1.914f*Mathf.Cos(w*1.76f)*high-.91585f*tail+.019f*air;
                prev=low; low=a; tail=high; high=b;
                data[i]=(.86f*a+.59f*b+.034f*air)*gust*gust;
            }
            var clip=AudioClip.Create("C-06 • draught through slats",data.Length,1,rate,false);
            clip.SetData(data,0);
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

        void OnDisable() => StopSounds();

        void StopSounds()
        {
            SilenceFactory();
            StopNotch();
            if(diesel) diesel.Stop();
            foreach(var source in track) if(source)
            {
                source.Stop();
                WorkshopMix.Set(source,0,WorkshopMix.Channel.Ambience);
            }
            stopped=true;
            thunderAt=float.PositiveInfinity;
            launchCursor=-1;
        }

        void OnDestroy()
        {
            if(drip) Destroy(drip);
            if(whistle) Destroy(whistle);
            if(diesel) Destroy(diesel.clip);
            DisposeNotch();
            assembly?.Dispose();
            inspector?.Dispose();
        }
    }
}
