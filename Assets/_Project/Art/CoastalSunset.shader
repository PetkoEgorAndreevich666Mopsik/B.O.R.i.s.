Shader "BORis/Coastal sunset"
{
    Properties
    {
        [Enum(Sky,0,Water,1,Cladding,2,Stone,3,Paint,4)] _Surface ("Surface", Float) = 0
        _Tint ("Tint", Color) = (1,1,1,1)
        _Shore ("Waterline Z", Float) = 8.4
        _CloudVolume ("Cloud density", 3D) = "white" {}
        [HideInInspector] _BorisCumulus ("Maritime bank", 3D) = "black" {}
        [HideInInspector] _BorisCumulusScale ("Bank scale", Vector) = (0,0,0,0)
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
                float4 _BorisCumulusScale;
                float _Surface, _Shore;
            CBUFFER_END
            TEXTURE3D(_CloudVolume);
            SAMPLER(sampler_CloudVolume);
            float4 _BorisSky;
            float4 _BorisMoon, _BorisAir, _BorisCoast;
            float3 _BorisSun;
            #include "CoastalSky.hlsl"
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
                // The 600 m sky box supplies directions, never an occluder
                // for the shipping lane beyond it. Keep solid surfaces at depth.
                if(_Surface<.5)
                {
                    // Reserve the far plane itself for Unity's skybox clear.
                    float4 skyDepth = mul(UNITY_MATRIX_P,float4(0,0,-.97*_ProjectionParams.z,1));
                    o.clipPos.z = o.clipPos.w * (skyDepth.z/skyDepth.w);
                }
                o.normal = TransformObjectToWorldNormal(normal);
                o.color = color;
                return o;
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
