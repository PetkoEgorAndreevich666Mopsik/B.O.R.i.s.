Shader "BORis/Spray on basalt"
{
    Properties
    {
        [HideInInspector] _WakeTime("Seconds after arrival",Float)=999
        _WaterLevel ("Datum",Float)=-1
        _TideTile ("Entrained air and streaks",2D)="gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-52" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _WaterLevel, _WakeTime;
            CBUFFER_END
            #include "TideCommon.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                float2 strand : TEXCOORD1;
                float2 strength : TEXCOORD2;
            };

            Varyings Vert(float3 site : POSITION, float2 corner : TEXCOORD0, float4 seed : TEXCOORD1)
            {
                Varyings v;
                float t = _Time.y;
                float storm = _BorisSky.z;
                [branch] if (seed.w>=2)
                {
                    // The pulse reaches the landing a fraction of a second
                    // after the sill. Launch once and preserve that impulse.
                    float elapsed=frac(t*(1.04+.62*seed.x)+seed.z)/(1.04+.62*seed.x);
                    float delay=.63*distance(site.xz,float2(2.24,10.38));
                    float power=Spill(t-elapsed-delay);
                    float3 speed=float3((seed.y-.5)*1.16,(.7+.76*seed.z)*power,-.19-.47*frac(seed.w));
                    float3 side=normalize(float3(speed.y-9.81*elapsed,-speed.x,.41));
                    float3 droplet=site+speed*elapsed;
                    droplet.y+=BasinHeight(site.xz)+.032*power-4.905*elapsed*elapsed;
                    droplet+=side*corner.x*(.0028+.0028*seed.y);
                    droplet+=(corner.y-.5)*.012*(speed-float3(0,9.81*elapsed,0));
                    float fade=smoothstep(.01,.038,elapsed)*(1-smoothstep(.12,.21,elapsed/max(.1,speed.y)));
                    v.positionCS=TransformWorldToHClip(droplet);
                    v.corner=corner;
                    v.strand=0;
                    v.strength=float2(.78*power*fade,0);
                    return v;
                }
                float gale = smoothstep(.32,1,storm);
                float stream = step(1,seed.w);
                float spin = frac(seed.w);
                float duration = 1.07+.36*spin;
                float age = frac(t/duration + seed.y)*duration;
                float release = t-age;
                WaveField wave = Ocean(site.xz,release,_WakeTime-age);
                float h = wave.height;
                // Only the rising seaward face of a crest drives a strong
                // jet. A deeply submerged lip loses its breaking action.
                float head = _WaterLevel + h - site.y;
                // The incoming crest loses energy on the submerged step.
                // Its vertical run-up is small, but the lip still throws spray.
                float front = smoothstep(-.08,.96,wave.incident);
                float flush = smoothstep(-.23,.026,head)*(1-smoothstep(.42,1.21,head));
                float impact = flush*smoothstep(.072,.224,h+.055*front)*(.084+.916*front);
                // The exposed spur takes a direct hit. Recessed edges
                // throw only a low spray across the pool.
                float spur = smoothstep(2.95,4.08,site.x)*(1-smoothstep(6.1,8.52,site.x));

                // Flight is in world metres, with wind along the shore (+X)
                // and towards the rail (-Z). Outer filaments tear off faster.
                float gust = sin(3.91*release + 3.12*site.x + 5.37*spin);
                float lift = (.43+.57*seed.z)*(.95+.093*gust);
                float vy = (1.87+gale*(2.34+3.81*spur))*lift*(.73+.27*impact);
                float3 launch = float3((seed.x-.51)*3.15+gale*.42,vy,-.08-1.27*spin);
                float3 accel = float3((1.01+gale*3.43)*(.61+.74*seed.y+.18*gust),-9.81,-.18-.83*gale);
                float3 velocity = launch + accel*age;
                float3 p = site + age*(launch+.5*age*accel);
                p.y += clamp(head,-.23,.15);
                float cloud = .5+.5*sin(27*site.x + 5*release + 11*seed.y);
                float3 side = normalize(float3(velocity.y+.17,-velocity.x,.35+seed.x));
                // A short section travels with a *single* moving parcel.
                // Never join different releases into a visible flight arc.
                float delta = (corner.y-.5)*lerp(.0021+.0027*seed.z,.038+.048*cloud,stream);
                p += (velocity+.5*delta*accel)*delta;
                float width = lerp(.0027+.0048*cloud,(.067+age*.23)*(.53+.75*cloud),stream);
                p += side*width*(corner.x + stream*(1-abs(2*corner.y-1))*.41*gust);
                float visibility = smoothstep(1.95,3.05,distance(_WorldSpaceCameraPos,p))
                    * smoothstep(6.62,7.67,p.z);
                float fade = smoothstep(.009,.057,age)*(1-smoothstep(.36+.18*spur,1.035-.17*stream,age));
                v.positionCS = TransformWorldToHClip(p);
                v.corner = corner;
                v.strand = float2(seed.x + corner.x*(.074+.093*age),spin+corner.y*.137+age*.061);
                v.strength = float2(impact*visibility*fade*(.42+.58*gale)*(.46+.71*spur),stream);
                return v;
            }

            half4 Frag(Varyings v) : SV_Target
            {
                float across = saturate(1-v.corner.x*v.corner.x);
                float opacity = across*(.63+.37*v.corner.y);
                if (v.strength.y>.5)
                {
                    // Stretch the fine foam structure along the path of the
                    // burst. The same parcel keeps its pattern as it travels.
                    float4 macro = Tile(v.strand);
                    float4 torn = Tile(v.strand*float2(2.7,3.3) + macro.rg*.052);
                    float density = smoothstep(.31,.83,macro.b*.71 + torn.a*.42 + torn.g*.32);
                    float ends = 4*v.corner.y*(1-v.corner.y);
                    opacity = ends*across*(.041+.58*density)*(.33+.67*torn.b);
                }
                float3 light = AirTint(lerp(float3(.89,.74,.67),float3(.86,.925,.98),_BorisSky.x));
                light += _BorisAir.w*float3(.41,.63,.93);
                return half4(light*(1.23-.23*v.strength.y),saturate(opacity*v.strength.x));
            }
            ENDHLSL
        }
    }
}
