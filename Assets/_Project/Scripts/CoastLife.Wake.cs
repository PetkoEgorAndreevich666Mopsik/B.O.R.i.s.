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

        void LaunchWake() => launchFoam = Foam(4.3f,1.38f,false,out launchSpray);
        void FerryWake() => ferryFoam = Foam(31.5f,7,true,out ferrySpray);

        Transform Foam(float halfLength,float beam,bool passenger,out Material material)
        {
            var surface=Group(habitat,passenger ? "Fairway wake" : "Launch wake");
            var patch=new Mesh { name=surface.name };
            meshes.Add(patch);
            float extent=passenger ? 142 : 29;
            // A moving decal must bend with the surface, including its horizontal
            // displacement. Spend most vertices along the two bow waves.
            int nx=passenger ? 176 : 88, nz=passenger ? 120 : 64;
            var vertices=new Vector3[(nx+1)*(nz+1)];
            var triangles=new int[nx*nz*6];
            for(int z=0;z<=nz;z++)
            {
                float v=z*2f/nz-1;
                float side=extent*v*(.48f+.52f*v*v);
                for(int x=0;x<=nx;x++)
                {
                    int k=z*(nx+1)+x;
                    vertices[k]=new Vector3(halfLength*(8f*x/nx-6),0,side);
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
            var bounds=patch.bounds;
            bounds.Expand(new Vector3(6,8,6));
            patch.bounds=bounds;
            patch.UploadMeshData(true);
            if(!tidalSurface && transform.Find("Ocean frontage/Tidal shelf") is Transform shelf)
                tidalSurface=shelf.GetComponent<MeshRenderer>().sharedMaterial;
            material=new Material(Resources.Load<Shader>("CoastLifeWake"));
            material.SetVector("_Hull",new Vector4(halfLength,beam,passenger ? 1 : 0,0));
            material.SetTexture("_Ripple",Resources.Load<Texture2D>("TideRipple"));
            surface.gameObject.AddComponent<MeshFilter>().sharedMesh=patch;
            var r=surface.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return surface;
        }

        void DrawWake(Transform foam,Vector3 p,float heading,float speed)
        {
            bool packetWake=foam==ferryFoam;
            if(!packetWake) Show(foam,speed>0);
            if(!foam.gameObject.activeSelf) return;
            var paint=packetWake ? ferrySpray : launchSpray;
            paint.SetFloat(Churn,speed);
            paint.SetFloat(Arrival,tidalSurface ? tidalSurface.GetFloat(Arrival) : 999);
            p.y=tide.SeaLevel+.018f;
            foam.SetPositionAndRotation(p,Quaternion.Euler(0,heading,0));
        }
    }
}
