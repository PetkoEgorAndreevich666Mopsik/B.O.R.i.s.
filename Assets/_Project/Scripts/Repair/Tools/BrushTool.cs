using UnityEngine;

namespace BORis
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class BrushTool : RepairTool
    {
        [SerializeField, Min(.001f), Tooltip("Половина ширины очищаемого следа в мировых единицах. Должна быть не меньше половины ширины щетины.")] float radius = .052f;
        [SerializeField] AudioClip scrubSound;
        [SerializeField] AudioClip sandSound, foldsSound;
        [SerializeField] Transform dustCleaning;
        [SerializeField, Min(0f)] float dustStopDelay = .08f;
        [SerializeField, Min(0f)] float dustSurfacePadding = .003f;
        [SerializeField, Range(0f, 90f)] float handleSurfaceAngle = 75f;
        [SerializeField, Min(0f)] float brushSurfaceOffset = .024f;
        [SerializeField, Min(0f)] float rotationSpeed = 720f;
        [SerializeField, Min(0f)] float rotationMovementThreshold = .002f;
        [SerializeField, Range(0f, 90f)] float normalTransitionAngle = 25f;
        [SerializeField, Min(.001f)] float maxNormalTransitionDistance = .1f;
        [SerializeField, Range(90f, 180f)] float maxNormalTransitionAngle = 100f;
        AudioSource audioSource;
        ParticleSystem dustParticles;
        ParticleSystemRenderer dustRenderer;
        Material originalDust, warehouseDust;
        int originalCapacity;
        bool usingWarehouseDust;
        Camera view;
        RobotRepair repair;
        bool hasPrevious;
        Vector3 previousContactPoint;
        Vector3 brushUp;
        bool hasContactPose;
        Vector3 surfaceAnchorPoint;
        Vector3 surfaceAnchorNormal;
        bool hasSurfaceAnchor;
        float lastDustEmissionTime = float.NegativeInfinity;
        int queryMask;
        float scrubUntil;
        float sweptDistance;

        public DirtPatch Target { get; private set; }
        public override bool IsActive => repair != null;
        public bool HasContact { get; private set; }
        public bool IsDustEmitting => dustParticles != null && dustParticles.isEmitting;
        public float DustStopDelay => dustStopDelay;

        protected override void Awake()
        {
            base.Awake();
            audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = true;
            audioSource.spatialBlend = 0f;
            audioSource.clip = scrubSound;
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

        public bool Begin(RobotRepair robot, Camera camera, Vector2 pointer)
        {
            End();
            if (robot == null || camera == null || !robot.isActiveAndEnabled || robot.IsTesting || robot.IsOnDriveStand) return false;
            repair = robot;
            SetDustStyle(robot.IsMira);
            sweptDistance = 0;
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
            HasContact = Physics.Raycast(ray, out RaycastHit hit, Reach,
                queryMask, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<RobotRepair>() == repair;
            if (HasContact)
            {
                Target = hit.collider.GetComponent<DirtPatch>();
                // The generous picking sphere of a screw is for the screwdriver.
                // Bristles glide over its flat cap and continue the same panel stroke.
                if (!Target && hit.collider.GetComponentInParent<ScrewFastener>() is { BrushSurface: { } panel } screw
                    && panel.TryGetComponent(out Collider face) && face.Raycast(ray, out var onPanel, Reach)
                    && panel.AcceptsContact(onPanel.normal))
                {
                    Target = panel;
                    hit = onPanel;
                    var offset = screw.transform.position - hit.point;
                    float distance = Vector3.ProjectOnPlane(offset, hit.normal).magnitude;
                    if (!screw.IsRemoved)
                        headLift = Mathf.SmoothStep(.014f + Vector3.Dot(offset, hit.normal), 0, distance / .038f);
                }
                if (Target == null)
                    foreach (var patch in repair.DirtPatches)
                        if (patch.MatchesSurfaceHit(hit) && repair.CanClean(patch, out _)
                            && patch.TryGetComponent(out Collider surface) && surface.Raycast(ray, out var projected, Reach))
                        { Target = patch; hit = projected; break; }
                if (Target != null && (!Target.AcceptsContact(hit.normal) || !repair.CanClean(Target, out _))) Target = null;
            }
            if (!HasContact)
            {
                // Empty space breaks the stroke before the brush can reach another face.
                hasPrevious = hasContactPose = hasSurfaceAnchor = false;
                audioSource.Stop();
                StopDust();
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
                Target = null;
                HasContact = false;
                hasPrevious = hasContactPose = hasSurfaceAnchor = false;
                audioSource.Stop();
                StopDust();
                return;
            }

            // A valid edge crossing starts a new stroke and a new tangent frame. This
            // prevents UV lines and the old movement direction from leaking across faces.
            if (changesSurface)
            {
                hasPrevious = hasContactPose = false;
                audioSource.Stop();
                StopDust();
            }

            transform.SetPositionAndRotation(
                hit.point + hitNormal * (brushSurfaceOffset + headLift),
                SurfaceRotation(hit.point, hitNormal));
            bool wasClean = Target == null || Target.IsClean;
            int cleaned = Target != null && Target == previousTarget && hasPrevious
                ? Target.CleanStroke(surfaceAnchorPoint, hit.point, radius) : 0;
            if (cleaned > 0)
            {
                scrubUntil = Time.unscaledTime + .1f;
                if (!wasClean && Target.IsClean) WorkshopAudio.Play(WorkshopSound.CleanComplete, .16f);
                AudioClip contact = Target == repair.ShelfDirt ? sandSound
                    : Target == repair.FilterDirt ? foldsSound : scrubSound;
                if (contact == null) contact = scrubSound;
                if (audioSource.clip != contact) { audioSource.Stop(); audioSource.clip = contact; }
                if (contact != null && !audioSource.isPlaying)
                {
                    audioSource.pitch = repair.IsMira && Target == repair.ShoulderDirt ? .84f : 1f;
                    WorkshopMix.Set(audioSource, 0f);
                    audioSource.Play();
                }
                UpdateDust(true, hit.point, hitNormal);
            }
            else
            {
                UpdateDust(false, hit.point, hitNormal);
            }
            float level = WorkshopMix.Fade(audioSource, Time.unscaledTime < scrubUntil ? .18f : 0f, Time.unscaledDeltaTime * 1.5f);
            if (level <= 0f) audioSource.Stop();
            surfaceAnchorPoint = hit.point;
            surfaceAnchorNormal = hitNormal;
            hasSurfaceAnchor = true;
            hasPrevious = true;
        }

        public override void End()
        {
            Target = null;
            repair = null;
            scrubUntil = 0f;
            hasPrevious = HasContact = hasContactPose = hasSurfaceAnchor = false;
            if (audioSource != null) audioSource.Stop();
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
        }

        void UpdateDust(bool removedDirt, Vector3 point, Vector3 normal)
        {
            if (dustParticles == null) return;
            normal.Normalize();
            if (repair.IsMira)
            {
                // Bristles spread a light cloud and flick larger grains to either side.
                // Distribute along the actual stroke, including at low frame rates.
                if (!removedDirt) return;
                Vector3 travel = point - surfaceAnchorPoint;
                sweptDistance += travel.magnitude;
                const float spacing = .0028f;
                int count = Mathf.FloorToInt(sweptDistance / spacing);
                sweptDistance -= count * spacing;
                count = Mathf.Min(count, 32);
                Vector3 direction = travel.normalized;
                Vector3 side = Vector3.Cross(normal, direction);
                float speed = Mathf.Clamp(travel.magnitude / Mathf.Max(.0001f, Time.deltaTime), .16f, .65f);
                for (int i = 0; i < count; i++)
                {
                    float scatter = Random.Range(-1f, 1f);
                    bool puff = Random.value < .24f;
                    // Finer dust hangs in the wake. Flecks struck by the tips
                    // leave ahead of the bristles, faster on a brisk pass.
                    bool flick = !puff && Random.value < .48f;
                    float kick = flick ? Random.Range(1.1f, 1.8f) : Random.Range(.16f, .52f);
                    Color tint = puff ? new Color(.45f, .31f, .18f, .38f)
                        : Random.value < .65f ? new Color(.34f, .21f, .11f, .88f) : new Color(.97f, .77f, .47f, .9f);
                    var grain = new ParticleSystem.EmitParams
                    {
                        position = point - travel * ((i + .5f) / count) + normal * .025f
                            + radius * ((flick ? .72f : 0f) * direction + .79f * scatter * side),
                        velocity = normal * Random.Range(.12f, .32f) + direction * (speed * kick)
                            + side * (.36f * scatter),
                        startSize = puff ? Random.Range(.065f, .112f) : Random.Range(.007f, .02f),
                        startLifetime = puff ? Random.Range(.34f, .57f) : Random.Range(.22f, .44f),
                        startColor = tint
                    };
                    dustParticles.Emit(grain, 1);
                }
                return;
            }
            dustCleaning.SetPositionAndRotation(
                point + normal * GetDustSurfaceOffset(normal),
                Quaternion.LookRotation(normal, view.transform.up));

            if (removedDirt)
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

        Quaternion SurfaceRotation(Vector3 point, Vector3 normal)
        {
            normal.Normalize();
            Vector3 cameraUp = Vector3.ProjectOnPlane(view.transform.up, normal);
            if (cameraUp.sqrMagnitude < .000001f)
                cameraUp = Vector3.ProjectOnPlane(view.transform.right, normal);
            cameraUp.Normalize();

            if (!hasContactPose)
            {
                brushUp = cameraUp;
                previousContactPoint = point;
                hasContactPose = true;
                return TiltFromSurface(Quaternion.LookRotation(normal, brushUp));
            }

            Vector3 currentUp = Vector3.ProjectOnPlane(brushUp, normal);
            if (currentUp.sqrMagnitude < .000001f) currentUp = cameraUp;
            else currentUp.Normalize();

            Vector3 movement = Vector3.ProjectOnPlane(point - previousContactPoint, normal);
            Vector3 targetUp = movement.sqrMagnitude >= rotationMovementThreshold * rotationMovementThreshold
                ? -movement.normalized
                : currentUp;

            float signedAngle = Vector3.SignedAngle(currentUp, targetUp, normal);
            float maxStep = rotationSpeed * Time.deltaTime;
            brushUp = Quaternion.AngleAxis(Mathf.Clamp(signedAngle, -maxStep, maxStep), normal) * currentUp;
            brushUp.Normalize();
            previousContactPoint = point;
            return TiltFromSurface(Quaternion.LookRotation(normal, brushUp));
        }

        Quaternion TiltFromSurface(Quaternion surfaceRotation) =>
            surfaceRotation * Quaternion.Euler(handleSurfaceAngle, 0f, 0f);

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

        void OnDisable() => End();
    }
}
