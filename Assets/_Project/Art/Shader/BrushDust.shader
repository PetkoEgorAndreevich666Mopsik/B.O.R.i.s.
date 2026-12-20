Shader "BORis/Brush dust"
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
            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 tint : COLOR;
                float4 uv : TEXCOORD0;
            };
            Varyings Vert(float3 position : POSITION, half4 tint : COLOR, float4 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.tint = tint;
                o.uv = uv; // brush vertex streams pack size in z and normalised age in w
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv.xy * 2 - 1;
                float size = i.uv.z, age = i.uv.w;
                half4 c = i.tint;
                if (size < .03)
                {
                    // A fleck has a rough edge and one face catches the light.
                    p.y = p.y * 1.32 + p.x * .28;
                    c.a *= 1 - smoothstep(.03, .95, dot(p,p));
                    c.rgb *= .95 + p.x * .46;
                }
                else
                {
                    // Several overlapping eddies expand and separate as they rise.
                    float2 q = p * (4.3 - age * 1.6) + size * 123;
                    q += .62 * sin(q.yx * 1.7 + age * 2);
                    float swirl = sin(q.x + age) * cos(q.y - age) + .47 * sin(q.x * 2.4 - q.y * 1.7);
                    float edge = saturate(1 - dot(p,p) / min(1, .44 + age));
                    c.a *= smoothstep(0, .22, age) * edge * edge * saturate(.75 + .55 * swirl);
                    c.rgb *= 1 + swirl * .37;
                }
                return c;
            }
            ENDHLSL
        }
    }
}
