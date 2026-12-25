using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    // The workbench owns the hand and its controls. The individual repair
    // supplies valid destinations and decides what attaching a part means.
    public sealed class WorkbenchCarry
    {
        readonly Workbench bench;
        readonly Camera view;
        readonly Canvas canvas;
        readonly Collider mat;
        readonly List<(Transform anchor, RepairHintView hint)> zones = new();
        Transform held;
        CarryVolume volume;
        Bounds shape;
        Pose rest, current, socket;
        Quaternion rotation;
        Vector3 velocity;
        Vector2 pointer, down, grip;
        Ray ray;
        bool armed, dragging, rotating, twoClicks, returnOnClick;
        float distance, initialDistance, carryDepth, best;
        int shown, selectedZone;

        public bool Active => held;
        public int Selected { get; private set; } = -1;

        public WorkbenchCarry(Transform bench, Camera view)
        {
            this.bench = bench.GetComponent<Workbench>();
            this.view = view;
            mat = bench.Find("ServiceMat")?.GetComponent<Collider>();
            canvas = view.GetComponentInParent<PlayerController>()?.GetComponentInChildren<Canvas>();
        }

        public void Begin(Transform item, Vector2 pointer, bool heldDown = true)
        {
            if (Active) Cancel();
            held = item;
            rest = current = new Pose(item.position, item.rotation);
            rotation = rest.rotation;
            velocity = Vector3.zero;
            twoClicks = SettingsMenu.ToggleHoldEnabled;
            dragging = returnOnClick = false;
            var owner = bench.Robot ? bench.Robot : bench.GetComponentInChildren<RobotRepair>(true);
            volume = new CarryVolume(item, owner);
            shape = volume.Bounds;
            initialDistance = distance = Workbench.InspectionDistance(shape.extents.magnitude,
                view.fieldOfView, view.aspect);
            Arm(pointer);
            // A mechanism may distinguish a click from a turn only on release.
            // In that case the first click has already finished.
            armed = heldDown;
            WorkshopAudio.Play(WorkshopSound.PartPickUp, .22f, item.position);
        }

        void Arm(Vector2 at)
        {
            down = at;
            armed = true;
            Vector3 center = view.WorldToScreenPoint(current.position + current.rotation * shape.center);
            grip = (Vector2)center - at;
            carryDepth = Mathf.Max(distance, center.z - .45f);
        }

        public void Align()
        {
            rotation = rest.rotation;
            distance = initialDistance;
        }

        // Call Tick, then offer the reachable sockets, then poll Released.
        // Tick leaves the camera alone even when the pointer moves during orbit.
        public void Tick(Vector2 pointer, bool rotate, Vector2 delta, float scroll)
        {
            this.pointer = pointer;
            ray = view.ScreenPointToRay(pointer);
            rotating = rotate;
            Selected = selectedZone = -1;
            shown = 0;
            best = float.PositiveInfinity;
            if (rotate)
            {
                rotation = bench.InspectionTurn(view.transform, bench.InspectionDelta(delta)) * rotation;
                if (!dragging && (armed || twoClicks)) down = pointer;
            }
            else if (!twoClicks && armed && MovedFromGrab) dragging = true;
            if (scroll != 0f)
                distance = bench.InspectionZoom(distance, scroll, initialDistance * .65f, initialDistance + .55f);
        }

        public void Target(int id, Pose worldPose, float radius = .09f)
        {
            volume?.Draw(worldPose, false);
            if (canvas && canvas.isActiveAndEnabled)
            {
                if (shown == zones.Count)
                {
                    var anchor = new GameObject("Placement socket").transform;
                    anchor.SetParent(bench.transform, false);
                    var marker = new GameObject("PlacementZonePreview", typeof(RectTransform), typeof(RepairHintView));
                    marker.transform.SetParent(canvas.transform, false);
                    zones.Add((anchor, marker.GetComponent<RepairHintView>()));
                }
                var (point, hint) = zones[shown++];
                point.position = worldPose.position;
                hint.Show(point, view, 0f, radius * 2f);
            }
            if (rotating) return;
            float depth = Vector3.Dot(worldPose.position - ray.origin, ray.direction);
            if (depth <= 0f) return;
            float gap = (ray.GetPoint(depth) - worldPose.position).sqrMagnitude;
            if (gap >= best) return;
            if (gap > radius * radius && !Pointed(worldPose)) return;
            best = gap;
            Selected = id;
            selectedZone = shown - 1;
            socket = worldPose;
        }

        public bool Released(bool pressed, bool released)
        {
            for (int i = 0; i < zones.Count; ++i)
            {
                var hint = zones[i].hint;
                if (i >= shown) { hint.Hide(); continue; }
                hint.SnapReady = i == selectedZone;
                hint.Tint = hint.SnapReady ? new Color(.36f, 1f, .65f) : new Color(1f, .76f, .3f);
            }
            if (!armed && pressed && !rotating)
            {
                if (twoClicks || Selected >= 0 || !Pointed(current)) return true;
                Arm(pointer);
                returnOnClick = true;
            }
            if (released && armed)
            {
                armed = false;
                if (dragging) return true;
                // A second short click on the inspected part returns it to
                // its rest pose, even if the mat is visible behind it.
                if (returnOnClick) { Selected = -1; return true; }
            }
            if (!armed || dragging || rotating || twoClicks && MovedFromGrab) Move();
            return false;
        }

        bool MovedFromGrab => (pointer - down).sqrMagnitude > 12 * 12;

        bool Pointed(Pose pose)
        {
            Quaternion inverse = Quaternion.Inverse(pose.rotation);
            return shape.IntersectRay(new Ray(inverse * (ray.origin - pose.position), inverse * ray.direction));
        }

        void Move()
        {
            var eye = view.transform;
            if (dragging || twoClicks && MovedFromGrab && !rotating)
            {
                var aim = pointer + grip;
                float depth = Mathf.Max(distance, carryDepth + distance - initialDistance);
                Vector3 center = view.ScreenToWorldPoint(new Vector3(aim.x, aim.y, depth));
                Pose goal = Selected >= 0
                    ? new Pose(socket.position - eye.forward * .085f, socket.rotation)
                    : new Pose(center - rotation * shape.center, rotation);
                Apply();
                volume.Follow(goal, 24f, .6f);
                current = new Pose(held.position, held.rotation);
                velocity = Vector3.zero;
            }
            else
            {
                var target = eye.position + eye.forward * distance;
                var center = current.position + current.rotation * shape.center;
                center = Vector3.SmoothDamp(center, target, ref velocity, .14f,
                    Mathf.Infinity, Time.unscaledDeltaTime);
                current = new Pose(center - rotation * shape.center, rotation);
            }
            Apply();
        }

        // A rig may refresh its whole hierarchy each frame. Keep the part in
        // the hand until the owner accepts or rejects the requested action.
        public void Apply()
        {
            if (Active) held.SetPositionAndRotation(current.position, current.rotation);
        }

        public bool TryTable(Quaternion worldRotation, out Pose worldPose, Transform robotRoot = null)
        {
            worldPose = default;
            if (returnOnClick && !dragging || !mat || !mat.Raycast(ray, out var hit, float.MaxValue)) return false;
            Vector3 half = shape.extents;
            var up = mat.transform.up;
            float lift = Vector3.Dot(Abs(Quaternion.Inverse(worldRotation) * up), half);
            Vector3 center = hit.point + up * (lift + .006f);
            // Reject overhangs, even if the pointer itself is still on the mat.
            Vector3 size = Abs(worldRotation * Vector3.right) * half.x
                + Abs(worldRotation * Vector3.up) * half.y + Abs(worldRotation * Vector3.forward) * half.z;
            Bounds footprint = new(center, 2f * size);
            if (mat is BoxCollider table)
            {
                var local = table.transform.InverseTransformPoint(hit.point) - table.center;
                Vector3 extents = Vector3.Scale(table.size * .5f - Abs(local), Abs(table.transform.lossyScale));
                var inverse = Quaternion.Inverse(worldRotation);
                if (Vector3.Dot(Abs(inverse * table.transform.right), half) > extents.x ||
                    Vector3.Dot(Abs(inverse * table.transform.forward), half) > extents.z) return false;
            }
            foreach (var hitObject in Physics.OverlapBox(center, half, worldRotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hitObject == mat || hitObject is CharacterController || hitObject.transform.IsChildOf(held)) continue;
                if (hitObject.TryGetComponent<Renderer>(out var mesh) && mesh.forceRenderingOff) continue;
                return false;
            }
            // Some articulated models have no physical colliders on loose
            // parts. Keep the mat usable without allowing two pieces to stack.
            if (robotRoot)
                foreach (var mesh in robotRoot.GetComponentsInChildren<MeshRenderer>())
                    if (mesh.enabled && !mesh.forceRenderingOff && !mesh.transform.IsChildOf(held)
                        && mesh.bounds.Intersects(footprint) && Occupied(mesh, footprint)) return false;
            worldPose = new Pose(center - worldRotation * shape.center, worldRotation);
            return true;
        }

        // A single fixture mesh may include both the left and right stations.
        // Its bounding box alone would forbid placing anything between them.
        static bool Occupied(MeshRenderer renderer, Bounds footprint)
        {
            var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (!mesh || !mesh.isReadable) return true;
            var points = mesh.vertices;
            var indices = mesh.triangles;
            var world = renderer.localToWorldMatrix;
            for (int i = 0; i < points.Length; i++) points[i] = world.MultiplyPoint3x4(points[i]);
            for (int i = 0; i < indices.Length; i += 3)
            {
                Bounds face = new(points[indices[i]], Vector3.zero);
                face.Encapsulate(points[indices[i + 1]]);
                face.Encapsulate(points[indices[i + 2]]);
                if (face.Intersects(footprint)) return true;
            }
            return false;
        }

        static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        public void Cancel()
        {
            if (Active) held.SetPositionAndRotation(rest.position, rest.rotation);
            Finish();
        }

        public void Finish()
        {
            held = null;
            volume = null;
            Selected = -1;
            foreach (var (anchor, hint) in zones)
            {
                if (anchor) Object.Destroy(anchor.gameObject);
                if (hint) { hint.Hide(); Object.Destroy(hint.gameObject); }
            }
            zones.Clear();
        }
    }
}
