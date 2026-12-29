using System.Collections;
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisWalk
    {
        // Align with the clear opening, independently of the sliding panel.
        // Both turns happen well away from the jambs and the curtain switch.
        Vector3 passage;
        Vector3 Inside => passage - Vector3.forward * 1.58f;
        Vector3 BesideDoor => Inside - Vector3.right * 1.95f;
        Vector3 Outside => passage + Vector3.forward * 1.3f;
        static readonly Quaternion OutToSea = Quaternion.Euler(0, 180, 0);
        // 30 cm for the mechanic plus 70 cm for the gripper and body sway.
        const float WalkClearance = 1f;

        internal IEnumerator FollowHorn(Camera view, Vector3 passageCenter)
        {
            passage = passageCenter;
            AtCounter = false;
            IsWalking = true;
            PlantFeet();
            player = view ? view.transform : null;
            var rest = head.localRotation;
            for (float t = 0; t < .43f; t += Time.deltaTime)
            {
                head.localRotation = Quaternion.Slerp(rest, Quaternion.Euler(3, -35, -4), Ease(t, 0, .43f));
                yield return null;
            }
            Vector3 bend = new(CounterApproach.x, 0, BesideDoor.z);
            yield return WalkLeg(ramp.Counter, CounterApproach);
            yield return WalkLeg(CounterApproach, bend);
            yield return WalkLeg(bend, BesideDoor);
            yield return Turn(BesideDoor, Across);
        }

        IEnumerator WalkLeg(Vector3 from, Vector3 goal, bool turn = true)
        {
            Quaternion facing = Quaternion.LookRotation(from - goal);
            if (turn) yield return Turn(from, facing);
            float duration = Vector3.Distance(from, goal) / 1.22f;
            var listening = head.localRotation;
            Vector3 at = from;
            for (float t = 0; t < duration;)
            {
                Vector3 ahead = Vector3.MoveTowards(at, goal, .25f);
                if (Blocked(at, ahead, WalkClearance))
                    yield return WaitForClearance(at, facing, ahead, false, WalkClearance);
                t += Time.deltaTime;
                // Short acceleration and deceleration without speeding up long legs.
                float u = Mathf.Clamp01(t / duration);
                float travel = u - .052f * Mathf.Sin(u * 2f * Mathf.PI);
                Vector3 next = Vector3.Lerp(from, goal, travel);
                Stride(next, facing, Vector3.Distance(next, at), .36f, false);
                head.localRotation = Quaternion.Slerp(listening, Quaternion.identity, Ease(t, 0, .55f));
                at = next;
                yield return null;
            }
        }

        internal bool DoorwayClear(bool canCross)
        {
            WaitingForPlayer = canCross && (Blocked(BesideDoor, Inside, WalkClearance)
                || Blocked(Inside, Outside, WalkClearance));
            return canCross && !WaitingForPlayer;
        }

        internal void WaitAtDoor()
        {
            var delta = player ? player.position - pivot.position : Vector3.right;
            float yaw = Mathf.Clamp(-Mathf.Atan2(delta.z, delta.x) * Mathf.Rad2Deg, -58, 58);
            var look = Quaternion.Euler(4 + Mathf.Sin(Time.time * 1.4f), yaw, -3);
            head.localRotation = Quaternion.Slerp(head.localRotation, look, 1 - Mathf.Exp(-5 * Time.deltaTime));
        }

        internal IEnumerator CrossThreshold()
        {
            yield return WalkLeg(BesideDoor, Inside, false);
            yield return WalkLeg(Inside, Outside);
        }

        internal IEnumerator ToRail(Vector3 destination)
        {
            yield return WalkLeg(Outside, destination);
            yield return Turn(destination, OutToSea);
            IsWalking = false;
        }

        internal void RestoreOnTerrace(Vector3 destination)
        {
            AtCounter = IsWalking = false;
            pivot.SetPositionAndRotation(destination + Vector3.up * BodyHeight, OutToSea);
            PlantFeet();
        }

        internal void WatchFerry(Vector3 eye, float time, float reply)
        {
            // The eyes find the mechanic first. Follow with the shoulders and a
            // small shift of weight, keeping both shoes fixed against the floor.
            Vector3 centre = (planted[0].position + planted[1].position) * .5f;
            Vector3 direction = eye - centre;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float look = Ease(reply, 0, .59f) - Ease(reply, 4.6f, 5.5f);
            float follow = Ease(reply, .17f, .95f) - Ease(reply, 4.86f, 5.8f);
            float shift = Mathf.Clamp(yaw / 90f, -1, 1) * follow;
            float sway = Mathf.Sin(time * 1.51f);
            pivot.SetPositionAndRotation(centre + new Vector3(.036f * shift, BodyHeight - .006f * sway, 0),
                OutToSea * Quaternion.Euler(0, shift * 31f, shift * 2f));
            for (int i = 0; i < 2; i++) PoseLeg(i, planted[i]);
            left.localRotation = Quaternion.Euler(sway * 1.6f, 0, -2f * follow) * LeftRest;
            right.localRotation = Quaternion.Euler(-sway * 1.6f, 0, 2f * follow) * RightRest;
            float aim = Mathf.Lerp(6f * Mathf.Sin(time * .48f), Mathf.Clamp(yaw, -90f, 90f), look);
            var gaze = OutToSea * Quaternion.Euler(-2 + sway + 9f * look, aim, -5f * look);
            head.rotation = Quaternion.Slerp(head.rotation, gaze, 1 - Mathf.Exp(-9 * Time.deltaTime));
        }
    }
}
