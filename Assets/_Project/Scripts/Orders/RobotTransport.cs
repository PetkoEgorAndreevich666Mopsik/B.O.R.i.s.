using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed class RobotTransport : MonoBehaviour
    {
        [SerializeField] Workbench workbench;
        [SerializeField] Transform reception;
        [SerializeField] Collider deliveryZone;
        [SerializeField] GameObject tablePlacementHint;
        [SerializeField] GameObject windowPlacementHint;
        readonly List<Collider> heldColliders = new();
        Transform previousPlace;
        bool fromDelivery;
        CarryVolume volume;
        BobCustomer bob;
        ZhuzhaCustomer zhuzha;
        Vector3 platformOffset;
        Pose preview;
        bool previewing;
        Transform landingPlace;
        bool landingOnTable;
        float lowered, landingTime;
        Camera carryView;
        float walkFov, settlingFov;
        public bool Blocked { get; private set; }
        public bool Landing { get; private set; }
        Collider serviceMat;
        WorkshopSession session;
        public bool IsCarrying { get; private set; }
        public bool IsAtDelivery { get; private set; }
        public Transform Reception => reception;
        public Collider DeliveryZone => deliveryZone;
        public RobotRepair Robot => workbench != null ? workbench.Robot : null;
        public bool IsAimingAtSupport { get; private set; }

        void Awake()
        {
            session = GetComponent<WorkshopSession>();
            serviceMat = workbench != null ? workbench.transform.Find("ServiceMat")?.GetComponent<Collider>() : null;
        }

        public void ReceiveRobot()
        {
            CancelCarry();
            IsAtDelivery = false;
            previousPlace = reception;
            workbench.PositionRobot(reception);
        }

        internal void RestoreReturn()
        {
            IsAtDelivery = true;
            previousPlace = deliveryZone.transform;
            workbench.PositionRobot(previousPlace);
        }

        public bool TryPickUp(out string reason)
        {
            reason = "";
            if (session != null && session.VisitorRobot != null)
            {
                reason = "Сначала откройте карточку и возьмите заказ в работу";
                return false;
            }
            if (session != null && session.Window != null && session.Window.Phase == ServiceWindowPhase.Departing)
            {
                reason = "Дождитесь окончания отправки";
                return false;
            }
            if (session != null && session.Window != null && session.Window.HasParcel)
                reason = session.Window.ParcelStatus;
            else if (session != null && session.IsBorisWalking)
                reason = "Борис сам идёт к стойке";
            else if (!isActiveAndEnabled || Robot == null || !Robot.isActiveAndEnabled || workbench.IsOccupied || IsCarrying)
                reason = "Робот недоступен для переноса";
            else if (session != null && session.ZhuzhaState != null)
            {
                if (workbench.RobotOnTable && !session.IsRepairComplete)
                    reason = session.ZhuzhaState.Goal;
            }
            else if (session != null && session.BobState != null)
            {
                // Keep the client on the hinged cradle until the lever has been released.
                if (workbench.RobotOnTable && session.BobState.table.raised)
                    reason = "Верните поднос на стол и опустите опору";
                else if (workbench.RobotOnTable && !session.IsRepairComplete)
                    reason = session.ParcelPending ? "Сначала заберите коробку с ленты"
                        : session.BobState.Complete ? "Проверьте поднос с обедом" : "Сначала соберите Боба";
            }
            else if (!(Robot.IsMira || session != null && session.IsIntroductionPending
                ? Robot.CanTransport(out reason) : Robot.CanRunTest(out reason))) return false;
            if (reason.Length > 0) return false;
            // On the coast, reception and delivery share the same physical platform.
            fromDelivery = IsAtDelivery;
            previousPlace = workbench.RobotOnTable ? null : IsAtDelivery ? deliveryZone.transform : reception;
            var held = Robot.transform;
            var start = new Pose(held.position, held.rotation);
            Transform platform = previousPlace != null ? previousPlace : reception;
            workbench.PositionRobot(platform);
            platformOffset = Quaternion.Inverse(platform.rotation) * (held.position - platform.position);
            // Bob has a separate display rig. Refresh his transport pose before sampling it.
            if (Robot.TryGetComponent(out bob))
            {
                bob.Control(false);
                bob.BeginCarry(previousPlace == null);
            }
            Robot.TryGetComponent(out zhuzha);
            volume = new CarryVolume(held, Robot, model: bob ? bob.Rig.Root : zhuzha ? zhuzha.Rig.Root : null);
            if (previousPlace == null)
            {
                held.SetPositionAndRotation(start.position, start.rotation);
                workbench.SynchronizeRobotPhysics();
            }
            WorkshopAudio.Play(WorkshopSound.RobotPickUp, .3f);
            IsCarrying = true;
            IsAtDelivery = false;
            heldColliders.Clear();
            foreach (Collider collider in Robot.GetComponentsInChildren<Collider>())
                if (collider.enabled) { heldColliders.Add(collider); collider.enabled = false; }
            if (session != null && session.IsIntroductionPending && tablePlacementHint != null)
                tablePlacementHint.SetActive(true);
            return true;
        }

        public void Follow(Camera view)
        {
            if (!IsCarrying || Robot == null) return;
            if (bob && !bob.Tip(false,out bool blocked))
            {
                Blocked |= blocked;
                return;
            }
            Pose target = preview;
            if (!previewing || Blocked)
            {
                Quaternion facing = Quaternion.Euler(0f, view.transform.eulerAngles.y, 0f);
                float reach = Robot.IsMira || bob || zhuzha ? 1.47f : 1.2f;
                target = new Pose(view.transform.position + facing * (new Vector3(.28f, -.55f, reach) - volume.Bounds.center), facing);
            }
            else target.position += Vector3.up * .085f;
            volume.Follow(target, 15f, 1.1f);
            workbench.SynchronizeRobotPhysics();
            FrameCarry(view, target);
        }

        void FrameCarry(Camera view, Pose goal)
        {
            if (!Robot.IsMira && !bob && !zhuzha) return;
            if (carryView != view)
            {
                carryView = view;
                walkFov = view.fieldOfView;
            }
            // Frame the top edge at the chosen support, not the instantaneous
            // bounce of a wheel over the tray. The centre ray stays unchanged.
            float height = volume.Bounds.max.y;
            var eye = view.transform;
            float wanted = walkFov;
            if (previewing && !Blocked || Robot.transform.position.y > -.12f)
            {
                var support = previewing && !Blocked ? goal
                    : new Pose(Robot.transform.position,Robot.transform.rotation);
                var top = support.position + support.rotation * new Vector3(volume.Bounds.center.x, height, volume.Bounds.center.z);
                var local = eye.InverseTransformPoint(top);
                if (local.z > .5f && Mathf.Abs(local.x) < local.z)
                {
                    float angle = Mathf.Atan2(local.y, Mathf.Max(.1f,local.z - .19f)) * Mathf.Rad2Deg;
                    wanted = Mathf.Clamp(2f * angle + 7, walkFov, 104);
                }
            }
            float target = Mathf.Lerp(view.fieldOfView, wanted, 1 - Mathf.Exp(-9f * Time.deltaTime));
            view.fieldOfView = Mathf.MoveTowards(view.fieldOfView, target, 125f * Time.deltaTime);
        }

        Pose Support(bool onTable) => onTable ? workbench.RobotTablePose : new Pose(
            deliveryZone.transform.position + deliveryZone.transform.rotation * platformOffset, deliveryZone.transform.rotation);

        CarryVolume Shape(bool onTable) => bob && onTable ? bob.SupportShape : volume;

        bool Obstructed(Pose target, bool onTable) => !Shape(onTable).Path(
            new Pose(target.position + Vector3.up * .085f, target.rotation), target, out _);

        public Transform PreviewDrop(Ray ray, float reach)
        {
            Transform destination = FindDestination(ray, reach, out bool onTable);
            previewing = IsCarrying && destination != null;
            Blocked = false;
            if (previewing)
            {
                preview = Support(onTable);
                Blocked = Obstructed(preview,onTable);
                Shape(onTable).Draw(preview, Blocked);
            }
            IsAimingAtSupport = previewing && !Blocked;
            bool introduction = session != null && session.IsIntroductionPending;
            if (tablePlacementHint != null) tablePlacementHint.SetActive(IsCarrying && (introduction || destination != null && onTable));
            if (windowPlacementHint != null) windowPlacementHint.SetActive(IsCarrying && destination != null && !onTable);
            return Blocked ? null : destination;
        }

        Transform FindDestination(Ray ray, float reach, out bool onTable)
        {
            bool hit = Physics.Raycast(ray, out RaycastHit target, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (session != null && session.IsIntroductionPending)
            {
                onTable = hit && target.collider.GetComponentInParent<Workbench>() == workbench
                    && (target.collider == serviceMat || target.collider.name == "TableTop");
                return onTable ? workbench.transform : null;
            }
            onTable = hit && target.collider.GetComponentInParent<Workbench>() == workbench;
            if (session != null && (session.BobState != null || session.ZhuzhaState != null) && !session.IsRepairComplete)
                return onTable ? workbench.transform : null;
            bool onDelivery = deliveryZone != null && deliveryZone.Raycast(ray, out RaycastHit zoneHit, reach)
                && (!hit || target.collider == deliveryZone || zoneHit.distance <= target.distance + .05f);
            return onTable ? workbench.transform : onDelivery ? deliveryZone.transform : null;
        }

        public bool TryDrop(Ray ray, float reach)
        {
            if (!IsCarrying || Robot == null) { CancelCarry(); return false; }
            Transform destination = FindDestination(ray, reach, out bool onTable);
            return Place(destination, onTable);
        }

        // Latch the selected support on release so turning the camera can't redirect
        // the final movement. IsCarrying stays true until contact (also blocks saves).
        internal bool Settle(Ray ray, float reach, out bool placed)
        {
            placed = false;
            if (!Landing)
            {
                landingPlace = FindDestination(ray, reach, out landingOnTable);
                if (!landingPlace || Blocked) { CancelCarry(); return true; }
                Landing = true;
                landingTime = lowered = 0;
            }
            var held = Robot.transform;
            landingTime += Time.deltaTime;
            Pose above = new(preview.position + Vector3.up * .085f, preview.rotation);
            if (lowered == 0 && (Vector3.Distance(held.position, above.position) > .018f
                || Quaternion.Angle(held.rotation, above.rotation) > 1))
            {
                if (bob && !bob.Tip(false,out bool caught))
                {
                    if (caught) CancelCarry();
                    return caught;
                }
                volume.Follow(above, 22f, 1.1f);
                workbench.SynchronizeRobotPhysics();
                if (landingTime > 1.25f) { CancelCarry(); return true; }
                return false;
            }
            if (bob && landingOnTable && !bob.Tip(true,out bool blocked))
            {
                if (blocked) CancelCarry();
                return blocked;
            }
            // Match the return of the lens to the descent. A close approach
            // needs a little longer to restore the walk angle without a cut.
            if (lowered == 0) settlingFov = carryView ? carryView.fieldOfView : walkFov;
            float duration = .13f + .004f * Mathf.Abs(settlingFov - walkFov);
            lowered = Mathf.Min(1, lowered + Mathf.Min(.05f,Time.deltaTime) / duration);
            if (carryView) carryView.fieldOfView = Mathf.SmoothStep(settlingFov, walkFov, lowered);
            Pose next = new(Vector3.Lerp(above.position, preview.position, Mathf.SmoothStep(0, 1, lowered)), preview.rotation);
            if (!Shape(landingOnTable).Path(new Pose(held.position, held.rotation), next, out _)) { CancelCarry(); return true; }
            held.SetPositionAndRotation(next.position, next.rotation);
            workbench.SynchronizeRobotPhysics();
            if (lowered < 1) return false;
            placed = Place(landingPlace, landingOnTable);
            return true;
        }

        bool Place(Transform destination, bool onTable)
        {
            if (destination && Obstructed(Support(onTable),onTable)) destination = null;
            RestoreColliders();
            IsCarrying = false;
            ClearPlacementHints();
            if (destination != null)
            {
                IsAtDelivery = !onTable;
                previousPlace = onTable ? null : deliveryZone.transform;
                workbench.PositionRobot(previousPlace);
                WorkshopAudio.Play(WorkshopSound.RobotPlace, .32f, Robot.transform.position);
                return true;
            }
            workbench.PositionRobot(previousPlace);
            IsAtDelivery = fromDelivery;
            return false;
        }

        void RestoreColliders()
        {
            foreach (Collider collider in heldColliders) if (collider != null) collider.enabled = true;
            heldColliders.Clear();
        }

        public void CancelCarry()
        {
            ClearPlacementHints();
            if (!IsCarrying) return;
            RestoreColliders();
            IsCarrying = false;
            if (workbench != null) workbench.PositionRobot(previousPlace);
            IsAtDelivery = fromDelivery;
        }

        void ClearPlacementHints()
        {
            if (carryView) carryView.fieldOfView = walkFov;
            carryView = null;
            previewing = Blocked = Landing = false;
            landingPlace = null;
            volume = null;
            bob = null;
            zhuzha = null;
            IsAimingAtSupport = false;
            if (tablePlacementHint != null) tablePlacementHint.SetActive(false);
            if (windowPlacementHint != null) windowPlacementHint.SetActive(false);
        }

        void OnDisable() => CancelCarry();
    }
}
