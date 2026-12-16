using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BORis
{
    public static class WorkshopMix
    {
        internal enum Channel { Master, Music, Effects, Ambience, Voices }

        // Keep the authored level separate from the slider. In particular, moving a
        // slider back from zero must recover the current point of a tool's fade.
        static readonly Dictionary<AudioSource, (Channel channel, float level)> sources = new();
        static readonly float[] gain = { 1, 1, 1, 1, 1 };
        static readonly AudioClip[] samples = new AudioClip[5];
        static AudioSource preview;

        public static (float master, float music, float effects, float ambience, float voices) Current =>
            (AudioListener.volume, gain[(int)Channel.Music], gain[(int)Channel.Effects],
                gain[(int)Channel.Ambience], gain[(int)Channel.Voices]);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            sources.Clear();
            preview = null;
            System.Array.Clear(samples, 0, samples.Length);
            SceneManager.sceneUnloaded -= DiscardSceneSources;
            SceneManager.sceneUnloaded += DiscardSceneSources;
        }

        static void DiscardSceneSources(Scene scene)
        {
            var expired = new List<AudioSource>();
            foreach (var source in sources.Keys)
                if (!source) expired.Add(source);
            foreach (var source in expired) sources.Remove(source);
        }

        public static void Apply(float master, float music, float effects, float ambience, float voices)
        {
            AudioListener.volume = Mathf.Clamp01(master);
            gain[(int)Channel.Music] = Mathf.Clamp01(music);
            gain[(int)Channel.Effects] = Mathf.Clamp01(effects);
            gain[(int)Channel.Ambience] = Mathf.Clamp01(ambience);
            gain[(int)Channel.Voices] = Mathf.Clamp01(voices);
            foreach (var pair in sources)
                if (pair.Key) pair.Key.volume = pair.Value.level * gain[(int)pair.Value.channel];
        }

        internal static void Set(AudioSource source, float level, Channel channel = Channel.Effects)
        {
            level = Mathf.Clamp01(level);
            sources[source] = (channel, level);
            source.volume = level * gain[(int)channel];
        }

        internal static float Fade(AudioSource source, float target, float step, Channel channel = Channel.Effects)
        {
            float from = sources.TryGetValue(source, out var previous) ? previous.level : source.volume;
            float next = Mathf.MoveTowards(from, target, step);
            Set(source, next, channel);
            return next;
        }

        // Preview on a separate source so it cannot disturb dialogue or the reveal.
        public static void Preview(int channel)
        {
            if (!Application.isPlaying || channel < 0 || channel >= samples.Length) return;
            if (!preview)
            {
                preview = new GameObject("Sound preview").AddComponent<AudioSource>();
                preview.playOnAwake = false;
                preview.ignoreListenerPause = true;
            }
            var group = (Channel)channel;
            // Holding an arrow key changes gain continuously. Let the note or
            // spoken word finish instead of retriggering its attack on every repeat.
            if (preview.isPlaying && sources.TryGetValue(preview, out var current) && current.channel == group) return;
            StopPreview();
            var (name, level, start, length) = group switch
            {
                Channel.Music => ("FirstLight", .26f, .52f, 1.8f),
                Channel.Ambience => ("WorkshopPower", .049f, 1f, 1.3f),
                Channel.Voices => ("BorisStay", .64f, 0f, 1.09f), // «Договорились».
                _ => ("PaperLift", .26f, 0f, 0f)
            };
            if (!samples[channel])
            {
                var clip = Resources.Load<AudioClip>("WorkshopSounds/" + name);
                if (!clip) return;
                samples[channel] = length > 0 ? Excerpt(clip, start, length) : clip;
            }
            preview.clip = samples[channel];
            if (!preview.clip) return;
            Set(preview, level, group);
            preview.Play();
        }

        public static void StopPreview()
        {
            if (preview) preview.Stop();
        }

        static AudioClip Excerpt(AudioClip clip, float start, float length)
        {
            int frames = Mathf.RoundToInt(length * clip.frequency);
            var data = new float[frames * clip.channels];
            if (!clip.GetData(data, Mathf.RoundToInt(start * clip.frequency))) return null;
            for (int i = 0; i < frames; i++)
            {
                float envelope = Mathf.SmoothStep(0, 1, i / (.02f * clip.frequency))
                    * Mathf.SmoothStep(0, 1, (frames - i - 1) / (.24f * clip.frequency));
                for (int c = 0; c < clip.channels; c++) data[i * clip.channels + c] *= envelope;
            }
            var sample = AudioClip.Create(clip.name + " preview", frames, clip.channels, clip.frequency, false);
            sample.SetData(data, 0);
            return sample;
        }
    }
}
