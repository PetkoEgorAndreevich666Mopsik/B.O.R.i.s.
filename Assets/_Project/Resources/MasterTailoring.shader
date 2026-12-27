Shader "BORis/Master tailoring"
{
    Properties
    {
        _BaseColor("Dye", Color) = (1,1,1,1)
        _Weave("Surface", 2D) = "white" {}
        _Finish("Smooth, grain, metallic, scale", Vector) = (.3,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _Finish;
            CBUFFER_END
            TEXTURE2D(_Weave); SAMPLER(sampler_Weave);
            struct V
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half3 tint : COLOR;
            };
            V Vert(float3 p:POSITION, float3 n:NORMAL, float2 uv:TEXCOORD0, half4 tint:COLOR)
            {
                V o;
                o.world = TransformObjectToWorld(p);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(n);
                o.uv = uv * _Finish.w;
                o.tint = tint.rgb;
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half3 N = normalize(i.normal);
                half3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                half3 tex = SAMPLE_TEXTURE2D(_Weave, sampler_Weave, i.uv).rgb;
                half grain = abs(_Finish.y);
                // The channel ranges differ between undyed twill and oiled hide.
                half fiber = _Finish.y < 0 ? (tex.g - .17h) * 2.2h : (tex.r - .083h) * 13.0h;
                fiber = clamp(fiber, -.46h, .58h) * grain;
                float3 dx = ddx(i.world), dy = ddy(i.world);
                float3 r1 = cross(dy,N), r2 = cross(N,dx);
                float det = dot(dx,r1);
                float3 slope = (r1*ddx(fiber)+r2*ddy(fiber)) * (.00039 * sign(det) / max(abs(det),1e-9));
                N = normalize(N - clamp(slope, -.22, .22));
                half mottling = SAMPLE_TEXTURE2D(_Weave, sampler_Weave, i.uv*.27).r - .083h;
                half3 albedo = _BaseColor.rgb * i.tint * (1 + fiber + clamp(mottling*4,-.22h,.2h)*grain);
                half rim = Pow4(1 - saturate(dot(N, eye)));
                // A broad window fill keeps the foreground readable as the player
                // turns away from the lamp. Direct lights still track the room.
                half3 high = half3(.59,.66,.76);
                half3 low = half3(.27,.19,.145);
                half3 sky = lerp(low, high, saturate(.55 + N.y*.45));
                half3 fill = lerp(sky, max(0,SampleSH(N)), .44h);
                half metallic = _Finish.z;
                BRDFData brdf;
                half opacity=1;
                InitializeBRDFData(albedo,metallic,0,saturate(_Finish.x + fiber*.18h),opacity,brdf);
                half3 result = (brdf.diffuse + brdf.specular*.52h)*fill;
                Light key = GetMainLight();
                result += LightingPhysicallyBased(brdf,key,N,eye);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.world;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.position);
                    uint count=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp = GetAdditionalLight(lightIndex,i.world);
                        lamp.distanceAttenuation *= .74h;
                        result += LightingPhysicallyBased(brdf,lamp,N,eye);
                    LIGHT_LOOP_END
                #endif
                result += (albedo*.4h + .031h)*rim;
                return half4(result,1);
            }
            ENDHLSL
        }
    }
}
