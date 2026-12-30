Shader "BORis/Rock pool life"
{
    Properties
    {
        [HideInInspector] _Swim ("Phase, flex, turn, shade",Vector) = (0,0,0,0)
        [HideInInspector] _Bank ("Flank roll in degrees",Float) = 0
        [HideInInspector] _Shell ("Shore crab",Float) = 0
        [HideInInspector] _TideTile ("Sun net",2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Swim;
            float _Bank;
            float _Shell;
        CBUFFER_END
        struct Input
        {
            float3 p : POSITION;
            float3 n : NORMAL;
            float4 pigment : COLOR;
            float3 mark : TEXCOORD0;
        };
        struct Surface
        {
            float4 clip : SV_POSITION;
            centroid float3 n : TEXCOORD0;
            centroid float3 world : TEXCOORD1;
            centroid float3 rest : TEXCOORD2;
            centroid float4 pigment : TEXCOORD3;
            centroid float2 mark : TEXCOORD4;
        };

        Surface Vert(Input i)
        {
            Surface o;
            o.rest=_Shell>.5 ? i.mark : i.p;
            o.mark=i.mark.xy;
            if(_Shell<.5)
            {
                // Propagate a bend down the spine. The operculum and head
                // stay rigid. Carry the derivative into the normal on fins too.
                float u=saturate((.034-i.p.x)/.112);
                float s,c;
                sincos(_Swim.x-4.5*u,s,c);
                float bend=_Swim.y*s+_Swim.z;
                float gradient=(2*u*bend-4.5*u*u*_Swim.y*c)/.112;
                i.p.z+=u*u*bend;
                i.n.x+=gradient*i.n.z;
                i.p.x+=.12*u*u*abs(bend);
            }
            o.pigment=i.pigment;
            o.world=TransformObjectToWorld(i.p);
            o.clip=TransformWorldToHClip(o.world);
            o.n=TransformObjectToWorldNormal(i.n);
            return o;
        }
        half4 Depth(Surface i):SV_Target {return half4(SafeNormalize(i.n),0);}
        ENDHLSL
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            float4 _BorisSky, _BorisAir, _BorisCoast;
            float3 _BorisSun;
            float _BorisCloudShadow;
            TEXTURE2D(_TideTile); SAMPLER(sampler_TideTile);
            #include "../Art/MarineAir.hlsl"

            half4 Frag(Surface i) : SV_Target
            {
                // Use a covered sample for subpixel fins. A hot or invalid
                // pixel here is copied twice by refraction and then bloomed.
                float4 tint=saturate(i.pigment);
                float3 n=SafeNormalize(i.n);
                float3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                float3 sun=SafeNormalize(_BorisSun);
                float night=saturate(_BorisSky.y);
                float noon=saturate(_BorisSky.x);
                float beam=smoothstep(-.02,.16,sun.y)*(1-.88*_BorisSky.z)
                    *(1-.91*_BorisCoast.z)*(1-.82*_BorisCloudShadow);
                float up=saturate(.52+.48*n.y);
                float facing=saturate(dot(sun,n));
                float edge=1-saturate(dot(n,eye));
                float peak=saturate(dot(n,SafeNormalize(eye+sun)));
                float3 light=lerp(float3(1,.56,.31),float3(.97,.96,.87),noon);
                float3 cold=lerp(float3(.20,.25,.36),float3(.43,.53,.64),noon);
                float3 pigment=tint.rgb;
                float3 col;
                if(_Shell>.5)
                {
                    // Markings move with the plates and articulated limbs.
                    // The ventral edge gets little light from the dark rock.
                    float2 q=i.rest.xz+float2(.38,.61)*i.rest.y;
                    float speck=SAMPLE_TEXTURE2D(_TideTile,sampler_TideTile,q*2.5).r;
                    float pits=SAMPLE_TEXTURE2D(_TideTile,sampler_TideTile,q*6.1).g;
                    // Reflected light from the wet ledge softens the warm
                    // joints, especially between the carapace and the legs.
                    float luma=dot(pigment,float3(.30,.59,.11));
                    pigment=lerp(pigment,luma*float3(1.08,1,.75),.31);
                    pigment*=.59+.31*speck+.18*pits;
                    float occlusion=lerp(.39,1,smoothstep(.002,.026,i.rest.y));
                    col=pigment*(cold*(.46+.72*up)+light*beam*(.07+.89*facing));
                    float sheen=pow(peak,52)*beam*(.28+.72*pits);
                    col+=tint.a*(.13*light*sheen+cold*up*(.006+.072*edge*edge));
                    col*=occlusion*lerp(.32,.60,smoothstep(.017,.039,i.rest.y));
                }
                else
                {
                    // A broken lateral stripe catches the sky briefly when a
                    // flank rolls towards the surface. No emissive eye layers.
                    float2 q=i.rest.xy*float2(440,535);
                    float footprint=max(length(ddx(q)),length(ddy(q)));
                    q.x+=.5*floor(q.y);
                    float scales=sin(6.2832*q.x+1.5*cos(6.2832*q.y));
                    float skin=1-step(.5,i.mark.x);
                    pigment*=1+.089*scales*skin*(1-smoothstep(.16,.58,footprint));
                    float2 bed=i.world.xz;
                    float ca=SAMPLE_TEXTURE2D(_TideTile,sampler_TideTile,bed*.278+_Time.y*float2(.013,.021)).a;
                    float cb=SAMPLE_TEXTURE2D(_TideTile,sampler_TideTile,bed.yx*.197+_Time.y*float2(.018,-.011)).a;
                    float net=1+beam*(.35*max(ca,cb)+.85*ca*cb);
                    float shade=1-.76*_Swim.w;
                    float band=tint.a*tint.a*(.14+.86*smoothstep(.06,.64,n.y));
                    float3 sky=cold*float3(1.07,.98,.80);
                    col=pigment*(sky*(.48+.88*up)+beam*light*(.14+.72*facing))*net;
                    col+=band*(sky*(.16+.67*up*up)+light*beam*(.43*pow(peak,19)+.08*facing));
                    col+=beam*light*pow(peak,61)*tint.a*.38;
                    float fin=1-smoothstep(.12,.45,abs(i.mark.x-1));
                    col=lerp(col,sky*.19,fin*saturate(i.mark.y)*.38);
                    // The water path absorbs the diffuse flank. Only the
                    // narrow stripe flashes as it banks through the sky.
                    float grey=dot(col,float3(.26,.59,.15));
                    col=lerp(col,grey*float3(1.10,1,.86),.66)*.28;
                    float flash=smoothstep(6,16,_Bank)*(1-smoothstep(19,32,_Bank));
                    float broadside=1-abs(dot(eye,TransformObjectToWorldDir(float3(1,0,0))));
                    col+=flash*band*sky*(.47+beam*.51)*smoothstep(.18,.71,broadside);
                    col*=shade;
                }
                col*=lerp(float3(1,1,1),float3(.065,.109,.17),night);
                col+=_BorisAir.w*float3(.054,.082,.124)*up;
                return half4(min(max(col,0),1.18-.99*night),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags {"LightMode"="DepthOnly"}
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
        Pass
        {
            Tags {"LightMode"="DepthNormalsOnly"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
    }
}
