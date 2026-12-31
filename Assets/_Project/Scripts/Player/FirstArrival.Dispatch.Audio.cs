using UnityEngine;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        // 04 «За стеклом». The study used a 2.25x hall take and these PCM stems at half level.
        const float PostLevel = 2 * HallLevel;
        const float DoorRate = 1.38f, CoverRate = 1.66f;
        const float HandleTravel = .16f, LockTravel = .24f;
        PostLeafSounds entrySounds, coverSounds;
        AudioSource postClock;
        AudioLowPassFilter[] glassFilters;
        bool hearingPost;
        readonly AudioSource[] toggles = new AudioSource[3], responses = new AudioSource[3], loads = new AudioSource[3];

        AudioSource PostSource(string stem, Vector3 at, bool loop = false)
        {
            var s = Group(stem, post, at).gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.dopplerLevel = 0;
            s.clip = Resources.Load<AudioClip>("WorkshopSounds/Post" + stem);
            s.loop = loop;
            if (loop) WorkshopMix.Set(s, 0, WorkshopMix.Channel.Ambience);
            else WorkshopMix.Set(s, PostLevel);
            return s;
        }

        sealed class PostLeafSounds
        {
            readonly AudioSource handle, outward, inward, stop, shut, latch;
            readonly float start, rate;
            AudioSource moving;
            bool stalled, goingOut;

            public PostLeafSounds(FirstArrival owner, Vector3 hinge, bool cabinet)
            {
                AudioSource Sound(string name) => owner.PostSource(name, hinge);
                start = cabinet ? LockTravel : HandleTravel;
                rate = cabinet ? CoverRate : DoorRate;
                handle = Sound(cabinet ? "Unlock" : "Handle");
                outward = Sound(cabinet ? "SwingOut" : "DoorSwing");
                inward = cabinet ? Sound("SwingIn") : outward;
                stop = Sound(cabinet ? "OpenStop" : "DoorStop");
                shut = Sound(cabinet ? "Gasket" : "DoorCatch");
                if (cabinet) latch = Sound("Lock");
            }

            // The player can obstruct either leaf and reverse it at any angle.
            // Seek into the opposite stroke on reversal. Only contact makes a stop sound.
            public void Follow(float from, float to)
            {
                if (from == to)
                {
                    if (moving && !stalled) { moving.Pause(); stalled = true; }
                    return;
                }
                bool opening = to > from;
                if (from == 0) handle.Play();
                if (opening && latch && latch.isPlaying) latch.Stop();
                if (!opening && from <= start && handle.isPlaying) handle.Stop();

                if (Mathf.Max(from, to) > start)
                {
                    var stroke = opening ? outward : inward;
                    if (moving != stroke || opening != goingOut)
                    {
                        if (moving) moving.Stop();
                        moving = stroke;
                        goingOut = opening;
                        moving.time = (opening ? Mathf.Max(0, from - start) : 1 - from) / rate;
                        moving.Play();
                    }
                    else if (stalled) moving.UnPause();
                    stalled = false;
                    if (to == 1 || to <= start) moving = null; // Leave the short reflection to decay.
                    if (to == 1) stop.Play();
                    if (to <= start && latch) { shut.Play(); latch.Play(); }
                }
                if (to == 0 && !latch) shut.Play();
            }

        }

        void PreparePostAudio()
        {
            entrySounds = new(this, postDoor.localPosition, false);
            coverSounds = new(this, postShutter.localPosition, true);
            postClock = PostSource("Clock", postHour.localPosition, true);
            Vector3 throughWall = new(.85f, 2.41f, 2.65f);
            for (int i = 0; i < 3; i++)
            {
                toggles[i] = PostSource("Toggle" + i, postKeys[i].localPosition);
                responses[i] = PostSource(i == 0 ? "LightOn" : i == 1 ? "SupplyOn" : "FanOn", throughWall);
                loads[i] = PostSource(i == 0 ? "Lights" : i == 1 ? "Supply" : "Fan", throughWall, true);
            }
            // Filter the bright hall sources only. Keep the hands, clock and workshop clear.
            glassFilters = new AudioLowPassFilter[4];
            int n = 0;
            foreach (var s in new[] { galleryAir, grilleAir, hallBoot, hallReturn })
            {
                var filter = s.gameObject.AddComponent<AudioLowPassFilter>();
                filter.enabled = false;
                glassFilters[n++] = filter;
            }
        }

        bool DrawingPower(int i, WorkshopOpening.SavedState s) => Circuit(i) && (i switch
        {
            0 => s.mainLight || s.benchLight || s.windowLight || s.calibrationLight || s.stockLight,
            1 => true, // Power supply only. Boris starts the terminal later.
            _ => session.Opening.ExtractorRunning
        });

        void PlayBreaker(int i)
        {
            toggles[i].pitch = Circuit(i) ? 1 : .95f;
            toggles[i].Play();
            if (DrawingPower(i, session.Opening.Capture())) responses[i].Play();
            else responses[i].Stop();
        }

        float TickPostAudio(float open)
        {
            if (!post || (open <= 0 && !hearingPost)) return 1;
            Vector3 p = post.InverseTransformPoint(player.transform.position);
            float audible = open * PostEase((p.x + 9) / 4) * PostEase((p.z + 7) / 4);
            if (audible <= 0 && !hearingPost) return 1;
            hearingPost = audible > 0;
            float inside = hearingPost ? PostEase((-p.x - .96f) / .77f) * PostEase((p.z + 2.8f) / .5f) : 0;
            float cutoff = inside > 0 ? 22000 * Mathf.Pow(.105f, inside) : 0;
            foreach (var filter in glassFilters)
            {
                bool active = inside > 0;
                if (filter.enabled != active) filter.enabled = active;
                if (active) filter.cutoffFrequency = cutoff;
            }
            if (!hearingPost)
            {
                if (postClock.isPlaying) postClock.Stop();
                for (int i = 0; i < 3; i++)
                {
                    if (loads[i].isPlaying) loads[i].Stop();
                    if (responses[i].isPlaying) responses[i].Stop();
                }
                return 1;
            }

            float level = PostLevel * audible;
            float clock = (.26f + .67f * inside) * 3.04f / (1.53f + Locate(postClock, .75f));
            WorkshopMix.Set(postClock, level * clock, WorkshopMix.Channel.Ambience);
            if (!postClock.isPlaying) postClock.Play();

            // Steady fields follow actual loads, including a restored save or a local switch.
            // The recorded spin-up already contains the first 1.52 s of fan noise.
            var stateNow = session.Opening.Capture();
            for (int i = 0; i < 3; i++)
            {
                var response = responses[i];
                var load = loads[i];
                bool live = DrawingPower(i, stateNow);
                if (!live && response.isPlaying) response.Stop();
                WorkshopMix.Set(response, level);
                float amount = live ? 1 : 0;
                if (live && response.isPlaying)
                    amount = i == 2 ? PostEase((response.time - 1.52f) / .69f) : PostEase((response.time - .12f) / .16f);
                Locate(load, i == 1 ? .29f : .57f);
                float gain = WorkshopMix.Fade(load, level * amount, Time.deltaTime * 2, WorkshopMix.Channel.Ambience);
                if (gain > 0 && !load.isPlaying) load.Play();
                if (gain == 0 && load.isPlaying) load.Stop();
            }
            return Mathf.Lerp(1, .537f, inside);
        }
    }
}
