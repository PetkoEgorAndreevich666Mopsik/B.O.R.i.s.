using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    internal sealed partial class CoastSound
    {
        // The broad pool bed can be heard between arrivals. One point
        // source at the cut carries only the short rush and its release.
        internal float NotchDrain { get; private set; }
        TideCoast notchWater;
        AudioSource notchVoice;
        AudioLowPassFilter notchFilter;
        AudioClip[] notchClips;
        int notchDay, notchVariant;
        float notchClock=-1, notchGain, notchAge, notchLength, previousWake;
        bool notchArmed, notchPaused, wakeInFlight;

        void SetUpNotch()
        {
            notchWater=GetComponent<TideCoast>();
            var lip=new GameObject("C-07 • Notch");
            lip.transform.SetParent(transform,false);
            lip.transform.position=new(2.24f,-.91f,10.38f);
            notchVoice=lip.AddComponent<AudioSource>();
            notchVoice.playOnAwake=false;
            notchVoice.spatialBlend=.94f;
            notchVoice.spread=38;
            notchVoice.minDistance=6;
            notchVoice.maxDistance=19;
            notchVoice.dopplerLevel=0;
            notchFilter=lip.AddComponent<AudioLowPassFilter>();
            notchFilter.lowpassResonanceQ=1;
            WorkshopMix.Set(notchVoice,0,WorkshopMix.Channel.Ambience);
            notchClips=new[]{Runoff(724,false),Runoff(423,false),Runoff(947,false),Runoff(356,true)};
        }

        void UpdateNotch(bool moving,float gain,float cutoff)
        {
            if(!notchVoice || !notchWater || !life || !life.isActiveAndEnabled || !weather || !weather.isActiveAndEnabled)
            {
                StopNotch();
                return;
            }
            if(Time.timeScale<=0 || AudioListener.pause)
            {
                if(!notchPaused && notchVoice.isPlaying)
                {
                    notchVoice.Pause();
                    notchPaused=true;
                }
                return;
            }
            if(!moving) { StopNotch(); return; }
            float clock=weather.MachineryClock;
            float dt=clock-notchClock;
            float wake=notchWater.WakeAge;
            if(notchClock<0 || notchDay!=session.Day || dt<0 || dt>=1)
            {
                StopNotch();
                notchDay=session.Day;
                notchClock=clock;
                previousWake=wake;
                return;
            }
            if(notchPaused) { notchVoice.UnPause(); notchPaused=false; }
            notchClock=clock;
            notchAge+=dt;
            // Passage() starts a new train in the future. Do not replay
            // one left over from before a date change or clock jump.
            if(wake<previousWake-.25f && wake<0) wakeInFlight=true;
            if(wake>6.63f) wakeInFlight=false;
            // SeaWaves.Ocean at (2.24,10.38), evaluated at the first two
            // approaching crests. Even at low tide they wash the outer rock.
            const float lead=2.24f*.034f+.38f*.19f;
            const float period=2*PI/3.86f;
            bool wash=wakeInFlight && ((previousWake < -lead && wake>=-lead)
                      || (previousWake<period-lead && wake>=period-lead));
            previousWake=wake;

            // Re-arm only after the GPU gauge has fallen quiet. A wet
            // ledge alone never produces the hollow bubbling release.
            float rise=life.SpillAccent;
            if(rise<.035f && notchAge>.22f) notchArmed=true;
            bool spill=notchArmed && rise>.18f && life.SpillAtLip>.24f;
            if(spill) notchArmed=false;
            if((spill || wash) && notchAge>=notchLength)
            {
                notchVariant=(notchVariant+1)%3;
                notchVoice.clip=notchClips[spill ? notchVariant : 3];
                notchVoice.pitch=spill ? 1.092f-.135f*rise : wake<1 ? .93f : 1.04f;
                notchGain=spill ? .116f+.082f*rise : wake<1 ? .115f : .083f;
                notchAge=0;
                notchLength=notchVoice.clip.length/notchVoice.pitch;
                notchVoice.Play();
            }
            if(Abs(cutoff-notchFilter.cutoffFrequency)>10) notchFilter.cutoffFrequency=cutoff;
            NotchDrain=notchLength>0 ? SmoothStep(1,0,notchAge/notchLength) : 0;
            if(notchAge>=notchLength) notchGain=0;
            WorkshopMix.Fade(notchVoice,notchGain*gain,MixStep*1.75f,WorkshopMix.Channel.Ambience);
        }

        void StopNotch()
        {
            if(notchVoice && (notchPaused || notchVoice.isPlaying)) notchVoice.Stop();
            notchArmed=notchPaused=wakeInFlight=false;
            NotchDrain=notchAge=notchLength=notchGain=0;
            notchClock=-1;
        }

        void DisposeNotch()
        {
            StopNotch();
            if(notchClips!=null) foreach(var clip in notchClips) if(clip) Destroy(clip);
        }

        // Bake once. The turbulent sheet breaks up into damped bubbles
        // with a short upward sweep as trapped air pockets shrink.
        static AudioClip Runoff(int seed,bool wash)
        {
            const int rate=24000;
            var rng=new System.Random(seed);
            float Unit()=>(float)rng.NextDouble();
            float length=wash ? 1.28f : 1.67f+.33f*Unit();
            float fall=.67f+.28f*Unit();
            var wave=new float[(int)(length*rate)];
            float broad=0, body=0, bottom=0, ripple=0, energy=0;
            for(int i=0;i<wave.Length;i++)
            {
                float t=(float)i/rate;
                float noise=2*Unit()-1;
                broad+=.64f*(noise-broad);
                body+=.13f*(noise-body);
                bottom+=.026f*(noise-bottom);
                ripple+=.004f*(noise-ripple);
                float drive=Clamp01(t/.084f)*(1-SmoothStep(0,1,(t-.1f)/fall));
                float rush=1.1f*(body-bottom)+(wash ? .18f : .29f)*(broad-body);
                float foam=Clamp01(.52f+4*ripple);
                wave[i]=rush*drive*foam;
            }
            for(int n=0;n<(wash ? 16 : 61);n++)
            {
                float u=Unit();
                float delay=.086f+u*u*(length-.21f);
                float freq=340+Unit()*Unit()*(wash ? 780 : 2250);
                float decay=Exp(-(42+freq*.038f)/rate);
                float amp=(.028f+.153f*Unit())*(1-.63f*delay/length);
                float phase=0,step=2*PI*freq/rate;
                for(int k=(int)(delay*rate),j=0;k<wave.Length && amp>.00034f;k++,j++)
                {
                    phase+=step;
                    step*=1.00023f;
                    wave[k]+=amp*Min(1,j*.07f)*Sin(phase);
                    amp*=decay;
                }
            }
            float peak=0;
            for(int i=0;i<wave.Length;i++)
            {
                wave[i]*=Clamp01((wave.Length-1-i)/700f);
                peak=Max(peak,Abs(wave[i]));
                energy+=wave[i]*wave[i];
            }
            float level=Min(.81f/peak,.091f*Sqrt(wave.Length/energy));
            for(int i=0;i<wave.Length;i++) wave[i]*=level;
            var clip=AudioClip.Create(wash ? "C-07 • Outer wash" : "C-07 • Basalt runoff",wave.Length,1,rate,false);
            clip.SetData(wave,0);
            return clip;
        }
    }
}
