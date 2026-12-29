Shader "BORis/Precision glass"
{
    Properties { [HideInInspector] _LensOrigin ("Lens centre",Vector) = (0,0,0,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _LensOrigin;
            CBUFFER_END
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 origin : TEXCOORD2;
            };
            Varyings Vert(float3 vertex : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(vertex);
                o.world = TransformObjectToWorld(vertex);
                o.normal = TransformObjectToWorldNormal(normal);
                o.origin = TransformObjectToWorld(_LensOrigin.xyz);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                float3 dir = reflect(-eye,normalize(i.normal));
                half rim = pow(1-saturate(dot(eye,normalize(i.normal))),3);
                half3 reflected = GlossyEnvironmentReflection(dir,.15h,1.h);
                half4 glass = half4(reflected * .75h + half3(.046,.067,.062),.10h+.48h*rim);
                // Keep thin transparent glass on platforms without opaque/depth copies.
                if (_CameraOpaqueTexture_TexelSize.z < 16 || _CameraDepthTexture_TexelSize.z < 16)
                    return glass;
                float4 pivot = ComputeScreenPos(TransformWorldToHClip(i.origin));
                float2 centre = pivot.xy/max(pivot.w,.001);
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float radius = saturate(distance(i.world,i.origin)/.096);
                float2 uv = lerp(screen,centre,.43-.064*radius*radius);
                // Never pull a foreground tool or part of the frame across the lens.
                float depth = LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
                float behind = smoothstep(.012,.047,depth+TransformWorldToView(i.world).z);
                float valid = all(uv==saturate(uv)) ? behind : 0;
                half3 enlarged = SampleSceneColor(saturate(uv))*half3(.953,.985,.979);
                half3 coating = lerp(enlarged,reflected,.051h+.35h*rim);
                return lerp(glass,half4(coating,1),valid*(1-smoothstep(1.46,2.55,pivot.w)));
            }
            ENDHLSL
        }
    }
}
