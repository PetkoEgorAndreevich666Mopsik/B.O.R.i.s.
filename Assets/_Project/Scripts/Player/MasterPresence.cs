using UnityEngine;

namespace BORis
{
    // Visual follower only. The original camera, ray hits, tools and repair
    // state remain authoritative, even during a regrip or an interrupted stroke.
    [DisallowMultipleComponent, DefaultExecutionOrder(120)]
    public sealed class MasterPresence : MonoBehaviour
    {
        InteractionController interaction;
        Camera view;
        Vector3 eye;
        MasterWardrobe wardrobe;
        MasterBody body;
        Transform walking, working;
        MasterGlove left, right, workLeft, workRight, hand;
        CarryPose leftArm, rightArm;
        int side = 1;
        bool brushStroke, reverseBrush;
        float enter, turn, roll, returning;
        Pose release;
        float gripAmount, pinchAmount;
        bool reaching;
        ScrewFastener fastener;

        void Awake()
        {
            interaction = GetComponent<InteractionController>();
            view = GetComponent<PlayerController>().View;
            // WorkshopSession.Start borrows this camera for the lift dial.
            eye = view.transform.localPosition;
        }

        void Start()
        {
            wardrobe = new MasterWardrobe();
            walking = Rig("Master · walking");
            body = new MasterBody(walking, wardrobe);
            left = new MasterGlove(walking, false, wardrobe);
            right = new MasterGlove(walking, true, wardrobe);
            working = Rig("Master · workbench");
            hand = workRight = new MasterGlove(working, true, wardrobe);
            workLeft = new MasterGlove(working, false, wardrobe);
            working.gameObject.SetActive(false);
        }

        Transform Rig(string title)
        {
            var root = new GameObject(title) { layer = gameObject.layer }.transform;
            root.SetParent(transform, false);
            return root;
        }

        void LateUpdate()
        {
            if (!view) return;
            float dt = Time.deltaTime;
            bool atBench = interaction && interaction.isActiveAndEnabled && interaction.IsAtWorkbench;
            // The same camera is also borrowed for arrival, service and departure.
            // Hide the walking rig as soon as it leaves eye level.
            var arrival = interaction && interaction.Session ? interaction.Session.Arrival : null;
            bool atEye = !atBench && !(arrival && arrival.InPrelude)
                && (view.transform.localPosition - eye).sqrMagnitude < .0036f;
            if (walking.gameObject.activeSelf != atEye) walking.gameObject.SetActive(atEye);
            if (working.gameObject.activeSelf != atBench) working.gameObject.SetActive(atBench);
            if (!atBench)
            {
                enter = roll = returning = 0;
                reaching = brushStroke = false;
                fastener = null;
                if (!atEye) return;
                body.Tick(dt, Mathf.DeltaAngle(0,view.transform.localEulerAngles.x));
                Swing(left, false, arrival, ref leftArm);
                Swing(right, true, arrival, ref rightArm);
                return;
            }

            enter = Mathf.MoveTowards(enter, 1, dt * 2.6f);
            RepairTool tool = interaction.HeldTool;
            Vector3? contact = interaction.GripPosition;
            // Approach a screw from its nearest edge. Keep that hand until
            // disengagement so a spindle passing the centre cannot swap arms.
            if (tool is ScrewdriverTool screw && screw.IsTurning)
            {
                if (fastener != screw.Target)
                    side = view.WorldToViewportPoint(screw.transform.position).x < .5f ? -1 : 1;
            }
            // The torch handle runs down to the right. A left-hand grip lets
            // the forearm follow its normal without bending back at the wrist.
            else if (tool is WeldingTool) side = -1;
            else if (tool || contact.HasValue || !reaching && returning <= 0) side = 1;
            hand = side < 0 ? workLeft : workRight;
            Rest(side < 0 ? workRight : workLeft, -side);
            if (tool is not BrushTool || !tool.IsActive) brushStroke = false;
            if (tool) Hold(tool);
            else if (contact.HasValue)
            {
                Vector3 forward = view.transform.TransformDirection(-.72f,.54f,.69f);
                var rotation = Quaternion.LookRotation(forward, -view.transform.forward);
                Reach(contact.Value, rotation, .45f, 1);
            }
            else ReturnHand(dt);
            if (!(tool is ScrewdriverTool driver && driver.IsTurning))
            {
                fastener = null;
                roll = 0;
            }
        }

