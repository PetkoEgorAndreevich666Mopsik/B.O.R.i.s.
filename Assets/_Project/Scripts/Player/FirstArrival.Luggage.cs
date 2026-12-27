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
            WorkshopMix.Set(lift, .15f);
            lift.Play();
        }
        bool handling;
        float RideSeconds, DoorSlide, stopTime, buzzAt, buzzStart = -1;
        AudioSource buzzer;
        static readonly Vector3 RestingCase = new(0, .79f, 0);
        static readonly Vector3 RestingTablet = new(-.09f, .157f, 0);
        bool Riding => !state.caseCarried && !state.casePlaced;
        bool Packed => state.photoTaken && state.leaseTaken && state.keyTaken;
        internal Transform GuideTarget => Riding
            ? !state.photoTaken ? photoHit.transform : !state.leaseTaken ? leaseHit.transform : !state.keyTaken ? keyHit.transform : Suitcase
            : !state.unlocked ? session.Opening.EntryDoor.transform : !session.Opening.HasStartedShift ? session.Opening.MainSwitch.transform
            : state.caseCarried ? placement.transform : !state.tabletTaken ? Suitcase : null;
        Transform Suitcase => caseHandle.transform;
        Transform inFingers;
        static readonly Vector3 Handle = new(0, .082f, -.254f);

        Pose CarriedCase()
        {
            var camera = player.View;
            // Anchor the actual handle. Leave the centre free for the lock and the door.
            var grip = camera.ViewportToWorldPoint(new(.81f, .14f, .5f));
            var rotation = camera.transform.rotation * Quaternion.Euler(81, -37, -4);
            return new Pose(grip - rotation * Handle, rotation);
        }

        // The left hand stays available for the key while the right carries the case.
        internal bool TryHandContact(bool right, out Pose contact, out bool pinch)
        {
            contact = default;
            pinch = false;
            if (right && state.caseCarried && caseHandle && caseHandle.gameObject.activeInHierarchy)
            {
                contact = new Pose(Suitcase.TransformPoint(Handle), Suitcase.rotation *
                    Quaternion.LookRotation(Vector3.up, Vector3.back));
                return true;
            }
            var prop = CarryingPhoto ? photoHit.transform : inFingers;
            if (!prop || !prop.gameObject.activeInHierarchy || right == (prop == keyHit.transform)) return false;
            var edge = right ? new Vector3(.095f, 0, prop == leaseHit.transform ? -.104f : -.056f)
                : new Vector3(-.053f, 0, -.006f);
            var fingers = new Vector3(right ? -1 : 1, 0, .32f);
            contact = new Pose(prop.TransformPoint(edge), prop.rotation * Quaternion.LookRotation(fingers, Vector3.down));
            pinch = true;
            return true;
        }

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
            if (state.casePlaced) PutOnStand();
            else if (state.caseCarried) HoldByHandle();
            else if (!InPrelude) player.FaceObject(lid.position - trolley.forward * .2f);
            if (state.casePlaced && state.caseOpen) RestorePhoto();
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
            leftDoor.localPosition = GatePosition(-1, fraction);
            rightDoor.localPosition = GatePosition(1, fraction);
            // The leading edges clear the seals before the last frame of travel.
            leftDoor.gameObject.SetActive(fraction < 1);
            rightDoor.gameObject.SetActive(fraction < 1);
        }

        void LateUpdate()
        {
            if (Time.timeScale == 0) return;
            UpdateInterior();
            if (CarryingPhoto && !handling) FollowPhoto();
            if (!state.caseCarried || handling) return;
            var pose = CarriedCase();
            Suitcase.SetPositionAndRotation(pose.position, pose.rotation);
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
                    WorkshopMix.Set(lift, .15f * (1 - slow));
                    if (slow >= 1 && lift.isPlaying) lift.Stop();
                }
            }
            if (buzzer == null || state.tabletTaken) return;
            if (interaction.IsAtWorkbench || session.IsBorisWalking || interaction.ReadingCard)
            {
                // A player may go straight to the manual release and leave the tablet behind.
                if (buzzStart >= 0) StopBuzz();
                buzzAt = Time.time + 2f;
                return;
            }
            if (Time.time >= buzzAt)
            {
                state.buzzPending = false;
                buzzStart = Time.time;
                buzzAt = buzzStart + 4.8f;
                buzzer.Play();
            }
            if (buzzStart < 0) return;
            float t = Time.time - buzzStart;
            // Two taps, aligned with the motor envelope in build_arrival.py.
            float wave = BuzzEnvelope(t) * Mathf.Sin(t * 74f);
            float shake = (1 - opening) * wave;
            Suitcase.localPosition = RestingCase + new Vector3(.0048f * shake, Mathf.Abs(shake) * .0016f, 0);
            Suitcase.localRotation = Quaternion.Euler(0, .48f * shake, .23f * shake);
            tablet.localPosition = RestingTablet + Vector3.right * (.004f * opening * wave);
            if (t >= .74f) buzzStart = -1;
        }

        void StopBuzz()
        {
            state.buzzPending = false;
            if (buzzer != null) buzzer.Stop();
            buzzStart = -1;
            Suitcase.SetLocalPositionAndRotation(RestingCase, Quaternion.identity);
            tablet.localPosition = RestingTablet;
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
            Suitcase.SetLocalPositionAndRotation(RestingCase, Quaternion.identity);
            caseHandle.enabled = true;
            placement.enabled = false;
            state.caseCarried = false;
            state.casePlaced = true;
            standLabel.text = "ПЛАНШЕТ    /    C-07";
            // Resume even a pre-reminder save that has already played its one-shot buzz.
            state.buzzPending = !state.tabletTaken;
            if (!state.buzzPending) return;
            buzzAt = Time.time + 1f;
            buzzer = tablet.gameObject.AddComponent<AudioSource>();
            buzzer.playOnAwake = false;
            buzzer.clip = Resources.Load<AudioClip>("WorkshopSounds/TabletBuzz");
            buzzer.spatialBlend = .9f;
            buzzer.dopplerLevel = 0;
            buzzer.minDistance = 1.5f;
            buzzer.maxDistance = 12f;
            WorkshopMix.Set(buzzer, .28f);
        }

        IEnumerator TakeCase()
        {
            handling = true;
            HoldByHandle();
            WorkshopAudio.Play(WorkshopSound.ToolPickUp, .21f, Suitcase.position);
            Save();
            var pose = CarriedCase();
            WorkshopAudio.Play(WorkshopSound.LiftBrake, .24f, session.Opening.CorridorStart.position);
            yield return MoveProp(Suitcase, pose.position, pose.rotation, .56f, .17f);
            handling = false;
        }

        IEnumerator SetDown()
        {
            handling = true;
            yield return MoveProp(Suitcase, stand.TransformPoint(RestingCase), stand.rotation, .52f, .18f);
            PutOnStand();
            WorkshopAudio.Play(WorkshopSound.RobotPlace, .23f, Suitcase.position);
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
            inFingers = prop;
            var spin = camera.transform.rotation * Quaternion.Euler(-90, photo ? 4 : key ? -9 : -2, 0);
            float depth = Mathf.Max(camera.nearClipPlane + .052f,
                (key ? .13f : photo ? .17f : .222f) / Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2));
            var centre = camera.ViewportToWorldPoint(new(.5f, .56f, depth));
            if (key) centre -= spin * Vector3.right * .052f;
            WorkshopAudio.Play(key ? WorkshopSound.ToolPickUp : WorkshopSound.PaperLift, .18f);
            yield return MoveProp(prop, centre, spin, .42f, .043f);
            curtain.gameObject.SetActive(true);
            curtain.color = Color.clear;
            if (photo) caption.Say("Здесь мы", "ждали", "последний паром.");
            else if (key) caption.Say("C-07…", "Ключ", "всё тот же.", .52f);
            else caption.Say("Теперь", "у меня", "своя мастерская.");
            for (float t = 0; ; t += Time.deltaTime)
            {
                if (Time.timeScale != 0 && t >= .18f && (Mouse.current?.leftButton.wasPressedThisFrame == true ||
                    Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                    Keyboard.current?.enterKey.wasPressedThisFrame == true)) break;
                caption.Animate(t);
                yield return null;
            }
            curtain.gameObject.SetActive(false);
            WorkshopAudio.Play(key ? WorkshopSound.PartPickUp : WorkshopSound.PaperLift, .105f);
            yield return MoveProp(prop, camera.ViewportToWorldPoint(new(.75f, -.85f, depth)),
                spin * Quaternion.Euler(0, 18, 0), .29f, 0);
            if (key) state.keyTaken = true;
            else if (photo) state.photoTaken = true;
            else state.leaseTaken = true;
            inFingers = null;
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
            inFingers = key;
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
            inFingers = null;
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
