Shader "BORis/C-07/Phosphor"
{
    Properties { _Power ("Power", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Power;
            CBUFFER_END

            struct Input { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 panel : TEXCOORD0;
                float3 view : TEXCOORD1;
                half3 normal : TEXCOORD2;
            };

            Varyings Vert(Input v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.vertex.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.view = GetWorldSpaceViewDir(ws);
                o.normal = TransformObjectToWorldNormal(v.normal);
                // The glass UVs span the 1000 x 410 mm face of the dome.
                o.panel = v.uv * 2 - 1;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 eye = normalize(i.view);
                half3 normal = normalize(i.normal);
                // Allow reflected light to move across the rolled edge while
                // keeping the background behind the type dark in direct sun.
                half3 reflected = reflect(-eye, normal);
                half grazing = 1 - saturate(dot(normal,eye));
                half window = smoothstep(.18, .54, reflected.y);
                float2 p = abs(i.panel) * float2(.500, .205);
                float2 q = max(0, p - float2(.445, .150));
                float edge = saturate(length(q) / .055);
                half sheen = (.002 + .008 * window) * (.28 + grazing * 2 + edge);
                half3 glass = half3(.002, .0017, .0016) + sheen * half3(1, .85, .68);

                // The raster resolves only on approach. Suppress moiré at a distance.
                float scanY = i.panel.y * 59;
                float scan = 1 + .11 * cos(6.2831853 * scanY) * (1 - smoothstep(.25, .5, fwidth(scanY)));
                half halo = edge * edge * edge;
                half rim = halo * halo * halo;
                half3 phosphor = half3(.014, .0041, .0009) * scan;
                phosphor += half3(1, .32, .038) * (.062 * halo + (.29 + .48 * window) * rim);
                return half4(glass + _Power * phosphor, 1);
            }
            ENDHLSL
        }
    }
}
