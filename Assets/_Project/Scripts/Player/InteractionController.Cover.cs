using UnityEngine;

namespace BORis
{
    public sealed partial class InteractionController
    {
        ScrewFastener coverPin;
        Vector3 coverStart;
        float coverTravel;
        bool coverEngaged, clearOfRail, coverStrained, coverSpring;
        Vector2 railExitPointer;
        bool IsBorisLid => HeldPart != null && robot != null && robot.IsIntroduction && HeldPart == robot.Cover;

        void BeginCoverPull(Vector2 pointer, Vector3 contact, ScrewFastener pin)
        {
            SelectTool(null);
            HeldPart = robot.Cover;
            placementDragging = true;
            placementPointer = pointer;
            localGrip = HeldPart.transform.InverseTransformPoint(contact);
            coverPin = pin;
            coverStart = contact;
            coverTravel = HeldPart.GuideDepth;
            coverSpring = HeldPart.IsReleased && coverTravel == 0f;
            coverStrained = false;
            placementPlane = new Plane(player.View.transform.forward, contact);
            if (!pin) placement = new PartPlacement(HeldPart);
            Say("");
        }

        void TickCoverPull(Ray ray, bool confirm)
        {
            if (!placementPlane.Raycast(ray, out float t)) { EndCoverPull(); return; }
            Vector3 delta = ray.GetPoint(t) - coverStart;
            if (!coverPin)
            {
                // Project the actual stroke onto the screen, including after orbit/zoom.
                var a = HeldPart.InstallationAnchor;
                Vector3 way = Vector3.ProjectOnPlane(-a.up, placementPlane.normal);
                float stroke = Vector3.Dot(delta, way) / Mathf.Max(.16f, way.sqrMagnitude);
                float depth = HeldPart.GuideDepth + stroke / RepairPart.RailLength;
                MoveOnRails(depth, confirm, delta - stroke * way);
                return;
            }
            Vector3 pin = coverPin.transform.localPosition;
            Vector3 diagonal = new(-pin.x, -pin.y, 0f);
            float lever = Mathf.Clamp01(Vector3.Dot(localGrip - pin, diagonal) / (2f * diagonal.sqrMagnitude));
            float pull = Mathf.Clamp01(delta.magnitude / .09f) * lever;
            HeldPart.PreviewGuide(0, pin, Quaternion.AngleAxis(11f * pull, Vector3.Cross(diagonal, Vector3.back)));
            PlacementContact = pull > .06f ? coverPin.transform.position : null;
            if (pull > .28f && !coverStrained)
            {
                coverStrained = true;
                WorkshopAudio.Play(WorkshopSound.FrameCatch, .14f, coverPin.transform.position);
            }
            if (confirm)
            {
                if (pull > .1f) WorkshopAudio.Play(WorkshopSound.BoardOnSupports, .1f, coverStart);
                EndCoverPull();
            }
        }

        void EndCoverPull() => EndCoverPull(HeldPart.GuideDepth, HeldPart.IsReleased);

        void EndCoverPull(float depth, bool released)
        {
            HeldPart.RestoreGuide(depth, released);
            HeldPart = null;
            coverPin = null;
            placementDragging = false;
            HidePlacementTargets();
        }

