Shader "BORis/Dispatch vapor"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Run;
            struct V {float4 pos:SV_POSITION; float2 panel:TEXCOORD0;};
            V Vert(float3 position:POSITION)
            {
                V o;
                o.panel=position.xy;
                o.pos=TransformObjectToHClip(position);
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
                // Each slice is attached to the conveyor, even when the whole
                // station turns. _Run is measured from the inside of the doors.
                float2 p=i.panel*float2(1.83,2.4);
                float2 uv=p*float2(1.9,2.6)+_Run*.59+float2(.038,-.06)*_Time.y;
                float n=noise(uv)*.6+noise(uv*2.15-_Time.y*.17)*.28+noise(uv*5.7)*.12;
                float density=smoothstep(1.5,7.8,_Run);
                float baseMist=1-smoothstep(-1.12,-.43+n*.2,p.y);
                half3 haze=lerp(half3(.022,.036,.054),half3(.102,.16,.215),n*.7+baseMist*.19);
                float edge=min(1.2-abs(p.y),.915-abs(p.x));
                return half4(haze,(.013+density*.31+baseMist*.031)*(.71+n*.54)*smoothstep(0,.16,edge));
            }
            ENDHLSL
        }
    }
}
