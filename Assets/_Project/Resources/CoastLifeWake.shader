Shader "BORis/Crossing wake"
{
    Properties
    {
        _Hull("Length, beam, saloon",Vector)=(4,1,0,0)
        _Churn("Propeller wash",Float)=1
        _RouteFade("Visibility",Float)=1
        [HideInInspector] _WakeTime("Seconds after arrival",Float)=999
        _Ripple("Foam",2D)="gray"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-55" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Ripple); SAMPLER(sampler_Ripple);
            float4 _BorisSky, _BorisCoast;
            #include "SeaWaves.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Hull;
                float _Churn, _RouteFade, _WakeTime;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 p : TEXCOORD0;
                float2 relative : TEXCOORD1;
            };
            Varyings Vert(float3 p : POSITION)
            {
                Varyings o;
                o.p=TransformObjectToWorld(p);
                float2 at=o.p.xz;
                WaveField sea=Ocean(at,_Time.y);
                float travel=_WakeTime+(at.y-10)*.19+at.x*.034;
                float envelope=smoothstep(-2,.38,travel)*(1-smoothstep(1.93,6.63,travel));
                o.p.y+=sea.height+.096*sin(3.86*travel)*envelope;
                o.p.xz+=sea.drift*smoothstep(11.4,17,at.y);
                o.clip=TransformWorldToHClip(o.p);
                o.relative=TransformWorldToObject(o.p).xz;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float t=_Time.y;
                float2 r=i.relative;
                float L=_Hull.x, W=_Hull.y;
                float4 tile=SAMPLE_TEXTURE2D(_Ripple,sampler_Ripple,i.p.xz*.054+float2(.011,-.019)*t);
                float2 ripple=tile.xy;
                float aft=(L-r.x)/L;
                float rim=abs(r.y)/W;
                float crest=abs(rim-(.18+aft*L/W*.222+.25*ripple.x));
                float foam=smoothstep(-.11,.24,aft)*(1-smoothstep(.17,1.13,crest))*(1-smoothstep(1,6.5,aft));
                foam+=smoothstep(1.83,2.12,aft)*(1-smoothstep(.12,max(.14,aft*.48),rim))*(1-smoothstep(2.19,6.5,aft));
                float visibility=saturate(abs(_Churn))*(.15+.51*ripple.y)*(.89-.34*_BorisSky.z);
                // Fractured streaks stay in the water as the hull advances.
                float2 cells=SAMPLE_TEXTURE2D(_Ripple,sampler_Ripple,i.p.xz*.133+float2(-.018,.028)*t).ba;
                float air=smoothstep(.16,.68,.55*tile.b+.45*cells.x+.19*cells.y);
                float wash=saturate(foam)*visibility*(.33+.96*air);
                float2 eye=TransformWorldToObject(_WorldSpaceCameraPos).xz;
                float ray=(r.y-eye.y)/max(.01,abs(eye.y))*sign(-eye.y);
                float cabin=(r.x-eye.x)/max(.01,ray)+eye.x;
                float light=smoothstep(.88,1.45,ripple.x+ripple.y)*smoothstep(.09,.63,ray)
                    *(1-smoothstep(.89,1,ray))*(1-smoothstep(.48,.81,abs(cabin)/L))*_Hull.z;
                float mist=exp(-distance(i.p,_WorldSpaceCameraPos)*(.00086+.027*_BorisCoast.z));
                float opacity=max(.41*light,wash)*mist*_RouteFade*smoothstep(16,25,i.p.z);
                clip(opacity-.005);
                half3 colour=lerp(half3(.72,.82,.83)*(1-.82*_BorisSky.y),half3(1,.57,.21),step(wash,.41*light));
                return half4(colour,opacity);
            }
            ENDHLSL
        }
    }
}
