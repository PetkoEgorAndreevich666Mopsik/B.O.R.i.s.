#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class BorisLife
    {
        public const string CardTrialKey = "BORis.Life.NextCardTrial";
        enum Grasp { Open, Closing, Sensing, Holding, Releasing, Empty }
        const float MatHeight = .292f, PadContact = .78f;
        readonly Vector3 handHome = new(-.067f,.454f,0);
        readonly Vector3 cardHome = new(.221f,MatHeight,0);
        Transform cardRoot, loadMark, wristCarriage, contactShade;
        Material shade;
        Color matColour;
        Renderer sensorLight, replyLight;
        AudioSource paperLift, cardDrop, cardMotor, padTouch, padRelay;
        Grasp grasp;
        bool fault = true, carrying, retryBlocked;
        float stroke, phaseTime, loadTravel, fallSpeed, cardTilt;
        Vector3 dragOffset, pointerCorrection, support;
        bool Pinched => grasp is Grasp.Sensing or Grasp.Holding;
        Side TrialArm => limbs[0];

        void ResetCard(bool faulty)
        {
            fault = faulty;
            carrying = retryBlocked = false;
            grasp = Grasp.Open;
            stroke = phaseTime = loadTravel = fallSpeed = cardTilt = 0;
            cardRoot.SetPositionAndRotation(cardHome, Quaternion.identity);
            support = cardHome;
            foreach (var source in GetComponentsInChildren<AudioSource>()) source.Stop();
            PoseGrip();
            TrialLabels();
        }

        // Card motion stays in the plane of the opposed pads. Preserve the picked
        // point, including a grab at a corner, under an oblique camera.
        Vector3 OnCardPlane(Vector2 pointer)
        {
            var ray = view.ScreenPointToRay(pointer);
            return ray.origin - ray.direction * (ray.origin.z / ray.direction.z);
        }

        bool HitCard(Vector2 pointer)
        {
            var ray = view.ScreenPointToRay(pointer);
            var local = new Ray(cardRoot.InverseTransformPoint(ray.origin),
                cardRoot.InverseTransformDirection(ray.direction));
            return new Bounds(new(0,-.194f,0),new(.322f,.196f,.071f)).IntersectRay(local)
                || new Bounds(new(0,-.05f,-.005f),new(.16f,.10f,.099f)).IntersectRay(local);
        }

        void PickCard(Vector2 pointer)
        {
            carrying = true;
            fallSpeed = 0;
            dragOffset = cardRoot.position - OnCardPlane(pointer);
            pointerCorrection = Vector3.zero;
            paperLift.Play();
            if (Pinched) OpenFingers();
        }

        void DropPlayerGrip()
        {
            if (!carrying) return;
            carrying = false;
            if (grasp == Grasp.Sensing && fault) phaseTime = 0;
            if (!Pinched && grasp == Grasp.Closing) OpenFingers();
        }

        void OpenFingers()
        {
            grasp = Grasp.Releasing;
            retryBlocked = true;
            cardMotor.pitch = 1.23f;
            cardMotor.Play();
        }

        void BeginStroke(bool empty)
        {
            grasp = empty ? Grasp.Empty : Grasp.Closing;
            phaseTime = 0;
            cardMotor.pitch = .94f;
            cardMotor.Play();
        }

        bool AtGrip()
        {
            var delta = cardRoot.position - TrialArm.palm.position;
            return Mathf.Abs(delta.x) <= .026f && delta.y >= -.039f && delta.y <= -.011f;
        }

        void UpdateHandTrial()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 pointer = mouse?.position.ReadValue() ?? default;
            bool down = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (TrialControls(keyboard, pointer, ref down)) return;
            bool probe = TrialHit(trialRelease,pointer,down);
            bool cancel = keyboard?.escapeKey.wasPressedThisFrame == true ||
                mouse?.rightButton.wasPressedThisFrame == true;
            if (cancel && carrying)
            {
                DropPlayerGrip();
                if (!Pinched) cardRoot.position = support;
                cardTilt = 0;
            }
            else if (cancel && Pinched) OpenFingers();
            else if (carrying && (twoClicks ? down && !probe : mouse == null || !mouse.leftButton.isPressed))
                DropPlayerGrip();
            else if (down && !carrying && HitCard(pointer)) PickCard(pointer);

            if (keyboard?.spaceKey.wasPressedThisFrame == true || probe)
            {
                if (Pinched || grasp == Grasp.Closing)
                {
                    // While both sides support the card, the pointer is free to
                    // visit the release button. Resume from the current pose,
                    // keeping the original pick point for the tilt calculation.
                    if (carrying && Pinched)
                        pointerCorrection = cardRoot.position - OnCardPlane(pointer) - dragOffset;
                    OpenFingers();
                }
                else if (grasp == Grasp.Open) BeginStroke(!AtGrip());
            }

            float dt = Mathf.Min(Time.deltaTime,.08f);
            if (carrying && !Pinched)
            {
                var point = OnCardPlane(pointer) + dragOffset + pointerCorrection;
                float x = Mathf.Clamp(point.x,-.119f,.32f);
                float y = Mathf.Clamp(point.y,MatHeight,handHome.y-.012f);
                // Recover the available stroke at a stop, even when the button
                // was near the edge of the screen.
                if ((point.x-x)*pointerCorrection.x > 0)
                    pointerCorrection.x = Mathf.MoveTowards(pointerCorrection.x,0,Mathf.Abs(x-point.x));
                if ((point.y-y)*pointerCorrection.y > 0)
                    pointerCorrection.y = Mathf.MoveTowards(pointerCorrection.y,0,Mathf.Abs(y-point.y));
                var before = cardRoot.position;
                cardRoot.position = new(x,y,0);
                float free = Mathf.Clamp01((handHome.y-y-.039f)/.047f);
                float tilt = (Mathf.Clamp(-dragOffset.x*22,-3,3) +
                    Mathf.Clamp((before.x-x)*260,-4,4))*free;
                cardTilt = Mathf.Lerp(cardTilt,tilt,1-Mathf.Exp(-dt*16));
                // When lifting one corner, the opposite shoe still bears on the mat.
                float clearance = Mathf.Max(0,y-MatHeight);
                cardTilt = Mathf.Clamp(cardTilt,-clearance*360,clearance*360);
                if (AtGrip()) cardTilt = 0;
                if (cardTilt != 0)
                {
                    var shift = Quaternion.Euler(0,0,cardTilt)*dragOffset - dragOffset;
                    float bottom = MatHeight + Mathf.Abs(cardTilt)*.00264f;
                    cardRoot.position = new(Mathf.Clamp(x+shift.x,-.119f,.32f),
                        Mathf.Clamp(y+shift.y,bottom,handHome.y-.012f),0);
                }
            }
            else if (!carrying && !Pinched)
            {
                var p = cardRoot.position;
                if (p.y > MatHeight)
                {
                    fallSpeed += 9.81f*dt;
                    p.y = Mathf.Max(MatHeight,p.y-fallSpeed*dt);
                    cardRoot.position = p;
                    if (p.y <= MatHeight)
                    {
                        cardDrop.volume = Mathf.Clamp(fallSpeed*.19f,.06f,.36f);
                        cardDrop.Play();
                        fallSpeed = 0;
                    }
                }
                if (p.y <= MatHeight) { support = p; cardTilt = 0; }
                cardTilt = Mathf.MoveTowards(cardTilt,0,dt*65);
            }
            cardRoot.rotation = Quaternion.Euler(0,0,cardTilt);
            StepGrip(dt);
            TrialLabels();
        }

        void StepGrip(float dt)
        {
            phaseTime += dt;
            bool ready = AtGrip();
            if (!ready) retryBlocked = false;
            switch (grasp)
            {
                case Grasp.Open:
                    if (ready && carrying && !retryBlocked) BeginStroke(false);
                    break;
                case Grasp.Closing:
                    if (!ready || !carrying) { OpenFingers(); break; }
                    stroke = Mathf.Min(PadContact, stroke+dt*3.45f);
                    if (stroke >= PadContact)
                    {
                        PoseGrip();
                        if (!BothPadsSeated(TrialArm)) { OpenFingers(); break; }
                        grasp = Grasp.Sensing;
                        phaseTime = 0;
                        padTouch.Play();
                    }
                    break;
                case Grasp.Sensing:
                    stroke = Mathf.Min(1, stroke+dt*2.7f);
                    if (phaseTime >= .13f && !fault)
                    {
                        grasp = Grasp.Holding;
                        padRelay.Play();
                    }
                    // The missing return matters under load. There is no timed
                    // release window for the player, including in two-click mode.
                    else if (!carrying && phaseTime >= .47f) OpenFingers();
                    break;
                case Grasp.Releasing:
                    stroke = Mathf.MoveTowards(stroke,0,dt*3.2f);
                    if (stroke == 0) grasp = Grasp.Open;
                    break;
                case Grasp.Empty:
                    if (ready && carrying) { OpenFingers(); break; }
                    stroke = Mathf.Min(PadContact,stroke+dt*2.4f);
                    if (phaseTime >= .55f) OpenFingers();
                    break;
            }
            // The wrist spring settles under the frame only once the player lets go.
            float travel = Mathf.MoveTowards(loadTravel,Pinched && !carrying ? .008f : 0,dt*.053f);
            if (Pinched) cardRoot.position += Vector3.down*(travel-loadTravel);
            loadTravel = travel;
            PoseGrip();
        }

        void PoseGrip()
        {
            var arm = TrialArm;
            arm.palm.position = handHome - Vector3.up*loadTravel;
            wristCarriage.localPosition = arm.palm.position;
            sensorLight.transform.localPosition = arm.palm.position + new Vector3(0,.034f,-.137f);
            replyLight.transform.localPosition = arm.palm.position + new Vector3(-.358f,.035f,-.093f);
            arm.finger.localRotation = Quaternion.Euler(30*(1-Ease(stroke,0,PadContact)),0,0);
            arm.pad.localRotation = arm.finger.localRotation;
            arm.pad.localPosition = arm.finger.localPosition +
                arm.pad.localRotation * new Vector3(0,-.059f,.029f);
            float pressure = Ease(stroke,PadContact,1);
            foreach (var pad in arm.pads)
            {
                var at = pad.localPosition;
                at.z = .0035f*pressure;
                pad.localPosition = at;
                pad.localScale = new(.044f+.003f*pressure,.054f+.004f*pressure,.029f-.007f*pressure);
            }
            loadMark.localPosition = new(.061f,.028f+.024f*pressure,-.094f);
            bool sensed = Pinched && pressure > .45f && BothPadsSeated(arm);
            sensorLight.sharedMaterial = sensed ? amber : lens;
            replyLight.sharedMaterial = sensed && grasp == Grasp.Holding ? glow : lens;
            var atCard = cardRoot.position;
            contactShade.localPosition = new(atCard.x,.00035f,.004f);
            float distance = atCard.y-MatHeight;
            shade.color = Color.Lerp(matColour*.36f,matColour*.92f,distance/.155f);
            contactShade.localScale = new(.36f,.0007f,.086f+distance*.42f);
        }
    }
}
#endif
