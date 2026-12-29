using UnityEngine;

namespace BORis
{
    public sealed partial class CoastLife
    {
        Transform launchFoam,ferryFoam;
        Material launchSpray,ferrySpray;
        Material tidalSurface;
        static readonly int Churn=Shader.PropertyToID("_Churn");
        static readonly int Arrival=Shader.PropertyToID("_WakeTime");
        static readonly int Track=Shader.PropertyToID("_Trail");
        const int TrailSegments=12;
        const float PacketLength=31.5f, LaunchLength=4.3f;
        readonly Vector4[] wakeTrack=new Vector4[TrailSegments+1];

        void LaunchWake() => launchFoam = Foam(LaunchLength,1.38f,false,out launchSpray);
        void FerryWake()
        {
            if(!ferryFoam) ferryFoam=Foam(PacketLength,7,true,out ferrySpray);
        }

        Transform Foam(float halfLength,float beam,bool passenger,out Material material)
        {
            var surface=Group(habitat,passenger ? "Fairway wake" : "Launch wake");
            var patch=new Mesh { name=surface.name };
            meshes.Add(patch);
            // The shader bends the aft strip around the route. Put a row on
            // each sampled cross section and share the transom row with the bow.
            int tail=TrailSegments*(passenger ? 7 : 4);
            int nx=tail+(passenger ? 74 : 34), nz=passenger ? 72 : 42;
            var vertices=new Vector3[(nx+1)*(nz+1)];
            var triangles=new int[nx*nz*6];
            for(int z=0;z<=nz;z++)
            {
                float v=z*2f/nz-1;
                float side=v*(.64f+.36f*v*v);
                for(int x=0;x<=nx;x++)
                {
                    int k=z*(nx+1)+x;
                    float along=x<=tail ? -1f-4f*(tail-x)/tail : -1f+2.14f*(x-tail)/(nx-tail);
                    vertices[k]=new Vector3(along,0,side);
                    if(x==nx || z==nz) continue;
                    int a=(z*nx+x)*6;
                    triangles[a]=k;
                    triangles[a+1]=k+nx+1;
                    triangles[a+2]=k+1;
                    triangles[a+3]=k+1;
                    triangles[a+4]=k+nx+1;
                    triangles[a+5]=k+nx+2;
                }
            }
            patch.vertices=vertices;
            patch.triangles=triangles;
            // This includes seven seconds of the turning ferry and the outer
            // fan of foam, even at the far end of the bend.
            float radius=passenger ? 175 : 39;
            patch.bounds=new Bounds(Vector3.zero,new Vector3(2*radius,8,2*radius));
            patch.UploadMeshData(true);
            if(!tidalSurface && transform.Find("Ocean frontage/Tidal shelf") is Transform shelf)
                tidalSurface=shelf.GetComponent<MeshRenderer>().sharedMaterial;
            material=new Material(Resources.Load<Shader>("CoastLifeWake"));
            material.SetVector("_Hull",new Vector4(halfLength,beam,passenger ? 1 : 0,0));
            material.SetTexture("_Breaker",Resources.Load<Texture2D>("TideBreaker"));
            surface.gameObject.AddComponent<MeshFilter>().sharedMesh=patch;
            var r=surface.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return surface;
        }

        void DrawWake(Transform foam,Vector3 p,float heading,float speed,float phase,bool dock=false)
        {
            bool packetWake=foam==ferryFoam;
            if(!packetWake) Show(foam,speed>0);
            if(!foam.gameObject.activeSelf) return;
            var paint=packetWake ? ferrySpray : launchSpray;
            // Reconstruct from the route on every frame. A saved trip restored
            // halfway through a turn has exactly the same curved propeller wash.
            // The outboard end swaps only after the incoming wake has dispersed.
            bool astern=packetWake && dock && phase>108;
            bool reverse=!dock && Mathf.Cos(heading*Mathf.Deg2Rad)<0;
            float halfLength=packetWake ? PacketLength : LaunchLength;
            for(int i=0;i<=TrailSegments;i++)
            {
                float age=i*(packetWake ? 7f : 2.7f)/TrailSegments;
                Vector3 centre=p;
                float yaw=heading, power=speed;
                if(i>0)
                {
                    if(packetWake) Path(phase-age,reverse,dock,out centre,out yaw,out power);
                    else centre=LaunchPath(phase-age,reverse,out yaw);
                }
                float angle=(yaw+(astern ? 180 : 0))*Mathf.Deg2Rad;
                float dx=Mathf.Cos(angle), dz=-Mathf.Sin(angle);
                // Even after the engine idles, the last bubbles drift aft.
                // Store the release speed in the length of the cross vector.
                float setback=halfLength+age*(packetWake ? .53f : .19f);
                wakeTrack[i]=new Vector4(centre.x-dx*setback,centre.z-dz*setback,
                    -dz*(1+power),dx*(1+power));
            }
            paint.SetVectorArray(Track,wakeTrack);
            paint.SetFloat(Churn,astern ? -speed : speed);
            paint.SetFloat(Arrival,tidalSurface ? tidalSurface.GetFloat(Arrival) : 999);
            p.y=tide.SeaLevel+.018f;
            foam.SetPositionAndRotation(p,Quaternion.Euler(0,heading,0));
        }
    }
}
