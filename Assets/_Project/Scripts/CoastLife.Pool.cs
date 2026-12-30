using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        static readonly int SwimId=Shader.PropertyToID("_Swim");
        static readonly int BankId=Shader.PropertyToID("_Bank");
        // Neighbours have room to turn abreast. Each one follows a slightly
        // different streamline in the deep pocket behind the split lip.
        static readonly Vector2[] ShoalOffsets={
            new(-.303f,.034f),new(.043f,-.069f),new(.216f,.078f),
            new(-.146f,-.119f),new(.343f,-.028f),new(-.056f,.134f)
        };
        struct Minnow
        {
            public Transform body;
            public MeshRenderer skin;
            public float yaw, roll, beat, flight;
            public Vector2 position,velocity;
        }
        readonly Minnow[] swimmers=new Minnow[ShoalOffsets.Length];
        readonly Vector4[] poolShadows=new Vector4[ShoalOffsets.Length];
        Material scalePaint,crabPaint;
        MaterialPropertyBlock flex;
        float poolTime, circuit, shelter, alarm;
        bool schoolReady;
        MeshRenderer crabSkin;
        float pathDistance=.094f, stepRate, caution;
        static readonly Vector3 LedgeCentre=new(-.783f,0,9.59f);
        static readonly Quaternion LedgeFacing=Quaternion.FromToRotation(Vector3.up,
            new Vector3(.032f,1,.046f))*Quaternion.Euler(0,143,0);

        void BuildPoolAnimals()
        {
            var shader=Resources.Load<Shader>("PoolLife");
            scalePaint=new Material(shader){name="Tidal silversides • flank and fin"};
            scalePaint.SetTexture("_TideTile",Resources.Load<Texture2D>("TideRipple"));
            crabPaint=new Material(scalePaint){name="Crab • russet shell"};
            crabPaint.SetFloat("_Shell",1);
            flex=new MaterialPropertyBlock();
            var school=Group(habitat,"Tidal pool shoal");
            var skin=SilversideMesh();
            for(int i=0;i<swimmers.Length;i++)
            {
                ref var fish=ref swimmers[i];
                fish.body=Group(school,"Silverside");
                fish.body.localScale=Vector3.one*(.83f+.041f*((i*5+3)%6));
                fish.body.gameObject.AddComponent<MeshFilter>().sharedMesh=skin;
                fish.skin=fish.body.gameObject.AddComponent<MeshRenderer>();
                fish.skin.sharedMaterial=scalePaint;
                fish.skin.shadowCastingMode=ShadowCastingMode.Off;
                fish.beat=i*2.47f;
            }
            BuildCrab(habitat,crabPaint);
            crabSkin=crab.GetComponent<MeshRenderer>();
            crabSkin.shadowCastingMode=ShadowCastingMode.Off;
            crabGroundY=Footing;
        }

        float Footing(Vector3 tip)
        {
            Vector3 ground=crab.TransformPoint(tip);
            return tide.LedgeHeight(ground)-ground.y;
        }

        void WalkRim(float t,float dt)
        {
            // An exposed ledge is only safe between washes. Interrupt a
            // foraging bout in place, tuck the claws and back into the cleft.
            float danger=Max(alarm,Max(InverseLerp(-1.033f,-.948f,tide.SeaLevel),
                InverseLerp(.43f,.76f,weather.Storm)));
            caution=MoveTowards(caution,danger,dt*(danger>caution ? 5 : .42f));
            float phase=Repeat(t+1.62f*Sin(t*.073f),31);
            float explore=phase<11 ? 0 : phase<13.4f ? .41f : phase<20.8f ? 1 : 0;
            float target=.094f-.188f*explore*(1-caution);
            float pace=Lerp(.066f,.102f,caution);
            float speed=Clamp(5*(target-pathDistance),-pace,pace);
            stepRate=MoveTowards(stepRate,speed,dt*.43f);
            pathDistance=MoveTowards(pathDistance,target,Abs(stepRate)*dt);
            Vector3 site=LedgeCentre+LedgeFacing*new Vector3(pathDistance,0,0);
            site.y=tide.LedgeHeight(site);
            crab.SetPositionAndRotation(site,LedgeFacing);
            if(crabSkin.isVisible || !schoolReady)
                PoseCrab(t,pathDistance,Clamp01(Abs(stepRate)/.051f),caution);
        }

        void MovePoolAnimals(float dt)
        {
            if(dt<=0) return;
            poolTime+=dt;
            // The sill can dry completely. Retained pool water still covers
            // the deep western pocket, even on the lowest spring tides.
            float ebb=SmoothStep(0,1,InverseLerp(-.95f,-1.127f,tide.SeaLevel));
            float refuge=Max(ebb,weather.Swell);
            shelter=schoolReady ? MoveTowards(shelter,refuge,dt*.38f) : refuge;
            // A breaking front, not the height of the tide, scatters the fish.
            // The near fish turn first. They take longer to venture back out.
            float kick=SmoothStep(0,1,InverseLerp(.13f,.51f,dart));
            alarm=Max(kick,alarm-dt*.46f);
            float surge=.5f+.26f*Sin(poolTime*.74f)+.24f*Sin(poolTime*1.39f+.82f);
            float drift=.32f+.59f*surge;
            circuit=Repeat(circuit+dt*drift,2*PI);
            float width=.393f-.196f*shelter;
            float centre=1.014f-.35f*shelter;
            float lift=InverseLerp(-1.12f,-.78f,tide.SeaLevel);
            for(int i=0;i<swimmers.Length;i++)
            {
                ref var f=ref swimmers[i];
                Vector2 offset=ShoalOffsets[i];
                float time=poolTime+i*2.4f;
                float response=InverseLerp(-.33f,.35f,offset.x);
                f.flight=Lerp(f.flight,alarm,1-Exp(-dt*(alarm>f.flight ? 3.8f+10*response : 1.24f)));
                // Independent coast / catch-up intervals fan the school out
                // on a turn. The leading edge of the wash reaches the fish
                // nearest the notch first, driving them under the dark kelp.
                float phase=circuit+.34f*Sin(time*.73f)+.236f*Sin(time*1.29f)+.58f*offset.x;
                float x=centre+width*Sin(phase)+offset.x+.084f*Sin(time*1.11f);
                float z=9.39f+.111f*Cos(phase)+offset.y+.071f*Sin(time*.85f+.3f)
                    +.043f*Sin(phase*2+poolTime*.17f);
                Vector2 target=new(x,z);
                Vector2 cover=new(.403f+offset.x*.93f+.053f*Sin(time),9.34f+offset.y*1.35f+.066f*Cos(time));
                target=Vector2.Lerp(target,cover,f.flight);
                f.position=schoolReady ? Vector2.SmoothDamp(f.position,target,ref f.velocity,
                    Lerp(.26f+.094f*Sin(time),.104f,f.flight),.50f+.63f*f.flight,dt) : target;
            }
            SeparateSchool();
            for(int i=0;i<swimmers.Length;i++)
            {
                ref var f=ref swimmers[i];
                float size=f.body.localScale.x;
                float time=poolTime+i*2.4f;
                float y=-1.224f+.123f*lift-.017f*shelter-.021f*f.flight
                    +.014f*Sin(time*1.31f)+.008f*Cos(circuit+i);
                var next=new Vector3(f.position.x,y,f.position.y);
                var travel=schoolReady ? next-f.body.position : new Vector3(width*Cos(circuit),0,-.111f*Sin(circuit));
                travel.y=0;
                if(travel.sqrMagnitude<.0004f*dt*dt) travel=Vector3.zero;
                float yaw=Atan2(-travel.z,travel.x)*Rad2Deg;
                if(travel==Vector3.zero) yaw=f.yaw;
                float speed=schoolReady ? travel.magnitude/Max(dt,.0001f) : .15f;
                float turn=Clamp(DeltaAngle(f.yaw,yaw)/39,-1,1);
                f.yaw=schoolReady ? MoveTowardsAngle(f.yaw,yaw,dt*(218+186*f.flight)) : yaw;
                float tilt=6*Sin(time*2.36f)+turn*(28+8*surge);
                f.roll=Lerp(f.roll,tilt,1-Exp(-dt*11));
                // Bursts and glides drive a travelling body wave. Accumulate
                // phase so a change in speed never snaps the fork of the tail.
                float push=SmoothStep(0,1,InverseLerp(.05f,.39f,speed));
                float effort=Clamp01(.73f*push+.31f*Abs(turn)+.64f*f.flight);
                f.beat=Repeat(f.beat+dt*(7+17*effort)/size,2*PI);
                float pitch=2.6f*Sin(time*1.24f)-7*f.flight;
                f.body.SetPositionAndRotation(next,Quaternion.Euler(f.roll,f.yaw+1.4f*Sin(f.beat),pitch));
                float shade=Clamp01(.10f*shelter+.70f*f.flight+.52f*InverseLerp(.67f,.16f,next.x));
                flex.SetVector(SwimId,new Vector4(f.beat,.004f+.012f*effort,.013f*turn,shade));
                flex.SetFloat(BankId,Abs(f.roll));
                f.skin.SetPropertyBlock(flex);
                Vector3 axis=f.body.right;
                poolShadows[i]=new Vector4(next.x,next.z,axis.x*size,axis.z*size);
            }
            WalkRim(poolTime,dt);
            tide.ShadePool(poolShadows,crab.position);
            schoolReady=true;
        }

        // Constrain the six predicted positions together before deriving
        // headings. Pairwise corrections are shared, including on a reversal.
        void SeparateSchool()
        {
            const float room=.165f;
            for(int pass=0;pass<5;pass++)
            {
                bool changed=false;
                for(int i=0;i<swimmers.Length;i++)
                {
                    ref var a=ref swimmers[i];
                    for(int j=0;j<i;j++)
                    {
                        ref var b=ref swimmers[j];
                        Vector2 gap=a.position-b.position;
                        if(gap.sqrMagnitude>=room*room) continue;
                        float distance=gap.magnitude;
                        Vector2 normal=distance>.00001f ? gap/distance : Vector2.right;
                        Vector2 push=normal*(.5f*(room-distance));
                        a.position+=push;
                        b.position-=push;
                        float approach=Min(0,Vector2.Dot(a.velocity-b.velocity,normal));
                        a.velocity-=normal*(.5f*approach);
                        b.velocity+=normal*(.5f*approach);
                        changed=true;
                    }
                }
                for(int k=0;k<swimmers.Length;k++)
                {
                    ref var f=ref swimmers[k];
                    f.position.x=Clamp(f.position.x,-.028f,1.85f);
                    f.position.y=Clamp(f.position.y,9.028f,9.747f);
                }
                if(!changed) break;
            }
        }
    }
}
