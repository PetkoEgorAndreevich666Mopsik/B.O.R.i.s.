Shader "BORis/Coastal neighbours"
{
    Properties
    {
        [HideInInspector] _Vessel("Island line", Float) = 0
        [HideInInspector] _RouteFade("Visibility", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _Vessel, _RouteFade;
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
            return half4(normalize(i.normalWS),0);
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
            float4 _BorisSky, _BorisCoast, _BorisAir;
            #include "../Art/MarineAir.hlsl"
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 p : TEXCOORD0;
                half3 n : TEXCOORD1;
                half4 tint : COLOR;
                float3 local : TEXCOORD2;
            };
            Varyings Vert(float3 p : POSITION, float3 n : NORMAL, half4 tint : COLOR)
            {
                Varyings o;
                o.local=p;
                o.p=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n);
                o.tint=tint;
                return o;
            }
            float paintHash(float2 p)
            {
                float3 a=frac(p.xyx*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }

            float grain(float2 p)
            {
                float2 ij=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(paintHash(ij),paintHash(ij+float2(1,0)),f.x),
                    lerp(paintHash(ij+float2(0,1)),paintHash(ij+1),f.x),f.y);
            }

            half3 packet(Varyings i, Light sun, half3 sky, half3 ambient, half3 v)
            {
                float3 pos=i.local;
                float y=pos.y;
                half3 n=normalize(i.n);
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
                float zinc=smoothstep(.612,.83,rust+.52*wear);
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
                float spill=exp(-abs(y-5.92)*1.9)*smoothstep(.03,.49,bay)*(1-smoothstep(.54,.97,bay));
                col+=half3(.079,.034,.009)*spill*step(-24,pos.x)*step(pos.x,19);
                if(abs(i.tint.a-.5)<.001)
                {
                    float height=abs(y-(y>10 ? 11.73 : 7.86));
                    float slat=1-smoothstep(.3,.86,height);
                    float frame=1-.6*(1-smoothstep(.005,.028,abs(bay-.5)));
                    float window=lerp(.088,.92,light)*(.64+.51*slat)*frame;
                    col+=i.tint.rgb*half3(1,.81,.62)*window*(1-.8*_BorisSky.x);
                }
                return col;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                RouteCoverage(i.clip.xy);
                half day=_BorisSky.x, night=_BorisSky.y, storm=_BorisSky.z;
                float dist=distance(i.p,_WorldSpaceCameraPos);
                half3 eye=GetWorldSpaceNormalizeViewDir(i.p);
                half3 n=normalize(i.n);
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
                half emitting=max(step(.989,gloss),1-step(.001,abs(gloss-.5)));
                colour+=i.tint.rgb*emitting*lerp(.65,1.45,night);
                if(_Vessel>.5) colour=packet(i,sun,sky,ambient,eye);
                half3 horizon=lerp(AirTint(lerp(half3(.179,.089,.076),half3(.12,.29,.428),day)),MarineFog(),_BorisCoast.z);
                float mist=max(0,dist-7)*(.0025+.003*storm);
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
