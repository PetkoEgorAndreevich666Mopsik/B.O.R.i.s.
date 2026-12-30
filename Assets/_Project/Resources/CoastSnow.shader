Shader "BORis/Coast snow"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _BorisWinter, _BorisSky, _BorisCoast;

            struct Varyings
            {
                float4 clip : SV_POSITION;
                centroid float2 q : TEXCOORD0;
                nointerpolation half4 tint : COLOR;
            };

            Varyings Vert(float3 site : POSITION, float2 q : TEXCOORD0, float4 key : TEXCOORD1)
            {
                Varyings o;
                o.q = q;
                o.tint = 0;
                o.clip = float4(0,0,0,1);

                float intensity = saturate(_BorisWinter.x);
                // Thin the field by individual trajectories. The last few
                // flakes retain their contrast as the shower passes.
                float presence = smoothstep(key.w-.055,key.w+.035,intensity)*smoothstep(0,.115,intensity);
                [branch] if (presence < .001) return o;
                float t = _Time.y;
                float weight = key.y*key.y;
                float fall = 1.03 + .77*weight + .28*key.z;
                float cycle = key.x + t*fall/site.y;
                float age = frac(cycle);
                float2 shift = frac(floor(cycle)*float2(.618034,.414214) + key.zy)-.5;
                float drift = .44 + .49*key.z;
                float y = (1-age)*site.y-2;

                // Shared eddies travel along the facade. Individual aggregates
                // wobble and roll faster as they enter the lee of the balcony.
                float lee = 1-smoothstep(4,11,site.z);
                float flutter = 2.3+1.72*key.z+lee;
                float3 angle = float3(t*.91-site.x*.24-site.z*.11, t*flutter+key.x*41,
                                      t*1.37+site.z*.43+shift.x*3);
                float3 s,c;
                sincos(angle,s,c);
                float sway = .072+.053*lee-.04*weight;
                float3 p;
                p.x = site.x + shift.x*1.94 - (y-2)*drift + .49*s.x + sway*s.y;
                p.y = y + .125*s.z + sway*.68*c.y;
                p.z = site.z + shift.y*.73 + (y-2)*.065 + .156*c.x + .094*s.z;
                // Keep the whole footprint clear of the glazing, including the
                // open doorway. Opaque rails, deck and water supply depth tests.
                float3 toEye = _WorldSpaceCameraPos-p;
                float dist = length(toEye);
                float fade = smoothstep(.76,2.35,dist)*smoothstep(3.54,3.97,p.z);
                fade *= smoothstep(.0,.093,age)*smoothstep(-1.52,-.88,p.y);
                [branch] if (fade < .001) return o;
                float3 velocity = float3(fall*drift+.446*c.x+sway*flutter*c.y,
                                         -fall+.171*c.z-.68*sway*flutter*s.y,
                                         -.065*fall-.142*s.x+.129*c.z);
                float3 eye = toEye/max(.01,dist);
                float3 tangent = velocity-eye*dot(velocity,eye);
                float transverse = length(tangent);
                // Looking directly into the descent, the flake is nearly round.
                float3 axis = transverse > .015 ? tangent/max(.015,transverse) : UNITY_MATRIX_V[1].xyz;
                float3 side = cross(eye,axis);
                float roll = sin(t*(1.8+key.z*2.1)+key.x*62);
                axis += (.28*roll)*side;
                side = cross(eye,axis);

                // Beyond the inlet one sprite represents a group of flakes.
                // Compensate for subpixel coverage and soften nearby defocus.
                float size = (.0072+.011*weight)*(1+.13*roll);
                float cluster = smoothstep(7,60,dist);
                // Evaluate the same flake at display and raster resolution.
                // At reduced render scale the larger footprint should soften
                // the flake without increasing the total light in the bank.
                float2 heights = float2(_ScreenParams.y,GetScaledScreenParams().y);
                float2 footprint = 2*dist/max(1,heights*abs(UNITY_MATRIX_P._m11));
                float2 radius = max(size+.00084*dist,footprint*1.07);
                float blur = 1-smoothstep(1.7,4.5,dist);
                float2 width = min(radius*(1+.58*blur),dist*.0064);
                float2 span = min(width*(1.15+.36*cluster)+.012*transverse,dist*.013);
                o.clip = TransformWorldToHClip(p+side*(q.x*width.y)+axis*(q.y*span.y));

                float depth = smoothstep(5,59,dist);
                float alpha = presence*fade*(.51+.26*weight+.087*roll);
                alpha *= saturate((width.x*span.x)/max(1e-6,width.y*span.y));
                alpha *= (1-.48*blur)*(1-.73*depth)*(1-.68*saturate(_BorisCoast.z)*depth);
                float night = saturate(_BorisSky.y);
                float3 light = lerp(float3(.86,.924,.997),float3(.074,.104,.164),night);
                float warm = night*(1-smoothstep(3.7,6.7,p.z))*(1-smoothstep(2.4,4.2,p.y));
                light += warm*float3(.46,.21,.047);
                o.tint = half4(light,saturate(alpha));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float r2 = dot(i.q,i.q);
                float soft = saturate(1-r2);
                return half4(i.tint.rgb, i.tint.a*soft*soft);
            }
            ENDHLSL
        }
    }
}
