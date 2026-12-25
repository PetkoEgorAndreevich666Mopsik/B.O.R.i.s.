using System.Collections.Generic;
using UnityEngine;
using Part = BORis.BobBenchState.Part;

namespace BORis
{
    public partial class BobServiceRig
    {
        static readonly (Part head, Part panel)[] Mounts =
        {
            (Part.StudTop, Part.Vest), (Part.StudLow, Part.Vest),
            (Part.StudR, Part.Skirt), (Part.StudL, Part.Skirt),
            (Part.DriveA, Part.Drive), (Part.DriveB, Part.Drive)
        };

        internal readonly Dictionary<Part, ScrewFastener> Fasteners = new();

        internal void MountFasteners(Material ghost)
        {
            if (Fasteners.Count != 0) return;
            foreach (var (part, panel) in Mounts)
            {
                var head = Node(part.ToString());
                head.gameObject.SetActive(true);
                var screw = head.gameObject.AddComponent<ScrewFastener>();
                bool bolt = panel == Part.Drive;
                screw.Mount(rest[head.name], Quaternion.identity, Vector3.back, bolt ? .085f : .025f, ghost);
                // Slots are milled into the mesh. Align the actual driver blade
                // with the diagonal slot or the recessed hexagonal socket.
                var slot = new GameObject("ScrewSlot").transform;
                slot.SetParent(head, false);
                slot.localPosition = Vector3.back * (bolt ? .003f : .015f);
                slot.localRotation = Quaternion.Euler(0, 0, bolt ? 0 : 45) * Quaternion.Euler(-90, 0, 0);
                Fasteners.Add(part, screw);
            }
        }

        internal void PoseScrewHeads(Part inHand = Part.None)
        {
            if (state == null) return;
            foreach (var (part, panel) in Mounts)
            {
                bool removed = state.Off(part);
                if (!Fasteners.TryGetValue(part, out var screw))
                {
                    // A save may be visible from the room before first entering the bench.
                    Node(part.ToString()).gameObject.SetActive(!removed);
                    continue;
                }
                screw.gameObject.SetActive(panel != inHand && !state.Off(panel));
                float travel = state.threads[(int)part];
                screw.RestoreThread(removed, 1f - Mathf.Abs(travel), travel < 0);
            }
        }
    }
}
