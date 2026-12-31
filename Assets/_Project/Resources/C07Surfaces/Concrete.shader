Shader "BORis/C07 concrete"
{
    Properties
    {
        _BaseMap ("Concrete", 2D) = "gray" {}
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _Relief ("Normal", 2D) = "bump" {}
        _Rough ("Roughness", 2D) = "white" {}
        _Finish ("Walls, deck, pads or ceiling", Float) = 0
        _Metallic ("Metallic", Range(0,1)) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Name "Concrete"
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
                half _Finish, _Metallic;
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

            TEXTURE2D(_Rough);
            TEXTURE2D(_Relief);
            float4 _BorisRoom, _BorisSky;
            float rect(float2 p, float2 r)
            {
                float2 d=abs(p)-r;
                return max(d.x,d.y);
            }
            // Brass stencil bridges leave two interruptions in the rolled letters.
            float stencil(float2 p)
            {
                float2 a=abs(p);
                float outer=length(max(a-float2(.031,.071),0))-.062;
                return max(abs(outer+.019)-.019,.006-a.x);
            }
            float district(float2 p)
            {
                float2 c=p+float2(.331,0);
                float cut=max(.042-c.x,abs(c.y)-.031);
                float code=min(max(stencil(c),-cut),rect(p+float2(.134,0),float2(.056,.018)));
                code=min(code,stencil(p-float2(.068,0)));
                p.x-=.308;
                float seven=min(rect(p-float2(0,.114),float2(.092,.019)),
                    rect(float2(p.x-p.y*.418-.03,p.y+.013),float2(.022,.117)));
                return min(code,seven);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 n=normalize(i.normalWS);
                float3 p=i.world;
                bool horizontal=abs(n.y)>.65;
                bool sideWall=abs(n.x)>.65;
                float2 plane=horizontal ? p.xz : (sideWall ? p.zy : p.xy);
                float2 uv=plane*.39;
                half3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                // Break up repeated formwork stains on unbroken walls.
                if (_Finish==0 || _Finish==3)
                    albedo=lerp(albedo,SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv.yx*.71+.37).rgb,.32);
                half grain=SAMPLE_TEXTURE2D(_Rough,sampler_BaseMap,plane*.64).r;
                half pores=SAMPLE_TEXTURE2D(_Rough,sampler_BaseMap,plane.yx*1.47+.29).r;
                half macro=SAMPLE_TEXTURE2D(_Rough,sampler_BaseMap,plane.yx*.139).r;
                half3 relief=UnpackNormal(SAMPLE_TEXTURE2D(_Relief,sampler_BaseMap,uv));
                half3 u=sideWall ? half3(0,0,1) : half3(1,0,0);
                half3 v=horizontal ? half3(0,0,1) : half3(0,1,0);
                half3 micro=normalize(n+(_Finish==1 ? .32h : .54h)*(relief.x*u+relief.y*v));
                half wear=grain-.81h;
                half3 tone=albedo*_BaseColor.rgb*clamp(1+.73h*wear+.62h*(macro-.81h),.66h,1.17h);
                half gloss=clamp(.32h-.65h*wear,.19h,.49h);
                half occlusion=1;
                float mark=100;
                float lateral=abs(p.x-.7);
                float ends=abs(p.z+1.8);
                if (_Finish==0)
                {
                    float lip=min(p.y,3.71-p.y);
                    occlusion=(.56+.44*smoothstep(-.04,.39,lip))*
                        (.7+.3*smoothstep(0,.44,sideWall ? 4.8-ends : 6-lateral));
                    tone*=.83+.17*smoothstep(.09,.63,p.y+.11*wear);
                    // Local occlusion under the permanent feed block and
                    // escutcheon. The blank and the elbow use the same port.
                    if (sideWall && n.x>.5 && p.x<0)
                    {
                        float feed=rect(p.zy-float2(2.149,1.108),float2(.105,.065));
                        float port=length(p.zy-float2(2.553,1.353))-.112;
                        occlusion*=.55+.45*smoothstep(-.004,.04,min(feed,port));
                    }
                    if (sideWall && p.x*n.x<0)
                    {
                        mark=rect(p.zy-float2(-1.925,2.951),float2(3.79,.068));
                        if (n.x>.5) mark=min(mark,district(p.zy-float2(-.24,3.235)));
                        // Clean shadow left by the old cabinet and filled fixing holes.
                        if (n.x<-.5)
                        {
                            float2 f=abs(p.zy-float2(-2.04,1.34));
                            float patch=rect(f,float2(.745,.6))+.018*wear;
                            float plug=length(f-float2(.664,.512));
                            tone*=1+.069*(1-smoothstep(-.006,.012,patch))-.19*(1-smoothstep(.004,.013,plug));
                        }
                    }
                }
                else if (_Finish==1)
                {
                    float run=1-smoothstep(.39,.94,abs(lateral-2.45));
                    gloss=clamp(.46+.097*run-.74*wear,.28,.67);
                    float d=length(p.xz-float2(.7,-1.4));
                    occlusion=(.55+.45*smoothstep(.6,2.04,d))*(.61+.39*smoothstep(0,.35,min(6-lateral,4.8-ends)));
                }
                else if (_Finish==2)
                {
                    float2 corner=p.x<0 ? float2(-3.26-p.x,p.z+5.04) : float2(p.x-4.85,p.z+5.59);
                    mark=min(rect(corner-float2(.135,.024),float2(.135,.024)),
                             rect(corner-float2(.024,.135),float2(.024,.135)));
                    float track=abs(length(p.xz-float2(-3.985,1.857))-.287+wear*.016);
                    gloss+=.13*(1-smoothstep(.002,.024,track));
                    tone*=.89+.11*smoothstep(0,.31,6-lateral);
                }
                else
                {
                    occlusion=.56+.44*smoothstep(0,.31,min(4-p.y,6-lateral));
                    gloss*=.64;
                }
                float aa=max(.001,length(fwidth(plane))*.52);
                half mask=(1-smoothstep(-aa,aa,mark+.0028*(pores-.72h)))*
                    smoothstep(.454h,.693h,pores+.75h*wear);
                tone=lerp(tone,half3(.78,.391,.078)*(.95h+wear),mask);
                gloss+=mask*.074h;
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
                // Soft reflection of the opening in hand-burnished concrete.
                // Its horizon, falloff and width follow the eye, sun and curtains.
                if (_Finish==1 && n.y>.95 && _BorisRoom.z>0)
                {
                    float3 r=reflect(-d.viewDirectionWS,micro);
                    float2 hit=p.xy+r.xy*((2.92-p.z)/max(.01,r.z));
                    half band=(1-smoothstep(3.18,4.57,hit.y))*smoothstep(-.19,.53,hit.y);
                    half opening=1-smoothstep(3.92,4.94,abs(hit.x-1.1));
                    half3 sky=lerp(half3(.38,.54,.77),half3(1,.49,.18),_BorisRoom.w);
                    half light=_BorisRoom.z*_BorisSky.x*(1-.65*_BorisSky.z);
                    color.rgb+=sky*band*opening*light*gloss*occlusion*smoothstep(.12,.5,r.z)*(.047+.44*Pow4(1-r.y));
                }
                return half4(color.rgb*occlusion,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
