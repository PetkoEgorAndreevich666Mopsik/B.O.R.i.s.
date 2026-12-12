using UnityEngine;

namespace BORis
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class SolderingTool : RepairTool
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
            base.Awake();
            audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = true;
            audioSource.spatialBlend = 0f;
            if (solderSound == null) solderSound = Resources.Load<AudioClip>("WorkshopSounds/SolderLoop");
            audioSource.clip = solderSound;
            if (smoke != null) smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            audioSource.volume = .22f;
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
            Drag(pointer);
            if (!HasContact) { End(); return false; }
            WorkshopAudio.Play(WorkshopSound.ToolPickUp, .13f, transform.position);
            return true;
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
            HasContact = HitsJoint(pointer, out RaycastHit hit);
            if (!HasContact)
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
            transform.SetPositionAndRotation(tip,
                Quaternion.LookRotation(hit.normal, view.transform.up) * Quaternion.Euler(60f, 0f, -25f));
            int added = 0;
            if (hadContact)
            {
                if (HasClearPath(pointer, position)) added = repair.SolderStroke(Target, session, previousPosition, position);
                else StopHeating();
            }
            if (Target.IsRepaired) { End(); return; }
            if (added > 0) workedUntil = Time.unscaledTime + .12f;
            bool heating = IsHeating;
            audioSource.volume = Mathf.MoveTowards(audioSource.volume, heating ? .18f : 0f, Time.unscaledDeltaTime * 2f);
            if (heating && solderSound != null && !audioSource.isPlaying) audioSource.Play();
            if (!heating && audioSource.volume <= 0f) audioSource.Stop();
            if (smoke != null)
            {
                smoke.transform.position = tip + hit.normal * .004f;
                smoke.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                if (heating && !smoke.isPlaying) smoke.Play();
                else if (!heating) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            previousPosition = position;
            previousPointer = pointer;
        }

        void StopHeating()
        {
            workedUntil = 0f;
            if (smoke != null) smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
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
