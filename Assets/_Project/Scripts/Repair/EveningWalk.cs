using System.Collections;
using UnityEngine;

namespace BORis
{
    // The player can keep walking, pause or save throughout the trip to the terrace.
    // No bench handoff or introduction camera is involved on this leg.
    internal sealed class EveningWalk : MonoBehaviour
    {
        BorisWalk walk;
        WorkshopDoor balcony;
        Camera view;
        Vector3 listener;
        float arrivedAt, glanceAt;
        internal bool Arrived { get; private set; }
        internal bool PathBlocked => walk && walk.WaitingForPlayer;
        internal bool PlayerOutside => view && balcony && view.transform.position.z >= balcony.PassageCenter.z + .65f;
        internal Vector3 Destination { get; private set; } = new(2.34f, 0, 5.83f);

        internal void AtCounter(WorkshopSession session)
        {
            if (session.Companion && session.Companion.TalkAnchor)
                StartCoroutine(Invite(session.Companion, Camera.main));
        }

        IEnumerator Invite(RobotRepair companion, Camera camera)
        {
            var head = companion.TalkAnchor;
            var rest = head.localRotation;
            WorkshopAudio.Play(WorkshopSound.BorisServo, .13f, head.position);
            for (float t = 0; t < 3.2f && camera; t += Time.deltaTime)
            {
                companion.FaceServiceVisitor(camera.transform.position);
                yield return null;
            }
            var turned = head.localRotation;
            for (float t = 0; t < 1; t += Time.deltaTime / .5f)
            {
                head.localRotation = Quaternion.Slerp(turned, rest, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            head.localRotation = rest;
        }

        internal void Begin(WorkshopSession session, bool instant)
        {
            StopAllCoroutines();
            view = Camera.main;
            balcony = session.Opening.Balcony;
            walk = session.Companion ? session.Companion.Walk : null;
            Arrived = !walk;
            if (walk) StartCoroutine(GoToTerrace(session.Opening, instant));
        }

        IEnumerator GoToTerrace(WorkshopOpening opening, bool instant)
        {
            if (instant) walk.RestoreOnTerrace(Destination);
            else
            {
                yield return walk.FollowHorn(view, balcony.PassageCenter);
                // The mechanic may lead, or stand back inside and let Boris go first.
                while (Time.timeScale == 0 || !walk.DoorwayClear(AtBalcony() && balcony.OpenFraction == 1
                    && balcony.SavedPosition != 0 && opening.CurtainProgress >= .99f))
                {
                    walk.WaitAtDoor();
                    yield return null;
                }
                balcony.BorisCrossing = true;
                yield return walk.CrossThreshold();
                balcony.BorisCrossing = false;
                if (Vector3.ProjectOnPlane(view.transform.position - Destination, Vector3.up).sqrMagnitude < 1)
                    Destination += Vector3.right * 1.25f;
                yield return walk.ToRail(Destination);
            }
            Arrived = true;
            arrivedAt = Time.time;
            glanceAt = float.NegativeInfinity;
        }

        bool AtBalcony()
        {
            if (!view) return false;
            Vector3 delta = view.transform.position - balcony.PassageCenter;
            return PlayerOutside || delta.x * delta.x + delta.z * delta.z <= 3.5f * 3.5f;
        }

        internal void LookAtPlayer()
        {
            if (!Arrived || !walk || !view) return;
            glanceAt = Time.time;
            listener = view.transform.position;
            WorkshopAudio.Play(WorkshopSound.BorisServo, .14f, walk.GetComponent<RobotRepair>().TalkAnchor.position);
        }

        void LateUpdate()
        {
            if (Arrived && walk && Time.timeScale > 0)
                walk.WatchFerry(listener, Time.time - arrivedAt, Time.time - glanceAt);
        }
    }
}
