Shader "BORis/C-07/Amber scatter"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-15" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off Blend One One Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings {float4 positionCS : SV_POSITION; half2 radial : TEXCOORD0;};
            Varyings Vert(float3 pos : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(pos);
                o.radial=uv*2-1;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half rr=dot(i.radial,i.radial);
                half glow=saturate(1-rr);
                half attenuation=glow*glow*(.051h+.16h*exp2(-rr*12));
                return half4(half3(1,.372,.062)*attenuation,0);
            }
            ENDHLSL
        }
    }
}
