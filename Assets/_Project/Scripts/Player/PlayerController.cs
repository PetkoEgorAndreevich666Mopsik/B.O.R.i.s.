using System.Collections;
using UnityEngine;

namespace BORis
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] Camera view;
        [SerializeField] float speed = 3f;
        [SerializeField] float mouseSensitivity = 0.12f;
        CharacterController body;
        float pitch;
        float verticalSpeed;
        Coroutine cameraReturn;
        Vector3 returnPosition;
        Quaternion returnRotation;
        float returnFieldOfView;

        public Camera View => view;
        public bool IsReturning => cameraReturn != null;

        void Awake() => body = GetComponent<CharacterController>();

        internal void PlaceAt(Transform spawn)
        {
            body.enabled = false;
            transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            pitch = 0f;
            verticalSpeed = 0f;
            view.transform.localRotation = Quaternion.identity;
            body.enabled = true;
        }

        internal void FaceObject(Vector3 target)
        {
            Vector3 delta = target - view.transform.position;
            transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(delta, Vector3.up));
            pitch = -Mathf.Asin(delta.normalized.y) * Mathf.Rad2Deg;
            view.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        public void Tick(Vector2 move, Vector2 look)
        {
            if (IsReturning) return;
            look *= GameplaySettings.TurnMultiplier;
            transform.Rotate(0f, look.x * mouseSensitivity, 0f);
            pitch = Mathf.Clamp(pitch - look.y * mouseSensitivity, -80f, 80f);
            view.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            verticalSpeed = body.isGrounded ? -2f : verticalSpeed + Physics.gravity.y * Time.deltaTime;
            Vector3 velocity = (transform.right * move.x + transform.forward * move.y) * speed;
            velocity.y = verticalSpeed;
            body.Move(velocity * Time.deltaTime);
        }

        // Keep the witness camera in place while turning the player under it.
        // The normal return animation then settles on the speaker.
        internal Quaternion FaceOnReturn(Vector3 eye, Vector3 target)
        {
            Vector3 direction = target - transform.TransformPoint(eye);
            Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (flat.sqrMagnitude > .001f)
            {
                var previous = new Pose(view.transform.position, view.transform.rotation);
                transform.rotation = Quaternion.LookRotation(flat);
                view.transform.SetPositionAndRotation(previous.position, previous.rotation);
                pitch = Mathf.Clamp(-Mathf.Atan2(direction.y, flat.magnitude) * Mathf.Rad2Deg, -80f, 80f);
            }
            return Quaternion.Euler(pitch, 0f, 0f);
        }

        public void ReturnView(Vector3 position, Quaternion rotation, bool smooth, float? fieldOfView = null)
        {
            if (cameraReturn != null) StopCoroutine(cameraReturn);
            cameraReturn = null;
            returnPosition = position;
            returnRotation = rotation;
            returnFieldOfView = fieldOfView ?? view.fieldOfView;
            if (smooth && isActiveAndEnabled) cameraReturn = StartCoroutine(AnimateReturn());
            else FinishReturn();
        }

        IEnumerator AnimateReturn()
        {
            Vector3 startPosition = view.transform.localPosition;
            Quaternion startRotation = view.transform.localRotation;
            float startFieldOfView = view.fieldOfView;
            for (float elapsed = 0f; elapsed < .45f; elapsed += Time.deltaTime)
            {
                float t = Mathf.SmoothStep(0f, 1f, elapsed / .45f);
                view.transform.SetLocalPositionAndRotation(Vector3.Lerp(startPosition, returnPosition, t),
                    Quaternion.Slerp(startRotation, returnRotation, t));
                view.fieldOfView = Mathf.Lerp(startFieldOfView, returnFieldOfView, t);
                yield return null;
            }
            FinishReturn();
        }

        void FinishReturn()
        {
            if (view != null) view.transform.SetLocalPositionAndRotation(returnPosition, returnRotation);
            if (view != null) view.fieldOfView = returnFieldOfView;
            cameraReturn = null;
        }

        void OnDisable()
        {
            if (cameraReturn == null) return;
            StopCoroutine(cameraReturn);
            FinishReturn();
        }
    }
}
