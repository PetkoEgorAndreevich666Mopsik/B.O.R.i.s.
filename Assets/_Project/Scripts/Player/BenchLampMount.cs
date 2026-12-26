using UnityEngine;
using Finish = BORis.MiraMesh.Finish;

namespace BORis
{
    // The ceiling drop stays in place even when the inspection camera hides the light.
    internal sealed class BenchLampMount
    {
        readonly Material[] finishes = new Material[(int)Finish.Brass + 1];
        readonly Mesh socketMesh, cordMesh, glandMesh;
        readonly Transform swing;

        internal BenchLampMount(Transform table, Renderer roof, Transform housing)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            void Paint(Finish id, Color32 color, float metal, float sheen)
            {
                var material = new Material(shader) { color = color, hideFlags = HideFlags.HideAndDontSave };
                material.SetFloat("_Metallic", metal);
                material.SetFloat("_Smoothness", sheen);
                finishes[(int)id] = material;
            }
            Paint(Finish.Steel, new(107, 126, 129, 255), .58f, .39f);
            Paint(Finish.Rubber, new(43, 42, 39, 255), 0, .22f);
            Paint(Finish.Brass, new(219, 156, 72, 255), .37f, .42f);

            // Keep the switch between the left rim and the parts tray, above the tool HUD.
            var drop = table.TransformPoint(-1.08f, 1.68f, -.68f);
            var rotation = table.rotation * Quaternion.Euler(-25, 149, 0);
            // Project the tip of the angled gland straight up onto the ceiling.
            var inlet = drop + rotation * Vector3.up * .151f;
            var socket = new GameObject("Task light pull").transform;
            socket.SetParent(roof.transform.parent, false);
            socket.SetPositionAndRotation(new Vector3(inlet.x, roof.bounds.min.y, inlet.z), table.rotation);
            var cap = new MiraMesh();
            cap.Turn(Finish.Steel, 0, 0, 32, (0, -34), (28, -34), (50, -15), (60, -12), (60, 2));
            cap.Turn(Finish.Brass, 0, 0, 20, (0, -44), (18, -44), (22, -40), (22, -33));
            socketMesh = cap.Build(socket, "Ceiling cord socket", finishes);
            swing = new GameObject("Cord pivot").transform;
            swing.SetParent(socket, false);
            swing.localPosition = Vector3.down * .044f;
            housing.SetParent(swing, false);
            housing.localScale = Vector3.one;
            housing.SetPositionAndRotation(drop, rotation);

            var lead = new MiraMesh();
            float end = swing.InverseTransformPoint(inlet).y * 1000;
            lead.Turn(Finish.Rubber, 0, 0, 16, (7, end - 6), (7, -27), (13, -15), (13, 3));
            cordMesh = lead.Build(swing, "Lamp cord", finishes);

            var gland = new MiraMesh();
            gland.Turn(Finish.Brass, 0, 0, 8, (22, 92), (22, 104), (16, 108), (0, 108));
            gland.Turn(Finish.Rubber, 0, 0, 20, (15, 105), (15, 121), (12, 127),
                (14, 130), (12, 134), (13, 137), (11, 141), (10, 151), (0, 154));
            glandMesh = gland.Build(housing, "Cable gland", finishes);
        }

        internal void Swing(float angle) => swing.localRotation = Quaternion.Euler(angle, 0, 0);

        internal void Dispose()
        {
            Object.Destroy(socketMesh);
            Object.Destroy(cordMesh);
            Object.Destroy(glandMesh);
            foreach (var finish in finishes) if (finish) Object.Destroy(finish);
        }
    }
}
