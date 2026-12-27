using UnityEngine;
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
            Birds(clock,local);
            NoticeCoast();
            Inspection(clock,local);
            Ships(clock,local,newShift);
            Shoal(local);
            lastDay=session.Day;
        }

        readonly Transform[] fish = new Transform[6];
        readonly Transform[] fins = new Transform[6];
        Transform shoal;
        float shelter;

        void BuildPool()
        {
            shoal=Group(habitat,"Tidal pool shoal");
            for(int i=0;i<fish.Length;i++)
            {
                Loft(i%2==0 ? 0x82aaa1 : 0x769a98,9,new(-.052f,.001f,.004f,.002f),
                    new(.007f,0,.013f,.009f),new(.033f,0,.011f,.007f),new(.053f,.002f,.003f,.003f));
                Shaft(new(-.036f,.002f,0),new(.027f,.008f,0),.003f,0x406e72,6,.004f);
                Shaft(new(-.029f,.002f,.004f),new(.033f,.002f,.007f),.0014f,Pearl);
                Shaft(new(-.029f,.002f,-.004f),new(.033f,.002f,-.007f),.0014f,Pearl);
                fish[i]=Finish(shoal,"Silverside");
                Loft(0x688880,8,new(-.02f,0,.013f,.001f),new(0,0,.003f,.002f));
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
            // The school slips under the overhang as the water retreats.
            float depth=InverseLerp(-1.06f,-.85f,tide.SeaLevel);
            shelter=MoveTowards(shelter,Max(1-depth,weather.Storm),Time.deltaTime*.37f);
            Show(shoal,shelter<.999f);
            if(!shoal.gameObject.activeSelf) return;
            for(int i=0;i<fish.Length;i++)
            {
                float a=t*.57f+i*.23f+.29f*Sin(.68f*t+i*.05f);
                float width=.56f-i*.034f, side=.23f-i*.022f;
                fish[i].SetPositionAndRotation(
                    new(1.08f+width*Sin(a)-shelter*.76f,-1.248f-.013f*i,
                        9.43f+side*Cos(a)+.02f*Sin(t*1.5f+i)),
                    Quaternion.Euler(0,Atan2(side*Sin(a),width*Cos(a))*Rad2Deg,5*Cos(a)));
                fins[i].localRotation=Quaternion.Euler(0,20*Sin(t*15+i),0);
            }
        }
    }
}