        struct CarryPose
        {
            public Pose contact;
            public float reach;
            public bool pinch;
        }

        void Swing(MasterGlove glove, bool isRight, FirstArrival arrival, ref CarryPose arm)
        {
            body.Hand(isRight, out Vector3 wrist, out Quaternion rotation, out Vector3 elbow);
            bool held = false;
            if (arrival && arrival.TryHandContact(isRight, out var contact, out var pinch))
            {
                arm.contact = contact;
                arm.pinch = pinch;
                held = true;
            }
            arm.reach = Mathf.MoveTowards(arm.reach, held ? 1 : 0, Time.deltaTime * 6f);
            float t = Mathf.SmoothStep(0, 1, arm.reach);
            float grip = arm.pinch ? .3f : .91f;
            if (t > 0)
            {
                Vector3 target = arm.contact.position - arm.contact.rotation * glove.GripPoint(grip, arm.pinch ? 1 : 0);
                wrist = Vector3.Lerp(wrist, target, t);
                rotation = Quaternion.Slerp(rotation, arm.contact.rotation, t);
                var p = view.WorldToViewportPoint(target);
                var edge = view.ViewportToWorldPoint(new Vector3(isRight ? 1.06f : -.06f, -.09f,
                    Mathf.Max(.16f, p.z * .75f)));
                elbow = Vector3.Lerp(elbow, edge, t);
            }
            glove.Root.SetPositionAndRotation(wrist, rotation);
            glove.Pose(Mathf.Lerp(.3f, grip, t), arm.pinch ? t : 0);
            glove.Sleeve(elbow);
        }

        void Rest(MasterGlove glove, int side)
        {
            // Keep the middle of the mat and the bottom toolbar accessible.
            float depth = .58f;
            float height = Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f) * depth;
            float dip = .23f * (1 - Mathf.SmoothStep(0,1,enter));
            Vector3 wrist = view.transform.TransformPoint(side * height * view.aspect * .73f,
                -height - .075f - dip + Mathf.Sin(Time.time * 1.8f + side) * .003f, depth);
            Quaternion pose = view.transform.rotation * Quaternion.LookRotation(
                new Vector3(-side * .45f,.72f,.58f), new Vector3(.13f*side,.65f,-.8f));
            glove.Root.SetPositionAndRotation(wrist, pose);
            glove.Pose(.21f, 0);
            glove.Sleeve(wrist + view.transform.TransformDirection(side*.08f,-.22f,-.22f));
        }

        void ReturnHand(float dt)
        {
            if (reaching)
            {
                release = new Pose(hand.Root.position,hand.Root.rotation);
                returning = 1;
                reaching = false;
            }
            Rest(hand,side);
            if (returning <= 0) return;
            returning = Mathf.MoveTowards(returning,0,dt*4.7f);
            float t = Mathf.SmoothStep(0,1,returning);
            Vector3 wrist = Vector3.Lerp(hand.Root.position,release.position,t)
                - view.transform.forward*(.07f*Mathf.Sin(t*Mathf.PI));
            hand.Root.SetPositionAndRotation(wrist,Quaternion.Slerp(hand.Root.rotation,release.rotation,t));
            hand.Pose(Mathf.Lerp(.21f,gripAmount,t*t),pinchAmount*t*t);
            SetElbow(wrist);
        }