        void MoveOnRails(float depth, bool confirm, Vector3 sideways)
        {
            var lid = HeldPart;
            var a = lid.InstallationAnchor;
            float next = Mathf.Clamp01(depth);
            PlacementContact = null;
            if (!placement.ClearRail(coverTravel, next, coverSpring))
            {
                PlacementContact = placement.Contact;
                next = coverTravel;
            }
            else if (sideways.magnitude > .032f || depth < -.12f)
            {
                float side = Mathf.Sign(Vector3.Dot(sideways, a.right));
                PlacementContact = a.TransformPoint(side * .40f, (1 - next) * RepairPart.RailLength, -.05f);
            }
            lid.RailMotion(Mathf.Abs(next - coverTravel) * RepairPart.RailLength);
            coverTravel = next;
            if (next * RepairPart.RailLength >= RepairPart.SeatingTolerance) coverSpring = false;
            Vector3 offset = RepairPart.RailOffset(next, coverSpring);
            if (lid.IsInstalled)
            {
                float rock = Mathf.Clamp(Vector3.Dot(sideways, a.right) * 45, -3f, 3f) * (1 - next);
                lid.PreviewGuide(next, default, Quaternion.AngleAxis(rock, Vector3.up), coverSpring);
            }
            else if (!placement.ApproachCover(new Pose(a.TransformPoint(offset), a.rotation)))
            {
                if (placement.Obstacle) PlacementContact = placement.Contact;
                if (confirm) CancelPart();
                return;
            }

            if (next >= 1f && (lid.IsInstalled || (depth - 1f) * RepairPart.RailLength > .002f || confirm))
            {
                lid.RailMotion(0f);
                if (lid.IsInstalled)
                {
                    if (!robot.TryPlace(lid, false, out string reason, guided: true))
                    { EndCoverPull(); Say(reason); return; }
                    lid.SetSupported(true);
                    placementRotation = a.rotation;
                    gripOffset = lid.transform.TransformVector(localGrip);
                    placementPlane = new Plane(player.View.transform.forward, lid.transform.position + gripOffset);
                }
                coverEngaged = clearOfRail = false;
                railExitPointer = point.ReadValue<Vector2>();
                SetDropAnchor(null);
                WorkshopAudio.Play(WorkshopSound.PartPickUp, .21f, lid.transform.position);
                if (confirm) ParkCover();
                return;
            }

            bool seat = offset.magnitude <= RepairPart.SeatingTolerance;
            if (seat && !placement.Fits(a))
            {
                SetDropAnchor(null);
                if (placement.Obstacle) PlacementContact = placement.Contact;
                if (confirm) RejectPlacement();
                return;
            }
            SetDropAnchor(seat ? a : null);
            if (!confirm) return;
            if (coverSpring || (lid.IsInstalled && !lid.IsReleased && next == 0f))
            { EndCoverPull(); return; }
            if (!lid.IsInstalled && !robot.TryPlace(lid, true, out string error, guided: true))
            { CancelPart(); Say(error); return; }
            if (seat)
            {
                WorkshopAudio.Play(WorkshopSound.PartInstall, .23f, a.position);
                GetComponent<RepairFeedback>()?.Pulse(lid.transform, true);
            }
            coverEngaged = false;
            EndCoverPull(seat ? 0f : next, !seat);
            if (!activeWorkbench.IsFocused) activeWorkbench.Focus(null);
        }

        void ParkCover()
        {
            var lid = HeldPart;
            placementDragging = coverEngaged = false;
            HeldPart = null;
            HidePlacementTargets();
            lid.StowOnTray(true);
            if (!activeWorkbench.IsFocused) activeWorkbench.Focus(null);
        }

        void MoveLooseCover(Ray ray, bool confirm)
        {
            var lid = HeldPart;
            var a = lid.InstallationAnchor;
            PlacementContact = null;
            Vector3 grip = a.TransformVector(localGrip);
            Vector3 mouth = a.TransformPoint(RepairPart.RailOffset(1f)) + grip;
            Plane front = new(a.forward, mouth);
            if (front.Raycast(ray, out float t) && robot.CanPlace(lid, true, out _))
            {
                Vector3 miss = Quaternion.Inverse(a.rotation) * (ray.GetPoint(t) - mouth);
                float depth = 1f - miss.y / RepairPart.RailLength;
                if (coverEngaged)
                {
                    MoveOnRails(depth, confirm, a.right * miss.x);
                    return;
                }
                // Wait for new hand movement, not a detour away from the mouth.
                if (point.ReadValue<Vector2>() != railExitPointer) clearOfRail = true;
                if (Mathf.Abs(miss.x) < .32f && miss.y > -.18f && miss.y < .35f)
                {
                    bool aligned = clearOfRail && Mathf.Abs(miss.x) <= .008f && miss.y >= -.002f && miss.y < .026f;
                    float skew = Mathf.Clamp(miss.x * 75f, -11f, 11f);
                    Quaternion turn = a.rotation * Quaternion.AngleAxis(-skew, Vector3.forward);
                    Pose pose = new(ray.GetPoint(t) - turn * localGrip, turn);
                    if (aligned) pose = new Pose(mouth - grip + a.up * miss.y, a.rotation);
                    bool reached = placement.ApproachCover(pose);
                    if (placement.Obstacle) PlacementContact = placement.Contact;
                    else if (!aligned && miss.y >= -.022f)
                        PlacementContact = a.TransformPoint(Mathf.Sign(miss.x) * .4f, 0f, -.05f);
                    if (aligned && reached)
                    {
                        coverEngaged = true;
                        coverSpring = false;
                        coverTravel = Mathf.Clamp01(depth);
                        WorkshopAudio.Play(WorkshopSound.FrameCatch, .1f, mouth);
                        if (confirm && coverTravel < 1f)
                        {
                            MoveOnRails(depth, true, Vector3.zero);
                            return;
                        }
                    }
                    if (confirm) ParkCover();
                    return;
                }
            }
            if (confirm) { ParkCover(); return; }
            if (!placementPlane.Raycast(ray, out float distance)) return;
            placement.Follow(ray.GetPoint(distance), placementRotation, gripOffset);
            if (placement.Obstacle) PlacementContact = placement.Contact;
        }
    }
}
