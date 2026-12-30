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

        float dart;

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
            notch.SetVector("_BorisFront",Shader.GetGlobalVector("_BorisFront"));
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
            if(tide) tide.ShadePool(null,Vector3.zero);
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
            BuildPoolAnimals();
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

            MovePoolAnimals(dt);
        }
    }
}
