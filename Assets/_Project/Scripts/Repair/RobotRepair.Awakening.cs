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
