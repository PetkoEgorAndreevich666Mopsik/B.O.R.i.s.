using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        Transform stand;
        BoxCollider placement, photoHit, leaseHit, keyHit;
        Text standLabel;
        void PlayLift()
        {
            lift = gameObject.AddComponent<AudioSource>();
            lift.clip = Resources.Load<AudioClip>("WorkshopSounds/FreightLift");
            lift.playOnAwake = false;
            lift.loop = true;
            lift.volume = .15f;
            lift.Play();
        }
        bool handling;
        float RideSeconds, DoorSlide, stopTime, buzzAt;
        bool Riding => !state.caseCarried && !state.casePlaced;
        bool Packed => state.photoTaken && state.leaseTaken && state.keyTaken;
        Transform Suitcase => caseHandle.transform;

        static BoxCollider Pickup(Transform item, float width, float depth)
        {
            var box = item.gameObject.AddComponent<BoxCollider>();
            box.size = new(width, .01f, depth);
            return box;
        }

        void ApplyPockets()
        {
            photoHit.gameObject.SetActive(!state.photoTaken);
            leaseHit.gameObject.SetActive(!state.leaseTaken);
            keyHit.gameObject.SetActive(!state.keyTaken);
        }

        void PrepareLuggage()
        {
            // Older profiles had no packing step and could take the tablet in the lift.
            if (!state.packedByHand && !InPrelude)
            {
                state.casePlaced = session.Opening.HasStartedShift || state.caseOpen;
                state.caseCarried = !state.casePlaced;
            }
            state.packedByHand = true;
            if (session.ActiveOrder != null || !session.IsIntroductionPending)
                state.casePlaced = true;
            if (state.casePlaced || state.caseCarried)
                state.photoTaken = state.leaseTaken = state.keyTaken = true;
            if (state.casePlaced) state.unlocked = true;
            ApplyPockets();
            if (state.casePlaced)
            {
                PutOnStand();
                if (state.buzzPending) buzzAt = Time.time + 1;
            }
            else if (state.caseCarried) HoldByHandle();
            else if (!InPrelude) player.FaceObject(lid.position - trolley.forward * .2f);
            foreach (var panel in new[] { leftDoor, rightDoor })
                panel.gameObject.AddComponent<BoxCollider>().size = new(.934f, 2.39f, .092f);
            SetGates(Riding ? 0 : 1);
            placement.enabled = state.caseCarried;
            stopTime = Riding ? 0 : 4;
            needle.localRotation = Quaternion.Euler(0, 0, Riding ? 45f : -47f);
        }

        void SetGates(float fraction)
        {
            DoorSlide = fraction;
            float x = Mathf.Lerp(.466f, 1.43f, DoorSlide);
            leftDoor.localPosition = new(-x, 1.17f, .88f);
            rightDoor.localPosition = new(x, 1.17f, .88f);
            leftDoor.gameObject.SetActive(fraction < 1);
            rightDoor.gameObject.SetActive(fraction < 1);
        }

        void LateUpdate()
        {
            if (Time.timeScale == 0) return;
            UpdateInterior();
            if (!state.caseCarried || handling) return;
            var camera = player.View;
            // Keep a little leather and the handle in the lower right, clear of the reticle.
            Suitcase.position = camera.ViewportToWorldPoint(new(1.02f, -.21f, .49f));
            Suitcase.rotation = camera.transform.rotation * Quaternion.Euler(-74, -19, -8);
        }

        void TickLuggage()
        {
            if (Riding || stopTime < 3.5f)
            {
                if (!Riding) stopTime += Time.deltaTime;
                float slow = Mathf.SmoothStep(0, 1, stopTime / 1.1f);
                RideSeconds += Time.deltaTime * (1 - slow);
                float angle = Mathf.Lerp(45f, -32f, 1 - Mathf.Exp(-RideSeconds * .17f));
                needle.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(angle, -47, slow));
                if (!Riding)
                {
                    SetGates(Mathf.SmoothStep(0, 1, (stopTime - 1.45f) / 1.47f));
                    lift.volume = .15f * (1 - slow);
                    if (slow >= 1 && lift.isPlaying) lift.Stop();
                }
            }
            if (buzzAt > 0 && Time.time >= buzzAt)
            {
                float t = Time.time - buzzAt;
                if (state.buzzPending)
                {
                    state.buzzPending = false;
                    WorkshopAudio.Play(WorkshopSound.TabletBuzz, .28f, state.tabletTaken ? null : Suitcase.position);
                    Save();
                }
                float vibration = state.tabletTaken ? 0 : .0017f * Mathf.Sin(157 * t) * BuzzEnvelope(t);
                lid.localPosition = new(vibration * (1 - opening), .143f, .208f);
                tablet.localPosition = new(-.09f + vibration * opening, .157f, 0);
                if (t >= .74f) buzzAt = 0;
            }
        }

        void HoldByHandle()
        {
            caseHandle.enabled = false;
            placement.enabled = true;
            state.caseCarried = true;
        }

        void PutOnStand()
        {
            Suitcase.SetParent(stand, false);
            Suitcase.localPosition = new(0, .79f, 0);
            Suitcase.localRotation = Quaternion.identity;
            caseHandle.enabled = true;
            placement.enabled = false;
            state.caseCarried = false;
            state.casePlaced = true;
            standLabel.text = "ПЛАНШЕТ    /    C-07";
        }

        IEnumerator TakeCase()
        {
            handling = true;
            HoldByHandle();
            WorkshopAudio.Play(WorkshopSound.ToolPickUp, .21f, Suitcase.position);
            Save();
            var camera = player.View;
            WorkshopAudio.Play(WorkshopSound.LiftBrake, .24f, session.Opening.CorridorStart.position);
            yield return MoveProp(Suitcase, camera.ViewportToWorldPoint(new(1.02f, -.21f, .49f)),
                camera.transform.rotation * Quaternion.Euler(-74, -19, -8), .56f, .17f);
            handling = false;
        }

        IEnumerator SetDown()
        {
            handling = true;
            yield return MoveProp(Suitcase, stand.TransformPoint(0, .79f, 0), stand.rotation, .52f, .18f);
            PutOnStand();
            WorkshopAudio.Play(WorkshopSound.RobotPlace, .23f, Suitcase.position);
            state.buzzPending = true;
            buzzAt = Time.time + 1;
            Save();
            handling = false;
        }

        IEnumerator Inspect(Collider item)
        {
            handling = true;
            item.enabled = false;
            bool key = item == keyHit, photo = item == photoHit;
            var camera = player.View;
            var prop = item.transform;
            var spin = camera.transform.rotation * Quaternion.Euler(-90, photo ? 4 : key ? -9 : -2, 0);
            float depth = Mathf.Max(camera.nearClipPlane + .052f,
                (key ? .13f : photo ? .17f : .222f) / Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2));
            var centre = camera.ViewportToWorldPoint(new(.5f, .56f, depth));
            if (key) centre -= spin * Vector3.right * .052f;
            WorkshopAudio.Play(key ? WorkshopSound.ToolPickUp : WorkshopSound.PaperLift, .18f);
            yield return MoveProp(prop, centre, spin, .42f, .043f);
            curtain.gameObject.SetActive(true);
            curtain.color = Color.clear;
            caption.alpha = 1;
            subtitle.text = photo ? "Здесь мы ждали последний паром."
                : key ? "C-07… Ключ всё тот же." : "Теперь у меня своя мастерская.";
            for (float t = 0; ; t += Time.deltaTime)
            {
                if (t >= .18f && (Mouse.current?.leftButton.wasPressedThisFrame == true ||
                    Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                    Keyboard.current?.enterKey.wasPressedThisFrame == true)) break;
                if (t > 2.6f && RepairHUD.ShowControlHints) subtitle.text = "ЛКМ   ·   Убрать в карман";
                yield return null;
            }
            curtain.gameObject.SetActive(false);
            WorkshopAudio.Play(key ? WorkshopSound.PartPickUp : WorkshopSound.PaperLift, .105f);
            yield return MoveProp(prop, camera.ViewportToWorldPoint(new(.75f, -.85f, depth)),
                spin * Quaternion.Euler(0, 18, 0), .29f, 0);
            if (key) state.keyTaken = true;
            else if (photo) state.photoTaken = true;
            else state.leaseTaken = true;
            ApplyPockets();
            Save();
            changedFrame = Time.frameCount;
            handling = false;
        }

        IEnumerator TurnKey()
        {
            if (!state.keyTaken) yield break;
            handling = true;
            var door = session.Opening.EntryDoor;
            var key = keyHit.transform;
            keyHit.enabled = false;
            key.gameObject.SetActive(true);
            var axis = door.transform.right;
            var hole = door.transform.TransformPoint(-.088f, .886f, 1.159f);
            var insert = hole - axis * .117f;
            var up = door.transform.rotation * Quaternion.Euler(90, 0, 0);
            key.SetPositionAndRotation(player.View.ViewportToWorldPoint(new(.76f, -.34f, .45f)), up);
            yield return MoveProp(key, insert - axis * .08f, up, .34f, .06f);
            yield return MoveProp(key, insert, up, .16f, 0);
            WorkshopAudio.Play(WorkshopSound.PartInstall, .16f, insert);
            var twist = up * Quaternion.Euler(87, 0, 0);
            yield return MoveProp(key, insert, twist, .24f, 0);
            WorkshopAudio.Play(WorkshopSound.ConnectorOn, .18f, insert);
            yield return MoveProp(key, insert, up, .16f, 0);
            yield return MoveProp(key, insert - axis * .2f - Vector3.up * .34f, up, .25f, 0);
            key.gameObject.SetActive(false);
            state.unlocked = true;
            door.TryToggle(player.GetComponent<CharacterController>());
            Save();
            handling = false;
        }

        static IEnumerator MoveProp(Transform item, Vector3 end, Quaternion rotation, float duration, float lift)
        {
            var start = new Pose(item.position, item.rotation);
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0, 1, t / duration);
                item.SetPositionAndRotation(Vector3.Lerp(start.position, end, u) + Vector3.up * (lift * 4*u*(1-u)),
                    Quaternion.Slerp(start.rotation, rotation, u));
                yield return null;
            }
            item.SetPositionAndRotation(end, rotation);
        }

        static float BuzzEnvelope(float t) => Mathf.Clamp01(Mathf.Max(.13f - Mathf.Abs(t - .13f),
            .18f - Mathf.Abs(t - .54f)) * 35);
    }
}
