using UnityEngine;

namespace BORis
{
    public enum RepairPartKind { Cover, Drive }
    public enum DriveTestResult { NotTested, Smooth, Interrupted }

    public sealed class RepairPart : MonoBehaviour
    {
        [SerializeField] RepairPartKind kind;
        [SerializeField] string displayName;
        [SerializeField] bool faulty;
        [SerializeField] bool installed = true;
        [SerializeField] Transform installationAnchor;
        [SerializeField] Transform trayAnchor;
        [SerializeField] AudioClip releaseSound;
        ScrewFastener[] screws;
        Rigidbody body;
        Rigidbody[] queryBodies;
        Vector3[] queryLocalPositions;
        Quaternion[] queryLocalRotations;
        Collider tableSurface;
        Vector3 holdPosition;
        Quaternion holdRotation;
        AudioSource audioSource;
        AudioSource railAudio;
        float nextImpact;

        public RepairPartKind Kind => kind;
        bool OnMira => GetComponentInParent<RobotRepair>()?.IsMira == true;
        WorkshopSound Landing => kind == RepairPartKind.Cover ? WorkshopSound.LidInTray : WorkshopSound.ModuleOnMat;
        public string DisplayName => displayName;
        public bool Faulty => faulty;
        public bool IsInstalled => installed;
        public Transform InstallationAnchor => installationAnchor;
        public Transform TrayAnchor => trayAnchor;
        public ScrewFastener[] Screws => screws;
        public bool IsReleased { get; private set; }
        internal float GuideDepth { get; private set; }
        float slide;
        bool springGap;
        Vector3 pivot;
        Quaternion tilt = Quaternion.identity;
        internal const float RailLength = .14f;
        internal const float RailGap = .082f;
        internal const float SeatingTolerance = .006f;
        internal static Vector3 RailOffset(float depth, bool spring = false)
        {
            // Only the screw pops the lid out. Both directions and all regrips
            // use the same ramp once the tab has entered the guide.
            float stroke = depth * RailLength;
            float gap = stroke < SeatingTolerance && !spring
                ? .035f * (stroke / SeatingTolerance)
                : Mathf.Lerp(.035f, RailGap, Mathf.InverseLerp(SeatingTolerance, .035f, stroke));
            return new Vector3(0f, -stroke, -gap);
        }

        internal void RestoreGuide(float depth, bool released)
        {
            RailMotion(0);
            GuideDepth = depth;
            IsReleased = released;
            PreviewGuide(depth, default, Quaternion.identity, released && depth == 0f);
        }

        // Sliding is a process, not a one-shot that continues after the hand stops.
        internal void RailMotion(float distance)
        {
            if (distance < .0001f)
            {
                if (railAudio && railAudio.isPlaying) railAudio.Stop();
                return;
            }
            if (!railAudio)
            {
                railAudio = gameObject.AddComponent<AudioSource>();
                railAudio.playOnAwake = false;
                railAudio.loop = true;
                railAudio.spatialBlend = .8f;
                railAudio.clip = Resources.Load<AudioClip>("WorkshopSounds/HingeMotion");
            }
            float speed = Mathf.Clamp01(distance / Mathf.Max(.001f, Time.deltaTime) / .55f);
            WorkshopMix.Set(railAudio, .06f + .11f * speed);
            railAudio.pitch = .82f + .4f * speed;
            if (!railAudio.isPlaying) railAudio.Play();
        }

        // Preview poses follow the socket even when the workbench turns the robot.
        // Only the last supported position belongs in the save.
        internal void PreviewGuide(float depth, Vector3 pin, Quaternion rotation, bool spring = false)
        {
            slide = depth;
            springGap = spring;
            pivot = pin;
            tilt = rotation;
            SynchronizePhysicsPose();
        }
        public bool IsDragging { get; private set; }
        public bool IsSupported { get; private set; }
        public bool IsStowing { get; private set; }
        public Rigidbody Body => body;
        internal float ExtractionDistance => kind == RepairPartKind.Cover ? .34f : .28f;
        internal Pose PickupPose { get; private set; }
        public DriveTestResult StandResult { get; internal set; }
        public bool WasInitiallyInstalled { get; private set; }
        public string DriveIdentity => WasInitiallyInstalled ? "Исходный привод" : "Запасной привод";
        public string StandObservation => StandResult == DriveTestResult.Interrupted ? "вращение прерывается, вал заедает"
            : StandResult == DriveTestResult.Smooth ? "вал вращается равномерно" : "на стенде не проверен";

