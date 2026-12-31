using UnityEngine;

namespace BORis
{
    [DisallowMultipleComponent]
    public sealed class VentilationSwitch : MonoBehaviour
    {
        [SerializeField] AudioSource ventilation;
        [SerializeField] ParticleSystem intakeParticles;
        [SerializeField] Renderer indicator;

        public bool IsOn => !ventilation.mute;
        // Preserve the requested switch setting in old saves, even if the
        // corresponding appliance has not arrived in this room yet.
        internal bool DrawingPower => installed && IsOn;
        internal string TableAction => !fitted ? "" :
            (SwitchOn ? "Выключить вытяжку 6А" : "Включить вытяжку 6А") +
            (hasFeed ? "" : " · Розетки обесточены");
        bool hasFeed = true;
        bool fitted, installed = true;
        Quaternion neutral;

        internal void FitToTable(Vector3 intake)
        {
            fitted = true;
            neutral = transform.rotation;
            var hit = GetComponent<BoxCollider>();
            hit.center = Vector3.back*.024f;
            hit.size = new(.092f,.092f,.067f);
            indicator.transform.localScale = new(.006f,.006f,.002f);
            indicator.transform.localPosition = new(0,.017f,-.037f);
            intakeParticles.transform.SetPositionAndRotation(intake,neutral);
            intakeParticles.transform.localScale = Vector3.one*.18f;
            ventilation.transform.position = intake;
            ventilation.spatialBlend = 1;
            ventilation.maxDistance = 8;
            ventilation.rolloffMode = AudioRolloffMode.Linear;
        }

        internal void SetInstalled(bool present)
        {
            installed = present;
            GetComponent<Collider>().enabled = present;
            foreach (Transform part in transform)
                if (part.name.StartsWith("Dial_")) part.gameObject.SetActive(present);
            UpdateEffects();
        }
        bool isolatedSetting;
        internal bool SwitchOn => hasFeed ? IsOn : isolatedSetting;

        internal void SetFeed(bool on)
        {
            if (hasFeed == on) return;
            bool requested = SwitchOn;
            hasFeed = on;
            SetPower(requested);
        }

        void Start() => UpdateEffects();

        public void Toggle()
        {
            WorkshopAudio.Play(WorkshopSound.ToolPickUp, .18f, transform.position);
            SetPower(!SwitchOn);
        }

        internal void SetPower(bool on)
        {
            isolatedSetting = on;
            ventilation.mute = !on || !hasFeed;
            UpdateEffects();
        }

        void UpdateEffects()
        {
            if (fitted)
            {
                transform.rotation = neutral * Quaternion.Euler(0,0,SwitchOn ? -32 : 32);
                // During restore the mixer root can still be inactive. Start
                // on activation then, or immediately for an in-room switch.
                ventilation.playOnAwake = DrawingPower;
                if (ventilation.isActiveAndEnabled)
                {
                    if (DrawingPower && !ventilation.isPlaying) ventilation.Play();
                    else if (!DrawingPower && ventilation.isPlaying) ventilation.Stop();
                }
            }
            indicator.enabled = DrawingPower;
            if (DrawingPower && intakeParticles.gameObject.activeInHierarchy)
            {
                var main = intakeParticles.main;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                intakeParticles.Play();
            }
            else
                intakeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
