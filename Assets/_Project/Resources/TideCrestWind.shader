Shader "BORis/Wind over breaking crests"
{
    Properties
    {
        [HideInInspector] _WakeTime("Seconds after arrival",Float)=999
        _WaterLevel ("Mean water level", Float) = -1
        _Breaker ("Foam and droplets", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-58" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _BorisSky, _BorisAir, _BorisRain, _BorisSquall;
            #include "SeaWaves.hlsl"
            TEXTURE2D(_Breaker);
            SAMPLER(sampler_Breaker);
            CBUFFER_START(UnityPerMaterial)
                float _WaterLevel, _WakeTime;
            CBUFFER_END
            struct Wind
            {
                float4 clip : SV_POSITION;
                float4 edge : TEXCOORD0;
                float3 sampleAt : TEXCOORD1;
            };

            // Airborne spindrift. Each wisp is released at a distinct time
            // from a compressing crest, then falls back into the depth buffer.
            Wind Vert(float3 pos : POSITION, float2 uv : TEXCOORD0, float4 seed : TEXCOORD1)
            {
                Wind o;
                float life=.48+.46*seed.z;
                float f=frac(_Time.y/life+seed.w);
                float age=life*f;
                float2 site=pos.xz;
                float release=_Time.y-age;
                WaveField sea=Ocean(site,release,_WakeTime-age);
                float impulse=smoothstep(.163,.53,sea.compression)*
                              smoothstep(.07,.83,sea.height)*smoothstep(-.86,.61,sea.speed);
                // A gust strips the advancing shoulder first. Sample it at
                // release so the loose spray cannot climb the next wave.
                float gale=saturate(_BorisRain.y);
                float gust=sin(site.x*1.52+site.y*.214+release*1.7);
                float sweep=sin(dot(site,float2(-.37,.18))+release*2.5);
                float strip=gale*smoothstep(.16,.84,_BorisSquall.w)*(.79+.21*sweep);
                float lip=smoothstep(.154,.422,sea.compression)*smoothstep(.065,.525,sea.height);
                impulse=lerp(impulse,max(impulse,lip*smoothstep(-.55,.47,sea.incident)),strip);
                float opacity=impulse*smoothstep(.51,.974,_BorisSky.z);
                float fade=smoothstep(0,.14,f)*(1-smoothstep(.21,1,f));
                // Carry spindrift downwind with the same gust that bends the rain.
                float drift=lerp(3.82,.65*_BorisRain.z,gale);
                float width=.58+seed.x*.67+age*(1.24+.76*strip);
                float height=.14+age*(.36+.46*seed.y+.29*gale*_BorisSquall.w+.28*strip);
                float3 w=float3(site.x,_WaterLevel+sea.height,site.y);
                w.xz+=sea.drift;
                w.x+=age*(.67+age*drift+gust*.42+.54*strip);
                w.y+=age*(.98+seed.y*.98+.21*gust-2.52*age+.52*strip);
                w.z+=age*(-4.17-.35*sea.speed);
                // Keep some projected width at an oblique view along the
                // glass. Only the parcel's footprint turns, not its path.
                float2 eye=w.xz-_WorldSpaceCameraPos.xz;
                float2 lateral=float2(eye.y,-eye.x)*rsqrt(max(.001,dot(eye,eye)));
                w.xz+=width*uv.x*lerp(float2(1,.26),lateral,gale*.6*lateral.y*lateral.y);
                w.x+=(.72+.55*gale+.47*strip)*height*uv.y;
                w.y+=height*uv.y;
                o.clip=TransformWorldToHClip(opacity*fade<=0 ? pos : w);
                o.edge=float4(uv,opacity*fade*(1-smoothstep(51,98,pos.z)),f);
                o.sampleAt=float3(seed.xy+uv*float2(.24,.11)+float2(-.082,-.018)*f,strip);
                return o;
            }
            half4 Frag(Wind i) : SV_Target
            {
                float2 q=i.edge.xy;
                float strip=i.sampleAt.z;
                float4 veil=SAMPLE_TEXTURE2D(_Breaker,sampler_Breaker,i.sampleAt.xy);
                float torn=smoothstep(.24,.82,.53*veil.x+.47*veil.y);
                // Long, fraying filaments shear away from the denser root.
                // Both scales use the wave foam's mip-filtered texture.
                float2 threadUV=i.sampleAt.xy*float2(1.43,3.94)+.084*(veil.ba-.5);
                threadUV.x-=.092*i.edge.w;
                float2 threads=SAMPLE_TEXTURE2D(_Breaker,sampler_Breaker,threadUV).rg;
                float lace=smoothstep(.285,.694,.36*veil.r+.46*threads.r+.18*threads.g);
                q.y+=.37*strip*(veil.b-.5)*(1-q.y*q.y);
                float shape=saturate(1-dot(q,q));
                float density=lerp(.106+.48*torn,.045+.23*torn+.36*lace,strip);
                float alpha=shape*shape*i.edge.z*density*(1+.34*_BorisRain.y);
                float3 radiance=float3(.32,.464,.54)*(1-.92*_BorisSky.y)+_BorisAir.w*float3(.21,.32,.51);
                return half4(radiance,saturate(alpha));
            }
            ENDHLSL
        }
    }
}
