using UnityEngine;

namespace BORis
{
    public sealed partial class MasterPresence
    {
        readonly Collider[] sleeveNeighbours = new Collider[32];

        // Distances from the stitched wrist and outer radii in metres.
        // Include the rolled hem and the heavier folds at the elbow.
        static readonly (float along, float radius)[] SleeveSections =
        {
            (.092f,.058f), (.126f,.069f), (.164f,.066f), (.204f,.070f),
            (.245f,.072f), (MasterGlove.Forearm,.077f)
        };

        // Test the physical pose, before FrameArm compensates for perspective.
        // The wrist is pinned to the handle. Resolve a contact by turning the
        // radius about that point, keeping the two bone lengths and the tip.
        void ClearBench(Vector3 wrist, ref WorkMotion arm, ref Vector3 axis)
        {
            var from = wrist + axis * SleeveSections[0].along;
            var to = wrist + axis * MasterGlove.Forearm;
            int count = Physics.OverlapCapsuleNonAlloc(from,to,.098f,sleeveNeighbours,
                Physics.DefaultRaycastLayers & ~(1 << gameObject.layer),QueryTriggerInteraction.Ignore);
            var free = axis;
            for (int i = 0; i < count; i++)
            {
                var obstacle = sleeveNeighbours[i];
                sleeveNeighbours[i] = null;
                if (obstacle is not (BoxCollider or SphereCollider or CapsuleCollider or MeshCollider { convex:true })
                    || arm.tool && obstacle.transform.IsChildOf(arm.tool.transform)) continue;

                float correction = 0;
                Vector3 normal = default;
                foreach (var (along,radius) in SleeveSections)
                {
                    var at = wrist + axis * along;
                    var away = at - obstacle.ClosestPoint(at);
                    float distance = away.magnitude;
                    // Take up the last few mm before contact. Staying a
                    // little clear also covers the valleys between samples.
                    float error = (radius + .006f - distance) / along;
                    if (error <= correction) continue;
                    if (distance < .0001f)
                    {
                        // ClosestPoint returns its input inside a solid.
                        // Escape on the side from which the wrist entered.
                        away = wrist - obstacle.ClosestPoint(wrist);
                        if (away.sqrMagnitude < 1e-8f) away = -view.transform.forward;
                    }
                    normal = away.normalized;
                    correction = error;
                }
                if (correction <= 0) continue;
                var tangent = Vector3.ProjectOnPlane(normal,axis);
                if (tangent.sqrMagnitude < 1e-6f) continue;
                float sine = Mathf.Min(.5f,correction / Mathf.Max(.35f,tangent.magnitude));
                axis = axis * Mathf.Sqrt(1-sine*sine) + tangent.normalized * sine;
            }

            // Take load on contact, let it off over a short stroke. A rack
            // edge passing between samples must not kick the hand sideways.
            var offset = Vector3.ClampMagnitude(axis-free,.54f);
            var release = arm.sleeveDeflection * Mathf.Exp(-Time.deltaTime * 32);
            if (Vector3.Dot(offset,release) >= offset.sqrMagnitude) offset = release;
            arm.sleeveDeflection = offset.sqrMagnitude > 1e-8f ? offset : Vector3.zero;
            axis = (free + arm.sleeveDeflection).normalized;
        }
    }
}
