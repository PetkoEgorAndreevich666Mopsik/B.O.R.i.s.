Shader "BORis/Freight interior"
{
    Properties {
        _BaseMap ("Foundry",2D)="white"{}
        [Normal]_BumpMap ("Stamping",2D)="bump"{}
        _MetallicGlossMap ("Finish",2D)="black"{}
        _EmissionMap ("Pilot",2D)="black"{}
        _Steel ("Brushed steel",2D)="gray"{}
        _Concrete ("Aggregate",2D)="gray"{}
        _Origin ("Cabin origin",Vector)=(0,0,0,0)
        _WellLamp ("Passing lamp",Vector)=(0,0,0,0)
        _Supply ("Cabin circuit",Float)=1
        _Torch ("Inspection beam",Float)=0
        _Well ("Shaft",Float)=0
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); TEXTURE2D(_MetallicGlossMap); TEXTURE2D(_EmissionMap);
            TEXTURE2D(_Steel); SAMPLER(sampler_Steel);
            TEXTURE2D(_Concrete);
            CBUFFER_START(UnityPerMaterial)
            float4 _Origin, _WellLamp;
            float _Supply,_Torch,_Well;
            CBUFFER_END
            struct Out {
                float4 clip:SV_POSITION;
                float3 p:TEXCOORD0;
                float2 uv:TEXCOORD1;
                half3 n:TEXCOORD2;
                half4 t:TEXCOORD3;
                float3 local:TEXCOORD4;
                nointerpolation uint id:TEXCOORD5;
            };
            Out Vert(float3 p:POSITION,float3 n:NORMAL,float4 t:TANGENT,float2 uv:TEXCOORD0){
                Out o;
                float3 world=TransformObjectToWorld(p);
                o.p=world-_Origin.xyz;
                o.clip=TransformWorldToHClip(world);
                o.uv=uv;
                o.n=TransformObjectToWorldNormal(n);
                o.t=half4(TransformObjectToWorldDir(t.xyz),t.w*GetOddNegativeScale());
                o.local=p;
                o.id=(uint)floor(uv.x*8)+8*(uint)floor(uv.y*8);
                return o;
            }
            // Shallow oblong highlights, fixed to the opal glasses. No sky /
            // weather probes inside the closed car or through the inspection ports.
            float3 lightAt(float3 l,float3 n,float3 v,float3 color,float gloss,float power){
                float d=max(.024,dot(l,l));
                float3 dir=l*rsqrt(d);
                float incidence=saturate(dot(n,dir));
                float shine=gloss*pow(saturate(dot(n,SafeNormalize(dir+v))),power);
                return (color*(incidence*.91+.09)+shine*(.16+.84*incidence))/(d+.36);
            }
            float edge(float a,float w){return exp2(-abs(a)*w);}
            half4 Frag(Out i):SV_Target{
                float3 p=i.p;
                float3 eye=GetCameraPositionWS()-_Origin.xyz;
                float3 v=SafeNormalize(eye-p);
                float3 n=normalize(i.n);
                float3 t=SafeNormalize(i.t.xyz);
                float3 b=cross(n,t)*i.t.w;
                uint k=i.id;
                bool floorPlate=k==14;
                bool concrete=(k>=17 && k<=20);
                bool printed=(k>=26 && k<63);
                bool outside=_Well<.5 && p.z>1.061;
                // Limit the footprint within one atlas cell. UVs on sliding,
                // rotating and travelling parts stay in their own coordinate space.
                float2 uv=i.uv;
                float2 dx=clamp(ddx(uv),-.012,.012),dy=clamp(ddy(uv),-.012,.012);
                #define FETCH(tex) SAMPLE_TEXTURE2D_GRAD(tex,sampler_BaseMap,uv,dx,dy)
                float3 col=FETCH(_BaseMap).rgb;
                float3 tangent=UnpackNormal(FETCH(_BumpMap));
                float4 mask=FETCH(_MetallicGlossMap);
                float3 emission=FETCH(_EmissionMap).rgb;
                float2 pos=abs(n.x)>.72?i.local.zy:abs(n.y)>.72?i.local.xz:i.local.xy;
                float2 detail=pos*.89+uv*.238;
                float metal=SAMPLE_TEXTURE2D(_Steel,sampler_Steel,detail).r;
                float grain=SAMPLE_TEXTURE2D(_Concrete,sampler_Steel,pos*.58+uv).g;
                n=normalize(n+(t*tangent.x+b*tangent.y)*(floorPlate?.72:.54));
                float rub=saturate(.43+1.56*metal-.48*grain);
                if(!printed) col*=concrete?(.51+grain*1.62):(.69+.33*rub+.15*grain);
                if(k==10 || k==7) col*=float3(.49,.521,.555);
                if(k==25)col*=.61;
                float gloss=concrete?.012:k==25?.032:lerp(.027,.24,mask.r)*(.57+.86*rub);
                float power=lerp(19,130,mask.a);
                float3 warm=float3(1,.759,.545), pearl=float3(1,.912,.814);
                float3 wall=col*float3(.154,.163,.196);
                float3 lit=0;
                if(_Well>.5){
                    float3 lamp=_WellLamp.xyz-p;
                    lit=col*.24+lightAt(lamp,n,v,col,gloss,32)*warm*1.74*_WellLamp.w;
                    lit+=lightAt(float3(0,2.37,.63)-p,n,v,col,gloss,42)*pearl*.55;
                    emission*=warm*1.84;
                }else if(outside){
                    lit=wall+lightAt(float3(0,3.04,3.12)-p,n,v,col,gloss,power)*pearl*2.77;
                    lit+=lightAt(float3(p.x>0?1.56:-1.56,.23,1.56)-p,n,v,col,gloss,21)*warm*.61;
                    lit*=.66+.34*smoothstep(.0,.39,p.y);
                }else{
                    float3 a=float3(-1.404,2.604,.046)-p;
                    float3 c=float3(1.404,2.604,.046)-p;
                    float3 direct=lightAt(a,n,v,col,gloss,power)+lightAt(c,n,v,col,gloss,power);
                    lit=wall+direct*warm*(1.59-.99*smoothstep(2.12,2.69,p.y));
                    lit+=lightAt(float3(.08,1.58,-1.78)-p,n,v,col,gloss*.24,27)*pearl*.65;
                    float border=min(2.03-abs(p.x),p.z+3.16);
                    float occlusion=.46+.54*smoothstep(0,.33,min(p.y,2.814-p.y));
                    if(floorPlate || i.n.y>.76 || i.n.y<-.76)
                        occlusion=.41+.59*smoothstep(.0,.424,min(border,.924-p.z));
                    else if(concrete){
                        float corner=abs(i.n.x)>.78?min(.738-p.z,p.z+3.11):1.94-abs(p.x);
                        occlusion*=.46+.54*smoothstep(0,.359,corner);
                        float2 access=max(abs(p.yz-float2(1.493,.086))-float2(.31,.229),0);
                        if(p.x>1.99) occlusion*=1-.69*exp(-16*length(access));
                        occlusion*=(1-.58*edge(p.y-.851,8))*(1-.33*edge(p.y-2.702,14));
                        occlusion*=1-.17*edge(p.y-2.073,22);
                    }
                    if(k==3 && p.z>.89){
                        float2 bounds=abs(i.local.xy)-float2(.647,1.026);
                        float2 port=abs(float2(abs(p.x)-.397,p.y-1.138))-float2(.138,.739);
                        occlusion*=1-.48*edge(max(port.x,port.y),32);
                        occlusion*=1-.4*edge(max(bounds.x,bounds.y-.074),28);
                        occlusion*=.38+.62*smoothstep(0,.195,1.412-abs(p.x));
                        occlusion*=.61+.39*smoothstep(0,.32,2.178-p.y);
                    }
                    if(floorPlate){
                        float2 reflectPt=p.xz-v.xz*(2.57/max(.08,v.y));
                        float2 delta=float2(abs(reflectPt.x)-1.404,reflectPt.y-.046)*float2(.89,.39);
                        lit+=warm*exp2(-dot(delta,delta)*1.42)*.177*rub;
                        float tread=1-smoothstep(.22,.82,abs(abs(p.x)-.77));
                        lit*=.74+.36*tread;
                    }
                    lit*=occlusion;
                    if(printed)lit=lerp(lit,col,.21)*.83;
                    if(k==22)emission*=float3(1.4,1.12,.96);
                    float3 path=_WellLamp.xyz-p;
                    float throat=edge(abs(p.x)-.416,4)*smoothstep(.01,.89,p.z);
                    lit+=lightAt(path,n,v,col,gloss,29)*warm*throat*_WellLamp.w*.57;
                }
                float3 live=lit+emission*1.24;
                if(outside || _Supply>.999) return half4(live,1);
                float3 dark=col*float3(.014,.021,.036);
                float align=dot(v,UNITY_MATRIX_V[2].xyz);
                float beam=smoothstep(.917,.985,align)*(.74+.26*smoothstep(.97,.999,align));
                dark+=_Torch*beam*lightAt(eye-p,n,v,col,gloss,34)*float3(1,.91,.744)*6.4;
                return half4(lerp(dark,live,_Supply),1);
            }
            ENDHLSL
        }
    }
}
