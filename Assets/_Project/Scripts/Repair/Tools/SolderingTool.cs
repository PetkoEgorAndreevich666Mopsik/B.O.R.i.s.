using UnityEngine;

namespace BORis
{
    [RequireComponent(typeof(AudioSource))]
    public sealed partial class SolderingTool : RepairTool
    {
        [SerializeField] WorkshopSession session;
        [SerializeField] AudioClip solderSound;
        [SerializeField] ParticleSystem smoke;
        AudioSource audioSource;
        float workedUntil;
        Camera view;
        RobotRepair repair;
        float previousPosition;
        Vector2 previousPointer;
        int queryMask;

        internal void Bind(WorkshopSession owner) => session = owner;

        public bool IsAvailable => isActiveAndEnabled && session != null && session.isActiveAndEnabled && session.CanOfferSolderingOrders;
        public SolderJoint Target { get; private set; }
        public override bool IsActive => Target != null;
        public bool HasContact { get; private set; }
        public bool IsHeating => HasContact && Time.unscaledTime < workedUntil;

        protected override void Awake()
        {
            // RepairTool stores this pose for pickup and return.
            if (GetComponentInParent<Workbench>() is { } bench) FitRest(bench.transform);
            base.Awake();
            audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = true;
            audioSource.spatialBlend = 0f;
            if (solderSound == null) solderSound = Resources.Load<AudioClip>("WorkshopSounds/SolderLoop");
            audioSource.clip = solderSound;
            smoke = PrepareSmoke(smoke, transform, .022f);
            WorkshopMix.Set(audioSource, .22f);
        }

        internal static ParticleSystem PrepareSmoke(ParticleSystem puff, Transform parent, float size)
        {
            if (!puff)
            {
                var emitter = new GameObject("Пары припоя");
                emitter.transform.SetParent(parent,false);
                puff = emitter.AddComponent<ParticleSystem>();
            }
            puff.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = puff.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.48f,.78f);
            main.startSize = new ParticleSystem.MinMaxCurve(size*.72f,size);
            main.startSpeed = 0;
            main.startRotation = new ParticleSystem.MinMaxCurve(-1f,1f);
            main.startColor = new Color(.82f,.9f,.93f,.34f);
            var shape = puff.shape;
            shape.enabled = false;
            var emission = puff.emission;
            emission.rateOverTime = 13;
            var velocity = puff.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-size*.6f,size*.9f);
            velocity.y = new ParticleSystem.MinMaxCurve(size*4,size*6);
            velocity.z = new ParticleSystem.MinMaxCurve(-size*.4f,size*.4f);
            var growth = puff.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1f,AnimationCurve.EaseInOut(0,.35f,1,1.8f));
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
                new[] { new GradientAlphaKey(.3f,0), new GradientAlphaKey(1,.17f), new GradientAlphaKey(0,1) });
            var fade = puff.colorOverLifetime;
            fade.enabled = true;
            fade.color = gradient;
            puff.GetComponent<ParticleSystemRenderer>().sharedMaterial = Resources.Load<Material>("SolderVapor");
            return puff;
        }

        public bool Begin(SolderJoint joint, Camera camera, Vector2 pointer)
        {
            End();
            if (!IsAvailable || joint == null || camera == null) return false;
            repair = joint.GetComponentInParent<RobotRepair>();
            if (repair == null || !repair.CanSolder(joint, session, out _)) return false;
            Target = joint;
            view = camera;
            var player = view.GetComponentInParent<PlayerController>();
            queryMask = player != null ? ~(1 << player.gameObject.layer) : ~0;
            SetColliders(false);
            if (!HitsJoint(pointer,out _)) { End(); return false; }
            StartApproach(camera);
            Drag(pointer);
            return IsActive;
        }

        bool HitsJoint(Vector2 pointer, out RaycastHit hit) =>
            Physics.Raycast(view.ScreenPointToRay(pointer), out hit, Reach, queryMask, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponent<SolderJoint>() == Target;

        bool HasClearPath(Vector2 pointer, float position)
        {
            // A fast stroke can cross an obstruction even if both endpoints hit the joint.
            int steps = Mathf.CeilToInt(Mathf.Abs(position - previousPosition) * Target.SegmentCount * 2f);
            for (int i = 1; i < steps; i++)
                if (!HitsJoint(Vector2.Lerp(previousPointer, pointer, (float)i / steps), out _)) return false;
            return true;
        }

        public override void Drag(Vector2 pointer)
        {
            if (!IsAvailable || Target == null || repair == null || view == null || !repair.CanSolder(Target, session, out _)) { End(); return; }
            bool hadContact = HasContact;
            HasContact = false;
            if (!HitsJoint(pointer, out RaycastHit hit))
            {
                if (hadContact) StopHeating();
                // Lift the tip towards the camera while keeping its screen position under the cursor.
                Ray ray = view.ScreenPointToRay(pointer);
                float depth = hit.collider != null ? hit.distance : Vector3.Distance(ray.origin, Target.transform.position);
                transform.SetPositionAndRotation(ray.GetPoint(Mathf.Max(.12f, depth - .07f)),
                    Quaternion.LookRotation(-ray.direction, view.transform.up) * Quaternion.Euler(38f, 0f, -32f));
                return;
            }
            float position = Mathf.Clamp01(Target.PositionOnSeam(hit.point));
            Vector3 tip = Target.PointOnSeam(position) - Target.transform.forward * .006f;
            // Lay the barrel across the seam. Leave the tip and the next
            // unheated segment visible beyond the operator's left thumb.
            transform.SetPositionAndRotation(tip,
                Quaternion.LookRotation(hit.normal, view.transform.up) * Quaternion.Euler(53f, 0f, -51f));
            // Never bridge a stroke from the pickup click. The first sample
            // after landing establishes a new baseline at the actual tip.
            if (IsApproaching) return;
            HasContact = true;
            int added = 0;
            if (hadContact)
            {
                if (HasClearPath(pointer, position)) added = repair.SolderStroke(Target, session, previousPosition, position);
                else StopHeating();
            }
            if (Target.IsRepaired) { End(); return; }
            if (added > 0) workedUntil = Time.unscaledTime + .12f;
            bool heating = IsHeating;
            float level = WorkshopMix.Fade(audioSource, heating ? .18f : 0f, Time.unscaledDeltaTime * 2f);
            if (heating && solderSound != null && !audioSource.isPlaying) audioSource.Play();
            if (!heating && level <= 0f) audioSource.Stop();
            if (smoke != null)
            {
                smoke.transform.position = tip + hit.normal * .004f;
                smoke.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                if (!smoke.isEmitting) smoke.Play();
            }
            previousPosition = position;
            previousPointer = pointer;
        }

        void StopHeating()
        {
            workedUntil = 0f;
            if (smoke != null && smoke.isEmitting) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (audioSource != null) audioSource.Stop();
        }

        public override void End()
        {
            Target = null;
            repair = null;
            view = null;
            HasContact = false;
            StopHeating();
            RestorePose();
        }

        void OnDisable() => End();
    }
}
