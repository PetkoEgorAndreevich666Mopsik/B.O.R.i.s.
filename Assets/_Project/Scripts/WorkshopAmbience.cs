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
        internal float OpeningPan { get; private set; }
        private CoastalWeather coast;
        internal AudioClip FanLoop => ventilation.clip;
        internal float InteriorGain => (1f - outdoorMix) * speechGain * pauseGain * entranceGain;

        private void OnEnable()
        {
            if (GetComponent<CoastalSurf>()) coast = FindAnyObjectByType<CoastalWeather>(FindObjectsInactive.Include);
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
            WorkshopMix.Set(ventilation, Mathf.Lerp(.025f, .004f, mix) * gain, WorkshopMix.Channel.Ambience);
            if (coast && balconyDoor && listener)
            {
                MixShore(distance,aperture,gain);
                return;
            }
            WorkshopMix.Set(wind, Mathf.Lerp(.012f, .22f, mix) * streetGain * gain, WorkshopMix.Channel.Ambience);
            WorkshopMix.Set(traffic, Mathf.Lerp(.025f, .14f, mix) * streetGain * gain, WorkshopMix.Channel.Ambience);
        }

        private void MixShore(float distance,float aperture,float gain)
        {
            // Closed glazing spans C-07. Only the uncovered part of the
            // sliding panel admits a direct path, starting at the right jamb.
            Vector3 ear = listener.transform.position;
            Vector3 axis = transform.right;
            float side = Vector3.Dot(ear-transform.position,axis);
            float beyond = Mathf.Max(0,Mathf.Abs(side)-4.9f);
            float depth = Mathf.Max(0,-distance);
            float near = Mathf.SmoothStep(0,1,Mathf.InverseLerp(7.35f,.87f,
                Mathf.Sqrt(beyond*beyond+depth*depth)));
            // The right-hand hinge uncovers the left edge of the opening first.
            Vector3 path = balconyDoor.PassageCenter-axis*(1.16f*(1-aperture))-ear;
            path.y = 0;
            float offset = Mathf.Max(0,Mathf.Abs(Vector3.Dot(path,axis))-1.16f*aperture);
            float direct = aperture / Mathf.Sqrt(1+.32f*offset*offset);
            float deck = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.32f,1.16f,distance));
            // Once outside the panel's swept bounds a closed door is
            // behind the listener. Blend across the plane even mid-travel.
            float openAir = Mathf.Lerp(Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.32f,.13f,distance)),deck,aperture);
            // Compensate for the high-frequency loss after the low-pass.
            // The six outside beds together should fall by 19 / 15 dB
            // at the back / at the pane relative to the balcony.
            float glass = Mathf.Lerp(.164f,.223f,near);
            float gap = Mathf.Lerp(.218f,.534f,near);
            CoastalGain = gain*Mathf.Lerp(Mathf.Lerp(glass,gap,direct),1,openAir);
            Clarity = Mathf.Lerp(Mathf.Lerp(.054f+.105f*near,.31f+.194f*near,direct),1,openAir);
            float pan = Vector3.Dot(listener.transform.right,path)/Mathf.Sqrt(.85f+path.sqrMagnitude);
            OpeningPan = pan*.34f*aperture*(1-openAir)*Mathf.Lerp(.38f,1,near);

            // Preserve the old sources for texture under the recordings,
            // with much less continuous motor bass at night.
            float field = gain*Mathf.Lerp(.48f*direct*(.37f+.63f*near),1,openAir);
            wind.panStereo = traffic.panStereo = OpeningPan;
            WorkshopMix.Set(wind,field*(.117f+.052f*coast.Swell-.046f*coast.Night),WorkshopMix.Channel.Ambience);
            WorkshopMix.Set(traffic,field*(.048f-.026f*coast.Night),WorkshopMix.Channel.Ambience);
        }
    }
}
