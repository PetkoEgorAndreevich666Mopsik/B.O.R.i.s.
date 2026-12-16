using UnityEngine;

namespace BORis
{
    // A pair of quiet stereo loops follows the actual rotor and clutch speeds.
    // Synthesis avoids restarting a one-shot on every mouse sample.
    sealed class CleanerSound
    {
        readonly AudioSource left, right, motor, friction;
        readonly AudioClip rush, hum, rub;
        float previousAngle, previousPull;

        public CleanerSound(GameObject station)
        {
            const int rate = 24000;
            var random = new System.Random(7);
            var wind = new float[rate];
            var coils = new float[rate];
            var rubber = new float[rate];
            float soft = 0, rough = 0;
            for (int i = 0; i < rate; i++)
            {
                float t = 2 * Mathf.PI * i / rate;
                float noise = (float)random.NextDouble() * 2 - 1;
                soft += (noise - soft) * .11f;
                rough += (noise - rough) * .44f;
                wind[i] = (soft * .82f + .12f * Mathf.Sin(t * 142)) * (.74f + .25f * Mathf.Cos(t * 8));
                coils[i] = .34f * Mathf.Sin(t * 104) + .17f * Mathf.Sin(t * 208) + .1f * Mathf.Sin(t * 317);
                rubber[i] = (rough - soft + .14f * Mathf.Sin(t * 511 + Mathf.Sin(t * 21))) * (.56f + .38f * Mathf.Sin(t * 16));
            }
            AudioClip Make(string name, float[] samples)
            {
                var clip = AudioClip.Create(name, rate, 1, rate, false);
                clip.SetData(samples, 0);
                return clip;
            }
            AudioSource Voice(AudioClip clip, float pan)
            {
                var voice = station.AddComponent<AudioSource>();
                voice.clip = clip;
                voice.playOnAwake = false;
                voice.loop = true;
                voice.panStereo = pan;
                WorkshopMix.Set(voice, 0);
                return voice;
            }
            rush = Make("Bristles", wind);
            hum = Make("Motor windings", coils);
            rub = Make("Rubber", rubber);
            left = Voice(rush, -.42f);
            right = Voice(rush, .42f);
            motor = Voice(hum, 0);
            friction = Voice(rub, -.37f);
        }

        public void Reset()
        {
            previousAngle = previousPull = 0;
            WorkshopMix.Set(left, 0);
            WorkshopMix.Set(right, 0);
            WorkshopMix.Set(motor, 0);
            WorkshopMix.Set(friction, 0);
        }

        public void Draw(CleanerDrive a, CleanerDrive b, bool loaded, float pull, float dt)
        {
            void Mix(AudioSource source, float level, float pitch)
            {
                source.pitch = pitch;
                float current = WorkshopMix.Fade(source, level, dt * 1.5f);
                if (current > 0 && !source.isPlaying) source.Play();
                else if (current == 0 && source.isPlaying) source.Stop();
            }
            float lhs = Mathf.Clamp01(Mathf.Abs(a.Speed) / 360f), rhs = Mathf.Clamp01(Mathf.Abs(b.Speed) / 360f);
            float driven = b.MotorSpeed / 256f;
            float drag = Mathf.Abs(previousPull - pull) * 14f;
            if (a.Condition == CleanerDrive.Fault.Snag)
                drag += Mathf.Abs(previousAngle - a.Angle) * .54f;
            if (loaded && a.Condition == CleanerDrive.Fault.Slip)
                drag += (a.MotorSpeed - a.Speed) / 256f;
            Mix(left, lhs * (loaded ? .28f : .18f), .59f + .65f * lhs);
            Mix(right, rhs * (loaded ? .28f : .18f), .57f + .65f * rhs);
            Mix(motor, driven * .09f, .57f + (loaded ? .35f : .42f) * driven);
            Mix(friction, Mathf.Clamp01(drag) * .176f, .78f + driven * .44f);
            previousAngle = a.Angle;
            previousPull = pull;
        }

        public void Dispose()
        {
            Object.Destroy(rush);
            Object.Destroy(hum);
            Object.Destroy(rub);
        }
    }
}
