using UnityEngine;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        // 01, «Пустой пролёт». The listening study raised the Unity take by
        // 2.25 before adding the foley. build_hall.py stores those layers at 4x.
        const float HallLevel = 1f / (2.25f * 4);
        AudioSource galleryAir, hallSpan, westAir, wellAir, grilleAir;
        AudioSource carBoot, hallBoot, hallReturn, doorReturn, baySteel, riserSteel;
        AudioSource roomBoot;
        float nextRoomStep;
        AudioClip[] steelSteps, concreteSteps, reflections, bayClips, riserClips;
        Vector3 lastFoot;
        float nextFoot, stillTime, sillZ, bayWait = 3.15f, riserWait = 5.63f;
        int footIndex, bayIndex, riserIndex;
        bool hearingHall;
        readonly System.Random metalIntervals = new(701);

        static AudioClip[] HallClips(string stem, int count)
        {
            var clips = new AudioClip[count];
            for (int i = 0; i < count; i++)
                clips[i] = Resources.Load<AudioClip>("WorkshopSounds/Hall" + stem + i);
            return clips;
        }

        void PrepareHallAudio()
        {
            AudioSource Source(string title, Vector3 at, string clip = null, bool loop = true)
            {
                var s = Group(title, hallModel, at).gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.loop = loop && clip != null;
                s.dopplerLevel = 0;
                if (clip != null) s.clip = Resources.Load<AudioClip>("WorkshopSounds/" + clip);
                return s;
            }

            sillZ = hallModel.InverseTransformPoint(session.Opening.CorridorStart.position).z + GateTrack;
            galleryAir = Source("Вытяжной канал C-08", new(2.32f, 3.36f, -3.92f), "SectorDuct");
            galleryAir.spatialBlend = .79f;
            galleryAir.minDistance = 2.3f;
            galleryAir.maxDistance = 13;
            galleryAir.rolloffMode = AudioRolloffMode.Linear;
            grilleAir = Source("Решётка C-08", galleryAir.transform.localPosition, "HallGrille");
            wellAir = Source("Воздух у кабины", new(0, 2.7f, -10), "HallWell");
            hallSpan = Source("Пустой пролёт", new(0, 3, -4.88f), "HallSpan");
            westAir = Source("Западная галерея", new(-14.9f, 2.1f, -3.85f), "HallWest");
            baySteel = Source("Дальний пролёт", new(-37, 1.7f, -4.86f));
            riserSteel = Source("Металл стояка", new(2.63f, 2.53f, -2.43f));
            carBoot = Source("Шаг по стали", Vector3.zero);
            hallBoot = Source("Шаг по бетону", Vector3.zero);
            roomBoot = Source("Шаг в мастерской", Vector3.zero);
            WorkshopMix.Set(roomBoot, HallLevel * .78f);
            hallReturn = Source("Отражение шагов", Vector3.zero);
            doorReturn = Source("Отражение створок", new(0, 1.4f, sillZ), "HallDoorReturn", false);
            steelSteps = HallClips("Steel", 4);
            concreteSteps = HallClips("Slab", 6);
            reflections = HallClips("Echo", 2);
            bayClips = HallClips("Bay", 3);
            riserClips = HallClips("Riser", 2);
            WorkshopMix.Set(carBoot, HallLevel);
            WorkshopMix.Set(doorReturn, RideLevel / 4);
        }

        // Stereo clips already contain diffuse reflections. Steer only part of
        // their width, without folding the two impulse responses down to mono.
        float Locate(AudioSource source, float spread)
        {
            var head = player.View.transform;
            Vector3 delta = source.transform.position - head.position;
            float distance = Mathf.Sqrt(delta.sqrMagnitude + .22f);
            source.panStereo = spread * Vector3.Dot(delta, head.right) / distance;
            return distance;
        }

        void TickHallAudio()
        {
            Vector3 foot = hallModel.InverseTransformPoint(player.transform.position);
            float threshold = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.74f, .54f, foot.z));
            float open = DoorSlide * threshold;
            float boothGain = TickPostAudio(open);
            open *= boothGain;
            if (open <= 0)
            {
                if (!hearingHall) return;
                hearingHall = false;
                hallSpan.Stop();
                westAir.Stop();
                wellAir.Stop();
                grilleAir.Stop();
                galleryAir.Stop();
                baySteel.Stop();
                riserSteel.Stop();
                carBoot.Stop();
                hallBoot.Stop();
                hallReturn.Stop();
                doorReturn.Stop();
                return;
            }

            float outside = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(sillZ-.92f, sillZ+.73f, foot.z));
            float air = open * Mathf.Lerp(.49f, 1, outside);
            const WorkshopMix.Channel ambience = WorkshopMix.Channel.Ambience;
            WorkshopMix.Set(galleryAir, .044f * open, ambience);
            WorkshopMix.Set(hallSpan, HallLevel * open * Mathf.Lerp(.70f, 1, outside), ambience);
            WorkshopMix.Set(westAir, HallLevel * air * 10.3f / (4 + Locate(westAir, .42f)), ambience);
            WorkshopMix.Set(wellAir, HallLevel * open * 4.2f / (2 + Locate(wellAir, .84f)), ambience);
            WorkshopMix.Set(grilleAir, HallLevel * air * 3.6f / (1.9f + Locate(grilleAir, .84f)), ambience);
            Locate(baySteel, .36f);
            WorkshopMix.Set(baySteel, HallLevel * air, ambience);
            WorkshopMix.Set(riserSteel, HallLevel * air * 5 / (2.6f + Locate(riserSteel, .61f)), ambience);
            WorkshopMix.Set(hallBoot, HallLevel * threshold * boothGain);
            WorkshopMix.Set(hallReturn, HallLevel * threshold * boothGain);
            hallReturn.panStereo = .21f * baySteel.panStereo / .36f;

            if (!hearingHall)
            {
                hearingHall = true;
                hallSpan.Play();
                westAir.Play();
                wellAir.Play();
                grilleAir.Play();
                galleryAir.Play();
                if (stopTime < 2 && landing && landing.isPlaying) doorReturn.Play();
                lastFoot = foot;
                nextFoot = .285f;
            }
            TickHallMetal();
            TickFootfall(foot, outside);
        }

        void TickHallMetal()
        {
            // Preserve the first distant knock and the small double tick on
            // the riser, then let the two spans settle at independent intervals.
            bayWait -= Time.deltaTime;
            if (bayWait <= 0)
            {
                int i = bayIndex++ % bayClips.Length;
                baySteel.PlayOneShot(bayClips[i], i == 0 ? .56f : i == 1 ? 1 : .71f);
                bayWait = bayIndex switch { 1 => 7.16f, 2 => 11.64f, _ => metalIntervals.Next(10, 21) };
            }
            riserWait -= Time.deltaTime;
            if (riserWait <= 0)
            {
                int i = riserIndex++;
                float gain = i switch { 0 => .79f, 1 => 1, 2 => .45f, _ => .56f };
                riserSteel.PlayOneShot(riserClips[i % 2], gain);
                riserWait = i switch { 0 => 12.71f, 1 => .54f, 2 => 7.54f, _ => metalIntervals.Next(9, 24) };
            }
        }

        // Inside the workshop the visible boot owns the onset. Reuse the
        // dry slab takes without bringing in the gallery's reflected sound.
        internal void LandInWorkshop(float load)
        {
            if (!roomBoot || Time.time < nextRoomStep || IsPresenting
                || hallModel.InverseTransformPoint(player.transform.position).z < 0) return;
            var clip = concreteSteps[footIndex++ % concreteSteps.Length];
            if (!clip) return;
            roomBoot.PlayOneShot(clip, Mathf.Lerp(.23f,1,load));
            nextRoomStep = Time.time + .16f;
        }

        void TickFootfall(Vector3 foot, float outside)
        {
            // Ignore view bob, wall pushes and restoring a saved pose.
            Vector3 delta = foot - lastFoot;
            lastFoot = foot;
            delta.y = 0;
            float distance = delta.magnitude;
            if (distance > .85f || foot.z >= 0)
            {
                nextFoot = .285f;
                return;
            }
            if (distance < .0001f)
            {
                stillTime += Time.deltaTime;
                if (stillTime > .16f) nextFoot = .285f;
                return;
            }
            stillTime = 0;
            nextFoot -= distance;
            if (nextFoot > 0) return;
            float speed = distance / Mathf.Max(Time.deltaTime, .001f);
            nextFoot += Mathf.Clamp(speed * .33f, .675f, 1.08f);
            if (foot.z < sillZ) carBoot.PlayOneShot(steelSteps[footIndex % steelSteps.Length]);
            else hallBoot.PlayOneShot(concreteSteps[footIndex % concreteSteps.Length]);
            hallReturn.PlayOneShot(reflections[footIndex % 2], Mathf.Lerp(.24f, 1, outside));
            footIndex++;
        }
    }
}
