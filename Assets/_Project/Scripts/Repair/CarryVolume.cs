using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    // Held models have their picking colliders disabled. Cache the visible shape in
    // metres relative to the handle, including the two outlying hands and the feet.
    internal sealed class CarryVolume
    {
        readonly Bounds[] boxes = new Bounds[5];
        readonly Collider[] contacts = new Collider[48];
        readonly List<(Mesh mesh, Matrix4x4 local)> pieces = new();
        readonly MaterialPropertyBlock tint = new();
        readonly Material ghost;
        readonly Transform held;
        readonly Transform display;
        readonly float radius;
        readonly float turningRadius;
        readonly Transform chassis;
        readonly bool limb;
        readonly Vector3 towardPlayer;
        readonly float ceiling = float.PositiveInfinity;
        float clearance = float.NegativeInfinity;
        Collider obstacle;
        internal Vector3? Contact { get; private set; }
        Vector3 detourSide;
        float detour = float.NegativeInfinity;
        public readonly Bounds Bounds;

        internal CarryVolume(Transform root, RobotRepair owner, bool limb = false, Transform model = null, Pose? bind = null)
        {
            held = root;
            display = model;
            this.limb = limb;
            if (limb) chassis = owner.transform;
            // A loose object can be inspected before a customer occupies the bench.
            var bench = (owner ? owner.transform : root).GetComponentInParent<Workbench>();
            if (bench)
            {
                towardPlayer = -bench.transform.forward;
                // The suspended diffuser has no collider. Reserve the space beneath
                // its lower face even when sliding past the switch or test stand.
                var lamp = bench.transform.Find("TaskLight");
                if (lamp && !limb) ceiling = lamp.position.y - .16f;
            }
            if (owner && owner.Cover != null && owner.Cover.Screws is { Length: > 0 })
                ghost = owner.Cover.Screws[0].GhostMaterial;
            var inverse = Matrix4x4.TRS(bind?.position ?? root.position, bind?.rotation ?? root.rotation, Vector3.one).inverse;
            Bounds total = default;
            foreach (var renderer in (model ? model : root).GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || renderer.forceRenderingOff ||
                    renderer.sharedMaterial && renderer.sharedMaterial.HasProperty("_DirtMask") ||
                    !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                var local = inverse * renderer.localToWorldMatrix;
                pieces.Add((filter.sharedMesh, local));
                Bounds source = renderer.localBounds;
                Vector3 center = local.MultiplyPoint3x4(source.center);
                int bin = limb ? center.y > -.1f ? 1 : center.y < -.46f ? 2 : 0
                    : center.x < -.32f ? 1 : center.x > .32f ? 2
                    : renderer.name == "Head" ? 3 : renderer.name.StartsWith("Wheel") ? 4 : 0;
                if (boxes[bin].size == Vector3.zero) boxes[bin] = new Bounds(center, Vector3.zero);
                if (pieces.Count == 1) total = new Bounds(center, Vector3.zero);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 point = local.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? source.min.x : source.max.x,
                        (i & 2) == 0 ? source.min.y : source.max.y, (i & 4) == 0 ? source.min.z : source.max.z));
                    boxes[bin].Encapsulate(point);
                    total.Encapsulate(point);
                }
            }
            // The widest and deepest surfaces of one collision box can
            // belong to different meshes. Its combined corner sweeps further.
            foreach (var box in boxes)
            {
                Vector3 c = box.center;
                Vector3 corner = new Vector3(Mathf.Abs(c.x), Mathf.Abs(c.y), Mathf.Abs(c.z)) + box.extents;
                radius = Mathf.Max(radius, corner.magnitude);
                turningRadius = Mathf.Max(turningRadius, new Vector2(corner.x, corner.z).magnitude);
            }
            Bounds = total;
        }

        internal Pose Joint { private get; set; }

        // Bob's tray moves independently from the chassis while he tips into
        // the cradle. Query the current oriented bounds at each sampled pose.
        internal bool ClearMovingMesh(MeshRenderer mesh)
        {
            var box = mesh.localBounds;
            var tr = mesh.transform;
            int count = Physics.OverlapBoxNonAlloc(tr.TransformPoint(box.center),
                Vector3.Scale(box.extents, tr.lossyScale), contacts, tr.rotation,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == contacts.Length) return false;
            for (int i = 0; i < count; i++)
            {
                var hit = contacts[i];
                if (!(hit is CharacterController) && !hit.transform.IsChildOf(held)
                    && !hit.transform.IsChildOf(display)) return false;
            }
            return true;
        }

        bool Blocked(Pose pose)
        {
            for (int iBox = 0; iBox < boxes.Length; iBox++)
            {
                var box = boxes[iBox];
                if (box.size == Vector3.zero) continue;
                int count = Physics.OverlapBoxNonAlloc(pose.position + pose.rotation * box.center,
                    Vector3.Max(box.extents - Vector3.one * .002f, Vector3.one * .003f), contacts,
                    pose.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (count == contacts.Length) return true;
                for (int i = 0; i < count; i++)
                {
                    var hit = contacts[i];
                    if (hit is CharacterController || hit.transform.IsChildOf(held)
                        || display && hit.transform.IsChildOf(display)
                        || hit.TryGetComponent<DirtPatch>(out _)) continue;
                    if (limb && hit.GetComponentInParent<BorisMount>() is { } mount)
                    {
                        if (mount.IsSocket(hit)) continue;
                        if (mount.Seated) return true;
                    }
                    // The bearing intentionally mates with the chassis. Permit this
                    // only at the matching socket; hands and feet still collide.
                    if (limb && iBox != 2 && Vector3.Distance(pose.position, Joint.position) < .39f
                        && Quaternion.Angle(pose.rotation, Joint.rotation) < 12f
                        && hit.transform.IsChildOf(chassis)
                        && hit.GetComponentInParent<RepairPart>() is not { IsInstalled: false }) continue;
                    if (!limb && (hit.name == "ServiceMat" || hit.name == "TableTop")
                        && pose.position.y + Bounds.min.y >= hit.bounds.max.y - .045f) continue;
                    obstacle = hit;
                    return true;
                }
            }
            return false;
        }

        internal void Draw(Pose target, bool blocked)
        {
            if (!ghost) return;
            tint.SetColor("_BaseColor", blocked ? new Color(1f, .43f, .16f, .6f) : new Color(.52f, .96f, .9f, .38f));
            var settings = new RenderParams(ghost) { matProps = tint, shadowCastingMode = ShadowCastingMode.Off };
            var world = Matrix4x4.TRS(target.position, target.rotation, Vector3.one);
            foreach (var part in pieces)
                for (int i = 0; i < part.mesh.subMeshCount; i++)
                    Graphics.RenderMesh(settings, part.mesh, i, world * part.local);
        }

        // Subdivide by the distance travelled by the outermost tip, including turns.
        internal bool Path(Pose from, Pose to, out Pose free)
        {
            float arc = Quaternion.Angle(from.rotation, to.rotation) * Mathf.Deg2Rad * radius;
            int count = Mathf.Max(1, Mathf.CeilToInt((arc + Vector3.Distance(from.position, to.position)) / .018f));
            free = from;
            for (int i = 1; i <= count; i++)
            {
                float f = (float)i / count;
                Pose next = new(Vector3.Lerp(from.position, to.position, f), Quaternion.Slerp(from.rotation, to.rotation, f));
                if (Blocked(next)) return false;
                free = next;
            }
            return true;
        }

        internal void Follow(Pose goal, float speed, float lift, Vector3 gripRay = default)
        {
            Pose from = new(held.position, held.rotation);
            Contact = null;
            obstacle = null;
            float dt = Mathf.Min(.05f, Time.deltaTime);
            float t = 1 - Mathf.Exp(-speed * dt);
            float limit = Mathf.Min(goal.position.y + lift, ceiling - Bounds.max.y);
            if (detour > float.NegativeInfinity)
            {
                // A low pickup can require a detour around a drawer. When the
                // grip rises, let the normal swept climb handle obstructions
                // that now fit below the load, even if the path isn't clear yet.
                if (Path(from,goal,out _) ||
                    (!limb && obstacle && obstacle.bounds.max.y - Bounds.min.y <= limit))
                    detour = float.NegativeInfinity;
                else
                {
                    float back = detour - Vector3.Dot(detourSide,goal.position);
                    goal.position += detourSide * Mathf.Max(back,0);
                }
            }
            // Forget an earlier climb as soon as a clear path opens. Otherwise the
            // hand can get stranded high above a low obstacle after turning away.
            if (clearance > goal.position.y && Path(from,goal,out _)) clearance = float.NegativeInfinity;
            // A vertical offset breaks the projected grip. On the workbench
            // climb towards the eye, bounded at shallow viewing angles. The
            // swept boxes below still decide which part of the step is safe.
            float rise = Mathf.Max(0, Mathf.Min(clearance, limit) - goal.position.y);
            if (gripRay.y < -.3f) goal.position += gripRay * (rise / gripRay.y);
            else goal.position.y += rise;
            Pose next = new(Vector3.Lerp(from.position, goal.position, t), Quaternion.Slerp(from.rotation, goal.rotation, t));
            var blocking = obstacle;
            obstacle = null;
            if (!Path(from, next, out Pose free))
            {
                // A hanging switch or a tall wall cannot be crossed by repeatedly
                // lifting. Slide along its near side, keeping the whole route clear.
                var hit = obstacle;
                blocking = hit;
                Pose higher = new(free.position, free.rotation);
                higher.position.y = Mathf.Min(limit, Mathf.Max(from.position.y, free.position.y) + dt * 3f);
                if ((limb || !hit || hit.bounds.max.y - Bounds.min.y <= limit + .01f)
                    && higher.position.y > free.position.y + .0001f && Path(free, higher, out var raised))
                {
                    free = raised;
                    clearance = higher.position.y;
                }
                else
                {
                    Vector3 step = Vector3.ProjectOnPlane(next.position - free.position, Vector3.up);
                    Vector3 sideways = Vector3.Project(step, towardPlayer);
                    bool Slide(Vector3 delta)
                    {
                        if (delta.sqrMagnitude < 1e-10f) return false;
                        var offset = new Pose(free.position + delta, free.rotation);
                        if (!Path(free, offset, out Pose moved)) return false;
                        free = moved;
                        return true;
                    }
                    // Take the nearer side of a hanging switch. For a rotated
                    // housing an axis-only slide can catch its leading corner.
                    if (hit && lift > 0 && hit.bounds.max.y - Bounds.min.y > limit)
                    {
                        float side = Vector3.Dot(free.position - hit.bounds.center, towardPlayer);
                        detourSide = side < 0 ? -towardPlayer : towardPlayer;
                        Vector3 near = hit.bounds.ClosestPoint(hit.bounds.center + detourSide * 10f);
                        // Reserve the entire swept corner. Depth at rest is too
                        // short for a diagonally carried body to finish its turn.
                        detour = Vector3.Dot(near, detourSide) + turningRadius + .045f;
                    }
                    if (!Slide(step - sideways) && !Slide(sideways) && lift > 0)
                    {
                        Vector3 escape = detourSide == Vector3.zero ? towardPlayer : detourSide;
                        if (!Slide(escape * (dt * 3f)) && hit)
                        {
                            Vector3 outwards = Vector3.ProjectOnPlane(free.position - hit.bounds.center, Vector3.up).normalized;
                            // The switch can sit in the gap behind a turned arm.
                            // Back away from it while moving around the corner,
                            // rather than repeatedly lifting into the lamp.
                            float stride = dt * 3f;
                            if (!Slide((escape + outwards * .65f).normalized * stride)
                                && !Slide((escape + outwards * 2f).normalized * stride)
                                && !Slide(outwards * stride)
                                && higher.position.y > free.position.y + .0001f && Path(free, higher, out var over))
                            {
                                free = over;
                                clearance = higher.position.y;
                            }
                        }
                    }
                }
            }
            if (blocking && gripRay != Vector3.zero)
            {
                var center = free.position + free.rotation * Bounds.center;
                Contact = blocking is MeshCollider { convex: false } ? blocking.bounds.ClosestPoint(center)
                    : blocking.ClosestPoint(center);
            }
            held.SetPositionAndRotation(free.position, free.rotation);
        }
    }
}
