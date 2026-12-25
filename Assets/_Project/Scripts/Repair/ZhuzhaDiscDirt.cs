using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BORis
{
    // Anchor the projector to the repair handle (BrushTool checks ownership).
    // Follow the carried FBX part in world space without reparenting it.
    sealed class ZhuzhaDiscDirt : IDisposable
    {
        const int Size = 64;
        const float Cell = 4.5f; // millimetres
        readonly bool lhs;
        readonly Transform disc;
        readonly DirtPatch patch;
        readonly Collider surface;
        readonly Mesh grains;
        float savedCleanliness;

        public ZhuzhaDiscDirt(RobotRepair robot, ZhuzhaRig rig, bool lhs, string saved)
        {
            this.lhs = lhs;
            disc = rig.Node(lhs ? "BrushL" : "BrushR");
            var area = new GameObject(lhs ? "TuftsL" : "TuftsR");
            area.SetActive(false);
            area.transform.SetParent(robot.transform, false);
            var box = area.AddComponent<BoxCollider>();
            box.size = new Vector3(Size * Cell * .001f, Size * Cell * .001f, .004f);
            surface = box;
            surface.enabled = false;

            // Use a light mesh on the cut ends rather than duplicating all
            // 2,448 bristles for the projected layer. A grain is contained in
            // one mask cell, so it leaves entirely when touched by the tips.
            var mesh = new MiraMesh();
            var mask = new Color32[Size * Size];
            var random = new System.Random(lhs ? 143 : 237);
            float Roll() => (float)random.NextDouble();
            const int clumps = 8;
            for (int i = 0; i < clumps; i++)
            {
                float a = (i + Roll() * .65f) * (2 * Mathf.PI / clumps);
                bool grass = i % 3 == 2;
                float radius = 95 + Roll() * 26;
                int count = grass ? 10 : 28;
                for (int j = 0; j < count; ++j)
                {
                    float angle = a + (grass ? (j - 5) * .031f : (Roll() + Roll() - 1) * .24f);
                    float r = grass ? radius + 4 * Mathf.Sin(j * .6f) : Mathf.Clamp(radius + (Roll() - .5f) * 26, 94, 127);
                    int x = Mathf.FloorToInt(Mathf.Cos(angle) * r / Cell + Size / 2);
                    int y = Mathf.FloorToInt(Mathf.Sin(angle) * r / Cell + Size / 2);
                    int index = y * Size + x;
                    if (mask[index].a > 0) continue;
                    mask[index] = grass
                        ? Color.Lerp(new(.12f,.19f,.09f), new(.35f,.47f,.21f), Roll())
                        : Color.Lerp(new(.6f,.31f,.13f), new(1,.89f,.62f), Roll());
                    float u = (x + .5f - Size/2) * Cell, v = (y + .5f - Size/2) * Cell;
                    float width = grass ? 2.15f : 1 + Roll();
                    mesh.Turn(MiraMesh.Finish.Mask, u, v, 5,
                        (width, -3), (width, .45f), (.68f * width, 1.7f), (0, 2.2f));
                }
            }
            grains = mesh.Build(area.transform, "Sand and eelgrass", new[] {disc.GetComponent<MeshRenderer>().sharedMaterial});
            var source = area.transform.GetChild(0).GetComponent<MeshRenderer>();
            source.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            source.enabled = false; // DirtPatch renders this mesh through its mask.
            patch = area.AddComponent<DirtPatch>();
            patch.Configure("Песок на ворсе", 614, Vector2.one, Size, source);
            area.SetActive(true);
            patch.PlaceGrains(mask, saved);
            savedCleanliness = patch.Cleanliness;
        }

        public void Align(ZhuzhaRig rig, bool visible, bool brushing)
        {
            if (patch.gameObject.activeSelf != visible) patch.gameObject.SetActive(visible);
            if (!visible) return;
            var basis = rig.DiscRotation(lhs);
            patch.transform.SetPositionAndRotation(disc.position + basis * Vector3.down * .064f,
                basis * Quaternion.Euler(-90, 0, 0));
            surface.enabled = brushing;
        }

        public bool Save(ZhuzhaBenchState state)
        {
            if (!patch || savedCleanliness == patch.Cleanliness) return false;
            savedCleanliness = patch.Cleanliness;
            state.SetDirt(lhs, patch.CaptureGrains());
            return true;
        }

        public float ReachFrom(Vector3 eye)
        {
            if (!surface.enabled || !patch.isActiveAndEnabled) return 0;
            var bounds = surface.bounds;
            return Vector3.Distance(eye,bounds.center) + bounds.extents.magnitude;
        }

        public void Dispose()
        {
            if (patch) Object.Destroy(patch.gameObject);
            if (grains) Object.Destroy(grains);
        }
    }
}
