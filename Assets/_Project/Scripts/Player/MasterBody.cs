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
        int stepping = -1, last;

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
            ResetFeet();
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

        void ResetFeet()
        {
            previous = frame.position;
            previousYaw = frame.eulerAngles.y;
            stepping = -1;
            speed = Vector3.zero;
            sway = 0f;
            for (int i = 0; i < 2; i++)
            {
                plant[i] = frame.TransformPoint(Stance(i));
                heading[i] = previousYaw;
            }
        }

        public void Tick(float deltaTime, float pitch)
        {
            clock += deltaTime;
            look = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(35, 80, pitch));
            float yaw = frame.eulerAngles.y;
            Vector3 delta = frame.position - previous;
            delta.y = 0f;
            if (deltaTime > .20f || delta.magnitude > .09f + deltaTime * 5f
                || Mathf.Abs(Mathf.DeltaAngle(previousYaw, yaw)) > 65f)
            {
                ResetFeet();
                delta = Vector3.zero;
            }
            previous = frame.position;
            previousYaw = yaw;
            if (deltaTime > 0f)
                speed = Vector3.Lerp(speed, delta / deltaTime, 1f - Mathf.Exp(-28f * deltaTime));

            // One foot is planted in world space while the other swings. Deciding
            // the next step from actual drift also covers turning, sliding against
            // a wall and the final recovery step after releasing movement.
            if (stepping < 0)
            {
                float Drift(int i)
                {
                    Vector3 v = frame.InverseTransformPoint(plant[i]) - Stance(i);
                    v.y = 0f;
                    return v.magnitude + Mathf.Abs(Mathf.DeltaAngle(heading[i], yaw)) * .002f;
                }
                float left = Drift(0), right = Drift(1);
                if (Mathf.Max(left, right) > .056f)
                {
                    stepping = Mathf.Abs(left - right) < .018f ? 1 - last : left > right ? 0 : 1;
                    swingFrom = plant[stepping];
                    startYaw = heading[stepping];
                    stride = 0;
                    swingTime = Mathf.Lerp(.178f, .222f, Mathf.Clamp01(speed.magnitude * .45f));
                    lift = Mathf.Clamp(.015f + speed.magnitude * .024f, .023f, .087f);
                }
            }

            float rise = 0f, toe = 0f;
            if (stepping >= 0)
            {
                stride = Mathf.Clamp01(stride + deltaTime / swingTime);
                float t = Mathf.SmoothStep(0f, 1f, stride);
                Vector3 ahead = Vector3.ClampMagnitude(speed, 3.2f) * (swingTime * (1.48f - stride));
                int i = stepping;
                plant[i] = Vector3.Lerp(swingFrom, frame.TransformPoint(Stance(i)) + ahead, t);
                heading[i] = Mathf.LerpAngle(startYaw, yaw, t);
                rise = Mathf.Sin(stride * Mathf.PI);
                toe = lift * 160f * Mathf.Sin(stride * 2f * Mathf.PI);
                if (stride >= 1f) { last = stepping; stepping = -1; }
            }

            Vector3 Foot(int i)
            {
                Vector3 p = frame.InverseTransformPoint(plant[i]);
                // Keep a separate lane for each boot during abrupt reversals.
                p.x = (i == 0 ? -1f : 1f) * Mathf.Clamp(i == 0 ? -p.x : p.x, .076f, .33f);
                p.z = Mathf.Clamp(p.z, -.421f, .297f);
                p.y = Ankle + (i == stepping ? rise * lift : 0);
                return p;
            }
            Vector3 a = Foot(0), b = Foot(1);
            sway = Mathf.Lerp(sway, (stepping == 0 ? 1 : -1) * rise * .019f,
                1f - Mathf.Exp(-18f * deltaTime));
            float roll = (a.z - b.z - .038f) * 10f;
            float dip = Mathf.Max(0f, Mathf.Max(a.z, b.z) + .025f);
            var pelvis = new Vector3(sway, Hip - .69f*dip*dip + .002f*Mathf.Sin(clock*2.2f),
                -.118f - .080f*look);
            bones[0].SetLocalPositionAndRotation(pelvis, Quaternion.Euler(-3f*look, -roll, -sway*60f));
            PoseLeg(0, a, pelvis, yaw, toe);
            PoseLeg(1, b, pelvis, yaw, toe);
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

        public void Hand(bool right, out Vector3 wrist, out Quaternion rotation, out Vector3 elbow)
        {
            float side = right ? 1 : -1;
            Vector3 ankle = bones[right ? 6 : 3].localPosition;
            float swing = Mathf.Clamp((Stance(right ? 1 : 0).z - ankle.z) * .46f, -.13f, .15f);
            float breathe = Mathf.Sin(clock * 2.2f + side) * .004f;
            float lag = Mathf.Clamp(Vector3.Dot(frame.forward,speed),-3,3)*.004f;
            var w = new Vector3(side * (.292f + look * .018f) + sway,
                .889f + .48f * Mathf.Abs(swing) + breathe + side*.006f,
                .036f + swing + .026f * look + breathe - lag + side*.008f);
            var e = new Vector3(side * .285f + sway, 1.144f + breathe, -.193f + .55f*swing);
            wrist = frame.TransformPoint(w);
            elbow = frame.TransformPoint(e);
            rotation = frame.rotation * Quaternion.LookRotation(
                new Vector3(side*.04f, -1, .32f + 1.33f*swing - 3*lag),
                new Vector3(side, 0f, .53f + .035f*side + .8f*swing));
        }

        public void Dispose()
        {
            if (skin) Object.Destroy(skin);
        }
    }
}
