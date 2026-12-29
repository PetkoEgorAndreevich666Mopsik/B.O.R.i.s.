using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        Material inspectorPaint;
        Transform inspectionLamp, hoist, sled, casing, oldCover, newCover, probe, probeTip, winch;
        readonly Transform[] cables=new Transform[2];
        const float BerthHeight=42.4f, StandOff=.38f, CableInset=.105f;
        float carriageHeight=BerthHeight, lastInspectionClock=-1, extension;
        float verticalSpeed, recallTime, recallOrigin, recallVelocity;
        float freedom, releaseFreedom, swing, swingSpeed, rollLag, rollSpeed;
        bool recalled, parked;
        static readonly int SledId=Shader.PropertyToID("_BorisCarriage");
        static readonly int ProbeId=Shader.PropertyToID("_BorisProbe");
        public bool Inspecting {get; private set;}
        public int InspectorStep {get; private set;}
        public float HoistDrive {get; private set;}
        public float ProbeTravel {get; private set;}
        public Vector3 InspectorPosition => sled.position;

        // Station coordinates follow the 3° concrete face. The origin is on
        // the wall directly behind the centre of the parked inspector.
        static Vector3 Fairlead(int side) =>
            new(side==0 ? -.35f : .35f,.86f,StandOff-CableInset);

        void BuildInspectorStation()
        {
            // Bottom-entry weather hood. The retracted probe reaches X=-.80,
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
            var common=coating;
            inspectorPaint=new Material(common){name="C-08 • winch enamel and work lamp"};
            inspectorPaint.SetFloat("_Inspector",1);
            coating=inspectorPaint;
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
                // Forged clevis on the through-post, with a pin and thimble.
                Shaft(new(x,.38f,-CableInset),new(x,.44f,-CableInset),.092f,Ochre,12);
                for(int s=-1;s<=1;s+=2)
                    Case(new(x+s*.048f,.483f,-CableInset),new(.032f,.139f,.091f),Ochre);
                Shaft(new(x-.081f,.51f,-CableInset),new(x+.081f,.51f,-CableInset),.026f,Ink,12);
                Shaft(new(x-.086f,.51f,-CableInset),new(x+.086f,.51f,-CableInset),.017f,Pearl,6);
                Shaft(new(x,.51f,-CableInset),new(x,.616f,-CableInset),.032f,Graphite,12,.017f);
            }
            Case(new(0,0,-.148f),new(.84f,.58f,.089f),Graphite);
            Case(new(0,.012f,.058f),new(.984f,.585f,.439f),0xa96b25);
            Case(new(0,.264f,.068f),new(1.029f,.116f,.456f),Ochre);
            Case(new(0,-.226f,.073f),new(1.016f,.083f,.446f),Ink);
            for(int k=-1;k<=1;k+=2)
            {
                for(int j=0;j<3;j++)
                    Case(new(k*.496f,-.192f+j*.03f,.139f),new(.016f,.015f,.15f),Ink);
                Case(new(.436f*k,.009f,.278f),new(.058f,.405f,.047f),Ink);
                Case(new(.435f*k,.114f,.308f),new(.039f,.047f,.015f),Pearl);
                Case(new(.38f*k,-.271f,.076f),new(.18f,.082f,.486f),Graphite);
                Shaft(new(.395f*k,-.225f,.305f), new(.395f*k,-.225f,.331f),.023f,Slate,6);
            }
            // Short trunnion over the slide. The optical head is free to
            // follow the moving shoe without swinging through the rain hood.
            Case(new(-.531f,.202f,.096f),new(.095f,.143f,.197f),Ink);
            Case(new(-.593f,.266f,.093f),new(.192f,.043f,.209f),Ochre);
            Shaft(new(-.647f,.261f,.093f),new(-.647f,.178f,.093f),.043f,Slate,12);
            Shaft(new(-.647f,.219f,.093f),new(-.647f,.181f,.093f),.052f,Gold,12);
            // Collars protect the two cable glands. The drum is visible between them.
            Shaft(new(-.28f,.351f,.045f),new(.28f,.351f,.045f),.099f,Graphite,18);
            for(int i=-4;i<=4;i++)
                Shaft(new(.051f*i-.016f,.351f,.045f),new(.051f*i+.016f,.351f,.045f),.107f,Slate,18);
            Shaft(new(-.558f,.02f,-.09f),new(-.36f,.02f,-.09f),.087f,Graphite,16);
            Shaft(new(-.584f,.02f,-.09f),new(-.538f,.02f,-.09f),.093f,Ochre,16);
            Shaft(new(-.616f,.02f,-.09f),new(-.583f,.02f,-.09f),.055f,Seal,16,.069f);
            casing=Finish(sled,"Service carriage");
            Shaft(new(0,0,-.058f),new(0,0,.03f),.076f,Graphite,16,.082f);
            Shaft(new(0,0,-.033f),new(0,0,.017f),.085f,Ochre,16);
            Shaft(new(0,0,.028f),new(0,0,.047f),.079f,Pearl,16,.07f);
            Shaft(new(0,0,.047f),new(0,0,.063f),.066f,Lamp,16,.059f,1);
            inspectionLamp=Finish(sled,"Gimballed work lamp");
            inspectionLamp.localPosition=new(-.647f,.153f,.093f);
            Case(new(0,.099f,0),new(.026f,.03f,.18f),Red);
            winch=Finish(sled,"Reel");
            winch.localPosition=new(.263f,.351f,.045f);
            for(int i=0;i<2;i++)
            {
                Case(new(0,.021f,.281f),new(.705f,.396f,.048f),Seal);
                Case(new(0,.021f,.317f),new(.68f,.37f,.044f),i==0 ? Ochre : Teal);
                foreach(int s in new[]{-1,1})
                foreach(int j in new[]{-1,1})
                {
                    Shaft(new(.287f*s,.021f+.132f*j,.335f),new(.287f*s,.021f+.132f*j,.347f),.037f,Ink,16);
                    Shaft(new(.287f*s,.021f+.132f*j,.346f),new(.287f*s,.021f+.132f*j,.365f),
                        .023f,Slate,6,.02f,.75f);
                }
                Case(new(-.055f,.018f,.341f),new(.322f,.194f,.012f),Ink);
                for(int j=-2;j<=2;j++)
                    Case(new(-.055f,.018f+j*.035f,.349f),new(.306f,.017f,.02f),i==0 ? 0x925421 : 0x467b79);
                Case(new(.174f,.058f,.341f),new(.089f,.112f,.01f),Graphite);
                Case(new(.174f,.083f,.349f),new(.066f,.023f,.008f),Pearl);
                if(i==0) oldCover=Finish(sled,"Service hatch");
                else newCover=Finish(sled,"Turquoise replacement");
            }
            // Retain 66 mm of overlap in the sleeve at full traverse.
            Shaft(new(-.062f,0,-.09f),new(.55f,0,-.09f),.029f,Pearl,12,-1,.72f);
            Shaft(new(-.062f,0,-.024f),new(-.062f,0,-.165f),.068f,Ochre,16);
            Shaft(new(-.062f,0,-.143f),new(-.062f,0,-.199f),.056f,Graphite,16,.043f);
            Shaft(new(-.062f,0,-.031f),new(-.062f,0,-.011f),.055f,Slate,12,.044f);
            probe=Finish(sled,"Travelling gauge");
            Shaft(new(0,0,0),new(0,0,-.172f),.021f,Pearl,12);
            Shaft(new(0,0,-.142f),new(0,0,-.173f),.028f,Ink,16,.049f);
            Shaft(new(0,0,-.172f),new(0,0,-.184f),.046f,Lamp,16,.042f,1);
            Shaft(new(0,0,-.183f),new(0,0,-.19f),.038f,Seal,16,.033f);
            probeTip=Finish(probe,"Contact");
            for(int i=0;i<2;i++)
            {
                Shaft(Vector3.zero,Vector3.up,.012f,Graphite,7);
                cables[i]=Finish(sled,"Suspension line");
                cables[i].localPosition=new(Fairlead(i).x,.51f,-CableInset);
            }
            coating=common;
        }

        void MoveInspector(float height,float sway,float clearance,float bank)
        {
            carriageHeight=height;
            var rise=hoist.localRotation*Vector3.up;
            float along=(height-BerthHeight+clearance*rise.z)/rise.y;
            Vector3 offset=new(sway,along,StandOff+clearance);
            Quaternion roll=Quaternion.AngleAxis(bank,Vector3.forward);
            sled.SetLocalPositionAndRotation(hoist.localPosition+hoist.localRotation*offset,hoist.localRotation*roll);
            for(int i=0;i<cables.Length;i++)
            {
                var cable=cables[i];
                Vector3 span=Quaternion.Inverse(roll)*(Fairlead(i)-offset)-cable.localPosition;
                // Even a fraction of a degree matters over the 34 m drop.
                cable.localRotation=Quaternion.LookRotation(Vector3.Cross(Vector3.right,span),span);
                cable.localScale=new(1,span.magnitude,1);
            }
            winch.localRotation=Quaternion.Euler(height*530,0,0);
        }

        // Integrate the eased motor speed. Distance is measured from the start
        // of the stroke, so the last few centimetres do not depend on frame rate.
        static float RampDistance(float time,float duration,float from,float to,out float speed)
        {
            float f=time/duration;
            speed=SmoothStep(from,to,f);
            return time*(from+(to-from)*f*f*(1-.5f*f));
        }

        float RecallHeight(float dt)
        {
            if(recallTime==0)
            {
                recallOrigin=carriageHeight;
                recallVelocity=verticalSpeed;
                releaseFreedom=freedom;
            }
            recallTime+=dt;
            float time=recallTime;
            float start=recallOrigin;
            float initial=recallVelocity;
            // A gust can catch the carriage on the way down. Arrest that
            // descent before winding in, without jumping to an upward velocity.
            if(initial<0)
            {
                float reverse=-initial*.16f;
                if(time<reverse)
                    return start+RampDistance(time,reverse,initial,0,out verticalSpeed);
                start+=.5f*initial*reverse;
                time-=reverse;
                initial=0;
            }

            // Time per m/s of speed change. Take longer to ease into the hood.
            // Each ramp covers (v0+v1)*duration/2. Solve for a lower peak on
            // short trips, preserving any faster ascent already in progress.
            const float up=.18f, down=.24f;
            float gap=Max(0,BerthHeight-start);
            float peak=Max(initial,Min(5,Sqrt((2*gap+up*initial*initial)/(up+down))));
            float ramp=up*(peak-initial);
            float brake=down*peak;
            float runIn=.5f*(peak+initial)*ramp;
            float cruise=peak>0 ? Max(0,(gap-runIn)/peak-.5f*brake) : 0;
            if(time<ramp)
                return start+RampDistance(time,ramp,initial,peak,out verticalSpeed);
            time-=ramp;
            if(time<cruise)
            {
                verticalSpeed=peak;
                return start+runIn+time*peak;
            }
            time-=cruise;
            if(time<brake)
                return BerthHeight-RampDistance(brake-time,brake,0,peak,out verticalSpeed);
            verticalSpeed=0;
            return BerthHeight;
        }

        void SuspendInspector(float height,float t,float dt,bool continuous)
        {
            float drop=Max(0,BerthHeight-height);
            float gust=.36f+.64f*weather.Storm;
            float wind=gust*(.7f*Sin(t*1.87f)+.3f*Sin(t*3.25f+.4f));
            // A shorter pair of lines stiffens the suspension. The shell
            // rolls behind the carriage as it changes direction in a gust.
            if(!continuous || parked)
            {
                swing=rollLag=swingSpeed=rollSpeed=0;
            }
            else if(dt>0)
            {
                float omega=Lerp(5.5f,3.4f,Clamp01(drop/22));
                // Substep the damped spring across long frames.
                int steps=Max(1,CeilToInt(dt*90));
                float step=dt/steps;
                for(int i=0;i<steps;i++)
                {
                    swingSpeed+=step*omega*(omega*(wind*freedom-swing)-1.12f*swingSpeed);
                    swing+=step*swingSpeed;
                }
                rollLag=SmoothDamp(rollLag,swing,ref rollSpeed,.19f,Infinity,dt);
            }
            // The guide rollers settle against the concrete before contact.
            // The entrance to the hood admits only a centred, upright sled.
            float free=freedom*SmoothStep(0,1,drop/3.7f);
            float lateral=.103f*Clamp(swing,-1,1);
            float clearance=.047f+.015f*gust*Sin(t*2.4f)+.006f*Clamp(rollLag-swing,-1,1);
            MoveInspector(height,free*lateral,free*clearance,free*2.4f*Clamp(rollLag,-1,1));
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
            if(!continuous || (route>=73 && parked)) recalled=false;
            if(weather.Storm>=.85f || job.inspectorAway) recalled=true;
            bool running=route<73 && !recalled;
            Inspecting=running && route>=0;
            bool visibilityChanged=sled.gameObject.activeSelf==job.inspectorAway;
            Show(sled,!job.inspectorAway);
            Show(newCover,job.inspectorReturned && job.newCover);
            Show(oldCover,!job.inspectorReturned || !job.newCover);
            if(!running && parked && !visibilityChanged) return;

            // The hoist sound follows the derivative of the eased stroke.
            // Use the coast clock so restoring a shift recreates the same pose.
            int row=Clamp(FloorToInt(route/18),0,3);
            float u=running ? route-row*18 : 0;
            float release=row==3 ? 13 : 13.2f;
            float h;
            if(!running)
            {
                if(!continuous || job.inspectorAway || !recalled || parked)
                {
                    // Loading a different hour has no preceding motion to inherit.
                    extension=ProbeTravel=verticalSpeed=freedom=recallTime=0;
                    h=BerthHeight;
                }
                else if(extension>0 || ProbeTravel>0)
                {
                    // No cable motion until the tip and slide are both home.
                    extension=MoveTowards(extension,0,3*dt);
                    if(extension==0) ProbeTravel=MoveTowards(ProbeTravel,0,2*dt);
                    h=carriageHeight;
                    verticalSpeed=freedom=0;
                }
                else
                {
                    h=RecallHeight(dt);
                    freedom=SmoothStep(releaseFreedom,1,recallTime/.54f);
                }
                parked=h>=BerthHeight && verticalSpeed==0;
                InspectorStep=parked ? 0 : recallTime>0 ? 1 : 4;
            }
            else
            {
                parked=false;
                recallTime=0;
                bool descending=route<2.5f, returning=route>=67;
                float duration=descending ? lead+2.5f : returning ? 6 : 4.8f;
                float f=Clamp01((descending ? route+lead : u-release)/duration);
                float start=descending ? BerthHeight : 8.4f+row*4;
                float end=descending ? 8.4f : returning ? BerthHeight : start+4;
                h=SmoothStep(start,end,f);
                verticalSpeed=6*(end-start)*f*(1-f)/duration;
                InspectorStep=descending || u>=release ? 1 : u<3.95f ? 2 : u<11.6f ? 3 : 4;

                // Lift the shoe off the seal first, then pull the slide home.
                extension=SmoothStep(0,1,(u-2.8f)/1.15f)*(1-SmoothStep(0,1,(u-11.6f)/.49f));
                float sweep=SmoothStep(0,1,(u-4)/6);
                if(!job.inspectorReturned)
                {
                    // Worn slide hesitates and makes two short retries.
                    float retry=Clamp01((u-7.8f)/3.8f);
                    sweep=Min(.69f,sweep)-.083f*(1-Cos(retry*4*PI));
                }
                ProbeTravel=sweep*(1-SmoothStep(0,1,(u-12.1f)/.8f));

                float braking=row==0 ? 2.03f : 0;
                freedom=1-SmoothStep(0,1,(u-braking)/.75f)+SmoothStep(0,1,(u-12.92f)/.55f);
            }
            HoistDrive=Abs(verticalSpeed)/6;
            SuspendInspector(h,t,dt,continuous);

            // The seal in CoastPatina is horizontal in world space. Correct
            // for the 3° slope between the sled centre and the actual contact.
            float elevation=StandOff*Tan(3*Deg2Rad);
            probe.localPosition=new(-.67f-.43f*ProbeTravel,elevation,0);
            probeTip.localPosition=new(-.062f,0,-.09f-.1f*extension);
            Vector3 contact=probe.TransformPoint(new Vector3(-.062f,0,-StandOff));
            inspectionLamp.rotation=Quaternion.LookRotation(contact-inspectionLamp.position,sled.up);
            Vector3 centre=sled.position;
            float intensity=job.inspectorAway ? 0 : SmoothStep(0,1,extension);
            Shader.SetGlobalVector(ProbeId,new Vector4(contact.x,contact.y,contact.z,intensity));
            Shader.SetGlobalVector(SledId,new Vector4(centre.x,centre.y,centre.z,job.inspectorAway ? 0 : 1));
        }
    }
}
