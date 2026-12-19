using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    // Held models have their picking colliders disabled. Cache the visible shape in
    // metres relative to the handle, including the two outlying hands and the feet.
    internal sealed class CarryVolume
    {
        readonly Bounds[] boxes = new Bounds[3];
        readonly Collider[] contacts = new Collider[48];
        readonly List<(Mesh mesh, Matrix4x4 local)> pieces = new();
        readonly MaterialPropertyBlock tint = new();
        readonly Material ghost;
        readonly Transform held;
        readonly float radius;
        readonly Transform chassis;
        readonly bool limb;
        float clearance = float.NegativeInfinity;
        public readonly Bounds Bounds;

        internal CarryVolume(Transform root, RobotRepair owner, bool limb = false, Transform model = null)
        {
            held = root;
            this.limb = limb;
            if (limb) chassis = owner.transform;
            if (owner.Cover != null && owner.Cover.Screws is { Length: > 0 })
                ghost = owner.Cover.Screws[0].GhostMaterial;
            var inverse = Matrix4x4.TRS(root.position, root.rotation, Vector3.one).inverse;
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
                    : center.x < -.32f ? 1 : center.x > .32f ? 2 : 0;
                if (boxes[bin].size == Vector3.zero) boxes[bin] = new Bounds(center, Vector3.zero);
                if (pieces.Count == 1) total = new Bounds(center, Vector3.zero);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 point = local.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? source.min.x : source.max.x,
                        (i & 2) == 0 ? source.min.y : source.max.y, (i & 4) == 0 ? source.min.z : source.max.z));
                    boxes[bin].Encapsulate(point);
                    total.Encapsulate(point);
                    radius = Mathf.Max(radius, point.magnitude);
                }
            }
            Bounds = total;
        }

        internal Pose Joint { private get; set; }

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
                    else return true;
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
            int count = Mathf.Max(1, Mathf.CeilToInt((arc + Vector3.Distance(from.position, to.position)) / .023f));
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

        internal void Follow(Pose goal, float speed, float lift)
        {
            Pose from = new(held.position, held.rotation);
            float t = 1 - Mathf.Exp(-speed * Time.deltaTime);
            if (Vector3.ProjectOnPlane(from.position - goal.position, Vector3.up).sqrMagnitude < .0025f)
                clearance = float.NegativeInfinity;
            float limit = goal.position.y + lift;
            goal.position.y = Mathf.Max(goal.position.y, Mathf.Min(clearance, limit));
            Pose next = new(Vector3.Lerp(from.position, goal.position, t), Quaternion.Slerp(from.rotation, goal.rotation, t));
            if (!Path(from, next, out Pose free))
            {
                // Raise before advancing, never warp to the far side of an obstacle.
                Pose higher = new(free.position, free.rotation);
                higher.position.y = Mathf.Max(from.position.y, free.position.y) + Mathf.Min(.09f, 3f * Time.deltaTime);
                if (higher.position.y <= limit && Path(free, higher, out var raised))
                {
                    free = raised;
                    clearance = higher.position.y;
                }
            }
            held.SetPositionAndRotation(free.position, free.rotation);
        }
    }
}
