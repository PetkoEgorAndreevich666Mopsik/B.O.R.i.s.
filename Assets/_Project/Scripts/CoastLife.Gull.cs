using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        Transform bird,breast;
        Material plumage;
        CoastSound voices;
        static readonly int HeadCentre=Shader.PropertyToID("_GullHead");
        static readonly int ChestCentre=Shader.PropertyToID("_GullChest");
        static readonly int AirCoverage=Shader.PropertyToID("_AirCoverage");
        const float ApproachLead=5, DepartureTail=14;
        Transform flight;
        WorkshopDoor slider;
        Transform eye;
        float previousDoor,alert,attentionToDoor,previousRange=100;
        float retreat=-1;
        int visit=-1;
        bool skipped;

        public bool GullPerched {get; private set;}
        public bool GullFlying {get; private set;}
        public Vector3 GullPosition => bird.position;

        void BuildBird()
        {
            slider=transform.Find("Workshop/Panorama/Sliding balcony door").GetComponent<WorkshopDoor>();
            var player=FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if(player) eye=player.View.transform;
            bird=Group(habitat,"Herring gull");
            breast=Group(bird,"Silver mantle");
            var common=coating;
            plumage=new Material(Resources.Load<Shader>("CoastGull")) { name="Silver, ivory and sea glass" };
            coating=plumage;
            BuildGullBody();
            BuildGullWings();
            BuildGullFeet();
            coating=common;
            BuildToeShadow();

            flight=Group(habitat,"Crosswind");
            for(int i=0;i<2;i++)
            {
                Shaft(new(-.24f,0,0),new(.19f,0,0),.065f,Pearl,10,.022f);
                for(int s=-1;s<=1;s+=2)
                {
                    Shaft(new(0,0,0),new(.073f,.12f,s*.31f),.069f,Pearl,6,.044f);
                    Shaft(new(.073f,.12f,s*.31f),new(-.092f,.046f,s*.67f),.044f,Slate,6,.007f);
                }
                Finish(flight,"Gliding gull").localPosition=new(i*2.9f,i*1.56f,-i*1.71f);
            }
        }

        void Birds(float time)
        {
            float pass=Repeat(time+session.Day*37,171);
            Show(flight,pass<25 && weather.Night<.73f && weather.Storm<.78f);
            if(flight.gameObject.activeSelf)
                flight.SetPositionAndRotation(new(-78+pass*6,8+2*Sin(.49f*pass),47-1.15f*pass),
                    Quaternion.Euler(5+10*Sin(pass*.39f),11,8*Cos(pass*.49f)));

            int slot=RoundToInt((time-18.75f*115)/319);
            int current=slot+session.Day*32;
            bool nextVisit=current!=visit;
            if(nextVisit) { visit=current; retreat=-1; previousRange=100; skipped=false; }
            float age=time-(18.75f*115-13.4167f+slot*319+(slot==0 ? 0 : 7*Sin(slot*3.73f+session.Day)));
            float duration=32+10*Sin(37*current);
            Vector3 perch=new(.78f, weather.Progress.oakRail ? 1.08f : 1.05f,6.57f);
            float range=eye ? Vector3.Distance(perch,eye.position) : 100;
            bool rough=weather.Storm>.71f || weather.Night>.81f || weather.Snow>.6f;
            float aperture=slider.OpenFraction;
            bool doorOpens=aperture-previousDoor>.002f;
            if(Abs(aperture-previousDoor)>.002f) alert=1;
            attentionToDoor=MoveTowards(attentionToDoor,alert,Time.deltaTime*5);
            previousDoor=aperture;
            alert=Max(0,alert-Time.deltaTime*.35f);
            // The window protects the bird. With familiarity she tolerates a closer approach.
            bool startle=eye && eye.position.z>3 && range<(session.Day<4 ? 1.67f : .89f)
                && (range<.78f || previousRange-range>Time.deltaTime*.82f);
            previousRange=range;
            if(age>=-ApproachLead && rough && (nextVisit || !bird.gameObject.activeSelf)) skipped=true;
            if(age>=4 && retreat<0 && (rough || startle || age>=duration || (doorOpens && session.Day<4)))
                retreat=Min(duration,age);
            // A startle interrupts a pose, but never slides the planted feet.
            // Take the same fraction of a second to load the legs as on a scheduled departure.
            float lift=age-(retreat<0 ? duration : retreat)-.32f;
            bool visiting=!skipped && age>=-ApproachLead && lift<DepartureTail;
            Show(bird,visiting);
            Show(toeShadow,visiting && age>3.85f && lift<.1f);
            GullPerched=visiting && age>=4 && lift<=0;
            GullFlying=visiting && !GullPerched;
            if(!visiting) return;

            // Both ends of the track lie beyond the range at which the bird
            // can be made out against the sky. Fade only the distant glide.
            float visible=EaseAt(age,-ApproachLead+.32f,-1.35f)*(1-EaseAt(lift,7,DepartureTail-.4f));
            plumage.SetFloat(AirCoverage,visible);
            if(toeShadow.gameObject.activeSelf)
            {
                toeShadow.SetPositionAndRotation(perch,Quaternion.Euler(0,180,0));
                toeSurface.sharedMesh=weather.Progress.oakRail ? oakShadow : pipeShadow;
                contactInk.SetFloat("_Weight",EaseAt(age,3.85f,4)*(1-EaseAt(lift,0,.1f)));
            }
            if(!voices) voices=GetComponent<CoastSound>();
            PoseVisitor(perch,age-4,lift);
        }

        static float EaseAt(float t,float start,float end) => SmoothStep(0,1,(t-start)/(end-start));
        static float Hold(float t,float start,float peak,float release,float end)
            => EaseAt(t,start,peak)*(1-EaseAt(t,release,end));

        // Follow the tangent of the curved final approach, aligning with the rail
        // before the feet touch. At departure, clear the rail before banking out.
        void FlyToRail(Vector3 perch,float landed,float lift,float heave)
        {
            // Extend along the tangent at u=4 instead of extrapolating the
            // cubic at sea. A shallow turn clears the lighthouse to starboard.
            float u=Clamp(-landed,0,4), v=Max(0,lift), far=Max(0,-landed-4);
            float arc=1-Exp(-far);
            float dx=.48f+u*(.86f+.096f*u), dz=.795f*u*u;
            float x=u*(.48f+u*(.43f+.032f*u))+far*dx+4.2f*(far-arc);
            float z=.265f*u*u*u+far*dz;
            float turn=Atan2(dz,dx+4.2f*arc);
            float y=u*(.44f+.068f*u)-.106f*Sin(1.78f*u)*Exp(-1.12f*u)+.984f*far;
            // The initial impulse decays into a shallow dip, followed by a climb.
            float drift=1-Exp(-v*1.34f);
            x-=3.95f*v-1.55f*drift;
            z+=5.42f*(v-drift/1.34f);
            turn-=Atan2(5.42f*drift,1.873f+2.077f*drift);
            y+=.41f*(1-Exp(-v*5.1f))-.17f*EaseAt(v,.32f,.88f)
                +1.08f*Max(0,v-.64f)*EaseAt(v,.64f,1.43f);
            bird.SetPositionAndRotation(perch+new Vector3(x,y+heave,z),Quaternion.Euler(0,180-turn*Rad2Deg,0));
        }

        // Plateaus let the bird glide and look around between groups of beats.
        // Positive flex trails the shoulder on the downstroke.
        void PoseVisitor(Vector3 perch,float landed,float lift)
        {
            float inbound=1-EaseAt(landed,-.95f,.14f);
            float outbound=EaseAt(lift,-.22f,.54f);
            float flightPose=Max(inbound,outbound);
            float open=Max(1-EaseAt(landed,.09f,.88f),EaseAt(lift,-.295f,-.009f));
            float brake=Hold(landed,-.94f,-.33f,.045f,.55f);
            float approachBeat=Hold(landed,-2.78f,-2.44f,-1.25f,-.72f)+.63f*Hold(landed,-7,-6.48f,-5.73f,-5.32f);
            float exitBeat=(1-EaseAt(lift,1.48f,1.97f))+.75f*Hold(lift,2.98f,3.36f,4.07f,4.66f)
                           +.7f*Hold(lift,6.7f,7.19f,8.29f,8.73f);
            float a=landed*16.04f+.55f*Sin(landed*2.12f);
            float b=lift*(17.4f-1.33f*Min(1,lift))+.32f*Sin(lift*5.3f);
            float heave=.022f*(approachBeat*Cos(a)+exitBeat*EaseAt(lift,.06f,.34f)*Cos(b));
            FlyToRail(perch,landed,lift,heave);
            float flap=9+3*Sin(landed*3.7f)+approachBeat*(8+41*Cos(a));
            flap+=-17*Hold(landed,-1,-.74f,-.68f,-.47f)+55*Hold(landed,-.67f,-.21f,-.07f,.22f)
                    +15*Hold(landed,.16f,.32f,.36f,.62f);
            float flex=.88f*approachBeat*Sin(a)-.69f*Hold(landed,-.7f,-.46f,-.33f,-.12f)
                       +.66f*Hold(landed,-.11f,.11f,.17f,.32f);
            float bank=9*Hold(landed,-2.5f,-1.3f,-.91f,-.17f)-14*Hold(lift,.22f,.57f,.95f,1.94f);
            if(lift>-.32f)
            {
                // Reach high over the back, then drive down once the feet are clear.
                float stroke=Max(0,b-.6f);
                flap=9+exitBeat*(9+47*Cos(stroke))+8*Hold(lift,-.3f,-.04f,.02f,.16f);
                flex=exitBeat*Sin(stroke)-.81f*Hold(lift,-.32f,-.19f,-.08f,.05f);
            }

            float catchWeight=Hold(landed,-.014f,.126f,.143f,.385f);
            float push=Hold(lift,-.316f,-.139f,-.124f,-.012f);
            float rest=EaseAt(landed,.48f,1.23f)*(1-EaseAt(lift,-.32f,-.04f));
            float breath=Sin(landed*3.1f+.38f*Sin(landed*2));
            float weight=rest*(.7f*Sin(1.27f*landed)+.22f*Sin(3.9f*landed));
            float watch=attentionToDoor*rest;
            float offset=Repeat(landed-5.8f,14.76f);
            float groom=Hold(offset,.91f,1.62f,2.86f,3.53f)*rest*(1-watch);
            float nibble=groom*Pow(.5f+.5f*Sin(17*offset),2);
            float preen=groom-.155f*nibble;
            float call=voices ? GullCall(voices.GullCallTime) : 0;
            float alertness=Max(watch,Hold(landed,1.61f,1.94f,4.23f,4.78f)*rest);
            float tilt=-5*flightPose+16*brake-8*push+8*Hold(lift,-.105f,.08f,.23f,.59f)
                       -5*catchWeight+rest*(.67f*breath-3*preen);
            Vector3 shift=new(.015f*catchWeight+.021f*push+.01f*preen-.009f*brake,
                -.044f*catchWeight-.043f*push+.009f*Hold(landed,.21f,.37f,.38f,.57f)
                +.01f*Hold(lift,-.1f,-.003f,.012f,.19f)+.0021f*breath*rest,
                .005f*weight+.008f*preen);
            var hips=new Vector3(.018f,.133f,0);
            breast.localRotation=Quaternion.Euler(-bank-2*weight,0,tilt);
            breast.localPosition=hips+shift-breast.localRotation*hips;

            float yaw=Gaze(landed,out float nod,out float blink);
            PoseGullBody(Lerp(yaw*rest,-65,watch),-tilt*.77f+nod*rest+11*call-5*brake,
                Clamp(flightPose+.37f*alertness-.62f*catchWeight-.22f*push,-1,1),
                preen,Max(blink*rest,catchWeight*.7f),Max(call*rest,.29f*nibble),
                Max(brake,.3f*flightPose+.58f*Hold(lift,-.23f,.04f,.37f,1.03f)),
                7*catchWeight-9*brake+1.68f*breath+4*push,bank*.36f+2*weight);
            PoseGullWings(open,flap,flex,brake,bank*.22f,.59f*groom);
            float tuck=Max(1-EaseAt(landed,-.99f,-.49f),EaseAt(lift,.18f,.72f));
            float reach=.85f*Hold(landed,-.77f,-.45f,-.235f,0)-.8f*Hold(lift,0,.15f,.23f,.61f);
            PoseGullFeet(tuck,reach,EaseAt(landed,-.15f,0)*(1-EaseAt(lift,0,.091f)),weight);

            plumage.SetVector(HeadCentre,gullSkull.position);
            plumage.SetVector(ChestCentre,breast.TransformPoint(new Vector3(.018f,.187f,0)));
        }

        // Quick saccades separated by holds, with small corrections between them.
        static float Gaze(float t,out float nod,out float blink)
        {
            float phase=Repeat(t,12.79f);
            float seaward=Hold(phase,1.07f,1.32f,2.08f,2.32f);
            float down=Hold(phase,4.86f,5.15f,5.93f,6.36f);
            float overShoulder=Hold(phase,10.18f,10.51f,11.69f,12.09f);
            nod=-2+1.24f*Sin(t*3.27f)+6*seaward-24*down+3.6f*overShoulder;
            float lid=Repeat(t+.36f*Sin(t*1.55f)+.52f,3.72f);
            blink=Hold(lid,1.15f,1.22f,1.243f,1.342f);
            return 3*Sin(1.55f*t)+28*seaward-17*down-49*overShoulder;
        }

        // Time the two three-note phrases against the existing CoastGull recording.
        static float GullCall(float t) =>
            .84f*Hold(t,2.11f,2.17f,2.41f,2.48f)+.64f*Hold(t,2.51f,2.57f,2.67f,2.76f)
            +.51f*Hold(t,2.84f,2.91f,2.96f,3.06f)+Hold(t,3.17f,3.24f,3.5f,3.58f)
            +.7f*Hold(t,3.565f,3.64f,3.81f,3.91f)+.47f*Hold(t,4,4.055f,4.17f,4.28f);
    }
}
