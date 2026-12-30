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
        Light glints, western, desk, sill;
        Texture2D caustic, mullions, threshold;
        float wet, pulse;
        CoastRain rainfall;
        CoastSnow snowfall;
        bool gpuPrecipitation;
        internal float Wetness => wet;
        internal void RestoreWetness(float value)
        {
            wet=Mathf.Clamp01(value);
            rainfall?.ResetFront();
        }
        bool previousFog;
        Color previousColor;
        float previousDensity, previousStart, previousEnd;
        internal float Flash => pulse;
        FogMode previousMode;
        ColorAdjustments tone;

        void Awake()
        {
            var front=transform.Find("Ocean frontage");
            rainfall=new CoastRain(front);
            snowfall=new CoastSnow(front);
            gpuPrecipitation=rainfall.Supported && snowfall.Supported;
            if(gpuPrecipitation)
            {
                // The CPU emitter is a fallback. Leave it dormant instead of
                // rebuilding its modules for every sample of wind and rain.
                var fallback=front.Find("Rain").GetComponent<ParticleSystem>();
                var emission=fallback.emission;
                emission.rateOverTime=0;
                fallback.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            previousFog=RenderSettings.fog;
            previousColor=RenderSettings.fogColor;
            previousMode=RenderSettings.fogMode;
            previousDensity=RenderSettings.fogDensity;
            previousStart=RenderSettings.fogStartDistance;
            previousEnd=RenderSettings.fogEndDistance;
            var v=gameObject.AddComponent<Volume>();
            v.isGlobal=true;
            v.priority=8;
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            v.sharedProfile=profile;
            var bloom=profile.Add<Bloom>();
            bloom.threshold.Override(1.06f);
            bloom.intensity.Override(.146f);
            bloom.scatter.Override(.48f);
            // Keep isolated HDR outliers out of the entire bloom pyramid.
            // The lamp cores, beacon and lightning remain below this ceiling.
            bloom.clamp.Override(32f);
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
            caustic=ProjectorMask(true);
            mullions=ProjectorMask(false);
            glints=Projector("C-07 • рябь на потолке",new(.48f,.48f,3.02f),7.2f,98,39,caustic);
            western=Projector("C-07 • свет через переплёт",new(.71f,4.22f,12.4f),24,41,29,mullions);
            // A single soft rectangular return, projected onto the aisle.
            // Its footprint ends before the service mat and the balcony sill.
            threshold=ThresholdMask();
            sill=Projector("C-07 • свет у порога",new(1.1f,5.5f,1.54f),9.4f,90,78,threshold);
            sill.transform.rotation=Quaternion.Euler(90,0,0);
            // Warm secondary bounce towards the front rail and drawer pulls.
            // A second downward cone would erase the pendant contact shadows.
            desk=Projector("C-07 • тёплый отблеск на дереве",new(.715f,1.89f,-3.31f),2.97f,118,55,null);
            desk.transform.rotation=Quaternion.LookRotation(new Vector3(.013f,-1,.854f));
            desk.color=new Color(1,.661f,.365f);
            gameObject.AddComponent<CoastReflection>();
        }

        Light Projector(string label,Vector3 at,float range,float angle,float core,Texture2D mask)
        {
            var lamp=new GameObject(label).AddComponent<Light>();
            lamp.transform.SetParent(transform,false);
            lamp.transform.position=at;
            lamp.enabled=false;
            lamp.type=LightType.Spot;
            lamp.shadows=LightShadows.None;
            lamp.range=range;
            lamp.spotAngle=angle;
            lamp.innerSpotAngle=core;
            lamp.cookie=mask;
            return lamp;
        }

        static Texture2D ThresholdMask()
        {
            // The 90 degree projection spans 11 m at floor height. Integrate
            // the broad penumbra of each jamb in the glancing floor return.
            const int size=128;
            var map=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
            {
                name="C-07 • отражение витрины",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
            };
            var data=new Color32[size*size];
            for(int j=0;j<size;j++)
            for(int i=0;i<size;i++)
            {
                float x=((i+.5f)/size-.5f)*11;
                float z=((j+.5f)/size-.5f)*11;
                float lateral=Mathf.SmoothStep(1,0,Mathf.InverseLerp(3.25f,5.03f,Mathf.Abs(x)));
                float band=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.18f,1.61f,Mathf.Abs(z)));
                float frame=Mathf.Min(Mathf.Abs(x-.29f),Mathf.Min(Mathf.Abs(x+2.25f),Mathf.Abs(x-1.75f)));
                float shade=Mathf.SmoothStep(.63f,1,Mathf.InverseLerp(.012f,.29f,frame));
                byte sample=(byte)Mathf.RoundToInt(255*lateral*band*shade);
                data[j*size+i]=new Color32(sample,sample,sample,255);
            }
            map.SetPixels32(data);
            map.Apply(true,true);
            return map;
        }

        // Bake once. Soft penumbras and broad folds survive minification in the
        // light atlas. Motion comes from steering the reflected cone, no uploads.
        static Texture2D ProjectorMask(bool water)
        {
            const int n=192;
            var map=new Texture2D(n,n,TextureFormat.RGBA32,true,true)
            {
                name=water ? "Ripple focus" : "C-07 glass divisions",
                wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
            };
            var data=new Color32[n*n];
            for(int j=0;j<n;j++)
            for(int i=0;i<n;i++)
            {
                float x=(i+.5f)/n-.5f, y=(j+.5f)/n-.5f;
                float shade;
                if(water)
                {
                    float a=y*27+1.63f*Mathf.Sin(11*x+8*y)+.6f*Mathf.Sin(19*x-9*y);
                    float b=16*x-11*y+1.2f*Mathf.Cos(15*y+8*x);
                    float fold=Mathf.Sin(a)+.56f*Mathf.Cos(b);
                    shade=.036f+.93f/(1+39*fold*fold);
                }
                else
                {
                    // Penumbra in the beam projected at desk height.
                    float edge=Mathf.Min(Mathf.Abs(x+.104f),Mathf.Abs(x-.296f));
                    edge=Mathf.Min(edge,Mathf.Abs(x-.086f));
                    shade=.047f+.953f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.004f,.014f,edge));
                }
                byte value=(byte)Mathf.RoundToInt(shade*255);
                data[j*n+i]=new Color32(value,value,value,255);
            }
            map.SetPixels32(data);
            map.Apply(true,true);
            return map;
        }

        internal void GlassLight(CoastSky sky,CoastalWeather.WindowLight window,float main,bool pendant,bool inspecting)
        {
            float t=Time.time;
            // The longer throw keeps the three mullion shadows nearly parallel.
            // Move the light source with the sun so the beam enters the glazing.
            float angle=-sky.Sun.x*.89f;
            float depression=.158f+.38f*Mathf.Clamp01(sky.Sun.y);
            western.transform.position=new Vector3(.71f-9.4f*angle,2.17f+9.4f*depression,12.4f);
            western.transform.rotation=Quaternion.LookRotation(new Vector3(angle,-depression,-1));
            western.color=new Color(1,.589f,.315f);
            glints.transform.rotation=Quaternion.LookRotation(new Vector3(
                -.37f+.053f*Mathf.Sin(.72f*t),.93f+.043f*Mathf.Sin(1.13f*t),-1),
                new Vector3(.046f*Mathf.Sin(.58f*t),1,0));
            glints.color=Color.Lerp(window.skyTint,new Color(1,.588f,.278f),window.amber);
            Set(glints,window.direct*(1-sky.Night)*(2.6f*sky.Day+4.25f*window.amber));
            Set(western,inspecting ? 0 : 570f*window.amber);
            sill.color=Color.Lerp(window.skyTint,new Color(1,.489f,.174f),Mathf.Clamp01(1.6f*window.amber));
            float sillSky=window.diffuse*(1-window.amber);
            Set(sill,16.5f*sillSky+45f*window.amber+window.aperture*(1.1f*window.night+29*Flash));
            Set(desk,pendant && !inspecting ? .86f-.61f*window.diffuse : 0);
            Shader.SetGlobalVector("_BorisRoom",new Vector4(main,pendant ? 1 : 0,window.aperture,window.amber));

            static void Set(Light lamp,float intensity)
            {
                bool on=intensity>.008f;
                if(lamp.enabled!=on) lamp.enabled=on;
                if(on) lamp.intensity=intensity;
            }
        }

        void ApplyFallback(ParticleSystem rain,float storm,float shower,float snow)
        {
            float gale=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.844f,.997f,storm));
            var emission=rain.emission;
            // Use the legacy emitter only if a GPU pass is unavailable.
            emission.rateOverTime=Mathf.Lerp(rainfall.Supported?0:2110*shower+960*gale,snowfall.Supported?0:210,snow);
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
        }

        internal void Apply(CoastSky sky,float storm,float fog,float snow,float snowpack,float thaw,float beam,ParticleSystem rain,float aperture,float dt)
        {
            float shower=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.405f,.92f,storm));
            float water=Mathf.Max(shower*(1-.68f*snow),Mathf.Max(thaw*.75f,.18f*snow));
            wet=Mathf.MoveTowards(wet,water,dt*(water>wet ? .11f : .011f));
            snowfall.Apply(snow);
            if(!gpuPrecipitation) ApplyFallback(rain,storm,shower,snow);
            pulse=rainfall.Apply(storm,snow,wet,fog,dt);
            Shader.SetGlobalVector("_BorisAir",new Vector4(wet,snowpack,sky.Sidereal,pulse));
            // Coastal shaders already integrate marine haze in world space.
            // Keep URP's fallback mist off the walls inside the 12 x 9.6 m shop.
            RenderSettings.fog=fog>.005f || storm>.25f;
            RenderSettings.fogMode=FogMode.Linear;
            RenderSettings.fogColor=Color.Lerp(new Color(.61f,.66f,.69f),new Color(.078f,.106f,.164f),sky.Night);
            RenderSettings.fogStartDistance=16;
            RenderSettings.fogEndDistance=16+1/Mathf.Max(.0001f,.00055f*storm+.014f*fog);
            tone.postExposure.Override(-.025f+.13f*sky.Night);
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
            snowfall?.Dispose();
            rainfall?.Dispose();
            if(caustic)Destroy(caustic);
            if(threshold)Destroy(threshold);
            if(mullions)Destroy(mullions);
            if(!profile)return;
            foreach(var component in profile.components)Destroy(component);
            Destroy(profile);
        }
        void OnDisable()
        {
            snowfall?.Apply(0);
            rainfall?.Hide();
            if(sweep)sweep.enabled=false;
            if(glints)glints.enabled=false;
            if(western)western.enabled=false;
            if(sill)sill.enabled=false;
            if(desk)desk.enabled=false;
            RenderSettings.fog=previousFog;
            RenderSettings.fogMode=previousMode;
            RenderSettings.fogColor=previousColor;
            RenderSettings.fogDensity=previousDensity;
            RenderSettings.fogStartDistance=previousStart;
            RenderSettings.fogEndDistance=previousEnd;
        }
    }
}
