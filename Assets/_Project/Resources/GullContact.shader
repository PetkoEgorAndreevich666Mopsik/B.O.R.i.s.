Shader "BORis/Contact at the rail"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Blend Zero SrcColor
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Weight;
            CBUFFER_END
            struct V {float4 clip:SV_POSITION; float2 rail:TEXCOORD0;};
            V Vert(float3 p:POSITION,float2 rail:TEXCOORD0)
            {
                V o;
                o.clip=TransformObjectToHClip(p);
                o.rail=rail;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 a=(i.rail-float2(.05,-.018))*float2(41,83);
                float2 b=(i.rail-float2(.013,.018))*float2(41,83);
                float2 c=i.rail*float2(14,39);
                float shade=.65*(exp2(-dot(a,a))+exp2(-dot(b,b)))+.235*exp2(-dot(c,c));
                return half4(1-_Weight*shade*half3(1,.97,.86),1);
            }
            ENDHLSL
        }
    }
}
