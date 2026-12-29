Shader "BORis/Island exhaust"
{
    Properties
    {
        _Eddies("Eddies",2D)="gray"{}
        [HideInInspector] _SmokeTime("Passage, lifetime, visibility, ferry",Vector)=(0,1,0,0)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-43"}
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Eddies); SAMPLER(sampler_Eddies);
            float4 _BorisRain, _BorisSquall, _BorisCoast, _BorisSky;
            #include "../Art/MarineAir.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _SmokePath[96];
                float4 _SmokeTime;
            CBUFFER_END
            struct Plume
            {
                float4 clip : SV_POSITION;
                float2 disc : TEXCOORD0;
                float3 flow : TEXCOORD1;
                half4 tint : COLOR;
            };
            Plume Vert(float3 corner:POSITION,float2 cell:TEXCOORD0)
            {
                Plume o;
                float4 release=_SmokePath[(int)corner.z];
                float ferry=_SmokeTime.w;
                float life=cell.x;
                float age=life*_SmokeTime.y;
                float phase=_SmokeTime.x-age;
                float t=phase*lerp(1.7,1,ferry);
                float swirl=cell.y*1.73;
                float pulse=.74+.17*sin(3.7*t+swirl)+.09*sin(7.9*t-swirl);
                float load=saturate(release.w*pulse);
                float scale=lerp(1,4.65,ferry);
                float drift=age-.13*(1-exp(-5*age));
                // Same world-space crosswind and gusts as the driving rain.
                // The jet rises quickly above the outlet, then cools and spreads.
                float3 p=release.xyz;
                p.xz+=drift*float2(_BorisRain.z,-.56-.78*_BorisRain.y);
                float rise=(1-exp(-2.6*life))*(1.06+.98*load)+.64*life;
                float curl=sin(2.5*t+.41*swirl)+.38*sin(5.62*t-swirl);
                p.y+=scale*(rise+.24*life*curl);
                p.xz+=scale*life*float2(.21*cos(3.27*t+swirl),.28*curl);
                float radius=scale*(.142+life*(1.02+.25*pulse+.28*_BorisSquall.w));
                float d=distance(_WorldSpaceCameraPos,p);
                float mist=max(0,d-7)*(.0025+.003*_BorisSky.z);
                mist*=lerp(1,.71+.29*saturate(_BorisCoast.z+_BorisSky.z),ferry);
                float transmission=_SmokeTime.z*exp(-mist)*MarineTransmission(d,p.y,_BorisCoast.z);
                float density=lerp(.29,.238,ferry)*load*(1-smoothstep(.04,1,life));
                // Fast sections are farther apart. A slow exhaust column at
                // idle is denser geometrically, and must not turn into a blob.
                density*=lerp(.66,1,saturate(release.w*1.65));
                float3 eye=TransformWorldToView(p);
                eye.xy+=corner.xy*radius;
                o.clip=mul(UNITY_MATRIX_P,float4(eye,1));
                o.disc=corner.xy;
                o.flow=float3(t*.105,swirl+.043*t,life);
                float3 soot=lerp(float3(.052,.053,.061),float3(.101,.116,.139),_BorisSky.x);
                o.tint=half4(AirTint(soot),density*transmission);
                return o;
            }
            half4 Frag(Plume i):SV_Target
            {
                float2 uv=i.disc*.16+i.flow.xy;
                half3 eddy=SAMPLE_TEXTURE2D(_Eddies,sampler_Eddies,uv).rgb;
                half3 wisps=SAMPLE_TEXTURE2D(_Eddies,sampler_Eddies,uv.yx*2.41+.37).rgb;
                float2 r=i.disc+(.13+.23*i.flow.z)*(eddy.gb-.5)+.115*(wisps.rg-.5);
                float edge=saturate(1-dot(r,r));
                float tendril=smoothstep(.19,.76,.64*eddy.r+.36*wisps.g);
                float opacity=edge*edge*(.60+.87*tendril)*i.tint.a;
                return half4(i.tint.rgb,saturate(opacity));
            }
            ENDHLSL
        }
    }
}
