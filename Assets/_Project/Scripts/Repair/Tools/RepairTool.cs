using UnityEngine;

namespace BORis
{
    public abstract class RepairTool : MonoBehaviour
    {
        Vector3 homePosition;
        Quaternion homeRotation;
        Collider[] colliders;
        Camera selectedView;
        Workbench workbench;
        MasterPresence approachingHand;

        protected float Reach => 3f + (workbench != null ? workbench.CameraOffset : 0f);

        public bool IsSelected => selectedView != null;
        // The working plane passes through the tip, even for a tool
        // whose model origin is at the handle.
        internal virtual Vector3 WorkPoint => transform.position;
        // The pointer supplies the destination throughout pickup. Only the
        // hand that actually presents this tool can delay its first contact.
        internal bool IsApproaching => approachingHand && approachingHand.isActiveAndEnabled
            && !approachingHand.AtWork(this);

        protected void StartApproach(Camera camera)
        {
            var hands = camera.GetComponentInParent<MasterPresence>();
            approachingHand = hands && hands.Presents(this) ? hands : null;
        }

        // The stand may belong to a movable station or to the bench itself.
        internal Pose Dock
        {
            get
            {
                var parent = transform.parent;
                return parent ? new Pose(parent.TransformPoint(homePosition), parent.rotation * homeRotation)
                    : new Pose(homePosition,homeRotation);
            }
        }
        public abstract bool IsActive { get; }
        public abstract void Drag(Vector2 pointer);
        public abstract void End();

        protected virtual void Awake()
        {
            workbench = GetComponentInParent<Workbench>();
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
            colliders = GetComponentsInChildren<Collider>();
        }

        public void Select(Camera camera)
        {
            End();
            selectedView = camera;
            RestorePose();
        }

        public void FollowPointer(Vector2 pointer)
        {
            if (selectedView == null || IsActive) return;
            Preview(selectedView, pointer);
        }

        protected virtual void Preview(Camera camera, Vector2 pointer)
        {
            Vector3 position = camera.ScreenToWorldPoint(new Vector3(pointer.x + 12f, pointer.y - 12f, .65f));
            transform.SetPositionAndRotation(position, camera.transform.rotation * Quaternion.Euler(0f, 0f, -35f));
        }

        protected void SetColliders(bool enabled)
        {
            if (colliders == null) return;
            foreach (Collider collider in colliders)
                if (collider != null) collider.enabled = enabled;
        }

        protected void RestorePose()
        {
            approachingHand = null;
            SetColliders(!IsSelected);
            if (!IsSelected)
            {
                transform.localPosition = homePosition;
                transform.localRotation = homeRotation;
            }
        }
    }
}
