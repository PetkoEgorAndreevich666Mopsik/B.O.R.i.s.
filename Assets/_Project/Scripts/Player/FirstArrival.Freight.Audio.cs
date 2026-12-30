using UnityEngine;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        // All layers of mix 04 share the same offline gain. The stereo view
        // is already from inside the car, including the passing shaft lights.
        const float RideLevel = .38f;
        AudioSource lift, shaftAir, trip, factory, restart, torchClick, landing;
        bool tripCued, restartCued, driveStopped;
        float lastDriveLevel = -1;

        AudioSource FreightSource(string clip, bool loop = false,
            WorkshopMix.Channel channel = WorkshopMix.Channel.Effects)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0;
            source.dopplerLevel = 0;
            source.clip = Resources.Load<AudioClip>("WorkshopSounds/" + clip);
            WorkshopMix.Set(source, loop ? 0 : RideLevel, channel);
            return source;
        }

        void PlayLift()
        {
            lift = FreightSource("FreightLift", true);
            shaftAir = FreightSource("FreightShaft", true, WorkshopMix.Channel.Ambience);
            trip = FreightSource("FreightTrip");
            factory = FreightSource("FreightFactory", channel: WorkshopMix.Channel.Ambience);
            restart = FreightSource("FreightRestart");
            torchClick = FreightSource("FreightTorch");
            landing = FreightSource("LiftBrake");
            lift.Play();
            shaftAir.Play();
        }

        // Both one-shots have a short relay lead-in. Skip only the part
        // already elapsed this frame so the jaw hits on the blackout.
        static void CueRelay(AudioSource source, float remaining, float lead, ref bool cued)
        {
            if (cued || remaining > lead) return;
            cued = true;
            source.time = lead - Mathf.Max(0, remaining);
            source.Play();
        }

        void CueTrip(float remaining) => CueRelay(trip, remaining, .24f, ref tripCued);
        void CueRestart(float remaining) => CueRelay(restart, remaining, .38f, ref restartCued);

        void StopDrive()
        {
            DriveVolume(0);
            lift.Pause();
            shaftAir.Pause();
            factory.Play();
        }

        void ResumeDrive()
        {
            // Restore the phase of the six openings after the power cut.
            lift.time = shaftAir.time = RideSeconds;
            lift.UnPause();
            shaftAir.UnPause();
        }

        void DriveVolume(float amount)
        {
            if (lastDriveLevel == amount) return;
            lastDriveLevel = amount;
            WorkshopMix.Set(lift, RideLevel * amount);
            WorkshopMix.Set(shaftAir, RideLevel * amount, WorkshopMix.Channel.Ambience);
        }

        void MixDrive(float braking)
        {
            if (driveStopped) return;
            if (braking >= 1)
            {
                EndDrive();
                return;
            }
            float ramp = breakerTripped
                ? Mathf.SmoothStep(0, 1, (RideSeconds - faultAt) / .84f)
                : Mathf.SmoothStep(0, 1, RideSeconds / .084f);
            if (tripCued && !breakerTripped && Riding)
                ramp *= Mathf.SmoothStep(0, 1, (faultAt - RideSeconds) / .048f);
            DriveVolume(ramp * (1 - braking));
            if (braking > 0) lift.pitch = shaftAir.pitch = 1 - .32f * braking;
        }

        void EndDrive()
        {
            driveStopped = true;
            DriveVolume(0);
            lift.Stop();
            shaftAir.Stop();
        }

        void BrakeAtLanding()
        {
            // Taking the case can pre-empt the cutout or its reset contacts.
            if (outageTime > 0) EndDrive();
            trip.Stop();
            factory.Stop();
            restart.Stop();
            landing.Play();
        }
    }
}
