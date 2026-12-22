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
        BrushBristles bristles;
        Vector3 brushUp;
        float wrist;
        Vector3 surfaceAnchorPoint;
        Vector3 surfaceAnchorNormal;
        bool hasSurfaceAnchor;
        float airDepth;
        float lastDustEmissionTime = float.NegativeInfinity;
        int queryMask;
        float scrubUntil;
        float loosePartReach;
        bool sweepingSand;
        readonly BrushDust brushDust = new();

        public DirtPatch Target { get; private set; }
        public override bool IsActive => repair != null;
        public bool HasContact { get; private set; }
        public bool IsDustEmitting => dustParticles != null && dustParticles.isEmitting;
        public float DustStopDelay => dustStopDelay;

        protected override void Awake()
        {
            base.Awake();
            bristles = new BrushBristles(transform, sweepWidth, sweepDepth);
            brushDust.HalfWidth = sweepWidth * .5f;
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

        public bool Begin(RobotRepair robot, Camera camera, Vector2 pointer) =>
            Begin(robot, camera, pointer, 0f, false);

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
            brushDust.Reset();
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
                        headLift = Mathf.SmoothStep(.014f + Vector3.Dot(offset, hit.normal), 0, distance / .038f);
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
                audioSource.Stop();
                StopDust();
            }

            if (!hasSurfaceAnchor || Target != previousTarget) brushDust.Reset();
            Vector3 movement = hasSurfaceAnchor ? Vector3.ProjectOnPlane(hit.point - surfaceAnchorPoint, hitNormal) : Vector3.zero;
            var previousAxis = brushUp;
            transform.rotation = SurfaceRotation(movement, hitNormal);
            bristles.Sweep(movement / Mathf.Max(Time.deltaTime, .0001f), hitNormal);
            // Keep the flexed tips under the pointer. The FBX pivot sits
            // several centimetres behind the contact line on the panel.
            transform.position = hit.point + hitNormal * headLift - transform.TransformVector(bristles.Contact);
            bool wasClean = Target == null || Target.IsClean;
            int cleaned = Target != null && Target == previousTarget && hasSurfaceAnchor
                ? Target.Sweep(surfaceAnchorPoint, hit.point, previousAxis, brushUp, turnDistance,
                    sweepWidth * .5f, sweepDepth * .5f) : 0;
            if (cleaned > 0)
            {
                scrubUntil = Time.unscaledTime + .1f;
                if (!wasClean && Target.IsClean) WorkshopAudio.Play(WorkshopSound.CleanComplete, .16f);
                AudioClip contact = sweepingSand || Target == repair.ShelfDirt ? sandSound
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
            scrubUntil = 0;
            audioSource.Stop();
            StopDust();
        }

        public override void End()
        {
            Target = null;
            repair = null;
            loosePartReach = 0;
            sweepingSand = false;
            scrubUntil = 0f;
            airDepth = 0;
            HasContact = hasSurfaceAnchor = false;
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
            brushDust.Configure(dustParticles, warehouse);
        }

        void UpdateDust(bool removedDirt, Vector3 point, Vector3 normal)
        {
            if (dustParticles == null) return;
            normal.Normalize();
            if (repair.IsMira || sweepingSand)
            {
                if (removedDirt)
                    brushDust.Sweep(dustParticles, surfaceAnchorPoint, point, normal, transform.right,
                        sweepingSand ? WarehouseDust.Surface.Shelf : Target.Deposit);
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

        Quaternion SurfaceRotation(Vector3 movement, Vector3 normal)
        {
            var axis = Vector3.ProjectOnPlane(brushUp, normal);
            if (!hasSurfaceAnchor || axis.sqrMagnitude < .000001f)
            {
                axis = Vector3.ProjectOnPlane(view.transform.right, normal);
                if (axis.sqrMagnitude < .000001f)
                    axis = Vector3.ProjectOnPlane(view.transform.up, normal);
                wrist = 0;
            }
            brushUp = axis.normalized;
            // Both sides of the brush work. On the return pass only the
            // inclination of the wrist changes, never a half-turn of the grip.
            float distance = movement.magnitude;
            if (distance > .00001f)
            {
                var tangent = movement / distance;
                if (Vector3.Dot(brushUp, tangent) < 0) tangent = -tangent;
                brushUp = Vector3.Slerp(brushUp, tangent, 1 - Mathf.Exp(-distance / turnDistance));
            }
            float lean = Mathf.Clamp(Vector3.Dot(brushUp, movement) / Mathf.Max(.0001f, Time.deltaTime * .42f), -1, 1);
            wrist = Mathf.Lerp(wrist, lean, 1 - Mathf.Exp(-22f * Time.deltaTime));
            return Quaternion.LookRotation(normal, brushUp) * Quaternion.Euler(handleSurfaceAngle + 6f * wrist, 0, 0);
        }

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
        }

        void OnDisable()
        {
            End();
            bristles?.Reset();
        }

        void OnDestroy() => bristles?.Dispose();
    }
}
