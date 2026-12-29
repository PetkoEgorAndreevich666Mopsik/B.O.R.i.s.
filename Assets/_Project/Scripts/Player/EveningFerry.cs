using System.Collections;
using UnityEngine;

namespace BORis
{
    internal sealed partial class EveningFerry : MonoBehaviour
    {
        MeshRenderer boat, water;
        Mesh hull, glints;
        Material paint;
        AudioClip horn, boot;
        bool passing;
        CoastLife coast;
        MeshRenderer[] decks;

        internal float Duration => 40f;
        internal float PassSeconds { get; private set; }
        internal Vector3 Position => boat.transform.position + Vector3.up * 9;

        internal void Begin(WorkshopSession session, bool soundHorn)
        {
            coast = FindAnyObjectByType<CoastLife>();
            if (coast)
            {
                boat = CreateHull(session.transform);
                coast.PrepareStoryShip(boat.transform);
                decks = boat.GetComponentsInChildren<MeshRenderer>();
            }
            else Build(session.transform);
            Sail();
            if (!soundHorn) return;
            var source = Voice(boat.transform);
            source.spatialBlend = .64f;
            source.minDistance = 435;
            source.dopplerLevel = 0;
            source.clip = horn = Whistle();
            WorkshopMix.Set(source, .24f);
            source.Play();
        }

        internal void StartPass()
        {
            if (passing || PassSeconds >= Duration) return;
            passing = true;
        }

        void Update()
        {
            if (!passing || Time.deltaTime <= 0) return;
            PassSeconds = Mathf.Min(PassSeconds + Time.deltaTime, Duration);
            Sail();
            if (PassSeconds >= Duration) passing = false;
        }

        // The passenger channel is well behind the lighthouse. Keep the audio
        // transforms alive after the crossing for the two pairs of footsteps.
        void Sail()
        {
            float t = PassSeconds / Duration;
            float fade = Mathf.SmoothStep(0, 1, Mathf.Min(t, 1 - t) * 5.5f);
            if (coast)
            {
                coast.StoryPass(PassSeconds, fade);
                foreach (var deck in decks) deck.enabled = fade > 0;
                return;
            }
            float roll = Mathf.Sin(PassSeconds * .84f);
            var p = Vector3.Lerp(new(-267,-1,318), new(267,-1,262), t);
            boat.transform.SetPositionAndRotation(p + Vector3.up * (.11f * roll),
                Quaternion.Euler(.86f * roll, 6, .21f * Mathf.Sin(PassSeconds * 1.21f)));
            paint.SetVector("_Passage", new Vector4(p.x, p.z, PassSeconds, fade));
            boat.enabled = water.enabled = fade > 0;
        }

        static AudioSource Voice(Transform parent)
        {
            var source = parent.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return source;
        }

        const int Rate = 22050;
        static AudioClip Clip(string label, float[] pcm)
        {
            var clip = AudioClip.Create(label, pcm.Length, 1, Rate, false);
            clip.SetData(pcm, 0);
            return clip;
        }

        static AudioClip Whistle()
        {
            var pcm = new float[Rate * 7 / 2];
            // Two detuned horns, slow air pressure rise, reflected off the factory.
            float phase = 0;
            for (int i = 0; i < pcm.Length; i++)
            {
                float t = i / (float)Rate;
                float pressure = Mathf.SmoothStep(0, 1, t / .2f) * Mathf.SmoothStep(0, 1, (2.48f - t) / .38f);
                phase += (108 + 2.2f * pressure + .16f * Mathf.Sin(11 * t)) * 2 * Mathf.PI / Rate;
                float body = .37f * Mathf.Sin(phase) + .24f * Mathf.Sin(phase * 1.338f)
                    + .15f * Mathf.Sin(2 * phase) + .09f * Mathf.Sin(3 * phase);
                pcm[i] = pressure * body;
                if (i >= Rate / 3) pcm[i] += .32f * pcm[i - Rate / 3];
                pcm[i] *= Mathf.Clamp01((pcm.Length - 1 - i) / 3800f);
            }
            return Clip("Last ferry", pcm);
        }

        static AudioClip BootStep()
        {
            var pcm = new float[Rate / 4];
            var noise = new System.Random(206);
            float grain = 0;
            for (int i = 0; i < pcm.Length; i++)
            {
                float t = i / (float)Rate;
                grain += .29f * ((float)noise.NextDouble() * 2 - 1 - grain);
                float heel = .53f * Mathf.Sin(2 * Mathf.PI * (111 - 245 * t) * t) * Mathf.Exp(-34 * t);
                float toe = .5f * Mathf.Exp(-55 * Mathf.Abs(t - .067f));
                pcm[i] = Mathf.Min(1, t * 200) * (heel + grain * (Mathf.Exp(-33 * t) + toe));
            }
            return Clip("Boot on the landing", pcm);
        }

        internal void RunToPier() => StartCoroutine(Run());

        IEnumerator Run()
        {
            var master = Voice(boat.transform);
            var boris = Voice(boat.transform);
            master.panStereo = -.27f;
            boris.panStereo = .3f;
            boot = BootStep();
            var left = Resources.Load<AudioClip>("WorkshopSounds/StepFloor");
            var right = Resources.Load<AudioClip>("WorkshopSounds/StepFloorAlt");
            float foot = 0, paw = .2f;
            bool alternate = false, metal = false;
            for (float t = 0; t < 3.85f; t += Time.deltaTime)
            {
                float pace = Mathf.SmoothStep(.52f, .254f, t / 1.95f);
                float gain = Mathf.SmoothStep(1, .055f, (t - .85f) / 3.1f);
                if (t >= foot)
                {
                    WorkshopMix.Set(master, .36f * gain);
                    master.pitch = alternate ? 1.09f : .96f;
                    master.PlayOneShot(boot);
                    alternate = !alternate;
                    foot += pace;
                }
                if (t >= paw)
                {
                    WorkshopMix.Set(boris, .32f * gain);
                    boris.PlayOneShot(metal ? right : left);
                    metal = !metal;
                    paw += pace * .9f;
                }
                yield return null;
            }
        }

        void OnDestroy()
        {
            if (boat) Destroy(boat.gameObject);
            if (water) Destroy(water.gameObject);
            Destroy(paint);
            Destroy(hull);
            Destroy(glints);
            Destroy(horn);
            Destroy(boot);
        }
    }
}
