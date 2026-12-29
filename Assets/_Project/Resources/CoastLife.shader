Shader "BORis/Coastal neighbours"
{
    Properties
    {
        [HideInInspector] _Inspector("Inspector", Float) = 0
        [HideInInspector] _Launch("Service launch", Float) = 0
        [HideInInspector] _Saloon("Voyage seconds and variation", Vector) = (0,0,0,0)
        [HideInInspector] _Vessel("Island line", Float) = 0
        [HideInInspector] _RouteFade("Visibility", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Saloon;
            float _Vessel, _Launch, _RouteFade, _Inspector;
        CBUFFER_END
        // Same interleaved screen-space mask on all submeshes and on depth.
        // It keeps the decks opaque to each other as the ship emerges from haze.
        void RouteCoverage(float2 pixel)
        {
            if(_RouteFade<1)
            {
                float mask=frac(52.982*frac(dot(floor(pixel),float2(.06711056,.00583715))));
                clip(_RouteFade-max(mask,.0001));
            }
        }
        struct DepthSample {float4 positionCS:SV_POSITION; half3 normalWS:TEXCOORD0;};
        DepthSample DepthVertex(float3 p:POSITION,float3 normal:NORMAL)
        {
            DepthSample o;
            o.positionCS=TransformObjectToHClip(p);
            o.normalWS=TransformObjectToWorldNormal(normal);
            return o;
        }
        half4 DepthFragment(DepthSample i):SV_Target
        {
            RouteCoverage(i.positionCS.xy);
            return half4(SafeNormalize(float3(i.normalWS)),0);
        }
        ENDHLSL
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _BorisSky, _BorisCoast, _BorisAir, _BorisProbe;
            #include "../Art/MarineAir.hlsl"
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 p : TEXCOORD0;
                centroid half3 n : TEXCOORD1;
                centroid half4 tint : COLOR;
                float3 local : TEXCOORD2;
                nointerpolation half lamp : TEXCOORD3;
            };
            Varyings Vert(float3 p : POSITION, float3 n : NORMAL, half4 tint : COLOR)
            {
                Varyings o;
                o.local=p;
                o.p=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n);
                o.tint=tint;
                // Emission is a per-part tag, never a gloss value interpolated
                // across a silver flank. 1 = lamp, 2 = cabin or portlight.
                o.lamp=abs(tint.a-.5)<.001 ? 2 : step(.989,tint.a);
                return o;
            }
            float paintHash(float2 p)
            {
                float3 a=frac(p.xyx*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }

            #include "IslandSaloon.hlsl"

            float grain(float2 p)
            {
                float2 ij=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(paintHash(ij),paintHash(ij+float2(1,0)),f.x),
                    lerp(paintHash(ij+float2(0,1)),paintHash(ij+1),f.x),f.y);
            }

            half3 launch(Varyings i, Light sun, half3 sky, half3 ambient, half3 v)
            {
                float3 q=i.local;
                float2 p=float2(q.x+.58*abs(q.z),q.y);
                half3 n=SafeNormalize(float3(i.n));
                half sunlit=saturate(dot(n,sun.direction))*sun.shadowAttenuation;
                half edge=1-saturate(dot(n,v));
                half3 direct=sun.color*sunlit;
                half dusk=1-.88*_BorisSky.x;
                if(i.lamp>.5 && i.lamp<1.5) return i.tint.rgb*(ambient+direct+.43+1.35*dusk);
                // The two wheelhouse panes catch different parts of the sky.
                // Only the after window has a warm chart light behind it.
                if(i.lamp>1.5)
                {
                    float level=smoothstep(1.88,2.51,q.y);
                    half lit=step(i.tint.b,i.tint.r);
                    half3 glass=sky*(.037+.22*level+.36*edge*edge)+.16*i.tint.rgb;
                    glass+=direct*.044*level;
                    return glass+half3(.56,.24,.068)*lit*dusk*(.28+.72*level);
                }
                float runs=grain(p*float2(9.4,1.46));
                float fleck=grain(p*16.7);
                float spray=1-smoothstep(.06,.55,q.y+.13*(runs-.5));
                float salt=1-smoothstep(.012,.077,abs(q.y-.19+.065*(runs-.5)));
                float eave=1-smoothstep(.01,.21,abs(q.y-2.58));
                float deck=1-smoothstep(.01,.18,abs(q.y-.855));
                float shadow=1-.35*eave-.27*deck*(1-smoothstep(1.16,1.36,abs(q.z)));
                float wear=smoothstep(.65,.88,runs*.55+.45*fleck);
                half3 base=i.tint.rgb*(.88+.11*runs+.13*fleck)*(1-.38*spray);
                base=lerp(base,half3(.157,.085,.04),wear*(.08+.18*spray));
                base+=half3(.058,.078,.062)*salt*(.43+fleck);
                half3 col=base*(ambient*shadow+direct*.86);
                col+=sky*(.011+.094*edge*edge+.045*spray)*shadow;
                half shine=pow(saturate(dot(n,SafeNormalize(v+sun.direction))),38);
                return col+direct*shine*(.08+.27*spray+.12*i.tint.a);
            }

            half3 packet(Varyings i, Light sun, half3 sky, half3 ambient, half3 v)
            {
                float3 pos=i.local;
                float y=pos.y;
                half3 n=SafeNormalize(float3(i.n));
                // The yard plates are staggered at each strake. Use metres in
                // the vessel frame so welds and drip marks follow every turn.
                float2 p=float2(pos.x+abs(pos.z)*.334,y);
                float fade=saturate((124-distance(i.p,_WorldSpaceCameraPos))*.02);
                float2 panel=p/float2(4.7,1.435);
                panel.x+=.5*floor(panel.y);
                float2 edge=abs(frac(panel+.5)-.5)*float2(4.7,1.435);
                float seam=min(edge.x,edge.y);
                float deck=step(6.0,y);
                float rust=grain(p*float2(6.5,.53))*.68+grain(p*float2(2.125,.285))*.32;
                float wear=grain(p*5.28)*.2+grain(p*.73)*.13;
                float spray=1-smoothstep(.1,1.28,y+.48*(rust-.5));
                float brine=saturate(1-abs(y-.4-.15*rust)*6);
                float coat=.84+wear+.067*(paintHash(floor(panel))-.5);
                float seamShadow=1-smoothstep(.006,.049,seam);
                coat*=1-fade*(.19*seamShadow*(1-deck)+.17*rust);
                float under=min(abs(y-9.66),min(abs(y-13.48),abs(y-17.31)));
                float shade=1-.55*(1-smoothstep(.02,.48,under))*deck;
                float zinc=smoothstep(.68,.87,rust+.42*wear)*(1-.79*deck);
                if(i.lamp>.5 && i.lamp<1.5) return i.tint.rgb*(.8+1.43*(1-_BorisSky.x));
                half3 paint=i.tint.rgb*coat;
                paint=lerp(paint,half3(.158,.069,.024),fade*zinc*(.15+.28*(1-shade)));
                paint=lerp(paint,half3(.144,.184,.143),brine*.43);
                paint*=1-.56*spray;
                float top=step(4.7,y);
                float water=grain(float2(p.x*.76,p.y*5.8)+_Time.y*float2(.37,-.225));
                half view=pow(1-saturate(dot(n,v)),3);
                half3 col=paint*(ambient*shade+sun.color*sun.shadowAttenuation*saturate(dot(n,sun.direction))*.72);
                col+=sky*(.013+.129*view+.056*spray)*shade;
                col+=(1-top)*half3(.015,.029,.039)*water*(.86-.68*_BorisSky.y);
                // Project warm spill below each passenger deck. A fraction of
                // compartments are dark and individual window mullions occlude the light.
                float room=floor((pos.x+23.85)/2.16);
                float bay=frac((pos.x+23.85)/2.16);
                float light=paintHash(float2(room,step(10,y)));
                float dusk=1-.91*_BorisSky.x;
                float spill=exp(-abs(y-5.92)*1.9)*smoothstep(.03,.49,bay)*(1-smoothstep(.54,.97,bay));
                col+=half3(.131,.057,.016)*spill*step(-24,pos.x)*step(pos.x,19)*dusk;
                half gloss=pow(saturate(dot(n,SafeNormalize(sun.direction+v))),32);
                col+=sun.color*gloss*saturate(dot(n,sun.direction))*sun.shadowAttenuation*(.09+.2*spray);
                // Only the two rows of side panes look into the saloons.
                // Portlights and the bridge keep their own lighting.
                float row=step(10,y);
                float sill=y-(7.86+3.87*row);
                if((i.lamp>1.5 || abs(i.tint.a-.72)<.002) && abs(sill)<.86
                    && abs(abs(pos.z)-(6.337-.29*row))<.049 && abs(pos.x+2.25)<(21.3-2.16*row))
                {
                    half3 pane=sky*(.045+.22*view+.12*smoothstep(-.3,.7,sill));
                    return IslandSaloon(pos,i.tint.rgb,_Saloon.x,_Saloon.y,dusk,pane,fade);
                }
                if(i.lamp>1.5)
                {
                    // Deep reveals, the top of a seat back and a warm ceiling.
                    // Blend subpixel details out on the distant crossing.
                    float centre=y<6 ? 3.6 : (y<10 ? 7.86 : (y<14 ? 11.73 : 16.25));
                    float level=y-centre;
                    float interior=.72+.41*smoothstep(-.6,.26,level);
                    float shadeEdge=smoothstep(.62,.85,abs(level));
                    float seat=1-smoothstep(-.56,-.42,level+.12*light);
                    float detail=1-fade*(.34*shadeEdge+.39*seat*step(.35,light));
                    float radiance=(.78+.37*light)*interior*detail;
                    half3 pane=sky*(.045+.22*view+.12*smoothstep(-.3,.7,level));
                    col=lerp(pane,col*.15+pane*.57+i.tint.rgb*half3(1.19,.91,.67)*radiance,dusk);
                }
                return col;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                RouteCoverage(i.clip.xy);
                // With MSAA the pixel centre can miss a thin triangle. Keep the
                // highlight exponent positive even on extrapolated edge samples.
                i.tint=saturate(i.tint);
                half day=_BorisSky.x, night=_BorisSky.y, storm=_BorisSky.z;
                float dist=distance(i.p,_WorldSpaceCameraPos);
                half3 eye=GetWorldSpaceNormalizeViewDir(i.p);
                half3 n=SafeNormalize(float3(i.n));
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.p));
                half3 sky=lerp(half3(.46,.49,.59),half3(.029,.045,.075),night)*(1-.32*storm);
                half3 bounce=lerp(half3(.18,.155,.104),half3(.027,.024,.02),night);
                half3 ambient=lerp(bounce,sky,saturate(.53+.5*n.y));
                half3 diffuse=i.tint.rgb*(ambient + sun.color*sun.shadowAttenuation*saturate(dot(n,sun.direction)));
                // Vertex alpha packs the width of the highlight or an emitting lens.
                half gloss=i.tint.a;
                half3 h=SafeNormalize(sun.direction+eye);
                half spec=pow(saturate(dot(h,n)),lerp(10,84,gloss))*gloss*gloss;
                half3 colour=diffuse+spec*sun.color*.42*sun.shadowAttenuation;
                half emitting=step(.5,i.lamp);
                colour+=i.tint.rgb*emitting*lerp(.65,1.45,night);
                [branch] if(_Inspector>.5)
                {
                    // Old painted steel, with a narrow worn lip on the return.
                    float wear=grain(i.local.xy*41+i.local.z*24)*.58+grain(i.local.zy*119)*.42;
                    float rim=pow(1-saturate(dot(n,eye)),3);
                    float orange=saturate((i.tint.r-i.tint.b)*2);
                    float chip=orange*smoothstep(.693,.84,wear+.046*rim);
                    colour=lerp(colour,ambient*float3(.145,.098,.072),.76*chip);
                    colour*=.875+.24*wear;
                    colour+=sky*(.032+.14*rim)*(.48+gloss);
                    float3 probe=i.p-_BorisProbe.xyz;
                    float lit=_BorisProbe.w;
                    float spill=exp2(-5*dot(probe,probe))*lit;
                    colour+=float3(1,.474,.162)*(.023+.46*i.tint.rgb)*spill;
                    colour=lerp(colour,half3(1,.59,.2)*(.108+1.81*lit),emitting);
                }
                if(_Vessel>.5) colour=packet(i,sun,sky,ambient,eye);
                else if(_Launch>.5) colour=launch(i,sun,sky,ambient,eye);
                half3 horizon=lerp(AirTint(lerp(half3(.179,.089,.076),half3(.12,.29,.428),day)),MarineFog(),_BorisCoast.z);
                float mist=max(0,dist-7)*(.0025+.003*storm);
                if(_Vessel>.5) mist*=lerp(.71,1,saturate(_BorisCoast.z+storm));
                float transmission=exp(-mist)*MarineTransmission(dist,i.p.y,_BorisCoast.z);
                return half4(lerp(horizon,colour,transmission),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        Pass
        {
            Tags {"LightMode"="DepthOnly"}
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            ENDHLSL
        }
        Pass
        {
            Tags {"LightMode"="DepthNormalsOnly"}
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            ENDHLSL
        }
    }
}
