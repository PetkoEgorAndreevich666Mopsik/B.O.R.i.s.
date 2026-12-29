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
        bool hasFeed = true;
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
            indicator.enabled = IsOn;
            if (IsOn)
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
