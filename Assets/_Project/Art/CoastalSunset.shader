Shader "BORis/Coastal sunset"
{
    Properties
    {
        [Enum(Sky,0,Water,1,Cladding,2,Stone,3,Paint,4)] _Surface ("Surface", Float) = 0
        _Tint ("Tint", Color) = (1,1,1,1)
        _Shore ("Waterline Z", Float) = 8.4
        _CloudVolume ("Cloud density", 3D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Surface, _Shore;
            CBUFFER_END
            TEXTURE3D(_CloudVolume);
            SAMPLER(sampler_CloudVolume);
            float4 _BorisSky;
            float3 _BorisSun;
            #define DAY _BorisSky.x
            #define NIGHT _BorisSky.y
            #define STORM _BorisSky.z
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 pos : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 color : COLOR;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float4 color : COLOR)
            {
                Varyings o;
                o.pos = TransformObjectToWorld(position);
                if(_Surface==1)
                {
                    float2 p=o.pos.xz;
                    // The front changes swell height, not phase. Scaling absolute time by
                    // a changing storm strength made old waves race or even run backwards.
                    float t=_Time.y;
                    float swell=sin(p.y*2.7+t*1.6+sin(p.x*.61)*.75)+.48*sin(p.y*4.05+p.x*.87+t*2.38);
                    o.pos.y+=swell*(.054+.115*STORM)*(1-smoothstep(18,42,p.y));
                }
                o.clipPos = TransformWorldToHClip(o.pos);
                o.normal = TransformObjectToWorldNormal(normal);
                o.color = color;
                return o;
            }
            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                    lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float clouds(float2 p)
            {
                float a=0, w=.52;
                [unroll] for(int j=0;j<5;j++)
                {
                    a+=noise(p)*w;
                    p=mul(float2x2(1.7,-1.2,1.2,1.7),p)+13;
                    w*=.5;
                }
                return a;
            }
            #define sun lerp(float3(-.413,.083,.907),_BorisSun,_BorisSky.w)
            float3 weather(float3 col)
            {
                col=lerp(col,dot(col,float3(.25,.55,.2))*float3(.42,.57,.74),STORM*.91);
                return lerp(col,col*float3(.033,.073,.178)+float3(.005,.009,.021),NIGHT);
            }
            float3 seaHorizon(float3 d)
            {
                return weather(lerp(float3(.28,.225,.31),float3(.12,.32,.49),DAY)
                    +exp(-abs(d.x-sun.x)*12)*float3(.54,.19,.04)*(1-DAY)*(1-STORM)*(1-NIGHT));
            }
            float3 sky(float3 d)
            {
                if(d.y<0) return seaHorizon(d);
                float h = max(0,d.y);
                float r = length(d-sun);
                float glow = exp(-3.6*r);
                float3 low = float3(.86,.43,.32)+float3(.75,.38,.07)*glow;
                float3 col = lerp(low,float3(.14,.20,.43),smoothstep(0,.49,h));
                col=lerp(col,float3(.045,.12,.28),smoothstep(.38,1,h));
                col=lerp(col,lerp(float3(.57,.74,.92),float3(.045,.27,.68),smoothstep(0,.82,h)),DAY);
                // March between cloud base and top. All rays use the same moving world-space volume.
                float facing=smoothstep(-.05,.58,-d.z);
                // Change density in place; keep the sampling slab fixed as the front passes.
                float bottom=lerp(69,39,facing);
                float thickness=lerp(32,61,facing);
                float3 origin=_WorldSpaceCameraPos;
                float start=max(0,(bottom-origin.y)/max(h,.025));
                float stride=thickness/(max(h,.025)*22);
                float3 pos=origin+d*(start+.5*stride);
                float3 wind=float3(.83,.013,.21)*_Time.y;
                float trans=1;
                float3 scatter=0;
                float3 edgeLight=lerp(float3(1,.49,.25)*(1+1.15*glow),float3(1.11,1.14,1.18),DAY);
                float3 overcast=lerp(float3(.16,.135,.235),float3(.31,.43,.63),DAY);
                [loop] for(int stepIndex=0;stepIndex<22;stepIndex++)
                {
                    float alt=(pos.y-bottom)/thickness;
                    float profile=smoothstep(0,.27,alt)*(1-smoothstep(.55,1,alt));
                    float3 uv=(pos+wind)*float3(.0046,.009,.0046);
                    float base=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,uv,0).r;
                    float detail=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,uv*3.1+wind*.002,0).r;
                    float threshold=.602-.114*facing-.152*STORM+.155*(1-profile);
                    float density=saturate((base+.29*(detail-.5)-threshold)*5)*profile;
                    if(density>.002)
                    {
                        float sunward=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,uv+sun*.048,0).r;
                        float shade=saturate((sunward-threshold)*4+.28*density);
                        float source=saturate(.89+.3*alt-.89*shade+.83*(base-sunward));
                        float opacity=1-exp(-density*min(stride,6)*.18);
                        scatter+=trans*opacity*lerp(overcast,edgeLight,source);
                        trans*=1-opacity;
                    }
                    if(trans<.022) break;
                    pos+=d*stride;
                }
                col+=float3(1,.57,.21)*(1-STORM)*(1-NIGHT)*(glow*.42+exp(-20*r)+3*(1-smoothstep(.026,.028,r)));
                col=lerp(col,scatter+trans*col,smoothstep(.027,.16,h));
                float star=step(.9986,hash(floor(d.xz/(h+.15)*540)))*smoothstep(.18,.5,h);
                float3 skyColor = weather(col)+star*NIGHT*trans*(1-STORM)*.48;
                return lerp(seaHorizon(d),skyColor,smoothstep(0,.075+.035*STORM,h));
            }
            float3 water(float3 p,float3 d,float distanceToEye)
            {
                float t=_Time.y;
                float2 uv=p.xz;
                float edge=p.z-_Shore;
                float coast=1-smoothstep(0,4,edge);
                float swell=cos(uv.y*2.7+t*1.6+sin(uv.x*.61)*.75);
                float chop=cos(uv.y*4.05+uv.x*.87+t*2.38);
                float2 slope=float2(.46*cos(uv.x*.61)*swell+.42*chop,2.7*swell+1.94*chop);
                float2 q=uv*float2(.7,1.38)+float2(.145,.53)*t;
                float2 small=uv*float2(3.2,6.1)+float2(-.37,1.19)*t;
                float ripple=noise(q);
                float detail=noise(small+ripple);
                float2 grad=float2(noise(q+float2(.12,0)),noise(q+float2(0,.12)))-ripple;
                float2 speck=float2(noise(small+ripple+float2(.17,0)),noise(small+ripple+float2(0,.17)))-detail;
                slope=slope*(.031+.041*STORM)+(.86+STORM*.63)*grad+speck*.62;
                float3 normal=normalize(float3(-slope.x,1,-slope.y));
                float3 reflected=reflect(d,normal);
                float facing=saturate(dot(-d,normal));
                float fresnel=.09+.91*pow(1-facing,4);
                float3 deep=lerp(float3(.009,.051,.081),float3(.035,.23,.213),coast+.19*ripple);
                float3 skyTint=lerp(float3(.49,.39,.45),float3(.108,.203,.36),saturate(reflected.y*2));
                skyTint=lerp(skyTint,float3(.33,.56,.81),DAY);
                float3 col=lerp(deep,skyTint,fresnel);
                float glint=saturate(dot(sun,reflected));
                col+=float3(1,.58,.26)*(pow(glint,260)*3+pow(glint,24)*.22)*(1-STORM)*(1-NIGHT);
                float roll=edge*3.4+t*1.69+noise(float2(p.x*.62,t*.17))*3;
                float breaking=sin(roll)*.27+ripple*.42+.54*detail;
                float lace=noise(uv*13+t*.37+detail)*.41+noise(uv*5-t*.29)*.59;
                float spray=smoothstep(.82,1.09,breaking+lace*.46+.14*STORM);
                float wash=1-smoothstep(-.52,1.4+1.55*STORM,edge+sin(roll)*.32);
                float foam=max(spray*(1-smoothstep(.2,2.4+STORM*2,edge)),wash*smoothstep(.21,.62,lace));
                foam=max(foam,STORM*smoothstep(.98,1.21,breaking+lace*.33));
                col=lerp(col,float3(.84,.84,.82),foam);
                return lerp(weather(col),seaHorizon(d),max(exp(-abs(d.y)*15),smoothstep(35,145-40*STORM,distanceToEye)));
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 p=i.pos, offset=p-_WorldSpaceCameraPos;
                float3 d=normalize(offset);
                float dist=length(offset);
                if (_Surface<.5) return half4(sky(d),1);
                if (_Surface<1.5) return half4(water(p,d,dist),1);

                float3 n=normalize(i.normal);
                float3 col=_Tint.rgb;
                float2 uv=float2(p.x+p.z*.34,p.y);
                float grain=noise(uv*28);
                if (_Surface<2.5)
                {
                    float2 tile=uv/float2(8,6);
                    tile.x+=.22*fmod(floor(tile.y),2.0);
                    float2 seam=abs(frac(tile+.5)-.5)/max(fwidth(tile),.0001);
                    float panel=hash(floor(tile));
                    float streak=noise(uv*float2(4,.23))*.6+noise(uv*float2(.47,.043))*.4;
                    col*=.37+panel*.21+grain*.08+streak*.28;
                    float2 cell=frac(tile);
                    float2 joint=min(cell,1-cell);
                    col*=.55+.45*smoothstep(.001,.013,min(joint.x,joint.y));
                    float salt=smoothstep(.63,.91,streak+.08*grain);
                    col=lerp(col,float3(.21,.09,.04),salt*(1-smoothstep(0,.5,1-cell.y))*.81);
                    float pin=length((joint-float2(.019,.024))*float2(8,6));
                    col*=1-.62*(1-smoothstep(.033,.045,pin))*(1-smoothstep(18,46,dist));
                    col*=.66+.34*smoothstep(0,.18,abs(frac((p.x-1.1)/36)-.5));
                    col*=lerp(.54,1,smoothstep(0,1.25,min(seam.x,seam.y)));
                    col*=.31+.69*smoothstep(-.7,1.8,p.y);
                    col*=1-.27*smoothstep(.32,.68,noise(uv*float2(2,.095)))*(1-smoothstep(-.5,2.4,p.y));
                    col*=1-.42*(1-smoothstep(.012,.065,abs(frac(p.y/3.6+.5)-.5)));
                    if (abs(p.y-10.5)<.44 && streak+grain*.32>.39) col=float3(.54,.249,.073);
                }
                if (_Surface>2.5 && _Surface<3.5)
                {
                    float wet=1-smoothstep(-1.04,-.35,p.y);
                    col*=i.color.rgb*(.58+grain*.34+noise(p.xz*4)*.26)*(.63+.37*n.y)*(1-.32*wet);
                    col+=wet*.042*pow(saturate(n.y),10)*float3(.62,.67,.91);
                    col*=.43+.75*smoothstep(-1,-.38,p.y);
                    col+=pow(saturate(dot(n,normalize(sun-d))),38)*float3(.095,.052,.025);
                }
                float lit=saturate(dot(n,sun));
                col*=float3(.48,.52,.76)+float3(1.02,.52,.21)*lit;
                float mist=smoothstep(4,196-78*STORM,dist);
                float3 haze=lerp(float3(.65,.385,.41),float3(.205,.154,.235),smoothstep(0,.72,d.y));
                col=weather(lerp(col,haze,mist));
                if(p.y>18 || dist>100)
                {
                    float bank=clouds(uv*.075+_Time.y*.004);
                    float vapor=smoothstep(27,112-STORM*29,p.y+bank*37-20);
                    col=lerp(col,sky(d),max(vapor,smoothstep(100,300,dist)));
                }
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
