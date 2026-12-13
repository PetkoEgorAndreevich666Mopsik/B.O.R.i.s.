using UnityEngine;

namespace BORis
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WorkshopDoor : MonoBehaviour
    {
        [SerializeField] Vector3 openOffset;
        [SerializeField] float openAngle;
        const float TravelTime = .48f;

        Vector3 closedPosition;
        Quaternion closedRotation;
        Bounds travelBounds;
        CharacterController operatorBody;
        bool targetOpen;
        float travel;
        float swingAngle;
        BoxCollider panel;
        readonly Collider[] obstacles = new Collider[16];

        public float OpenFraction => Mathf.SmoothStep(0f, 1f, travel);

        void Awake()
        {
            closedPosition = transform.localPosition;
            closedRotation = transform.localRotation;
            panel = GetComponent<BoxCollider>();
            travelBounds = panel.bounds;
            if (openAngle == 0f)
            {
                Vector3 worldOffset = transform.parent != null ? transform.parent.TransformVector(openOffset) : openOffset;
                travelBounds.Encapsulate(new Bounds(travelBounds.center + worldOffset, travelBounds.size));
            }
            travelBounds.Expand(.02f);
        }

        public bool TryToggle(CharacterController body)
        {
            if (!isActiveAndEnabled) return false;
            if (body == null) return false;
            if (openAngle == 0f && targetOpen && travelBounds.Intersects(body.bounds)) return false;

            if (!targetOpen && travel <= 0f && openAngle != 0f)
            {
                Vector3 center = transform.TransformPoint(panel.center);
                Vector3 motion = Vector3.Cross(transform.up, center - transform.position);
                swingAngle = Mathf.Abs(openAngle) * (Vector3.Dot(motion, body.bounds.center - center) > 0f ? -1f : 1f);
            }

            operatorBody = body;
            targetOpen = !targetOpen;
            WorkshopAudio.Play(targetOpen ? WorkshopSound.DoorOpen : WorkshopSound.DoorClose, .25f, transform.position);
            return true;
        }

        void Update()
        {
            if (targetOpen ? travel >= 1f : travel <= 0f) return;
            if (openAngle == 0f && operatorBody != null && travelBounds.Intersects(operatorBody.bounds))
            {
                if (!targetOpen) targetOpen = true;
            }

            float next = Mathf.MoveTowards(travel, targetOpen ? 1f : 0f, Time.deltaTime / TravelTime);
            if (openAngle != 0f && BlocksSwing(next)) return;
            travel = next;
            float fraction = OpenFraction;
            transform.SetLocalPositionAndRotation(closedPosition + openOffset * fraction,
                closedRotation * Quaternion.Euler(0f, swingAngle * fraction, 0f));
        }

        bool BlocksSwing(float next)
        {
            Quaternion localRotation = closedRotation * Quaternion.Euler(0f, swingAngle * Mathf.SmoothStep(0f, 1f, next), 0f);
            Quaternion rotation = transform.parent != null ? transform.parent.rotation * localRotation : localRotation;
            Vector3 position = closedPosition + openOffset * Mathf.SmoothStep(0f, 1f, next);
            if (transform.parent != null) position = transform.parent.TransformPoint(position);
            Vector3 scale = transform.lossyScale;
            Vector3 center = position + rotation * Vector3.Scale(panel.center, scale);
            Vector3 half = Vector3.Scale(panel.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) * .5f;
            int count = Physics.OverlapBoxNonAlloc(center, half, obstacles, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (obstacles[i] is CharacterController) return true;
            return false;
        }
    }
}
