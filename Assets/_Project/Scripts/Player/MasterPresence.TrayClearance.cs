using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed partial class MasterPresence
    {
        // Plan once for the whole round trip. The logical tool can already
        // be back in its cup when the hand reverses direction in mid-air.
        struct TrayArc
        {
            public Vector3 palm, extraction, overRack;
            public float clearAt;

            public Vector3 Offset(float travel)
            {
                float lift = Ease(0,clearAt,travel) * (1-Ease(.4f,1,travel));
                float pass = Ease(0,.28f,travel) * (1-Ease(.36f,.78f,travel));
                return extraction*lift + overRack*pass;
            }
        }

        readonly List<RepairTool> rackTools = new(5);

        TrayArc PlanTrayArc(RepairTool tool, int side)
        {
            var dock = tool.Dock;
            var axis = dock.rotation * Vector3.up;
            var arc = new TrayArc
            {
                // Withdraw the iron along its 57 mm ceramic bore before
                // sideways motion starts. The clip opens towards the player.
                clearAt = tool is SolderingTool ? .30f : .38f,
                extraction = tool switch
                {
                    TweezersTool => Vector3.up*.10f,
                    SolderingTool => axis*.102f,
                    BrushTool => dock.rotation * new Vector3(0,.07f,-.135f),
                    _ => axis*.165f
                }
            };
            var table = tool.GetComponentInParent<Workbench>();
            if (!table) return arc;
            var bench = table.transform;
            if (tool is SolderingTool)
                arc.palm = bench.up * .105f;
            var own = ParkedBounds(bench,tool);
            float grip = bench.InverseTransformPoint(dock.position + dock.rotation*GripCentre(tool)).y;
            float top = float.NegativeInfinity;
            table.GetComponentsInChildren(false,rackTools);
            foreach (var neighbour in rackTools)
            {
                if (neighbour == tool) continue;
                var other = ParkedBounds(bench,neighbour);
                var delta = other.center-own.center;
                var width = other.extents+own.extents;
                // Only the handles between this slot and the mat share the
                // stroke. The opposite rack is reached by the other hand.
                if (side*delta.x > width.x || Mathf.Abs(delta.x) > width.x+.24f
                    || Mathf.Abs(delta.z) > width.z+.20f) continue;
                top = Mathf.Max(top,other.max.y);
            }
            rackTools.Clear();
            if (float.IsNegativeInfinity(top)) return arc;
            // First clear the knuckles on approach, then clear the bottom of
            // the moving tool. Follow the barrel until the tip leaves its cup.
            var up = tool is WeldingTool or ScrewdriverTool ? bench.InverseTransformDirection(axis) : Vector3.up;
            if (up.y < .5f) up = Vector3.up;
            float lift = bench.InverseTransformVector(arc.extraction).y;
            arc.palm = bench.TransformVector(0,Mathf.Clamp(top+.06f-grip,arc.palm.magnitude,.12f),0);
            arc.overRack = bench.TransformVector(up * (Mathf.Max(0,top+.035f-own.min.y-lift)/up.y));
            return arc;
        }

        Bounds ParkedBounds(Transform bench, RepairTool tool)
        {
            // Reconstruct each rendered part in the dock frame. Selection
            // disables colliders and may already have sent the real mesh
            // to the pointer. The bounds still work for non-readable meshes.
            var dock = tool.Dock;
            var root = tool.transform;
            var toBench = bench.worldToLocalMatrix *
                Matrix4x4.TRS(dock.position,dock.rotation,root.lossyScale) * root.worldToLocalMatrix;
            var bounds = new Bounds(bench.InverseTransformPoint(dock.position),Vector3.zero);
            tool.GetComponentsInChildren(false,movingParts);
            foreach (var part in movingParts)
            {
                if (!part.enabled || tool is WeldingTool && part.name == "Spatter") continue;
                var pose = toBench * part.localToWorldMatrix;
                var box = part.localBounds;
                for (int i=0; i<8; i++)
                    bounds.Encapsulate(pose.MultiplyPoint3x4(box.center + Vector3.Scale(box.extents,
                        new Vector3((i&1)==0 ? -1 : 1,(i&2)==0 ? -1 : 1,(i&4)==0 ? -1 : 1))));
            }
            return bounds;
        }
    }
}
