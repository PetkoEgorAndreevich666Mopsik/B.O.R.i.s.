Shader "BORis/Dispatch vapor"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V {float4 pos:SV_POSITION; float3 wp:TEXCOORD0;};
            V Vert(float3 position:POSITION)
            {
                V o;
                o.wp=TransformObjectToWorld(position);
                o.pos=TransformWorldToHClip(o.wp);
                return o;
            }
            float hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.103,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                    lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            half4 Frag(V i):SV_Target
            {
                float3 p=i.wp;
                float2 uv=p.zy*float2(2.6,4)+p.x*.59+float2(.21,-.37)*_Time.y;
                float n=noise(uv)*.6+noise(uv*2.15-_Time.y*.17)*.28+noise(uv*5.7)*.12;
                float density=smoothstep(0,1,(-p.x-6.25)/6.5);
                float baseMist=1-smoothstep(.05,.76+n*.2,p.y);
                half3 haze=lerp(half3(.035,.047,.057),half3(.144,.19,.225),n*.65+baseMist*.23);
                float edge=min(1.23-abs(p.y-1.26),.94-abs(p.z+1.55));
                return half4(haze,saturate((.022+density*.33+baseMist*.083)*(.48+n))*smoothstep(0,.22,edge));
            }
            ENDHLSL
        }
    }
}
