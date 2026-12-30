using UnityEngine;

namespace BORis
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WorkshopDoor : MonoBehaviour
    {
        [SerializeField] Vector3 openOffset;
        [SerializeField] float openAngle;
        [SerializeField, Min(.05f)] float travelTime = .48f;

        Vector3 closedPosition;
        Quaternion closedRotation;
        Bounds travelBounds;
        CharacterController operatorBody;
        bool targetOpen;
        float travel;
        float swingAngle;
        BoxCollider panel;
        AudioSource hinge;
        readonly Collider[] obstacles = new Collider[16];

        public float OpenFraction => Mathf.SmoothStep(0f, 1f, travel);
        internal bool HasVisionSlots { get; set; }
        internal bool ServiceWingUnlatched { get; set; }

        // Both visibility systems need the same answer. Keep the far room
        // when the glazed area reaches the edge of even a very wide view.
        internal bool BlocksView(Camera camera)
        {
            if (travel > 0 || ServiceWingUnlatched) return false;
            if (!HasVisionSlots) return true;
            Vector3 delta = transform.TransformPoint(0,1.675f,1.018f) - camera.transform.position;
            var eye = camera.transform;
            float depth = Vector3.Dot(delta,eye.forward);
            const float radius = .5f;
            if (depth < -radius) return true;
            float halfHeight = (Mathf.Max(0,depth)+radius)*Mathf.Tan(.5f*camera.fieldOfView*Mathf.Deg2Rad);
            return Mathf.Abs(Vector3.Dot(delta,eye.right)) > halfHeight*camera.aspect+radius ||
                   Mathf.Abs(Vector3.Dot(delta,eye.up)) > halfHeight+radius;
        }
        internal Vector3 PassageCenter { get; private set; }
        internal bool BorisCrossing { get; set; }
        // Resume at the intended stop. A swinging door can open to either side.
        internal int SavedPosition => !targetOpen ? 0 : swingAngle < 0f ? -1 : 1;

        internal void RestorePosition(int position)
        {
            targetOpen = position != 0;
            travel = targetOpen ? 1f : 0f;
            swingAngle = (position < 0 ? -1 : 1) * Mathf.Abs(openAngle);
            ApplyPosition();
        }

        Vector3 Latch => transform.TransformPoint(Vector3.Scale(panel.center, new Vector3(1.75f, 1f, 1.75f)));

        void Awake()
        {
            closedPosition = transform.localPosition;
            closedRotation = transform.localRotation;
            panel = GetComponent<BoxCollider>();
            travelBounds = panel.bounds;
            if (openAngle == 0f)
            {
                Vector3 worldOffset = transform.parent != null ? transform.parent.TransformVector(openOffset) : openOffset;
                // Midpoint of the gap swept by the closing edge, at floor level.
                PassageCenter = transform.position + worldOffset * .5f
                    - Vector3.Scale(worldOffset.normalized, travelBounds.extents);
                travelBounds.Encapsulate(new Bounds(travelBounds.center + worldOffset, travelBounds.size));
            }
            else
            {
                var pivot = new GameObject("Door hinge").transform;
                pivot.SetParent(transform, false);
                pivot.localPosition = Vector3.up * panel.center.y;
                hinge = pivot.gameObject.AddComponent<AudioSource>();
                hinge.clip = Resources.Load<AudioClip>("WorkshopSounds/" + WorkshopSound.HingeMotion);
                hinge.playOnAwake = false;
                hinge.loop = true;
                hinge.spatialBlend = .8f;
                hinge.minDistance = 1.5f;
                hinge.maxDistance = 12f;
                WorkshopMix.Set(hinge, 0);
            }
            travelBounds.Expand(.02f);
        }

        public bool TryToggle(CharacterController body)
        {
            if (!isActiveAndEnabled || BorisCrossing) return false;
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
            if (openAngle == 0f)
                WorkshopAudio.Play(targetOpen ? WorkshopSound.DoorOpen : WorkshopSound.DoorClose, .25f, transform.position);
            else if (targetOpen && travel <= 0f)
                WorkshopAudio.Play(WorkshopSound.LeverPress, .29f, Latch);
            return true;
        }

        void Update()
        {
            float prior = travel;
            Advance();
            if (hinge == null || AudioListener.pause) return;
            // A blocked leaf stops rubbing. Only actual contact with the frame catches the latch.
            float speed = travel == prior ? 0f : 4f * travel * (1f - travel);
            float level = WorkshopMix.Fade(hinge, .16f * speed, 5f * Time.unscaledDeltaTime);
            if (level > 0f && !hinge.isPlaying && hinge.clip != null) hinge.Play();
            else if (level == 0f && hinge.isPlaying) hinge.Stop();
            if (travel == 0f && prior > 0f) WorkshopAudio.Play(WorkshopSound.FrameCatch, .31f, Latch);
        }

        void OnDisable()
        {
            if (hinge != null) hinge.Stop();
        }

        void Advance()
        {
            if (targetOpen ? travel >= 1f : travel <= 0f) return;
            if (openAngle == 0f && operatorBody != null && travelBounds.Intersects(operatorBody.bounds))
            {
                if (!targetOpen) targetOpen = true;
            }

            float next = Mathf.MoveTowards(travel, targetOpen ? 1f : 0f, Time.deltaTime / travelTime);
            if (openAngle != 0f && BlocksSwing(next)) return;
            travel = next;
            ApplyPosition();
        }

        void ApplyPosition()
        {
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
            return OccupiedByPlayer(center,half,rotation);
        }

        internal bool OccupiedByPlayer(Vector3 center, Vector3 half, Quaternion rotation)
        {
            int count = Physics.OverlapBoxNonAlloc(center, half, obstacles, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (obstacles[i] is CharacterController) return true;
            return false;
        }
    }
}
