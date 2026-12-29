using UnityEngine;

namespace BORis
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class ScrewdriverTool : RepairTool
    {
        [SerializeField, Min(1f)] float deadZone = 12f;
        [SerializeField] AudioClip turnSound;
        [SerializeField] AudioClip stopSound;
        AudioSource audioSource;
        Camera view;
        MasterPresence master;
        System.Func<ScrewFastener, float, float> turn;
        Transform slot;
        Vector2 previousOffset;
        bool hasPrevious;
        float autoDirection, initialTightness;

        public ScrewFastener Target { get; private set; }
        public bool IsTurning => Target != null;
        public override bool IsActive => IsTurning;
        public float ActionProgress => Target == null ? 0f : autoDirection < 0f
            ? 1f - Target.Tightness / Mathf.Max(initialTightness, .001f)
            : (Target.Tightness - initialTightness) / Mathf.Max(1f - initialTightness, .001f);

        protected override void Awake()
        {
            base.Awake();
            audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = true;
            audioSource.spatialBlend = 0f;
            audioSource.clip = turnSound;
        }

        public bool Begin(ScrewFastener screw, Camera camera, Vector2 pointer)
        {
            var repair = screw ? screw.GetComponentInParent<RobotRepair>() : null;
            if (repair && repair.CanTurn(screw, out _)) return Begin(screw, camera, pointer, repair.Turn);
            End();
            return false;
        }

        // Each assembly decides access and records the turn. The driver owns the
        // gesture, spindle speed, travel, tool pose and tactile feedback for all of them.
        internal bool Begin(ScrewFastener screw, Camera camera, Vector2 pointer,
            System.Func<ScrewFastener, float, float> turnInAssembly)
        {
            End();
            if (!screw || !screw.isActiveAndEnabled || screw.IsRemoved || !camera || turnInAssembly == null)
                return false;
            turn = turnInAssembly;
            Target = screw;
            autoDirection = !screw.IsTight && screw.IsTightening ? 1f : -1f;
            initialTightness = screw.Tightness;
            // Cover screws nest their slot under the head. Drive screws use a direct child.
            slot = screw.transform.Find("ScrewSlot") ?? screw.transform.Find("ScrewHead/ScrewSlot") ?? screw.transform;
            view = camera;
            master = camera.GetComponentInParent<MasterPresence>();
            SetColliders(false);
            previousOffset = pointer - (Vector2)view.WorldToScreenPoint(screw.transform.position);
            hasPrevious = previousOffset.sqrMagnitude >= deadZone * deadZone;
            FollowScrew();
            return true;
        }

        public override void Drag(Vector2 pointer)
        {
            if (Target == null || !Target.isActiveAndEnabled || Target.IsRemoved) { End(); return; }
            Vector2 offset = pointer - (Vector2)view.WorldToScreenPoint(Target.transform.position);
            if (offset.sqrMagnitude < deadZone * deadZone)
            {
                hasPrevious = false;
                if (audioSource.loop) audioSource.Stop();
                return;
            }
            float degrees = hasPrevious ? -Vector2.SignedAngle(previousOffset, offset) : 0f;
            previousOffset = offset;
            hasPrevious = true;
            // Ignore pointer warps; resetting the baseline lets the next real stroke continue.
            if (Mathf.Abs(degrees) > 90f) degrees = 0f;
            ApplyTurn(degrees);
            // The screw moves toward the camera; don't count that movement as a reverse gesture.
            if (Target != null)
                previousOffset = pointer - (Vector2)view.WorldToScreenPoint(Target.transform.position);
        }

        public void Scroll(float amount, Vector2 pointer)
        {
            if (Target == null || !float.IsFinite(amount) || amount == 0f) return;
            // Scroll is an impulse, not a rate; use the wheel direction across mouse delta units.
            ApplyTurn(Mathf.Sign(amount) * 45f);
            if (Target == null) return;
            previousOffset = pointer - (Vector2)view.WorldToScreenPoint(Target.transform.position);
            hasPrevious = previousOffset.sqrMagnitude >= deadZone * deadZone;
        }

        // Capture the screw on press, but apply no torque (or loop sound)
        // until the visible blade is in the slot. Releasing cancels the reach.
        // The two-turn action still fits a roughly one-second hold.
        internal void HoldFromInput(float deltaTime)
        {
            if (master && master.isActiveAndEnabled)
            {
                if (!master.DriverSeated(this)) return;
                Hold(deltaTime * 1.5f);
            }
            else Hold(deltaTime);
        }

        public void Hold(float deltaTime)
        {
            if (Target == null || !float.IsFinite(deltaTime) || deltaTime <= 0f) return;
            ScrewFastener screw = Target;
            ApplyTurn(autoDirection * 900f * deltaTime);
            if (Target != null && autoDirection > 0f && screw.IsTight) End();
        }

        void ApplyTurn(float degrees)
        {
            ScrewFastener target = Target;
            float applied = turn(target, degrees);
            if (Mathf.Abs(applied) > .001f)
            {
                bool reachedEnd = target.IsRemoved || target.IsTight;
                if (reachedEnd || !audioSource.loop) audioSource.Stop();
                audioSource.loop = !reachedEnd;
                audioSource.clip = reachedEnd ? stopSound : turnSound;
                if (reachedEnd)
                {
                    // The tip lifts out lightly. A seated screw stops against the palm.
                    audioSource.pitch = target.IsRemoved ? 1.12f : .87f;
                    WorkshopMix.Set(audioSource, target.IsRemoved ? .43f : .65f);
                }
                else
                {
                    audioSource.pitch = applied < 0 ? .98f : 1.04f;
                    float speed = Mathf.Abs(applied) / Mathf.Max(Time.unscaledDeltaTime, .001f);
                    float pressure = Mathf.SmoothStep(.78f, 1f, target.Tightness);
                    WorkshopMix.Set(audioSource, Mathf.Clamp(speed / 360f, .12f, .45f) * pressure);
                }
                if (audioSource.clip != null && !audioSource.isPlaying) audioSource.Play();
            }
            else if (audioSource.loop) audioSource.Stop();
            if (target.IsRemoved) End();
            else FollowScrew();
        }

        void FollowScrew()
        {
            // The blade is at the model origin. The slot already carries both rotation and axial travel.
            transform.SetPositionAndRotation(slot.position, slot.rotation);
        }

        public override void End()
        {
            Target = null;
            master = null;
            turn = null;
            slot = null;
            hasPrevious = false;
            if (audioSource != null && audioSource.loop) audioSource.Stop();
            RestorePose();
        }

        void OnDisable() => End();
    }
}