        void Hold(RepairTool tool)
        {
            var t = tool.transform;
            var camera = view.transform;
            if (tool is TweezersTool)
            {
                Reach(t.position + t.right*.015f,Quaternion.LookRotation(-t.right, -t.forward),.3f,tool.IsActive ? 1 : .84f);
                return;
            }
            Vector3 grip = tool switch
            {
                BrushTool => new Vector3(0,.104f,.061f),
                SolderingTool => new Vector3(0,.133f,0),
                WeldingTool => new Vector3(0,.216f,0),
                _ => new Vector3(0,.226f,0)
            };
            Vector3 axis = tool is WeldingTool ? t.up : t.up*side;
            // The long axis of the grip goes across the palm. Choose a wrist
            // on the operator's side even when the handle points down the lens.
            Vector3 approach = tool is ScrewdriverTool
                ? camera.TransformDirection(-.95f*side,.63f,.52f)
                : camera.TransformDirection(-.72f*side,.80f,.65f);
            Vector3 along = Vector3.Cross(axis,-camera.forward);
            // Face the knuckles towards the viewer. The butt of a brush can
            // point towards the bench edge, unlike the driver on its spindle.
            if (tool is BrushTool && tool.IsActive)
            {
                if (!brushStroke) reverseBrush = Vector3.Dot(along,approach)<-.08f;
                brushStroke = true;
                if (reverseBrush) { axis = -axis; along = -along; }
            }
            Vector3 forward = Vector3.ProjectOnPlane(approach, axis) + along*.68f;
            if (forward.sqrMagnitude < .01f) forward = Vector3.Cross(axis,camera.right);
            var pose = Quaternion.LookRotation(forward,Vector3.Cross(forward,axis));
            float squeeze = tool is BrushTool ? .92f : .84f;
            if (tool is ScrewdriverTool driver && driver.IsTurning)
            {
                float angle = driver.Target.ThreadAngle;
                if (fastener != driver.Target)
                {
                    fastener = driver.Target;
                    turn = angle;
                    roll = 0;
                }
                // A power stroke and a short slip back on the handle. No
                // accumulated winding, and the wrist stops when the screw stops.
                float delta = angle - turn;
                turn = angle;
                roll += delta;
                float arc = Mathf.Sin(roll * Mathf.Deg2Rad);
                float give = Mathf.Max(0,-Mathf.Cos(roll*Mathf.Deg2Rad));
                pose = Quaternion.AngleAxis(arc * 21f, t.up) * pose;
                squeeze -= .22f * give;
            }
            Reach(t.TransformPoint(grip), pose, squeeze, 0);
        }

        void Reach(Vector3 point, Quaternion rotation, float grip, float pinch)
        {
            reaching = true;
            gripAmount = grip;
            pinchAmount = pinch;
            var wrist = point - rotation * hand.GripPoint(grip, pinch);
            hand.Root.SetPositionAndRotation(wrist,rotation);
            hand.Pose(grip,pinch);
            SetElbow(wrist);
        }

        void SetElbow(Vector3 wrist)
        {
            // A bench may be viewed from much further than anatomical reach.
            // Terminate the visible sleeve past the lower edge of the frame.
            var p = view.WorldToViewportPoint(wrist);
            // On a transverse pass of the brush the wrist points up the mat.
            // Let the elbow follow it partway in, keeping the wrist relaxed.
            float spread = brushStroke
                ? Mathf.Lerp(.33f,.14f,Mathf.Clamp01(Vector3.Dot(hand.Root.forward,view.transform.up)))
                : .33f;
            float offset = Mathf.Clamp((p.x-.5f)*side+spread, .03f, .60f);
            Vector3 edge = view.ViewportToWorldPoint(new Vector3(
                .5f + offset*side, -.08f, Mathf.Max(.16f, p.z*.78f)));
            hand.Sleeve(edge);
        }

        void OnDisable()
        {
            if (walking) walking.gameObject.SetActive(false);
            if (working) working.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            body?.Dispose();
            left?.Dispose();
            right?.Dispose();
            workRight?.Dispose();
            workLeft?.Dispose();
            wardrobe?.Dispose();
            if (walking) Destroy(walking.gameObject);
            if (working) Destroy(working.gameObject);
        }
    }
}
