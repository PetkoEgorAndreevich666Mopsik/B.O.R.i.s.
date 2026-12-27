Shader "BORis/Basalt and splash zone"
{
    Properties
    {
        _BaseMap("Stone",2D)="gray" {}
        [Normal] _RockNormal("Breaks",2D)="bump" {}
        _Roughness("Pores",2D)="gray" {}
        _TideTile("Ripple, foam, caustic",2D)="gray" {}
        _WaterLevel("Datum",Float)=-1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _WaterLevel;
            CBUFFER_END
            #include "TideCommon.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_RockNormal);
            TEXTURE2D(_Roughness);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 p : TEXCOORD0;
                float3 n : TEXCOORD1;
                float2 finish : TEXCOORD2;
                float2 runup : TEXCOORD3;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 finish : TEXCOORD0)
            {
                Varyings v;
                v.p = TransformObjectToWorld(position);
                v.n = TransformObjectToWorldNormal(normal);
                v.finish = finish;
                float t = _Time.y;
                float2 q = v.p.xz;
                float2 unused;
                float shelter = Shelter(q);
                float flood = 0;
                if(shelter>0 && finish.x>2.5 && finish.x<3.5)
                    flood = shelter * Spill(t - .45);
                if (finish.x > 2.5 && finish.x < 3.5)
                {
                    // Attached end stays seated on the gravel.
                    float a = finish.y * finish.y;
                    v.p.z += a * (.042 * sin(t * 1.15 + v.p.x * 5) - .12 * flood);
                    v.p.y += a * (.027 * sin(t * 2.27 + v.p.z * 6) + .07 * flood);
                }
                float mean = BasinHeight(q);
                float response = 1 - (.933-.19*_BorisSky.z*_BorisSky.z)*shelter;
                v.runup.x = mean + response * Swell(q,t,unused);
                v.runup.y = mean + response * max(Swell(q,t-.39,unused),Swell(q,t-.97,unused)-.074);
                v.positionCS = TransformWorldToHClip(v.p);
                return v;
            }

            // Weighted gradients in the three planes. UVs are world metres
            // so that the rock grain retains scale across individual facets.
            void Plane(float2 uv, out float3 base, out float2 gradient, out float rough)
            {
                base = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                gradient = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal,sampler_BaseMap,uv)).xy;
                rough = SAMPLE_TEXTURE2D(_Roughness,sampler_BaseMap,uv).r;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.p;
                float3 N = normalize(i.n);
                float3 eye = _WorldSpaceCameraPos - p;
                float dist = length(eye);
                float3 V = eye / max(.0001,dist);
                float3 L = _BorisSun.xyz;
                float storm = _BorisSky.z;
                float night = _BorisSky.y;
                float day = _BorisSky.x;
                float kind = i.finish.x;
                float3 w = pow(abs(N),4);
                w /= max(.001,w.x + w.y + w.z);
                float3 x, y, z;
                float2 dx, dy, dz;
                float a, b, c;
                Plane(p.zy * .5, x, dx, a);
                Plane(p.xz * .5, y, dy, b);
                Plane(p.xy * .5, z, dz, c);
                float3 base = (x*w.x + y*w.y + z*w.z) * float3(.83,.97,1.235);
                // Pale mineral veins stay narrow even on the exposed plane.
                base = base / (1 + base*4.3);
                float rough = dot(float3(a,b,c), w);
                float3 g = w.x*float3(0,dx.y,dx.x) + w.y*float3(dy.x,0,dy.y) + w.z*float3(dz,0);
                g -= N * dot(g,N);
                float3 n = normalize(N + g * (kind > .5 ? .38 : .88));
                // Preserve the large, flat planes of the broken basalt.
                float3 facet = normalize(cross(ddy(p),ddx(p)));
                if (dot(facet,N) < 0) facet = -facet;
                if (kind < .5) n = normalize(lerp(n,facet,.48));
                if (dot(n,V) < 0) n = -n;
                float2 uv = float2(p.x + p.z * .73, p.y + p.z * .42);
                float variation = Tile(uv * .27).r;
                float grit = Tile(uv * .76).b;
                float growth = Tile((p.xz + p.y * .61) * .091).g;
                float roughLine = p.y + .115 * (variation-.5) + .084 * (grit-.5);
                float recent = max(i.runup.x, i.runup.y-.029);
                float wet = max(1-smoothstep(.008,.197,roughLine-recent),_BorisAir.x);
                wet = max(wet, .58*(1-smoothstep(-.89,-.64,roughLine)));
                float salt = smoothstep(-.77,-.59,roughLine)*(1-smoothstep(-.52,-.29,roughLine));
                float moss = (1-smoothstep(-.84,-.38,roughLine+.21*(variation-.5)))
                    * smoothstep(.34,.68,growth+.28*(grit-.4));

                if (kind < .5)
                {
                    base += salt * smoothstep(.58,.85,grit) * float3(.033,.032,.026);
                    base = lerp(base, base*float3(1.07,1.31,.77) + float3(.009,.019,.004), moss*.84);
                }
                else if (kind < 1.5)
                {
                    base = lerp(float3(.033,.027,.021),float3(.271,.082,.022),smoothstep(.35,.76,variation));
                    rough = .58;
                }
                else if (kind < 2.5)
                {
                    base = base * float3(.91,.85,.72) + float3(.166,.146,.117) * (.46 + .66 * variation);
                    float trail = abs(p.x - 11.77 + .225*(p.z-7.5) + .05*grit);
                    float rust = (1-smoothstep(.05,.32,trail)) * (.23 + .7*grit);
                    base = lerp(base, float3(.189,.064,.025), rust);
                }
                else if (kind < 3.5)
                {
                    base = lerp(float3(.043,.033,.014),float3(.183,.152,.049),i.finish.y);
                    rough = .38;
                }
                else base = float3(.34,.272,.182);

                float magnitude = kind > 2.5 && kind < 3.5 ? 1 : i.finish.y;
                float shelter = Shelter(p.xz);
                float shade = .52+.48*saturate((p.y+1.29)*1.05);
                float damp = lerp(1,.39, wet);
                base *= magnitude * shade * damp;
                float3 H = SafeNormalize(V+L);
                float sky = saturate(.5+.5*n.y);
                float3 fill = lerp(float3(.106,.082,.078),float3(.46,.52,.663),sky);
                fill *= (.82+.27*day) * (1-.25*storm);
                float3 sunTint = lerp(float3(1,.47,.193),float3(.996,.939,.85),day);
                float sunlit = (1-storm) * (1-night) * smoothstep(-.038,.038,L.y) * (1-.85*_BorisCoast.z);
                float diffuse = saturate(dot(n,L));
                float3 col = base * (fill + sunTint * diffuse * 1.12 * sunlit);
                float spec = pow(saturate(dot(n,H)),lerp(12,115,wet)) * (.038+.64*wet) * (1-.68*rough);
                float grazing = pow(1-saturate(dot(V,n)),4);
                float below = smoothstep(.001,.084,i.runup.x-p.y);
                // Only the exposed slick film reflects air. Once submerged
                // the interface and its highlight are on the water mesh.
                col += (1-below) * sunTint * spec * sunlit * saturate(diffuse*3);
                col += (1-below)*wet * (.004 + .061*grazing) * float3(.65,.75,.88);
                // A receding crest exposes only a narrow moving band of wet
                // rock. Static cracks channel the faster streaks downwards.
                float fall = smoothstep(.025,.36,recent-i.runup.x);
                float exposed = smoothstep(.008,.119,p.y-i.runup.x)
                    * (1-smoothstep(-.11,.047,roughLine-recent));
                float wall = (1-smoothstep(.26,.89,abs(N.y)))*(1-step(2.5,kind));
                float gutter = uv.x + .046*variation + .023*grit;
                float vein = Tile(float2(gutter*.71,p.y*.059)).a;
                float4 runoff = Tile(float2(gutter*1.36+.018*vein,p.y*.196+_Time.y*.221));
                float thread = smoothstep(.42,.93,vein*.78+runoff.b*.42);
                float beads = smoothstep(.29,.79,runoff.a+.26*grit)*thread;
                float drainage = exposed*fall*wall*(.027+.15*thread+.24*beads);
                col += drainage * lerp(float3(.72,.64,.57),float3(.55,.74,.93),day);
                float snowfall = _BorisAir.y * smoothstep(.54,.82,N.y+.18*(grit-.5))
                    * smoothstep(.12,.49,p.y - recent) * (.73 + .2*variation);
                col = lerp(col,float3(.53,.602,.697),snowfall);
                float caustic = Tile(p.xz*.324+n.xz*.013+_Time.y*float2(.013,.021)).a;
                caustic *= Tile(p.zx*.276+_Time.y*float2(.018,-.011)).a;
                col *= 1 + below * (shelter + .46) * caustic * 1.59 * sunlit;
                col *= 1 + below * shelter * float3(.32,.21,.13);
                col = lerp(col, col * float3(.12,.19,.32)+float3(.002,.003,.008),night);
                col += _BorisAir.w * (.072+.11*sky) * float3(.55,.71,.89);
                float fog = 1-exp(-dist*(.0014+.007*storm+.038*_BorisCoast.z));
                return half4(lerp(col,SeaHaze(-V),fog),1);
            }
            ENDHLSL
        }
    }
}
