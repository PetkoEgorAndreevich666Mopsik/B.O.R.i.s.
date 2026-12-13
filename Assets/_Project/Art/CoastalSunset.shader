Shader "BORis/Coastal sunset"
{
    Properties
    {
        [Enum(Sky,0,Water,1,Cladding,2,Stone,3,Paint,4)] _Surface ("Surface", Float) = 0
        _Tint ("Tint", Color) = (1,1,1,1)
        _Shore ("Waterline Z", Float) = 8.4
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
                    float t=_Time.y*(1+STORM*.56);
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
                float2 uv=d.xz/(h+.08)*2.1+float2(6.7+_Time.y*.003,3.8);
                float mass=clouds(uv)+.17*STORM;
                float rim=clouds(uv+float2(.03,-.08));
                float3 warm=float3(1,.43,.21)*(.8+1.6*glow);
                float3 shade=lerp(float3(.31,.18,.27),float3(.095,.095,.18),saturate(h*1.6));
                float3 vapor=lerp(lerp(warm,1.15,DAY),lerp(shade,float3(.41,.52,.71),DAY),smoothstep(.43,.69,rim));
                vapor+=.25*saturate((mass-rim)*6)*float3(1,.79,.64);
                col=lerp(col,vapor,smoothstep(.398,.57,mass)*smoothstep(.015,.14,h));
                col+=float3(1,.57,.21)*(1-STORM)*(1-NIGHT)*(glow*.42+exp(-20*r)+3*(1-smoothstep(.026,.028,r)));
                // Low cloud bank above the works. Use the same directional field
                // for both sides of the transition from geometry to distant sky.
                float bankFacing=smoothstep(-.31,.24,-d.z);
                if(bankFacing>.01 && h>.04)
                {
                    // Independent layers slide along the high wall and catch light on their edges.
                    float2 dome=d.xz/(h+.48)*7;
                    float3 bank=0;
                    float mask=0;
                    [unroll] for(int k=0;k<3;k++)
                    {
                        float2 q=dome*(1+.31*k)+float2(_Time.y*(.009+.004*k),5.24*k);
                        float mass3=clouds(q)+.20*h+.11*STORM;
                        float opacity=smoothstep(.38,.61,mass3);
                        float rim3=clouds(q+float2(-.085,.06));
                        float light=saturate((mass3-rim3)*1.8-.025);
                        float3 surface=lerp(float3(.114,.129,.229),float3(.93,.51,.36),light);
                        surface=lerp(surface,float3(.42,.6,.81)+.45*light,DAY);
                        bank=lerp(bank,surface,opacity);
                        mask=lerp(mask,1,opacity);
                    }
                    col=lerp(col,bank,mask*bankFacing*smoothstep(.06,.45,h));
                }
                float star=step(.9986,hash(floor(d.xz/(h+.15)*540)))*smoothstep(.18,.5,h);
                return weather(col)+star*NIGHT*(1-STORM)*.48;
            }
            float3 water(float3 p,float3 d,float distanceToEye)
            {
                float t=_Time.y*(1+STORM*.67);
                float2 uv=p.xz;
                float swell=noise(uv*float2(.53,1.9)+float2(.14,.55)*t);
                float ripples=noise(uv*float2(2.5,9)+swell+float2(-.21,.7)*t);
                float crest=saturate(swell*.65+ripples*.35);
                float reflected=exp(-abs(d.x-sun.x)*12)*(1-STORM)*(1-NIGHT)*(1-DAY*.79);
                float3 deep=lerp(float3(.014,.056,.103),float3(.095,.24,.31),crest);
                float3 horizon=seaHorizon(d);
                float3 col=deep*(.84+.16*DAY);
                col+=float3(.26,.17,.18)*smoothstep(.55,.87,crest);
                col+=float3(2.7,1.26,.36)*smoothstep(.64,.77,crest+reflected*.23)*reflected;
                float edge=p.z-_Shore;
                float phase=edge*4+t*1.5+noise(float2(p.x*.58,t*.15))*3;
                float froth=noise(uv*16+t*.31)*.34+noise(uv*6-t*.38)*.23;
                float foam=smoothstep(.73,1.12,sin(phase)*.3+ripples*.45+froth+.25+.14*STORM)
                    *(1-smoothstep(.05,2.4+STORM*2,edge));
                foam=max(foam,STORM*smoothstep(.73,.92,crest+froth*.23));
                col=lerp(col,float3(.86,.77,.71),foam);
                return lerp(weather(col),horizon,max(exp(-abs(d.y)*12),smoothstep(27,152,distanceToEye)));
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
