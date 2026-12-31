using UnityEngine;
using Finish = BORis.MiraMesh.Finish;

namespace BORis
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class WeldingTool : RepairTool
    {
        BorisMount target;
        Transform shoulderCover;
        Camera view;
        AudioSource hiss;
        Transform[] sparks;
        GameObject holder;
        Mesh torchMesh, cupMesh;
        Material[] finishes;
        int mask;
        Vector2 previous;
        float previousT;
        Vector3 freeTip, liftVelocity;
        float liftedAt = -1, descent, withdrawal;
        bool oriented;

        public override bool IsActive => target != null;
        public bool Contact { get; private set; }
        public BorisMount Target => target;

        internal static WeldingTool Install(Workbench bench, BorisMount model)
        {
            var existing = bench.GetComponentInChildren<WeldingTool>(true);
            if (existing)
            {
                existing.ShowCradle(true);
                return existing;
            }
            // The cup fits between the shaft guides and the brush clip. The
            // tool moves independently, with its tip 12 mm above the wood.
            var cradle = new GameObject("Welding cradle").transform;
            cradle.SetParent(bench.transform, false);
            cradle.localPosition = new(1.105f, 1.148f, -.68f);
            var torch = new GameObject("Welding torch").transform;
            torch.SetParent(cradle, false);
            torch.SetLocalPositionAndRotation(new Vector3(0,.012f,0), Quaternion.Euler(-8,0,0));
            // RepairTool.Awake records this local pose.
            var tool = torch.gameObject.AddComponent<WeldingTool>();
            tool.holder = cradle.gameObject;
            tool.Build(model);
            return tool;
        }

        internal void ShowCradle(bool visible)
        {
            if (holder && holder.activeSelf != visible) holder.SetActive(visible);
        }

        void Build(BorisMount model)
        {
            hiss = GetComponent<AudioSource>();
            hiss.playOnAwake = false;
            hiss.loop = true;
            WorkshopMix.Set(hiss, .12f);
            hiss.clip = Resources.Load<AudioClip>("WorkshopSounds/WeldLoop");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            finishes = new Material[(int)Finish.Brass+1];
            void Paint(Finish slot, Color color, float metal, float gloss)
            {
                var material = new Material(shader) { color = color, hideFlags = HideFlags.HideAndDontSave };
                material.SetFloat("_Metallic", metal);
                material.SetFloat("_Smoothness", gloss);
                finishes[(int)slot] = material;
            }
            Paint(Finish.Brass, new(.96f,.59f,.21f), .57f,.48f);
            Paint(Finish.Case, new(.24f,.41f,.43f), .2f,.42f);
            Paint(Finish.Rubber, new(.13f,.18f,.23f), .06f,.28f);
            Paint(Finish.Steel, new(.72f,.73f,.72f), .58f,.51f);

            // Rolled lip, insulated bore and recessed screws. The holder
            // stays on the rack, outside the moving tool's renderer tree.
            var cup = new MiraMesh();
            cup.Box(Finish.Case,0,0,82,57,-1,7,3);
            cup.Turn(Finish.Case,0,0,32,(28,7),(26,9),(23,11),(22,30),(24,32));
            cup.Turn(Finish.Steel,0,0,32,(24,32),(24,35),(23,36),(19,36),(18,35));
            cup.Turn(Finish.Rubber,0,0,32,(18,35),(16,29),(14,10.75f),(0,10.75f));
            for (int side=-1; side<=1; side+=2)
            {
                cup.Turn(Finish.Steel,side*33,0,12,(4,7),(4,8),(3,9),(0,9));
                cup.Print(Finish.Rubber,side*33,0,5,1,9.1f);
            }
            cupMesh = cup.Build(transform.parent,"Nozzle socket",finishes);

            // Dimensions in mm. Keep the contact pivot at the nozzle and
            // the 47 mm insulated barrel concentric with the grip.
            var body = new MiraMesh();
            body.Turn(Finish.Rubber,0,0,24,(.1f,6),(6,6),(6,0));
            body.Turn(Finish.Brass,0,0,24,(6,0),(9,0),(12.5f,8),(12.5f,69),(17,75),(17,82));
            body.Turn(Finish.Case,0,0,32,(17,80),(25,80),(29,86),(29,131),(27,136));
            body.Turn(Finish.Brass,0,0,32,(27,135),(32,135),(34.5f,138),(34.5f,151),(32,154),(22,154));
            body.Turn(Finish.Rubber,0,0,32,(22,153),(23.5f,162),(23.5f,274),(22,279),(18,282),(0,282));
            body.Turn(Finish.Steel,0,0,32,(23.5f,163),(24,164),(24,168),(23.5f,169));
            body.Turn(Finish.Brass,0,0,32,(14,282),(13,283),(0,283));
            torchMesh = body.Build(transform,"Torch",finishes);
            sparks = new Transform[5];
            for (int i = 0; i < sparks.Length; i++)
                sparks[i] = model.Piece(transform, "Spatter", Vector3.zero, new(.005f, .021f, .005f),
                    new Color(3f, 1.65f, .3f)).transform;
            StopEffects();
        }

        internal void Begin(BorisMount joint, Camera camera, Vector2 pointer)
        {
            if (joint == null || !joint.Seated || joint.Welded || camera == null) return;
            target = joint;
            shoulderCover = joint.IsShoulder ? joint.GetComponentInParent<RobotRepair>()?.Cover?.transform : null;
            view = camera;
            mask = ~(1 << camera.transform.root.gameObject.layer);
            if (!Hit(pointer,out _)) { End(); return; }
            StartApproach(camera);
            Drag(pointer);
        }

        bool Hit(Vector2 pointer, out RaycastHit hit) =>
            Physics.Raycast(view.ScreenPointToRay(pointer), out hit, Reach, mask, QueryTriggerInteraction.Ignore)
            && target.IsSocket(hit.collider);

        public override void Drag(Vector2 pointer)
        {
            if (!IsActive || view == null || !target.Seated || target.Welded) { End(); return; }
            bool connected = Contact;
            Contact = false;
            Vector3 side = view.transform.right;
            Vector3 up = view.transform.up;
            Ray ray = view.ScreenPointToRay(pointer);
            bool onSeam = Hit(pointer,out var hit);
            float t = onSeam ? target.Fraction(hit.point) : 0;
            var destination = onSeam ? target.Point(t) - target.Seam.forward * .014f
                : ray.GetPoint(Mathf.Max(.08f,Vector3.Distance(ray.origin,target.Seam.position)-.18f));

            // Only the unlit lift has inertia. Stop the arc on the actual
            // hit test, even while the nozzle is still leaving the groove.
            // A brief lift only needs a short return. A full excursion
            // towards the face needs room to turn back. Measure in seconds
            // so a high frame rate doesn't collapse the return into a snap.
            if (!onSeam && oriented && !IsApproaching)
            {
                if (liftedAt < 0) liftedAt = Time.time;
                descent = 0;
                freeTip = Vector3.SmoothDamp(freeTip,destination,ref liftVelocity,.078f);
            }
            else
            {
                if (liftedAt >= 0)
                {
                    float gap = Vector3.Distance(freeTip,destination);
                    float flight = Mathf.Min(.090f,.40f*(Time.time-liftedAt));
                    descent = Mathf.Min(flight,Mathf.Max(0,gap-.045f)/3.1f);
                    liftedAt = -1;
                }
                liftVelocity = Vector3.zero;
                freeTip = descent > Time.deltaTime
                    ? Vector3.Lerp(freeTip,destination,Time.deltaTime/descent) : destination;
                descent = Mathf.Max(0,descent-Time.deltaTime);
            }

            // Steer the heel around the moving nozzle. Limit the barrel
            // before fitting the glove so the wrist never has to break its
            // bend limit to keep up with a sudden change of aim.
            var aim = onSeam && descent == 0 ? view.transform.InverseTransformDirection(ray.direction)
                : view.transform.InverseTransformPoint(freeTip);
            float elevation = aim.y/aim.z;
            float rise = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.36f,elevation));
            // At the outer eye the barrel also needs to lie flatter, or
            // perspective carries the cuff past the right edge of the frame.
            float outside = rise*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,.52f,aim.x/aim.z));
            float slope = Mathf.Lerp(.42f,-.39f,rise) - .65f*outside
                - Mathf.SmoothStep(0,.28f,Mathf.InverseLerp(.36f,.55f,elevation));
            var attitude = Quaternion.LookRotation(-view.transform.forward, side + up * slope)
                * Quaternion.AngleAxis(Mathf.Lerp(19f,3f,outside), Vector3.right);
            float lag = Mathf.Lerp(90,10,rise)*(1-outside);
            float step = Mathf.Max(620*Time.deltaTime,Quaternion.Angle(transform.rotation,attitude)-lag);
            var rotation = oriented && !IsApproaching
                ? Quaternion.RotateTowards(transform.rotation,attitude,step) : attitude;
            // The last part of a fast descent can arrive before the barrel
            // has finished turning. Constrain the pose actually rendered.
            if (shoulderCover) rotation = ClearPanel(rotation);
            bool lifted = !onSeam || descent > 0;
            if (!lifted) withdrawal = 0;
            var tip = lifted ? ClearObstacles(rotation * Vector3.up) : freeTip;
            transform.SetPositionAndRotation(tip,rotation);
            oriented = true;
            if (lifted)
            {
                StopEffects();
                return;
            }

            if (IsApproaching) return;
            Contact = true;
            if (connected)
            {
                // Both endpoints can be visible on opposite sides of an obstruction.
                int samples = Mathf.CeilToInt(Mathf.Abs(t - previousT) * 24f);
                for (int j = 1; j < samples; j++)
                    if (!Hit(Vector2.Lerp(previous, pointer, (float)j / samples), out _))
                    {
                        connected = false;
                        break;
                    }
                if (connected) target.Stroke(previousT, t);
                if (target.Welded) { End(); return; }
            }
            previous = pointer;
            previousT = t;
            if (!hiss.isPlaying && hiss.clip != null) hiss.Play();
            for (int i = 0; i < sparks.Length; i++)
            {
                var spark = sparks[i];
                float age = Mathf.Repeat(Time.unscaledTime * 6f + .38f * i, 1f);
                Vector3 direction = (up - side * (.2f + .45f * i)).normalized;
                spark.gameObject.SetActive(age < .83f);
                spark.up = direction;
                spark.position = transform.position + direction * (.021f + .106f * age) - up * (.05f * age * age);
            }
        }

        Vector3 ClearObstacles(Vector3 shaft)
        {
            // Sweep from the eye along the *moving* tip ray. An obstruction
            // can catch the brass collar even when the nozzle ray is clear.
            // Only change depth, keeping both aim and the return timer intact.
            var eye = view.transform.position;
            var ray = freeTip - eye;
            float range = ray.magnitude;
            if (range < .001f) return freeTip;
            var direction = ray / range;
            float limit = range;
            void Sweep(float start, float end, float radius)
            {
                if (Physics.CapsuleCast(eye + shaft * start, eye + shaft * end, radius,
                        direction, out var hit, limit, mask, QueryTriggerInteraction.Ignore))
                    limit = Mathf.Max(0,hit.distance - .004f);
            }
            // Circumscribe the nozzle, flared collar and handle from Build.
            Sweep(.008f,.074f,.0135f);
            Sweep(.092f,.145f,.0355f);
            Sweep(.157f,.270f,.0245f);

            // Lift immediately at a hard edge, ease back as it clears.
            // Never feed the shortened distance into the free-flight spring.
            withdrawal = Mathf.Max(range - limit, withdrawal - 3.1f * Time.deltaTime);
            return freeTip - direction * Mathf.Min(withdrawal,Mathf.Max(0,range - view.nearClipPlane));
        }

        Quaternion ClearPanel(Quaternion attitude)
        {
            // Pivot at the nozzle. The grip sits 220 mm up the barrel.
            // Keep its 55 mm leather envelope above the 72 mm screw heads.
            // As the tip lifts off the seam, give the angle back to the eye.
            var normal = -shoulderCover.forward;
            float height = Vector3.Dot(freeTip-shoulderCover.position,normal);
            var shaft = attitude*Vector3.up;
            float rise = Vector3.Dot(shaft,normal);
            float required = Mathf.Min(.72f,(.141f-height)/.220f);
            if (rise >= required) return attitude;
            var tangent = Vector3.ProjectOnPlane(shaft,normal).normalized;
            var clear = tangent*Mathf.Sqrt(1-required*required) + normal*required;
            return Quaternion.FromToRotation(shaft,clear)*attitude;
        }

        void StopEffects()
        {
            if (hiss != null) hiss.Stop();
            if (sparks != null)
                foreach (var spark in sparks) spark.gameObject.SetActive(false);
        }

        public override void End()
        {
            oriented = false;
            liftedAt = -1;
            descent = withdrawal = 0;
            liftVelocity = Vector3.zero;
            target = null;
            shoulderCover = null;
            view = null;
            Contact = false;
            StopEffects();
            RestorePose();
        }

        void OnDisable()
        {
            if (IsActive) End();
        }

        void OnDestroy()
        {
            if (torchMesh) Destroy(torchMesh);
            if (cupMesh) Destroy(cupMesh);
            if (finishes != null)
                foreach (var material in finishes) if (material) Destroy(material);
        }
    }
}
