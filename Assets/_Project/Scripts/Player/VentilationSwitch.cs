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

        void Start() => UpdateEffects();

        public void Toggle()
        {
            WorkshopAudio.Play(WorkshopSound.ToolPickUp, .18f, transform.position);
            SetPower(!IsOn);
        }

        internal void SetPower(bool on)
        {
            ventilation.mute = !on;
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
