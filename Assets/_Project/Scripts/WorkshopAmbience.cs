using UnityEngine;

namespace BORis
{
    [DisallowMultipleComponent]
    public sealed class WorkshopAmbience : MonoBehaviour
    {
        [SerializeField] private AudioListener listener;
        [SerializeField] private AudioSource ventilation;
        [SerializeField] private AudioSource wind;
        [SerializeField] private AudioSource traffic;
        [SerializeField] private WorkshopDoor balconyDoor;

        private const float TransitionHalfWidth = 0.85f;
        private const float FadeSpeed = 6f;
        private float outdoorMix;
        private float speechGain = 1f;
        private float pauseGain = 1f;
        private float entranceGain = 1f;
        internal void FadeInFromMenu() => entranceGain = 0;
        internal bool BorisSpeaking { get; set; }
        internal float CoastalGain { get; private set; }
        internal float Clarity { get; private set; }
        internal float InteriorGain => (1f - outdoorMix) * speechGain * pauseGain * entranceGain;

        private void OnEnable()
        {
            ventilation.ignoreListenerPause = wind.ignoreListenerPause = traffic.ignoreListenerPause = true;
            float distance = DistanceToThreshold();
            outdoorMix = GetOutdoorMix(distance);
            ApplyMix(distance);
        }

        private void LateUpdate()
        {
            entranceGain = Mathf.MoveTowards(entranceGain, 1f, Mathf.Min(.04f, Time.unscaledDeltaTime) * 4f);
            pauseGain = Mathf.MoveTowards(pauseGain, AudioListener.pause ? .22f : 1f, 3.5f * Time.unscaledDeltaTime);
            speechGain = Mathf.MoveTowards(speechGain, BorisSpeaking ? .38f : 1f,
                (BorisSpeaking ? 3f : .85f) * Time.deltaTime);
            float distance = DistanceToThreshold();
            outdoorMix = Mathf.Lerp(outdoorMix, GetOutdoorMix(distance),
                1f - Mathf.Exp(-FadeSpeed * Time.deltaTime));
            ApplyMix(distance);
        }

        private float DistanceToThreshold()
        {
            if (listener == null)
                listener = FindAnyObjectByType<AudioListener>();
            if (listener == null)
                return -TransitionHalfWidth;

            return Vector3.Dot(listener.transform.position - transform.position, transform.forward);
        }

        private static float GetOutdoorMix(float distance) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-TransitionHalfWidth, TransitionHalfWidth, distance));

        private void ApplyMix(float distance)
        {
            bool outside = distance > 0f;
            float aperture = balconyDoor != null ? balconyDoor.OpenFraction : 1f;
            float mix = Mathf.Lerp(outside ? 1f : 0f, outdoorMix, aperture);
            float streetGain = outside ? 1f : aperture;
            float gain = speechGain * pauseGain * entranceGain;
            // Ref. 10.10: -19/-15/-6/0 dB. A physical aperture and the last
            // metre across the sill are independent parts of the transition.
            float window = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-7,-.4f,distance));
            float through = Mathf.Lerp(.112f,.178f,window);
            float doorway = Mathf.Lerp(.19f,.5f,window);
            float exposure = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.02f,1.18f,distance));
            float outsideDoor = Mathf.Lerp(.5f,1f,exposure);
            float approach = Mathf.Lerp(through,doorway,aperture);
            CoastalGain = gain * (outside ? Mathf.Lerp(1f,outsideDoor,aperture) : approach);
            Clarity = outside ? Mathf.Lerp(1f,.68f+.32f*exposure,aperture)
                              : Mathf.Lerp(.04f+.12f*window,.38f+.3f*window,aperture);
            WorkshopMix.Set(ventilation, Mathf.Lerp(.025f, .004f, mix) * gain, WorkshopMix.Channel.Ambience);
            WorkshopMix.Set(wind, Mathf.Lerp(.012f, .22f, mix) * streetGain * gain, WorkshopMix.Channel.Ambience);
            WorkshopMix.Set(traffic, Mathf.Lerp(.025f, .14f, mix) * streetGain * gain, WorkshopMix.Channel.Ambience);
        }
    }
}
