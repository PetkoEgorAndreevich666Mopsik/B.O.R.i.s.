#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BORis
{
    // Standalone healthy-body study. No WorkshopSession, order, repair or player save.
    public sealed partial class BorisLife : MonoBehaviour
    {
        const float Listen = .28f, Look = .53f, Turn = 1.07f, Reply = 1.94f, Ready = 3.91f;
        const float Travel = .435f, StopX = 1.165f, PanelY = .805f, PanelZ = -.29f;
        const float Touch = .72f, Clamp = 1.03f, Lift = 1.86f, Land = 2.67f, Done = 3.36f;
        int side;
        float time, feed, grip, pickupX, pickupFeed;
        float eyeFocus, neckFocus, eyeTravel, neckTravel;
        bool dragging, offered, twoClicks, muted;
        Camera view;
        AudioSource call, answer, servo, contact, slide, step, room;
        Text hint, subtitle, mode, sound, wideLabel, slimLabel, doorLabel;
        RectTransform leftCall, rightCall, restart;

        static float Ease(float t, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        bool Clasping => grip > 0;
        bool CanFeed => side != 0 && !Clasping;
        bool Waiting => side == 0 || grip >= Done;
        float Press => Ease(grip, Touch, Clamp) - .21f * Ease(grip, Clamp, Clamp + .16f);

        void Awake()
        {
            BuildStage();
            BuildBody();
            BuildControls();
            var levels = WorkshopSettings.Read().volume;
            WorkshopMix.Apply(levels[0], levels[1], levels[2], levels[3], levels[4]);
            twoClicks = SettingsMenu.ToggleHoldEnabled;
            call = Sound("MasterCall", .61f, WorkshopMix.Channel.Voices);
            answer = Sound("BorisRecognition", .64f, WorkshopMix.Channel.Voices);
            servo = Sound("BorisServo", .23f);
            contact = Sound("FrameCatch", .37f);
            slide = Sound("HingeMotion", .22f);
            step = Sound("StepBench", .39f);
            room = Sound("WorkshopPower", .065f, WorkshopMix.Channel.Ambience);
            room.loop = true;
            room.Play();
            ResetStand();
        }

        AudioSource Sound(string cue, float volume, WorkshopMix.Channel channel = WorkshopMix.Channel.Effects)
        {
            var voice = Child(transform, cue, default).gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.clip = Resources.Load<AudioClip>("WorkshopSounds/" + cue);
            WorkshopMix.Set(voice, volume, channel);
            return voice;
        }

        void ResetStand()
        {
            foreach (var source in GetComponentsInChildren<AudioSource>())
                if (source != room) source.Stop();
            side = 0;
            time = grip = feed = 0;
            eyeFocus = neckFocus = eyeTravel = neckTravel = 0;
            dragging = offered = false;
            Pose();
            Captions();
        }

        void Call(int direction)
        {
            ResetStand();
            side = direction;
            call.panStereo = side * .78f;
            call.Play();
        }

        void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 cursor = mouse != null ? mouse.position.ReadValue() : default;
            bool down = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool Hit(RectTransform rect) => down && RectTransformUtility.RectangleContainsScreenPoint(rect, cursor);
            // A keyboard comparison must not interrupt a drag or restart the clock.
            bool wideHit = Hit(wideLabel.rectTransform.parent as RectTransform);
            bool slimHit = Hit(slimLabel.rectTransform.parent as RectTransform);
            if (keys?.digit1Key.wasPressedThisFrame == true || keys?.digit2Key.wasPressedThisFrame == true ||
                wideHit || slimHit)
            {
                slimGrip = slimHit || keys?.digit2Key.wasPressedThisFrame == true;
                foreach (var limb in limbs) SetProfile(limb);
            }
            bool doorHit = Hit(doorLabel.rectTransform.parent as RectTransform);
            if (keys?.cKey.wasPressedThisFrame == true || doorHit)
                serviceDoor.gameObject.SetActive(!serviceDoor.gameObject.activeSelf);
            if (keys?.rKey.wasPressedThisFrame == true || Hit(restart)) ResetStand();
            else if (keys?.leftArrowKey.wasPressedThisFrame == true || Hit(leftCall)) Call(-1);
            else if (keys?.rightArrowKey.wasPressedThisFrame == true || Hit(rightCall)) Call(1);
            else if (keys?.mKey.wasPressedThisFrame == true || Hit(sound.rectTransform.parent as RectTransform))
            {
                if (down) CancelDrag();
                muted = !muted;
                foreach (var source in GetComponentsInChildren<AudioSource>()) source.mute = muted;
            }
            else if (keys?.tabKey.wasPressedThisFrame == true || Hit(mode.rectTransform.parent as RectTransform))
            {
                CancelDrag();
                twoClicks = !twoClicks;
            }
            else if (CanFeed && mouse != null && !wideHit && !slimHit && !doorHit)
            {
                var ray = view.ScreenPointToRay(cursor);
                var point = ray.GetPoint((PanelZ - ray.origin.z) / ray.direction.z);
                Drag(point, down, mouse.leftButton.isPressed, mouse.rightButton.wasPressedThisFrame);
            }
            view.orthographicSize = Mathf.Max(1.23f, 2.10f / view.aspect);
            Tick(Mathf.Min(Time.deltaTime, .08f));
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) CancelDrag();
        }

        void CancelDrag()
        {
            if (!dragging) return;
            dragging = false;
            feed = pickupFeed;
            offered = feed == 1;
            slide.Stop();
        }

        void Drag(Vector3 point, bool down, bool held, bool cancel)
        {
            if (cancel) { CancelDrag(); return; }
            if (!dragging)
            {
                var local = point - Active.panel.position;
                if (!down || Mathf.Abs(local.x) > .291f || Mathf.Abs(local.y) > .234f) return;
                pickupX = point.x;
                pickupFeed = feed;
                dragging = true;
                offered = false;
                return;
            }

            float before = feed;
            feed = Mathf.Clamp01(pickupFeed + side * (pickupX - point.x) / Travel);
            if (feed != before && !slide.isPlaying) slide.Play();
            else if (slide.isPlaying && slide.time > .09f && feed == before) slide.Stop();
            if (twoClicks ? down : !held)
            {
                dragging = false;
                offered = feed >= .97f;
                if (offered) feed = 1;
                slide.Stop();
            }
        }

        void Tick(float delta)
        {
            float previous = time;
            time += delta;
            if (side != 0)
            {
                if (previous < Turn && time >= Turn) servo.Play();
                if (previous < Reply && time >= Reply) answer.Play();
                // Only a panel at the mechanical stop is within reach.
                if (time >= Ready && offered)
                {
                    float before = grip;
                    grip += delta;
                    if (before == 0) servo.Play();
                    if (before < Touch && grip >= Touch) contact.Play();
                    if (before < Land && grip >= Land) step.Play();
                }
                // Finish recognising the caller even if the master offers the panel early.
                // Follow the carriage, including a reversal or a pause against the stop.
                bool follow = time >= Reply && (dragging || offered) && grip < Land;
                float eyes = 1 - Mathf.Exp(-delta * 19);
                float neck = 1 - Mathf.Exp(-delta * 7);
                eyeFocus = Mathf.Lerp(eyeFocus, follow ? 1 : 0, eyes);
                neckFocus = Mathf.Lerp(neckFocus, eyeFocus, neck);
                eyeTravel = Mathf.Lerp(eyeTravel, feed, eyes);
                neckTravel = Mathf.Lerp(neckTravel, eyeTravel, neck);
            }
            Pose();
            Captions();
        }

        void Captions()
        {
            wideLabel.color = slimGrip ? Color.white : new Color(1,.75f,.29f);
            slimLabel.color = slimGrip ? new Color(1,.75f,.29f) : Color.white;
            doorLabel.text = serviceDoor.gameObject.activeSelf ? "C   Под крышкой" : "C   Вернуть крышку";
            mode.text = twoClicks ? "Tab   Два нажатия" : "Tab   Удержание";
            sound.text = muted ? "M   Без звука" : "M   Со звуком";
            subtitle.text = side == 0 ? "" : time < 1.0f ? "Борис!" :
                time >= Reply && time < Ready ? "Мастер?.. Это вы?" : "";
            subtitle.rectTransform.anchoredPosition = new Vector2((time < Reply ? side : -side) * 380, 140);
            hint.text = Waiting ? "Окликните Бориса слева или справа" :
                Clasping ? "" : offered ? "Панель у упора" :
                dragging ? (feed < .97f ? "Ведите к упору" : twoClicks ? "ЛКМ   Отдать край" : "Отпустите ЛКМ") +
                    "     ПКМ   Вернуть" :
                (twoClicks ? "ЛКМ   Выберите" : "ЛКМ   Ведите") +
                (side < 0 ? " левую панель" : " правую панель") + (twoClicks ? " и подведите к Борису" : " к Борису");
        }
    }
}
#endif
