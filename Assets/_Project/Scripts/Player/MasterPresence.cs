using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    // Visual follower only. The original camera, ray hits, tools and repair
    // state remain authoritative, even during a regrip or an interrupted stroke.
    [DisallowMultipleComponent, DefaultExecutionOrder(120)]
    public sealed partial class MasterPresence : MonoBehaviour
    {
        InteractionController interaction;
        PlayerController player;
        CharacterController capsule;
        Camera view;
        Vector3 eye;
        MasterWardrobe wardrobe;
        MasterBody body;
        Transform walking, working;
        MasterGlove left, right, workLeft, workRight, hand;
        CarryPose leftArm, rightArm;
        WorkMotion leftMotion, rightMotion;
        RepairTool held;
        int side = 1;
        float enter, turn, roll, pressure, lastStep, benchIdle;
        const float RestDepth = .58f;
        Transform chest;
        Vector3 weight, weightVelocity;
        Transform supportBench;
        float supportHeight;
        float support;
        ScrewFastener fastener;
        readonly List<MeshRenderer> movingParts = new();
        readonly List<MeshRenderer> concealed = new();
        readonly List<Material> finishes = new();

        void Awake()
        {
            interaction = GetComponent<InteractionController>();
            player = GetComponent<PlayerController>();
            capsule = GetComponent<CharacterController>();
            view = player.View;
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
            hand = workRight = new MasterGlove(working, true, wardrobe, pattern:right);
            workLeft = new MasterGlove(working, false, wardrobe, pattern:left);
            chest = new GameObject("Workbench · chest").transform;
            chest.SetParent(working,false);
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
            RestoreTool();
            if (!view) return;
            float dt = Time.deltaTime;
            bool atBench = interaction && interaction.isActiveAndEnabled && interaction.IsAtWorkbench;
            if (!atBench) ReleaseView(dt);
            // Finish seating the tool while the eye retreats from the workbench.
            if (!atBench && player.IsReturning && working.gameObject.activeSelf)
            {
                held = null;
                ClearAssistance();
                UpdateSupport(dt);
                enter = Mathf.MoveTowards(enter,0,dt*5);
                Rest(workLeft,-1);
                Rest(workRight,1);
                PoseTorso();
                return;
            }
            // The same camera is also borrowed for arrival, service and departure.
            // Hide the walking rig as soon as it leaves eye level.
            var arrival = interaction && interaction.Session ? interaction.Session.Arrival : null;
            bool atEye = !atBench && !(arrival && arrival.InPrelude)
                && (view.transform.localPosition - eye).sqrMagnitude < .0036f;
            if (atBench && !working.gameObject.activeSelf)
                lastStep = walking.gameObject.activeSelf ? body.StepSwing : 0;
            if (atEye && !walking.gameObject.activeSelf) body.ResumeStance();
            if (walking.gameObject.activeSelf != atEye) walking.gameObject.SetActive(atEye);
            if (working.gameObject.activeSelf != atBench) working.gameObject.SetActive(atBench);
            if (!atBench)
            {
                ClearAssistance();
                enter = roll = pressure = benchIdle = lastStep = 0;
                support = 0;
                supportBench = null;
                weight = weightVelocity = Vector3.zero;
                leftMotion = rightMotion = default;
                held = null;
                fastener = null;
                if (!atEye) return;
                body.Tick(dt, Mathf.DeltaAngle(0,view.transform.localEulerAngles.x));
                if (arrival && body.Footfall > 0 && capsule && capsule.isGrounded)
                    arrival.LandInWorkshop(body.Footfall);
                Swing(left, false, arrival, ref leftArm);
                Swing(right, true, arrival, ref rightArm);
                return;
            }

            enter = Mathf.MoveTowards(enter, 1, dt * 2.6f);
            if (enter == 1) lastStep = 0;
            RepairTool tool = interaction.HeldTool;
            Vector3? contact = interaction.GripPosition;
            if (!tool && !contact.HasValue && !leftMotion.tool && !rightMotion.tool) benchIdle += dt;
            // A click can move the logical tip across the bench immediately.
            // Choose at the parked handle. Reversing a return keeps its owner.
            if (!tool) side = 1;
            else if (tool != held)
                side = leftMotion.tool == tool ? -1 : rightMotion.tool == tool ? 1 : NearestHand(tool);
            if (held != tool) pressure = 0;
            held = tool;
            hand = side < 0 ? workLeft : workRight;
            UpdateSupport(dt);
            bool paired = PlanAssistance(contact,dt);
            Rest(side < 0 ? workRight : workLeft, -side);
            if (tool) Hold(tool);
            else if (!paired && contact.HasValue)
            {
                Vector3 forward = view.transform.TransformDirection(-.72f,.54f,.69f);
                var rotation = Quaternion.LookRotation(forward, -view.transform.forward);
                Reach(contact.Value, rotation, .45f, 1);
                if (!rightMotion.tool) rightMotion.tip = contact.Value;
            }
            else Rest(hand, side);
            PoseTorso(contact);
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
            float loose = body.Hand(isRight, out Vector3 wrist, out Quaternion rotation,
                out Vector3 elbow, out Vector3 shoulder);
            bool held = false;
            if (arrival && arrival.TryHandContact(isRight, out var contact, out var pinch))
            {
                arm.contact = contact;
                arm.pinch = pinch;
                held = true;
            }
            arm.reach = Mathf.MoveTowards(arm.reach, held ? 1 : 0, Time.deltaTime * 6f);
            float t = Mathf.SmoothStep(0, 1, arm.reach);
            // The key bow in the left hand is 8 mm thick. The lease and
            // photograph in the right are only 5 mm, so close a little more.
            float grip = arm.pinch ? .3f : .91f;
            float closure = arm.pinch ? (isRight ? 1f : .9f) : 0;
            if (t > 0)
            {
                Vector3 socket = glove.GripPoint(grip,closure);
                if (arm.pinch && !isRight) socket.y -= .002f;
                Vector3 target = arm.contact.position - arm.contact.rotation * socket;
                wrist = Vector3.Lerp(wrist, target, t);
                rotation = Quaternion.Slerp(rotation, arm.contact.rotation, t);
                var p = view.WorldToViewportPoint(target);
                var edge = view.ViewportToWorldPoint(new Vector3(isRight ? 1.06f : -.06f, -.09f,
                    Mathf.Max(.16f, p.z * .75f)));
                if (arm.pinch)
                {
                    // When reading up close the wrist may already lie outside
                    // that edge. Continue outwards instead of folding back in.
                    Vector3 outward = arm.contact.rotation * Vector3.back;
                    edge = target + .33f*Vector3.RotateTowards(outward,(edge-target).normalized,
                        23f*Mathf.Deg2Rad,0);
                }
                elbow = Vector3.Lerp(elbow, edge, t);
            }
            glove.Root.SetPositionAndRotation(wrist, rotation);
            glove.Handle(!arm.pinch && t > .97f ? .0165f : 0);
            glove.Pose(Mathf.Lerp(loose, grip, t), closure*t);
            var fore = (elbow - glove.SleeveOrigin).normalized;
            var upper = (shoulder - elbow).normalized;
            if (t > 0)
                upper = Vector3.RotateTowards(fore,upper,94*Mathf.Deg2Rad,0);
            glove.Bend(fore,upper);
        }

        // One arm can put down the brush as the other picks up the tweezers.
        struct WorkMotion
        {
            public bool ready, reaching;
            public RepairTool tool;
            public Pose from;
            public Vector3 forearmAxis, upperAxis;
            public int firstPart, endPart;
            public Vector3 tip;
            public float phase, fromGrip, fromPinch, grip, pinch;
            public Transfer transfer;
            public ArmDynamics dynamics;
            public AssistMotion assist;
            public Vector3 sleeveDeflection;
        }

        // Plant while the torch leaves its socket. Crossing a gap in the
        // seam or immediately resuming a stroke must not lift the palm.
        void UpdateSupport(float dt)
        {
            var move = rightMotion.transfer;
            bool plant = held is WeldingTool torch && torch.Target && torch.Target.IsShoulder
                && rightMotion.tool == torch && move.approach >= .6f && !leftMotion.tool;
            if (plant && !supportBench)
            {
                supportBench = held.GetComponentInParent<Workbench>()?.transform;
                var mat = supportBench ? supportBench.Find("ServiceMat") : null;
                supportHeight = mat ? supportBench.InverseTransformPoint(mat.TransformPoint(0,.5f,0)).y : 1.101f;
            }
            bool pause = !held && support == 1 && rightMotion.tool is WeldingTool && move.travel > .65f;
            if (!supportBench || (held && side < 0)) support = 0;
            else support = Mathf.MoveTowards(support, plant || pause ? 1 : 0,
                dt / (player.IsReturning ? .16f : plant ? .41f : .34f));
            if (support == 0) supportBench = null;
        }

        void Rest(MasterGlove glove, int side)
        {
            // Keep the middle of the mat and the bottom toolbar accessible.
            float depth = RestDepth;
            float height = Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f) * depth;
            // Carry the last counter-swing into the rise from below the
            // frame. The grip, camera and tool timing remain independent.
            float approach = enter + side*lastStep*.45f*enter*(1-enter);
            float dip = .23f * (1 - Mathf.SmoothStep(0,1,approach));
            float breath = Mathf.Sin(Time.time * 1.81f + side*.36f);
            float shift = Mathf.Sin(Time.time * 1.19f + side*1.5f);
            // As the chest turns, bring the free palm forward to take weight
            // at the near edge. Keep its fingers clear of the active hand.
            float brace = weight.y;
            float relaxed = (1-brace) * (1-support);
            float rest = side * MasterBody.RestWeight(benchIdle) * relaxed;
            Vector3 wrist = view.transform.TransformPoint(
                side * height * view.aspect * (.73f + rest*.022f) + weight.x*.43f,
                -height - .075f - dip + breath*.003f - rest*.013f + brace*.032f,
                depth + shift*.002f + brace*.088f - rest*.007f);
            Quaternion pose = view.transform.rotation * Quaternion.LookRotation(
                new Vector3(-side * .45f + shift*.018f + weight.x,.72f+brace*.12f,.58f-brace*.28f),
                new Vector3((.13f + rest*.09f)*side + breath*.026f,.65f,-.8f));
            if (side < 0 && support > 0)
            {
                // Bare oak beside the drive tester. The normal passes through
                // both heels of the glove and all five pads in the Brace pose.
                var supportPoint = supportBench.TransformPoint(-1.194f,supportHeight+.0315f,-.267f);
                var palmDown = supportBench.rotation * Quaternion.Euler(0,10,0)
                    * Quaternion.FromToRotation(new Vector3(.13f,1,-.063f),Vector3.up);
                // Arrive heel first. Let the last few millimetres of travel
                // settle under load, then roll off in reverse on withdrawal.
                float u = Ease(0,.84f,support);
                float open = 1-Ease(.70f,1,support);
                palmDown = Quaternion.AngleAxis(-6*open,palmDown*Vector3.right)*palmDown;
                wrist = Vector3.Lerp(wrist,supportPoint,u)
                    + supportBench.TransformDirection(-.085f,.095f,0)*(4*u*(1-u))
                    + supportBench.up*(.008f*open*u);
                pose = Quaternion.Slerp(pose,palmDown,Ease(.02f,.80f,support));
            }
            var restPose = new Pose(wrist,pose);
            ref WorkMotion arm = ref (side < 0 ? ref leftMotion : ref rightMotion);
            float flat = side < 0 ? Ease(.41f,1,support) : 0;
            ApplyAssistance(ref arm,side,ref restPose,ref flat,out float edge);
            float curl = .22f + .014f*shift - .125f*brace - .085f*relaxed - .028f*rest;
            Present(glove,side,false,restPose,curl,0,0,flat,edge);
        }

        void Hold(RepairTool tool)
        {
            var t = tool.transform;
            // The visual load follows actual contact. Crossing a gap while
            // dragging a tool releases pressure without letting go of it.
            float load = tool switch
            {
                BrushTool brush => brush.ContactPressure,
                SolderingTool iron => iron.IsHeating ? 1 : iron.HasContact ? .55f : 0,
                WeldingTool torch => torch.Contact ? 1 : 0,
                _ => tool.IsActive ? 1 : 0
            };
            pressure = Mathf.MoveTowards(pressure, load, Time.deltaTime*14f);
            if (tool is ScrewdriverTool driver)
            {
                HoldDriver(driver);
                return;
            }
            if (tool is TweezersTool)
            {
                // Pivot around the line between the finger pads, lifting the
                // knuckles over the second wheel without moving either tip.
                Vector3 lift = Vector3.ProjectOnPlane(view.transform.forward,t.forward).normalized;
                Vector3 forward = Vector3.RotateTowards(-t.right,lift,5f*Mathf.Deg2Rad,0);
                Reach(t.TransformPoint(GripCentre(tool)), Quaternion.LookRotation(forward,-t.forward),
                    0, 1);
                return;
            }
            Vector3 axis = t.up;
            Vector3 approach;
            float squeeze, radius;
            var camera = view.transform;
            if (tool is SolderingTool)
            {
                // Mirror the grip as well as the wrist. The left index
                // steers at the ribbed end, clear of the heater.
                axis *= side;
                radius = .021f;
                squeeze = .965f + .028f*pressure;
                approach = camera.TransformDirection(-side*.92f,.62f,.48f);
            }
            else if (tool is WeldingTool)
            {
                axis *= side;
                radius = .0235f;
                squeeze = .956f + .044f*pressure;
                // Roll with the barrel. A camera-fixed approach becomes
                // almost parallel to it when sweeping across the outer eye.
                approach = t.right - .71f*t.forward;
            }
            else
            {
                radius = .020f;
                squeeze = .923f;
                // Keep the thumb towards the ferrule. Let the handle lie
                // across the metacarpals as the elbow follows a broad pass.
                axis *= side;
                float across = camera.InverseTransformPoint(t.TransformPoint(GripCentre(tool))).x;
                approach = camera.TransformDirection(Mathf.Clamp(across-side*.24f,-.54f,.54f),.47f,.09f);
            }
            Reach(t.TransformPoint(GripCentre(tool)), Wrap(axis, approach) * PalmAngle(tool,side), squeeze, 0, radius);
        }

        static bool Guided(RepairTool tool) => tool is WeldingTool or SolderingTool or ScrewdriverTool or BrushTool;

        static Quaternion PalmAngle(RepairTool tool, int side) => Guided(tool)
            ? Quaternion.Euler(0,-side*MasterGlove.GuideAngle,0) : Quaternion.identity;

        Quaternion Wrap(Vector3 axis, Vector3 approach)
        {
            // Match the handle exactly to local X, even on a tilted surface.
            Vector3 forward = Vector3.ProjectOnPlane(approach,axis);
            if (forward.sqrMagnitude < .01f) forward = Vector3.Cross(axis,view.transform.forward);
            return Quaternion.LookRotation(forward, Vector3.Cross(forward,axis));
        }

        void HoldDriver(ScrewdriverTool driver)
        {
            var t = driver.transform;
            var camera = view.transform;
            // Press the heel against the wide end, with the index leading
            // down the narrower part of the handle toward the blade.
            var pose = Wrap(side*t.up, camera.TransformDirection(-side*1.14f, .56f, .38f))
                * PalmAngle(driver,side);
            float squeeze = .96f;
            if (driver.IsTurning)
            {
                float angle = driver.Target.ThreadAngle;
                if (fastener != driver.Target)
                {
                    fastener = driver.Target;
                    turn = angle;
                    roll = 0;
                }
                // Follow the thread, not a clock. The hand unwinds more quickly
                // than it pushes. Its fingers soften on the return stroke.
                float delta = angle - turn;
                turn = angle;
                roll = Mathf.DeltaAngle(0,roll + delta);
                float radians = roll * Mathf.Deg2Rad;
                float arc = Mathf.Sin(radians)*(20f-6f*Mathf.Cos(radians));
                float give = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,-.96f,Mathf.Cos(radians)));
                pose = Quaternion.AngleAxis(arc, t.up) * pose;
                squeeze += pressure*(.02f + driver.Target.Tightness*.014f - .104f*give);
            }
            Reach(t.TransformPoint(GripCentre(driver)), pose, squeeze, 0, .0275f);
        }

        void Reach(Vector3 point, Quaternion rotation, float grip, float pinch, float radius = 0)
        {
            var wrist = point - rotation * hand.GripPoint(grip, pinch);
            Present(hand, side, true, new Pose(wrist,rotation), grip, pinch, radius);
        }

        void Present(MasterGlove glove, int side, bool reaching, Pose pose, float grip, float pinch, float radius,
            float flat = 0, float edge = 0)
        {
            ref WorkMotion arm = ref (side < 0 ? ref leftMotion : ref rightMotion);
            if (reaching) arm.assist = default;
            arm.firstPart = displayed;
            bool carrying = TransferTool(glove, side, ref arm, reaching,
                ref pose, ref grip, ref pinch, ref radius);
            arm.endPart = displayed;
            if (carrying)
            {
                arm.reaching = true;
                arm.phase = 1;
            }
            else if (!arm.ready || arm.reaching != reaching)
            {
                arm.phase = arm.ready ? 0 : 1;
                arm.from = new Pose(glove.Root.position, glove.Root.rotation);
                arm.fromGrip = arm.grip;
                arm.fromPinch = arm.pinch;
                arm.reaching = reaching;
            }
            // Open before withdrawing, orient before closing. Only blend the
            // transfer. Once closed, the contact follows the actual tool 1:1.
            arm.phase = Mathf.MoveTowards(arm.phase, 1, Time.deltaTime*(reaching ? 10f : 5.1f));
            if (arm.phase < 1)
            {
                float path = Mathf.SmoothStep(0,1,arm.phase);
                float curl = Mathf.SmoothStep(0,1,reaching ? (arm.phase-.27f)/.73f : arm.phase*1.55f);
                Vector3 arc = view.transform.TransformDirection(.024f*side,.015f,-.065f);
                pose.position = Vector3.Lerp(arm.from.position,pose.position,path) + arc*Mathf.Sin(path*Mathf.PI);
                pose.rotation = Quaternion.Slerp(arm.from.rotation,pose.rotation,
                    Mathf.SmoothStep(0,1,reaching ? arm.phase*1.18f : arm.phase));
                grip = Mathf.Lerp(arm.fromGrip,grip,curl);
                pinch = Mathf.Lerp(arm.fromPinch,pinch,curl);
                radius = 0;
            }
            glove.Root.SetPositionAndRotation(pose.position,pose.rotation);
            glove.Handle(radius,Guided(arm.tool));
            if (carrying && arm.tool && arm.transfer.approach > MasterGlove.FirstCurl)
                glove.PoseTool(arm.tool,arm.transfer.approach,arm.transfer.travel,grip,pinch,
                    arm.tool == held ? pressure : 0);
            else
                glove.PoseSupported(grip,pinch,flat,edge,arm.assist.panel);
            arm.grip = grip;
            arm.pinch = pinch;
            arm.ready = true;
        }

        // Project the two hands onto a shared plane for the weight shift.
        // The joint solver below uses each wrist at its actual depth.
        void PoseTorso(Vector3? contact = null)
        {
            var eye = view.transform;
            Vector3 Palm(MasterGlove glove)
            {
                var p = eye.InverseTransformPoint(glove.Root.position);
                float depth = .665f + .055f * Mathf.Clamp01(p.z-RestDepth);
                return p * (depth / Mathf.Max(.18f,p.z));
            }
            var left = Palm(workLeft);
            var right = Palm(workRight);
            // Start the weight shift before the fingers close. During the
            // lift unwind toward the workpiece, then follow the actual wrist.
            Vector3 Load(WorkMotion arm, Vector3 wrist, int sign)
            {
                if (!arm.tool) return Vector3.zero;
                var m = arm.transfer;
                float engage = Ease(0,.65f,m.approach);
                var dock = eye.InverseTransformPoint(arm.tool.Dock.position);
                var ready = dock * (.72f/Mathf.Max(.18f,dock.z));
                var aim = Vector3.Lerp(ready,wrist,Ease(.04f,.84f,m.travel));
                float lateral = Mathf.Clamp(aim.x-sign*Mathf.Lerp(.065f,.17f,m.travel),-.50f,.50f);
                float reach = Mathf.Clamp01(.44f + .53f*aim.y + .9f*Mathf.Abs(lateral));
                return new Vector3(lateral*.47f,reach,sign*reach)*engage;
            }
            var target = Load(leftMotion,left,-1) + Load(rightMotion,right,1);
            if (!held && contact.HasValue && !rightMotion.tool && !leftMotion.tool)
            {
                // Reach over the rim to a distant loose part. A nearby part
                // can be handled from the resting stance.
                var grip = eye.InverseTransformPoint(contact.Value);
                var aim = grip * (.72f / Mathf.Max(.18f,grip.z));
                float far = Ease(-.13f,.18f,aim.y + .36f*Mathf.Abs(aim.x));
                target = new Vector3(Mathf.Clamp(aim.x-.08f,-.5f,.5f)*.42f,.75f,.75f)*far;
            }
            target.y = Mathf.Min(1,target.y);
            weight = Vector3.SmoothDamp(weight,target,ref weightVelocity,.117f,Mathf.Infinity,Time.deltaTime);
            float rim = .65f*Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad);
            // Lean about the waist, slide sideways and lead with the working
            // shoulder. This bone drives both elbows and the supporting hand.
            float lean = Ease(.48f,1,support);
            var pivot = new Vector3(weight.x*.55f-.09f*lean,-rim-.248f+.05f*lean,1.10f);
            var tilt = Quaternion.Euler(17*weight.y+10*lean,-weight.x*56+7*lean,12*weight.z+5*lean);
            var centre = pivot + tilt * new Vector3(0,.078f,-.45f);
            chest.SetPositionAndRotation(eye.TransformPoint(centre),eye.rotation*tilt);
            if (interaction && interaction.isActiveAndEnabled && interaction.IsAtWorkbench)
                FollowChest(centre.x,lean,contact);
            Bend(workLeft,-1,lean);
            Bend(workRight,1,lean);
        }

        // All axes are unit directions. A small hinge correction can be
        // less than a quarter degree at high frame rates. Apply that step
        // explicitly so it cannot round back to the old direction.
        static Vector3 TurnJoint(Vector3 from, Vector3 to, float radians, float planted)
        {
            float angle = Mathf.Atan2(Vector3.Cross(from,to).magnitude,Vector3.Dot(from,to));
            if (angle <= radians || planted >= 1) return to;
            float t = Mathf.Lerp(radians/angle,1,planted);
            return angle < .01f ? Vector3.Lerp(from,to,t).normalized : Vector3.Slerp(from,to,t);
        }

        // Work from the actual cuff. Aiming an arm drawn on a different
        // depth plane makes the elbow chase the hand after contact.
        void Bend(MasterGlove glove, int sign, float lean)
        {
            var eye = view.transform;
            ref WorkMotion arm = ref (sign > 0 ? ref rightMotion : ref leftMotion);
            var cuff = eye.InverseTransformPoint(glove.SleeveOrigin);
            var torso = eye.InverseTransformPoint(chest.position);
            var palm = Quaternion.Inverse(eye.rotation)*glove.Root.rotation;
            var neutral = palm * Vector3.back;
            float travel = arm.tool ? arm.transfer.travel : 0;
            float brace = sign > 0 ? lean*Ease(.34f,.92f,travel) : 0;
            float plant = sign < 0 ? Ease(.30f,.82f,support) : 0;
            float lane = sign*.235f + .15f*torso.x;
            // Advance the working shoulder on the way across the mat.
            // The ulna runs outwards from the wrist, the elbow hangs low.
            // Turn into the stroke as the tool clears the stand. The
            // shoulder should arrive with the hand, not swing across later.
            float lead = Ease(.22f,.66f,travel)*(1-Ease(.66f,1,travel));
            float across = cuff.x;
            if (lead > 0 && arm.tool)
            {
                var work = arm.transfer.work;
                float target = eye.InverseTransformPoint(work.position+work.rotation*arm.transfer.centre).x;
                across = Mathf.Lerp(across,target,.68f*lead);
            }
            float crossing = Ease(.30f,-.18f,sign*across);
            var hanging = new Vector3(sign*.145f + .78f*Mathf.Clamp(lane-across,-.36f,.36f),-.45f,-.10f);
            var fore = Vector3.Slerp(neutral,hanging.normalized,.78f);
            // Fold on the way back to the socket even if the wider view
            // still shows the wrist high in frame. Framing is handled in
            // FrameArm and must not determine how far the elbow opens.
            float extend = Ease(.03f,.89f,travel);
            float flex = Mathf.Lerp(72,36,extend);
            var inward = new Vector3(-sign*(1-crossing),-.45f+.33f*extend,-.20f-crossing-.45f*extend);

            // Intersect spheres centred at the wrist and shoulder. During
            // a sweep the shoulder stays over the chest, the elbow folds
            // as the handle moves closer. Beyond reach, advance the girdle
            // by the missing distance, preserving a small bend.
            float reach = arm.tool ? Ease(.48f,.94f,travel) : arm.reaching ? arm.phase : arm.assist.amount;
            if (reach > 0)
            {
                var socket = new Vector3(lane,torso.y-.23f,torso.z+.21f+Mathf.Max(0,cuff.z-1.25f));
                var leaned = new Vector3(.213f+.10f*torso.x,torso.y-.04f,torso.z-.45f);
                var line = cuff-Vector3.Lerp(socket,leaned,brace);
                if (arm.tool is BrushTool) line = ArmDynamics.BrushReach(line);
                var axis = line.sqrMagnitude > .0001f ? line.normalized : -fore;
                var hint = Vector3.Slerp(-inward.normalized,new Vector3(.50f,-.60f,.20f).normalized,brace);
                var pole = Vector3.ProjectOnPlane(hint,axis);
                if (pole.sqrMagnitude < .001f) pole = Vector3.ProjectOnPlane(fore,axis);
                pole.Normalize();
                float bracedSpan = Mathf.Lerp(.523f,.614f,Ease(.42f,.98f,travel));
                float span = Mathf.Lerp(Mathf.Clamp(line.magnitude,.475f,.605f),.591f,lead);
                span = Mathf.Lerp(span,bracedSpan,brace);
                const float a = MasterGlove.Forearm, b = MasterGlove.UpperArm;
                float along = (span*span+a*a-b*b)/(2*span);
                var lower = -axis*along + pole*Mathf.Sqrt(a*a-along*along);
                fore = Vector3.Slerp(fore,lower/a,reach);
                inward = Vector3.Slerp(inward.normalized,-pole,reach);
                flex = Mathf.Lerp(flex,Vector3.Angle(lower,-axis*span-lower),reach);
                if (arm.tool is TweezersTool)
                {
                    // Keep the elbow on the operator's side of the spindle.
                    // Take up the last few centimetres by opening the hinge
                    // instead of swinging the sleeve across the chest.
                    float tuck = Mathf.Clamp(lane-cuff.x,-.26f,.26f);
                    var rest = new Vector3(sign*.49f+.84f*tuck,-.78f,-.42f).normalized;
                    fore = Vector3.Slerp(fore,rest,reach);
                    inward = Vector3.Slerp(inward,new Vector3(-sign*.86f,-.30f,-.40f).normalized,reach);
                    flex = Mathf.Lerp(flex,Mathf.Lerp(56,39,Ease(-.25f,.13f,cuff.y)),reach);
                }
            }
            else if (plant > 0)
            {
                var outward = supportBench.TransformDirection(.014f,.183f,-.255f).normalized;
                fore = Vector3.Slerp(fore,eye.InverseTransformDirection(outward),plant);
                var back = supportBench.TransformDirection(.72f+.54f*weight.x,.38f,-.85f).normalized;
                var load = eye.InverseTransformDirection(back);
                inward = Vector3.Slerp(inward.normalized,load,plant);
                flex = Mathf.Lerp(flex,Vector3.Angle(fore,load),plant);
            }

            if (arm.assist.amount > 0)
            {
                // Carry the elbow below a planted palm. Following a wide
                // finger splay with the entire arm would swing the shoulder
                // into frame and obscure the opposite hand's work.
                var low = new Vector3(sign*.15f+Mathf.Clamp(lane-cuff.x,-.35f,.35f),-.95f,-.29f);
                if (held is ScrewdriverTool) low.x = sign*.52f;
                fore = Vector3.Slerp(fore,low.normalized,arm.assist.amount);
                inward = Vector3.Slerp(inward,new Vector3(-sign*.12f,-.9f,-.69f).normalized,arm.assist.amount);
            }
            arm.dynamics.Apply(arm.tool, cuff, travel, Time.deltaTime, ref fore, ref inward, ref flex);
            ClearSleeve(glove.SleeveOrigin,arm,travel,ref fore);
            // Radial/ulnar deviation has less play than wrist flexion.
            // Limit the two together in the moving palm frame. Follow
            // directions, never interpolate a joint's position or length.
            Vector3 LimitWrist(Vector3 direction)
            {
                var v = Quaternion.Inverse(palm)*direction;
                var tangent = new Vector2(v.x,v.y).normalized;
                float angle = 1f/Mathf.Sqrt(tangent.x*tangent.x/(16*16)+tangent.y*tangent.y/(23*23)+1e-8f);
                return Vector3.RotateTowards(neutral,direction,Mathf.Min(angle,23)*Mathf.Deg2Rad,0);
            }
            float step = 390*Mathf.Deg2Rad*Time.deltaTime;
            fore = LimitWrist(fore);
            if (arm.tool || arm.reaching || arm.assist.amount > 0 || plant > 0)
            {
                var direction = eye.TransformDirection(fore);
                ClearBench(glove.SleeveOrigin, ref arm, ref direction);
                fore = LimitWrist(eye.InverseTransformDirection(direction));
            }
            else arm.sleeveDeflection = Vector3.zero;
            if (arm.forearmAxis.sqrMagnitude > .5f)
                fore = LimitWrist(TurnJoint(arm.forearmAxis,fore,step,plant));
            // The elbow has a single hinge. Transport its bending plane as
            // the radius turns instead of copying the wrist's roll to the humerus.
            var poleDirection = Vector3.ProjectOnPlane(inward,fore);
            if (arm.forearmAxis.sqrMagnitude > .5f)
            {
                var previous = Quaternion.FromToRotation(arm.forearmAxis,fore)*arm.upperAxis;
                var carried = Vector3.ProjectOnPlane(previous,fore).normalized;
                if (carried.sqrMagnitude < .5f) carried = palm*Vector3.up;
                var target = poleDirection.sqrMagnitude < .0064f ? carried : poleDirection.normalized;
                var spin = Vector3.SignedAngle(carried,target,fore);
                float limit = Mathf.Lerp(450*Time.deltaTime,180,plant);
                poleDirection = Quaternion.AngleAxis(Mathf.Clamp(spin,-limit,limit),fore)*carried;
                float last = Vector3.Angle(arm.forearmAxis,arm.upperAxis);
                flex = Mathf.MoveTowards(last,flex,Mathf.Lerp(245*Time.deltaTime,180,plant));
            }
            flex = Mathf.Clamp(flex,18,94)*Mathf.Deg2Rad;
            if (poleDirection.sqrMagnitude < .0001f)
                poleDirection = Vector3.ProjectOnPlane(palm*Vector3.up,fore);
            var upper = fore*Mathf.Cos(flex) + poleDirection.normalized*Mathf.Sin(flex);
            if (arm.upperAxis.sqrMagnitude > .5f)
            {
                // Account for both hinge swing and shoulder rotation in
                // one angular budget, also on a sudden reversal of the tip.
                upper = TurnJoint(arm.upperAxis,upper,step,plant);
            }
            arm.forearmAxis = fore;
            arm.upperAxis = upper;
            glove.Bend(eye.TransformDirection(fore),eye.TransformDirection(upper));
        }

        void ClearSleeve(Vector3 cuff, WorkMotion arm, float travel, ref Vector3 fore)
        {
            // Test the wide rolled hem and the elbow, not just the wrist.
            // Rotate around the grip before applying anatomical and speed limits.
            void Raise(Vector3 normal, float gap, float weight, ref Vector3 axis)
            {
                var outward = view.transform.InverseTransformDirection(normal);
                float hem = (.071f-gap)/.105f;
                float elbow = (.079f-gap)/MasterGlove.Forearm;
                float current = Vector3.Dot(outward,axis);
                float need = Mathf.Min(.62f,Mathf.Max(hem,elbow));
                if (need <= current) return;
                var tangent = Vector3.ProjectOnPlane(axis,outward).normalized;
                var target = tangent*Mathf.Sqrt(1-need*need) + outward*need;
                axis = Vector3.Slerp(axis,target,weight);
            }
            var brace = arm.assist;
            if (brace.amount > 0 && !brace.edge)
            {
                Raise(brace.normal,Vector3.Dot(cuff-brace.contact,brace.normal),
                    Ease(.42f,.91f,brace.amount),ref fore);
                return;
            }
            if (!arm.tool || travel < .5f || !interaction.Robot) return;
            var cover = interaction.Robot.Cover;
            if (!cover || !cover.IsInstalled) return;
            var frame = cover.transform;
            var p = frame.InverseTransformPoint(cuff);
            var along = frame.InverseTransformDirection(view.transform.TransformDirection(fore));
            bool mira = interaction.Robot.IsMira;
            var half = mira ? new Vector2(.26f,.22f) : new Vector2(.4f,.31f);
            var reach = (Vector2)(p+along*.18f);
            // Allow room for the heads above the enamel. Do not carry the
            // height of the panel out beyond its edges and into the rack.
            float edge = Mathf.Max(Mathf.Abs(reach.x)-half.x,Mathf.Abs(reach.y)-half.y);
            if (edge < .145f)
                Raise(-frame.forward,-p.z-(mira ? .042f : .072f),
                    Ease(.5f,.85f,travel)*Ease(.145f,.045f,edge),ref fore);
        }

        // Pool visual-only copies of the rendered parts. A one-shot draw
        // command can be consumed by a preview camera before the Game view.
        // These share the tool meshes and finishes, including the detail
        // meshes of jaws and bristles. Physics stays with the original.
        readonly List<(MeshRenderer renderer, MeshFilter filter)> travellingParts = new();
        MaterialPropertyBlock properties;
        int displayed;

        void CarryTool(RepairTool tool, Pose travelling)
            => CarryMeshes(tool.transform,travelling,tool is WeldingTool);

        void CarryMeshes(Transform source, Pose travelling, bool torch = false)
        {
            var rotation = travelling.rotation * Quaternion.Inverse(source.rotation);
            source.GetComponentsInChildren(false,movingParts);
            foreach (var part in movingParts)
            {
                if (!part.enabled || part.forceRenderingOff || !part.TryGetComponent<MeshFilter>(out var filter)
                    || !filter.sharedMesh) continue;
                concealed.Add(part);
                part.forceRenderingOff = true;
                if (torch && part.name == "Spatter") continue;
                if (displayed == travellingParts.Count)
                {
                    var proxy = new GameObject("Tool in transit");
                    proxy.transform.SetParent(working,false);
                    travellingParts.Add((proxy.AddComponent<MeshRenderer>(),proxy.AddComponent<MeshFilter>()));
                }
                var (copy, geometry) = travellingParts[displayed++];
                var t = part.transform;
                copy.transform.SetPositionAndRotation(travelling.position + rotation * (t.position-source.position),
                    rotation*t.rotation);
                copy.transform.localScale = t.lossyScale;
                geometry.sharedMesh = filter.sharedMesh;
                copy.gameObject.layer = part.gameObject.layer;
                copy.shadowCastingMode = part.shadowCastingMode;
                copy.receiveShadows = part.receiveShadows;
                copy.renderingLayerMask = part.renderingLayerMask;
                part.GetSharedMaterials(finishes);
                copy.SetSharedMaterials(finishes);
                properties ??= new MaterialPropertyBlock();
                part.GetPropertyBlock(properties);
                copy.SetPropertyBlock(properties.isEmpty ? null : properties);
                copy.forceRenderingOff = false;
            }
        }

        void RestoreTool(int first = 0, int hidden = 0)
        {
            for (int i=first;i<displayed;++i)
                if (travellingParts[i].renderer) travellingParts[i].renderer.forceRenderingOff = true;
            displayed = first;
            for (int i=hidden;i<concealed.Count;i++)
                if (concealed[i]) concealed[i].forceRenderingOff = false;
            concealed.RemoveRange(hidden,concealed.Count-hidden);
        }

        void OnDisable()
        {
            ClearAssistance();
            StopFollowingChest();
            RestoreTool();
            leftMotion = rightMotion = default;
            weight = weightVelocity = Vector3.zero;
            support = 0;
            supportBench = null;
            held = null;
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
