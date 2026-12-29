using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace BORis
{
    // The clock supplies long-lived routes (including a restore mid-crossing).
    // The local phase only moves joints, wakes and wind-driven details.
    [DisallowMultipleComponent,DefaultExecutionOrder(80)]
    public sealed partial class CoastLife : MonoBehaviour
    {
        CoastalWeather weather;
        WorkshopSession session;
        TideCoast tide;
        Transform habitat;

        static void Show(Transform node,bool state)
        {
            if(node.gameObject.activeSelf!=state) node.gameObject.SetActive(state);
        }

        void Awake()
        {
            weather=GetComponent<CoastalWeather>();
            tide=GetComponent<TideCoast>();
            session=FindAnyObjectByType<WorkshopSession>(FindObjectsInactive.Include);
            coating=new Material(Resources.Load<Shader>("CoastLife")){name="Enamel, plumage and navigation lights"};
            habitat=Group(transform.Find("Ocean frontage"),"Seaward neighbours");
            BuildBird();
            BuildInspector();
            BuildCraft();
            BuildPool();
            Show(habitat,false);
        }

        void LateUpdate()
        {
            if(!session || !session.IsProgressReady || !session.Opening.HasStartedShift ||
                !session.isActiveAndEnabled || Time.timeScale==0) return;
            bool newShift=session.Day!=lastDay;
            float clock=weather.Hour*115;
            float local=(float)(session.PlaySeconds%3600);
            Show(habitat,true);
            Birds(clock);
            NoticeCoast();
            Inspection(weather.MachineryClock,local);
            Ships(clock,local,newShift);
            Shoal(Time.time);
            lastDay=session.Day;
        }

        readonly Transform[] fish = new Transform[6];
        readonly Transform[] fins = new Transform[6];
        Transform shoal;
        float shelter, circuit, dart;

        // One asynchronous pair feeds both the close water track and all six
        // swimmers. An unsupported device keeps quiet circulation and ambience.
        internal float SpillAtLip { get; private set; }
        internal float SpillAtShoal { get; private set; }
        internal float SpillAccent { get; private set; }
        ComputeShader notch;
        int sampleKernel;
        ComputeBuffer gauge;
        System.Action<AsyncGPUReadbackRequest> receiveSample;
        bool sampling, primed;
        float nextSample, lipMean, shoalMean;

        void SampleWater(float t)
        {
            if(!notch || sampling || t<nextSample) return;
            nextSample=t+.05f;
            gauge??=new ComputeBuffer(1,2*sizeof(float));
            notch.SetFloat("_WaterLevel",tide.SeaLevel);
            notch.SetFloat("_WakeTime",tide.WakeAge);
            notch.SetVector("_BorisSky",Shader.GetGlobalVector("_BorisSky"));
            notch.SetVector("_NotchClock",new Vector4(0,t,0,0));
            notch.SetBuffer(sampleKernel,"Notch",gauge);
            notch.Dispatch(sampleKernel,1,1,1);
            sampling=true;
            AsyncGPUReadback.Request(gauge,receiveSample);
        }

        void ReceiveSample(AsyncGPUReadbackRequest request)
        {
            sampling=false;
            if(gauge==null || request.hasError) return;
            var reading=request.GetData<Vector2>()[0];
            SpillAtLip=reading.x;
            SpillAtShoal=reading.y;
            if(primed) return;
            lipMean=reading.x;
            shoalMean=reading.y;
            primed=true;
        }

        void OnDisable()
        {
            Shader.SetGlobalVector(ProbeId,Vector4.zero);
            Shader.SetGlobalVector(SledId,Vector4.zero);
            gauge?.Release();
            gauge=null;
            primed=false;
            SpillAccent=SpillAtLip=SpillAtShoal=lipMean=shoalMean=dart=0;
        }

        void BuildPool()
        {
            if(SystemInfo.supportsComputeShaders && SystemInfo.supportsAsyncGPUReadback)
            {
                notch=Resources.Load<ComputeShader>("TideNotch");
                if(notch)
                {
                    sampleKernel=notch.FindKernel("SampleNotch");
                    receiveSample=ReceiveSample;
                }
            }
            shoal=Group(habitat,"Tidal pool shoal");
            for(int i=0;i<fish.Length;i++)
            {
                // The silver band catches light only as the flank rolls up.
                Loft(0x91aba5,12,new(-.052f,.001f,.004f,.002f),new(-.022f,.002f,.009f,.005f),
                    new(.007f,0,.013f,.009f),new(.033f,0,.011f,.007f),new(.053f,.002f,.002f,.002f));
                for(int j=0;j<colours.Count;j++)
                {
                    int side=Min(j%12,12-j%12);
                    colours[j]=side switch {
                        0 or 1 => Tint(i%2==0 ? 0x3f6a67 : 0x49636a,.58f),
                        2 => Tint(0x7fa7a6,.67f),
                        3 => Tint(0xd4e5df,.87f),
                        _ => Tint(0xa6b9ae,.56f) };
                }
                Shaft(new(.035f,.003f,-.007f),new(.035f,.003f,.007f),.002f,Ink,7);
                fish[i]=Finish(shoal,"Silverside");
                for(int sign=-1;sign<=1;sign+=2)
                    Loft(0x688880,6,new(-.022f,sign*.013f,.001f,.0006f),
                        new(-.012f,sign*.005f,.006f,.001f),new(0,.001f,.003f,.002f));
                fins[i]=Finish(fish[i],"Tail fin");
                fins[i].localPosition=Vector3.left*.05f;
                fish[i].localScale=Vector3.one*(.79f+.048f*i);
            }
        }

        bool seenBird, seenBeam;
        int lightDay=-1;
        Transform watching;
        Quaternion rest, lastPose;
        float attention;
        Vector3 sight;

        // A brief glance at the source, only while Boris is idle at the counter.
        // Existing dialogue, walk and ending animations always have priority.
        void NoticeCoast()
        {
            var boris=session.Companion;
            bool visible=session.Opening.CurtainProgress>.84f;
            bool beam=visible && Shader.GetGlobalVector("_BorisCoast").y>.14f;
            bool landed=visible && GullPerched;
            bool first=beam && !seenBeam && lightDay!=session.Day;
            bool notice=first || (landed && !seenBird);
            seenBird=landed;
            seenBeam=beam;
            if(watching && Quaternion.Angle(watching.localRotation,lastPose)>.35f) watching=null;
            if(!boris || !boris.Walk || !boris.Walk.AtCounter || boris.Walk.IsWalking ||
                session.Ending!=ShiftEnding.None || session.IsIntroductionPending || !boris.TalkAnchor)
            {
                if(watching) watching.localRotation=rest;
                watching=null;
                return;
            }
            if(notice && !watching)
            {
                watching=boris.TalkAnchor;
                rest=watching.localRotation;
                sight=first ? (Vector3)Shader.GetGlobalVector("_BorisTower") : GullPosition;
                attention=0;
                if(first) lightDay=session.Day;
            }
            if(!watching)return;
            attention+=Time.deltaTime;
            if(attention<1.8f) boris.FaceServiceVisitor(sight);
            else watching.localRotation=Quaternion.Slerp(watching.localRotation,rest,1-Exp(-6*Time.deltaTime));
            lastPose=watching.localRotation;
            if(attention>2.7f) { watching.localRotation=rest; watching=null; }
        }

        void Shoal(float t)
        {
            SampleWater(t);
            float dt=Time.deltaTime;
            // Only a rising front makes a splash. A submerged sill must not
            // keep the school startled or raise the continuous bed of sound.
            float follow=1-Exp(-2.9f*dt);
            lipMean=Lerp(lipMean,SpillAtLip,follow);
            shoalMean=Lerp(shoalMean,SpillAtShoal,follow);
            SpillAccent=Clamp01(1.36f*(SpillAtLip-lipMean));
            float startle=Clamp01(1.6f*(SpillAtShoal-shoalMean));
            dart=Lerp(dart,startle,1-Exp(-(startle>dart ? 15 : 3)*dt));

            // Retained water never drains. Tighten the circuit behind the
            // ridge at low water instead of despawning the whole school.
            float depth=InverseLerp(-1.14f,-.98f,tide.SeaLevel);
            shelter=MoveTowards(shelter,Max(1-depth,weather.Storm),dt*.37f);
            float width=.64f-.22f*shelter;
            float speed=.51f+.12f*Sin(t*.91f)+.059f*Sin(t*1.63f)+.94f*dart;
            circuit=Repeat(circuit+speed*dt,2*PI);
            for(int i=0;i<fish.Length;i++)
            {
                float a=circuit-i*.635f+.053f*Sin(t*.86f+i*.65f);
                float x=Sin(a), z=Cos(a);
                float side=.233f+.018f*Sin(t*.64f+i*2.28f);
                float turn=side*side/(width*width*z*z+side*side*x*x);
                float bank=(11+18*turn+27*dart)*Sin(a+.66f);
                float beat=Sin(t*13.4f+5*circuit+i*2.4f);
                fish[i].SetPositionAndRotation(
                    new(1.03f-.31f*shelter+width*x,-1.242f-.011f*dart-.005f*shelter+
                        .009f*Sin(t*1.28f+i*2.47f),9.39f+side*z),
                    Quaternion.Euler(bank,Atan2(side*x,width*z)*Rad2Deg+2*beat,3*z-4*dart));
                fins[i].localRotation=Quaternion.Euler(0,(17+15*dart)*beat,0);
            }
        }
    }
}
