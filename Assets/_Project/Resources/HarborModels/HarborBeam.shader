Shader "BORis/Harbour beam"
{
    Properties { [HideInInspector] _Lamp("Running", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-8" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Back
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Lamp;
            CBUFFER_END
            float4 _BorisSky, _BorisCoast;

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 local : TEXCOORD0;
            };

            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(position);
                o.local = position;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 eye = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 d = normalize(eye - i.local);
                float3 n = normalize(float3(normalize(i.local.xy), -.05676));
                float chord = saturate(dot(n, d) * rsqrt(max(.075, dot(d.xy, d.xy))));
                float fog = _BorisCoast.z;
                float scatter = .118 + .36 * fog + .109 * _BorisSky.z;
                float falloff = (1 - smoothstep(8, 69, i.local.z)) / (1 + i.local.z * .043);
                float attenuation = exp2(-length(eye-i.local) * .017 * fog);
                return half4(float3(1,.725,.39) * (_Lamp * scatter * chord * chord * falloff * attenuation), 0);
            }
            ENDHLSL
        }
    }
}
