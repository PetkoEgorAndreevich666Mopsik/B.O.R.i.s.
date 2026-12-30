Shader "BORis/Harbour metalwork"
{
    Properties
    {
        [HideInInspector] _Optics("Annex, lantern, beam at C-07, snow", Vector) = (0,0,0,0)
        [HideInInspector] _WaterLevel("Tide height", Float) = -1
        [HideInInspector] _Rotor("Emission axis", Vector) = (0,0,-1,0)
        [HideInInspector] _BaseColor("Caisson concrete", Color) = (1,1,1,1)
        [HideInInspector] _Gloss("Concrete gloss", Float) = .19
        [HideInInspector] _BaseMap("Concrete colour", 2D) = "white" {}
        [HideInInspector] _BumpMap("Concrete relief", 2D) = "bump" {}
        [HideInInspector] _Rough("Concrete roughness", 2D) = "gray" {}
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Optics, _Rotor, _BaseColor;
                float _WaterLevel, _Gloss;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Rough); SAMPLER(sampler_Rough);
            float4 _BorisSky, _BorisCoast, _BorisAir;
            #include "../../Art/MarineAir.hlsl"
            #include "../../Art/CastConcrete.hlsl"
            float3 _BorisSun;

            struct Varyings
            {
                float4 clip : SV_POSITION;
                centroid float3 world : TEXCOORD0;
                centroid float3 normal : TEXCOORD1;
                centroid float2 uv : TEXCOORD2;
                nointerpolation float finish : TEXCOORD3;
                nointerpolation half3 paint : COLOR;
                half contact : TEXCOORD4;
            };

            Varyings Vert(float3 p : POSITION, float3 n : NORMAL, float4 colour : COLOR,
                          float2 uv : TEXCOORD0, float2 finish : TEXCOORD1)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(p);
                o.world = TransformObjectToWorld(p);
                o.normal = TransformObjectToWorldNormal(n);
                o.paint = colour.rgb * finish.y;
                o.contact = colour.a;
                o.uv = uv;
                o.finish = finish.x;
                return o;
            }

            float HarborCell(float2 p)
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
                return lerp(lerp(HarborCell(k),HarborCell(k+float2(1,0)),t.x),
                            lerp(HarborCell(k+float2(0,1)),HarborCell(k+1),t.x),t.y);
            }

            #include "PierSurface.hlsl"

            // One coat of paint per plate. The ribs and screw heads are in
            // the mesh; the dark run-off starts at the foot of those fixings.
            float3 ShellPaint(float3 paint, float3 p, float streak, float grain, float footprint)
            {
                float side = atan2(p.x,-p.z) * (12 / TWO_PI);
                float seam = (.5 - abs(frac(side+.5)-.5)) * length(p.xz) * (TWO_PI / 12);
                float height = frac((p.y-2.51)/1.63)*1.63;
                float edge = min(seam,min(height,1.63-height));
                float joint = (1-smoothstep(.009,.047+footprint,edge)) * (.062/(.062+footprint));
                float runoff = 1-smoothstep(.014,.119+footprint,abs(seam-.08+.039*(grain-.5)));
                float stain = runoff * smoothstep(.27,.89,streak) * smoothstep(.21,1.57,height);
                float3 worn = lerp(paint, float3(.226,.079,.034), stain * .68);
                return worn * (1-.57*joint);
            }

            // Each pane reflects a different patch of sky, but all of them
            // look into one moving Fresnel optic behind the glazing.
            float3 Lantern(float3 position, float3 v, float3 n)
            {
                float3 offset = position - TransformObjectToWorld(float3(0,12.115,0));
                float3 right = SafeNormalize(cross(v,float3(0,1,0)));
                float2 spot = float2(dot(offset,right),dot(offset,cross(right,v)));
                spot.x -= .84*dot(_Rotor.xyz,right);
                spot.y *= 1.29;
                float radius = dot(spot,spot);
                float front = saturate(dot(n,_Rotor.xyz));
                float aligned = pow(saturate(dot(v,_Rotor.xyz)),88);
                float lens = (.23+.77*front*front) * (.44 + 2.38*aligned);
                float core = exp2(-radius*3.2);
                float spill = exp2(-radius*.87);
                return _Optics.y * (float3(1,.46,.094)*(.053 + .48*spill*lens)
                    + float3(1,.748,.369)*core*lens);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = SafeNormalize(i.normal);
                float3 v = SafeNormalize(_WorldSpaceCameraPos - i.world);
                float distanceToEye = length(_WorldSpaceCameraPos - i.world);
                float2 uv = i.uv;
                float3 p = TransformWorldToObject(i.world);
                float pier = 1-step(40,unity_ObjectToWorld._m23);
                int kind = int(i.finish + .5);
                float visibility = MarineTransmission(distanceToEye,i.world);
                // Finish 3 also denotes masonry on the lighthouse. Only the
                // pier caisson belongs to the concrete skin of the plant.
                [branch] if (pier > .5 && kind == 3)
                {
                    float bank;
                    float3 concrete=Caisson(i.world,p,n,v,i.contact);
                    float3 wall=FacadeAir(i.world,distanceToEye,concrete,bank);
                    concrete+=float3(.043,.065,.101)*_BorisAir.w*saturate(.42+.5*n.y-.31*n.x);
                    return half4(PierSpray(wall,concrete,v,distanceToEye,i.world.y,visibility,pier),1);
                }
                // Suppress detail smaller than a pixel from C-07. Grazing
                // bevels and the handrail can cover just one sample of MSAA.
                float footprint = min(.38,max(length(ddx(uv)),length(ddy(uv))));
                float detail = 1-smoothstep(.073,.22,footprint);
                float day = _BorisSky.x, night = _BorisSky.y, storm = _BorisSky.z;
                float metal = 0, gloss = .23;
                float3 base = saturate(i.paint);
                float3 emission = 0;
                float grain = lerp(.5,grit(uv * 6.15),detail);
                float mottling = grit(uv * 1.4 + 9.57);
                float rivulet = lerp(.5,grit(uv * float2(7.56,.77) + 2.87),detail);
                float weathering = .29*mottling+.53*rivulet+.18*grain;
                float wet = 1-smoothstep(-.93,-.23,i.world.y + .39*(weathering-.5));
                float rain = max(storm*(1-_BorisWinter.x),_BorisWinter.z) * saturate(n.y*.56+.48);
                float roughening = saturate(weathering + grain*.32);
                float cover = pier * CoveredDeck(p);
                if (pier > .5)
                {
                    PierSurface(p,n,uv,kind,i.world.y,grain,mottling,rivulet,footprint,base,metal,gloss,wet);
                    rain *= 1-.87*cover;
                }
                else if (kind < 2)
                {
                    // Enamel and exposed steel. Oxidation gathers in fine
                    // vertical trails, interrupted by horizontal plate joints.
                    float rust = smoothstep(.642,.87,weathering);
                    metal = (kind == 1 ? .69 : .14) * (1-rust);
                    gloss = lerp(.58,.21,roughening);
                    base = lerp(base*(.82+grain*.26+mottling*.12),float3(.21,.056,.024),rust*.76);
                    // Separate the ivory and brick enamel from the ochre ladder.
                    if (pier < .5 && kind == 0 && p.y>2.51 && p.y<10.67 &&
                        (i.paint.g > .53 || i.paint.g < .18))
                        base = ShellPaint(base,p,rivulet,grain,footprint);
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
                    if (pier < .5)
                    {
                        // Green-brown belt below the cap stones. Wind-blown salt
                        // dries above it, breaking across the large cut blocks.
                        float level = p.y + .42*(mottling-.5) + .24*(grain-.5);
                        float growth = smoothstep(.14,.63,level)*(1-smoothstep(.79,1.37,level));
                        float scale = smoothstep(.61,.89,weathering)*smoothstep(.67,1.14,level);
                        base = lerp(base,float3(.076,.079,.022),growth*(.53+.35*grain));
                        base = lerp(base,float3(.37,.34,.29),scale*.43);
                        wet = max(wet,1-smoothstep(.57,1.52,level));
                    }
                }
                else
                {
                    // Window light and the rotating glazing are independent.
                    gloss = .53;
                    float edge = pow(1-saturate(dot(v,n)),3);
                    base = base*.68 + float3(.049,.087,.17)*edge;
                    if (kind == 4)
                    {
                        float2 pane = (p.xy-float2(-4.641,3.28))*float2(1,1.34);
                        float warm = 1-.52*saturate(dot(pane,pane));
                        emission = _Optics.x * float3(1.98,.624,.092)*warm*(.87+.18*grain);
                    }
                    else
                        emission = Lantern(i.world,v,n);
                }
                base = lerp(base, float3(.044,.062,.023), wet * (.12 + .46*rivulet));
                base *= (1-.49*wet)*(1-.205*rain);
                gloss = lerp(gloss,.63,max(wet,rain));
                float frost = _Optics.w * (1-.95*cover);
                if (pier < .5)
                {
                    float pocket = (.69*mottling+.31*grain)-.5;
                    float cold = smoothstep(.71,1.77,p.y+.26*pocket);
                    frost = cold*smoothstep(.04,.91,frost+.54*pocket*4*frost*(1-frost));
                }
                float snow = frost * smoothstep(.49,.94,n.y + (mottling-.6)*.29);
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
                float3 quay = PierLighting(p,n,sun,ambient,brdf.diffuse+.21*brdf.specular,
                    occlusion,i.contact,cover,day,night,storm);
                // The station is beyond the shop's cascaded shadows. Recesses
                // under the gallery, side landing and annex eaves hold shade.
                float sideDeck = (1-smoothstep(.68,1.44,length(p.xz-float2(2.72,-.76))))
                    *exp(-abs(p.y-6.44)*3.5);
                float wing = (1-smoothstep(2.27,2.73,abs(p.x+4.13)))
                    *(1-smoothstep(1.79,2.03,abs(p.z+.396)));
                float eave = wing*exp(-abs(p.y-4.32-(p.z+.43)*.162)*4.2);
                float shade = .69*exp(-abs(p.y-10.48)*2.86)+.49*exp(-abs(p.y-2.41)*3.9)
                    + .46*sideDeck + .56*eave;
                float foot = 1-smoothstep(1.85,3.46,p.y+.45*(rivulet-.5));
                // Warm sky wrap at low sun angles. Limit isolated highlights
                // on the wet steps and glossy metal viewed at grazing angles.
                float sunset = (1-day)*(1-night)*(1-storm);
                float wrap = saturate(dot(n,_BorisSun)+.37);
                float3 sky = ambient*(.93-.19*sunset)+float3(.72,.265,.099)*wrap*sunset;
                float3 key = min(.64,sun*.87)+.57*(1-exp(-max(0,sun*.87-.64)*1.7));
                // A slit below the departing bank. Keep the lee side in
                // cool skylight until the cloud has passed the headland.
                float gap=_BorisFront.w*sunset*smoothstep(-.02,.064,_BorisSun.y);
                float edge=smoothstep(-.25,.21,dot(n,_BorisSun));
                sky*=lerp(1,float3(.46,.58,.79),gap*(1-edge));
                sky+=float3(.39,.16,.046)*gap*edge;
                if(kind==3) key=min(key,.26+.34*base);
                float3 tower = (key + (brdf.diffuse+.25*brdf.specular)*sky*occlusion)*
                               (1-saturate(shade))*(1-foot*.38);
                // Light on the reveals and the stone immediately below the
                // sill. No extra point light or bloom on the waterline.
                float3 sill = (p-float3(-4.641,3.08,-2.122))*float3(1.19,1.36,2.13);
                float spill = exp2(-dot(sill,sill)*1.88);
                tower += _Optics.x * spill * float3(.23,.086,.012) * (.43+base);
                float3 lit = lerp(tower,quay,pier);
                float3 air = lerp(float3(.254,.122,.101),float3(.382,.56,.67),day);
                air = lerp(air,float3(.19,.226,.277),storm);
                air = lerp(air,float3(.017,.03,.056),night);
                // A rain curtain softens the distant lighthouse sooner than the
                // foot of the nearby pier. Keep the lit lantern visible through it.
                float curtain=smoothstep(.55,.94,storm)*smoothstep(27,94,distanceToEye);
                air=lerp(air,float3(.086,.138,.194)*(1-.90*night),.86*curtain);
                air=lerp(air,SnowHaze(),_BorisWinter.x*.54);
                float clarity = exp2(-distanceToEye*(.00145 + storm*.0039 + .0056*curtain));
                clarity = lerp(clarity,exp2(-distanceToEye*.00168),_BorisWinter.x);
                air+=float3(.079,.105,.139)*_BorisAir.w;
                lit+=float3(.043,.065,.101)*_BorisAir.w*saturate(.42+.5*n.y-.31*n.x);
                float3 mist = lerp(MarineVeil(-v,MarineRim(-v,_BorisSun)),SnowHaze(),_BorisWinter.x);
                float3 body = lerp(mist,lerp(air,lit,clarity),visibility);
                body=PierSpray(body,lit,v,distanceToEye,i.world.y,visibility,pier);
                return half4(body + emission*sqrt(saturate(clarity*visibility)), 1);
            }
            ENDHLSL
        }
    }
}
