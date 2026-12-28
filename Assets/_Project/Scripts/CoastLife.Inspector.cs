using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        Transform hoist, sled, casing, oldCover, newCover, probe, probeTip, winch;
        readonly Transform[] cables=new Transform[2];
        const float BerthHeight=42.4f, StandOff=.38f, CableInset=.105f;
        float carriageHeight=BerthHeight, lastInspectionClock=-1;
        bool recalled, parked;
        Light scanLight;
        public bool Inspecting {get; private set;}
        public float ProbeTravel {get; private set;}
        public Vector3 InspectorPosition => sled.position;

        // Station coordinates follow the 3° concrete face. The origin is on
        // the wall directly behind the centre of the parked inspector.
        static Vector3 Fairlead(int side) =>
            new(side==0 ? -.35f : .35f,.86f,StandOff-CableInset);

        void BuildInspectorStation()
        {
            // Bottom-entry weather hood. The retracted probe reaches X=-.804,
            // the cover reaches Z=.745. Keep the whole throat clear below Y=.86.
            for(int i=0;i<2;i++)
            {
                float x=i==0 ? -.94f : .94f;
                Case(new(x,.29f,.036f),new(.16f,1.64f,.096f),Ink);
                Case(new(x,.3f,.476f),new(.082f,1.53f,.872f),Graphite);
                Case(new(x,.275f,.904f),new(.11f,1.48f,.074f),Slate);
                foreach(float y in new[]{-.43f,1.01f})
                    Shaft(new(x,y,.054f),new(x,y,.13f),.051f,Slate,6);
                var eye=Fairlead(i);
                Shaft(eye,eye+.129f*Vector3.up,.043f,Ochre,10,.082f);
                Shaft(eye+.085f*Vector3.up,eye+.18f*Vector3.up,.097f,Ink,10);
            }
            Case(new(0,1.064f,.47f),new(2.08f,.126f,.951f),Slate);
            Case(new(0,.985f,.902f),new(2.02f,.158f,.116f),Ink);
            Case(new(0,.262f,.887f),new(1.88f,1.33f,.071f),Graphite);
            Case(new(0,-.397f,.887f),new(1.96f,.082f,.104f),Slate);
            hoist=Finish(habitat,"C-08 • inspector hoist");
            hoist.localRotation=Quaternion.Euler(-3,0,0);
            var rise=hoist.localRotation*Vector3.up;
            float along=(BerthHeight-4.4f+StandOff*rise.z)/rise.y;
            hoist.localPosition=new Vector3(14.94f,4.4f,3.4f)+rise*along;
        }

        void BuildInspector()
        {
            BuildInspectorStation();
            sled=Group(habitat,"C-08 • seam inspector");
            // Rubber wheels and their forks run on the concrete plane, with
            // 38 cm from the running surface to the centre of the housing.
            for(int k=0;k<2;k++)
            {
                float x=k==0 ? -.35f : .35f;
                foreach(int j in new[]{-1,1})
                {
                    Vector3 axle=new(x,.238f*j,-.285f);
                    Shaft(axle-.07f*Vector3.right,axle+.07f*Vector3.right,.095f,Seal,20);
                    Shaft(axle-.099f*Vector3.right,axle+.099f*Vector3.right,.046f,Slate,12);
                    Shaft(axle-.11f*Vector3.right,axle+.11f*Vector3.right,.027f,Pearl,6);
                    for(int s=-1;s<=1;s+=2)
                        Case(axle+new Vector3(s*.082f,0,.115f),new(.018f,.104f,.28f),Graphite);
                }
                Shaft(new(x,-.33f,-.105f),new(x,.46f,-.105f),.079f,Slate);
                Shaft(new(x,.39f,-.105f),new(x,.57f,-.105f),.043f,Ochre);
            }
            Case(new(0,0,-.148f),new(.84f,.58f,.089f),Graphite);
            Case(new(0,.012f,.058f),new(.984f,.585f,.439f),0xa96b25);
            Case(new(0,.264f,.068f),new(1.029f,.116f,.456f),Ochre);
            Case(new(0,-.226f,.073f),new(1.016f,.083f,.446f),Ink);
            for(int k=-1;k<=1;k+=2)
            {
                for(int j=0;j<6;j++)
                    Case(new(k*.496f,-.105f+j*.052f,.139f),new(.016f,.019f,.15f),Slate);
                Case(new(.436f*k,.009f,.278f),new(.058f,.405f,.047f),Ink);
                Case(new(.435f*k,.114f,.308f),new(.039f,.047f,.015f),Lamp,1);
            }
            // Collars protect the two cable glands. The drum is visible between them.
            Shaft(new(-.28f,.351f,.045f),new(.28f,.351f,.045f),.099f,Graphite,18);
            for(int i=-4;i<=4;i++)
                Shaft(new(.051f*i-.016f,.351f,.045f),new(.051f*i+.016f,.351f,.045f),.107f,Slate,18);
            Shaft(new(-.65f,0,-.07f),new(-.36f,0,-.07f),.092f,Graphite,10);
            Shaft(new(-.69f,0,-.07f),new(-.62f,0,-.07f),.103f,Ochre,10);
            casing=Finish(sled,"Service carriage");
            Case(new(0,.099f,0),new(.026f,.03f,.18f),Red);
            winch=Finish(sled,"Reel");
            winch.localPosition=new(.263f,.351f,.045f);
            for(int i=0;i<2;i++)
            {
                Case(new(0,.021f,.281f),new(.705f,.396f,.048f),Seal);
                Case(new(0,.021f,.317f),new(.68f,.37f,.044f),i==0 ? Ochre : Teal);
                foreach(int s in new[]{-1,1})
                foreach(int j in new[]{-1,1})
                    Shaft(new(.287f*s,.021f+.132f*j,.336f),new(.287f*s,.021f+.132f*j,.365f),
                        .023f,Slate,6,.02f,.75f);
                if(i==0)
                {
                    for(int j=-2;j<=2;j++) Case(new(j*.057f,.025f,.34f),new(.022f,.192f,.01f),0x75471d);
                    oldCover=Finish(sled,"Service hatch");
                }
                else newCover=Finish(sled,"Turquoise replacement");
            }
            Shaft(new(-.082f,0,-.07f),new(.38f,0,-.07f),.043f,Pearl,12);
            Case(new(-.062f,0,-.07f),new(.143f,.17f,.152f),Ink);
            Case(new(-.062f,0,-.118f),new(.12f,.102f,.087f),Ochre);
            Shaft(new(-.062f,0,-.147f),new(-.062f,0,-.201f),.045f,Slate);
            probe=Finish(sled,"Travelling gauge");
            Shaft(new(0,0,0),new(0,0,-.184f),.024f,Pearl);
            Shaft(new(0,0,-.174f),new(0,0,-.191f),.041f,Lamp,12,.032f,1);
            probeTip=Finish(probe,"Contact");
            scanLight=probeTip.gameObject.AddComponent<Light>();
            scanLight.type=LightType.Point;
            scanLight.range=.32f;
            scanLight.color=new Color(1,.72f,.35f);
            scanLight.shadows=LightShadows.None;
            for(int i=0;i<2;i++)
            {
                Shaft(Vector3.zero,Vector3.up,.012f,Graphite,7);
                cables[i]=Finish(sled,"Suspension line");
                cables[i].localPosition=new(Fairlead(i).x,.51f,-CableInset);
            }
        }

        void MoveInspector(float height,float sway,float clearance)
        {
            carriageHeight=height;
            var rise=hoist.localRotation*Vector3.up;
            float along=(height-BerthHeight+clearance*rise.z)/rise.y;
            Vector3 offset=new(sway,along,StandOff+clearance);
            sled.SetLocalPositionAndRotation(hoist.localPosition+hoist.localRotation*offset,hoist.localRotation);
            for(int i=0;i<cables.Length;i++)
            {
                var cable=cables[i];
                Vector3 span=Fairlead(i)-offset-cable.localPosition;
                // Even a fraction of a degree matters over the 34 m drop.
                cable.localRotation=Quaternion.LookRotation(Vector3.Cross(Vector3.right,span),span);
                cable.localScale=new(1,span.magnitude,1);
            }
            winch.localRotation=Quaternion.Euler(height*530,0,0);
        }

        void Inspection(float clock,float t)
        {
            var job=weather.Progress;
            // Use the preceding idle interval for the descent. The four scan
            // windows and the end of the trip stay on the original clock.
            const float lead=9.5f;
            float route=Repeat(clock-18.5f*115+6+lead,183)-lead;
            float dt=clock-lastInspectionClock;
            lastInspectionClock=clock;
            bool continuous=dt>=0 && dt<1 && session.Day==lastDay;
            if(!continuous || route>=73) recalled=false;
            if(weather.Storm>=.85f || job.inspectorAway) recalled=true;
            bool running=route<73 && !recalled;
            Inspecting=running && route>=0;
            Show(sled,!job.inspectorAway);
            Show(newCover,job.inspectorReturned && job.newCover);
            Show(oldCover,!job.inspectorReturned || !job.newCover);
            if(!running && parked) return;

            // Four scans. Brake against the wall, extend the contact pin, scan
            // the seam, retract the pin and only then wind both cables.
            int row=Clamp(FloorToInt(route/18),0,3);
            float u=running ? route-row*18 : 0;
            float travel=SmoothStep(0,1,(u-13.2f)/4.8f);
            float h=8.4f+4*(row+travel);
            float clearance=.046f*Sin(PI*travel);
            if(!running)
            {
                // Reel in on a storm warning. Wait for the next departure
                // instead of jumping back onto a half-completed scan.
                h=continuous && !job.inspectorAway ? MoveTowards(carriageHeight,BerthHeight,5*dt) : BerthHeight;
            }
            else if(route<2.5f) h=SmoothStep(BerthHeight,8.4f,(route+lead)/(lead+2.5f));
            else if(route>67)
            {
                h=SmoothStep(20.4f,BerthHeight,(route-67)/6);
                clearance=0;
            }
            parked=!running && h==BerthHeight;
            MoveInspector(h,.016f*Sin(1.4f*t)*clearance,clearance);
            float reach=SmoothStep(0,1,(u-2.8f)/1.15f)*(1-SmoothStep(0,1,(u-11.6f)/1.3f));
            float sweep=SmoothStep(0,1,(u-4)/6);
            if(!job.inspectorReturned)
                sweep=Min(.69f,sweep)-.105f*(1-Cos(Max(0,u-7.8f)*5.5f));
            ProbeTravel=reach*sweep;
            probe.localPosition=Vector3.left*(.67f+.43f*ProbeTravel);
            probeTip.localPosition=new(-.062f,0,-.09f-.098f*reach);
            scanLight.intensity=reach*reach*.038f;
            scanLight.enabled=reach>.2f;
        }
    }
}
