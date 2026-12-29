using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    // Fixed seaward volumes shared by the workshop and balcony views. The
    // shader animates the same seeds at every frame rate without CPU updates.
    internal sealed class CoastSnow
    {
        readonly MeshRenderer field;
        readonly Mesh flakes;
        readonly Material snow;

        public CoastSnow(Transform coast)
        {
            var shader = Resources.Load<Shader>("CoastSnow");
            if (!shader || !shader.isSupported) return;
            var root = new GameObject("C-07 • wet snow", typeof(MeshFilter), typeof(MeshRenderer));
            root.transform.SetParent(coast, false);
            field = root.GetComponent<MeshRenderer>();
            field.enabled = false;
            field.shadowCastingMode = ShadowCastingMode.Off;
            field.receiveShadows = false;
            field.lightProbeUsage = LightProbeUsage.Off;
            field.reflectionProbeUsage = ReflectionProbeUsage.Off;
            field.allowOcclusionWhenDynamic = false;
            root.GetComponent<MeshFilter>().sharedMesh = flakes = Build();
            field.sharedMaterial = snow = new Material(shader) { name = "Wet snow • C-07" };
        }

        public bool Supported => field;

        public void Apply(float strength)
        {
            if (field) field.enabled = strength > .001f;
        }

        public void Dispose()
        {
            if (field) Object.Destroy(field.gameObject);
            if (flakes) Object.Destroy(flakes);
            if (snow) Object.Destroy(snow);
        }

        static Mesh Build()
        {
            const int terrace = 1680, inlet = 2056, channel = 2272;
            const int count = terrace + inlet + channel;
            var sites = new Vector3[count * 4];
            var keys = new Vector4[count * 4];
            var corners = new Vector2[count * 4];
            var indices = new int[count * 6];
            var random = new System.Random(7411);
            float Next() => (float)random.NextDouble();
            int start = 0;

            void Band(int particles, float near, float far, float width, float height)
            {
                for (int i = 0; i < particles; i++)
                {
                    int j = start * 4, k = start * 6;
                    var site = new Vector3(1.1f + width * (2 * Next() - 1), height,
                        Mathf.Lerp(near, far, Next()));
                    var seed = new Vector4(Next(), Next(), Next(), Next());
                    for (int v = j; v < j + 4; v++)
                    {
                        sites[v] = site;
                        keys[v] = seed;
                    }
                    corners[j] = new(-1, -1);
                    corners[j + 1] = new(-1, 1);
                    corners[j + 2] = new(1, 1);
                    corners[j + 3] = new(1, -1);
                    indices[k] = j;
                    indices[k + 1] = j + 1;
                    indices[k + 2] = j + 2;
                    indices[k + 3] = j;
                    indices[k + 4] = j + 2;
                    indices[k + 5] = j + 3;
                    start++;
                }
            }

            // Distant groups first, then individual flakes across the railing.
            Band(channel, 31, 78, 78, 53);
            Band(inlet, 12, 31, 33, 27);
            Band(terrace, 3.52f, 12, 14, 18);
            var mesh = new Mesh { name = "C-07 • snow trajectories" };
            mesh.vertices = sites;
            mesh.uv = corners;
            mesh.SetUVs(1, keys);
            mesh.triangles = indices;
            // Includes crosswind travel above the lighthouse.
            mesh.bounds = new Bounds(new Vector3(0, 25, 42), new Vector3(264, 58, 86));
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
