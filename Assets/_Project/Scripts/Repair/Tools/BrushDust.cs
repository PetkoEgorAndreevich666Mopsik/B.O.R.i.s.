using System.Collections.Generic;
using UnityEngine;
using Particle = UnityEngine.ParticleSystem.Particle;
using Surface = BORis.WarehouseDust.Surface;

namespace BORis
{
    // The existing emitter handles the airborne veil. The heavier grains are
    // pushed by the tips and then move independently of both brush and camera.
    internal sealed class BrushDust : System.IDisposable
    {
        const int RidgeCapacity = 56, LooseCapacity = 320;
        struct Grain
        {
            public Particle fleck;
            public float strand, offset;
        }

        struct LooseGrain
        {
            public Grain grain;
            public Vector3 velocity;
            public float remaining;
            public bool landed;
            public DirtPatch support;
            public Vector3 localPoint;
        }

        static readonly List<ParticleSystemVertexStream> SweepStreams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.SizeX, ParticleSystemVertexStream.AgePercent
        };
        readonly List<ParticleSystemVertexStream> originalStreams = new();
        readonly System.Random random = new();
        ParticleSystem.MinMaxCurve originalGravity;
        public float HalfWidth { private get; set; } = .044f;
        public float HalfDepth { private get; set; } = .006f;
        int ridgeCount, looseCount;

        readonly Grain[] ridge = new Grain[RidgeCapacity];
        readonly LooseGrain[] loose = new LooseGrain[LooseCapacity];
        readonly Particle[] visible = new Particle[RidgeCapacity + LooseCapacity];
        ParticleSystem grains;
        Collider mat, table;
        DirtPatch patch;
        float remainder, airRemainder, lastMove;
        Vector3 normal, direction, edge;
        float speed;
        int nextLoose;

        public void Configure(ParticleSystem dust, bool warehouse)
        {
            var main = dust.main;
            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            if (warehouse)
            {
                originalGravity = main.gravityModifier;
                renderer.GetActiveVertexStreams(originalStreams);
                if (!grains) CreateGrains(dust, renderer.sharedMaterial);
            }
            main.gravityModifier = warehouse ? new ParticleSystem.MinMaxCurve(.17f) : originalGravity;
            renderer.SetActiveVertexStreams(warehouse ? SweepStreams : originalStreams);
        }

        void CreateGrains(ParticleSystem dust, Material material)
        {
            var bench = dust.GetComponentInParent<Workbench>();
            if (bench)
            {
                mat = bench.transform.Find("ServiceMat")?.GetComponent<Collider>();
                table = bench.transform.Find("TableTop")?.GetComponent<Collider>();
            }
            var cloud = new GameObject("Swept grains") { layer = dust.gameObject.layer };
            if (bench) cloud.transform.SetParent(bench.transform, false);
            grains = cloud.AddComponent<ParticleSystem>();
            grains.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = grains.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = visible.Length;
            var emission = grains.emission;
            emission.enabled = false;
            var renderer = grains.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.SetActiveVertexStreams(SweepStreams);
            // Use the billboard renderer only. A single bounded buffer holds
            // the ridge, the free flight and the settling grains.
            grains.Play(false);
            grains.Pause(false);
        }

        public void Dispose()
        {
            if (grains) Object.Destroy(grains.gameObject);
        }

        public void Reset()
        {
            // A deliberate stop before lifting gives the grains less momentum.
            float release = speed * Mathf.Exp(-14 * (Time.time - lastMove));
            while (ridgeCount > 0) Scatter(ridge[--ridgeCount], release);
            patch = null;
            remainder = airRemainder = 0;
        }

        float Range(float min, float max) => Mathf.LerpUnclamped(min, max, (float)random.NextDouble());

