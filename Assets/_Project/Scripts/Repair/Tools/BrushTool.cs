using UnityEngine;

namespace BORis
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class BrushTool : RepairTool
    {
        [SerializeField, Min(.001f), Tooltip("Ширина рабочей кромки щетины в метрах.")] float sweepWidth = .088f;
        [SerializeField, Min(.001f), Tooltip("Глубина касания кончиков щетины в метрах.")] float sweepDepth = .012f;
        [SerializeField] AudioClip scrubSound;
        [SerializeField] AudioClip sandSound, foldsSound;
        [SerializeField] Transform dustCleaning;
        [SerializeField, Min(0f)] float dustStopDelay = .08f;
        [SerializeField, Min(0f)] float dustSurfacePadding = .003f;
        [SerializeField, Range(0f, 90f)] float handleSurfaceAngle = 49f;
        [SerializeField, Min(.001f), Tooltip("Путь кисти до поворота кромки на 63% к новому направлению, в метрах.")] float turnDistance = .014f;
        [SerializeField, Range(0f, 35f), Tooltip("Свободный доворот относительно первого взмаха.")] float wristArc = 15f;
        [SerializeField, Range(0f, 90f)] float normalTransitionAngle = 25f;
        [SerializeField, Min(.001f)] float maxNormalTransitionDistance = .1f;
        [SerializeField, Range(90f, 180f)] float maxNormalTransitionAngle = 100f;
        AudioSource audioSource, bristleSound;
        ParticleSystem dustParticles;
        ParticleSystemRenderer dustRenderer;
        Material originalDust, warehouseDust;
        int originalCapacity;
        bool usingWarehouseDust;
        Camera view;
        RobotRepair repair;
        BrushBristles bristles;
        Vector3 brushUp, strokeAxis, firstTravel;
        float wrist;
        Vector3 surfaceAnchorPoint;
        Vector3 surfaceAnchorNormal;
        Vector2 surfacePointer;
        bool hasSurfaceAnchor;
        float airDepth;
        float previewDepth, releasedAt = float.NegativeInfinity;
        Quaternion releaseRotation = Quaternion.identity;
        float lastDustEmissionTime = float.NegativeInfinity;
        int queryMask;
        float loosePartReach;
        bool sweepingSand;
        readonly BrushDust brushDust = new();

        public DirtPatch Target { get; private set; }
        public override bool IsActive => repair != null;
        public bool HasContact { get; private set; }
        internal float ContactPressure => HasContact ? Mathf.Lerp(.25f, 1f, bristles.SupportedFraction) : 0;
        internal override Vector3 WorkPoint => transform.TransformPoint(bristles.Contact);
        public bool IsDustEmitting => dustParticles != null && dustParticles.isEmitting;
        public float DustStopDelay => dustStopDelay;

        protected override void Awake()
        {
            base.Awake();
            bristles = new BrushBristles(transform, sweepWidth, sweepDepth);
            brushDust.HalfWidth = sweepWidth * .5f;
            brushDust.HalfDepth = sweepDepth * .5f;
            audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = true;
            audioSource.spatialBlend = 0f;
            audioSource.clip = scrubSound;
            bristleSound = gameObject.AddComponent<AudioSource>();
            bristleSound.playOnAwake = false;
            bristleSound.loop = true;
            bristleSound.clip = scrubSound;
            if (dustCleaning == null) dustCleaning = transform.Find("DustCleaning");
            if (dustCleaning != null)
            {
                dustParticles = dustCleaning.GetComponentInChildren<ParticleSystem>(true);
                if (dustParticles != null)
                {
                    var main = dustParticles.main;
                    main.playOnAwake = false;
                    main.simulationSpace = ParticleSystemSimulationSpace.World;
                    dustRenderer = dustParticles.GetComponent<ParticleSystemRenderer>();
                    originalDust = dustRenderer.sharedMaterial;
                    originalCapacity = main.maxParticles;

                    // DustCleaning's forward axis follows the surface normal.
                    // Keep the emitter on that same axis so a cone cannot fire into the object.
                    dustParticles.transform.localRotation = Quaternion.identity;
                    var shape = dustParticles.shape;
                    shape.rotation = Vector3.zero;
                    dustParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        public bool Begin(RobotRepair robot, Camera camera, Vector2 pointer) =>
            Begin(robot, camera, pointer, 0f, false);

        protected override void Preview(Camera camera, Vector2 pointer)
        {
            // Only pose the bristles. Leave the stroke, its sampling history
            // and the target untouched until the button is actually pressed.
            Ray ray = camera.ScreenPointToRay(pointer);
            var player = camera.GetComponentInParent<PlayerController>();
            int mask = player ? ~(1 << player.gameObject.layer) : ~0;
            if (!Physics.Raycast(ray,out var hit,Reach,mask,QueryTriggerInteraction.Ignore))
            {
                if (previewDepth <= 0) { base.Preview(camera,pointer); return; }
                var air = camera.ScreenToWorldPoint(new Vector3(pointer.x,pointer.y,previewDepth));
                transform.position = air - transform.TransformVector(bristles.Contact);
                return;
            }
            // Aim at the flat panel rather than the screw's picking sphere.
            float lift = 0;
            if (hit.collider.GetComponentInParent<ScrewFastener>() is { BrushSurface: { } panel } screw
                && panel.TryGetComponent(out Collider face) && face.Raycast(ray,out var projected,Reach)
                && panel.AcceptsContact(projected.normal))
            {
                hit = projected;
                var offset = screw.transform.position - hit.point;
                if (!screw.IsRemoved)
                    lift = Mathf.SmoothStep(.014f + Vector3.Dot(offset,hit.normal),0,
                        Vector3.ProjectOnPlane(offset,hit.normal).magnitude/.038f);
            }
            var axis = Vector3.ProjectOnPlane(camera.transform.right,hit.normal);
            if (axis.sqrMagnitude < .000001f) axis = Vector3.ProjectOnPlane(camera.transform.up,hit.normal);
            var rest = Quaternion.LookRotation(hit.normal,axis) * Quaternion.Euler(handleSurfaceAngle,0,0);
            float elapsed = Time.time - releasedAt;
            transform.rotation = Quaternion.Slerp(releaseRotation,rest,Mathf.SmoothStep(0,1,elapsed/.16f));
            var tip = hit.point + hit.normal*(lift + .018f*Mathf.SmoothStep(0,1,elapsed/.09f));
            previewDepth = camera.WorldToScreenPoint(tip).z;
            transform.position = tip - transform.TransformVector(bristles.Contact);
        }

        // A detached part can be on the far side of a tray. Limit the
        // extension to its far edge for this stroke, preserving occlusion.
        internal bool Begin(RobotRepair robot, Camera camera, Vector2 pointer, float reach, bool sand)
        {
            End();
            if (robot == null || camera == null || !robot.isActiveAndEnabled || robot.IsTesting || robot.IsOnDriveStand) return false;
            repair = robot;
            loosePartReach = reach;
            sweepingSand = sand;
            SetDustStyle(robot.IsMira || sweepingSand);
            view = camera;
            var player = view.GetComponentInParent<PlayerController>();
            queryMask = player != null ? ~(1 << player.gameObject.layer) : ~0;
            SetColliders(false);
            Drag(pointer);
            if (!HasContact) { End(); return false; }
            return true;
        }

        public override void Drag(Vector2 pointer)
        {
            if (repair == null || !repair.isActiveAndEnabled || view == null || repair.IsTesting || repair.IsOnDriveStand) { End(); return; }
            DirtPatch previousTarget = Target;
            Target = null;
            Ray ray = view.ScreenPointToRay(pointer);
            float headLift = 0f;
            float reach = Mathf.Max(Reach, loosePartReach);
            HasContact = Physics.Raycast(ray, out RaycastHit hit, reach,
                queryMask, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<RobotRepair>() == repair;
            if (HasContact)
            {
                Target = hit.collider.GetComponent<DirtPatch>();
                // The generous picking sphere of a screw is for the screwdriver.
                // Bristles glide over its flat cap and continue the same panel stroke.
                if (!Target && hit.collider.GetComponentInParent<ScrewFastener>() is { BrushSurface: { } panel } screw
                    && panel.TryGetComponent(out Collider face) && face.Raycast(ray, out var onPanel, reach)
                    && panel.AcceptsContact(onPanel.normal))
                {
                    Target = panel;
                    hit = onPanel;
                    var offset = screw.transform.position - hit.point;
                    float distance = Vector3.ProjectOnPlane(offset, hit.normal).magnitude;
                    if (!screw.IsRemoved)
                        // Take the step in the fibres. Only the excess above
                        // their travel should lift the far end off the panel.
                        headLift = Mathf.SmoothStep(Mathf.Max(0,.002f + Vector3.Dot(offset, hit.normal)),
                            0, distance / .038f);
                }
                if (Target == null)
                    foreach (var patch in repair.DirtPatches)
                        if (patch.MatchesSurfaceHit(hit) && repair.CanClean(patch, out _)
                            && patch.TryGetComponent(out Collider surface) && surface.Raycast(ray, out var projected, reach))
                        { Target = patch; hit = projected; break; }
                if (Target != null && (!Target.AcceptsContact(hit.normal) || !repair.CanClean(Target, out _))) Target = null;
            }
            if (!HasContact)
            {
                LiftFromSurface(pointer, hit);
                return;
            }

            Vector3 hitNormal = hit.normal.normalized;
            float normalAngle = hasSurfaceAnchor
                ? Vector3.Angle(surfaceAnchorNormal, hitNormal)
                : 0f;
            bool changesSurface = hasSurfaceAnchor && normalAngle >= normalTransitionAngle;

            if (changesSurface && (normalAngle > maxNormalTransitionAngle
                || Vector3.Distance(surfaceAnchorPoint, hit.point) > maxNormalTransitionDistance))
            {
                LiftFromSurface(pointer, hit);
                return;
            }

            // A valid edge crossing starts a new stroke and a new tangent frame. This
            // prevents UV lines and the old movement direction from leaking across faces.
            if (changesSurface)
            {
                hasSurfaceAnchor = false;
                StopContactSound();
                StopDust();
            }

            if (!hasSurfaceAnchor || Target != previousTarget) brushDust.Reset();
            // Reproject the bristles while the view settles, but only the
            // player's pointer can scrub. Keep the new anchor for the next pass.
            bool moving = hasSurfaceAnchor && pointer != surfacePointer;
            Vector3 movement = moving ? Vector3.ProjectOnPlane(hit.point - surfaceAnchorPoint, hitNormal) : Vector3.zero;
            var previousAxis = brushUp;
            transform.rotation = SurfaceRotation(movement, hitNormal);
            var velocity = movement / Mathf.Max(Time.deltaTime, .0001f);
            Vector3 contactPoint = hit.point + hitNormal * headLift;
            bristles.Sweep(velocity, hitNormal, contactPoint, headLift, repair.Cover);
            transform.position = contactPoint - transform.TransformVector(bristles.Contact);
            bool samePatch = Target != null && Target == previousTarget && hasSurfaceAnchor;
            float cleaned = moving && samePatch
                ? Target.Sweep(surfaceAnchorPoint, hit.point, previousAxis, brushUp, turnDistance,
                    sweepWidth * .5f, sweepDepth * .5f) : 0;
            if (cleaned > 0 && Target.IsClean) WorkshopAudio.Play(WorkshopSound.CleanComplete, .16f);
            UpdateContactSound(velocity.magnitude, cleaned > 0);
            UpdateDust(samePatch, cleaned, hit.point, hitNormal);
            surfaceAnchorPoint = hit.point;
            surfaceAnchorNormal = hitNormal;
            surfacePointer = pointer;
            hasSurfaceAnchor = true;
        }

        void LiftFromSurface(Vector2 pointer, RaycastHit hit)
        {
            // Keep the tips under the cursor over the gap to the tray. Do
            // not connect the two strokes or put the brush behind a prop.
            if (hasSurfaceAnchor)
                airDepth = view.WorldToScreenPoint(surfaceAnchorPoint).z - .04f;
            if (airDepth > 0)
            {
                float depth = hit.collider ? Mathf.Min(airDepth, view.WorldToScreenPoint(hit.point).z - .04f) : airDepth;
                var tip = view.ScreenToWorldPoint(new Vector3(pointer.x, pointer.y, Mathf.Max(.3f, depth)));
                transform.position = tip - transform.TransformVector(bristles.Contact);
            }
            Target = null;
            HasContact = hasSurfaceAnchor = false;
            brushDust.Reset();
            StopContactSound();
            StopDust();
        }

        public override void End()
        {
            if (IsSelected && hasSurfaceAnchor)
            {
                releaseRotation = transform.rotation;
                releasedAt = Time.time;
            }
            else if (!IsSelected)
            {
                releasedAt = float.NegativeInfinity;
                previewDepth = 0;
            }
            Target = null;
            repair = null;
            loosePartReach = 0;
            sweepingSand = false;
            airDepth = 0;
            HasContact = hasSurfaceAnchor = false;
            brushDust.Reset();
            StopContactSound();
            StopDust();
            RestorePose();
        }

        void SetDustStyle(bool warehouse)
        {
            if (!dustParticles || usingWarehouseDust == warehouse) return;
            var main = dustParticles.main;
            var fade = dustParticles.colorOverLifetime;
            if (warehouse && !warehouseDust)
            {
                warehouseDust = Resources.Load<Material>("MiraSweep");
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(.7f, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(0, 1) });
                fade.color = gradient;
            }
            usingWarehouseDust = warehouse;
            main.maxParticles = warehouse ? 120 : originalCapacity;
            fade.enabled = warehouse;
            dustRenderer.sharedMaterial = warehouse ? warehouseDust : originalDust;
            brushDust.Configure(dustParticles, warehouse);
        }

        void UpdateContactSound(float speed, bool removedDirt)
        {
            // Friction follows the hand even on clean enamel. Only loose deposits
            // drive the louder layer, so returning over a track sounds different.
            float motion = Mathf.InverseLerp(.003f, .45f, speed);
            bool paper = Target && Target == repair.ShoulderDirt;
            bool folds = Target && Target == repair.FilterDirt;
            var texture = sweepingSand || (Target && Target == repair.ShelfDirt) ? sandSound
                : folds ? foldsSound : scrubSound;
            if (!texture) texture = scrubSound;
            float pitch = (paper ? .82f : folds ? .90f : 1f) * Mathf.Lerp(.9f, 1.08f, motion);
            float contact = .065f * Mathf.Sqrt(motion);
            if (texture == scrubSound)
            {
                // Avoid doubling the same recording on a plain panel.
                PlayLayer(audioSource, scrubSound, pitch, contact + (removedDirt ? .115f : 0));
                PlayLayer(bristleSound, scrubSound, pitch, 0);
            }
            else
            {
                PlayLayer(bristleSound, scrubSound, pitch, contact);
                PlayLayer(audioSource, texture, pitch, removedDirt ? .15f : 0);
            }
        }

        static void PlayLayer(AudioSource source, AudioClip clip, float pitch, float volume)
        {
            if (source.clip != clip) { source.Stop(); source.clip = clip; }
            if (!clip || (volume <= 0 && !source.isPlaying)) return;
            source.pitch = pitch;
            if (!source.isPlaying)
            {
                WorkshopMix.Set(source, 0);
                source.Play();
            }
            if (WorkshopMix.Fade(source, volume, 2.5f * Time.unscaledDeltaTime) <= 0) source.Stop();
        }

        void StopContactSound()
        {
            if (audioSource) audioSource.Stop();
            if (bristleSound) bristleSound.Stop();
        }

        void UpdateDust(bool samePatch, float cleaned, Vector3 point, Vector3 normal)
        {
            if (dustParticles == null) return;
            normal.Normalize();
            if (repair.IsMira || sweepingSand)
            {
                if (samePatch)
                    brushDust.Sweep(dustParticles, surfaceAnchorPoint, point, normal, transform.right,
                        sweepingSand ? WarehouseDust.Surface.Shelf : Target.Deposit, Target, cleaned);
                return;
            }
            dustCleaning.SetPositionAndRotation(
                point + normal * GetDustSurfaceOffset(normal),
                Quaternion.LookRotation(normal, view.transform.up));

            if (cleaned > 0)
            {
                lastDustEmissionTime = Time.time;
                if (!dustParticles.isEmitting)
                {
                    dustParticles.Play();
                    dustParticles.Emit(1);
                }
                return;
            }

            if (dustParticles.isEmitting && Time.time - lastDustEmissionTime >= dustStopDelay)
                StopDust();
        }

        Quaternion SurfaceRotation(Vector3 movement, Vector3 normal)
        {
            var axis = Vector3.ProjectOnPlane(brushUp, normal);
            if (!hasSurfaceAnchor || axis.sqrMagnitude < .000001f)
            {
                axis = Vector3.ProjectOnPlane(view.transform.right, normal);
                if (axis.sqrMagnitude < .000001f)
                    axis = Vector3.ProjectOnPlane(view.transform.up, normal);
                wrist = 0;
                strokeAxis = firstTravel = Vector3.zero;
            }
            brushUp = axis.normalized;
            // Both sides of the brush work. On the return pass only the
            // inclination of the wrist changes, never a half-turn of the grip.
            float distance = movement.magnitude;
            if (distance > .00001f)
            {
                var tangent = movement / distance;
                // The first pass sets the grip. A sideways nudge uses the end
                // of the block, without turning a return stroke into a fan.
                // Use the first few millimetres, so one pixel of hand jitter
                // at touchdown cannot lock the wrist for an entire pass.
                if (firstTravel.sqrMagnitude < .004f * .004f)
                {
                    firstTravel += movement;
                    strokeAxis = Vector3.Dot(brushUp, firstTravel) < 0 ? -firstTravel : firstTravel;
                }
                strokeAxis = Vector3.ProjectOnPlane(strokeAxis, normal).normalized;
                if (strokeAxis == Vector3.zero) strokeAxis = brushUp;
                float alignment = Vector3.Dot(strokeAxis, tangent);
                if (alignment < 0) tangent = -tangent;
                float angle = Mathf.Clamp(Vector3.SignedAngle(strokeAxis, tangent, normal), -wristArc, wristArc);
                angle *= Mathf.InverseLerp(.05f, .4f, Mathf.Abs(alignment));
                var desired = Quaternion.AngleAxis(angle, normal) * strokeAxis;
                brushUp = Vector3.Slerp(brushUp, desired, 1 - Mathf.Exp(-distance / turnDistance));
            }
            float lean = Mathf.Clamp(Vector3.Dot(brushUp, movement) / Mathf.Max(.0001f, Time.deltaTime * .42f), -1, 1);
            wrist = Mathf.Lerp(wrist, lean, 1 - Mathf.Exp(-22f * Time.deltaTime));
            return Quaternion.LookRotation(normal, brushUp) * Quaternion.Euler(handleSurfaceAngle + 6f * wrist, 0, 0);
        }

        // A leading end tuft sweeps roughly one tuft depth along a groove.
        // Blend to the entire edge on oblique and broad passes.
        internal static float WorkingHalfWidth(float halfWidth, float halfDepth, float lateral) =>
            Mathf.Lerp(halfWidth, Mathf.Min(halfWidth, halfDepth), Mathf.InverseLerp(.88f, .99f, Mathf.Abs(lateral)));

        float GetDustSurfaceOffset(Vector3 surfaceNormal)
        {
            var main = dustParticles.main;
            float maxSize = main.startSize3D
                ? Mathf.Max(main.startSizeX.constantMax, main.startSizeY.constantMax, main.startSizeZ.constantMax)
                : main.startSize.constantMax;
            Vector3 scale = dustParticles.transform.lossyScale;
            maxSize *= Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));

            float particleRadius = maxSize * .5f;
            if (dustRenderer == null || dustRenderer.renderMode != ParticleSystemRenderMode.Billboard)
                return dustSurfacePadding + particleRadius;

            // A view-facing particle only intersects the surface when it is seen at an angle.
            // Move its centre just far enough along the normal to keep its visible disk outside.
            float facing = Mathf.Clamp01(Mathf.Abs(Vector3.Dot(surfaceNormal, view.transform.forward)));
            float grazing = Mathf.Sqrt(1f - facing * facing);
            return dustSurfacePadding + particleRadius * grazing;
        }

        void StopDust()
        {
            if (dustParticles == null) return;
            dustParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            lastDustEmissionTime = float.NegativeInfinity;
        }

        void LateUpdate()
        {
            if (!HasContact) bristles.Release();
            brushDust.Tick(Time.deltaTime);
        }

        void OnDisable()
        {
            End();
            bristles?.Reset();
        }

        void OnDestroy()
        {
            brushDust.Dispose();
            bristles?.Dispose();
        }
    }
}
