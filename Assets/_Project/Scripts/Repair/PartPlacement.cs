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
        readonly Transform view;
        readonly float carryHeight;
        readonly List<(Collider shape, Pose offset)> solids = new();
        readonly CarryVolume preview;
        readonly float radius;
        Collider[] nearby = new Collider[32];
        int count;
        Transform approach;
        bool aligned;
        float liftHeight;
        float ceiling;
        Vector3 separation;
        public Collider Obstacle { get; private set; }
        public Vector3 Contact { get; private set; }

        public PartPlacement(RepairPart part)
        {
            this.part = part;
            owner = part.GetComponentInParent<RobotRepair>();
            var bench = part.GetComponentInParent<Workbench>();
            towardPlayer = -bench.transform.forward;
            view = bench.InspectionView;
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
            // A drag from a tray starts below the arms. Do not drag across
            // the robot at the depth of the tray, even on a single-frame flick.
            carryHeight = part.InstallationAnchor != null
                ? part.InstallationAnchor.position.y + radius + .08f : root.position.y + radius;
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

        bool Clear(Pose pose, Transform docking = null, Pose? escaping = null)
        {
            foreach (var (shape, offset) in solids)
            {
                var at = offset.GetTransformedBy(pose);
                for (int i = 0; i < count; i++)
                {
                    Collider other = nearby[i];
                    float Depth(Pose test, out Vector3 normal) => Physics.ComputePenetration(shape, test.position,
                        test.rotation, other, other.transform.position, other.transform.rotation, out normal, out float d) ? d : 0;
                    float depth = Depth(at, out var push);
                    if (depth <= .0005f) continue;
                    // Only the matching seat may overlap in the authored installed pose.
                    // A loose neighbour or a foreign object at the rim still blocks it.
                    if (docking != null && MatingSurface(docking, other)
                        && Depth(offset.GetTransformedBy(new Pose(docking.position, docking.rotation)), out _) > .0005f) continue;
                    if (escaping.HasValue && depth < Depth(offset.GetTransformedBy(escaping.Value), out _)) continue;
                    separation = push * (depth + .001f);
                    Obstacle = other;
                    Contact = other is MeshCollider { convex: false }
                        ? other.bounds.ClosestPoint(at.position) : other.ClosestPoint(at.position);
                    return false;
                }
            }
            return true;
        }

        // On a front-facing panel, the normal can point straight at the eye.
        // Leave the lower lip of the silhouette visible until the last stroke.
        Vector3 Centred(Transform anchor) => anchor.position - anchor.forward * (part.Kind == RepairPartKind.Cover ? .08f : .085f);
        Vector3 Hover(Transform anchor) => Centred(anchor) + (part.Kind == RepairPartKind.Cover ? anchor.up * .035f : Vector3.zero);

        public bool Fits(Transform anchor)
        {
            Obstacle = null;
            var centre = Centred(anchor);
            Query(anchor.position, centre);
            for (int i = 0; i <= 10; i++)
                if (!Clear(new Pose(Vector3.Lerp(anchor.position, centre, i / 10f), anchor.rotation), anchor)) return false;
            if (part.Kind == RepairPartKind.Cover)
                for (int i = 1; i <= 4; ++i)
                    if (!Clear(new Pose(Vector3.Lerp(centre, Hover(anchor), i / 4f), anchor.rotation), anchor)) return false;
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

        Vector3 Entry(Transform anchor) => anchor.position - anchor.forward * part.ExtractionDistance;

        bool Withdraw(Transform next)
        {
            if (approach == null || approach == next || !aligned) return true;
            // Clear the rim before turning the filter over or switching sockets.
            var lateral = Vector3.ProjectOnPlane(part.transform.position - approach.position, approach.forward);
            // A new overhang may close the exit after a valid hover. Once
            // blocked, release the guide and let the user slide out sideways.
            if (!Move(new Pose(Entry(approach) + lateral, approach.rotation), approach))
            {
                if (Obstacle) aligned = false;
                return false;
            }
            aligned = false;
            return true;
        }

        bool Lift()
        {
            if (liftHeight == 0f) return true;
            var lift = part.transform.position;
            lift.y = liftHeight;
            if (Move(new Pose(lift, part.transform.rotation))) liftHeight = 0f;
            return false;
        }

        public bool Guide(Transform anchor, bool confirmed)
        {
            if (!Withdraw(anchor)) return false;
            if (approach != anchor)
            {
                approach = anchor;
                aligned = false;
                Vector3 entry = Entry(anchor);
                liftHeight = part.transform.position.y < entry.y - .15f ? entry.y + .14f : 0f;
                ceiling = Mathf.Max(entry.y, part.transform.position.y) + .5f;
            }
            if (!Lift()) return false;
            if (!aligned)
            {
                aligned = Move(new Pose(Entry(anchor), anchor.rotation));
                return false;
            }
            // The shifted lid shows the preview rim, but a diagonal final
            // descent catches that same rim during the last few millimetres.
            if (confirmed && part.Kind == RepairPartKind.Cover
                && Vector3.ProjectOnPlane(part.transform.position - anchor.position, anchor.forward).sqrMagnitude > 1e-8f)
            {
                Move(new Pose(Centred(anchor), anchor.rotation), anchor, true);
                return false;
            }
            var target = new Pose(confirmed ? anchor.position : Hover(anchor), anchor.rotation);
            return Move(target, anchor, confirmed);
        }

        public void Follow(Vector3 grip, Quaternion rotation, Vector3 offset)
        {
            if (!Withdraw(null)) return;
            approach = null;
            // Lift along the ray through the picked surface. The pivot can be
            // several centimetres off that ray, especially on the edge of a lid.
            float height = carryHeight + offset.y;
            if (view != null && grip.y < height && view.position.y > height)
                grip = Vector3.Lerp(grip, view.position, (height - grip.y) / (view.position.y - grip.y));
            Vector3 point = grip - offset;
            ceiling = point.y + .65f;
            Move(new Pose(point, rotation), pickedOffset: offset);
        }

        // A cover enters the ways from their open ends. Test the actual offset,
        // including any skew, instead of attracting it to the socket collider.
        internal bool ApproachCover(Pose pose)
        {
            ceiling = pose.position.y + .45f;
            var a = part.InstallationAnchor;
            // Boris parks the dirty side up. Roll the plate in free space,
            // before lowering either corner into the opening.
            if (Quaternion.Angle(part.transform.rotation, pose.rotation) > 20f)
            {
                float clearance = Vector3.Dot(a.position - part.transform.position, a.forward);
                // With the body tilted, lifting vertically all the way to
                // turning height sends the tray-side grip past the eye.
                // Clear the rim flat, then gain the remaining height while
                // moving towards the guides. Still sweep every intermediate pose.
                bool fromTray = a.forward.y < -.45f;
                float rim = fromTray ? .22f : .53f;
                if (clearance < rim)
                {
                    var lift = part.transform.position;
                    lift += fromTray ? Vector3.up * ((rim + .01f - clearance) / -a.forward.y)
                        : -a.forward * (.56f - clearance);
                    Move(new Pose(lift, part.transform.rotation));
                }
                else
                {
                    Vector3 above = pose.position - a.forward * (.56f - RepairPart.RailGap);
                    Move(new Pose(above, clearance < .40f ? part.transform.rotation : pose.rotation));
                }
                return false;
            }
            return Move(pose, part.InstallationAnchor);
        }

        internal bool ClearRail(float from, float to, bool released)
        {
            Obstacle = null;
            var a = part.InstallationAnchor;
            Pose At(float t) => new(a.position + a.rotation * RepairPart.RailOffset(t, released), a.rotation);
            Query(At(from).position, At(to).position);
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) * 32));
            for (int i = 1; i <= steps; i++)
                if (!Clear(At(Mathf.Lerp(from, to, i / (float)steps)), a)) return false;
            return true;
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

        bool Move(Pose target, Transform docking = null, bool seating = false, Vector3? pickedOffset = null)
        {
            Obstacle = null;
            var start = new Pose(part.transform.position, part.transform.rotation);
            float dt = Mathf.Min(Time.deltaTime, .05f);
            float speed = seating ? 1.05f : owner.IsIntroduction && part.Kind == RepairPartKind.Drive ? 4.6f : 6.8f;
            float stepLength = speed * dt;
            var end = new Pose(Vector3.MoveTowards(start.position, target.position, stepLength),
                Quaternion.RotateTowards(start.rotation, target.rotation, 760f * dt));
            if (pickedOffset is Vector3 offset && view && start.rotation == target.rotation)
            {
                // Spend the step on following the pointer first. Use the remaining
                // travel for depth so a slow drag need not wait for the whole lift.
                Vector3 eye = view.position - offset;
                Vector3 ray = (target.position - eye).normalized;
                Vector3 closest = eye + Vector3.Project(start.position - eye, ray);
                float remaining = stepLength * stepLength - (closest - start.position).sqrMagnitude;
                if (remaining >= 0f)
                    end.position = Vector3.MoveTowards(closest, target.position, Mathf.Sqrt(remaining));
            }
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
                    // A moving neighbour can leave us inside it at the start
                    // of a frame. Permit only motion reducing that overlap,
                    // in small steps and without entering any other object.
                    if (step == 1 && !Clear(start, docking))
                    {
                        float limit = Mathf.Min(.009f, speed * dt);
                        Vector3 escape = Vector3.ClampMagnitude(separation, limit);
                        // At the junction of two faces a push away from one
                        // can be parallel to the other. Combine their normals,
                        // then recheck every contact before moving the part.
                        for (int attempt = 0; attempt < 4; ++attempt)
                        {
                            Pose free = new(start.position + escape, start.rotation);
                            if (Clear(free, docking, start))
                            {
                                safe = free;
                                break;
                            }
                            var normal = separation.normalized;
                            escape = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(escape, normal)
                                + normal * limit, limit);
                        }
                    }
                    else if (docking == null)
                    {
                        // Lift at the leading edge and slide across a support. Never
                        // commit a pose for which just the mouse ray was clear.
                        var advance = end.position - safe.position;
                        var push = separation.normalized;
                        // At the far edge of an overhang the nearest free
                        // direction flips from down to sideways. Finish the
                        // translation before allowing the trailing corner to turn.
                        float outward = Vector3.Dot(advance, push);
                        bool slid = outward > .0001f && Slide(ref safe, push, outward);
                        if (!slid && separation.normalized.y < -.5f)
                        {
                            // The hit normal includes the attempted turn. Slide
                            // without turning, and if the edge still catches,
                            // use the actual contact at this fixed rotation.
                            for (int attempt = 0; attempt < 2 && !slid; ++attempt)
                            {
                                var normal = separation.normalized;
                                Vector3 along = Vector3.ProjectOnPlane(end.position - safe.position, normal);
                                if (along.sqrMagnitude < 1e-9f) break;
                                // On retry back off by about 1 mm per 9 mm step.
                                var direction = along.normalized + normal * (attempt * .11f);
                                slid = Slide(ref safe, direction.normalized, along.magnitude);
                            }
                        }
                        if (!slid && safe.position.y < ceiling && !Slide(ref safe, Vector3.up, dt * 3f)
                            && !Slide(ref safe, towardPlayer, dt * 3f) && pickedOffset.HasValue
                            && safe.position.y < carryHeight)
                        {
                            // A fast pickup can catch between a hand and a forearm.
                            // Back off the lip only if the same step can lift clear.
                            var outside = safe;
                            var away = Vector3.ProjectOnPlane(safe.position - Contact, Vector3.up);
                            if (Slide(ref outside, away.normalized, dt * 1.5f)
                                && Slide(ref outside, Vector3.up, dt * 3f))
                                safe = outside;
                        }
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
