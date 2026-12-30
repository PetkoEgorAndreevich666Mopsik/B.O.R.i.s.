using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        // The visitor on the rail owns the call, the door response and the
        // look from BORis. A distant pass must never trigger those events.
        static readonly int Remiges=Shader.PropertyToID("_Remiges");
        static readonly int ShoreSpecies=Shader.PropertyToID("_ShoreSpecies");
        static readonly int Pelvis=Shader.PropertyToID("_ShorePelvis");
        static readonly int Hock=Shader.PropertyToID("_ShoreHock");
        static readonly int Web=Shader.PropertyToID("_ShoreWeb");
        struct SeaBird
        {
            public Transform root;
            public MeshRenderer skin;
        }
        SeaBird pilot, follower, diver;
        // Only a passing bird can be heard. Never wake the rail visitor.
        internal Transform PassingGull => pilot.root && pilot.root.gameObject.activeInHierarchy ? pilot.root : null;
        Transform crosswind, footprint;
        MaterialPropertyBlock featherState;
        int previousPass=-1, previousDrying=-1;
        bool sheltering;
        float leaveRock, previousFlightTime=-100;
        // Plane through the top facet of the western spur of Basalt inlet.
        static readonly Vector3 Spur=new(-16.93f,-.495f,7.32f);
        static readonly Quaternion FacingSea=Quaternion.FromToRotation(Vector3.up,
            new Vector3(-.088f,1,.016f))*Quaternion.Euler(0,-29,0);

        void BuildShoreBirds()
        {
            crosswind=Group(habitat,"Crosswind");
            featherState=new MaterialPropertyBlock();
            var wing=BuildFlightMesh();
            pilot=NewBird(crosswind,"Gliding gull",wing,1);
            follower=NewBird(crosswind,"Trailing gull",wing,.934f);
            diver=NewBird(habitat,"Shore cormorant",BuildCormorantMesh(),1);
            // Flatten the existing soft contact patch onto the basalt facet.
            footprint=Group(habitat,"Webbed feet on basalt");
            footprint.SetPositionAndRotation(Spur+FacingSea*new Vector3(-.015f,.005f,0),FacingSea);
            footprint.localScale=new Vector3(.84f,.12f,2.45f);
            footprint.gameObject.AddComponent<MeshFilter>().sharedMesh=oakShadow;
            var feet=footprint.gameObject.AddComponent<MeshRenderer>();
            feet.sharedMaterial=contactInk;
            feet.shadowCastingMode=ShadowCastingMode.Off;
            featherState.SetFloat("_Weight",.72f);
            feet.SetPropertyBlock(featherState);
            featherState.Clear();

            SeaBird NewBird(Transform parent,string name,Mesh mesh,float size)
            {
                var root=Group(parent,name);
                root.localScale=Vector3.one*size;
                root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var skin=root.gameObject.AddComponent<MeshRenderer>();
                skin.sharedMaterial=plumage;
                skin.shadowCastingMode=ShadowCastingMode.Off;
                return new SeaBird {root=root,skin=skin};
            }
        }

        void Dress(SeaBird bird,Vector4 joints,float coverage,bool drying)
        {
            featherState.SetFloat(ShoreSpecies,drying ? 2 : 1);
            featherState.SetVector(Remiges,joints);
            featherState.SetFloat(AirCoverage,coverage);
            featherState.SetVector(HeadCentre,bird.root.TransformPoint(drying
                ? new Vector3(.125f,.68f,0) : new Vector3(.178f,.029f,0)));
            featherState.SetVector(ChestCentre,bird.root.TransformPoint(drying
                ? new Vector3(0,.26f,0) : new Vector3(.04f,-.02f,0)));
            bird.skin.SetPropertyBlock(featherState);
        }

        void ShoreBirds(float clock)
        {
            // Signed time around the crossing, stable after a load. Neither
            // moving the camera nor a missed visitor queues a new crossing.
            int day=session.Day;
            float season=clock+37*day-13;
            int number=RoundToInt(season/171);
            float t=season-171*number;
            int ticket=number+3*day;
            int route=ticket%5;
            bool seek=clock<previousFlightTime || clock-previousFlightTime>1;
            previousFlightTime=clock;
            bool lee=route==1;
            bool unsafeAir=weather.Storm>.73f || weather.Snow>.56f || weather.Night>.70f;
            if(seek || previousPass!=ticket || t< -21)
                sheltering=unsafeAir || (lee && weather.Storm<.16f);
            previousPass=ticket;
            float light=1-EaseAt(weather.Night,.42f,.70f);
            float view=light*(1-EaseAt(weather.Storm,.53f,.73f))*(1-EaseAt(weather.Snow,.34f,.56f));
            if(unsafeAir) sheltering=true;
            bool pass=!sheltering && route!=3 && t> -21 && t<22 && view>0;
            Show(crosswind,pass);
            if(pass)
            {
                float seed=Repeat(ticket*.618034f,1)*2*PI;
                Glide(pilot,t,seed,route,view,0);
                if(route==0) Glide(follower,t-.82f,seed,route,view,1);
                else Show(follower.root,false);
            }
            DryOnSpur(clock,day,seek);
        }

        // The lower wing cuts inside the bend. Measure heading and bank on
        // the same curve used for position, independently for each bird.
        void Glide(SeaBird gull,float t,float seed,int route,float view,int mate)
        {
            float opacity=view*(1-EaseAt(Abs(t),14.5f,20.5f));
            Show(gull.root,opacity>0);
            if(opacity<=0) return;
            const float sample=.18f;
            Vector3 p=Track(t), before=Track(t-sample), after=Track(t+sample);
            Vector3 speed=(after-before)/(.36f);
            Vector3 accel=(before+after-2*p)/(sample*sample);
            bool lee=route==1;
            // Airspeed stays positive when a headwind almost stops ground travel.
            Vector3 air=speed-(lee ? Vector3.right*6.4f : Vector3.zero);
            float yaw=Atan2(-air.z,air.x)*Rad2Deg;
            float pitch=Atan2(air.y,Max(4,air.magnitude))*Rad2Deg;
            float lateral=Vector3.Dot(accel,Vector3.Cross(air.normalized,Vector3.up));
            float bank=Clamp(Atan(lateral/9.81f)*Rad2Deg,-32,32)+3.6f*Sin(t*1.72f+seed+mate);
            float local=t+mate*2.13f;
            float burst=Repeat(local+seed*.44f+1.53f,6.46f+mate*1.37f);
            float power=Hold(burst,0,.33f,1.11f,1.68f)*(lee ? .57f : 1);
            float stroke=2*PI*burst*(3.14f+.27f*mate)+.17f*Sin(burst*6);
            float up=Sin(stroke);
            float heave=-.026f*power*up;
            float shoulder=.03f+.044f*Sin(local*2.23f+seed)+power*(.09f+.66f*up);
            float wrist=-.035f+.04f*Sin(local*2.23f+seed-.62f)
                +power*(.34f*Sin(stroke-.91f)-.18f*Cos(stroke));
            float tail=.12f*Sin(local*1.7f+seed)+.10f*power*Sin(stroke-.8f)-pitch*.008f;
            gull.root.SetPositionAndRotation(p+Vector3.up*heave,
                Quaternion.Euler(bank,yaw,pitch+2.6f-2.1f*power*Cos(stroke)));
            Dress(gull,new Vector4(shoulder,wrist,tail,.0025f*bank),opacity,false);

            Vector3 Track(float s)
            {
                if(route==1)
                {
                    // Slow in the updraught, balance against the gust, then
                    // peel away along the wall towards the western headland.
                    float inbound=Run(-s-2.4f), outbound=Run(s-2.05f);
                    return new Vector3(-16.7f+6.4f*(inbound-outbound)-.28f*s,
                        7.24f+(weather.Progress.CanDock(session.Day) ? 20*EaseAt(inbound,3,9) : 0)+.43f*Sin(s*1.37f)+.24f*Sin(s*2.23f+seed)+.76f*outbound,
                        13.82f+2.83f*inbound+.59f*outbound+.46f*Sin(s*1.14f+seed));
                }
                float sense=route==2 ? -1 : 1;
                float x=sense*(6.35f*s+1.19f*Sin(s*.53f+seed+mate*.58f));
                float z=39+5*Sin(seed)+mate*4.4f+4.8f*Sin(s*.48f+seed+mate*.61f);
                float y=8.65f+1.16f*Sin(s*.86f+seed+mate*.69f)+mate*1.52f+.3f*Cos(s*1.33f);
                if(route==4) { z=23.7f+3.7f*Sin(seed+.56f*s); y=2.04f+.49f*Sin(.91f*s+seed); }
                if(weather.Progress.CanDock(session.Day)) y+=21*EaseAt(x,3,44);
                return new Vector3(x,y,z);
            }
            static float Run(float a) => a<=0 ? 0 : a<2 ? .25f*a*a : a-1;
        }

        void DryOnSpur(float clock,int day,bool seek)
        {
            // The older, less frequent neighbour needs a dry ledge. A storm
            // while resting ends this visit; clearing skies cannot replay it.
            float local=clock-1470-(day-7)*79;
            int visitNumber=RoundToInt(local/691);
            float age=local-visitNumber*691;
            int key=day*16+visitNumber;
            bool exposed=weather.Storm<.43f && weather.Night<.35f && weather.Snow<.27f
                && tide.SeaLevel<-.738f;
            if(day%3!=1 || age< -12 || age>88)
            {
                previousDrying=-1;
                Show(diver.root,false);
                Show(footprint,false);
                return;
            }
            if(weather.SpurVisit==key)
                leaveRock=weather.SpurDeparture;
            else if(seek || previousDrying!=key)
                leaveRock=exposed ? 71+5*Sin(key) : -1;
            previousDrying=key;
            if(!exposed) leaveRock=Min(leaveRock,Max(1,age+.56f));
            weather.SpurVisit=key;
            weather.SpurDeparture=leaveRock;
            float departure=age-leaveRock;
            bool here=leaveRock>0 && departure<12;
            Show(diver.root,here);
            Show(footprint,here && age>=0 && departure<=0);
            if(!here) return;

            float a=Max(-age,0), b=Max(0,departure);
            float u=a+b;
            float air=EaseAt(u,0,1.24f);
            float run=Min(u,3.7f);
            float metres=run*(.78f+1.49f*run)+Max(u-3.7f,0)*11.806f;
            // Approach from the sea, flare above the rock and push off
            // diagonally out into open water on the return flight.
            float offshore=metres*metres/(metres+1.84f);
            var offset=new Vector3(a>0 ? -.87f*metres : .87f*metres-.45f*offshore,
                u*(.65f+.46f*EaseAt(u,0,4))+.24f*air,
                a>0 ? 1.23f*offshore-.485f*metres : .485f*metres+.45f*offshore);
            float yaw=a>0 ? 69*EaseAt(metres,0,2.9f) : -35*EaseAt(metres,0,3.6f);
            float tuck=EaseAt(u,.06f,.69f);
            Quaternion pose=Quaternion.Slerp(FacingSea,Quaternion.Euler(0,-29+yaw,0),tuck);
            diver.root.SetPositionAndRotation(Spur+offset,pose);
            float shake=Repeat(age+1.5f,13.72f);
            float ruffle=Hold(shake,3.4f,3.65f,4.3f,4.68f);
            float alert=EaseAt(departure,-.56f,-.17f);
            float flightPower=Max(1-EaseAt(age,-.1f,.72f),EaseAt(departure,-.29f,-.055f));
            // Lock the first power stroke to the instant the feet release,
            // even when a squall cuts the drying period short.
            float stroke=alert>0 ? Cos((departure+.025f)*21.8f) : Cos((age+.058f)*22.5f);
            float shoulder=.026f+.077f*Sin(age*1.47f)+.057f*Sin(age*2.46f)
                +ruffle*.097f*Sin(age*29);
            shoulder=Lerp(shoulder,.19f+(.45f+.29f*air)*stroke,flightPower);
            float look=Hold(shake,.6f,1.24f,3.36f,3.94f)-.86f*Hold(shake,6.3f,7.12f,9.87f,10.5f);
            float nod=.19f*Sin(age*1.08f)-.54f*Hold(shake,4.7f,5.41f,5.8f,6.37f);
            float absorb=Hold(age,0,.12f,.155f,.57f);
            float crouch=Hold(departure,-.51f,-.23f,-.16f,.007f);
            float load=Max(absorb,crouch);
            float lean=Lerp(-.19f*load-.32f*alert,-1.19f,tuck);
            float stretch=Hold(departure,-.15f,-.005f,.04f,.19f);
            float fold=a>0 ? EaseAt(a,.31f,.98f) : EaseAt(b,.086f,.51f);
            SetLegs(new Vector2(.023f*load+.026f*alert,-.051f*load+.012f*stretch+.086f*tuck),
                lean,fold);
            var joints=new Vector4(shoulder,look*.43f*(1-flightPower),
                Lerp(nod,.12f-lean,Max(tuck,alert)),.041f*Sin(age*2.05f)*(1-flightPower));
            Dress(diver,joints,1-EaseAt(u,8,12),true);
        }

        void SetLegs(Vector2 shift,float lean,float fold)
        {
            // Solve once for both legs in the bird's sagittal plane. Their
            // lateral separation and the fitted slope come from the mesh/root.
            Vector2 socket=new(.007f,.162f), bend=new(-.054f,.077f), web=new(-.021f,.011f);
            Vector2 hip=socket+shift;
            Vector2 heel=Vector2.Lerp(web,hip+new Vector2(-.165f,.021f),fold);
            float thigh=(bend-socket).sqrMagnitude, shank=(web-bend).sqrMagnitude;
            Vector2 dir=heel-hip;
            float d=dir.magnitude;
            dir/=d;
            float along=(d*d+thigh-shank)/(2*d);
            Vector2 knee=hip+dir*along-Vector2.Perpendicular(dir)*Sqrt(Max(0,thigh-along*along));
            float upper=Vector2.SignedAngle(bend-socket,knee-hip)*Deg2Rad;
            float lower=Vector2.SignedAngle(web-bend,heel-knee)*Deg2Rad;
            featherState.SetVector(Pelvis,new Vector4(hip.x,hip.y,lean,upper));
            featherState.SetVector(Hock,new Vector4(knee.x,knee.y,lower,fold));
            featherState.SetVector(Web,new Vector4(heel.x,heel.y,-2.89f*fold,0));
        }
    }
}
