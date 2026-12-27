using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        Transform bird,breast,head,feet;
        readonly Transform[] wings=new Transform[2];
        readonly Transform[] tips=new Transform[2];
        Transform flight;
        WorkshopDoor slider;
        Transform eye;
        float previousDoor,alert,previousRange=100;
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
            // Rump, breast, throat and head. Long axis +X, local origin at the toes.
            Loft(Chalk,22,new(-.246f,.204f,.007f,.017f),new(-.155f,.192f,.050f,.058f),
                new(-.053f,.188f,.078f,.086f),new(.065f,.182f,.097f,.087f),
                new(.128f,.201f,.084f,.065f),new(.153f,.228f,.045f,.047f),
                new(.158f,.242f,.012f,.022f));
            // Taper the nape into the mantle. The throat stays fuller than
            // the back of the neck, even in the tucked resting pose.
            Loft(0xe6e4db,22,new(.009f,.238f,.012f,.022f),new(.042f,.249f,.046f,.051f),
                new(.075f,.264f,.062f,.063f),new(.103f,.267f,.078f,.064f),
                new(.131f,.265f,.078f,.059f),new(.163f,.246f,.056f,.037f),
                new(.171f,.245f,.026f,.018f),new(.172f,.254f,.003f,.005f));
            Oval(new(-.048f,.235f,0),new(.154f,.053f,.081f),0x909fae);
            for(int i=-3;i<=3;i++)
                Shaft(new(-.145f,.183f,i*.006f),new(-.283f+.002f*i*i,.194f,i*.014f),
                    .012f,Pearl,9,.009f);
            breast=Finish(bird,"Silver mantle");
            Loft(0xedece7,24,new(-.062f,.014f,.006f,.017f),new(-.051f,.017f,.031f,.039f),
                new(-.028f,.022f,.046f,.049f),new(.007f,.021f,.054f,.055f),
                new(.035f,.019f,.052f,.052f),new(.059f,.016f,.039f,.041f),
                new(.073f,.013f,.024f,.025f),new(.078f,.012f,.013f,.015f));
            Loft(0xd99325,14,new(.061f,.016f,.011f,.019f),new(.091f,.019f,.014f,.013f),
                new(.131f,.019f,.012f,.011f),new(.146f,.015f,.009f,.008f),new(.151f,.009f,.002f,.002f));
            Loft(0xf2bc44,10,new(.062f,.004f,.005f,.015f),new(.114f,.004f,.006f,.011f),
                new(.143f,.001f,.003f,.004f));
            for(int s=-1;s<=1;s+=2)
            {
                Oval(new(.036f,.034f,s*.049f),new(.009f,.009f,.003f),0x9c5a2a);
                Oval(new(.036f,.034f,s*.051f),new(.0069f,.0069f,.0026f),0xdfab53,16,.36f);
                Oval(new(.037f,.034f,s*.053f),new(.0047f,.0047f,.0021f),Seal,14,.8f);
                Oval(new(.0385f,.0354f,s*.055f),Vector3.one*.0012f,Chalk,8);
                Oval(new(.12f,.003f,s*.009f),new(.007f,.005f,.002f),Red,10);
                Oval(new(.097f,.019f,s*.0126f),new(.006f,.0019f,.001f),Slate,8);
            }
            head=Finish(breast,"Gaze");
            head.localPosition=new(.119f,.302f,0);
            for(int s=-1;s<=1;s+=2)
            {
                const int skin=0xd7987e;
                float z=.018f*s;
                Shaft(new(.019f,.135f,z),new(-.019f,.074f,z),.012f,skin,10,.007f);
                Shaft(new(-.019f,.074f,z),new(.012f,.006f,z),.0065f,skin);
                if(s>0) Shaft(new(-.011f,.055f,z),new(-.007f,.046f,z),.008f,Teal);
                for(int i=-1;i<=1;i++)
                {
                    Vector3 toe=new(.05f-i*.009f,.002f,i*.014f*s+.013f*s);
                    Shaft(new(.012f,.006f,z),toe,.004f,skin,7,.003f);
                    Shaft(toe,toe+new Vector3(.009f,-.012f,0),.003f,skin,7,.0015f);
                }
            }
            feet=Finish(bird,"Webbed feet");
            for(int i=0;i<2;i++)
            {
                int s=i==0 ? -1 : 1;
                // A cambered leading edge carries the overlapping flight feathers.
                // Slide the coverts across it, so their tips form a graduated fan.
                int first=positions.Count;
                for(int j=0;j<=14;j++)
                {
                    float t=j/14f;
                    float chord=.093f+.019f*Sin(PI*t)-.031f*t;
                    float height=.023f+.015f*Sin(PI*t)-.009f*t;
                    Vector3 c=new(.009f+.023f*t,.004f+.018f*Sin(PI*t),s*t*.294f);
                    Ring(c,Vector3.right*(s*chord),Vector3.up*height,16,Tint(0x8395aa,.15f),j!=0);
                }
                Ends(first,16);
                for(int j=0;j<=12;j++)
                {
                    float t=j/12f;
                    float lift=.012f*Sin(t*PI);
                    Oval(new(-.056f+.061f*t,.001f+lift,s*(.016f+t*.261f)),
                        new(.112f-.058f*t,.015f,.026f),j%2==0 ? 0x687d92 : 0x778aa0,12);
                    Oval(new(-.021f+.052f*t,.019f+lift,s*(.022f+t*.248f)),
                        new(.079f-.019f*t,.012f,.025f),j%3==0 ? 0x9ba9b8 : 0x94a5b7,10);
                }
                wings[i]=Finish(breast,"Secondary feathers");
                wings[i].localPosition=new(.042f,.209f,s*.059f);
                for(int j=0;j<=12;j++)
                {
                    float t=j/12f;
                    float x=.019f-.076f*t*t;
                    float z=s*t*.333f;
                    Oval(new(x,-.036f*t,z),new(.095f-.072f*t*t,.014f-.009f*t,.037f),
                        j<5 ? 0x61758b : 0x232b34,12);
                    if(j==9 || j==11)
                        Oval(new(x-.019f,-.036f*t+.006f,z),new(.015f,.005f,.014f),Chalk,10);
                }
                tips[i]=Finish(wings[i],"Primaries");
                tips[i].localPosition=new(0,0,s*.287f);
            }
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

        void Birds(float time,float local)
        {
            float pass=Repeat(time+session.Day*37,171);
            Show(flight,pass<25 && weather.Night<.73f && weather.Storm<.78f);
            if(flight.gameObject.activeSelf)
                flight.SetPositionAndRotation(new(-78+pass*6,8+2*Sin(.49f*pass),47-1.15f*pass),
                    Quaternion.Euler(5+10*Sin(pass*.39f),11,8*Cos(pass*.49f)));

            int slot=RoundToInt((time-18.75f*115)/319);
            int current=slot+session.Day*32;
            if(current!=visit) { visit=current; retreat=-1; previousRange=100; skipped=false; }
            float age=time-(18.75f*115-13.4167f+slot*319+(slot==0 ? 0 : 7*Sin(slot*3.73f+session.Day)));
            float duration=32+10*Sin(37*current);
            Vector3 perch=new(.78f, weather.Progress.oakRail ? 1.08f : 1.05f,6.57f);
            float range=eye ? Vector3.Distance(perch,eye.position) : 100;
            bool rough=weather.Storm>.71f || weather.Night>.81f || weather.Snow>.6f;
            float aperture=slider.OpenFraction;
            bool doorOpens=aperture-previousDoor>.002f;
            if(Abs(aperture-previousDoor)>.002f) alert=1;
            previousDoor=aperture;
            alert=Max(0,alert-Time.deltaTime*.35f);
            // The window protects the bird. With familiarity she tolerates a closer approach.
            bool startle=eye && eye.position.z>3 && range<(session.Day<4 ? 1.67f : .89f)
                && (range<.78f || previousRange-range>Time.deltaTime*.82f);
            previousRange=range;
            if(age>=0 && rough && !bird.gameObject.activeSelf) skipped=true;
            if(age>=4 && retreat<0 && (rough || startle || age>=duration || (doorOpens && session.Day<4)))
                retreat=Min(duration,age);
            float leave=retreat<0 ? -1 : age-retreat;
            bool visiting=!skipped && age>=0 && age<duration+6 && leave<6;
            Show(bird,visiting);
            GullPerched=visiting && age>=4 && leave<0;
            GullFlying=visiting && !GullPerched;
            if(!visiting) return;

            float inbound=Clamp01(1-age/4);
            float outbound=Max(0,leave);
            var approach=new Vector3(9*inbound*inbound,2.4f*inbound,15*inbound*inbound);
            // Short unloading hop, dipping off the rail, then climbing into the wind.
            float fall=.34f*Sin(Min(1,outbound*1.66f)*PI)-.29f*SmoothStep(0,1,outbound)
                       +Max(0,outbound-.82f)*1.17f;
            Vector3 away=new(-outbound*3.8f,fall,outbound*Min(5,3*outbound));
            float yaw=180-62*SmoothStep(0,1,inbound*2)+57*SmoothStep(0,1,outbound*1.6f);
            float wingOpen=Max(SmoothStep(0,1,(4.48f-age)*1.6f),SmoothStep(0,1,outbound*5));
            float flap=wingOpen*Sin(age*17)*31;
            bird.SetPositionAndRotation(perch+approach+away,Quaternion.Euler(0,yaw,0));
            float preen=SmoothStep(0,1,(Sin(local*.55f)-.74f)*4)*(1-wingOpen)*(1-alert);
            head.localRotation=Quaternion.Euler(0,Lerp(18*Sin(1.4f*local)+103*preen,-78,alert),-29*preen+4*Sin(local*3));
            breast.localRotation=Quaternion.Euler(0,0,-4*wingOpen+Sin(local*2.7f));
            // Rotate about the hocks, not about the planted toes.
            float tuck=SmoothStep(0,1,Max(inbound*2.16f,outbound*1.87f));
            feet.localRotation=Quaternion.Euler(0,0,-71*tuck);
            Vector3 hip=new(.019f,.135f,0);
            feet.localPosition=hip-feet.localRotation*hip;
            for(int i=0;i<2;i++)
            {
                int s=i==0 ? -1 : 1;
                wings[i].localScale=new(Lerp(.76f,1,wingOpen),1,Lerp(.55f,1,wingOpen));
                wings[i].localRotation=Quaternion.Euler(-s*flap,-s*Lerp(93,2,wingOpen),47*(1-wingOpen));
                tips[i].localRotation=Quaternion.Euler(s*wingOpen*(16+22*Cos(age*17)),s*6,0);
            }
        }
    }
}
