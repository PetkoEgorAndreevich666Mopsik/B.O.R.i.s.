Shader "BORis/RepairDirt"
{
    Properties
    {
        _DirtMask ("Dirt Mask", 2D) = "white" {}
        [HideInInspector] _EnamelFilm ("Enamel wear", 2D) = "black" {}
        [HideInInspector] _FilmStrength ("Dry finish", Float) = 0
        [HideInInspector] _DirtBoundsMin ("Bounds Min", Vector) = (0,0,0,0)
        [HideInInspector] _DirtBoundsSize ("Bounds Size", Vector) = (1,1,1,0)
        [HideInInspector] _DirtProjection ("Projection", Float) = 0
        [HideInInspector] _DirtSurfaceDirectionWS ("Surface Direction WS", Vector) = (0,0,-1,0)
        [HideInInspector] _DirtNormalThreshold ("Normal Threshold", Float) = 0.72
        [HideInInspector] _MatteDust ("Matte dust", Float) = 0
        [HideInInspector] _GuidePulse ("Guide pulse", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half3 vertexLighting : TEXCOORD2;
                #endif
            };
            TEXTURE2D(_DirtMask);
            SAMPLER(sampler_DirtMask);
            TEXTURE2D(_EnamelFilm);
            SAMPLER(sampler_EnamelFilm);
            float4 _EnamelFilm_ST;
            half _FilmStrength;
            float4 _DirtBoundsMin;
            float4 _DirtBoundsSize;
            float _DirtProjection;
            float4x4 _DirtWorldToLocal;
            float4 _DirtSurfaceDirectionWS;
            float _DirtNormalThreshold;
            half _MatteDust;
            half _GuidePulse;
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                // Depth bias is handled by the pass-level Offset. Physically moving
                // split vertices along their normals opens cracks at mesh seams.
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = normalWS;
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.vertexLighting = VertexLighting(output.positionWS, normalWS);
                #endif
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half facing = dot(normalize(input.normalWS), normalize(_DirtSurfaceDirectionWS.xyz));
                clip(facing - _DirtNormalThreshold);

                float3 positionDirt = mul(_DirtWorldToLocal, float4(input.positionWS, 1)).xyz;
                float3 relative = (positionDirt - _DirtBoundsMin.xyz) / max(_DirtBoundsSize.xyz, .00001);
                float2 uv = _DirtProjection < .5
                    ? relative.xy
                    : (_DirtProjection < 1.5 ? relative.xz : relative.zy);
                clip(relative);
                clip(1 - relative);
                half4 dirt = SAMPLE_TEXTURE2D(_DirtMask, sampler_DirtMask, uv);
                dirt.a *= smoothstep(_DirtNormalThreshold, min(1.0, _DirtNormalThreshold + .23), facing);
                if (_MatteDust > .5h)
                {
                    // Diffuse powder obscures the underlying enamel's specular
                    // highlight only where grains remain in the brush mask.
                    // Keep the enamel finish independent of the powder mask
                    // so wear cannot count towards progress or pulse as a hint.
                    half film = 0;
                    if (_FilmStrength > 0)
                    {
                        half wear = SAMPLE_TEXTURE2D(_EnamelFilm, sampler_EnamelFilm,
                            TRANSFORM_TEX(uv, _EnamelFilm)).a;
                        film = _FilmStrength * wear * saturate(facing);
                    }
                    clip(dirt.a + film - .001h);
                    InputData lighting = (InputData)0;
                    lighting.positionWS = input.positionWS;
                    lighting.normalWS = normalize(input.normalWS);
                    lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    lighting.bakedGI = SampleSH(lighting.normalWS);
                    #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    lighting.vertexLighting = input.vertexLighting;
                    #endif
                    SurfaceData powder = (SurfaceData)0;
                    powder.albedo = dirt.rgb;
                    powder.alpha = dirt.a;
                    powder.occlusion = 1;
                    half3 lit = UniversalFragmentBlinnPhong(lighting, powder).rgb;
                    dirt.rgb = min(lit, dirt.rgb * 1.35h);
                    half pulse = _GuidePulse * (.62h + .32h * sin(_Time.y * 4));
                    dirt.rgb = lerp(dirt.rgb, half3(.15h, .96h, .69h), pulse);
                    dirt.a = lerp(dirt.a, saturate(dirt.a * 4), pulse);
                    half undercoat = (1 - dirt.a) * film;
                    dirt.a += undercoat;
                    dirt.rgb = lerp(dirt.rgb, half3(.28h, .19h, .1h), undercoat / max(.001h, dirt.a));
                }
                return dirt;
            }
            ENDHLSL
        }
    }
}
