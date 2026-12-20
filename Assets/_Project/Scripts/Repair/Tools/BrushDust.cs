using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    // Distance along the stroke controls emission. The particle system remains
    // in world space so reversing or lifting the brush leaves the wake behind.
    internal sealed class BrushDust
    {
        static readonly List<ParticleSystemVertexStream> SweepStreams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.SizeX, ParticleSystemVertexStream.AgePercent
        };
        readonly List<ParticleSystemVertexStream> originalStreams = new();
        readonly System.Random random = new();
        ParticleSystem.MinMaxCurve originalGravity;
        public float HalfWidth { private get; set; }
        float remainder;

        public void Configure(ParticleSystem dust, bool warehouse)
        {
            var main = dust.main;
            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            if (warehouse)
            {
                originalGravity = main.gravityModifier;
                renderer.GetActiveVertexStreams(originalStreams);
            }
            main.gravityModifier = warehouse ? new ParticleSystem.MinMaxCurve(.17f) : originalGravity;
            renderer.SetActiveVertexStreams(warehouse ? SweepStreams : originalStreams);
        }

        public void Reset() => remainder = 0;

        float Range(float min, float max) => Mathf.LerpUnclamped(min, max, (float)random.NextDouble());

        public void Sweep(ParticleSystem dust, Vector3 from, Vector3 to, Vector3 normal, Vector3 edge,
            WarehouseDust.Surface surface)
        {
            var travel = to - from;
            float length = travel.magnitude;
            if (length < 1e-6f) return;
            bool sand = surface == WarehouseDust.Surface.Shelf || surface == WarehouseDust.Surface.Plinth;
            bool sticker = surface == WarehouseDust.Surface.Sticker;
            float spacing = sticker ? .0037f : .002f;
            remainder += length;
            int count = Mathf.FloorToInt(remainder / spacing);
            if (count == 0) return;
            remainder -= count * spacing;
            count = Mathf.Min(count, 40);
            float speed = Mathf.Clamp(length / Mathf.Max(.0001f, Time.deltaTime), .12f, .72f);
            var direction = Vector3.ProjectOnPlane(travel, normal).normalized;
            edge = Vector3.ProjectOnPlane(edge, normal).normalized;
            for (int i = 0; i < count; ++i)
            {
                bool veil = random.NextDouble() < (sand ? .17f : .27f);
                float strand = Range(-1f, 1f);
                var point = to - travel * ((i + Range(0, 1)) / count) + edge * (.93f * HalfWidth * strand);
                // Fine dust rises behind the moving edge. Dense grains initially
                // follow the tips and quickly return to the surface under gravity.
                bool flick = !veil && random.NextDouble() < .48;
                float lift = veil ? Range(.34f, .56f) : Range(.23f, .42f);
                float kick = veil ? Range(-.07f, .13f) : flick ? Range(1.38f, 2.12f) : Range(.05f, .38f);
                float size = veil ? Range(.088f, .156f) : Range(.006f, sand ? .017f : .014f);
                Color tint = veil
                    ? Color.Lerp(new Color(.32f, .22f, .15f, .44f), new Color(.67f, .53f, .38f, .34f), Range(0, 1))
                    : random.NextDouble() < .69 ? new Color(.28f, .17f, .11f, .93f) : new Color(.96f, .81f, .55f, .91f);
                dust.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * .016f + direction * (veil ? -.005f : .005f),
                    velocity = normal * lift + direction * Mathf.Min(speed * kick, .92f)
                        + edge * (strand * (veil ? .21f : .37f)),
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
