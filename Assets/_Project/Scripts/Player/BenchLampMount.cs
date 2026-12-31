using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace BORis
{
    // The rigid guide and light never move. The braid pays out of the guide,
    // then the grip returns under spring tension and settles like a pendulum.
    internal sealed class BenchLampMount
    {
        readonly Transform pivot, braid, grip;
        readonly float length;
        const float Contact = .035f;
        const float Overtravel = .007f;
        float lastY, stroke, extension, releaseTime, released;
        bool toggle, clicked;
        ButtonControl padButton;
        internal bool Held { get; private set; }

        internal BenchLampMount(Transform pivot, Transform braid, Transform grip)
        {
            this.pivot = pivot;
            this.braid = braid;
            this.grip = grip;
            length = -grip.localPosition.y;
        }

        internal void Grab(InputControl source)
        {
            if (Held) return;
            // Keep the initiating control even if another pad or mouse wakes up.
            padButton = source?.device is Gamepad ? source as ButtonControl : null;
            if (padButton == null && Mouse.current == null) return;
            Held = true;
            clicked = false;
            toggle = SettingsMenu.ToggleHoldEnabled;
            if (padButton == null) lastY = Mouse.current.position.ReadValue().y;
            // A rapid re-grab during the spring return is a new stroke.
            // The previous extension must never fire the next contact.
            stroke = 0;
            releaseTime = 0;
        }

        internal bool Pull()
        {
            var mouse = Mouse.current;
            bool letGo = padButton != null
                ? !padButton.device.added || !padButton.device.enabled ||
                  (toggle ? padButton.wasPressedThisFrame : !padButton.isPressed)
                : mouse == null || mouse.rightButton.wasPressedThisFrame ||
                  (toggle ? mouse.leftButton.wasPressedThisFrame : !mouse.leftButton.isPressed);
            if (letGo || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                Release();
                return false;
            }

            if (padButton != null)
            {
                // Reach the same detent after 160 ms. A single slow frame
                // should not turn a cancellable press into a full pull.
                stroke = Mathf.Min(.05f, stroke + .25f * Mathf.Min(Time.deltaTime, .06f));
            }
            else
            {
                // At the bench the grab point is absolute. In the aisle Unity
                // recentres the locked pointer, leaving only relative motion.
                float y = mouse.position.ReadValue().y;
                float movement = Cursor.lockState == CursorLockMode.Locked ? -mouse.delta.ReadValue().y : lastY - y;
                lastY = y;
                stroke = Mathf.Clamp(stroke + movement / Mathf.Max(1, Screen.height), 0, .05f);
            }
            // First take up slack, then compress the spring. Crossing the detent
            // produces a small jump, without retriggering on the return stroke.
            float drop = Mathf.Min(.006f, stroke) + Mathf.Max(0, stroke - .006f) * .85f;
            bool snap = !clicked && drop >= Contact;
            clicked |= snap;
            Pose(Mathf.Min(Contact + Overtravel, drop + (clicked ? .003f : 0)), 0);
            return snap;
        }

        void Release()
        {
            if (!Held) return;
            Held = false;
            padButton = null;
            released = extension;
            releaseTime = .97f;
        }

        internal void Reset()
        {
            Held = false;
            padButton = null;
            releaseTime = 0;
            if (pivot && braid && grip) Pose(0, 0);
        }

        internal void Tick()
        {
            if (Held || releaseTime <= 0) return;
            releaseTime = Mathf.Max(0, releaseTime - Time.deltaTime);
            float t = .97f - releaseTime;
            Pose(released * (1 - Mathf.SmoothStep(0, 1, t / .165f)),
                -1.36f * Mathf.Sin(t * 8.2f) * releaseTime * releaseTime * (released / Contact));
        }

        void Pose(float drop, float angle)
        {
            extension = drop;
            pivot.localRotation = Quaternion.Euler(angle, 0, 0);
            braid.localScale = new(1, 1 + extension / length, 1);
            grip.localPosition = Vector3.down * (length + extension);
        }
    }
}
