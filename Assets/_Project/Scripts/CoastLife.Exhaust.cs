using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        // One draw per vessel. Samples lie closer together at the lip, where
        // the exhaust is still a thin jet. Airborne gas leaves the hull frame.
        const int SmokeSections=32;
        static readonly int SmokePath=Shader.PropertyToID("_SmokePath");
        static readonly int SmokeTime=Shader.PropertyToID("_SmokeTime");
        readonly Vector4[] smokeSamples=new Vector4[SmokeSections*3];
        Transform launchPlume,packetPlume;
        Material launchSmoke,packetSmoke;

        static float AgeAt(int slice)
        {
            float u=slice/(SmokeSections-1f);
            return u*(.25f+.75f*u);
        }

        Transform MakePlume(bool ferry,out Material paint)
        {
            var node=Group(habitat,ferry ? "Island line • exhaust" : "Launch • exhaust");
            int count=SmokeSections*(ferry ? 3 : 1);
            var points=new Vector3[count*4];
            var uv=new Vector2[count*4];
            var indices=new int[count*6];
            for(int i=0;i<count;i++)
            {
                int a=i*4,k=i*6;
                float age=AgeAt(i%SmokeSections);
                for(int j=0;j<4;j++)
                {
                    points[a+j]=new((j&1)==0 ? -1 : 1,j<2 ? -1 : 1,i);
                    uv[a+j]=new(age,i/SmokeSections);
                }
                indices[k]=a;indices[k+1]=a+2;indices[k+2]=a+1;
                indices[k+3]=a+1;indices[k+4]=a+2;indices[k+5]=a+3;
            }
            var mesh=new Mesh{name=node.name,vertices=points,uv=uv,triangles=indices};
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*(ferry ? 200 : 40));
            mesh.UploadMeshData(true);
            meshes.Add(mesh);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var surface=node.gameObject.AddComponent<MeshRenderer>();
            surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            surface.receiveShadows=false;
            surface.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
            paint=new Material(Resources.Load<Shader>("IslandExhaust")){name=node.name};
            paint.SetTexture("_Eddies",Resources.Load<Texture2D>("TideBreaker"));
            surface.sharedMaterial=paint;
            weather.RegisterExterior(node);
            return node;
        }

        void DrawExhaust(bool ferry,bool reverse,bool call,float seconds,float clock,float visibility)
        {
            if(visibility<=0)
            {
                var inactive=ferry ? packetPlume : launchPlume;
                if(inactive) Show(inactive,false);
                return;
            }
            if(ferry && !packetPlume) packetPlume=MakePlume(true,out packetSmoke);
            if(!ferry && !launchPlume) launchPlume=MakePlume(false,out launchSmoke);
            var node=ferry ? packetPlume : launchPlume;
            var paint=ferry ? packetSmoke : launchSmoke;
            Show(node,true);
            node.position=ferry ? FerryPosition : MotorboatPosition;
            // Re-evaluate the route at release, including heel and the turn.
            // A short lag retains some ship momentum until the jet mixes into
            // the crosswind. Seeking a save or changing direction leaves no streak.
            float lifetime=ferry ? 3.95f : 1.18f;
            for(int i=0;i<SmokeSections;i++)
            {
                float age=AgeAt(i)*lifetime;
                float lag=age-.13f*(1-Exp(-age*5));
                float then=seconds-lag;
                if(ferry)
                {
                    Path(then,reverse,call,out var p,out float heading,out float speed);
                    var pose=FerryPose(p,heading,speed,clock-lag,then,call);
                    // The outer engines take the load when going astern.
                    // The auxiliary remains at a steady low idle alongside.
                    float thrust=call ? Clamp01((then-108)*.5f)*(1-SmoothStep(0,1,(then-111)*.18f)) : 0;
                    for(int stack=0;stack<3;stack++)
                    {
                        Vector3 tip=pose.position+pose.rotation*PacketOutlet(stack);
                        float load=stack==1 ? .29f+.24f*speed : .095f+.89f*speed+.37f*thrust;
                        smokeSamples[i+stack*SmokeSections]=new(tip.x,tip.y,tip.z,load);
                    }
                }
                else
                {
                    Vector3 p=LaunchPath(then,reverse,out float heading);
                    p.y=tide.SeaLevel;
                    var pose=LaunchAttitude(ref p,then,reverse,heading,clock-lag);
                    Vector3 tip=p+pose*(LaunchOutlet-Vector3.right*(.19f*(1-Exp(-age*9))));
                    smokeSamples[i]=new(tip.x,tip.y,tip.z,reverse ? .68f : .89f);
                }
            }
            paint.SetVectorArray(SmokePath,smokeSamples);
            paint.SetVector(SmokeTime,new Vector4(seconds,lifetime,visibility,ferry ? 1 : 0));
        }
    }
}
