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
            #include "../../Art/MarineAir.hlsl"

            struct Varyings
            {
                float4 clip : SV_POSITION;
                centroid float3 local : TEXCOORD0;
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
                float3 d = SafeNormalize(eye - i.local);
                float2 radius = i.local.xy * rsqrt(max(.01,dot(i.local.xy,i.local.xy)));
                float3 n = SafeNormalize(float3(radius, -.05676));
                float chord = saturate(dot(n, d) * rsqrt(max(.075, dot(d.xy, d.xy))));
                float fog = _BorisCoast.z;
                // A clear night leaves the optic and its rippling reflection
                // dominant. Suspended droplets reveal more of the fan.
                float moisture = saturate(fog+.49*_BorisSky.z+.34*_BorisWinter.x);
                float scatter = .031 + .29*moisture;
                float loss = .038 + .038*fog;
                float falloff = (1-smoothstep(9,69,i.local.z)) / (1+i.local.z*loss);
                float3 pointWS=TransformObjectToWorld(i.local);
                float dist=length(eye-i.local);
                float attenuation = exp2(-dist*.004*_BorisWinter.x)
                    * exp(-.5*BankDepth(_WorldSpaceCameraPos,pointWS,dist));
                float core = chord*chord;
                float forward = .77+.63*saturate(d.z);
                float3 hue = lerp(float3(1,.642,.271),float3(1,.78,.51),moisture);
                return half4(hue * (_Lamp * scatter * core * (.44+.56*core*core)
                    * falloff * attenuation * forward), 0);
            }
            ENDHLSL
        }
    }
}
