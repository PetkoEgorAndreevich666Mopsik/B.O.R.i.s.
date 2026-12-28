using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        // One local box for the existing URP/Lit finishes. The probe follows
        // the circuits, not the camera. Turning a tool moves its own highlight.
        const int ReflectionSize = 64;
        Cubemap workshopReflection;
        Vector3[] reflectionWeights;
        Color[][] reflectionRows;
        Color reflectedWindow, reflectedCeiling, reflectedPendant;

        void UpdateMetalReflections(CoastalWeather.WindowLight window, float main, float pendant,
            bool inspecting, float flash)
        {
            bool first = !workshopReflection;
            if (first) BuildWorkshopReflection();

            // Linear radiances. Avoid a moving flash on the screwdriver tip or
            // an amber cast on a diagnostic colour under the inspection camera.
            Color glassLight = Color.Lerp(window.skyTint.linear, new Color(1,.474f,.205f), window.amber);
            glassLight *= .67f*window.diffuse + .27f*window.amber + .027f*window.night*window.aperture;
            if (inspecting) glassLight = Color.Lerp(glassLight, Color.white*glassLight.grayscale, .74f)*.36f;
            else glassLight += new Color(.18f,.24f,.32f)*flash;
            Color ceilingLight = main*(inspecting ? new Color(.49f,.46f,.41f) : new Color(1.6f,1.34f,1.04f));
            Color pendantLight = pendant*(inspecting ? new Color(.44f,.41f,.37f) : new Color(1.14f,.724f,.384f));
            // Keep the atlas unchanged between meaningful lighting changes.
            // Crossing zero always updates, even at the end of curtain travel.
            Color delta = glassLight-reflectedWindow;
            if (!first && reflectedCeiling == ceilingLight && reflectedPendant == pendantLight &&
                (glassLight.maxColorComponent == 0) == (reflectedWindow.maxColorComponent == 0) &&
                Mathf.Max(Mathf.Abs(delta.r),Mathf.Max(Mathf.Abs(delta.g),Mathf.Abs(delta.b))) < .013f) return;

            reflectedWindow = glassLight;
            reflectedCeiling = ceilingLight;
            reflectedPendant = pendantLight;
            int offset = 0;
            for (int mip = 0; mip < reflectionRows.Length; mip++)
            {
                Color[] pixels = reflectionRows[mip];
                for (int face = 0; face < 6; face++)
                {
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        Vector3 w = reflectionWeights[offset++];
                        pixels[i] = new Color(
                            glassLight.r*w.x + ceilingLight.r*w.y + pendantLight.r*w.z,
                            glassLight.g*w.x + ceilingLight.g*w.y + pendantLight.g*w.z,
                            glassLight.b*w.x + ceilingLight.b*w.y + pendantLight.b*w.z);
                    }
                    workshopReflection.SetPixels(pixels, (CubemapFace)face, mip);
                }
            }
            workshopReflection.Apply(false, false);
        }

        void BuildWorkshopReflection()
        {
            workshopReflection = new Cubemap(ReflectionSize, TextureFormat.RGBAHalf, true)
            {
                name = "C-07 • витрина и светильники",
                filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
            };
            owned.Add(workshopReflection);
            reflectionRows = new Color[workshopReflection.mipmapCount][];
            reflectionWeights = new Vector3[6*(4*ReflectionSize*ReflectionSize-1)/3];
            int offset = 0;
            for (int mip = 0; mip < reflectionRows.Length; mip++)
            {
                int n = ReflectionSize >> mip;
                reflectionRows[mip] = new Color[n*n];
                for (int face = 0; face < 6; face++)
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x+.5f)*2/n-1, v = (y+.5f)*2/n-1;
                    Vector3 ray = ((CubemapFace)face) switch
                    {
                        CubemapFace.PositiveX => new(1,-v,-u),
                        CubemapFace.NegativeX => new(-1,-v,u),
                        CubemapFace.PositiveY => new(u,1,v),
                        CubemapFace.NegativeY => new(u,-1,-v),
                        CubemapFace.PositiveZ => new(u,-v,1),
                        _ => new(-u,-v,-1)
                    };
                    reflectionWeights[offset++] = ReflectionSources(ray.normalized, 1.12f/n);
                }
            }
            // Extend the blend region just behind the six interior surfaces.
            var probe = Node("C-07 • отражения мастерской", new(.7f,2,-1.8f)).gameObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.intensity = 1.35f;
            probe.resolution = ReflectionSize;
            probe.size = new(12.28f,4.28f,9.88f);
            probe.blendDistance = .14f;
            probe.boxProjection = true;
            probe.customBakedTexture = workshopReflection;
        }

        // Integrate rectangular emitters over the widening footprint of each
        // mip. A brushed fitting gets a broader, dimmer strip than bare nickel.
        static Vector3 ReflectionSources(Vector3 ray, float spread)
        {
            static float Band(float x, float half, float radius) =>
                Mathf.Clamp01(Mathf.Min(2*half, half+radius-Mathf.Abs(x))/(2*radius));

            float pane = 0, strips = 0, globe = 0;
            if (ray.z > .15f)
            {
                float t = 4.8f/ray.z;
                float x = .7f + t*ray.x, y = 2 + t*ray.y;
                float r = t*spread;
                float bar = Mathf.Min(Mathf.Abs(x+1.15f),Mathf.Abs(x-1.39f));
                bar = Mathf.Min(bar,Mathf.Min(Mathf.Abs(x-2.85f),Mathf.Abs(x-5.25f)));
                pane = Band(x-1.1f,4.81f,r)*Band(y-2,1.77f,r)*(1-Band(bar,.046f,r));
                pane *= (.46f+.48f*Mathf.InverseLerp(1.37f,2,y)+.24f*Band(y-1.63f,.1f,r));
            }
            if (ray.y > .1f)
            {
                float t = 1.54f/ray.y;
                float dx = Mathf.Abs(t*ray.x-.4f)-3.16f;
                float dz = Mathf.Abs(t*ray.z+.915f)-1.545f;
                strips = Band(dx,.1f,t*spread)*Band(dz,.51f,t*spread);
                // Soft returns from the lit ceiling around the four housings.
                // Hold their energy at grazing angles on curved steel.
                strips += .16f*Band(dx,.27f,t*spread)*Band(dz,.8f,t*spread);
                float drop = .818f/ray.y;
                float reach = new Vector2(drop*ray.x-.015f,drop*ray.z+.261f).magnitude;
                globe = Band(reach,.16f,drop*spread)*Band(0,.16f,drop*spread);
            }
            return new Vector3(pane,strips,globe);
        }
    }
}
