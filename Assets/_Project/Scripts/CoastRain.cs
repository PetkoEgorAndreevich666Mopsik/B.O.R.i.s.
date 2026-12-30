using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    // A fixed bank of world-space seeds. The shader follows each drop to its
    // landing site and keeps the same clock for impact and recoil.
    internal sealed class CoastRain
    {
        readonly GameObject root;
        readonly Mesh drops;
        readonly Material water;
        readonly MeshRenderer renderer;
        static readonly int Rain=Shader.PropertyToID("_BorisRain");
        static readonly int Squall=Shader.PropertyToID("_BorisSquall");

        float charge,interval=7.8f,age=10,azimuth=-.218f,seed=2.16f;
        public CoastRain(Transform coast)
        {
            var shader=Resources.Load<Shader>("CoastRain");
            if(!shader || !shader.isSupported)return;
            drops=Build();
            water=new Material(shader){name="Rain • falling water and runoff"};
            root=new GameObject("C-07 • rain and runoff",typeof(MeshFilter),typeof(MeshRenderer));
            root.transform.SetParent(coast,false);
            root.GetComponent<MeshFilter>().sharedMesh=drops;
            renderer=root.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=water;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.allowOcclusionWhenDynamic=false;
            renderer.enabled=false;
        }
        public bool Supported => renderer;

        public void ResetFront()
        {
            charge=0;
            age=10;
        }

        internal static float Local(float storm,float snow) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(.405f,.927f,storm))
            *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.55f,snow)));

        public float Apply(float storm,float snow,float wet,float fog,float dt)
        {
            float Liquid(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,storm))*(1-snow);
            float t=Time.time;
            float gust=.5f+.22f*Mathf.Sin(t*1.06f)+.17f*Mathf.Sin(t*.639f+2.15f)+.11f*Mathf.Sin(t*2.42f);
            float gale=Liquid(.86f,.999f);
            float near=Local(storm,snow);
            // A dry mist bank carries .31 wind even as its last veil lifts.
            // Start at zero there, before deciding which layers to draw.
            float far=Liquid(.31f,.70f)*Mathf.Clamp01(1-4*fog);
            float wind=1.05f+1.39f*storm+gale*2.06f+(.48f+1.6f*gale)*gust;
            float residual=wet*(1-snow);
            // One event drives clouds, droplets, sea and indoor bounce.
            // Space strokes well apart. No rapid full-screen flashing.
            age+=dt;
            if(storm>.92f && snow<.1f)
            {
                charge+=dt*gale;
                if(charge>=interval)
                {
                    seed=Mathf.Repeat(seed*1.7123f+3.059f,23);
                    azimuth=-.31f+.185f*Mathf.Repeat(seed*.73f,1);
                    interval=32+27*Mathf.Repeat(seed*.347f,1);
                    charge=age=0;
                }
            }
            else charge=0;
            float pulse=age<1.8f ? Mathf.Exp(-4.7f*age)*gale*.73f : 0;
            Shader.SetGlobalVector(Rain,new Vector4(near,gale,wind,residual));
            Shader.SetGlobalVector(Squall,new Vector4(azimuth,seed,far,gust));
            // The fog front already condenses and clears over 25 seconds.
            // Only the rail collects dew. Keep the rain/runoff film dry.
            if(renderer)renderer.enabled=near>.001f || residual>.12f || far>.001f || (fog>.24f && snow<.5f);
            return pulse;
        }

        public void Dispose()
        {
            if(water)Object.Destroy(water);
            if(drops)Object.Destroy(drops);
            if(root)Object.Destroy(root);
        }
        public void Hide()
        {
            Shader.SetGlobalVector(Rain,Vector4.zero);
            Shader.SetGlobalVector(Squall,Vector4.zero);
            if(renderer)renderer.enabled=false;
        }

        static Mesh Build()
        {
            const int local=4136,middle=5232,far=4320,rail=304,eaves=116,drain=78;
            const int count=local+middle+far+rail+eaves+drain;
            var points=new Vector3[count*4];
            var uv=new Vector2[count*4];
            var seeds=new Vector4[count*4];
            var indices=new int[count*6];
            var random=new System.Random(19753);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            int current=0;
            void Site(float x,float z,float level,float kind)
            {
                int j=current*4,k=current*6;
                var p=new Vector3(x,level,z);
                var key=new Vector4(Range(0,1),Range(0,1),Range(0,1),kind);
                for(int i=0;i<4;i++){points[j+i]=p;seeds[j+i]=key;}
                uv[j]=new(-1,-1);uv[j+1]=new(-1,1);uv[j+2]=new(1,1);uv[j+3]=new(1,-1);
                indices[k]=j;indices[k+1]=j+1;indices[k+2]=j+2;
                indices[k+3]=j;indices[k+4]=j+2;indices[k+5]=j+3;
                current++;
            }
            for(int i=0;i<local+middle+far;i++)
            {
                int layer=i<local ? 0 : i<local+middle ? 1 : 2;
                float z=layer==0?Range(3.48f,11):layer==1?Range(11,28):Range(28,67);
                float radius=layer==0?10:layer==1?24:45;
                float x=1.1f+Range(-radius,radius);
                bool deck=z<6.65f && Mathf.Abs(x-1.1f)<5;
                Site(x,z,deck ? .01f : -2.6f,layer);
            }
            for(int i=0;i<rail;i++)
            {
                if(i<188)Site(Range(-3.8f,6),6.57f,.978f,3);
                else Site(i%2==0?-3.82f:6.02f,Range(3.56f,6.48f),.978f,3);
            }
            for(int i=0;i<eaves;i++)
            {
                float x=Range(-4.9f,4.9f);
                // The centre light interrupts the lower flashing.
                if(Mathf.Abs(x)<.32f)x=.32f*Mathf.Sign(x);
                Site(1.1f+x,3.567f,4.001f,4);
            }
            for(int i=0;i<drain;i++)
                Site(-3+(i%6)*1.64f+Range(-.088f,.088f),6.652f,-.173f,5);
            var mesh=new Mesh {name="C-07 • rain trajectories"};
            mesh.vertices=points;
            mesh.uv=uv;
            mesh.SetUVs(1,seeds);
            mesh.triangles=indices;
            mesh.bounds=new Bounds(new Vector3(0,12,40),new Vector3(144,34,78));
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