        void Awake()
        {
            WasInitiallyInstalled = installed;
            screws = GetComponentsInChildren<ScrewFastener>();
            // Keep non-convex cleaning meshes as UV ray targets, outside the dynamic compound.
            var surfaces = GetComponentsInChildren<MeshCollider>();
            queryBodies = new Rigidbody[surfaces.Length];
            queryLocalPositions = new Vector3[surfaces.Length];
            queryLocalRotations = new Quaternion[surfaces.Length];
            for (int i = 0; i < surfaces.Length; i++)
            {
                queryLocalPositions[i] = transform.InverseTransformPoint(surfaces[i].transform.position);
                queryLocalRotations[i] = Quaternion.Inverse(transform.rotation) * surfaces[i].transform.rotation;
                var query = surfaces[i].GetComponent<Rigidbody>();
                if (query == null) query = surfaces[i].gameObject.AddComponent<Rigidbody>();
                query.isKinematic = true;
                query.useGravity = false;
                query.interpolation = RigidbodyInterpolation.None;
                query.excludeLayers = ~0;
                queryBodies[i] = query;
            }
            body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.mass = kind == RepairPartKind.Cover ? .9f : 2.5f;
            body.linearDamping = 2f;
            body.angularDamping = 4f;
            body.maxAngularVelocity = 6f;
            body.maxDepenetrationVelocity = 1.5f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.solverIterations = 10;
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            WorkshopMix.Set(audioSource, 1f);
            audioSource.playOnAwake = false;
            var bench = GetComponentInParent<Workbench>();
            if (bench != null)
            {
                Transform surface = bench.transform.Find("TableTop");
                if (surface != null) tableSurface = surface.GetComponent<Collider>();
            }
            UpdatePhysics();
        }

        public void SetDragging(bool dragging)
        {
            IsDragging = dragging;
            if (dragging)
            {
                PickupPose = new Pose(transform.position, transform.rotation);
                IsSupported = false;
                holdPosition = transform.position;
                holdRotation = transform.rotation;
            }
            UpdatePhysics();
        }

        public void MoveHeld(Vector3 position, Quaternion rotation)
        {
            if (!IsDragging || !float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z)) return;
            holdPosition = position;
            holdRotation = rotation;
        }

        public void SetSupported(bool supported)
        {
            IsSupported = supported;
            IsDragging = false;
            UpdatePhysics();
        }

