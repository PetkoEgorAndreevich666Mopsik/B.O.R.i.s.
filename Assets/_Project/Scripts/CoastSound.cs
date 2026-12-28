using UnityEngine;

namespace BORis
{
    // The original two ambience channels still supply wind and machinery.
    // These independent close recordings leak through closed glazing.
    internal sealed class CoastSound : MonoBehaviour
    {
        const int Surf=0, Machines=1, Pool=2, Rain=3, Vessel=4, Gull=5, Thunder=6, Rattle=7, Valve=8;
        static readonly string[] Clips={"Surf","Machines","Pool","Rain","Vessel","Gull","Thunder","Rattle","Valve"};
        readonly AudioSource[] track=new AudioSource[Clips.Length];
        readonly AudioLowPassFilter[] filters=new AudioLowPassFilter[Clips.Length];
        WorkshopAmbience listener;
        WorkshopSession session;
        CoastalWeather weather;
        CoastLife life;
        bool boat,bird;
        float nextRattle,nextValve,thunderAt=float.PositiveInfinity;
        float lastFlash;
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
                voice.clip=Resources.Load<AudioClip>("WorkshopSounds/Coast"+Clips[i]);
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
            nextValve=Time.time+29;
            nextRattle=Time.time+52;
        }
        void LateUpdate()
        {
            if(!listener||!session)return;
            bool shift=session.isActiveAndEnabled && session.IsProgressReady && session.Opening.HasStartedShift;
            float gain=shift ? listener.CoastalGain : 0;
            float cutoff=Mathf.Lerp(690,18100,listener.Clarity*listener.Clarity);
            float rough=weather.Storm;
            float late=weather.Night;
            float spill=life && Time.timeScale>0 ? life.SpillAccent : 0;
            for(int i=0;i<track.Length;i++)
            {
                float level=i switch {
                    Surf=>.244f+.125f*rough-.064f*late, Machines=>.126f-.064f*late,
                    Pool=>.132f+.025f*late+.032f*spill, Rain=>.32f*Mathf.InverseLerp(.4f,.92f,rough)*(1-weather.Snow),
                    Thunder=>.35f, Vessel=>.26f, Gull=>.093f, Valve=>.127f, _=>.072f };
                WorkshopMix.Fade(track[i],level*gain,Time.unscaledDeltaTime*.45f,WorkshopMix.Channel.Ambience);
                if(Mathf.Abs(cutoff-filters[i].cutoffFrequency)>11) filters[i].cutoffFrequency=cutoff;
            }
            if(!shift||Time.timeScale<=0)return;
            float now=Time.time;
            if(now>=nextValve){
                if(rough<.91f)
                {
                    track[Valve].Play();
                    if(late>.24f || weather.Snow>.1f || weather.Fog>.36f || rough>.48f)
                        GetComponent<CoastArchitecture>().Release();
                }
                nextValve=now+72+37*Mathf.Sin(.3f*now);
            }
            if(now>=nextRattle){
                if(rough>.28f)track[Rattle].Play();
                nextRattle=now+49+20*Mathf.Sin(.35f*now);
            }
            if(life.MotorboatPassing)
            {
                if(!boat)track[Vessel].Play();
                track[Vessel].transform.position=life.MotorboatPosition;
            }
            boat=life.MotorboatPassing;
            if(life.GullPerched&&!bird){
                track[Gull].transform.position=life.GullPosition;
                track[Gull].Play();
            }
            bird=life.GullPerched;
            float flash=Shader.GetGlobalVector("_BorisAir").w;
            if(flash>.42f&&lastFlash<=.42f)thunderAt=now+3.6f;
            lastFlash=flash;
            if(now>thunderAt){
                track[Thunder].Play();
                thunderAt=float.PositiveInfinity;
            }
        }
    }
}
