using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        CoastalWeather climate;
        WorkshopAmbience ambience;
        AudioSource supplyFan;
        float cycle, airflow;
        CurtainCloth north, south;

        void InstallHeating(CoastalWeather coast)
        {
            climate = coast;
            ambience = FindAnyObjectByType<WorkshopAmbience>(FindObjectsInactive.Include);
            // The supply serves both sides. Only the recording is shared with the local extractor.
            supplyFan = Node("C-07 • Обогрев", new(1.1f, 3.95f, -1.8f)).gameObject.AddComponent<AudioSource>();
            supplyFan.clip = ambience.FanLoop;
            supplyFan.playOnAwake = false;
            supplyFan.loop = supplyFan.ignoreListenerPause = true;
            supplyFan.spatialBlend = 1;
            supplyFan.spread = 165;
            supplyFan.dopplerLevel = 0;
            supplyFan.rolloffMode = AudioRolloffMode.Linear;
            supplyFan.minDistance = 4;
            supplyFan.maxDistance = 10;
            WorkshopMix.Set(supplyFan, 0, WorkshopMix.Channel.Ambience);

            var track = session.Opening.transform.Find("Curtain track");
            north = new CurtainCloth(track.Find("North pleated curtain").GetComponent<MeshFilter>());
            south = new CurtainCloth(track.Find("South pleated curtain").GetComponent<MeshFilter>());
            owned.Add(north.mesh);
            owned.Add(south.mesh);
        }

        void UpdateHeating()
        {
            if (!supplyFan || !climate || !ambience || !session) return;
            bool active = session.isActiveAndEnabled && session.IsProgressReady &&
                          climate.isActiveAndEnabled && ambience.isActiveAndEnabled;
            float demand = active ? climate.HeatingDemand : 0;
            if (demand == 0 && airflow == 0) return;

            // A short quiet interval each minute. The cloth follows the same fan ramp,
            // independently of camera distance, mix settings and all three local breakers.
            float dt = AudioListener.pause ? 0 : Time.deltaTime;
            cycle = Mathf.Repeat(cycle + dt, 60);
            float target = cycle < 54 ? demand : 0;
            airflow = Mathf.MoveTowards(airflow, target, dt / 3f);
            float flow = Mathf.SmoothStep(0, 1, airflow);
            supplyFan.pitch = .59f + .15f*flow;
            WorkshopMix.Set(supplyFan, active ? .021f*flow*ambience.InteriorGain : 0, WorkshopMix.Channel.Ambience);
            if (flow > 0 && !supplyFan.isPlaying) supplyFan.Play();
            if (flow == 0 && supplyFan.isPlaying) supplyFan.Stop();

            float lift = flow * Mathf.Lerp(1, .23f, session.Opening.CurtainProgress);
            north.Billow(lift, cycle);
            south.Billow(lift, cycle + 1.7f);
            if (flow == 0 && demand == 0) cycle = 0;
        }

        // Deform only the private render meshes. The rail, control colliders and motor
        // retain their original transforms and the header stays pinned at every pleat.
        sealed class CurtainCloth
        {
            internal readonly Mesh mesh;
            readonly Vector3[] rest, points;
            readonly Bounds bounds;

            internal CurtainCloth(MeshFilter panel)
            {
                mesh = panel.mesh;
                mesh.MarkDynamic();
                bounds = mesh.bounds;
                rest = mesh.vertices;
                points = (Vector3[])rest.Clone();
            }

            internal void Billow(float strength, float time)
            {
                for (int i = 0; i < points.Length; i++)
                {
                    Vector3 p = rest[i];
                    float drop = (bounds.max.y - p.y) / bounds.size.y;
                    float wave = Mathf.Sin(1.76f*time + 2.4f*p.z - 2.1f*drop);
                    float ripple = Mathf.Sin(2.63f*time - 3.7f*p.z - 3.2f*drop);
                    points[i].x = p.x + strength*drop*drop*(.019f + .012f*wave + .005f*ripple);
                }
                mesh.vertices = points;
            }
        }
    }
}
