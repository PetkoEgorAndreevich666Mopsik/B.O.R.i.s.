using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed class Workbench : MonoBehaviour
    {
        [SerializeField] Transform cameraAnchor;
        [SerializeField, Range(30f, 80f)] float inspectionFieldOfView = 45f;
        [SerializeField] float repairTilt = 60f;
        [SerializeField, Range(.05f, 1f)] float rotationSensitivity = .35f;
        [SerializeField, Range(.03f, .3f)] float zoomStep = .12f;
        [SerializeField, Min(8f)] float maximumPointerDelta = 240f;
        [SerializeField] Collider inspectionSurface;
        [SerializeField, Min(0f)] float surfaceClearance = .025f;
        [SerializeField] Renderer[] inspectionOccluders = System.Array.Empty<Renderer>();
        bool[] occluderStates;
        PlayerController returningPlayer;
        Light taskLight;
        Pose pendantPose;
        float pendantPower, pendantRange, pendantCone, pendantInnerCone;
        readonly Dictionary<Collider, bool> occluderColliders = new();
        [SerializeField] Collider testButton;
        [SerializeField] RobotRepair robotPrefab;
        [SerializeField] GameObject emptyIndicator;
        RobotRepair robot;
        Transform introductionKit;
        Transform view;
        Vector3 previousPosition;
        Quaternion previousRotation;
        Transform robotParent;
        Vector3 robotPosition;
        Quaternion robotRotation;
        Vector3 robotScale;
        Camera inspectionCamera;
        float previousFieldOfView;
        Vector3 partVelocity;
        Vector3 overviewPosition, inspectionPivot, cameraVelocity;
        Vector3 approach, returnFrom;
        Vector2 glance, returnGlance, turnPerMetre;
        float approachDepth, focusDepth, approachTime, returnTime;
        bool reaching;
        Transform inspectionRoot;
        RepairPart framingPart, liftedPart;
        bool liftedPartWasSupported;
        bool orientCover;
        Quaternion overviewRotation;
        Vector3 inspectionStartPosition, inspectionCenterLocal;
        Quaternion inspectionStartRotation, inspectionDisplayRotation;
        Pose robotRestPose;
        Vector3 robotDisplayPosition;
        Quaternion robotDisplayRotation;
        bool hasRobotDisplayPosition;
        float inspectionDistance, minimumDistance;
        float initialDistance, maximumDistance;
        float workYaw, workPitch;
        float walkCameraLimit;
        Vector3 walkLookAt;
        readonly List<GameObject> transportHidden = new();

        public bool IsFocused { get; private set; }
        public RepairPart FocusedPart => IsFocused ? liftedPart : null;
        public string InspectionName => framingPart != null && robot != null ? robot.PartLabel(framingPart) : "Робот";

        public bool IsOccupied => view != null;
        internal Transform InspectionView => view;
        internal Vector3 StandingEye => previousPosition;
        internal float StandingFieldOfView => previousFieldOfView;
        internal Pose SupportedPose => IsOccupied ? robotRestPose
            : new Pose(robot.InspectionPivot.position, robot.InspectionPivot.rotation);
        // Zoom moves the inspected object rather than the camera. Keep the whole
        // interaction surface reachable at the widest inspection distance.
        public float CameraOffset => view == null ? 0f : Mathf.Max(Vector3.Distance(view.position, InspectionEye),
            IsFocused ? Mathf.Max(0f, inspectionDistance - initialDistance) : 0f)
            + Mathf.Max(0f, initialDistance - 2.5f);
        public Collider TestButton => testButton;
        public RobotRepair Robot => robot;
        public bool RobotOnTable { get; private set; } = true;
        public bool HasRobot => RobotOnTable && robot != null && robot.isActiveAndEnabled;
        internal Pose RobotTablePose => new(robotParent.TransformPoint(robotPosition), robotParent.rotation * robotRotation);
        internal bool LeavingBench => robot != null && robot.Leaving;
        public DriveTestStand DriveStand { get; private set; }
        internal SpareDriveDrawer SpareDrawer { get; set; }

        void Awake()
        {
            DriveStand = GetComponentInChildren<DriveTestStand>();
            ResolveInspectionSurface();
            robot = GetComponentInChildren<RobotRepair>();
            robotParent = robot != null ? robot.transform.parent : transform;
            robotPosition = robot != null ? robot.transform.localPosition : Vector3.zero;
            robotRotation = robot != null ? robot.transform.localRotation : Quaternion.identity;
            robotScale = robot != null ? robot.transform.localScale : Vector3.one;
            if (emptyIndicator != null) emptyIndicator.SetActive(!HasRobot);
        }

        public bool ClearRobot()
        {
            if (IsOccupied || LeavingBench) return false;
            if (DriveStand != null) DriveStand.Cancel();
            if (robot != null)
            {
                robot.gameObject.SetActive(false);
                Destroy(robot.gameObject);
                robot = null;
            }
            transportHidden.Clear();
            if (emptyIndicator != null) emptyIndicator.SetActive(true);
            return true;
        }

        internal void PrepareIntroduction(Transform kit)
        {
            introductionKit = kit;
            robot.IsIntroduction = true;
            robot.PrepareKit(kit);
        }

        // The helper keeps this very body. Never clear or despawn it with the next order.
        internal void ReleaseCompanion()
        {
            robot.transform.SetParent(null, true);
            robot = null;
            introductionKit = null;
            RobotOnTable = false;
            transportHidden.Clear();
            if (emptyIndicator != null) emptyIndicator.SetActive(true);
        }

        public RobotRepair LoadRobot(RobotRepair prefab)
        {
            if (!isActiveAndEnabled || prefab == null || !prefab.gameObject.activeSelf || !ClearRobot()) return null;
            robotPrefab = prefab;
            return SpawnRobot();
        }

        internal RobotRepair InstantiateAtBench(RobotRepair prefab)
        {
            var instance = Instantiate(prefab, robotParent);
            instance.transform.SetLocalPositionAndRotation(robotPosition, robotRotation);
            instance.transform.localScale = robotScale;
            return instance;
        }

        RobotRepair SpawnRobot()
        {
            RobotOnTable = true;
            robot = InstantiateAtBench(robotPrefab);
            SpareDrawer?.SyncDrive();
            SynchronizeRobotPhysics();
            if (emptyIndicator != null) emptyIndicator.SetActive(false);
            return robot;
        }

        public void PositionRobot(Transform destination)
        {
            if (robot == null || IsOccupied || LeavingBench) return;
            RobotOnTable = destination == null;
            foreach (GameObject hidden in transportHidden) if (hidden != null) hidden.SetActive(true);
            transportHidden.Clear();
            robot.transform.SetLocalPositionAndRotation(robotPosition, robotRotation);
            robot.transform.localScale = robotScale;
            foreach (Transform child in robot.transform)
            {
                RepairPart part = child.GetComponent<RepairPart>();
                if (!RobotOnTable && child.gameObject.activeSelf && child != robot.InspectionPivot && (part == null || !part.IsInstalled))
                {
                    transportHidden.Add(child.gameObject);
                    child.gameObject.SetActive(false);
                }
            }
            SpareDrawer?.SyncDrive();
            robot.TryGetComponent<ZhuzhaCustomer>(out var zhuzha);
            if (destination != null) robot.transform.rotation = destination.rotation;
            if (zhuzha) zhuzha.Position(destination);
            else if (destination != null)
            {
                SynchronizeRobotPhysics();
                Bounds bounds = robot.InspectionPivot.GetComponentInChildren<Renderer>().bounds;
                foreach (Renderer renderer in robot.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(renderer.bounds);
                robot.transform.position += destination.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            }
            SynchronizeRobotPhysics();
            if (robot.TryGetComponent<BobCustomer>(out var bob)) bob.Position(destination);
            if (emptyIndicator != null) emptyIndicator.SetActive(!RobotOnTable);
            Physics.SyncTransforms();
        }

        internal void SynchronizeRobotPhysics()
        {
            if (robot == null) return;
            foreach (RepairPart part in robot.GetComponentsInChildren<RepairPart>())
                part.SynchronizePhysicsPose();
        }

        public RobotRepair ResetRobot()
        {
            if (robotPrefab == null || robot == null || LeavingBench) return null;
            if (DriveStand != null) DriveStand.Cancel();
            ReturnToOverview(true);
            var oldRobot = robot;
            hasRobotDisplayPosition = false;
            oldRobot.gameObject.SetActive(false);
            SpawnRobot();
            if (oldRobot.IsIntroduction) PrepareIntroduction(introductionKit);
            else if (oldRobot.IsMira) robot.PrepareMira();
            else if (oldRobot.TryGetComponent<BobCustomer>(out var bob)) bob.RestoreOn(robot);
            else if (oldRobot.TryGetComponent<ZhuzhaCustomer>(out var zhuzha)) zhuzha.RestoreOn(robot);
            Destroy(oldRobot.gameObject);
            Focus(null);
            return robot;
        }

        public bool Enter(Camera camera, bool focusRobot = true)
        {
            if (!HasRobot || IsOccupied || LeavingBench || cameraAnchor == null || camera == null) return false;
            RestoreVisibility();
            view = camera.transform;
            robotRestPose = new Pose(robot.InspectionPivot.position, robot.InspectionPivot.rotation);
            hasRobotDisplayPosition = false;
            previousPosition = view.localPosition;
            previousRotation = view.localRotation;
            // Keep the camera under the player so disabling the table never reparents an inactive hierarchy.
            inspectionCamera = camera;
            previousFieldOfView = camera.fieldOfView;
            workYaw = 0f;
            workPitch = 48f;
            overviewPosition = cameraAnchor.position;
            overviewRotation = cameraAnchor.rotation;
            cameraVelocity = Vector3.zero;
            SetInspectionLight();
            occluderStates = new bool[inspectionOccluders.Length];
            for (int i = 0; i < inspectionOccluders.Length; i++)
                    if (inspectionOccluders[i] != null)
                {
                    occluderStates[i] = inspectionOccluders[i].forceRenderingOff;
                    inspectionOccluders[i].forceRenderingOff = true;
                    foreach (Collider collider in inspectionOccluders[i].GetComponents<Collider>())
                    {
                        occluderColliders.TryAdd(collider, collider.enabled);
                        collider.enabled = false;
                    }
                }
            IsFocused = false;
            liftedPart = null;
            if (focusRobot) Focus(null);
            // Frame the supported body once, before the player starts rotating it.
            // Later changes to the assembly must not steer the camera during a stroke.
            if (robot.IsIntroduction && hasRobotDisplayPosition)
                overviewRotation = Quaternion.LookRotation(robotDisplayPosition - overviewPosition, transform.up);
            // Leave headroom for Mira's glance without moving the camera during a stroke.
            if (robot.IsMira && hasRobotDisplayPosition)
                overviewRotation *= Quaternion.Euler(-2.5f, 0, 0);
            return true;
        }

        public void Focus(RepairPart part)
        {
            if (!IsOccupied || !HasRobot || robot.IsTesting || robot.IsOnDriveStand) return;
            if (part != null && (!part.isActiveAndEnabled || part.GetComponentInParent<RobotRepair>() != robot)) return;
            foreach (RepairTool tool in GetComponentsInChildren<RepairTool>())
                if (tool.IsActive) return;
            Pose robotPose = new(robot.InspectionPivot.position, robot.InspectionPivot.rotation);
            ReturnToOverview(true);
            liftedPart = part != null && !part.IsInstalled ? part : null;
            orientCover = false;
            if (liftedPart != null)
                robot.InspectionPivot.SetPositionAndRotation(robotPose.position, robotPose.rotation);
            inspectionRoot = liftedPart != null ? liftedPart.transform : robot.InspectionPivot;
            if (inspectionRoot == null) return;
            if (liftedPart != null)
            {
                liftedPartWasSupported = liftedPart.IsSupported;
                liftedPart.SetSupported(true);
            }
            framingPart = part;
            Transform framingTarget = part != null ? part.transform : inspectionRoot;
            Bounds bounds = new(framingTarget.position, Vector3.zero);
            bool hasBounds = false;
            foreach (Renderer renderer in framingTarget.GetComponentsInChildren<Renderer>())
                if (renderer.enabled)
                {
                    if (hasBounds) bounds.Encapsulate(renderer.bounds);
                    else { bounds = renderer.bounds; hasBounds = true; }
                }
            if (part == null)
                foreach (RepairPart installed in robot.GetComponentsInChildren<RepairPart>())
                    if (installed.IsInstalled)
                        foreach (Renderer renderer in installed.GetComponentsInChildren<Renderer>())
                            if (renderer.enabled)
                            {
                                if (hasBounds) bounds.Encapsulate(renderer.bounds);
                                else { bounds = renderer.bounds; hasBounds = true; }
                            }
            inspectionPivot = liftedPart != null ? bounds.center : inspectionRoot.position;

            initialDistance = part == null ? Mathf.Max(.1f, Vector3.Distance(cameraAnchor.position, inspectionPivot))
                : InspectionDistance(bounds.extents.magnitude, FramingFieldOfView, inspectionCamera.aspect);
            minimumDistance = Mathf.Min(initialDistance,
                Mathf.Max(bounds.extents.magnitude + inspectionCamera.nearClipPlane + .05f, initialDistance * .25f));
            maximumDistance = initialDistance + .55f;
            inspectionStartPosition = inspectionRoot.position;
            inspectionStartRotation = inspectionRoot.rotation;
            inspectionDisplayRotation = inspectionStartRotation;
            inspectionCenterLocal = inspectionRoot.InverseTransformPoint(inspectionPivot);
            inspectionDistance = initialDistance;
            partVelocity = Vector3.zero;
            if (liftedPart != null)
            {
                inspectionPivot = overviewPosition + overviewRotation * Vector3.forward * initialDistance;
                minimumDistance = initialDistance * .65f;
                if (liftedPart.Kind == RepairPartKind.Cover)
                {
                    bool innerSide = Vector3.Dot(inspectionRoot.forward, overviewPosition - bounds.center) > 0f;
                    inspectionDisplayRotation = overviewRotation * Quaternion.Euler(0f, innerSide ? 180f : 0f, 0f);
                    // A direct drag starts in the tray. Don't flip a corner through
                    // its floor before the first motion of the hand.
                    orientCover = true;
                }
            }
            else
            {
                inspectionDisplayRotation = Quaternion.AngleAxis(repairTilt, transform.right) * inspectionStartRotation;
                Vector3 frameCenter = inspectionRoot.InverseTransformPoint(bounds.center);
                inspectionRoot.rotation = inspectionDisplayRotation;
                if (!hasRobotDisplayPosition)
                {
                    inspectionRoot.position += bounds.center - transform.up * .25f - inspectionRoot.TransformPoint(frameCenter);
                    SynchronizeRobotPhysics();
                    KeepRobotAboveWorkbench();
                    SynchronizeRobotPhysics();
                    robotDisplayPosition = inspectionRoot.position;
                    robotDisplayRotation = inspectionDisplayRotation;
                    hasRobotDisplayPosition = true;
                }
                inspectionRoot.rotation = robotDisplayRotation;
                inspectionPivot = robotDisplayPosition;
                inspectionRoot.position = inspectionPivot;
                initialDistance = Mathf.Max(.1f, Vector3.Distance(cameraAnchor.position, inspectionPivot));
                inspectionDistance = initialDistance;
                maximumDistance = initialDistance + .55f;
                minimumDistance = Mathf.Min(initialDistance,
                    Mathf.Max(bounds.extents.magnitude + inspectionCamera.nearClipPlane + .05f, initialDistance * .25f));
                SynchronizeRobotPhysics();
                KeepRobotAboveWorkbench();
                SynchronizeRobotPhysics();
            }
            IsFocused = true;
        }

        public void ReturnToOverview(bool immediate = false)
        {
            if (inspectionRoot != null && !LeavingBench)
            {
                inspectionRoot.SetPositionAndRotation(inspectionStartPosition, inspectionStartRotation);
                SynchronizeRobotPhysics();
            }
            if (view != null && robot != null && !LeavingBench)
            {
                robot.InspectionPivot.SetPositionAndRotation(robotRestPose.position, robotRestPose.rotation);
                SynchronizeRobotPhysics();
            }
            IsFocused = false;
            if (liftedPart != null) liftedPart.SetSupported(liftedPartWasSupported);
            inspectionRoot = null;
            framingPart = null;
            liftedPart = null;
        }

        internal void ReleaseInspectionPart(RepairPart part)
        {
            if (part != liftedPart) return;
            liftedPart.SetSupported(false);
            inspectionRoot = null;
            liftedPart = null;
            IsFocused = false;
            Focus(null);
        }

        internal Pose BeginPlacement(RepairPart part)
        {
            Pose rest = new(part.transform.position, part.transform.rotation);
            if (part != liftedPart) return rest;
            rest = new Pose(inspectionStartPosition, inspectionStartRotation);
            inspectionRoot = null;
            liftedPart = null;
            framingPart = null;
            IsFocused = false;
            part.SetSupported(true);
            return rest;
        }

        public void AlignInspection()
        {
            if (!IsFocused || inspectionRoot == null || LeavingBench) return;
            inspectionDistance = initialDistance;
            inspectionRoot.SetPositionAndRotation(inspectionStartPosition, inspectionDisplayRotation);
            if (liftedPart == null) robotDisplayRotation = inspectionDisplayRotation;
            SynchronizeRobotPhysics();
        }

        // Inspection of a whole robot, a RepairPart or a loose model shares the
        // same framing and input settings. Turning is relative to the player's eye.
        internal static float InspectionDistance(float radius, float fieldOfView, float aspect)
        {
            float halfFov = Mathf.Atan(Mathf.Tan(fieldOfView * Mathf.Deg2Rad * .5f) * Mathf.Min(1f, aspect));
            return Mathf.Max(.35f, radius / Mathf.Sin(halfFov) * 1.1f);
        }

        internal Vector2 InspectionDelta(Vector2 delta)
        {
            if (!float.IsFinite(delta.x)) delta.x = 0f;
            if (!float.IsFinite(delta.y)) delta.y = 0f;
            return Vector2.ClampMagnitude(delta * GameplaySettings.TurnMultiplier, maximumPointerDelta);
        }

        internal Quaternion InspectionTurn(Transform eye, Vector2 delta) =>
            Quaternion.AngleAxis(-delta.x * rotationSensitivity, eye.up)
            * Quaternion.AngleAxis(delta.y * rotationSensitivity, eye.right);

        internal float InspectionZoom(float distance, float wheel, float min, float max) =>
            Mathf.Clamp(distance * Mathf.Exp(-Mathf.Sign(wheel) * zoomStep), min, max);

        float ApproachLimit => Mathf.Max(0,inspectionDistance-minimumDistance);
        Vector3 InspectionEye => overviewPosition + approach;
        Quaternion InspectionRotation => overviewRotation * Quaternion.Euler(glance.x,glance.y,0);
        bool EnteringView => Vector3.Distance(view.position,InspectionEye) > .001f
            || Quaternion.Angle(view.rotation,InspectionRotation) > .1f;

        // Always derive the same world pose, including the first frame after
        // pausing a tool. Accumulating deltas on a parented eye loses precision.
        void PlaceEye() => view.SetPositionAndRotation(InspectionEye,InspectionRotation);

        // The inspection distance belongs to the wheel. Lean the eye into the
        // reach instead, so every ray and the visible tool use the same view.
        internal void FollowReach(Vector3? point, Vector2 pointer, float travel, bool acrossBody)
        {
            if (!view || Time.deltaTime <= 0) return;
            var previous = approach;
            if (point.HasValue && IsFocused && GameplaySettings.BenchMotion > 0)
            {
                if (!reaching)
                {
                    if (EnteringView) return;
                    // Measure once from the unshifted eye. Following the live
                    // tip would make the view pump at every gap in a seam.
                    var p = Quaternion.Inverse(overviewRotation) * (point.Value - overviewPosition);
                    if (p.z <= inspectionCamera.nearClipPlane) return;
                    focusDepth = p.z;
                    // The bench is tilted. The far edge and a reach across
                    // the body take more weight than work near the apron.
                    float reach = p.z + .65f*p.y + .25f*Mathf.Abs(p.x);
                    float far = Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.24f,1.77f,reach));
                    float steps = (acrossBody ? 7.25f : 3.6f) * GameplaySettings.BenchMotion * .01f;
                    float fraction = Mathf.Min(acrossBody ? .47f : .28f,1f-Mathf.Exp(-steps*zoomStep));
                    float limit = Mathf.Min(ApproachLimit,acrossBody ? .72f : .39f);
                    approachDepth = Mathf.Clamp(p.z*far*fraction,0,limit);
                    // Turn only partway towards the work, with no roll. Lock
                    // the direction for the entire stroke, even over gaps.
                    var slope = new Vector2(-p.y,p.x)/focusDepth;
                    turnPerMetre = Vector2.ClampMagnitude(slope,.46f)*(22f/focusDepth);
                    approachTime = 0;
                    reaching = true;
                }
                // Start after the tool clears its socket. A tool already in
                // hand still needs a short ease-in. Never zoom a second time
                // when a stroke is resumed during the initial hold.
                float lift = acrossBody ? Mathf.InverseLerp(.12f,.94f,travel) : Mathf.Clamp01(travel/.9f);
                approachTime = Mathf.Min(approachTime+Time.deltaTime/.25f,lift);
                float depth = approachDepth*Mathf.SmoothStep(0,1,approachTime);
                var normal = overviewRotation * Vector3.forward;
                float current = Vector3.Dot(approach,normal);
                float step = depth-current;
                if (step > .000001f)
                {
                    // Keep this pixel's intersection with the work plane
                    // through the turn. The next mouse delta is still manual.
                    var ray = inspectionCamera.ScreenPointToRay(pointer).direction;
                    glance += turnPerMetre*step;
                    var turned = InspectionRotation * view.InverseTransformDirection(ray);
                    approach += ray * ((focusDepth-current)/Vector3.Dot(ray,normal))
                        - turned * ((focusDepth-depth)/Vector3.Dot(turned,normal));
                }
            }
            else if (reaching || approach != Vector3.zero)
            {
                if (reaching)
                {
                    reaching = false;
                    returnFrom = approach;
                    returnGlance = glance;
                    returnTime = -.14f;
                }
                returnTime += Time.deltaTime;
                float left = 1-Mathf.SmoothStep(0,1,returnTime/.32f);
                approach = returnFrom * left;
                glance = returnGlance * left;
            }
            if (!previous.Equals(approach)) PlaceEye();
        }

        // Moving fixtures keep their own pivot instead of spinning the client
        // out of the cradle. The bench still owns the eye and restores it on exit.
        internal void FrameStation(Vector3 position, Quaternion rotation)
        {
            if (!IsOccupied) return;
            overviewPosition = position;
            overviewRotation = rotation;
            view.SetPositionAndRotation(position,rotation);
        }

        // Keep the ceiling switch in reach to the left of the work area on narrow screens.
        float FramingFieldOfView
        {
            get
            {
                const float minimumAspect = 16f / 9f;
                if (inspectionCamera.aspect >= minimumAspect) return inspectionFieldOfView;
                float width = Camera.VerticalToHorizontalFieldOfView(inspectionFieldOfView, minimumAspect);
                return Camera.HorizontalToVerticalFieldOfView(width, inspectionCamera.aspect);
            }
        }

        public bool UpdateView(Vector2 orbitDelta, float zoom)
        {
            if (view == null) return false;
            if (!HasRobot || inspectionRoot != null && !inspectionRoot.gameObject.activeInHierarchy)
                ReturnToOverview(true);
            if (liftedPart != null && (liftedPart.IsInstalled || liftedPart.IsDragging))
                ReleaseInspectionPart(liftedPart);
            bool changed = false;
            if (IsFocused && inspectionRoot != null && !robot.IsTesting && !robot.IsOnDriveStand)
            {
                orbitDelta = InspectionDelta(orbitDelta);
                if (liftedPart != null && orientCover)
                {
                    if (orbitDelta.sqrMagnitude > 0f) orientCover = false;
                    else if (inspectionRoot.position.y > inspectionStartPosition.y + .22f)
                    {
                        inspectionRoot.rotation = Quaternion.RotateTowards(inspectionRoot.rotation,
                            inspectionDisplayRotation, 650f * Time.unscaledDeltaTime);
                        orientCover = Quaternion.Angle(inspectionRoot.rotation, inspectionDisplayRotation) > .1f;
                    }
                }
                if (orbitDelta.sqrMagnitude > 0f)
                {
                    inspectionRoot.rotation = InspectionTurn(view, orbitDelta) * inspectionRoot.rotation;
                    if (liftedPart == null) robotDisplayRotation = inspectionRoot.rotation;
                    changed = true;
                }
                if (zoom != 0f)
                {
                    inspectionDistance = InspectionZoom(inspectionDistance, zoom, minimumDistance, maximumDistance);
                    // A wheel step can consume the remaining clearance while
                    // the hand is withdrawing. Trim both ends of the return
                    // so the eye cannot rebound on the following frame.
                    float depth = Vector3.Dot(approach,overviewRotation * Vector3.forward);
                    if (depth > ApproachLimit)
                    {
                        float scale = ApproachLimit/depth;
                        approach *= scale;
                        returnFrom *= scale;
                        glance *= scale;
                        returnGlance *= scale;
                        PlaceEye();
                    }
                    changed = true;
                }
                Vector3 center = inspectionPivot + overviewRotation * Vector3.forward * (inspectionDistance - initialDistance);
                Vector3 target = inspectionRoot.position + center - inspectionRoot.TransformPoint(inspectionCenterLocal);
                inspectionRoot.position = liftedPart != null
                    ? Vector3.SmoothDamp(inspectionRoot.position, target, ref partVelocity, .14f,
                        Mathf.Infinity, Time.unscaledDeltaTime) : target;
                SynchronizeRobotPhysics();
                if (liftedPart == null)
                {
                    KeepRobotAboveWorkbench();
                    SynchronizeRobotPhysics();
                }
            }
            if (changed) Physics.SyncTransforms();
            bool moving = EnteringView;
            if (moving)
            {
                view.position = Vector3.SmoothDamp(view.position, InspectionEye, ref cameraVelocity, .2f,
                    Mathf.Infinity, Time.unscaledDeltaTime);
                view.rotation = Quaternion.Slerp(view.rotation, InspectionRotation, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            }
            else PlaceEye();
            inspectionCamera.fieldOfView = Mathf.Lerp(inspectionCamera.fieldOfView, FramingFieldOfView,
                1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            return moving || changed;
        }

        void KeepRobotAboveWorkbench()
        {
            ResolveInspectionSurface();
            if (inspectionSurface == null || inspectionRoot == null || robot == null) return;
            Bounds robotBounds = default;
            bool hasBounds = false;
            foreach (Renderer renderer in robot.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer.forceRenderingOff || !renderer.gameObject.activeInHierarchy) continue;
                // The prefab also owns the stationary service platform and screw tray.
                // Only the pivot hierarchy and installed parts move with the inspection.
                RepairPart part = renderer.GetComponentInParent<RepairPart>();
                if (part != null ? !part.IsInstalled : !renderer.transform.IsChildOf(inspectionRoot)) continue;
                if (hasBounds) robotBounds.Encapsulate(renderer.bounds);
                else
                {
                    robotBounds = renderer.bounds;
                    hasBounds = true;
                }
            }
            if (!hasBounds) return;

            Vector3 up = transform.up.normalized;
            float surfaceTop = Vector3.Dot(inspectionSurface.bounds.center, up)
                + ProjectedExtent(inspectionSurface.bounds.extents, up);
            float robotBottom = Vector3.Dot(robotBounds.center, up)
                - ProjectedExtent(robotBounds.extents, up);
            float correction = surfaceTop + surfaceClearance - robotBottom;
            if (correction > 0f) inspectionRoot.position += up * correction;
        }

        void ResolveInspectionSurface()
        {
            if (inspectionSurface != null) return;
            foreach (Collider candidate in GetComponentsInChildren<Collider>(true))
                if (candidate.name == "ServiceMat")
                {
                    inspectionSurface = candidate;
                    return;
                }
        }

        static float ProjectedExtent(Vector3 extents, Vector3 axis) =>
            Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y + Mathf.Abs(axis.z) * extents.z;

        // Keep the rise and descent in frame until the player steps away. The rig alone owns the body.
        internal void BeginFollowing(Light workLight)
        {
            RestoreRoom();
            if (view == null) return;
            walkLookAt = view.position + view.forward * Vector3.Distance(view.position, robot.InspectionPivot.position);
            walkCameraLimit = workLight != null ? workLight.transform.position.y - .39f : float.PositiveInfinity;
            if (workLight != null) workPitch = 31f;
        }

        internal void FollowFirstSteps(Vector2 orbitDelta)
        {
            if (view == null || !LeavingBench) return;
            orbitDelta *= GameplaySettings.TurnMultiplier;
            workYaw = Mathf.Clamp(workYaw + orbitDelta.x * .27f, -65f, 65f);
            workPitch = Mathf.Clamp(workPitch - orbitDelta.y * .24f, 12f, 50f);
            var focus = robot.InspectionPivot.position - Vector3.up * .12f;
            // Pan to the side as he enters the narrow aisle along the tool wall.
            float aisle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.4f, 2.6f, robotRestPose.position.z - focus.z));
            var travel = focus - robotRestPose.position;
            float ramp = float.IsInfinity(walkCameraLimit) ? 0 :
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, 1.62f, travel.x)) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.05f, 1.73f, travel.z)));
            // Swing below the lamp as Boris stands up. Preserve the framing distance
            // and let the camera climb again as the ramp takes him down to the floor.
            const float distance = 3.1f;
            float maxPitch = Mathf.Asin(Mathf.Clamp((walkCameraLimit - focus.y) / distance, -1, 1)) * Mathf.Rad2Deg;
            var offset = Quaternion.Euler(Mathf.Min(workPitch - 10f, maxPitch),
                Mathf.Clamp(workYaw - 49f * aisle - 37f * ramp, -68f, 65f), 0) * Vector3.back;
            Vector3 next = Vector3.SmoothDamp(view.position, focus + offset * distance, ref cameraVelocity, .24f);
            Vector3 boom = next - focus;
            if (Physics.SphereCast(focus, .16f, boom.normalized, out var obstruction, boom.magnitude,
                ~(1 << view.root.gameObject.layer), QueryTriggerInteraction.Ignore))
                next = focus + boom.normalized * obstruction.distance;
            view.position = next;
            // Smooth the subject, not the angle. Otherwise the camera lags behind its
            // own descent and crops the head while moving out of the top-down view.
            walkLookAt = Vector3.Lerp(walkLookAt, focus, 1f - Mathf.Exp(-11f * Time.unscaledDeltaTime));
            view.rotation = Quaternion.LookRotation(walkLookAt - view.position);
            inspectionCamera.fieldOfView = Mathf.Lerp(inspectionCamera.fieldOfView, 48f,
                1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
        }

        // Zoom lifts the part almost to the pendant. While the fixture is hidden, cast
        // the same warm light from above the camera, off axis to keep glare off the screws.
        // A fixed pool of light avoids changing exposure as the player moves a part.
        void SetInspectionLight()
        {
            var source = transform.Find("TaskLight");
            if (source == null || !source.TryGetComponent(out taskLight)) return;
            pendantPose = new Pose(source.localPosition, source.localRotation);
            pendantPower = taskLight.intensity;
            pendantRange = taskLight.range;
            pendantCone = taskLight.spotAngle;
            pendantInnerCone = taskLight.innerSpotAngle;

            source.localPosition = new Vector3(-1.75f, 4.18f, -1.07f);
            source.LookAt(transform.TransformPoint(0f, 1.45f, 0f), transform.up);
            taskLight.range = 5.9f;
            taskLight.spotAngle = 68f;
            taskLight.innerSpotAngle = 46f;
            taskLight.intensity = 6.2f;
        }

        // Only inspection may hide the roof and work light. The player can stay seated
        // throughout the walk, so releasing the camera and restoring the room are separate.
        void RestoreRoom(PlayerController returning = null)
        {
            if (occluderStates == null) return;
            if (taskLight != null)
            {
                taskLight.transform.SetLocalPositionAndRotation(pendantPose.position, pendantPose.rotation);
                taskLight.intensity = pendantPower;
                taskLight.range = pendantRange;
                taskLight.spotAngle = pendantCone;
                taskLight.innerSpotAngle = pendantInnerCone;
                taskLight = null;
            }
            foreach (var collider in occluderColliders)
                if (collider.Key != null) collider.Key.enabled = collider.Value;
            occluderColliders.Clear();
            // The eye starts its return inside the pendant. Reset physics and
            // illumination now, but let the eye clear the shade before showing it.
            returningPlayer = returning;
            if (!returningPlayer || !returningPlayer.IsReturning) RestoreVisibility();
        }

        void LateUpdate()
        {
            if (occluderStates != null && view == null && (!returningPlayer || !returningPlayer.IsReturning))
                RestoreVisibility();
        }

        void RestoreVisibility()
        {
            if (occluderStates == null) return;
            for (int i = 0; i < inspectionOccluders.Length; i++)
                if (inspectionOccluders[i] != null) inspectionOccluders[i].forceRenderingOff = occluderStates[i];
            occluderStates = null;
            returningPlayer = null;
        }

        public void Exit(bool immediate = true)
        {
            reaching = false;
            approach = Vector3.zero;
            glance = Vector2.zero;
            if (DriveStand != null) DriveStand.Cancel();
            if (robot != null) robot.CancelTest();
            ReturnToOverview(true);
            if (view == null)
            {
                if (immediate) RestoreVisibility();
                return;
            }
            var player = view.GetComponentInParent<PlayerController>();
            if (player != null && !immediate && LeavingBench && robot.Walk.AtCounter)
                previousRotation = player.FaceOnReturn(previousPosition, robot.InspectionPivot.position);
            if (player != null) player.ReturnView(previousPosition, previousRotation, !immediate, previousFieldOfView);
            else
            {
                view.SetLocalPositionAndRotation(previousPosition, previousRotation);
                inspectionCamera.fieldOfView = previousFieldOfView;
            }
            RestoreRoom(immediate ? null : player);
            view = null;
            inspectionCamera = null;
        }

        void OnDisable() => Exit();
    }
}