        public void Sweep(ParticleSystem dust, Vector3 from, Vector3 to, Vector3 surfaceNormal, Vector3 widthAxis,
            Surface surface, DirtPatch target, float areaRemoved)
        {
            if (!target || !grains) return;
            var travel = Vector3.ProjectOnPlane(to - from, surfaceNormal);
            float length = travel.magnitude;
            if (length < .00001f || Time.deltaTime <= 0) return;
            if (patch != target)
            {
                Reset();
                patch = target;
            }

            normal = surfaceNormal;
            direction = travel / length;
            edge = Vector3.ProjectOnPlane(widthAxis, normal).normalized;
            speed = Mathf.Clamp01(length / Time.deltaTime);
            lastMove = Time.time;
            float lateral = Vector3.Dot(direction, edge);
            float width = BrushTool.WorkingHalfWidth(HalfWidth, HalfDepth, lateral);
            Vector3 center = to + edge * (Mathf.Sign(lateral) * (HalfWidth - width));
            var forward = Vector3.Cross(normal, edge);
            if (Vector3.Dot(direction, forward) < 0) forward = -forward;
            var leading = (forward + direction).normalized;
            center += forward * (HalfDepth * Mathf.Abs(Vector3.Dot(direction, forward)));
            bool sand = surface is Surface.Shelf or Surface.Plinth;
            bool sticker = surface == Surface.Sticker;

            // The front travels with the working tufts, even on an already
            // clean return pass. Limit movement through a reversal so the
            // grains roll under the bristles instead of changing sides at once.
            CollectLoose(center, travel, width);
            for (int i = ridgeCount - 1; i >= 0; --i)
            {
                ref var grain = ref ridge[i];
                var next = Front(grain, center, leading, width);
                grain.fleck.position = Vector3.MoveTowards(grain.fleck.position, next, 2.5f * length);
                if (target.ContainsSurfacePoint(grain.fleck.position)) continue;
                Scatter(grain, speed);
                ridge[i] = ridge[--ridgeCount];
            }
            if (areaRemoved <= 0) return;

            // A small area produces a partial grain, carried to the next
            // sample. A stationary or clean stroke never supplies new dust.
            remainder += areaRemoved / (sand ? .00004f : sticker ? .00009f : .00013f);
            int collected = Mathf.FloorToInt(remainder);
            remainder -= collected;
            for (int i = 0; i < Mathf.Min(collected, RidgeCapacity); ++i)
            {
                var grain = NewGrain(sand, sticker, surface == Surface.Filter);
                grain.fleck.position = Front(grain, center, leading, width);
                if (!target.ContainsSurfacePoint(grain.fleck.position) || Range(0, 1) < speed * .32f)
                {
                    Scatter(grain, speed);
                    continue;
                }
                if (ridgeCount == RidgeCapacity)
                {
                    int spill = random.Next(ridgeCount);
                    Scatter(ridge[spill], speed);
                    ridge[spill] = grain;
                }
                else ridge[ridgeCount++] = grain;
            }

            airRemainder += Mathf.Min(length / .003f, areaRemoved / (sand ? .000047f : .0001f));
            int count = Mathf.FloorToInt(airRemainder);
            airRemainder -= count;
            EmitAir(dust, center, travel, width, Mathf.Min(count, 40), sand, sticker);
        }

        // A lift in the middle of a cover leaves a small pile. A later pass
        // can push it again without counting the same dust towards progress.
        void CollectLoose(Vector3 center, Vector3 travel, float width)
        {
            if (looseCount == 0) return;
            for (int i = 0; i < loose.Length && ridgeCount < RidgeCapacity; ++i)
            {
                ref var free = ref loose[i];
                if (free.support != patch || !free.landed) continue;
                var delta = patch.transform.TransformPoint(free.localPoint) - center;
                var nearest = delta - travel * Mathf.Clamp(Vector3.Dot(delta, travel) / travel.sqrMagnitude, -1, 0);
                float across = Vector3.Dot(nearest, edge);
                if (Mathf.Abs(across) > width || (nearest - edge * across).sqrMagnitude > .0004f) continue;
                free.grain.strand = across / width;
                ridge[ridgeCount++] = free.grain;
                free = default;
                looseCount--;
            }
        }

        Vector3 Front(Grain grain, Vector3 center, Vector3 leading, float width) =>
            center + edge * (width * grain.strand) + leading * grain.offset
                + normal * (grain.fleck.startSize * .42f);

        Grain NewGrain(bool sand, bool sticker, bool fibre)
        {
            var dark = sand ? new Color(.37f, .19f, .08f) : new Color(.22f, .13f, .08f);
            var light = fibre ? new Color(.83f, .58f, .32f) : new Color(.94f, .76f, .48f);
            var tint = Color.Lerp(dark, light, Mathf.Pow(Range(0, 1), sand ? .72f : 1.6f));
            var grain = new Grain { strand = Range(-.99f, .99f), offset = Range(.003f, .011f) };
            grain.fleck.startColor = tint;
            grain.fleck.startSize = Range(.005f, sand ? .012f : .01f) * (sticker ? .68f : 1);
            grain.fleck.startLifetime = grain.fleck.remainingLifetime = 1;
            grain.fleck.rotation = Range(0, 360);
            return grain;
        }

