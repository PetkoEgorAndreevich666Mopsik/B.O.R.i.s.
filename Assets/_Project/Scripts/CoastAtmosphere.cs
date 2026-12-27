using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BORis
{
    // All controls live on the coastal scene. No project-wide renderer setting
    // or profile asset is mutated, including when this is the title backdrop.
    internal sealed class CoastAtmosphere : MonoBehaviour
    {
        VolumeProfile profile;
        Light sweep;
        float wet, pulse;
        internal float Wetness => wet;
        internal void RestoreWetness(float value) => wet=Mathf.Clamp01(value);
        bool previousFog;
        Color previousColor;
        float previousDensity;
        FogMode previousMode;
        ColorAdjustments tone;

        void Awake()
        {
            previousFog=RenderSettings.fog;
            previousColor=RenderSettings.fogColor;
            previousMode=RenderSettings.fogMode;
            previousDensity=RenderSettings.fogDensity;
            var v=gameObject.AddComponent<Volume>();
            v.isGlobal=true;
            v.priority=8;
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            v.sharedProfile=profile;
            var bloom=profile.Add<Bloom>();
            bloom.threshold.Override(1.06f);
            bloom.intensity.Override(.146f);
            bloom.scatter.Override(.48f);
            var mapping=profile.Add<Tonemapping>();
            mapping.mode.Override(TonemappingMode.Neutral);
            var edge=profile.Add<Vignette>();
            edge.intensity.Override(.103f);
            edge.smoothness.Override(.53f);
            tone=profile.Add<ColorAdjustments>();
            tone.contrast.Override(6);
            var go=new GameObject("C-07 • отблеск на стене");
            go.transform.SetParent(transform,false);
            sweep=go.AddComponent<Light>();
            sweep.type=LightType.Spot;
            sweep.color=new Color(1,.84f,.55f);
            sweep.range=8;
            sweep.innerSpotAngle=7;
            sweep.spotAngle=26;
            sweep.enabled=false;
        }

        internal void Apply(CoastSky sky,float storm,float fog,float snow,float beam,ParticleSystem rain,float aperture)
        {
            float shower=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.405f,.92f,storm));
            wet=Mathf.MoveTowards(wet,shower,Time.deltaTime*(shower>wet ? .11f : .011f));
            float flurry=shower*snow;
            float gale=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.844f,.997f,storm));
            var emission=rain.emission;
            emission.rateOverTime=Mathf.Lerp(2110*shower+960*gale,210,snow);
            var main=rain.main;
            // Leave room for a full lifetime of rain in the strongest gusts.
            if(main.maxParticles<3400)main.maxParticles=3400;
            main.startSize=Mathf.Lerp(.0067f-.0017f*gale,.039f,snow);
            main.startLifetime=Mathf.Lerp(1.06f,5.11f,snow);
            main.startColor=Color.Lerp(new Color(.66f,.78f,.89f,.215f-.056f*gale),new Color(.9f,.95f,1,.76f),snow);
            var velocity=rain.velocityOverLifetime;
            float gust=1.73f+.34f*Mathf.Sin(Time.time*1.16f)+.24f*Mathf.Sin(Time.time*.78f);
            velocity.x=Mathf.Lerp(1.13f+1.51f*storm+gust*gale,.71f+.4f*Mathf.Sin(Time.time),snow);
            velocity.y=Mathf.Lerp(-10.25f,-2.12f,snow);
            var renderer=rain.GetComponent<ParticleSystemRenderer>();
            renderer.velocityScale=Mathf.Lerp(.012f+.0025f*gale,.0005f,snow);
            // Soft, distant sheet lightning with enough time between strokes.
            float clock=Time.time%57.6f;
            pulse=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.91f,1,storm))*Mathf.Exp(-4.3f*Mathf.Abs(clock-21.5f));
            Shader.SetGlobalVector("_BorisAir",new Vector4(wet,flurry,sky.Sidereal,pulse));
            RenderSettings.fog=fog>.005f || storm>.25f;
            RenderSettings.fogMode=FogMode.Exponential;
            RenderSettings.fogColor=Color.Lerp(new Color(.61f,.66f,.69f),new Color(.078f,.106f,.164f),sky.Night);
            RenderSettings.fogDensity=.00055f*storm+.026f*fog;
            tone.postExposure.Override(-.025f+.13f*sky.Night+.26f*pulse);
            sweep.enabled=beam*aperture>.008f;
            if(sweep.enabled)
            {
                sweep.intensity=beam*aperture*3.6f;
                sweep.transform.position=new Vector3(-2.56f,2.58f,2.71f);
                sweep.transform.rotation=Quaternion.LookRotation(new Vector3(-.67f,-.08f,-.34f-.64f*beam));
            }
        }
        void OnDestroy()
        {
            if(!profile)return;
            foreach(var component in profile.components)Destroy(component);
            Destroy(profile);
        }
        void OnDisable()
        {
            RenderSettings.fog=previousFog;
            RenderSettings.fogMode=previousMode;
            RenderSettings.fogColor=previousColor;
            RenderSettings.fogDensity=previousDensity;
        }
    }
}
