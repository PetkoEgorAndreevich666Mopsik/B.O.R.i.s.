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
            float4 _BorisSky, _BorisAir;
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
                WaveField sea=Ocean(site,_Time.y-age,_WakeTime-age);
                float impulse=smoothstep(.163,.53,sea.compression)*
                              smoothstep(.07,.83,sea.height)*smoothstep(-.86,.61,sea.speed);
                float opacity=impulse*smoothstep(.51,.974,_BorisSky.z);
                float fade=smoothstep(0,.14,f)*(1-smoothstep(.21,1,f));
                float gust=sin(site.x*1.52+site.y*.214+(_Time.y-age)*1.7);
                float width=(.58+seed.x*.67+age*1.24);
                float height=.14+age*(.36+.46*seed.y);
                float3 w=float3(site.x,_WaterLevel+sea.height,site.y);
                w.xz+=sea.drift;
                w.x+=age*(.67+age*3.82+gust*.42)+width*uv.x+.72*height*uv.y;
                w.y+=age*(.98+seed.y*.98+.21*gust-2.52*age)+uv.y*height;
                w.z+=age*(-4.17-.35*sea.speed)+.26*width*uv.x;
                o.clip=TransformWorldToHClip(w);
                o.edge=float4(uv,opacity*fade*(1-smoothstep(51,98,pos.z)),f);
                o.sampleAt=float3(seed.xy+uv*float2(.24,.11)+float2(-.082,-.018)*f,age);
                return o;
            }
            half4 Frag(Wind i) : SV_Target
            {
                float2 q=i.edge.xy;
                float2 veil=SAMPLE_TEXTURE2D(_Breaker,sampler_Breaker,i.sampleAt.xy).rg;
                float torn=smoothstep(.24,.82,.53*veil.x+.47*veil.y);
                float shape=saturate(1-dot(q,q));
                float alpha=shape*shape*i.edge.z*(.106+.48*torn);
                float3 radiance=float3(.32,.464,.54)*(1-.92*_BorisSky.y)+_BorisAir.w*.25;
                return half4(radiance,alpha);
            }
            ENDHLSL
        }
    }
}
