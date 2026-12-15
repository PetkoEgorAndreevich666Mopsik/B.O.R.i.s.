using UnityEngine;

namespace BORis
{
    // WorkshopAmbience still controls levels at the open and closed sliding door.
    [DefaultExecutionOrder(-100)]
    public sealed class CoastalSurf : MonoBehaviour
    {
        AudioClip breakers, motors;
        AudioSource power, ballast;
        WorkshopAmbience ambience;
        WorkshopOpening opening;

        void Awake()
        {
            const int rate = 22050, seconds = 20;
            var wave = new float[seconds * rate];
            var hum = new float[wave.Length];
            var noise = new System.Random(704);
            float low = 0, mid = 0;
            for (int i = 0; i < wave.Length; i++)
            {
                float t = i / (float)rate;
                float phase = t * 2 * Mathf.PI;
                float white = (float)noise.NextDouble() * 2 - 1;
                low += .027f * (white - low);
                mid += .23f * (white - mid);
                float wash = .5f + .5f * Mathf.Sin(phase * .2f + .65f * Mathf.Sin(phase * .15f));
                float fade = Mathf.Clamp01(Mathf.Min(i, wave.Length - 1 - i) / 512f);
                wave[i] = fade * (.92f * low + (.1f + .55f * wash * wash) * mid);
                hum[i] = .105f * Mathf.Sin(phase * 52) + .07f * Mathf.Sin(phase * 52.15f)
                    + .028f * Mathf.Sin(phase * 104) + .016f * Mathf.Sin(phase * 156);
            }
            breakers = Loop("BalconyWind", "Surf", wave, rate);
            motors = Loop("DistantTraffic", "Factory", hum, rate);
        }

        void Start()
        {
            ambience = GetComponent<WorkshopAmbience>();
            opening = FindAnyObjectByType<WorkshopSession>().Opening;
            power = Fixture("WorkshopPower", opening.transform.Find("Main ceiling light"), 2.6f, 10f);
            ballast = Fixture("BenchBallast", opening.BenchLamp.transform, 1.5f, 5f);
        }

        AudioSource Fixture(string clip, Transform anchor, float near, float far)
        {
            var source = new GameObject(clip).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.transform.position = anchor.position;
            source.clip = Resources.Load<AudioClip>("WorkshopSounds/" + clip);
            source.volume = 0;
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 1;
            source.spread = 100;
            source.dopplerLevel = 0; // The inspection camera passes close to the task light.
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = near;
            source.maxDistance = far;
            source.Play();
            return source;
        }

        void LateUpdate()
        {
            float gain = ambience.InteriorGain;
            Fade(power, opening.MainLightOn ? .049f * gain : 0f);
            Fade(ballast, opening.BenchLamp.isActiveAndEnabled ? .035f * gain : 0f);
        }

        static void Fade(AudioSource source, float target)
        {
            source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * .16f);
        }

        AudioClip Loop(string child, string label, float[] samples, int rate)
        {
            var source = transform.Find(child).GetComponent<AudioSource>();
            var clip = AudioClip.Create(label, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            // Start at silence, even before WorkshopAmbience has sampled the closed door.
            source.volume = 0f;
            source.clip = clip;
            source.loop = true;
            source.Play();
            return clip;
        }

        void OnDestroy()
        {
            Destroy(breakers);
            Destroy(motors);
        }
    }
}