        void UpdatePhysics()
        {
            if (body == null) return;
            bool fixedPose = installed || IsSupported || IsDragging;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = fixedPose;
            body.interpolation = installed || IsSupported ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            body.useGravity = !fixedPose && !IsDragging;
            if (!fixedPose)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.WakeUp();
            }
        }

        void FixedUpdate()
        {
            if (installed || IsSupported) return;
            if (tableSurface != null && !IsDragging)
            {
                Bounds table = tableSurface.bounds;
                Vector3 p = body.position;
                if (p.y < table.min.y - .6f || p.x < table.min.x - .7f || p.x > table.max.x + .7f
                    || p.z < table.min.z - .7f || p.z > table.max.z + .7f)
                {
                    RecoverToTable();
                    return;
                }
            }
            if (!IsDragging) return;
            Vector3 travel = Vector3.MoveTowards(body.position, holdPosition, 8f * Time.fixedDeltaTime) - body.position;
            float distance = travel.magnitude;
            if (distance > .0001f)
            {
                foreach (var hit in body.SweepTestAll(travel / distance, distance + .01f, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.GetComponentInParent<RobotRepair>() == GetComponentInParent<RobotRepair>()
                        || hit.collider.GetComponentInParent<DriveTestStand>() != null
                        || Vector3.Dot(travel.normalized, hit.normal) >= -.0001f) continue;
                    distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - .005f));
                }
                body.MovePosition(body.position + travel.normalized * distance);
            }
            body.MoveRotation(Quaternion.Slerp(body.rotation, holdRotation, 1f - Mathf.Exp(-35f * Time.fixedDeltaTime)));
        }

        void LateUpdate() => SynchronizePhysicsPose();

        internal void SynchronizePhysicsPose()
        {
            if (body != null && (installed || IsSupported))
            {
                if (installed) AlignWithAnchor();
                body.position = transform.position;
                body.rotation = transform.rotation;
            }
            SynchronizeQueryBodies();
        }

        void SynchronizeQueryBodies()
        {
            if (queryBodies == null) return;
            for (int i = 0; i < queryBodies.Length; i++)
            {
                Rigidbody query = queryBodies[i];
                if (query == null) continue;
                // Child actors retain world poses in PhysX; rebuild the authored surface pose from its part.
                Vector3 position = transform.TransformPoint(queryLocalPositions[i]);
                Quaternion rotation = transform.rotation * queryLocalRotations[i];
                query.transform.SetPositionAndRotation(position, rotation);
                query.position = position;
                query.rotation = rotation;
            }
        }

        public void RecoverToTable()
        {
            if (installed || IsSupported || trayAnchor == null) return;
            IsDragging = false;
            SetSupported(true);
            transform.SetPositionAndRotation(trayAnchor.position + Vector3.up * .06f, trayAnchor.rotation);
            body.position = transform.position;
            body.rotation = transform.rotation;
            SetSupported(false);
            SynchronizeQueryBodies();
            Physics.SyncTransforms();
        }

        public bool StowOnTray(bool keepSupported = false)
        {
            if (installed || trayAnchor == null || IsStowing) return false;
            StartCoroutine(Stow(keepSupported));
            return true;
        }

        public bool PlaceOnTable(Vector3 point)
        {
            if (installed || IsStowing || tableSurface == null) return false;
            point.y = Mathf.Max(point.y, tableSurface.bounds.max.y);
            if (!new PartPlacement(this).TablePose(point, out var target)) return false;
            SetSupported(true);
            transform.SetPositionAndRotation(target.position, target.rotation);
            SynchronizePhysicsPose();
            Physics.SyncTransforms();
            if (OnMira) WorkshopAudio.Play(Landing, .12f, transform.position);
            return true;
        }

        internal void ParkOnTray()
        {
            if (installed || trayAnchor == null) return;
            SetSupported(true);
            transform.SetPositionAndRotation(trayAnchor.position + Vector3.up * .06f, trayAnchor.rotation);
            SynchronizePhysicsPose();
            Collider floor = trayAnchor.Find("TrayBottom")?.GetComponent<Collider>();
            if (floor != null)
            {
                Physics.SyncTransforms();
                float bottom = float.PositiveInfinity;
                foreach (Collider surface in GetComponentsInChildren<Collider>())
                    if (surface.enabled && !surface.isTrigger && surface.GetComponent<DirtPatch>() == null
                        && surface.GetComponentInParent<ScrewFastener>() == null)
                        bottom = Mathf.Min(bottom, surface.bounds.min.y);
                if (float.IsFinite(bottom)) transform.position += Vector3.up * (floor.bounds.max.y + .002f - bottom);
                SynchronizePhysicsPose();
            }
        }

        System.Collections.IEnumerator Stow(bool keepSupported)
        {
            IsStowing = true;
            SetSupported(true);
            Vector3 start = transform.position;
            Quaternion rotation = transform.rotation;
            Vector3 destination = trayAnchor.position + Vector3.up * .06f;
            if (keepSupported)
            {
                ParkOnTray();
                destination = transform.position;
            }
            bool lid = kind == RepairPartKind.Cover && keepSupported;
            bool guided = lid && installationAnchor && GetComponentInParent<RobotRepair>()?.IsIntroduction == true
                && Vector3.Dot(installationAnchor.position-destination,installationAnchor.right) > .85f;
            // Only the trip to the tray locks the part. The hands can still
            // be unloading its weight when the player picks it up again.
            float duration = guided ? .40f : lid ? .36f : .28f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                // Accelerate the heavy panel out of the guides, then slow
                // down before the hands let go.
                float eased = kind == RepairPartKind.Cover ? Mathf.SmoothStep(0,1,t) : 1f - Mathf.Pow(1f - t, 3f);
                if (guided)
                    CarryOverRim(start,rotation,destination,t);
                else
                    transform.SetPositionAndRotation(Vector3.Lerp(start, destination, eased)
                        + Vector3.up * (Mathf.Sin((kind == RepairPartKind.Cover ? eased : t) * Mathf.PI) * .12f),
                        Quaternion.Slerp(rotation, trayAnchor.rotation, eased));
                SynchronizePhysicsPose();
                yield return null;
            }
            transform.SetPositionAndRotation(destination, trayAnchor.rotation);
            SynchronizePhysicsPose();
            SetSupported(keepSupported);
            IsStowing = false;
            if (keepSupported && GetComponentInParent<RobotRepair>().IsIntroduction)
            {
                WorkshopAudio.Play(Landing, .22f, transform.position);
                yield break;
            }
            if (OnMira)
            {
                // A loose part will make its own contact during the final short fall.
                if (keepSupported) WorkshopAudio.Play(Landing, .12f, transform.position);
                yield break;
            }
            AudioClip sound = releaseSound;
            if (sound == null) sound = GetComponentInParent<RobotRepair>()?.Cover?.releaseSound;
            if (sound != null) audioSource.PlayOneShot(sound, .4f);
        }

        void CarryOverRim(Vector3 start, Quaternion rotation, Vector3 end, float t)
        {
            // Boris's inner face must finish upwards. A straight slerp
            // sweeps the bottom edge back through the motor and the rail.
            // Pass the rim with the operator's right hand high, then roll
            // the panel over the empty tray before the final descent.
            static float Ease(float a, float b, float time) =>
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,time));
            var normal = -installationAnchor.forward;
            var delta = end-start;
            float pass = Ease(.05f,.66f,t);
            float land = Ease(.57f,1,t);
            var pos = start + Vector3.ProjectOnPlane(delta,normal)*pass
                + normal*(.066f*Ease(0,.24f,t)*(1-land)+Vector3.Dot(delta,normal)*land);
            float bank = 36*Ease(.33f,.62f,t)*(1-Ease(.62f,.94f,t));
            var turn = Quaternion.Slerp(rotation,trayAnchor.rotation,Ease(.45f,.98f,t));
            transform.SetPositionAndRotation(pos,turn*Quaternion.AngleAxis(bank,Vector3.up));
        }

        void OnDisable()
        {
            RailMotion(0);
            if (!IsStowing) return;
            StopAllCoroutines();
            IsStowing = false;
            SetSupported(false);
        }

        void OnCollisionEnter(Collision collision)
        {
            float speed = collision.relativeVelocity.magnitude;
            if (installed || IsSupported || speed < .3f || Time.unscaledTime < nextImpact) return;
            if (OnMira)
            {
                bool inTray = trayAnchor != null && collision.collider.transform.IsChildOf(trayAnchor);
                WorkshopAudio.Play(Landing,
                    Mathf.Clamp(speed * (inTray ? .25f : .14f), .08f, .35f), transform.position);
                nextImpact = Time.unscaledTime + .15f;
                return;
            }
            AudioClip sound = releaseSound;
            var owner = GetComponentInParent<RobotRepair>();
            if (sound == null && owner != null && owner.Cover != null) sound = owner.Cover.releaseSound;
            if (sound == null) return;
            audioSource.pitch = kind == RepairPartKind.Cover ? 1.3f : .72f;
            audioSource.PlayOneShot(sound, Mathf.Clamp(speed * .12f, .06f, .45f));
            nextImpact = Time.unscaledTime + .15f;
        }

        internal void Place(bool inRobot, bool playSound = true, bool guided = false)
        {
            bool extracted = installed && !inRobot;
            bool inserted = !installed && inRobot;
            installed = inRobot;
            GuideDepth = slide = 0f;
            springGap = false;
            tilt = Quaternion.identity;
            IsReleased = false;
            if (extracted && installationAnchor != null && !guided)
            {
                // Clear the service platform so the released panel cannot remain standing in front of the opening.
                transform.position -= installationAnchor.forward * ExtractionDistance;
                if (kind == RepairPartKind.Cover)
                    transform.rotation = Quaternion.AngleAxis(-12f, installationAnchor.right) * transform.rotation;
            }
            RestorePose();
            if (extracted && playSound) WorkshopAudio.Play(WorkshopSound.PartPickUp, .2f, transform.position);
            if (inserted && playSound)
            {
                WorkshopAudio.Play(WorkshopSound.PartInstall, .24f, transform.position);
                AudioClip sound = releaseSound;
                if (sound == null) sound = GetComponentInParent<RobotRepair>()?.Cover?.releaseSound;
                if (sound != null) audioSource.PlayOneShot(sound, .45f);
            }
        }

        internal void RefreshRelease(bool playSound = true)
        {
            if (kind != RepairPartKind.Cover || !installed) return;
            bool released = screws.Length > 0;
            foreach (ScrewFastener screw in screws) released &= screw.IsLoose;
            if (released == IsReleased) return;
            IsReleased = released;
            springGap = released;
            RestorePose();
            if (released && playSound && releaseSound != null)
            {
                var audio = GetComponent<AudioSource>();
                if (audio != null) audio.PlayOneShot(releaseSound, .7f);
            }
        }

        public void RestorePose()
        {
            bool released = IsDragging && !installed;
            IsDragging = false;
            IsSupported = false;
            if (installed) AlignWithAnchor();
            else if (released && tableSurface != null)
            {
                Bounds table = tableSurface.bounds;
                Bounds bounds = new(transform.position, Vector3.zero);
                foreach (Collider collider in GetComponentsInChildren<Collider>())
                    if (collider.enabled && !collider.isTrigger) bounds.Encapsulate(collider.bounds);
                if (bounds.max.x >= table.min.x && bounds.min.x <= table.max.x
                    && bounds.max.z >= table.min.z && bounds.min.z <= table.max.z)
                    transform.position += Vector3.up * Mathf.Max(0f, table.max.y + .006f - bounds.min.y);
            }
            body.position = transform.position;
            body.rotation = transform.rotation;
            UpdatePhysics();
            SynchronizeQueryBodies();
        }

        internal void AlignWithAnchor()
        {
            Transform anchor = installed ? installationAnchor : null;
            if (anchor == null) return;
            Vector3 offset = RailOffset(slide, springGap) + pivot - tilt * pivot;
            transform.SetPositionAndRotation(anchor.position + anchor.rotation * offset, anchor.rotation * tilt);
        }
    }
}
