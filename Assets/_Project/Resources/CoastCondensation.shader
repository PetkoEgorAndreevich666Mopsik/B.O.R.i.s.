Shader "BORis/Coastal condensation"
{
    Properties { _Release ("Valve time",Float)=-100 }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-35"}
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Release;
            CBUFFER_END
            float4 _BorisSky,_BorisAir;
            struct V {float4 position:SV_POSITION;float2 q:TEXCOORD0;float alpha:TEXCOORD1;};
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                float seed=p.z;
                float age=_Time.y-_Release-seed*1.65;
                float t=clamp(age,0,3);
                float3 c=TransformObjectToWorld(float3(p.xy-uv,0));
                c+=float3(-t*(.22+.86*_BorisSky.z)+sin(seed*17+t)*.16,
                         .15*t+.275*t*t,t*(1.7-.265*t)+.16*sin(seed*53-t));
                float radius=.19+t*(.36+.21*seed);
                float3 bill=mul((float3x3)UNITY_MATRIX_I_V,float3(uv*2-1,0));
                o.position=TransformWorldToHClip(c+bill*radius);
                o.q=uv*2-1;
                o.alpha=.132*smoothstep(0,.25,age)*(1-smoothstep(.25,2.68,age));
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float soft=saturate(1-dot(i.q,i.q));
                float3 lit=lerp(float3(.63,.49,.475),float3(.64,.72,.81),_BorisSky.x);
                return half4(lit*(1-.87*_BorisSky.y),soft*soft*i.alpha);
            }
            ENDHLSL
        }
    }
}
