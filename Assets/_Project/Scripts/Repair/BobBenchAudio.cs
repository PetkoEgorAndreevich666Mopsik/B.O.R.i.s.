using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BORis
{
    public sealed class BobBenchAudio : IDisposable
    {
        public enum Cue { Cup, Meal, Bolt, Panel, Module, Plug, Belt, Gear, Jam, Rattle, Success, Tick }

        const int Rate = 24000;
        readonly GameObject root;
        readonly AudioClip[] contacts = new AudioClip[(int)Cue.Tick + 1];
        readonly AudioClip windings;
        AudioClip threads;
        readonly AudioSource motor, taps;
        AudioSource driver;

        public BobBenchAudio(Transform parent)
        {
            root = new GameObject("Bob bench audio");
            root.transform.SetParent(parent, false);
            taps = Voice(null);
            WorkshopMix.Set(taps, 1f);
            for (int i = 0; i < contacts.Length; i++)
                contacts[i] = Make(((Cue)i).ToString(), Contact((Cue)i));
            motor = Voice(windings = Make("Windings", Rotation(false)));
        }

        AudioSource Voice(AudioClip loop)
        {
            var source = root.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop != null;
            source.clip = loop;
            return source;
        }

        static AudioClip Make(string name, float[] samples)
        {
            var clip = AudioClip.Create("Bob " + name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void Play(Cue cue)
        {
            if (taps && taps.isActiveAndEnabled) taps.PlayOneShot(contacts[(int)cue], .16f);
        }

        public void Motor(float speed) => Follow(motor, speed, .14f);
        // The brush-cleaner preview still uses this motor. Bob uses the
        // ordinary workshop driver, including its own stop and release clips.
        public void Driver(float speed)
        {
            if (!driver && speed > 0) driver = Voice(threads = Make("Threads", Rotation(true)));
            Follow(driver, speed, .18f);
        }

        static void Follow(AudioSource voice, float speed, float gain)
        {
            if (!voice) return;
            speed = Mathf.Clamp01(speed);
            if (speed == 0 || !voice.isActiveAndEnabled)
            {
                if (voice.isPlaying) voice.Stop();
                return;
            }
            voice.pitch = .62f + .51f * speed;
            WorkshopMix.Set(voice, gain * Mathf.Sqrt(speed));
            if (!voice.isPlaying) voice.Play();
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root);
            foreach (var clip in contacts) if (clip) Object.Destroy(clip);
            if (windings) Object.Destroy(windings);
            if (threads) Object.Destroy(threads);
        }

        static float[] Contact(Cue cue)
        {
            var samples = new float[Rate / 4];
            var random = new System.Random(117 + (int)cue);
            // The body rings longer than its rim. Damped friction supplies the initial bite.
            void Hit(int ms, float force, int body, int rim, int decayMs, float grit)
            {
                int start = Rate * ms / 1000;
                int count = Math.Min(samples.Length - start, 6 * decayMs * Rate / 1000);
                float grain = 0;
                for (int i = 0; i < count; i++)
                {
                    double phase = 2 * Math.PI * i / Rate;
                    float env = (float)Math.Exp(-1000.0 * i / (Rate * decayMs));
                    float edge = Math.Min(1f, Math.Min(i, count - i - 1) / 12f);
                    grain += ((float)random.NextDouble() * 2 - 1 - grain) * (body < 200 ? .18f : .65f);
                    float ring = .55f * (float)Math.Sin(phase * body) + .31f * env * (float)Math.Sin(phase * rim);
                    samples[start + i] += force * edge * env * ((1 - grit) * ring + grit * grain * env);
                }
            }
            switch (cue)
            {
                case Cue.Cup:
                    Hit(0, .57f, 1587, 3764, 37, .17f);
                    Hit(4, .48f, 318, 912, 13, .51f);
                    break;
                case Cue.Meal:
                    Hit(0, .92f, 137, 361, 23, .29f);
                    Hit(16, .42f, 814, 1767, 32, .32f);
                    Hit(48, .22f, 1631, 3712, 23, .23f);
                    break;
                case Cue.Bolt:
                    Hit(0, .71f, 2671, 5177, 19, .26f);
                    Hit(39, .35f, 2360, 3947, 10, .39f);
                    for (int i = 0; i < 5; i++)
                        Hit(62 + i * (10 + i), .22f - i * .04f, 1034, 2771, 6, .63f);
                    break;
                case Cue.Panel:
                    Hit(0, .85f, 249, 726, 36, .34f);
                    Hit(12, .57f, 582, 1453, 31, .27f);
                    break;
                case Cue.Module:
                    Hit(0, 1.1f, 104, 252, 19, .32f);
                    Hit(23, .44f, 151, 379, 12, .49f);
                    break;
                case Cue.Plug:
                    Hit(0, .51f, 728, 2134, 7, .58f);
                    Hit(19, .92f, 1192, 2897, 10, .28f);
                    break;
                case Cue.Belt:
                    Hit(0, .84f, 282, 444, 33, .82f);
                    Hit(29, .56f, 159, 337, 19, .35f);
                    break;
                case Cue.Gear:
                    Hit(0, .74f, 542, 1963, 26, .29f);
                    Hit(9, .42f, 1827, 3756, 21, .38f);
                    break;
                case Cue.Jam:
                    Hit(0, 1f, 162, 463, 34, .24f);
                    Hit(22, .92f, 449, 1378, 13, .55f);
                    Hit(61, .51f, 217, 797, 18, .36f);
                    break;
                case Cue.Rattle:
                    for (int i = 0; i < 4; i++)
                        Hit(i * (21 + i * 3), .64f - i * .09f, 867 + 54 * (i % 2), 2420, 10, .38f);
                    break;
                case Cue.Success:
                    Hit(0, .59f, 392, 1183, 38, .24f);
                    Hit(68, .46f, 588, 1771, 36, .21f);
                    break;
                case Cue.Tick:
                    Hit(0, .56f, 947, 2704, 8, .49f);
                    break;
            }
            return samples;
        }

        static float[] Rotation(bool tool)
        {
            // Integer cycles in a half-second loop. Warm up the filter with the end of the same noise.
            var samples = new float[Rate / 2];
            var random = new System.Random(tool ? 731 : 239);
            for (int i = 0; i < samples.Length; i++) samples[i] = (float)random.NextDouble() * 2 - 1;
            float low = 0, high = 0;
            for (int i = -128; i < samples.Length; i++)
            {
                float noise = samples[i < 0 ? samples.Length + i : i];
                low += (noise - low) * .08f;
                high += (noise - high) * .46f;
                if (i < 0) continue;
                double t = 2 * Math.PI * i / Rate;
                float grain = high - low;
                samples[i] = tool
                    ? (float)((.41 + .29 * Math.Sin(t * 16)) * (grain + .13 * Math.Sin(t * 418 + Math.Sin(t * 24))))
                    : (float)(.19 * Math.Sin(t * 126) + .11 * Math.Sin(t * 252)
                        + (.71 + .23 * Math.Sin(t * 8)) * (.35 * grain + .08 * Math.Sin(t * 638 + Math.Sin(t * 18))));
            }
            return samples;
        }
    }
}
