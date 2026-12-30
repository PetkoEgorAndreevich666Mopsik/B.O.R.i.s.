Shader "BORis/Crossing wake"
{
    Properties
    {
        _Hull("Length, beam, saloon",Vector)=(4,1,0,0)
        _Churn("Propeller wash",Float)=1
        _RouteFade("Visibility",Float)=1
        [HideInInspector] _WakeTime("Seconds after arrival",Float)=999
        _Breaker("Sea foam",2D)="gray"{}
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
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Breaker); SAMPLER(sampler_Breaker);
            float4 _BorisSky, _BorisCoast, _BorisAir;
            float4 _BorisOffshore;
            #include "../Art/MarineAir.hlsl"
            #include "SeaWaves.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Hull;
                float4 _Trail[13];
                float _Churn, _RouteFade, _WakeTime;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 p : TEXCOORD0;
                float3 relative : TEXCOORD1;
                float2 parcel : TEXCOORD2;
            };
            Varyings Vert(float3 p : POSITION)
            {
                Varyings o;
                // In hull units +1 is the bow and -1 is the transom. From
                // there to -5 the coordinate is the age of the water parcel.
                float age=saturate(( -1-p.x)*.25);
                float power=abs(_Churn);
                float side=p.z*(2.68+age*3.2);
                float signOfTravel=_Churn<0 ? -1 : 1;
                o.p=TransformObjectToWorld(float3(p.x*_Hull.x,0,side*_Hull.y)*signOfTravel);
                if(p.x < -1)
                {
                    float index=age*12;
                    int k=min(11,(int)index);
                    float4 section=lerp(_Trail[k],_Trail[k+1],index-k);
                    float scale=max(.01,length(section.zw));
                    power=saturate(scale-1);
                    o.p.xz=section.xy+section.zw*(side*_Hull.y/scale);
                }
                o.parcel=o.p.xz;
                WaveField sea=Ocean(o.parcel,_Time.y,_WakeTime);
                o.p.y+=sea.height;
                o.p.xz+=sea.drift*smoothstep(11.4,17,o.parcel.y);
                o.clip=TransformWorldToHClip(o.p);
                o.relative=float3(p.x,side,power);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float t=_Time.y;
                float aft=1-i.relative.x;
                float age=saturate((aft-2)*.25);
                float power=saturate(i.relative.z);
                float speed=sqrt(power);
                float passenger=_Hull.z;
                // Anchor the lace to the sea and pull fine bubbles apart
                // across the wind. The same aeration tile drives the breakers.
                float2 uv=i.parcel*lerp(.142,.058,passenger);
                float4 island=SAMPLE_TEXTURE2D(_Breaker,sampler_Breaker,uv+float2(-.021,.037)*t);
                float2 torn=mul(float2x2(.82,-.57,.57,.82),uv)*2.47+float2(.041,.065)*t;
                float4 cells=SAMPLE_TEXTURE2D(_Breaker,sampler_Breaker,torn);
                float lace=smoothstep(.28,.67,.54*island.r+.46*cells.g);
                float wobble=(island.b-.5)*.41+(cells.a-.5)*.27;
                float side=abs(i.relative.y+wobble*(.42+age));
                float edge=min(.19,fwidth(side)*.32);

                // The bow pressure wave splits into two broken shoulders.
                // A finer secondary lip peels away from the quarter.
                float stem=smoothstep(-.11,.09,aft);
                float flare=.12+.84*smoothstep(-.08,.43,aft);
                float shoulder=flare+max(0,aft-.23)*.59*speed;
                float band=abs(side-shoulder);
                float bow=stem*(1-smoothstep(.048,.28+edge,band))*(1-smoothstep(.39,2.53,aft));
                float quarter=abs(side-(.87+max(0,aft-1.66)*.62*speed));
                float lip=smoothstep(1.62,2.08,aft)*(1-smoothstep(.04,.24+edge,quarter));
                lip*=1-smoothstep(.05,.87,age);

                // Dense water at the propeller breaks into a pair of strands
                // with open water between them. Old wash outlives a slowing hull.
                float radius=.36+age*(.68+.66*speed);
                float spread=side/radius;
                float strand=1-smoothstep(.12,.59+edge,abs(spread-.59));
                float jet=(1-smoothstep(.02,1.25+edge,spread))*(1-smoothstep(.12,.82,age));
                float decay=1-smoothstep(.08,1,age);
                float wash=smoothstep(1.86,2.07,aft)*decay*(.56*strand+.82*jet);
                float bubbles=.23+.77*lace;
                float opacity=saturate((.94*bow+.59*lip+wash)*bubbles)*speed;
                float distanceToEye=distance(i.p,_WorldSpaceCameraPos);
                float mist=exp(-distanceToEye*(.0016+.0027*_BorisSky.z))
                    *MarineTransmission(distanceToEye,i.p);
                opacity*=mist*_RouteFade*smoothstep(16,25,i.p.z);
                clip(opacity-.005);
                half3 colour=AirTint(lerp(float3(.545,.416,.334),float3(.65,.723,.744),_BorisSky.x));
                colour*=.74+.29*lace;
                colour+=float3(.23,.29,.37)*_BorisAir.w;
                // Only the launch's propeller wash excites the plankton.
                // Existing wake opacity carries the decay and haze.
                [branch] if (_BorisOffshore.w>0 && passenger<.5)
                {
                    float filament=smoothstep(1.93,2.07,aft)*saturate(.86*jet+.21*strand)*(.47+.53*lace);
                    colour+=float3(.001,.082,.132)*(filament*saturate(_BorisOffshore.w));
                }
                return half4(colour,opacity);
            }
            ENDHLSL
        }
    }
}
