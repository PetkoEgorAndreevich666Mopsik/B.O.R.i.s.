using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace BORis
{
    // The repair root also owns stationary trays. Only the inspection pivot
    // moves. The agent supplies the floor trajectory, never a second pose.
    public sealed partial class BorisWalk : MonoBehaviour
    {
        const float HipOffset = .383f;
        const float LegLength = .60f;
        const float SoleHeight = .10f;
        const float BodyHeight = HipOffset + LegLength;
        const float Side = .19f;
        static readonly Quaternion Across = Quaternion.Euler(0, -90f, 0);
        static readonly Quaternion AtCurtainSwitch = Quaternion.Euler(0, -33f, 0);
        // Outer tangency of the bevel on both rigid gripper toes, relative
        // to the unscaled shoulder in RobotPrototype/ShoulderPivot/Arm.
        internal static readonly Vector3 SwitchToe = new(.16f+1.03f*.38f, -.09f-.18f*.15f, 0);
        Quaternion WorkshopFacing => ramp.CounterFacing * Quaternion.Euler(0, -147f, 0);
        Quaternion MenuFacing => ramp.CounterFacing * Quaternion.Euler(0, -111f, 0);
        static readonly Quaternion RightRest = Quaternion.Euler(0, 0, -70f);
        static readonly Quaternion LeftRest = Quaternion.Euler(0, 0, -10f);
        readonly Transform[] legs = new Transform[2], feet = new Transform[2];
        readonly Vector3[] scale = new Vector3[2];
        readonly Pose[] planted = new Pose[2];
        readonly Quaternion[] seated = new Quaternion[2];
        Transform pivot, left, right, head, player;
        BorisMount menuArm;
        BorisRamp ramp;
        Pose rest;
        Quaternion seatedRight, seatedLeft, seatedHead;
        NavMeshData floor;
        NavMeshDataInstance instance;
        NavMeshAgent agent;
        float progress;
        int swinging;
        WorkshopOpening opening;
        CoastReveal reveal;
        NavMeshPath returnPath;
        Vector3 byCurtains;

        public bool IsWalking { get; private set; }
        public bool AtCounter { get; private set; }
        public bool WaitingForPlayer { get; private set; }
        public bool RepairingTerminal { get; private set; }
        public Vector3 TerminalContact { get; private set; }
        public bool ShowingCoast => reveal != null && reveal.Playing;
        internal bool UsedCurtains => reveal != null;

        internal void Initialize(RobotRepair robot, Transform kit, Transform[] limbs)
        {
            ramp = kit.GetComponentInChildren<BorisRamp>(true);
            pivot = robot.InspectionPivot;
            right = pivot.Find("ShoulderPivot");
            head = robot.TalkAnchor;
            left = limbs[0];
            for (int i = 0; i < 2; ++i)
            {
                legs[i] = limbs[i + 1];
                feet[i] = legs[i].Find("Foot");
            }
        }

        internal bool TryStart(out string reason)
        {
            reason = "";
            opening = FindAnyObjectByType<WorkshopOpening>();
            reveal = opening != null && opening.AwaitingBoris ? opening.GetComponent<CoastReveal>() : null;
            if (!ramp || !pivot || !left || !right || !legs[0] || !legs[1] || !feet[0] || !feet[1])
                reason = "Проверьте опоры и трап верстака";
            else if (!PrepareFloor())
            {
                ReleaseFloor();
                reason = "Нет прохода к стойке. Повторите проверку хода";
            }
            if (reason.Length > 0) return false;
            player = FindAnyObjectByType<PlayerController>()?.transform;
            var bench = GetComponentInParent<Workbench>();
            rest = bench.SupportedPose;
            bench.BeginFollowing(reveal != null ? opening.BenchLamp : null);
            seatedRight = right.localRotation;
            seatedLeft = left.localRotation;
            if (head) seatedHead = head.localRotation;
            for (int i = 0; i < 2; ++i)
            {
                seated[i] = legs[i].localRotation;
                scale[i] = legs[i].localScale;
            }
            IsWalking = true;
            StartCoroutine(FirstSteps());
            return true;
        }

        internal void ReturnToBench()
        {
            StopAllCoroutines();
            if (opening != null) opening.ResetCoast();
            ReleaseFloor();
            ramp.Deploy(0f);
            IsWalking = AtCounter = WaitingForPlayer = RepairingTerminal = false;
            pivot.SetPositionAndRotation(rest.position, rest.rotation);
            left.localRotation = seatedLeft;
            right.localRotation = seatedRight;
            if (head) head.localRotation = seatedHead;
            for (int i = 0; i < 2; ++i) ResetLeg(i, seated[i]);
        }

        void ResetLeg(int i, Quaternion rotation)
        {
            legs[i].localScale = scale[i];
            legs[i].localRotation = rotation;
            feet[i].SetParent(legs[i], false);
            feet[i].SetLocalPositionAndRotation(Vector3.down * (LegLength - SoleHeight), Quaternion.identity);
        }

        internal void PlaceAtCounter()
        {
            ReleaseFloor();
            ramp.Deploy(0f);
            pivot.SetPositionAndRotation(ramp.Counter + Vector3.up * BodyHeight, WorkshopFacing);
            left.localRotation = LeftRest;
            right.localRotation = RightRest;
            if (head) head.localRotation = Quaternion.Euler(3, 0, 0);
            for (int i = 0; i < 2; ++i)
            {
                if (IsWalking) ResetLeg(i, Quaternion.identity);
                else legs[i].localRotation = Quaternion.identity;
            }
            WaitingForPlayer = IsWalking = false;
            AtCounter = true;
        }

        // The camera-facing stance puts the new gripper beside the belt vents.
        // Give it room without changing the end of the walk in the workshop.
        internal void BeginMenuPose()
        {
            menuArm = left.GetComponentInParent<BorisMount>();
            pivot.SetPositionAndRotation(ramp.Counter + ramp.CounterFacing * new Vector3(0, BodyHeight, .22f), MenuFacing);
            PlantFeet();
            PoseInMenu(0);
        }

        void PlantFeet()
        {
            for (int i = 0; i < 2; i++)
            {
                scale[i] = legs[i].localScale;
                planted[i] = CurrentSole(i);
                feet[i].SetParent(legs[i].parent, true);
            }
        }

        internal void PoseInMenu(float elapsed)
        {
            const float lookTime = 9.5f;
            float cycle = Mathf.Repeat(elapsed, lookTime * 2);
            float t = Mathf.Repeat(cycle, lookTime);
            float look = Ease(t, 3.6f, 4.47f) - Ease(t, 8f, 8.68f);
            // Eyes lead. The struts take the weight a moment later, with both soles planted.
            float follow = Ease(t, 3.86f, 4.98f) - Ease(t, 8.18f, 9.26f);
            float settle = Ease(t, 4.12f, 4.85f) - Ease(t, 4.85f, 5.58f);
            float weight = follow * (cycle < lookTime ? 1f : .65f);

            // A single greeting on arrival, then an occasional check of the repaired claw.
            float greet = Ease(elapsed, .68f, 1.52f) - Ease(elapsed, 2.24f, 3.15f);
            float flick = Ease(elapsed, 1.52f, 1.84f) - Ease(elapsed, 1.84f, 2.17f);
            float check = Ease(cycle, 10.2f, 10.94f) - Ease(cycle, 11.92f, 12.65f);
            float pinch = Ease(cycle, 11.06f, 11.32f) - Ease(cycle, 11.52f, 11.91f);
            Vector3 centre = (planted[0].position + planted[1].position) * .5f;
            var shift = new Vector3(.042f * weight - .017f * greet,
                BodyHeight - .011f * weight - .007f * settle, -.012f * check);
            pivot.SetPositionAndRotation(centre + MenuFacing * shift,
                MenuFacing * Quaternion.Euler(1.2f * check, -7f * weight, -1.65f * weight + 1.1f * greet));
            for (int i = 0; i < 2; i++) PoseLeg(i, planted[i]);

            right.localRotation = Quaternion.Euler(12f * greet - 6f * weight, 0,
                102f * greet - 15f * flick + 4f * settle) * RightRest;
            left.localRotation = Quaternion.Euler(27f * check + 7f * weight, 0,
                -5f * check - 5f * weight + 2f * greet) * LeftRest;
            menuArm.SetGrip(2f * pinch - check);

            // Compensate the torso turn at the neck to keep the original gaze in world space.
            float pitch = 2 - 11 * look + .9f * Mathf.Sin(t * (6 * Mathf.PI / lookTime));
            head.rotation = MenuFacing * Quaternion.Euler(pitch, 19 - 36 * look, -3 + 4 * look);
        }

        internal void EndMenuPose()
        {
            menuArm.SetGrip(0);
            for (int i = 0; i < 2; i++) ResetLeg(i, Quaternion.identity);
            PlaceAtCounter();
        }

        // Both trips between the counter and the windows pass west of the round bench.
        Vector3 CounterApproach => ramp.Counter + ramp.CounterFacing * new Vector3(-2.1f, 0, 1.05f);

        // Reserve both legs before launching, so a broken path never strands him.
        bool PrepareFloor()
        {
            Vector3 from = ramp.Landing, to = ramp.Counter;
            if (reveal != null)
            {
                // Turn just enough towards the east wall to keep the repaired
                // shoulder in view, with clearance behind him for the folds.
                Vector3 offset = AtCurtainSwitch * right.localPosition;
                float rise = reveal.Contact.y - (from.y+BodyHeight+offset.y);
                float reach = Mathf.Sqrt(SwitchToe.sqrMagnitude-rise*rise);
                byCurtains = reveal.Contact - offset - Vector3.right*reach;
                byCurtains.y = from.y;
            }
            float aisle = reveal != null ? byCurtains.z : from.z - 3.12f;
            var sources = new List<NavMeshBuildSource>(4);
            void Strip(Vector3 a, Vector3 b)
            {
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    transform = Matrix4x4.Translate((a + b) * .5f - Vector3.up * .05f),
                    size = new Vector3(Mathf.Abs(a.x - b.x) + 1.70f, .1f, Mathf.Abs(a.z - b.z) + 1.70f)
                });
            }
            Vector3 approach = reveal != null ? CounterApproach : to;
            Vector3 bend = new(from.x, from.y, aisle), corner = new(approach.x, approach.y, aisle);
            Strip(from, bend);
            Strip(bend, corner);
            Strip(corner, approach);
            if (reveal != null)
            {
                Strip(bend, byCurtains);
                Strip(approach, to);
            }
            var bounds = new Bounds(from, Vector3.zero);
            bounds.Encapsulate(to);
            bounds.Encapsulate(bend);
            bounds.Encapsulate(approach);
            if (reveal != null) bounds.Encapsulate(byCurtains);
            bounds.Expand(new Vector3(2f, 4f, 2f));
            var settings = NavMesh.GetSettingsByID(0);
            settings.overrideVoxelSize = true;
            settings.voxelSize = .06f;
            settings.minRegionArea = 0f;
            floor = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (floor == null) return false;
            instance = NavMesh.AddNavMeshData(floor);
            if (!instance.valid || !NavMesh.SamplePosition(from, out var a, .25f, NavMesh.AllAreas)
                || !NavMesh.SamplePosition(to, out var b, .25f, NavMesh.AllAreas)
                || Vector3.ProjectOnPlane(b.position - to, Vector3.up).magnitude > .05f) return false;

            var driver = new GameObject("Boris floor path");
            driver.transform.SetParent(ramp.transform, false);
            driver.transform.position = a.position;
            agent = driver.AddComponent<NavMeshAgent>();
            agent.updateRotation = false;
            agent.speed = 1.28f;
            agent.acceleration = 4f;
            agent.autoBraking = true;
            agent.stoppingDistance = .03f;
            if (!agent.isOnNavMesh) return false;
            var path = new NavMeshPath();
            Vector3 first = b.position;
            if (reveal != null)
            {
                if (!NavMesh.SamplePosition(byCurtains, out var middle, .15f, NavMesh.AllAreas)) return false;
                first = middle.position;
                returnPath = new NavMeshPath();
                if (!NavMesh.CalculatePath(first, b.position, NavMesh.AllAreas, returnPath)
                    || returnPath.status != NavMeshPathStatus.PathComplete) return false;
            }
            if (!agent.CalculatePath(first, path) || path.status != NavMeshPathStatus.PathComplete
                || !agent.SetPath(path)) return false;
            agent.isStopped = true;
            return true;
        }

        void ReleaseFloor()
        {
            if (agent)
            {
                agent.enabled = false;
                Destroy(agent.gameObject);
                agent = null;
            }
            if (instance.valid) instance.Remove();
            if (floor) Destroy(floor);
            floor = null;
        }

        void OnDestroy() => ReleaseFloor();

        bool Blocked(Vector3 start, Vector3 end, float clearance = .85f)
        {
            if (!player) return false;
            Vector3 delta = player.position - start, line = end - start;
            delta.y = line.y = 0f;
            float fraction = Mathf.Clamp01(Vector3.Dot(delta, line) / Mathf.Max(.0001f, line.sqrMagnitude));
            return (delta - line * fraction).sqrMagnitude < clearance * clearance;
        }

        static float Ease(float t, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, t));

        IEnumerator FirstSteps()
        {
            Vector3 start = new(rest.position.x, ramp.MatHeight, rest.position.z);
            progress = 0f;
            swinging = 0;
            // Zoom and rotation move the body during inspection. Return it to the same mat
            // before planting its hands, even if the player left it upside down.
            Pose inspected = new(pivot.position, pivot.rotation);
            for (float t = 0f; t < 1f; t += Time.deltaTime / .75f)
            {
                float u = Ease(t, 0f, 1f);
                Vector3 position = Vector3.Lerp(inspected.position, rest.position, u);
                position.y += .18f * Mathf.Sin(Mathf.PI * u);
                pivot.SetPositionAndRotation(position, Quaternion.Slerp(inspected.rotation, rest.rotation, u));
                yield return null;
            }
            yield return StandUp(start);
            yield return Turn(start, Across);

            // Hold with both soles on the mat if someone occupies the opening
            // arc. Once it is out, check again before each stride down the ramp.
            for (float t = 0f; t < 1f;)
            {
                WaitingForPlayer = Blocked(ramp.Upper, ramp.Landing);
                if (!WaitingForPlayer)
                {
                    t = Mathf.Min(1f, t + Time.deltaTime / .94f);
                    ramp.Deploy(t);
                }
                yield return null;
            }

            Vector3 at = start;
            while (at != ramp.Landing)
            {
                Vector3 ahead = at + Vector3.right * .44f;
                if (Blocked(at, ahead))
                {
                    yield return WaitForClearance(at, Across, ahead, true);
                    continue;
                }
                Vector3 target = at.x < ramp.Upper.x ? ramp.Upper : at.x < ramp.Lower.x ? ramp.Lower : ramp.Landing;
                Vector3 next = Vector3.MoveTowards(at, target, Time.deltaTime * (target == ramp.Upper ? .84f : .91f));
                Stride(next, Across, Vector3.Distance(next, at), .27f, true);
                at = next;
                yield return null;
            }
            if (reveal != null)
            {
                Quaternion seaward = Quaternion.Euler(0, -180, 0);
                yield return Turn(at, seaward);
                yield return WalkAisle(byCurtains, seaward);
                yield return Turn(byCurtains, AtCurtainSwitch);
                var observer = player.GetComponent<PlayerController>();
                while (observer.IsReturning) yield return null;
                yield return reveal.Open(observer, pivot, head, right);
                var west = Quaternion.Euler(0, 90, 0);
                yield return Turn(byCurtains, west);
                if (!agent.SetPath(returnPath)) agent.SetDestination(ramp.Counter);
                yield return WalkAisle(ramp.Counter, west);
            }
            else
            {
                yield return Turn(at, Quaternion.identity);
                yield return WalkAisle(ramp.Counter, Quaternion.identity);
            }
            yield return Turn(ramp.Counter, ramp.CounterFacing);
            // Check the window, then turn back to the mechanic in two planted steps per turn.
            var supply = reveal != null ? FindAnyObjectByType<ServiceWindow>()?.Supply : null;
            if (supply != null) yield return ReconnectTerminal(supply);
            else yield return new WaitForSeconds(.32f);
            yield return Turn(ramp.Counter, ramp.CounterFacing * Quaternion.Euler(0, -74f, 0));
            yield return Turn(ramp.Counter, WorkshopFacing);
            PlaceAtCounter();
        }

        internal void LeanIntoSwitch(Vector3 centre)
        {
            pivot.position = centre;
            for (int i=0; i<2; i++) PoseLeg(i,planted[i]);
        }

        IEnumerator ReconnectTerminal(TerminalSupply supply)
        {
            RepairingTerminal = true;
            TerminalContact = supply.Contact;
            Vector3 centre = pivot.position;
            var rest = right.localRotation;
            var look = head.localRotation;
            // Match the parallel jaws that opened the curtains. The plug moves
            // with the weight shift while both soles stay planted at the counter.
            Vector3 jaw = new(.16f + 1.03f * .38f, -.09f, 0);
            var reach = Quaternion.FromToRotation(rest * jaw,
                pivot.InverseTransformDirection(TerminalContact - right.position)) * rest;
            bool moving = false;
            for (float t = 0; t < 2.15f; t += Time.deltaTime)
            {
                float press = Ease(t, .96f, 1.23f);
                float retract = Ease(t, 1.48f, 2.09f);
                if (!moving && t >= .31f)
                {
                    moving = true;
                    WorkshopAudio.Play(WorkshopSound.BorisServo, .13f, right.position);
                }
                head.localRotation = Quaternion.Slerp(look, Quaternion.Euler(-21, -25, 0), Ease(t, 0, .41f));
                head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(7, -29, 0), Ease(t, 1.27f, 1.81f));
                head.localRotation = Quaternion.Slerp(head.localRotation, look, Ease(t, 1.81f, 2.15f));
                right.localRotation = Quaternion.Slerp(rest, reach, Ease(t, .31f, .91f) - retract);
                pivot.position = centre - pivot.forward * (TerminalSupply.Travel * press * (1f - retract));
                for (int side = 0; side < 2; side++) PoseLeg(side, planted[side]);
                if (!supply.Connected && press >= 1f)
                    WorkshopAudio.Play(WorkshopSound.ConnectorOn, .26f, TerminalContact);
                supply.SetContact(press);
                TerminalContact = supply.Contact;
                yield return null;
            }
            supply.SetContact(1f);
            head.localRotation = look;
            right.localRotation = rest;
            pivot.position = centre;
            RepairingTerminal = false;
        }

        IEnumerator WalkAisle(Vector3 destination, Quaternion facing)
        {
            // Hand-off at the landing. The gait follows measured distance on
            // the NavMesh, so braking or waiting never advances the foot cycle.
            Vector3 at = agent.transform.position;
            at.y = ramp.Landing.y;
            float extension = Vector3.Distance(at, ramp.Landing) < .25f ? 1f : 0f;
            agent.isStopped = false;
            while (Vector3.Distance(at, destination) > .10f)
            {
                Vector3 next = agent.transform.position;
                next.y = ramp.Landing.y;
                Vector3 move = next - at;
                if (move.sqrMagnitude > .0000001f)
                {
                    facing = Quaternion.RotateTowards(facing, Quaternion.LookRotation(-move), 300f * Time.deltaTime);
                    Stride(next, facing, move.magnitude, .36f, false);
                }
                at = next;
                Vector3 ahead = at + Vector3.ClampMagnitude(agent.steeringTarget - at, .35f);
                if (Blocked(at, ahead))
                {
                    agent.isStopped = true;
                    yield return WaitForClearance(at, facing, ahead, false);
                    agent.isStopped = false;
                }
                if (extension > 0f && Vector3.Distance(at, ramp.Landing) > .6f)
                {
                    extension = Mathf.Max(0f, extension - Time.deltaTime);
                    ramp.Deploy(extension);
                }
                yield return null;
            }
            agent.isStopped = true;
        }

        IEnumerator WaitForClearance(Vector3 centre, Quaternion facing, Vector3 ahead, bool onBench, float clearance = .85f)
        {
            WaitingForPlayer = true;
            // Complete the lifted foot rather than freezing it in mid-air.
            Pose foot = Stance(centre, facing, swinging, onBench);
            Pose from = CurrentSole(swinging);
            for (float t = 0f; t < 1f; t += Time.deltaTime / .18f)
            {
                PoseLeg(swinging, Swing(from, foot, t, .012f));
                yield return null;
            }
            PoseLeg(swinging, foot);
            planted[swinging] = foot;
            progress = 0f;
            swinging = 1 - swinging;
            while (Blocked(centre, ahead, clearance)) yield return null;
            WaitingForPlayer = false;
        }

        IEnumerator StandUp(Vector3 start)
        {
            bool lifting = false;
            for (float t = 0f; t < 2.45f; t += Time.deltaTime)
            {
                float lower = Ease(t, 0f, .68f);
                float lift = Ease(t, .73f, 1.92f);
                float lean = lower - lift;
                if (lower >= 1f && !lifting)
                {
                    lifting = true;
                    WorkshopAudio.Play(WorkshopSound.BorisLift, .27f, pivot.position);
                }
                // Brace the two grippers, bring the feet underneath, then
                // finish the lift with a small overshoot and a balance pause.
                Vector3 pos = Vector3.Lerp(rest.position, start + Vector3.up * BodyHeight, lift);
                pos += new Vector3(.018f * Mathf.Sin(lift * Mathf.PI), -.107f * lean
                    + .014f * (Ease(t, 1.64f, 1.9f) - Ease(t, 1.9f, 2.2f)), -.07f * lean);
                pivot.SetPositionAndRotation(pos, Quaternion.Euler(-9f * lean, 0, 0));
                if (head) head.localRotation = Quaternion.Slerp(seatedHead, Quaternion.identity, lower);
                right.localRotation = Quaternion.Slerp(seatedRight, Quaternion.Euler(0, 0, -79f), lower);
                right.localRotation = Quaternion.Slerp(right.localRotation, RightRest, lift);
                left.localRotation = Quaternion.Slerp(seatedLeft, Quaternion.identity, lower);
                left.localRotation = Quaternion.Slerp(left.localRotation, LeftRest, lift);
                for (int i = 0; i < 2; ++i)
                {
                    float angle = Mathf.Acos(Mathf.Clamp((legs[i].position.y - start.y - SoleHeight)
                        / (LegLength - SoleHeight), -1f, 1f)) * Mathf.Rad2Deg;
                    legs[i].rotation = Quaternion.Euler(angle, 0, 0);
                    feet[i].rotation = Quaternion.Slerp(legs[i].rotation, Quaternion.identity, Ease(t, 0, .6f));
                }
                yield return null;
            }
            for (int i = 0; i < 2; i++)
            {
                // Keep the shoe rigid as the strut telescopes. It returns to
                // the ankle hierarchy at the end of the sequence.
                feet[i].SetParent(legs[i].parent, true);
                planted[i] = Stance(start, Quaternion.identity, i, true);
            }
        }

        Pose Stance(Vector3 centre, Quaternion facing, int side, bool onBench)
        {
            Vector3 sole = centre + facing * Vector3.right * (side == 0 ? -Side : Side);
            if (onBench)
            {
                float t = Mathf.InverseLerp(ramp.Upper.x, ramp.Lower.x, sole.x);
                sole.y = t == 0 ? ramp.MatHeight : Mathf.Lerp(ramp.Upper.y, ramp.Lower.y, t);
                if (sole.x >= ramp.Lower.x) sole.y = ramp.Landing.y;
                else if (t > 0f)
                {
                    Vector3 slope = ramp.Lower - ramp.Upper;
                    facing = Quaternion.LookRotation(-slope);
                    sole.y += .006f;
                }
            }
            return new Pose(sole, facing);
        }

        void PoseLeg(int side, Pose sole)
        {
            Transform leg = legs[side];
            Vector3 ankle = sole.position + sole.up * SoleHeight;
            Vector3 axis = ankle - leg.position;
            leg.rotation = Quaternion.FromToRotation(-sole.up, axis) * sole.rotation;
            Vector3 size = scale[side];
            // The struts telescope between the hip and the fixed ankle.
            size.y *= axis.magnitude / (LegLength - SoleHeight);
            leg.localScale = size;
            feet[side].SetPositionAndRotation(ankle, sole.rotation);
        }

        Pose CurrentSole(int side) => new(feet[side].position - feet[side].up * SoleHeight, feet[side].rotation);

        static Pose Swing(Pose a, Pose b, float t, float clearance = .105f)
        {
            float ease = Mathf.SmoothStep(0f, 1f, t);
            return new Pose(Vector3.Lerp(a.position, b.position, ease) + Vector3.up * (clearance * Mathf.Sin(Mathf.PI * t)),
                Quaternion.Slerp(a.rotation, b.rotation, ease));
        }

        IEnumerator Turn(Vector3 centre, Quaternion facing)
        {
            Pose from = new(pivot.position, pivot.rotation);
            bool bench = centre.y > ramp.Landing.y + .05f;
            planted[swinging] = CurrentSole(swinging);
            for (int turn = 0; turn < 2; ++turn)
            {
                int side = (swinging + turn) % 2;
                Pose target = Stance(centre, facing, side, bench);
                for (float t = 0; t < 1f; t += Time.deltaTime / .31f)
                {
                    float s = (turn + t) * .5f;
                    left.localRotation = Quaternion.Slerp(left.localRotation, LeftRest, s);
                    right.localRotation = Quaternion.Slerp(right.localRotation, RightRest, s);
                    pivot.SetPositionAndRotation(Vector3.Lerp(from.position, centre + Vector3.up * BodyHeight, s),
                        Quaternion.Slerp(from.rotation, facing, s));
                    PoseLeg(side, Swing(planted[side], target, t));
                    PoseLeg(1 - side, planted[1 - side]);
                    yield return null;
                }
                planted[side] = target;
                PoseLeg(side, target);
                WorkshopAudio.Play(bench ? WorkshopSound.StepBench : WorkshopSound.StepFloor, .28f, target.position);
            }
            pivot.SetPositionAndRotation(centre + Vector3.up * BodyHeight, facing);
            progress = 0;
        }

        void Stride(Vector3 centre, Quaternion facing, float distance, float step, bool bench)
        {
            progress += distance / step;
            Vector3 ahead = facing * Vector3.back;
            while (progress >= 1f)
            {
                progress -= 1f;
                var contact = Stance(centre + ahead * step * (.5f - progress), facing, swinging, bench);
                planted[swinging] = contact;
                WorkshopSound sound = !bench || contact.position.x >= ramp.Lower.x ? WorkshopSound.StepFloor
                    : contact.position.x > ramp.Upper.x ? WorkshopSound.StepRamp : WorkshopSound.StepBench;
                WorkshopAudio.Play(sound, .38f, contact.position);
                swinging = 1 - swinging;
            }
            float weight = Mathf.Sin(progress * Mathf.PI) * (swinging == 0 ? 1f : -1f);
            float sweep = Mathf.Cos(progress * Mathf.PI) * (swinging == 0 ? 1f : -1f);
            pivot.SetPositionAndRotation(centre + facing * new Vector3(.038f * weight,
                BodyHeight - .05f + .026f * Mathf.Abs(weight), 0), facing);
            // Raise the grippers over the rack and soldering station while
            // balancing at the lip, then relax them before the floor turn.
            float edge = centre.x - ramp.Upper.x;
            float balance = bench ? Ease(edge, -1.6f, -.96f) * (1f - Ease(edge, .04f, .98f)) : 0f;
            left.localRotation = Quaternion.Euler(17f * sweep, 0f, -10f - 38f * balance);
            right.localRotation = Quaternion.Euler(-17f * sweep, 0f, -70f + 38f * balance);
            if (head) head.localRotation = Quaternion.Euler(-12f * balance, 0, 0);
            Pose next = Stance(centre + ahead * step * (1.5f - progress), facing, swinging, bench);
            PoseLeg(swinging, Swing(planted[swinging], next, progress));
            PoseLeg(1 - swinging, planted[1 - swinging]);
        }
    }
}
