using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    // Fixed works use the same datum as the quay, not the moving sea surface.
    // Model pivots and the per-face finish codes are in ArtSource/Harbor.
    public sealed class HarborModels : MonoBehaviour
    {
        static readonly int Optics = Shader.PropertyToID("_Optics");
        static readonly int Annex = Shader.PropertyToID("_BorisAnnex");
        static readonly int Direction = Shader.PropertyToID("_Rotor");
        // Seen through the sliding leaf, clear of both stiles from the workbench.
        static readonly Vector3 Station = new(39.5f, -1, 80);
        // Pier local +Z runs straight out to sea. Its origin is the lip of
        // the recess, shared with the opening in the precast wall.
        internal const float PierAxis = 37.1f, Threshold = .74f;
        const float Facing = 30;
        // Centre of the window in harbor.py. Its reflection stays below the
        // annex as the player moves independently of the rotor.
        static readonly Vector3 Pane = Station + Quaternion.Euler(0,Facing,0) * new Vector3(-4.641f,3.28f,-2.098f);
        static readonly Vector3 Lens = Station + 12.115f * Vector3.up;
        static readonly Vector3 Target = new(1.1f, 1.68f, 3.07f);
        static readonly Vector3 Bearing = (Target - Lens).normalized;
        const float Period = 17.6f;

        CoastalWeather coast;
        Material surface, scatter;
        Mesh beamShell;
        MeshRenderer shaft;
        float phase;
        bool keeper, lantern;

        // Intensity at the workshop, shared by the sea and interior lighting.
        public float Beam { get; private set; }

        public static HarborModels Install(CoastalWeather weather)
        {
            if (weather.TryGetComponent<HarborModels>(out var present)) return present;
            var harbour = weather.gameObject.AddComponent<HarborModels>();
            harbour.coast = weather;
            harbour.SetUp(weather.transform.Find("Ocean frontage"));
            return harbour;
        }

        void SetUp(Transform frontage)
        {
            Shader.SetGlobalVector("_BorisTower",new Vector4(Lens.x,Lens.y,Lens.z,1));
            surface = new Material(Resources.Load<Shader>("HarborModels/HarborSurface"));
            CoastArchitecture.BindFinish(surface, CoastArchitecture.GraphiteTint, CoastArchitecture.GraphiteGloss, metal:false);
            scatter = new Material(Resources.Load<Shader>("HarborModels/HarborBeam"));
            Place("SignalStation", "Old harbour light", Station, Facing);
            Place("PassengerPier", "Passenger pier and factory gate",
                new Vector3(PierAxis, Threshold, CoastArchitecture.Front), 0);
            var beam = new GameObject("Fresnel beam", typeof(MeshFilter), typeof(MeshRenderer));
            beam.transform.SetParent(frontage, false);
            beam.transform.localPosition = Lens;
            beam.GetComponent<MeshFilter>().sharedMesh = beamShell = BuildShaft();
            shaft = beam.GetComponent<MeshRenderer>();
            Assign(shaft, scatter);
            SetLights(false, false);

            void Place(string asset, string label, Vector3 position, float facing)
            {
                var go = Instantiate(Resources.Load<GameObject>("HarborModels/" + asset), frontage, false);
                go.name = label;
                go.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, facing, 0));
                foreach (var part in go.GetComponentsInChildren<MeshRenderer>()) Assign(part, surface);
            }
        }

        // Outside the player's reach. Both models use one draw each, with
        // metallic, roughness, glass and salt response carried by UV1.
        static void Assign(MeshRenderer part, Material material)
        {
            part.sharedMaterial = material;
            part.shadowCastingMode = ShadowCastingMode.Off;
            part.receiveShadows = false;
            part.lightProbeUsage = LightProbeUsage.Off;
            part.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        internal void SetWaterLevel(int property, float level) => surface.SetFloat(property, level);

        public void SetLights(bool keeperReturned, bool lanternRunning)
        {
            keeper = keeperReturned;
            lantern = keeperReturned && lanternRunning;
            Illuminate(0);
        }

        internal void Illuminate(float seconds)
        {
            // The annex lights first, independently of a working upper lamp.
            float dusk = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.055f, -.038f, Shader.GetGlobalVector("_BorisSun").y));
            float window = keeper ? dusk : 0;
            float lamp = lantern ? dusk : 0;
            shaft.enabled = lamp > .001f;
            Beam = 0;
            if (shaft.enabled)
            {
                phase = Mathf.Repeat(phase + seconds * (360 / Period), 360);
                Vector3 ray = Quaternion.AngleAxis(phase, Vector3.up) * Bearing;
                shaft.transform.localRotation = Quaternion.LookRotation(ray);
                // A narrow optical core with softer peripheral scattering.
                float delta = Mathf.DeltaAngle(phase, 0);
                Beam = lamp * Mathf.Exp(-.018f * delta * delta);
                surface.SetVector(Direction, ray);
                scatter.SetFloat("_Lamp", lamp);
            }
            Shader.SetGlobalVector(Annex, new Vector4(Pane.x,Pane.y,Pane.z,window));
            surface.SetVector(Optics, new Vector4(window, lamp, Beam, coast.Snowpack));
        }

        // Tangent cone terminating short of the balcony. The surface shader
        // integrates a soft chord across each ray, so the rim disappears.
        static Mesh BuildShaft()
        {
            const int sides = 32;
            var vertices = new Vector3[sides * 2];
            var triangles = new int[sides * 6];
            for (int i = 0; i < sides; ++i)
            {
                float angle = i * (2 * Mathf.PI / sides);
                Vector3 radius = new(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                int a = 2 * i, b = (a + 2) % vertices.Length;
                vertices[a] = new Vector3(0, 0, 1.7f) + radius * .43f;
                vertices[a + 1] = new Vector3(0, 0, 69f) + radius * 4.25f;
                int t = i * 6;
                triangles[t] = a;
                triangles[t+1] = b;
                triangles[t+2] = b+1;
                triangles[t+3] = a;
                triangles[t+4] = b+1;
                triangles[t+5] = a+1;
            }
            var mesh = new Mesh { name = "Harbour light scattering", vertices = vertices, triangles = triangles };
            mesh.UploadMeshData(true);
            return mesh;
        }

        void OnDestroy()
        {
            if (surface) Destroy(surface);
            if (scatter) Destroy(scatter);
            if (beamShell) Destroy(beamShell);
        }
    }
}
