Shader "BORis/Harbour metalwork"
{
    Properties
    {
        [HideInInspector] _Optics("Annex, lantern, beam at C-07, snow", Vector) = (0,0,0,0)
        [HideInInspector] _Rotor("Emission axis", Vector) = (0,0,-1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Optics, _Rotor;
            CBUFFER_END
            float4 _BorisSky, _BorisCoast;
            #include "../../Art/MarineAir.hlsl"
            float3 _BorisSun;

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 uv : TEXCOORD2;
                half3 paint : COLOR;
            };

            Varyings Vert(float3 p : POSITION, float3 n : NORMAL, float4 colour : COLOR,
                          float2 uv : TEXCOORD0, float2 finish : TEXCOORD1)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(p);
                o.world = TransformObjectToWorld(p);
                o.normal = TransformObjectToWorldNormal(n);
                o.paint = colour.rgb * finish.y;
                o.uv = float4(uv,finish);
                return o;
            }

            float randomCell(float2 p)
            {
                float3 a = frac(p.xyx * float3(.107,.091,.129));
                a += dot(a, a.zyx + 33.71);
                return frac((a.x+a.z)*a.y);
            }

            float grit(float2 p)
            {
                float2 k = floor(p);
                float2 t = frac(p);
                t = t*t*(3-2*t);
                return lerp(lerp(randomCell(k),randomCell(k+float2(1,0)),t.x),
                            lerp(randomCell(k+float2(0,1)),randomCell(k+1),t.x),t.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 v = normalize(_WorldSpaceCameraPos - i.world);
                float distanceToEye = length(_WorldSpaceCameraPos - i.world);
                float2 uv = i.uv.xy;
                float day = _BorisSky.x, night = _BorisSky.y, storm = _BorisSky.z;
                float metal = 0, gloss = .23;
                float3 base = i.paint;
                float3 emission = 0;
                float grain = grit(uv * 6.15);
                float mottling = grit(uv * 1.4 + 9.57);
                float rivulet = grit(uv * float2(7.56,.77) + 2.87);
                float weathering = .29*mottling+.53*rivulet+.18*grain;
                float wet = 1-smoothstep(-.93,-.23,i.world.y + .39*(weathering-.5));
                float rain = storm * saturate(n.y*.56+.48);
                float roughening = saturate(weathering + grain*.32);
                int kind = int(i.uv.z + .5);
                if (kind < 2)
                {
                    // Enamel and exposed steel. Oxidation gathers in fine
                    // vertical trails, interrupted by horizontal plate joints.
                    float rust = smoothstep(.642,.87,weathering);
                    metal = (kind == 1 ? .69 : .14) * (1-rust);
                    gloss = lerp(.58,.21,roughening);
                    base = lerp(base*(.82+grain*.26+mottling*.12),float3(.21,.056,.024),rust*.76);
                }
                else if (kind == 2)
                {
                    float2 fibres = abs(n.y) > .66 ? float2(.89,13.81) : float2(8.12,.64);
                    float cut = grit(uv * fibres + mottling*.31);
                    base *= (.51 + cut*.59 + grain*.32);
                    gloss = .11 + cut*.135;
                }
                else if (kind == 3)
                {
                    base *= (.69 + .44*grain + .31*mottling);
                    float salt = smoothstep(.55,.82,grain) * wet * smoothstep(-1.28,-.73,i.world.y);
                    base = lerp(base, float3(.42,.34,.25), .45*salt*salt);
                    gloss = .135;
                }
                else
                {
                    // Window light and the rotating glazing are independent.
                    gloss = .71;
                    float edge = pow(1-saturate(dot(v,n)),3);
                    base += float3(.08,.14,.19)*edge;
                    if (kind == 4)
                        emission = _Optics.x * float3(2.9,1.09,.22) * (.85 + .2*grain);
                    else
                    {
                        float facing = saturate(dot(_Rotor.xyz,n));
                        float lobe = saturate(dot(_Rotor.xyz,v));
                        float through = .2 + .8*saturate(dot(n,v));
                        float intensity = .18 + through*pow(facing,6)*(.91 + 4*pow(lobe,64));
                        emission = _Optics.y * intensity * float3(1,.74,.38);
                    }
                }
                base = lerp(base, float3(.044,.062,.023), wet * (.12 + .46*rivulet));
                base *= (1-.49*wet)*(1-.205*rain);
                gloss = lerp(gloss,.63,max(wet,rain));
                float snow = _Optics.w * smoothstep(.49,.94,n.y + (mottling-.6)*.29);
                base = lerp(base,float3(.76,.81,.86),snow);
                half alpha = 1;
                BRDFData brdf;
                InitializeBRDFData(base, metal*(1-snow), half3(0,0,0), lerp(gloss,.2,snow), alpha, brdf);
                half3 sun = LightingPhysicallyBased(brdf, GetMainLight(), n, v);
                // Skylight on the shaded side must stay independent of the
                // player's task lamps behind the closed workshop curtains.
                float3 ambient = lerp(float3(.445,.353,.362),float3(.46,.55,.62),day);
                ambient = lerp(ambient,float3(.206,.274,.344),storm);
                ambient = lerp(ambient,float3(.024,.045,.088),night);
                float occlusion = saturate(.78+.27*n.y);
                // The pier sits in the shadow of the return wall. Vertical
                // streaks of oxidation cross the curved strips of sheet metal.
                float3 p = TransformWorldToObject(i.world);
                float pier = 1-step(40,unity_ObjectToWorld._m23);
                float underDeck = 1-smoothstep(-.58,.16,p.y);
                float shelter = (1-smoothstep(3.82,8.3,p.z)) * (1-smoothstep(3.2,4.3,p.y));
                float arch = smoothstep(2.6,2.87,p.y) * smoothstep(4.82,5.43,p.z);
                float underCanopy = (1-smoothstep(1.32,2.2,abs(p.x-.592))) *
                                    (1-smoothstep(.04,.48,abs(p.y))) * smoothstep(4,7,p.z);
                float flake = smoothstep(.33,.74,.64*grit(p.zy*float2(4.7,1.35))+.36*grain);
                float3 oxide = lerp(float3(.54,.45,.438),float3(.36,.51,.65),flake);
                float3 patina = lerp(1,oxide,arch);
                patina = lerp(patina,float3(.19,.28,.34),shelter);
                patina *= 1-.52*underDeck-.21*underCanopy;
                float3 quay = patina*(sun*.56+(brdf.diffuse+.21*brdf.specular)*ambient*occlusion);
                // Shaded ledges below the lantern balcony and the plinth.
                float shade = .69*exp(-abs(p.y-10.48)*2.86)+.54*exp(-abs(p.y-2.41)*3.9);
                float foot = 1-smoothstep(1.85,3.46,p.y+.45*(rivulet-.5));
                float3 tower = (.87*sun + (brdf.diffuse+.25*brdf.specular)*ambient*occlusion)*
                               (1-shade)*(1-foot*.38);
                float3 lit = lerp(tower,quay,pier);
                float visibility = MarineTransmission(distanceToEye,i.world.y,_BorisCoast.z);
                float3 air = lerp(float3(.254,.122,.101),float3(.382,.56,.67),day);
                air = lerp(air,float3(.19,.226,.277),storm);
                air = lerp(air,float3(.017,.03,.056),night);
                float clarity = exp2(-distanceToEye*(.00145 + storm*.0039));
                float3 body = lerp(MarineFog(),lerp(air,lit,clarity),visibility);
                return half4(body + emission*sqrt(clarity*visibility), 1);
            }
            ENDHLSL
        }
    }
}
