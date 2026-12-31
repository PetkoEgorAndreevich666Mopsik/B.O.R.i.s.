using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    // The camera and the character capsule stay entirely independent of the gait.
    // A single garment skin spans the articulated legs, including their knee patches.
    internal sealed partial class MasterBody
    {
        const float Hip = .921f, Ankle = .102f, Knee = .512f, HalfHip = .107f;
        readonly Transform frame;
        readonly Transform[] bones = new Transform[7];
        readonly Mesh skin;
        readonly Vector3[] plant = new Vector3[2];
        readonly float[] heading = new float[2];
        Vector3 previous, speed, swingFrom;
        float previousYaw, stride, swingTime, lift, startYaw, look, clock, sway;
        Vector3 armTravel;
        float drop, quietTime, balance, turnLag, sideLag;
        int stepping = -1, last;

        float turnRate, motion;
        public float StepSwing => armTravel.z;
        public float Footfall { get; private set; }

        public MasterBody(Transform parent, MasterWardrobe materials)
        {
            frame = parent;
            bones[0] = Joint("Canvas coat", new Vector3(0, Hip, 0));
            for (int i = 0; i < 2; ++i)
            {
                float x = (i == 0 ? -1 : 1) * HalfHip;
                string side = i == 0 ? "Left " : "Right ";
                bones[1 + i*3] = Joint(side+"thigh", new Vector3(x, Hip, 0));
                bones[2 + i*3] = Joint(side+"calf", new Vector3(x, Knee, 0));
                bones[3 + i*3] = Joint(side+"boot", new Vector3(x, Ankle, 0));
            }
            var meshNode = Joint("Master · workwear", Vector3.zero);
            var renderer = meshNode.gameObject.AddComponent<SkinnedMeshRenderer>();
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; ++i)
                bind[i] = bones[i].worldToLocalMatrix * frame.localToWorldMatrix;
            skin = new Tailor(materials).Sew(renderer, bind);
            renderer.bones = bones;
            renderer.rootBone = frame;
            renderer.sharedMesh = skin;
            renderer.localBounds = new Bounds(new Vector3(0, .8f, 0), new Vector3(1.3f, 1.9f, 1.9f));
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            ResumeStance();
            Tick(0, 0);
        }

        Transform Joint(string title, Vector3 at)
        {
            var node = new GameObject(title) { layer = frame.gameObject.layer }.transform;
            node.SetParent(frame, false);
            node.localPosition = at;
            return node;
        }

        static Vector3 Stance(int i) => new(i == 0 ? -.145f : .145f, Ankle, i == 0 ? -.028f : -.066f);

        public void ResumeStance()
        {
            previous = frame.position;
            previousYaw = frame.eulerAngles.y;
            stepping = -1;
            speed = armTravel = Vector3.zero;
            turnRate = motion = drop = sway = turnLag = sideLag = quietTime = 0;
            balance = 1;
            for (int i = 0; i < 2; i++)
            {
                plant[i] = frame.TransformPoint(Stance(i));
                heading[i] = previousYaw;
            }
        }

        public void Tick(float deltaTime, float pitch)
        {
            Footfall = 0;
            clock += deltaTime;
            look = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(35, 80, pitch));
            float yaw = frame.eulerAngles.y;
            float turn = Mathf.DeltaAngle(previousYaw, yaw);
            Vector3 delta = frame.position - previous;
            delta.y = 0f;
            if (deltaTime > .20f || delta.magnitude > .09f + deltaTime * 5f)
            {
                ResumeStance();
                delta = Vector3.zero;
                turn = 0;
            }
            previous = frame.position;
            previousYaw = yaw;
            var velocity = deltaTime > 0 ? Vector3.ClampMagnitude(delta / deltaTime, 3f) : Vector3.zero;
            speed = Vector3.Lerp(speed, velocity, 1f - Mathf.Exp(-24f * deltaTime));
            float angular = deltaTime > 0 ? Mathf.Clamp(turn / deltaTime, -540, 540) : 0;
            turnRate = Mathf.Lerp(turnRate, angular, 1f - Mathf.Exp(-17f * deltaTime));
            var local = frame.InverseTransformDirection(velocity);
            float pace = velocity.magnitude;
            // A side step opens the stance and then gathers the trailing foot.
            // Limit lateral travel per support rather than dragging both soles
            // along the inner/outer limits of their lanes.
            float interval = Mathf.Min(.31f - pace * .036f, .39f / Mathf.Max(1, Mathf.Abs(local.x)));
            interval = Mathf.Min(interval, 36f / Mathf.Max(1, Mathf.Abs(angular)));
            if (deltaTime > 0) interval = Mathf.Max(2, Mathf.Round(interval / deltaTime)) * deltaTime;

            // One foot is planted in world space while the other swings. Deciding
            // the next step from actual drift also covers turning, sliding against
            // a wall and the final recovery step after releasing movement.
            if (stepping < 0)
            {
                float Drift(int i)
                {
                    // Choose the foot that will trail when the weight shifts.
                    // The farther boot at this instant can be the one just
                    // planted in front, especially while walking backwards.
                    var foot = frame.InverseTransformPoint(plant[i]);
                    float lane = i == 0 ? -foot.x : foot.x;
                    if (lane < .076f || lane > .5f) return 1f;
                    Vector3 v = foot - Stance(i) - local * .07f;
                    v.y = 0f;
                    return v.magnitude + Mathf.Abs(Mathf.DeltaAngle(heading[i], yaw)) * .002f;
                }
                float left = Drift(0), right = Drift(1);
                if (Mathf.Max(left, right) > .056f)
                {
                    bool first = Mathf.Abs(left - right) < .018f;
                    stepping = first && Mathf.Abs(local.x) > .3f ? (local.x > 0 ? 1 : 0)
                        : first ? 1 - last : left > right ? 0 : 1;
                    swingFrom = plant[stepping];
                    startYaw = heading[stepping];
                    stride = 0;
                    // The first step has no lead from the previous stride.
                    swingTime = first && pace > 1f ? Mathf.Min(interval, .27f / pace) : interval;
                    if (pace < .1f) swingTime = Mathf.Min(.195f, swingTime);
                    lift = Mathf.Clamp(.016f + pace * .013f + Mathf.Abs(local.z)*.01f, .022f, .085f);
                }
            }

            float rise = 0f, toe = 0f;
            if (stepping >= 0)
            {
                // When movement restarts mid-recovery the planted ankle can
                // run out of room before the travelling boot lands. Finish
                // the transfer while that support is still fixed in world space.
                var support = frame.InverseTransformPoint(plant[1-stepping]);
                var next = Quaternion.Euler(0,-turn,0) * (support - local*deltaTime);
                float lane = stepping == 0 ? next.x : -next.x;
                bool change = lane < .076f || lane > .5f || next.z < -.455f || next.z > .297f;
                // Releasing movement just before impact must not pull the
                // heel backwards. Land here, then gather in a separate step.
                bool coast = pace < .1f && lift > .03f && stride > .6f;
                // Even an emergency weight transfer has a lift and a landing.
                // Never slide a grounded foot straight to the new endpoint.
                float advance = Mathf.Max(deltaTime / swingTime, change ? .5f : 0f);
                stride = Mathf.Clamp01(stride + Mathf.Min(advance,.5f) + 1e-6f);
                float t = Mathf.SmoothStep(0f, 1f, stride);
                int i = stepping;
                float side = i == 0 ? -1 : 1;
                // Place the boot half a support ahead. A lateral transfer
                // needs a wider base so the next step can close without crossing.
                var landing = Stance(i) + local * (.5f * interval);
                float spread = Mathf.Abs(local.x) * interval;
                // Leave room to push back off after a short lateral stop.
                // The recovering foot need not pull all the way in at once.
                float brake = Mathf.Max(0, Mathf.Abs(sideLag) - Mathf.Abs(local.x) / 3f);
                landing.x += side * Mathf.Max(.105f * brake, .082f + spread * .5f - .145f);
                landing.z -= .048f * Mathf.Abs(local.z) / 3f;
                float lead = Mathf.Clamp(turnRate * (.5f * interval), -17, 17);
                landing = Quaternion.Euler(0,lead,0) * landing;
                var goal = frame.TransformPoint(landing) + velocity * (swingTime * (1 - stride));
                // An abrupt reversal changes the prediction immediately.
                // Do not snap an airborne boot across to the new endpoint.
                if (!coast)
                    plant[i] = Vector3.MoveTowards(plant[i], Vector3.Lerp(swingFrom, goal, t), 8f * deltaTime);
                heading[i] = Mathf.LerpAngle(startYaw, yaw + lead, t);
                rise = Mathf.Sin(stride * Mathf.PI);
                toe = lift * 160f * Mathf.Sin(stride * 2f * Mathf.PI) * (local.z / 3f);
                if (stride >= 1f)
                {
                    float distance = Vector3.Distance(swingFrom,plant[i]);
                    if (pace > .1f) Footfall = Mathf.InverseLerp(.09f,.95f,distance);
                    last = stepping;
                    stepping = -1;
                }
            }

            Vector3 Foot(int i)
            {
                Vector3 p = frame.InverseTransformPoint(plant[i]);
                // Guide only the travelling boot. The pelvis can pass over
                // the support briefly on a reversal without dragging it.
                float side = i == 0 ? -1f : 1f;
                p.x = side * Mathf.Clamp(side * p.x, i == stepping ? .07f : -.045f, .58f);
                p.z = Mathf.Clamp(p.z, -.54f, .39f);
                p.y = Ankle + (i == stepping ? rise * lift : 0);
                return p;
            }
            Vector3 a = Foot(0), b = Foot(1);
            // The controller's skin floats above the floor. Seat the soles
            // independently, including when straddling the robot platform.
            // Move only the visual rig, never the capsule or its camera.
            float floorA = FloorAt(a), floorB = FloorAt(b);
            float baseHeight = Mathf.Max(floorA,floorB);
            frame.localPosition = Vector3.up * baseHeight;
            a.y += floorA - baseHeight;
            b.y += floorB - baseHeight;
            float effort = Mathf.Max(speed.magnitude / 3f, Mathf.Abs(turnRate) / 235f);
            motion = Mathf.Clamp01(Mathf.Max(effort, rise * .52f));
            quietTime = motion > .1f ? 0 : quietTime + deltaTime;
            balance = Mathf.Lerp(balance, RestWeight(quietTime) * (1-motion), 1-Mathf.Exp(-5f*deltaTime));
            turnLag = Mathf.Lerp(turnLag, Mathf.Clamp(turnRate / 260f,-1,1), 1-Mathf.Exp(-12f*deltaTime));
            sideLag = Mathf.Lerp(sideLag, local.x / 3f, 1-Mathf.Exp(-13f*deltaTime));
            // Both arms share a single counter-swing. Let the wrists trail
            // a change in the support base by a fraction of a step.
            var separation = a - b - (Stance(0) - Stance(1));
            armTravel = Vector3.Lerp(armTravel, separation * motion, 1f - Mathf.Exp(-25f * deltaTime));
            sway = Mathf.Lerp(sway, (stepping == 0 ? 1 : -1) * rise * .019f + balance*.016f,
                1f - Mathf.Exp(-18f * deltaTime));
            float roll = (a.z - b.z - .038f) * 10f;
            float depth = -.118f - .080f*look + .062f*motion;
            // Both hip sockets settle together as weight arrives on a heel.
            // Reserve a slight knee bend even at the widest lateral planting.
            float Sink(Vector3 p, float x)
            {
                float dx = p.x - (sway + x), dz = p.z - depth;
                const float reach = Hip - Ankle;
                return Hip - p.y - Mathf.Sqrt(Mathf.Max(.25f, reach*reach - .002f - dx*dx - dz*dz));
            }
            float sink = Mathf.Max(Sink(a, -HalfHip), Sink(b, HalfHip));
            drop = Mathf.Max(sink, drop * Mathf.Exp(-6f * deltaTime));
            float breath = .002f * Mathf.Sin(clock * 1.64f) * (1 - Mathf.Clamp01(motion * 1.5f));
            var pelvis = new Vector3(sway, Hip - drop + breath, depth);
            bones[0].SetLocalPositionAndRotation(pelvis, Quaternion.Euler(-3f*look, -roll, -sway*60f));
            PoseLeg(0, a, pelvis, yaw, toe);
            PoseLeg(1, b, pelvis, yaw, toe);
        }

        float FloorAt(Vector3 ankle)
        {
            Vector3 start = frame.TransformPoint(ankle);
            float rootY = frame.parent.position.y;
            start.y = rootY + .12f;
            return Physics.Raycast(start,Vector3.down,out var hit,.34f,~(1 << frame.gameObject.layer),
                QueryTriggerInteraction.Ignore) && hit.normal.y > .75f ? hit.point.y - rootY : 0;
        }

        void PoseLeg(int i, Vector3 ankle, Vector3 pelvis, float yaw, float toe)
        {
            int bone = 1 + i * 3;
            float side = i == 0 ? -1 : 1;
            Vector3 hip = pelvis + Vector3.right * (HalfHip * side);
            Vector3 line = ankle - hip;
            Vector3 bend = Vector3.ProjectOnPlane(new Vector3(.12f * side, 0, 1), line).normalized;
            const float link = (Hip - Ankle) * .5f;
            var knee = (ankle + hip) * .5f + bend * Mathf.Sqrt(Mathf.Max(.0004f, link*link - .25f*line.sqrMagnitude));
            bones[bone].SetLocalPositionAndRotation(hip, Quaternion.FromToRotation(Vector3.down, knee - hip));
            bones[bone+1].SetLocalPositionAndRotation(knee, Quaternion.FromToRotation(Vector3.down, ankle - knee));
            float turn = Mathf.Clamp(Mathf.DeltaAngle(yaw, heading[i]), -28f, 28f);
            bones[bone+2].SetLocalPositionAndRotation(ankle, Quaternion.Euler(
                i == stepping ? toe : 0, side * 10f + turn, 0));
        }

        // A long pause on the supporting leg, a shorter one on the other,
        // then an easy two-foot stance. The feet stay planted throughout.
        public static float RestWeight(float seconds)
        {
            float t = seconds % 13.6f;
            if (t < 5.2f) return Mathf.SmoothStep(1,-.85f,(t-2.3f)/1.85f);
            if (t < 9.6f) return Mathf.SmoothStep(-.85f,.12f,(t-6.7f)/1.65f);
            return Mathf.SmoothStep(.12f,1,(t-10.8f)/1.9f);
        }

        // Build down from the shoulder. The elbow leads the wrist and the
        // palm follows the ulna, so a swing never changes the sleeve length.
        public float Hand(bool right, out Vector3 wrist, out Quaternion rotation, out Vector3 elbow,
            out Vector3 shoulder)
        {
            float side = right ? 1 : -1;
            float swing = side * Mathf.Clamp(armTravel.z * .43f, -.26f, .26f);
            float spread = -side * Mathf.Clamp(armTravel.x * .075f, -.036f, .015f);
            float shoulderTurn = side * turnLag;
            float rest = side * balance;
            float breath = Mathf.Sin(clock*1.64f + side*.20f);
            var socket = new Vector3(
                side*.231f + sway - sideLag*.009f,
                1.465f - drop*.62f - rest*.012f + .004f*breath,
                -.135f - look*.027f + swing*.070f + shoulderTurn*.021f - rest*.012f);
            float arc = .105f + swing + shoulderTurn*.063f - rest*.042f;
            float fold = .55f - rest*.074f + .011f*breath + .10f*motion;
            float lateral = .15f*side + spread + .022f*side*look - sideLag*.035f;
            var upper = new Vector3(lateral,-Mathf.Cos(arc),Mathf.Sin(arc)).normalized;
            float fore = arc + fold;
            var lower = new Vector3(.037f*side + spread - sideLag*.056f - turnLag*.044f,
                -Mathf.Cos(fore),Mathf.Sin(fore)).normalized;
            var forward = new Vector3(-side*.039f - sideLag*.086f - turnLag*.065f,
                -Mathf.Cos(fore-.236f),Mathf.Sin(fore-.236f));
            var back = new Vector3(side,0,.29f + .11f*rest + swing*.41f + .055f*side);
            rotation = frame.rotation * Quaternion.LookRotation(forward,back);
            shoulder = frame.TransformPoint(socket);
            elbow = shoulder + frame.TransformDirection(upper) * MasterGlove.UpperArm;
            wrist = elbow + frame.TransformDirection(lower) * MasterGlove.Forearm
                + rotation * Vector3.forward * MasterGlove.WristSeam;
            return .123f - .034f*rest + .049f*motion + .014f*Mathf.Sin(clock*1.64f + side*.64f);
        }

        public void Dispose()
        {
            if (skin) Object.Destroy(skin);
        }
    }
}
