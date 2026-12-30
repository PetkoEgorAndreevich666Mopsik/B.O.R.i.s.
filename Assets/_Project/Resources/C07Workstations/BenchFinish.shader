Shader "BORis/Stationary workbench"
{
    Properties
    {
        _BaseMap ("Tone, smoothness, height", 2D) = "gray" {}
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _Finish ("Oak, rubber or brushed steel", Float) = 0
        _Strength ("Relief", Float) = .25
        _Contrast ("Grain contrast", Float) = 4
        _Metallic ("Metallic", Range(0,1)) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Name "Workbench"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseMap_TexelSize;
                half4 _BaseColor;
                half _Finish, _Strength, _Contrast, _Metallic;
                float _Cull, _Cutoff;
            CBUFFER_END
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            struct Attributes
            {
                float3 position : POSITION;
                half3 normal : NORMAL;
                half4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 local : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                float2 uv : TEXCOORD4;
                half3 vertexLights : TEXCOORD5;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world=TransformObjectToWorld(v.position);
                o.local=v.position;
                o.position=TransformWorldToHClip(o.world);
                o.normalWS=TransformObjectToWorldNormal(v.normal);
                o.tangentWS=half4(TransformObjectToWorldDir(v.tangent.xyz),v.tangent.w*GetOddNegativeScale());
                o.uv=v.uv;
                o.vertexLights=VertexLighting(o.world,o.normalWS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Tone, oil polish and surface relief share one mip chain.
                half3 map=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half bx=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv+float2(_BaseMap_TexelSize.x,0)).b;
                half by=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv+float2(0,_BaseMap_TexelSize.y)).b;
                half3 n=normalize(i.normalWS);
                half3 t=normalize(i.tangentWS.xyz);
                half3 b=cross(n,t)*i.tangentWS.w;
                half3 micro=normalize(n+_Strength*(t*(map.b-bx)+b*(map.b-by)));
                float radius=length(i.local.xz);
                half3 tone=_BaseColor.rgb*exp2((map.r-.5h)*_Contrast);
                half gloss=map.g;
                half occlusion=1;
                if (_Finish<.5h)
                {
                    // The arris burnishes with use. Shade the contact under the binding.
                    half edge=smoothstep(1.726,1.75,radius)*smoothstep(1.074,1.094,i.local.y);
                    half wear=edge*saturate(.55h+3.h*(map.r-.5h));
                    tone*=1+wear*half3(2.3h,2.0h,1.7h);
                    gloss+=.135h*edge;
                    occlusion=.52h+.48h*smoothstep(.945,.963,radius);
                    if (i.local.y<.98) occlusion=.61h+.36h*smoothstep(1.05,1.53,radius);
                }
                else if (_Finish<1.5h)
                {
                    occlusion=1-.34h*smoothstep(.906,.922,radius);
                }
                else
                {
                    // Recessed ends of the tube fall into the shade of the plate and weld.
                    occlusion=(.62h+.38h*smoothstep(.078,.142,i.local.y))*
                        (1-.57h*smoothstep(.56,.915,i.local.y));
                }
                InputData d=(InputData)0;
                d.positionWS=i.world;
                d.positionCS=i.position;
                d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                d.normalWS=micro;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    d.shadowCoord=float4(GetNormalizedScreenSpaceUV(i.position),0,1);
                #else
                    d.shadowCoord=TransformWorldToShadowCoord(i.world);
                #endif
                d.bakedGI=SampleSH(micro);
                d.vertexLighting=i.vertexLights;
                d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.position);
                d.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=saturate(tone);
                surface.smoothness=saturate(gloss);
                surface.metallic=_Metallic;
                surface.normalTS=half3(0,0,1);
                surface.occlusion=occlusion;
                surface.alpha=1;
                half4 color=UniversalFragmentPBR(d,surface);
                // Low grazing sheen on the mat. At normal incidence the rubber
                // absorbs most of the broad reflection of the inspection lamp.
                if (_Finish>.5h && _Finish<1.5h)
                    color.rgb*=.34h+.38h*Pow4(1-saturate(dot(n,d.viewDirectionWS)));
                if (_Finish>1.5h)
                {
                    // The vertical window reveals are smaller than the diffuse
                    // probe lobes. Resolve their broad streaks on the brushed tube.
                    float3 r=reflect(-d.viewDirectionWS,micro);
                    half west=saturate(dot(r.xz,half2(-.934,-.357)));
                    half east=saturate(dot(r.xz,half2(.973,-.231)));
                    half lobe=pow(west,19)+pow(east,32);
                    color.rgb+=d.bakedGI*tone*(.19h+1.28h*lobe)*gloss*occlusion;
                }
                return half4(color.rgb*lerp(1,occlusion,.49h),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
