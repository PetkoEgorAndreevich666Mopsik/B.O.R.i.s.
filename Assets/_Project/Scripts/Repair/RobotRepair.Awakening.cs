using System.Collections;
using UnityEngine;

namespace BORis
{
    public sealed partial class RobotRepair
    {
        const float GreetingAngle = 87f;
        const string FirstLine = "Борис: Слышу. Рука слушается. А до окна сам дойду?";
        AudioSource speech;
        WorkshopAmbience ambience;
        Coroutine speaking;
        [SerializeField] Material sleepingLens, awakeLens;

        void SetEyes(bool awake)
        {
            if (serviceHead == null || sleepingLens == null || awakeLens == null) return;
            foreach (var renderer in serviceHead.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                int slot = System.Array.IndexOf(materials, awake ? sleepingLens : awakeLens);
                if (slot < 0) continue;
                materials[slot] = awake ? awakeLens : sleepingLens;
                renderer.sharedMaterials = materials;
            }
        }

        public bool HasSpoken { get; private set; }
        public string BorisSubtitle { get; private set; } = "";
        public Transform TalkAnchor => serviceHead;
        public bool CanTalk => IsIntroduction && isActiveAndEnabled && serviceHead != null
            && TestResult == RobotTestResult.Passed && !IsTesting && speaking == null && !Leaving;

        public bool IsTalkTarget(Collider target) => CanTalk && target != null
            && target.transform.IsChildOf(serviceHead);

        // Walk disables repair colliders. Keep the companion approachable without blocking the belt.
        internal bool FacingCounterGuest(Camera camera, float reach, float obstacle)
        {
            if (Walk == null || !Walk.AtCounter || serviceHead == null) return false;
            var ray = new Ray(camera.transform.position, camera.transform.forward);
            var bounds = new Bounds((serviceHead.position + InspectionPivot.position) * .5f, new Vector3(.56f,.76f,.56f));
            return bounds.IntersectRay(ray, out float d) && d <= Mathf.Min(reach, obstacle);
        }

        internal void ChatAtCounter(Camera view, WorkshopSession session)
        {
            if (speaking != null || Walk == null || !Walk.AtCounter) return;
            string line = session.ActiveOrder != null
                ? "Если захочешь свериться, позови меня прямо с верстака."
                : session.CompletedOrders == 0 ? "Мира просила передать привет? А я всё помню её кораблик."
                : "Помнишь, как шумела здесь очередь? Я и забыл, как мне этого не хватало.";
            speaking = StartCoroutine(CounterReply(view, line));
        }

        IEnumerator CounterReply(Camera view, string line)
        {
            WorkshopAudio.Play(WorkshopSound.BorisServo, .13f, serviceHead.position);
            Quaternion rest = serviceHead.localRotation;
            BorisSubtitle = "Борис · " + line;
            for (float t = 0; t < 4.6f && view != null && Vector3.Distance(view.transform.position, serviceHead.position) < 4; t += Time.deltaTime)
            {
                FaceServiceVisitor(view.transform.position);
                yield return null;
            }
            BorisSubtitle = "";
            Quaternion turned = serviceHead.localRotation;
            for (float t = 0; t < 1; t += Time.deltaTime * 2.5f)
            {
                serviceHead.localRotation = Quaternion.Slerp(turned, rest, Mathf.SmoothStep(0,1,t));
                yield return null;
            }
            serviceHead.localRotation = rest;
            speaking = null;
        }

        IEnumerator Awaken()
        {
            // The rigid gripper shares its pivot with the arm. Settle the test sweep
            // before a second, shorter lift so it reads as a deliberate greeting.
            Camera view = Camera.main;
            bool startedLift = false;
            SetEyes(true);
            for (float t = 0f; t < 1.65f; t += Time.unscaledDeltaTime)
            {
                if (t > .22f && view != null) FaceServiceVisitor(view.transform.position);
                if (!startedLift && t >= .72f)
                {
                    WorkshopAudio.Play(WorkshopSound.BorisServo, .21f, shoulder.position);
                    startedLift = true;
                }
                float angle = 65f - 30f * Ease(t, .08f, .52f)
                    + 55f * Ease(t, .72f, 1.34f) - 3f * Ease(t, 1.34f, 1.58f);
                shoulder.localRotation = restingShoulder * Quaternion.AngleAxis(angle, Vector3.forward);
                yield return null;
            }
            shoulder.localRotation = restingShoulder * Quaternion.AngleAxis(GreetingAngle, Vector3.forward);
        }

        static float Ease(float time, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

        void RestoreAwakening(bool spoken)
        {
            TestResult = RobotTestResult.Passed;
            LastArmObservation = ArmObservation.FullMovement;
            HasSpoken = spoken;
            ShowMounts(spoken);
            SetEyes(true);
            shoulder.localRotation = restingShoulder * Quaternion.AngleAxis(GreetingAngle, Vector3.forward);
            if (serviceHead != null) serviceHead.localRotation = Quaternion.Euler(12f, -10f, 0f) * restingHead;
        }

        void ResetAwakening()
        {
            if (!IsIntroduction) return;
            EndBorisSpeech();
            SetEyes(false);
            HasSpoken = false;
            ShowMounts(false);
            if (serviceHead != null) serviceHead.localRotation = restingHead;
        }

        public bool TryTalk()
        {
            if (!CanTalk) return false;
            if (speech == null)
            {
                speech = serviceHead.gameObject.AddComponent<AudioSource>();
                speech.playOnAwake = false;
                speech.clip = Resources.Load<AudioClip>("WorkshopSounds/BorisFirstLine");
                speech.volume = .64f;
            }
            ambience = FindAnyObjectByType<WorkshopAmbience>();
            speaking = StartCoroutine(Speak());
            return true;
        }

        IEnumerator Speak()
        {
            if (ambience != null) ambience.BorisSpeaking = true;
            Camera view = Camera.main;
            yield return new WaitForSecondsRealtime(.24f);
            HasSpoken = true;
            ShowMounts(true);
            BorisSubtitle = FirstLine;
            if (speech.clip != null) speech.Play();
            float duration = Mathf.Max(4f, speech.clip != null ? speech.clip.length + .25f : 0f);
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                if (view != null) FaceServiceVisitor(view.transform.position);
                yield return null;
            }
            BorisSubtitle = "";
            yield return new WaitForSecondsRealtime(.36f);
            BorisSubtitle = "Борис · А мы… снова открываемся?";
            yield return new WaitForSecondsRealtime(2.35f);
            speaking = null;
            EndBorisSpeech();
        }

        void EndBorisSpeech()
        {
            if (speaking != null) StopCoroutine(speaking);
            speaking = null;
            if (speech != null) speech.Stop();
            BorisSubtitle = "";
            if (ambience != null) ambience.BorisSpeaking = false;
        }
    }
}
