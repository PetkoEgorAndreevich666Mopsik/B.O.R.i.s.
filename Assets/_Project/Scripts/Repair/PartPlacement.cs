using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    // Inspection and placement are kinematic. Query hypothetical poses without ever
    // moving the real colliders (or the cleaning surfaces) through a blocked pose.
    internal sealed class PartPlacement
    {
        readonly RepairPart part;
        readonly RobotRepair owner;
        readonly Vector3 towardPlayer;
        readonly List<(Collider shape, Pose offset)> solids = new();
        readonly CarryVolume preview;
        readonly float radius;
        Collider[] nearby = new Collider[32];
        int count;
        Transform approach;
        bool aligned;
        float liftHeight;
        float ceiling;
        public Collider Obstacle { get; private set; }

        public PartPlacement(RepairPart part)
        {
            this.part = part;
            owner = part.GetComponentInParent<RobotRepair>();
            towardPlayer = -part.GetComponentInParent<Workbench>().transform.forward;
            var root = part.transform;
            var inverse = Quaternion.Inverse(root.rotation);
            Physics.SyncTransforms();
            foreach (Collider shape in part.GetComponentsInChildren<Collider>())
            {
                if (!shape.enabled || shape.isTrigger || shape.attachedRigidbody != part.Body
                    || shape.GetComponentInParent<ScrewFastener>() != null) continue;
                solids.Add((shape, new Pose(inverse * (shape.transform.position - root.position),
                    inverse * shape.transform.rotation)));
                radius = Mathf.Max(radius, (shape.bounds.center - root.position).magnitude + shape.bounds.extents.magnitude);
            }
            preview = new CarryVolume(root, owner);
        }

        public void DrawTarget(Transform socket, bool blocked = false)
            => preview.Draw(new Pose(socket.position, socket.rotation), blocked);

        void Query(Vector3 start, Vector3 end)
        {
            do
            {
                count = Physics.OverlapCapsuleNonAlloc(start, end, radius + .01f, nearby, ~0, QueryTriggerInteraction.Ignore);
                if (count < nearby.Length) break;
                System.Array.Resize(ref nearby, nearby.Length * 2);
            } while (true);
            for (int i = count - 1; i >= 0; i--)
            {
                var other = nearby[i];
                if (other.transform.IsChildOf(part.transform) || other.TryGetComponent<DirtPatch>(out _)
                    || other.GetComponentInParent<ScrewFastener>() is { IsRemoved: true })
                    nearby[i] = nearby[--count];
            }
        }

        bool MatingSurface(Transform anchor, Collider other)
        {
            if (anchor != part.InstallationAnchor)
                return other.GetComponentInParent<DriveTestStand>()?.Socket == anchor;
            return other.transform.IsChildOf(owner.InspectionPivot)
                || other.GetComponentInParent<RepairPart>() is { IsInstalled: true } fixedPart && owner.Owns(fixedPart);
        }

        bool Clear(Pose pose, Transform docking = null)
        {
            foreach (var (shape, offset) in solids)
            {
                var at = offset.GetTransformedBy(pose);
                for (int i = 0; i < count; i++)
                {
                    Collider other = nearby[i];
                    bool Intersects(Pose test) => Physics.ComputePenetration(shape, test.position, test.rotation,
                        other, other.transform.position, other.transform.rotation, out _, out float depth) && depth > .0005f;
                    if (!Intersects(at)) continue;
                    // Only the matching seat may overlap in the authored installed pose.
                    // A loose neighbour or a foreign object at the rim still blocks it.
                    if (docking != null && MatingSurface(docking, other)
                        && Intersects(offset.GetTransformedBy(new Pose(docking.position, docking.rotation)))) continue;
                    Obstacle = other;
                    return false;
                }
            }
            return true;
        }

        // On a front-facing panel, the normal can point straight at the eye.
        // Leave the lower lip of the silhouette visible until the last stroke.
        Vector3 HoverOffset(Transform anchor) => part.Kind == RepairPartKind.Cover
            ? anchor.up * .035f - anchor.forward * .08f : -anchor.forward * .085f;

        public bool Fits(Transform anchor)
        {
            Obstacle = null;
            var gap = HoverOffset(anchor);
            Query(anchor.position + gap, anchor.position);
            for (int i = 0; i <= 10; i++)
                if (!Clear(new Pose(anchor.position + gap * (i / 10f), anchor.rotation), anchor))
                    return false;
            return true;
        }

        // A clear point on the mat can still leave an edge inside the tray.
        // Measure the lowest solid at the intended rotation without moving the part.
        public bool TablePose(Vector3 point, out Pose target)
        {
            target = new Pose(point, part.TrayAnchor ? part.TrayAnchor.rotation : Quaternion.identity);
            float bottom = point.y;
            foreach (var (shape, offset) in solids)
            {
                Pose at = offset.GetTransformedBy(target);
                Vector3 low = Physics.ClosestPoint(point + Vector3.down * 100f, shape, at.position, at.rotation);
                bottom = Mathf.Min(bottom, low.y);
            }
            target.position.y += point.y + .006f - bottom;
            Query(target.position, target.position + Vector3.up * .06f);
            for (int i = 0; i <= 8; ++i)
                if (!Clear(new Pose(target.position + Vector3.up * (.0075f * i), target.rotation))) return false;
            return true;
        }

        public bool Guide(Transform anchor, bool confirmed)
        {
            if (approach != anchor)
            {
                approach = anchor;
                aligned = false;
                Vector3 entry = anchor.position - anchor.forward * part.ExtractionDistance;
                liftHeight = part.transform.position.y < entry.y - .15f ? entry.y + .14f : 0f;
                ceiling = Mathf.Max(entry.y, part.transform.position.y) + .5f;
            }
            if (liftHeight != 0f)
            {
                var lift = part.transform.position;
                lift.y = liftHeight;
                if (Move(new Pose(lift, part.transform.rotation))) liftHeight = 0f;
                return false;
            }
            if (!aligned)
            {
                aligned = Move(new Pose(anchor.position - anchor.forward * part.ExtractionDistance, anchor.rotation));
                return false;
            }
            var target = new Pose(confirmed ? anchor.position : anchor.position + HoverOffset(anchor), anchor.rotation);
            return Move(target, anchor, confirmed);
        }

        public void Follow(Vector3 point, Quaternion rotation)
        {
            approach = null;
            ceiling = point.y + .65f;
            Move(new Pose(point, rotation));
        }

        // The tray can sit below a raised arm. Clear its overhang toward
        // the player first if there is no room to lift straight up.
        bool Slide(ref Pose safe, Vector3 direction, float distance)
        {
            Query(safe.position, safe.position + direction * distance);
            Vector3 start = safe.position;
            for (float h = 0f; h < distance; h += .009f)
            {
                var lifted = new Pose(start + direction * Mathf.Min(h + .009f, distance), safe.rotation);
                if (!Clear(lifted)) break;
                safe = lifted;
            }
            return safe.position != start;
        }

        bool Move(Pose target, Transform docking = null, bool seating = false)
        {
            var start = new Pose(part.transform.position, part.transform.rotation);
            float dt = Mathf.Min(Time.deltaTime, .05f);
            float speed = seating ? 1.05f : 6.8f;
            var end = new Pose(Vector3.MoveTowards(start.position, target.position, speed * dt),
                Quaternion.RotateTowards(start.rotation, target.rotation, 760f * dt));
            Query(start.position, end.position);
            // Limit both linear and angular travel of the furthest corner, including
            // a large mouse jump or a 180-degree flip from the filter side.
            float travel = Vector3.Distance(start.position, end.position)
                + radius * Quaternion.Angle(start.rotation, end.rotation) * Mathf.Deg2Rad;
            int steps = Mathf.Max(1, Mathf.CeilToInt(travel / .009f));
            Pose safe = start;
            for (int step = 1; step <= steps; step++)
            {
                float t = (float)step / steps;
                var pose = new Pose(Vector3.Lerp(start.position, end.position, t),
                    Quaternion.Slerp(start.rotation, end.rotation, t));
                if (!Clear(pose, docking))
                {
                    if (docking == null)
                    {
                        // Lift at the leading edge and slide across a support. Never
                        // commit a pose for which just the mouse ray was clear.
                        if (safe.position.y < ceiling && !Slide(ref safe, Vector3.up, dt * 3f))
                            Slide(ref safe, towardPlayer, dt * 3f);
                    }
                    break;
                }
                safe = pose;
            }
            part.transform.SetPositionAndRotation(safe.position, safe.rotation);
            part.SynchronizePhysicsPose();
            Physics.SyncTransforms();
            return safe.position == target.position && Quaternion.Angle(safe.rotation, target.rotation) < .1f;
        }
    }
}
