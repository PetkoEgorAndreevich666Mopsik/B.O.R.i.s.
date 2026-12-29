using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    internal sealed partial class CoastSound
    {
        CoastArchitecture factory;
        MachineVoice assembly,inspector;
        float previousClock=-1,previousProbe;
        int factoryDay;

        void SetUpFactorySound()
        {
            factory=GetComponent<CoastArchitecture>();
            assembly=new MachineVoice(transform,false);
            inspector=new MachineVoice(transform,true);
        }

        void SilenceFactory()
        {
            assembly?.Stop();
            inspector?.Stop();
            previousClock=-1;
        }

        void UpdateFactorySound(bool shift,float gain,float cutoff)
        {
            if(!shift || Time.timeScale<=0 || AudioListener.pause || !weather.isActiveAndEnabled)
            {
                SilenceFactory();
                return;
            }
            float clock=weather.MachineryClock;
            float dt=clock-previousClock;
            // First frame, load, time jump or stopped clock. No retroactive
            // impacts and no sustained running sound on a motionless stroke.
            if(dt<=0 || dt>=1 || factoryDay!=session.Day) SilenceFactory();
            previousClock=clock;
            factoryDay=session.Day;
            if(dt<=0) return;

            if(factory && factory.isActiveAndEnabled)
            {
                int step=factory.AssemblyStep;
                // The clamp seats at the end of the squeeze. The faster
                // spindle touches down on entry to the working stroke.
                float strike=step switch {
                    3 when assembly.Step==2 => .92f,
                    4 => 1.33f, 5 => 1.14f, 0 when assembly.Step==6 => .76f, _ => 0 };
                float ratio=step switch { 4=>1.42f, 3=>1.14f, 6=>.84f, _=>1 };
                assembly.Move(new(-9.01f,1.776f,3.268f),step,factory.AssemblyDrive,
                    ratio,strike,gain,Min(cutoff,3200)); // behind inspection glass
            }
            else assembly.Stop();

            if(life && life.isActiveAndEnabled && !weather.Progress.inspectorAway)
            {
                int step=life.InspectorStep;
                // Listen to actual probe travel, including the worn slide's
                // two retries. A repaired slide falls quiet at full reach.
                float probe=inspector.Step==3 ? Abs(life.ProbeTravel-previousProbe)/dt : 0;
                previousProbe=life.ProbeTravel;
                float speed=step==3 ? Min(.52f,probe*1.8f) : Sqrt(Clamp01(life.HoistDrive));
                float strike=step switch { 2=>.81f, 3=>1.25f, 4=>1.05f, 0 when inspector.Step==1=>.72f, _=>0 };
                inspector.Move(life.InspectorPosition,step,speed,step==3 ? 1.68f : 1,
                    strike,gain,Min(cutoff,6200));
            }
            else inspector.Stop();
        }

        // Keep the transient separate from the motor so that a brake can
        // ring out as the shaft comes to rest. Clips are local to the room.
        sealed class MachineVoice
        {
            readonly AudioSource motor,contact;
            readonly AudioLowPassFilter motorFilter,contactFilter;
            readonly float level;
            public int Step {get;private set;}=-1;

            public MachineVoice(Transform parent,bool hoist)
            {
                level=hoist ? .117f : .082f;
                motor=Source(hoist ? "C-08 • Hoist drive" : "C-06 • Assembly drive",true);
                contact=Source(hoist ? "C-08 • Inspector contact" : "C-06 • Assembly contact",false);
                motorFilter=motor.gameObject.AddComponent<AudioLowPassFilter>();
                contactFilter=contact.gameObject.AddComponent<AudioLowPassFilter>();

                AudioSource Source(string name,bool loop)
                {
                    var node=new GameObject(name);
                    node.transform.SetParent(parent,false);
                    var source=node.AddComponent<AudioSource>();
                    source.playOnAwake=false;
                    source.loop=loop;
                    source.dopplerLevel=0;
                    source.spatialBlend=1;
                    source.spread=19;
                    source.minDistance=hoist ? 12 : 7;
                    source.maxDistance=95;
                    source.clip=MechanismClip(name,loop,hoist);
                    WorkshopMix.Set(source,0,WorkshopMix.Channel.Ambience);
                    return source;
                }
            }

            public void Move(Vector3 origin,int step,float speed,float ratio,float strike,float gain,float cutoff)
            {
                if(step==0 && Step==0 && !motor.isPlaying && !contact.isPlaying) return;
                motor.transform.position=contact.transform.position=origin;
                if(Abs(motorFilter.cutoffFrequency-cutoff)>11)
                    motorFilter.cutoffFrequency=contactFilter.cutoffFrequency=cutoff;
                motor.pitch=ratio*(.65f+.45f*speed);
                float volume=WorkshopMix.Fade(motor,level*gain*speed,Time.deltaTime*1.1f,WorkshopMix.Channel.Ambience);
                if(volume>0 && !motor.isPlaying) motor.Play();
                if(volume==0 && motor.isPlaying) motor.Stop();
                WorkshopMix.Set(contact,level*1.6f*gain,WorkshopMix.Channel.Ambience);
                if(Step>=0 && Step!=step && strike>0)
                {
                    contact.pitch=strike;
                    contact.Play();
                }
                Step=step;
            }

            public void Stop()
            {
                if(Step<0) return;
                Step=-1;
                Silence(motor);
                Silence(contact);
                static void Silence(AudioSource source)
                {
                    if(!source) return;
                    source.Stop();
                    WorkshopMix.Set(source,0,WorkshopMix.Channel.Ambience);
                }
            }

            public void Dispose()
            {
                if(motor) Destroy(motor.gameObject);
                if(contact) Destroy(contact.gameObject);
                Destroy(driveClip);
                Destroy(strikeClip);
            }

            AudioClip driveClip,strikeClip;
            AudioClip MechanismClip(string label,bool loop,bool hoist)
            {
                const int rate=24000;
                var data=new float[loop ? rate : rate/4];
                var noise=new System.Random(hoist ? 83 : 61);
                float bearing=0,caseTone=0;
                for(int i=0;i<data.Length;i++)
                {
                    float t=(float)i/rate;
                    float p=2*PI*t;
                    float friction=(float)noise.NextDouble()*2-1;
                    bearing+=.44f*(friction-bearing);
                    caseTone+=.075f*(bearing-caseTone);
                    if(loop)
                    {
                        // Integer revolutions per loop. Ease just the random
                        // component through the join, leaving rotor energy intact.
                        float roll=p*(hoist ? 9 : 16);
                        float shaft=p*(hoist ? 86 : 138)+.11f*Sin(roll)+.06f*Sin(3*p);
                        float seam=Min(1,Min(i,data.Length-1-i)/120f);
                        float rasp=(bearing-caseTone)*seam*(.33f+.12f*Sin(roll));
                        data[i]=rasp+.132f*Sin(shaft)+.084f*Sin(2*shaft+.28f*Sin(roll))
                            +.057f*Sin((hoist ? 7 : 5)*shaft)*(1+.34f*Sin(roll));
                    }
                    else
                    {
                        // Compliant stop, steel catch and short pneumatic tail.
                        float body=p*(hoist ? 173 : 257);
                        data[i]=Min(1,1900*t)*(.37f*Sin(body)*Exp(-34*t)
                            +.23f*Sin(3.41f*body)*Exp(-57*t)+.155f*Sin(6.18f*body)*Exp(-81*t)
                            +.45f*bearing*Exp(-25*t)+.19f*friction*Exp(-184*t));
                    }
                }
                var clip=AudioClip.Create(label,data.Length,1,rate,false);
                clip.SetData(data,0);
                if(loop) driveClip=clip;
                else strikeClip=clip;
                return clip;
            }
        }
    }
}
