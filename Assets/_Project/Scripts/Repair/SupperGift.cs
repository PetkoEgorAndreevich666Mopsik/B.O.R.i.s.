using System;
using UnityEngine;

namespace BORis
{
    // The visit after Z-001 never occupies the bench or creates a second order.
    internal sealed class SupperGift : IDisposable
    {
        readonly WorkshopSession session;
        readonly Transform outside, platform;
        readonly Collider mat;
        readonly BobServiceRig bob;
        readonly Pose seat;
        Pose pickup;
        float pickupTime;
        bool detached, carried, placed;
        Coroutine landing;
        SupperNote postcard;

        internal Transform Tray { get; }
        internal Transform Note { get; }
        internal bool ReadingNote => postcard && postcard.gameObject.activeSelf;

        internal SupperGift(WorkshopSession session)
        {
            this.session = session;
            platform = session.Transport.Reception;
            outside = platform.parent.Find("OutsideArrival");
            mat = session.BenchTarget.GetComponent<Collider>();
            Vector3 centre = mat.bounds.center - mat.transform.forward * .18f;
            centre.y = mat.bounds.max.y + .046f;
            // Turn the place setting so the folded card faces the front of the bench.
            seat = new Pose(centre, mat.transform.rotation * Quaternion.Euler(0, 20, 0));

            GameObject source = null;
            foreach (var order in session.Orders)
                if (order && order.OrderId == "B-001") source = order.ServiceModel;
            bob = new BobServiceRig(session.gameObject.scene, source);
            Tray = bob.Node("Tray");
            bob.PrepareSupper(outside.position, platform.rotation);
            Note = Tray.Find("Записка с причала");
            bob.Root.gameObject.SetActive(false);
        }

        // On his social visit Bob rolls past the reception line.
        Vector3 Stop => platform.position + platform.parent.forward * .68f;

        internal void Present(float beltProgress, float lift)
        {
            bob.Root.gameObject.SetActive(true);
            bob.Root.position = Vector3.Lerp(outside.position, Stop, beltProgress);
            bob.OfferSupper(Mathf.SmoothStep(0, 1, lift));
        }

        void Detach()
        {
            if (detached) return;
            detached = true;
            Tray.SetParent(null, true);
        }

        internal void Depart(float beltProgress)
        {
            Detach();
            if (beltProgress <= 0)
            {
                bob.Root.gameObject.SetActive(false);
                return;
            }
            bob.Root.position = Vector3.Lerp(outside.position, Stop, beltProgress);
            float distance = Vector3.Distance(Stop, bob.Root.position);
            bob.WithdrawHand(Mathf.SmoothStep(0, 1, distance / .45f));
        }

        internal void Carry(Camera view)
        {
            if (placed) return;
            if (!carried)
            {
                Detach();
                carried = true;
                pickup = new Pose(Tray.position, Tray.rotation);
                pickupTime = bob.Root.gameObject.activeSelf ? Time.time : Time.time - 1;
            }
            // Keep the tea level. Bring the tray closer when looking down at the worktop.
            var eye = view.transform;
            var yaw = Quaternion.Euler(0, eye.eulerAngles.y, 0);
            var reach = eye.rotation * new Vector3(.17f, -.27f, .71f);
            if (Physics.SphereCast(eye.position, .218f, reach.normalized, out var hit,
                reach.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                reach = reach.normalized * Mathf.Max(.28f, hit.distance - .01f);

            float t = Mathf.SmoothStep(0, 1, (Time.time - pickupTime) / .43f);
            // Lift the pin free of the palm before pulling the tray towards the player.
            float travel = Mathf.InverseLerp(.18f, 1, t);
            var point = Vector3.Lerp(pickup.position, eye.position + reach, travel);
            point.y += .076f * Mathf.Min(1, t / .18f) * (1 - travel);
            Tray.SetPositionAndRotation(point, Quaternion.Slerp(pickup.rotation, yaw, travel));
        }

        internal void Place()
        {
            if (placed) return;
            placed = true;
            Detach();
            if (carried) landing = session.StartCoroutine(SetDown());
            else Tray.SetPositionAndRotation(seat.position, seat.rotation);
        }

        System.Collections.IEnumerator SetDown()
        {
            var start = new Pose(Tray.position, Tray.rotation);
            for (float elapsed = 0; elapsed < .36f; elapsed += Time.deltaTime)
            {
                float t = Mathf.SmoothStep(0, 1, elapsed / .36f);
                var point = Vector3.Lerp(start.position, seat.position, t);
                point.y += .08f * Mathf.Sin(Mathf.PI * t);
                Tray.SetPositionAndRotation(point, Quaternion.Slerp(start.rotation, seat.rotation, t));
                yield return null;
            }
            Tray.SetPositionAndRotation(seat.position, seat.rotation);
            WorkshopAudio.Play(WorkshopSound.ModuleOnMat, .25f, Tray.position);
            landing = null;
        }

        static Ray Aim(Camera view) => new(view.transform.position, view.transform.forward);

        internal bool AimingAtTray(Camera view)
        {
            if (!view || detached || !bob.Root.gameObject.activeInHierarchy) return false;
            var target = new Bounds(Tray.position + Vector3.up * .05f, new Vector3(.46f, .25f, .46f));
            var ray = Aim(view);
            return target.IntersectRay(ray, out float distance) && distance <= 3f
                && !Physics.Raycast(ray, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        internal bool AimingAtMat(Camera view)
        {
            if (!view || placed) return false;
            var ray = Aim(view);
            if (!Physics.Raycast(ray, out var hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            if (hit.collider == mat) return true;
            // The round top and the mat are flush. Resolve only a tie on
            // this bench, without reaching past the rim or through a prop.
            return hit.collider.name == "TableTop" && hit.transform.parent == mat.transform.parent
                && mat.Raycast(ray, out var pad, 3f) && Mathf.Abs(pad.distance - hit.distance) < .0005f;
        }

        internal bool AimingAtNote(Camera view)
        {
            if (!view || !placed || landing != null || ReadingNote) return false;
            // Allow a margin around the small piece of paper and the lip of the tray.
            var target = new Bounds(Note.TransformPoint(0, .047f, .008f), new Vector3(.25f, .19f, .17f));
            var ray = Aim(view);
            return target.IntersectRay(ray, out float distance) && distance <= 2.6f
                && !Physics.Raycast(ray, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        internal void ReadNote(bool open)
        {
            if (open == ReadingNote || !placed || landing != null) return;
            if (!postcard) postcard = SupperNote.Create(session);
            Note.gameObject.SetActive(!open);
            postcard.gameObject.SetActive(open);
        }

        public void Dispose()
        {
            if (landing != null && session) session.StopCoroutine(landing);
            if (postcard) UnityEngine.Object.Destroy(postcard.gameObject);
            if (detached && Tray) UnityEngine.Object.Destroy(Tray.gameObject);
            bob.Dispose();
        }
    }
}
