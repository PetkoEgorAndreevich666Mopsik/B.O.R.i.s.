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
        bool brushStroke, reverseBrush;
        float enter, turn, roll, pressure;
        const float RestDepth = .58f;
        Transform chest;
        Vector3 weight, weightVelocity;
        Transform supportBench;
        float support;
        ScrewFastener fastener;
        readonly List<MeshRenderer> movingParts = new();
        readonly List<MeshRenderer> concealed = new();
        readonly List<Material> finishes = new();

        void Awake()
        {
            interaction = GetComponent<InteractionController>();
            player = GetComponent<PlayerController>();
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
            if (!atBench && player.IsReturning && (leftMotion.tool || rightMotion.tool))
            {
                held = null;
                UpdateSupport(dt);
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
            if (walking.gameObject.activeSelf != atEye) walking.gameObject.SetActive(atEye);
            if (working.gameObject.activeSelf != atBench) working.gameObject.SetActive(atBench);
            if (!atBench)
            {
                enter = roll = pressure = 0;
                support = 0;
                supportBench = null;
                weight = weightVelocity = Vector3.zero;
                leftMotion = rightMotion = default;
                brushStroke = false;
                held = null;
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
            // A click can move the logical tip across the bench immediately.
            // Choose at the parked handle. Reversing a return keeps its owner.
            if (!tool) side = 1;
            else if (tool != held)
                side = leftMotion.tool == tool ? -1 : rightMotion.tool == tool ? 1 : NearestHand(tool);
            if (held != tool) pressure = 0;
            held = tool;
            hand = side < 0 ? workLeft : workRight;
            UpdateSupport(dt);
            Rest(side < 0 ? workRight : workLeft, -side);
            if (tool is not BrushTool) brushStroke = false;
            if (tool) Hold(tool);
            else if (contact.HasValue)
            {
                Vector3 forward = view.transform.TransformDirection(-.72f,.54f,.69f);
                var rotation = Quaternion.LookRotation(forward, -view.transform.forward);
                Reach(contact.Value, rotation, .45f, 1);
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
            glove.Pose(Mathf.Lerp(.3f, grip, t), closure*t);
            glove.Sleeve(elbow);
        }

        // One arm can put down the brush as the other picks up the tweezers.
        struct WorkMotion
        {
            public bool ready, reaching;
            public RepairTool tool;
            public Pose from;
            public float phase, fromGrip, fromPinch, grip, pinch;
            public Transfer transfer;
        }

        // Plant while the torch leaves its socket. Crossing a gap in the
        // seam or immediately resuming a stroke must not lift the palm.
        void UpdateSupport(float dt)
        {
            var move = rightMotion.transfer;
            bool plant = held is WeldingTool torch && torch.Target && torch.Target.IsShoulder
                && rightMotion.tool == torch && move.approach >= .6f && !leftMotion.tool;
            if (plant && !supportBench)
                supportBench = held.GetComponentInParent<Workbench>()?.transform;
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
            float dip = .23f * (1 - Mathf.SmoothStep(0,1,enter));
            float breath = Mathf.Sin(Time.time * 1.81f + side*.36f);
            float shift = Mathf.Sin(Time.time * 1.19f + side*1.5f);
            // As the chest turns, bring the free palm forward to take weight
            // at the near edge. Keep its fingers clear of the active hand.
            float brace = weight.y;
            Vector3 wrist = view.transform.TransformPoint(side * height * view.aspect * .73f + weight.x*.43f,
                -height - .075f - dip + breath*.003f + side*.004f + brace*.032f,
                depth + shift*.002f + brace*.088f);
            Quaternion pose = view.transform.rotation * Quaternion.LookRotation(
                new Vector3(-side * .45f + shift*.018f + weight.x,.72f+brace*.12f,.58f-brace*.28f),
                new Vector3(.13f*side + breath*.026f,.65f,-.8f));
            if (side < 0 && support > 0)
            {
                // Bare oak beside the drive tester. The normal passes through
                // both heels of the glove and all five pads in the Brace pose.
                var rest = supportBench.TransformPoint(-1.194f,1.101f+.0315f,-.267f);
                var flat = supportBench.rotation * Quaternion.Euler(0,10,0)
                    * Quaternion.FromToRotation(new Vector3(.13f,1,-.063f),Vector3.up);
                float u = Ease(0,1,support);
                wrist = Vector3.Lerp(wrist,rest,u)
                    + supportBench.TransformDirection(-.085f,.095f,0)*(4*u*(1-u));
                pose = Quaternion.Slerp(pose,flat,Ease(.02f,.85f,support));
            }
            Present(glove, side, false, new Pose(wrist,pose), .22f+.018f*shift-.125f*brace, 0, 0);
        }

        void Hold(RepairTool tool)
        {
            var t = tool.transform;
            // The visual load follows actual contact. Crossing a gap while
            // dragging a tool releases pressure without letting go of it.
            float load = tool switch
            {
                BrushTool brush => brush.HasContact ? 1 : 0,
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
                Vector3 forward = Vector3.RotateTowards(-t.right,lift,26f*Mathf.Deg2Rad,0);
                Reach(t.TransformPoint(GripCentre(tool)), Quaternion.LookRotation(forward,-t.forward),
                    0, .875f+.016f*pressure);
                return;
            }
            Vector3 axis = t.up;
            Vector3 approach;
            float squeeze, radius;
            var camera = view.transform;
            if (tool is SolderingTool)
            {
                // Reach from the side to keep the tip and the seam in sight.
                radius = .021f;
                squeeze = .965f + .028f*pressure;
                approach = camera.TransformDirection(-side*.92f,.62f,.48f);
            }
            else if (tool is WeldingTool)
            {
                // The insulated barrel ends at 283 mm. Keep the index inside
                // the end while clearing the mounting bracket by the seam.
                radius = .0235f;
                squeeze = .884f + .055f*pressure;
                approach = camera.TransformDirection(-side*.36f,.95f,.84f);
            }
            else
            {
                radius = .020f;
                squeeze = .954f + .045f*pressure;
                approach = camera.TransformDirection(-side*.74f,.8f,.65f);
                // Keep the same edge of the brush in the palm on the way back.
                Vector3 along = Vector3.Cross(axis,-camera.forward);
                if (!brushStroke) reverseBrush = Vector3.Dot(along,approach)<-.08f;
                brushStroke = true;
                if (reverseBrush) { axis = -axis; along = -along; }
                approach += along*.68f;
            }
            Reach(t.TransformPoint(GripCentre(tool)), Wrap(axis, approach), squeeze, 0, radius);
        }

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
            // Thumb and index at the cap. The little finger closes around the
            // narrower collar. This works even looking straight down the shaft.
            Vector3 axis = -side*t.up;
            var pose = Wrap(axis, camera.TransformDirection(-side*.83f, .98f, .47f));
            float squeeze = .796f;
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

        void Present(MasterGlove glove, int side, bool reaching, Pose pose, float grip, float pinch, float radius)
        {
            ref WorkMotion arm = ref (side < 0 ? ref leftMotion : ref rightMotion);
            bool carrying = TransferTool(glove, side, ref arm, reaching,
                ref pose, ref grip, ref pinch, ref radius);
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
            glove.Handle(radius);
            glove.PoseSupported(grip,pinch,side < 0 ? Ease(.24f,.92f,support) : 0);
            arm.grip = grip;
            arm.pinch = pinch;
            arm.ready = true;
        }

        // The overhead repair camera is well above a person's eyes. Solve
        // both arms in a common, human-sized plane through the near edge. The
        // gloves themselves remain at the actual contact points in the scene.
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
            Bend(workLeft,left,-1,lean);
            Bend(workRight,right,1,lean);
        }

        void Bend(MasterGlove glove, Vector3 wrist, int sign, float lean)
        {
            const float forearm = MasterGlove.Forearm, upper = .345f;
            var eye = view.transform;
            var shoulder = eye.InverseTransformPoint(chest.TransformPoint(sign*.213f,0,0));
            Vector3 line = wrist-shoulder;
            float span = Mathf.Clamp(line.magnitude, .145f,forearm+upper-.002f);
            Vector3 axis = line.normalized;
            // Two-link solve. Keep a soft bend even at full reach and the
            // inside of the elbow clear of the rim of the bench.
            float along = (span*span + forearm*forearm - upper*upper)/(2*span);
            var pole = Vector3.ProjectOnPlane(new Vector3(sign*.56f,-.75f,-.87f),axis).normalized;
            Vector3 elbow = wrist - axis*along + pole*Mathf.Sqrt(Mathf.Max(0,forearm*forearm-along*along));
            float depth = Mathf.Max(.25f,eye.InverseTransformPoint(glove.Root.position).z);
            var shoulderAtDepth = shoulder * (depth / Mathf.Max(.25f,wrist.z));
            // The rest of the jacket is below the bottom of the overhead
            // lens. A folded elbow can already be beyond this plane. Carry
            // the cloth away from the image there, never back across it.
            var rim = new Vector3(0,-1,-Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad)).normalized;
            // A pistol grip can roll independently of the elbow. Keep the
            // forearm within a comfortable cone relative to the wrist.
            var fromPalm = eye.InverseTransformDirection(-glove.Root.forward);
            var direction = (elbow-wrist).normalized;
            // With the left palm planted the right elbow drops beneath the
            // handle. Bring the upper arm back to the working shoulder.
            if (sign > 0 && lean > 0)
                direction = Vector3.Slerp(direction,new Vector3(.08f,-.95f,-.30f).normalized,lean);
            var towardsElbow = Vector3.RotateTowards(fromPalm,direction,
                32f*Mathf.Deg2Rad,0);
            float plant = sign < 0 ? Ease(.3f,.82f,support) : 0;
            if (plant > 0)
            {
                // Arch over the lip of the drive stand and keep clear of the pendant.
                var outward = supportBench.TransformDirection(.014f,.183f,-.255f).normalized;
                towardsElbow = Vector3.Slerp(towardsElbow,eye.InverseTransformDirection(outward),plant);
            }
            var hinge = eye.InverseTransformPoint(glove.SleeveOrigin) + towardsElbow*forearm;
            float clearance = Vector3.Dot(hinge,rim);
            var back = (shoulderAtDepth - hinge).normalized;
            if (plant > 0)
            {
                var inward = supportBench.TransformDirection(.72f+.54f*weight.x,.38f,-.85f).normalized;
                back = Vector3.Slerp(back,eye.InverseTransformDirection(inward),plant);
            }
            else if (sign > 0 && lean > 0)
                back = Vector3.Slerp(back,new Vector3(.50f,-.63f,-.60f).normalized,lean);
            back = Vector3.RotateTowards(towardsElbow,back,82f*Mathf.Deg2Rad,0);
            float projection = Mathf.Clamp((.19f-clearance)/(MasterGlove.SleeveLength-forearm),.34f,1);
            back = Vector3.RotateTowards(rim,back,Mathf.Acos(projection),0);
            glove.Bend(eye.TransformDirection(towardsElbow),eye.TransformDirection(back));
        }

        // Pool visual-only copies of the rendered parts. A one-shot draw
        // command can be consumed by a preview camera before the Game view.
        // These share the tool meshes and finishes, including the detail
        // meshes of jaws and bristles. Physics stays with the original.
        readonly List<(MeshRenderer renderer, MeshFilter filter)> travellingParts = new();
        MaterialPropertyBlock properties;
        int displayed;

        void CarryTool(RepairTool tool, Pose travelling)
        {
            var source = tool.transform;
            var rotation = travelling.rotation * Quaternion.Inverse(source.rotation);
            tool.GetComponentsInChildren(false,movingParts);
            foreach (var part in movingParts)
            {
                if (!part.enabled || part.forceRenderingOff || !part.TryGetComponent<MeshFilter>(out var filter)
                    || !filter.sharedMesh) continue;
                concealed.Add(part);
                part.forceRenderingOff = true;
                if (tool is WeldingTool && part.name == "Spatter") continue;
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

        void RestoreTool()
        {
            for (int i=0;i<displayed;++i)
                if (travellingParts[i].renderer) travellingParts[i].renderer.forceRenderingOff = true;
            displayed = 0;
            foreach (var part in concealed)
                if (part) part.forceRenderingOff = false;
            concealed.Clear();
        }

        void OnDisable()
        {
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
