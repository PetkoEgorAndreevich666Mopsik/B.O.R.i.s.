using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BORis
{
    // The cap and brush rest flat, face up on either surface. A zero point
    // denotes the tray, including loose parts in older saved orders.
    [System.Serializable]
    public struct ZhuzhaPartsProgress
    {
        public Vector3 capL, capR, brushL, brushR;
        // Signed travel from seated, negative when tightening.
        public float leftThread, rightThread;
        public bool ThreadsTight => leftThread == 0 && rightThread == 0;

        internal float Thread(bool lhs) => lhs ? leftThread : rightThread;

        internal void SetThread(bool lhs, float travel)
        {
            if (lhs) leftThread = travel;
            else rightThread = travel;
        }

        internal void Park(string part, Vector3 point)
        {
            switch (part)
            {
                case "CapL": capL = point; break;
                case "CapR": capR = point; break;
                case "BrushL": brushL = point; break;
                case "BrushR": brushR = point; break;
            }
        }

        public bool Valid(int left, int right)
        {
            static bool Position(Vector3 p, bool loose) => p.Equals(Vector3.zero) ||
                loose && Mathf.Abs(p.x) < 1.65f && Mathf.Abs(p.z) < .91f && p.y is > 1.09f and < 1.2f;
            static bool ThreadAt(float t, int stage) => t == 0 || stage == 1 && Mathf.Abs(t) < 1;
            return ThreadAt(leftThread, left) && ThreadAt(rightThread, right) &&
                Position(capL, left >= 1) && Position(capR, right >= 1) &&
                Position(brushL, left == 3) && Position(brushR, right == 3);
        }

        public void Apply(Transform bench, ZhuzhaRig rig, int left, int right)
        {
            if (left >= 1) rig.RestPart(bench, "CapL", capL);
            if (right >= 1) rig.RestPart(bench, "CapR", capR);
            if (left == 3) rig.RestPart(bench, "BrushL", brushL);
            if (right == 3) rig.RestPart(bench, "BrushR", brushR);
            rig.PoseBolt(true, left, leftThread);
            rig.PoseBolt(false, right, rightThread);
        }
    }

    public sealed partial class ZhuzhaRig
    {
        internal float ShaftAngle(bool lhs) => lhs ? left - 1080 * unwound : right;

        internal Pose Socket(string name)
        {
            var part = parts[name];
            var spin = Quaternion.AngleAxis(ShaftAngle(name[^1] == 'L'), Vector3.up);
            return new Pose(Root.TransformPoint(part.origin), Root.rotation * spin * part.rotation);
        }

        // Both caps fit in front of the two discs in the wide steel tray.
        // Reserve the smaller metal tray for loose rolling screws.
        internal Pose PartTray(string name)
        {
            float x = name[^1] == 'L' ? -.19f : .19f;
            Vector3 seat = name is "BrushL" or "BrushR"
                ? new Vector3(x, .015f, .06f) : new Vector3(x, .006f, -.18f);
            return new Pose(discs.TransformPoint(seat),
                discs.rotation * Quaternion.Euler(0, 0, 180) * parts[name].rotation);
        }

        internal void RestPart(Transform bench, string name, Vector3 point)
        {
            var tray = PartTray(name);
            Node(name).SetPositionAndRotation(point == Vector3.zero ? tray.position : bench.TransformPoint(point),
                tray.rotation);
        }
    }

    public sealed partial class ZhuzhaBench
    {
        enum PartDestination { Shaft, Tray, Mat }
        WorkbenchCarry partHand;
        Transform inHand;
        bool canFit;
        Pose landing;
        BoxCollider[] carryObstacles;

        internal bool CarryingPart => partHand != null && partHand.Active;
        internal Vector3? CarryContact => partHand?.Contact;
        internal Vector3? GripPosition => partHand?.GripPosition;
        internal string HeldPartName => CarryingPart ? inHand.name : null;
        internal bool HoldingDisc => HeldPartName is "BrushL" or "BrushR";

        void SetupParts()
        {
            partHand = new WorkbenchCarry(transform, view);
            SetupFasteners();
            // The FBX uses mesh picking. Give the hand physical neighbours
            // only during transfers so a brush proxy never hides its screw.
            var names = new[] { "BrushL", "BrushR", "CapL", "CapR" };
            carryObstacles = new BoxCollider[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var node = rig.Node(names[i]);
                if (!node.TryGetComponent<BoxCollider>(out var box))
                    box = node.gameObject.AddComponent<BoxCollider>();
                box.enabled = false;
                var bounds = node.GetComponent<MeshFilter>().sharedMesh.bounds;
                box.center = bounds.center;
                box.size = bounds.size;
                carryObstacles[i] = box;
            }
        }

        void PoseParts()
        {
            // The empty socket lives on the disc. Hide it as soon as the disc
            // is lifted, even though Esc can still cancel the whole gesture.
            int lhs = State.Left, rhs = State.Right;
            if (inHand)
            {
                if (lhs == 2 && inHand == rig.Node("BrushL")) lhs = 3;
                if (rhs == 2 && inHand == rig.Node("BrushR")) rhs = 3;
            }
            State.Parts.Apply(transform, rig, lhs, rhs);
            if (leftBolt) leftBolt.SetHovered(!Busy && !inHand && lhs == 2 && hover == "BoltL");
            if (rightBolt) rightBolt.SetHovered(!Busy && !inHand && rhs == 2 && hover == "BoltR");
            if (CarryingPart) partHand.Apply();
            else if (inHand) inHand.SetPositionAndRotation(landing.position, landing.rotation);
        }

        void SetObstacles(bool active)
        {
            foreach (var box in carryObstacles)
                if (box) box.enabled = active && box.transform != inHand;
        }

        void CancelPartAction()
        {
            DropDriver();
            if (!inHand) return;
            partHand.Cancel();
            SetObstacles(false);
            inHand = null;
            Pose();
        }

        void DisposeParts()
        {
            partHand?.Cancel();
            if (carryObstacles != null) SetObstacles(false);
            inHand = null;
            DisposeFasteners();
        }

        bool HandleParts(Mouse mouse, Keyboard keys)
        {
            if (CarryingPart)
            {
                if (keys.rKey.wasPressedThisFrame) partHand.Align();
                MovePart(mouse);
                return true;
            }
            return HandleFasteners(mouse);
        }

        void TakePart(string name)
        {
            bool lhs = name[^1] == 'L';
            int stage = lhs ? State.Left : State.Right;
            bool disc = name is "BrushL" or "BrushR";
            int releasedAt = disc ? 3 : 1;
            if (stage < releasedAt - 1) return;
            DropDriver();
            inHand = rig.Node(name);
            bool pinchesLine = disc && lhs && !State.Fixed && State.Removed > 0;
            canFit = stage == releasedAt && State.Parts.Thread(lhs) == 0 && !pinchesLine;
            if (stage >= releasedAt && !canFit)
                Say(pinchesLine ? "Свободный конец попадёт под диск." :
                    stage == 3 ? "Сначала установите щётку." : "Сначала затяните винт.");
            SetObstacles(true);
            // Lift clear of the keyed shaft before allowing sideways drag.
            var lift = stage < releasedAt ? -rig.Root.up * (disc ? .075f : .045f) : Vector3.zero;
            inHand.position += lift;
            partHand.Begin(inHand, pointer, contact + lift, Mouse.current.leftButton.isPressed);
        }

        void MovePart(Mouse mouse)
        {
            if (OverPaper)
            {
                if (SettingsMenu.ToggleHoldEnabled ? mouse.leftButton.wasPressedThisFrame : mouse.leftButton.wasReleasedThisFrame)
                    CancelPartAction();
                return;
            }
            string part = inHand.name;
            var tray = rig.PartTray(part);
            var socket = rig.Socket(part);
            float radius = HoldingDisc ? .115f : .059f;
            partHand.Tick(pointer, mouse.rightButton.isPressed, mouse.delta.ReadValue(), mouse.scroll.ReadValue().y);
            if (canFit) partHand.Target((int)PartDestination.Shaft, socket, radius);
            partHand.Target((int)PartDestination.Tray, tray, radius);
            if (!partHand.Released(mouse.leftButton.wasPressedThisFrame, mouse.leftButton.wasReleasedThisFrame)) return;
            var destination = (PartDestination)partHand.Selected;
            Pose target;
            if (destination == PartDestination.Shaft) target = socket;
            else if (destination == PartDestination.Tray) target = tray;
            else if (partHand.TryTable(tray.rotation, out target, rig.Root)) destination = PartDestination.Mat;
            else { CancelPartAction(); return; }
            partHand.Finish();
            SetObstacles(false);
            landing = new Pose(inHand.position, inHand.rotation);
            Run(SeatPart(destination, target));
        }

        IEnumerator SeatPart(PartDestination destination, Pose target)
        {
            string part = inHand.name;
            bool lhs = part[^1] == 'L';
            bool installing = destination == PartDestination.Shaft;
            var start = landing;
            float length = Vector3.Distance(start.position, target.position);
            float duration = Mathf.Clamp(.12f + length * .12f, .14f, .38f);
            // Clear the body when moving from one side of the mat to the
            // other. Approach the shaft vertically after aligning the key.
            float height = Mathf.Max(start.position.y, target.position.y) + Mathf.Min(.08f, length * .25f);
            if (length > .45f) height = Mathf.Max(height, customer.Center.y + .62f);
            for (float t = 0; t < 1; t += Dt / duration)
            {
                float u = Ease(Mathf.InverseLerp(.18f, .78f, t));
                landing.position = Vector3.Lerp(start.position, target.position, u);
                float fall = Mathf.Max(0, t * 2 - 1);
                landing.position.y = t < .5f ? Mathf.SmoothStep(start.position.y, height, t * 2)
                    : destination == PartDestination.Tray ? Mathf.Lerp(height, target.position.y, fall * fall)
                    : Mathf.SmoothStep(height, target.position.y, fall);
                landing.rotation = Quaternion.Slerp(start.rotation, target.rotation, u);
                inHand.SetPositionAndRotation(landing.position, landing.rotation);
                yield return null;
            }
            inHand = null;
            int stage = lhs ? State.Left : State.Right;
            bool wasInstalled = stage < (part is "BrushL" or "BrushR" ? 3 : 1);
            if (installing) State.TryInstall(lhs);
            else if (wasInstalled) State.TryRemove(lhs);
            State.Parts.Park(part, destination == PartDestination.Mat
                ? transform.InverseTransformPoint(target.position) : Vector3.zero);
            Commit();
            if (installing) WorkshopAudio.Play(WorkshopSound.PartInstall, .22f, target.position);
            else WorkbenchCarry.Land(target.position, destination == PartDestination.Tray);
        }
    }
}