        void Scatter(Grain grain, float impulse)
        {
            ref var free = ref loose[nextLoose];
            nextLoose = (nextLoose + 1) % LooseCapacity;
            if (free.remaining <= 0) looseCount++;
            free = new LooseGrain
            {
                grain = grain,
                remaining = Range(5, 9),
                velocity = normal * Range(.09f, .24f) + direction * (impulse * Range(.6f, 1.1f))
                    + edge * (grain.strand * (.08f + impulse * .42f))
            };
            // Keep the contact in patch space so lifting a dusty cover also
            // lifts the grains. Outside the panel they fall onto the bench.
            if (patch && normal.y > .6f && patch.ContainsSurfacePoint(grain.fleck.position))
            {
                free.support = patch;
                free.localPoint = patch.transform.InverseTransformPoint(grain.fleck.position);
                free.landed = true;
                free.remaining = Range(1.7f, 3.4f);
            }
        }

        public void Tick(float dt)
        {
            if (!grains || dt <= 0 || ridgeCount + looseCount == 0) return;
            int count = 0;
            for (int i = 0; i < ridgeCount; i++) visible[count++] = ridge[i].fleck;
            float top = mat ? mat.bounds.max.y : table ? table.bounds.max.y : float.NegativeInfinity;
            for (int i = 0; i < loose.Length; ++i)
            {
                ref var free = ref loose[i];
                if (free.remaining <= 0) continue;
                free.remaining -= dt;
                ref var p = ref free.grain.fleck;
                if (free.support)
                {
                    if (free.support.isActiveAndEnabled)
                        p.position = free.support.transform.TransformPoint(free.localPoint);
                    else free.remaining = 0;
                }
                else if (!free.landed)
                {
                    p.position += (free.velocity + Physics.gravity * (.5f * dt)) * dt;
                    free.velocity += Physics.gravity * dt;
                    p.rotation += free.grain.strand * dt * 360;
                    float radius = p.startSize * .3f;
                    if (p.position.y <= top + radius)
                    {
                        var ray = new Ray(new Vector3(p.position.x, top + .05f, p.position.z), Vector3.down);
                        if (mat && mat.Raycast(ray, out var hit, .15f) || table && table.Raycast(ray, out hit, .15f))
                        {
                            p.position = hit.point + hit.normal * radius;
                            free.landed = true;
                        }
                        else free.remaining = 0;
                    }
                }
                if (free.remaining <= 0)
                {
                    free = default;
                    looseCount--;
                    continue;
                }
                var tint = p.startColor;
                tint.a = (byte)(255 * Mathf.SmoothStep(0, 1, free.remaining / 2));
                p.startColor = tint;
                visible[count++] = p;
            }
            grains.SetParticles(visible, count);
        }

        void EmitAir(ParticleSystem dust, Vector3 center, Vector3 travel, float width, int count, bool sand, bool sticker)
        {
            for (int i = 0; i < count; ++i)
            {
                bool veil = random.NextDouble() < (sand ? .17f : .27f);
                float strand = Range(-1f, 1f);
                var point = center - travel * ((i + Range(0, 1)) / count) + edge * (.93f * width * strand);
                // Fine dust rises behind the moving edge. Dense grains initially
                // follow the tips and quickly return to the surface under gravity.
                bool flick = !veil && random.NextDouble() < .48;
                float lift = (veil ? Range(.34f, .56f) : Range(.23f, .42f)) * (.62f + speed * .45f);
                float kick = veil ? Range(-.07f, .13f) : flick ? Range(1.38f, 2.12f) : Range(.05f, .38f);
                float size = veil ? Range(.076f, .128f) : Range(.004f, sand ? .012f : .009f);
                Color tint = veil
                    ? Color.Lerp(new Color(.32f, .22f, .15f, .44f), new Color(.67f, .53f, .38f, .34f), Range(0, 1))
                    : random.NextDouble() < .69 ? new Color(.28f, .17f, .11f, .93f) : new Color(.96f, .81f, .55f, .91f);
                dust.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * .016f + direction * (veil ? -.005f : .005f),
                    velocity = normal * lift + direction * Mathf.Min(speed * kick, .92f)
                        + edge * (strand * (veil ? .13f : .28f) * (.4f + speed)),
                    startLifetime = veil ? Range(.42f, .58f) : Range(.22f, .41f),
                    startSize = sticker ? size * .72f : size,
                    rotation = Range(0f, 360f),
                    angularVelocity = Range(-120f, 120f),
                    startColor = tint
                }, 1);
            }
        }
    }
}
