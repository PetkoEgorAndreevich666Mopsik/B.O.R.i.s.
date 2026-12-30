using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BORis
{
    // The harbor, sky and sea all use the same game clock, even when the
    // player skips to morning. Only the short wind waves use real seconds.
    [DisallowMultipleComponent]
    public sealed class TideCoast : MonoBehaviour
    {
        static readonly int Sky = Shader.PropertyToID("_BorisSky");
        static readonly int Coast = Shader.PropertyToID("_BorisCoast");
        static readonly int Level = Shader.PropertyToID("_WaterLevel");
        static readonly int WakeId = Shader.PropertyToID("_WakeTime");
        static readonly int Packet = Shader.PropertyToID("_Packet");
        static readonly int Launch = Shader.PropertyToID("_Launch");
        static readonly int RouteVisibility = Shader.PropertyToID("_RouteVisibility");

        readonly MeshRenderer[] original = new MeshRenderer[3];
        readonly bool[] visible = new bool[3];
        Mesh shore, ocean, droplets, lanes;
        Texture2D shelf;
        Material stone, water, spindrift, wind;
        GameObject reef, waves, spray, crests;
        float wakeTime = -1000;
        bool hasPassed;
        WorkshopSession session;
        EveningFerry ferry;
        CoastLife traffic;
        HarborModels harbour;

        public float SeaLevel { get; private set; } = -1;
        internal float WakeAge => Time.time - wakeTime;
        static readonly int ShoalId=Shader.PropertyToID("_ShoalCast");
        static readonly int CrabId=Shader.PropertyToID("_CrabContact");
        List<(Vector3 a,Vector3 b,Vector3 c)> ledge;
        internal float LedgeHeight(Vector3 p)
        {
            float y=-3;
            foreach(var (a,b,c) in ledge)
            {
                float det=b.x*c.z-b.z*c.x;
                if(Mathf.Abs(det)<.0000001f) continue;
                Vector3 d=p-a;
                float u=(d.x*c.z-d.z*c.x)/det;
                float v=(b.x*d.z-b.z*d.x)/det;
                if(u>=-.0001f && v>=-.0001f && u+v<=1.0001f)
                    y=Mathf.Max(y,a.y+b.y*u+c.y*v);
            }
            return y;
        }

        internal void ShadePool(Vector4[] swimmers,Vector3 contact)
        {
            if(!stone) return;
            if(swimmers!=null) stone.SetVectorArray(ShoalId,swimmers);
            stone.SetVector(CrabId,new Vector4(contact.x,contact.y,contact.z,swimmers!=null ? 1 : 0));
        }

        internal void Passage(float delaySeconds) => wakeTime = Time.time + Mathf.Max(0, delaySeconds);

        // CoastLife updates ships in LateUpdate using this component's sea
        // level. Read their final poses just before the water is rendered.
        void OnEnable() => RenderPipelineManager.beginCameraRendering += ReflectTraffic;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= ReflectTraffic;

        void ReflectTraffic(ScriptableRenderContext context, Camera camera)
        {
            if (!water) return;
            if (!traffic) TryGetComponent(out traffic);
            Vector4 packet = Vector4.zero, launch = Vector4.zero;
            if (traffic && traffic.isActiveAndEnabled)
            {
                // The first evening and the timetable share the same reflection.
                if (traffic.FerryVisibility > 0)
                {
                    Vector3 p = traffic.FerryPosition, axis = traffic.FerryAxis;
                    packet = new Vector4(p.x, p.z, axis.x, axis.z);
                }
                if (traffic.MotorboatPassing)
                {
                    Vector3 p = traffic.MotorboatPosition, axis = traffic.LaunchAxis;
                    launch = new Vector4(p.x, p.z, axis.x, axis.z);
                }
            }
            water.SetVector(Packet, packet);
            water.SetVector(Launch, launch);
            water.SetVector(RouteVisibility, traffic
                ? new Vector4(traffic.FerryVisibility,traffic.LaunchVisibility,traffic.FerryPower,0) : Vector4.zero);
        }

        // Heights are in metres relative to the C-07 walking surface.
        const float Datum=-1, LunarRange=.147f, SolarRange=.061f, DiurnalRange=.041f, WindSetup=.026f;
        public const float MaximumSeaLevel=Datum+LunarRange+SolarRange+DiurnalRange+WindSetup;

        // Approximate two principal semidiurnal constituents with a common
        // 1.8-hour harbor lag. 2°E in UTC+1 puts local solar noon near 12:52.
        // Coefficients (metres) are art-directed for this sheltered inlet.
        internal static float Height(float hour, float daysFromNewMoon, float storm)
        {
            float solar = (hour - 12 - 13f / 15 - 1.8f) * Mathf.PI / 12;
            float moon = solar - daysFromNewMoon * (2 * Mathf.PI / CoastSky.Lunation);
            return Datum + LunarRange * Mathf.Cos(2 * moon) + SolarRange * Mathf.Cos(2 * solar)
                + DiurnalRange * Mathf.Sin(moon + .62f) + WindSetup * storm * storm;
        }

        void Awake()
        {
            Transform coast = transform.Find("Ocean frontage");
            if (!coast) return;
            var seaShader = Resources.Load<Shader>("TideSurface");
            var cliffShader = Resources.Load<Shader>("TideBasalt");
            if (!seaShader || !cliffShader || !seaShader.isSupported || !cliffShader.isSupported) return;

            session = FindAnyObjectByType<WorkshopSession>();
            TryGetComponent(out harbour);
            var rocks=new TideShore();
            shore=rocks.Build(out shelf);
            ledge=rocks.ledge;
            ocean = WaterGrid();
            stone = new Material(cliffShader) { name = "Salt, basalt and weed" };
            water = new Material(seaShader) { name = "C-07 nearshore and deep channel" };
            var ripples = Resources.Load<Texture2D>("TideRipple");
            stone.SetTexture("_TideTile", ripples);
            water.SetTexture("_TideTile", ripples);
            water.SetTexture("_Shelf", shelf);
            water.SetTexture("_Breaker", Resources.Load<Texture2D>("TideBreaker"));
            stone.SetTexture("_BaseMap", Resources.Load<Texture2D>("CoastPBR/RockColor"));
            stone.SetTexture("_RockNormal", Resources.Load<Texture2D>("CoastPBR/RockNormal"));
            stone.SetTexture("_Roughness", Resources.Load<Texture2D>("CoastPBR/RockRoughness"));
            // PC URP already publishes these. Keep a blended fallback for
            // the low-power renderer instead of forcing two extra buffers.
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            water.SetFloat("_Refract", urp && urp.supportsCameraOpaqueTexture && urp.supportsCameraDepthTexture ? 1 : 0);
            reef = Create("Basalt inlet", shore, stone);
            waves = Create("Tidal shelf", ocean, water);
            var sprayShader = Resources.Load<Shader>("TideSpray");
            if (sprayShader && sprayShader.isSupported)
            {
                droplets = SpraySites();
                spindrift = new Material(sprayShader) { name = "Spindrift on the rock lip" };
                spindrift.SetTexture("_TideTile",ripples);
                spray = Create("C-07 wind-blown spray", droplets, spindrift);
            }
            var windShader=Resources.Load<Shader>("TideCrestWind");
            if(windShader && windShader.isSupported)
            {
                wind=new Material(windShader) {name="Offshore crest spray"};
                wind.SetTexture("_Breaker",water.GetTexture("_Breaker"));
                crests=Create("Wind over the crests",lanes=OffshoreSites(),wind);
                crests.SetActive(false);
            }
            var names = new[] { "Rounded beach stones", "Shingle", "Sea" };
            for (int i = 0; i < names.Length; i++)
            {
                var item = coast.Find(names[i]);
                if (!item || !item.TryGetComponent(out MeshRenderer source)) continue;
                original[i] = source;
                visible[i] = source.enabled;
                source.enabled = false; // The old lantern can still inherit Sea's original material.
            }

            GameObject Create(string label, Mesh mesh, Material paint)
            {
                var item = new GameObject(label);
                item.transform.SetParent(coast, false);
                item.AddComponent<MeshFilter>().sharedMesh = mesh;
                var surface = item.AddComponent<MeshRenderer>();
                surface.sharedMaterial = paint;
                surface.shadowCastingMode = ShadowCastingMode.Off;
                return item;
            }
        }

        // Both components are installed in CoastalWeather.Start, water first.
        // Wait for the sky's Awake before sharing its imported distance field.
        void Start()
        {
            if (water && TryGetComponent(out CoastArchitecture facade))
                facade.BindMaritime(water);
        }

        void LateUpdate()
        {
            if (!water) return;
            Vector4 coast = Shader.GetGlobalVector(Coast);
            SeaLevel = Height(coast.w, coast.x, Shader.GetGlobalVector(Sky).z);
            water.SetFloat(Level, SeaLevel);
            stone.SetFloat(Level, SeaLevel);
            if (harbour) harbour.SetWaterLevel(Level, SeaLevel);
            if (spindrift) spindrift.SetFloat(Level, SeaLevel);
            if(wind)
            {
                bool gale=Shader.GetGlobalVector(Sky).z>.51f;
                if(crests.activeSelf!=gale) crests.SetActive(gale);
                if(gale) wind.SetFloat(Level,SeaLevel);
            }

            // Existing ferry spawns only in the epilogue. Its closest approach
            // is ~280 m offshore. A delayed low train arrives after the pass.
            if (!hasPassed && session && session.Epilogue)
            {
                if (!ferry) session.TryGetComponent(out ferry);
                if (ferry && ferry.PassSeconds >= 20)
                {
                    wakeTime = Time.time + 61 - ferry.PassSeconds;
                    hasPassed = true;
                }
            }
            float sincePassage=WakeAge;
            water.SetFloat(WakeId,sincePassage);
            stone.SetFloat(WakeId,sincePassage);
            if(spindrift) spindrift.SetFloat(WakeId,sincePassage);
            if(wind && crests.activeSelf) wind.SetFloat(WakeId,sincePassage);
        }

        static Mesh SpraySites()
        {
            // Fragments of a breaking sheet each cover only two short
            // flight intervals. The finer drops get a single segment.
            const int streams = 512, intervals = 2, lipDrops = 128;
            const int mist = 320, tower = 224, drops = 3840 + lipDrops + mist + tower;
            const int vertices = streams * 2 * (intervals + 1) + drops * 4;
            var positions = new Vector3[vertices];
            var corners = new Vector2[vertices];
            var seeds = new Vector4[vertices];
            var indices = new int[(streams * intervals + drops) * 6];
            var rnd = new System.Random(8041);
            float Unit() => (float)rnd.NextDouble();
            int vertex = 0, index = 0;
            for (int i = 0; i < streams + drops; i++)
            {
                // Height and strike of the exposed edges from TideShore.
                // Leave the spillway itself clear between the two ridges.
                float u = Unit() - .5f;
                Vector3 p = (i % 16) switch
                {
                    < 7 => new(3.86f + u*.81f, -.68f + .08f*u, 10.85f - .19f*u),
                    < 11 => new(5.27f + u*1.75f, -.73f - .27f*u, 8.09f - .88f*u),
                    11 => new(1.39f + u*.86f, -.55f, 11.14f + .12f*u),
                    12 => new(-.99f + u*1.48f, -.71f, 10.87f + .23f*u),
                    13 => new(-6.84f + u*2.83f, -.96f - .33f*u, 8.28f + 1.1f*u),
                    _ => new(12 + u*1.83f, -.44f+.49f*u, 8.18f+.40f*u)
                };
                p.z += .13f * Unit();
                bool stream = i < streams;
                int segments = stream ? intervals : 1;
                var seed = new Vector4(Unit(),Unit(),Unit(),Unit() + (stream ? 1 : 0));
                // Reuse the spray draw for tiny beads thrown up on the
                // pool side. Seeds above 2 carry a separate, short flight.
                int extra = i - (streams + drops - tower - mist - lipDrops);
                if (extra >= lipDrops + mist)
                {
                    // Local to the lens axis registered by HarborModels.
                    // The stone footing is offset 1.25 m west in the model.
                    // Follow the visible arc, including both wave-facing ends.
                    float angle = 3.78f*u;
                    float radius = 6.68f + .49f*seed.x;
                    p = Quaternion.Euler(0,30,0) * new Vector3(
                        radius*Mathf.Sin(angle)-1.25f,-1,-radius*Mathf.Cos(angle));
                    seed.w += 4;
                }
                else if (extra >= lipDrops) seed.w += 3;
                else if (extra >= 0)
                {
                    p = new Vector3(2.19f + .28f*u, 0, 9.83f + .15f*seed.x);
                    seed.w += 2;
                }
                for (int j = 0; j <= segments; j++)
                {
                    positions[vertex] = positions[vertex+1] = p;
                    corners[vertex] = new Vector2(-1,j/(float)segments);
                    corners[vertex+1] = new Vector2(1,j/(float)segments);
                    seeds[vertex] = seeds[vertex+1] = seed;
                    if (j > 0)
                    {
                        indices[index++] = vertex-2;
                        indices[index++] = vertex;
                        indices[index++] = vertex-1;
                        indices[index++] = vertex-1;
                        indices[index++] = vertex;
                        indices[index++] = vertex+1;
                    }
                    vertex += 2;
                }
            }
            var mesh = new Mesh { name = "Spray origins", vertices = positions, uv = corners, triangles = indices };
            mesh.SetUVs(1, seeds);
            mesh.bounds = new Bounds(new Vector3(21, 0, 43), new Vector3(68, 12, 94));
            mesh.UploadMeshData(true);
            return mesh;
        }

        // Jittered sites in wind lanes. A single draw, no runtime emitter
        // allocation. The material evaluates the parent wave at release.
        static Mesh OffshoreSites()
        {
            const int columns=144, rows=72, count=columns*rows;
            var rnd=new System.Random(4156);
            var p=new Vector3[count*4];
            var uv=new Vector2[count*4];
            var hash=new Vector4[count*4];
            var indices=new int[count*6];
            float Next()=>(float)rnd.NextDouble();
            for(int i=0;i<count;i++)
            {
                float k=(i/columns+Next())/rows;
                float z=14+36*k+44*k*k;
                float x=1.1f+((i%columns+Next())/columns-.5f)*(65+1.81f*z);
                var site=new Vector3(x,-1,z);
                var seed=new Vector4(Next(),Next(),Next(),Next());
                int first=i*4;
                for(int j=0;j<4;j++)
                {
                    p[first+j]=site;
                    hash[first+j]=seed;
                    uv[first+j]=new Vector2((j&1)*2-1,(j>>1)*2-1);
                }
                int start=i*6;
                indices[start]=first;
                indices[start+1]=first+2;
                indices[start+2]=first+1;
                indices[start+3]=first+1;
                indices[start+4]=first+2;
                indices[start+5]=first+3;
            }
            var mesh=new Mesh {name="Spindrift sites",vertices=p,uv=uv,triangles=indices};
            mesh.SetUVs(1,hash);
            mesh.bounds=new Bounds(new Vector3(1,0,53),new Vector3(260,13,98));
            mesh.UploadMeshData(true);
            return mesh;
        }

        static Mesh WaterGrid()
        {
            // Conserve density at the lip AND out to the first three open-water
            // crests. Non-uniform samples remain stationary as the camera moves.
            // The far field is progressively band limited in TideCommon.hlsl.
            const int nx=528, nz=316;
            float Spacing(int i,int start,int end,float step)
            {
                float r=Mathf.Max(0,i-start)/(float)(end-start);
                float r2=r*r, r4=r2*r2;
                // Extend only the flat horizon beyond the cargo lane.
                return step*i+89*r2*r+470*r4*r4*r2+430*r4*r4*r4*r4;
            }
            var vertices=new Vector3[(nx+1)*(nz+1)];
            var indices=new int[nx*nz*6];
            for(int z=0;z<=nz;z++)
            {
                float forward=3.1f+Spacing(z,122,nz,.089f);
                for(int x=0;x<=nx;x++)
                {
                    int k=z*(nx+1)+x;
                    int side=x-nx/2;
                    vertices[k]=new Vector3(1.1f+Mathf.Sign(side)*Spacing(Mathf.Abs(side),118,nx/2,.112f),-1,forward);
                    if(x==nx || z==nz) continue;
                    int a=(z*nx+x)*6;
                    indices[a]=k;
                    indices[a+1]=k+nx+1;
                    indices[a+2]=k+1;
                    indices[a+3]=k+1;
                    indices[a+4]=k+nx+1;
                    indices[a+5]=k+nx+2;
                }
            }
            var mesh=new Mesh {name="Tidal apron",indexFormat=IndexFormat.UInt32,vertices=vertices,triangles=indices};
            var bounds=new Bounds(vertices[0],Vector3.zero);
            bounds.Encapsulate(vertices[vertices.Length-1]);
            bounds.Expand(new Vector3(4,10,4));
            mesh.bounds=bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }

        void OnDestroy()
        {
            for (int i = 0; i < original.Length; i++)
                if (original[i]) original[i].enabled = visible[i];
            if (waves) Destroy(waves);
            if (reef) Destroy(reef);
            if (spray) Destroy(spray);
            if (droplets) Destroy(droplets);
            if (crests) Destroy(crests);
            if (lanes) Destroy(lanes);
            if (wind) Destroy(wind);
            if (spindrift) Destroy(spindrift);
            if (ocean) Destroy(ocean);
            if (shore) Destroy(shore);
            if (shelf) Destroy(shelf);
            if (water) Destroy(water);
            if (stone) Destroy(stone);
        }
    }
}
