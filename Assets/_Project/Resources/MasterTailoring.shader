Shader "BORis/Master tailoring"
{
    Properties
    {
        _BaseColor("Dye", Color) = (1,1,1,1)
        _Weave("Surface", 2D) = "white" {}
        _Packed("Normal XY, roughness, occlusion", 2D) = "gray" {}
        _Finish("Roughness, grain, metallic, repeats per metre", Vector) = (.6,0,0,1)
        _Relief("Detail strength", Range(0,1)) = 0
        [PerRendererData] _HandleOS("Handle centre and radius", Vector) = (0,0,0,0)
        [PerRendererData] _HandleAxisOS("Handle axis", Vector) = (1,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _Finish;
            float4 _HandleOS;
            float4 _HandleAxisOS;
            half _Relief;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Workwear"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Weave);  SAMPLER(sampler_Weave);
            TEXTURE2D(_Packed); SAMPLER(sampler_Packed);
            struct V
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 tangent : TEXCOORD2;
                float4 pattern : TEXCOORD3;
                half4 tint : COLOR;
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    half3 vertexLight : TEXCOORD4;
                #endif
            };

            V Vert(float3 p:POSITION, float3 n:NORMAL, float4 t:TANGENT,
                   float2 uv:TEXCOORD0, float2 patina:TEXCOORD1, half4 tint:COLOR)
            {
                V o;
                o.world = TransformObjectToWorld(p);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(n);
                o.tangent = half4(TransformObjectToWorldDir(t.xyz), t.w * GetOddNegativeScale());
                o.pattern = float4(uv * _Finish.w, patina);
                o.tint = tint;
                // Occlusion from the handle between fingers. The measured grip
                // travels with the wrist, independent of the shadow-map texel size.
                if (_HandleOS.w > 0)
                {
                    float3 d = p - _HandleOS.xyz;
                    float3 shaft = _HandleAxisOS.xyz;
                    d -= shaft * clamp(dot(d, shaft), -.062, .062);
                    float band = 1 - smoothstep(0, .010, length(d) - _HandleOS.w);
                    o.tint.a *= 1 - .52 * band;
                }
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    o.vertexLight = VertexLighting(o.world, o.normal);
                #endif
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                half3 shape = SafeNormalize(i.normal);
                half3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                half3 tangent = SafeNormalize(i.tangent.xyz - shape * dot(i.tangent.xyz, shape));
                half3 across = cross(shape, tangent) * i.tangent.w;
                half4 detail = SAMPLE_TEXTURE2D(_Packed, sampler_Packed, i.pattern.xy);
                half2 slope = (detail.rg * 2 - 1) * _Relief * (_Finish.y > 0 ? .74h : 1.h);
                half3 N = SafeNormalize(shape * sqrt(saturate(1 - dot(slope,slope))) +
                                        slope.x * tangent + slope.y * across);

                // Preserve broad changes of dye and avoid bright, noisy pores.
                half3 tex = SAMPLE_TEXTURE2D(_Weave, sampler_Weave, i.pattern.xy).rgb;
                half grain = abs(_Finish.y);
                bool cloth = _Finish.y < 0;
                half fibre = cloth ? (tex.g - .17h) * 1.72h : (tex.r - .083h) * 6.3h;
                half scuff = saturate(i.pattern.z * (1 + fibre * 1.3h));
                half oil = saturate(i.pattern.w * (1 - fibre));
                half3 albedo = _BaseColor.rgb * i.tint.rgb * (1 + clamp(fibre,-.32h,.36h) * grain);
                albedo *= 1 + scuff * half3(.54,.68,.73);
                albedo *= 1 - oil * half3(.57,.53,.44);
                half roughness = _Finish.x + (detail.b - (cloth ? .78h : .55h)) * _Relief;
                roughness = clamp(roughness + scuff * .09h - oil * .21h, .32h, .96h);

                BRDFData brdf;
                half opacity = 1;
                InitializeBRDFData(albedo, _Finish.z, 0, 1 - roughness, opacity, brdf);
                InputData inputData = (InputData)0;
                inputData.positionWS = i.world;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.position);
                AmbientOcclusionFactor screen = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
                half ao = i.tint.a * lerp(1, detail.a, _Relief);
                half ambient = ao * screen.indirectAmbientOcclusion;

                // Cool window bounce and warm floor return. Keep the broad
                // gradient on the original form, and the grain on the light lobe.
                half zenith = saturate(shape.y * .5h + .5h);
                half3 bounce = lerp(half3(.14,.085,.066), half3(.43,.51,.62), zenith);
                half3 fill = bounce * .56h + max(0, SampleSH(shape)) * .44h;
                half3 result = (brdf.diffuse + brdf.specular * .38h) * fill * ambient;
                half window = saturate(.45h + .55h * dot(shape, half3(.62,.76,-.19)));
                result += half3(.015,.023,.036) * window * ambient * grain;
                Light key = GetMainLight(TransformWorldToShadowCoord(i.world), i.world, half4(1,1,1,1));
                half3 direct = LightingPhysicallyBased(brdf, key, N, eye);
                #if defined(_ADDITIONAL_LIGHTS)
                    #if USE_CLUSTER_LIGHT_LOOP
                        [loop] for (uint j=0; j<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++j)
                        {
                            Light extra = GetAdditionalLight(j, i.world, half4(1,1,1,1));
                            direct += LightingPhysicallyBased(brdf, extra, N, eye);
                        }
                    #endif
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp = GetAdditionalLight(lightIndex, i.world, half4(1,1,1,1));
                        lamp.distanceAttenuation *= .68h;
                        direct += LightingPhysicallyBased(brdf, lamp, N, eye);
                    LIGHT_LOOP_END
                #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                    direct += brdf.diffuse * i.vertexLight;
                #endif
                result += direct * lerp(.18h, 1, ao) * screen.directAmbientOcclusion;

                // Taper the ink inside a fold. Outside silhouettes already pass
                // through the same outline feature as the bench and the tools.
                half front = saturate(dot(shape,eye));
                half edge = 1 - smoothstep(.04h, .32h, front);
                half rim = Pow4(1 - front) * smoothstep(.02h,.25h,front) * zenith;
                result += (albedo + half3(.035,.039,.048)) * rim * ambient;
                result *= lerp(half3(.57,.48,.46), half3(1,1,1), 1 - edge);
                return half4(result,1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
    }
}
