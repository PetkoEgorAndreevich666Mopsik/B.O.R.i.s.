using UnityEngine;

namespace BORis
{
    // One shared sample per weather update. A passing shower, a break in
    // the cloud deck and a film of ice crystals move on different clocks.
    // The same saved coast and hour give the same event, including on pause.
    internal static class CoastOptics
    {
        static readonly int Light=Shader.PropertyToID("_BorisOptics");
        static readonly int Water=Shader.PropertyToID("_BorisOffshore");
        static float Fade(float a,float b,float value) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,value));

        public static void Apply(int day,float hour,CoastSky sky,float storm,float fog,float snow,float bank)
        {
            float seed=(day%4096)*.618034f;
            float Phase(float rate,float shift=0) => Mathf.Repeat(hour*rate+seed+shift,1)-.5f;
            float clear=Fade(.64f,.06f,fog)*Fade(.28f,0,snow);
            float clouds=Fade(.06f,.19f,storm)*Fade(.68f,.39f,storm);
            float cell=Phase(.27f,.36f);
            float shower=clouds*Fade(.21f,.345f,storm)*Fade(.18f,.075f,Mathf.Abs(cell));
            float lightRain=Fade(.01f,.23f,bank)*Fade(.68f,.33f,storm);
            float rain=clear*Mathf.Max(shower,lightRain);
            float bearing=.39f+.14f*Mathf.Sin(seed*3+hour*.87f);
            float morning=Fade(.04f,.22f,-sky.Sun.z)*Fade(.025f,.15f,sky.Sun.y)*Fade(.69f,.50f,sky.Sun.y);
            float bow=rain*morning*Fade(.58f,.38f,storm);
            float second=bow*Fade(.136f,.064f,Mathf.Abs(Phase(.083f)));
            float ice=clear*Fade(.08f,.19f,storm)*Fade(.33f,.22f,storm)
                *Fade(.155f,.05f,Mathf.Abs(Phase(.176f)))*(1-rain);
            float solar=Fade(.13f,.33f,sky.Sun.y)*Fade(0,.35f,sky.Sun.z);
            float lunar=sky.Night*Fade(.1f,.3f,sky.Moon.y)*Fade(.45f,.86f,sky.Illumination)*Fade(0,.27f,sky.Moon.z);
            float broken=clouds*Fade(.151f,.064f,Mathf.Abs(Phase(.361f)));
            float rays=clear*Mathf.Max(lightRain,broken)*Fade(.05f,.26f,sky.Sun.z)
                *Fade(.056f,.14f,sky.Sun.y)*Fade(.68f,.41f,sky.Sun.y)*(1-ice);
            Shader.SetGlobalVector(Light,new Vector4(bow,second,ice*(solar-lunar),rays));

            // A silent sheet flash beyond the shipping lane, independent
            // of local thunder. Broad decay, one much weaker afterglow.
            // The sky clock holds at 23.98 until the player ends the
            // shift. Finish the flash before the last clock sample.
            float age=Phase(.91f,.11f)*(115/.91f);
            float Flash(float t) => Fade(-.27f,0,t)*Fade(.84f,.03f,t);
            float distant=rain*sky.Night*Fade(.27f,.35f,storm)*Fade(.67f,.45f,storm)
                *Fade(23.978f,23.953f,hour)*(Flash(age)+.36f*Flash(age-1.14f));
            // Blooms last several game hours. Darkness, not a fixed time of
            // night, determines whether disturbed water is visible.
            float warmth=Mathf.Sin((day-1)*2*Mathf.PI/365.2422f);
            float moonlight=sky.Illumination*Fade(-.04f,.27f,sky.Moon.y);
            float plankton=clear*sky.Night*Fade(.65f,.16f,moonlight)*Fade(.69f,.38f,storm)
                *Fade(-.06f,.48f,warmth)*Fade(.093f,.038f,Mathf.Abs(Phase(.026f)));
            Shader.SetGlobalVector(Water,new Vector4(bearing,rain,distant,plankton));
        }

        public static void Clear()
        {
            Shader.SetGlobalVector(Light,Vector4.zero);
            Shader.SetGlobalVector(Water,Vector4.zero);
        }
    }
}
