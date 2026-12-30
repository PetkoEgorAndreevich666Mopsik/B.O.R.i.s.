Shader "BORis/Dispatch steel and oak"
{
    Properties {
        _Steel("Tool steel",2D)="white"{}
        _Oak("Oak",2D)="white"{}
        _Hide("Fine grain",2D)="white"{}
        _Stone("Concrete",2D)="white"{}
        [Normal]_Normal("Rolled surface",2D)="bump"{}
        [Normal]_Pore("Formwork",2D)="bump"{}
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Steel); SAMPLER(sampler_Steel);
            TEXTURE2D(_Oak); TEXTURE2D(_Hide); TEXTURE2D(_Stone);
            TEXTURE2D(_Normal); TEXTURE2D(_Pore);
            struct Varyings {
                float4 clip:SV_POSITION;
                float3 pos:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float2 uv:TEXCOORD2;
                nointerpolation float2 stock:TEXCOORD3;
                half4 pigment:COLOR;
            };
            Varyings Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,float2 stock:TEXCOORD1,half4 tint:COLOR) {
                Varyings o;
                float3 w=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(w);
                o.pos=w;
                o.normal=TransformObjectToWorldNormal(n);
                o.uv=uv;
                o.stock=stock;
                o.pigment=tint;
                return o;
            }
            float3 pool(float3 l,float3 n,float3 v,float3 base,float metal,float rough) {
                float r=max(.22,dot(l,l));
                l*=rsqrt(r);
                float d=saturate(dot(n,l));
                float h=saturate(dot(n,SafeNormalize(l+v)));
                float focus=lerp(108,23,rough);
                float3 shine=lerp(.036,base,metal)*pow(h,focus)*(.55+metal*2.2);
                return (base*(d+.035)+shine*d)/(.44+r);
            }
            half4 Frag(Varyings i):SV_Target {
                float3 v=GetWorldSpaceNormalizeViewDir(i.pos);
                // Match the warm caged lamp and the cold transverse cable tray in ServiceHall.
                float3 p=i.pos+float3(3.88,0,6.60);
                float3 n=normalize(i.normal);
                int k=(int)round(i.stock.x);
                float m=i.stock.y;
                float2 uv=i.uv;
                float3 base=i.pigment.rgb;
                float occ=i.pigment.a;
                float wear=SAMPLE_TEXTURE2D(_Steel,sampler_Steel,uv*1.85).r;
                float grain=SAMPLE_TEXTURE2D(_Hide,sampler_Steel,uv*2.5).g;
                float3 d=UnpackNormal(SAMPLE_TEXTURE2D(_Normal,sampler_Steel,uv*2.1));
                float rough=.57;
                float reflection=.11;
                if(k==1) {
                    float2 pos=p.zy;
                    float grit=SAMPLE_TEXTURE2D(_Stone,sampler_Steel,pos*.43).g;
                    d=UnpackNormal(SAMPLE_TEXTURE2D(_Pore,sampler_Steel,pos*.43));
                    float2 grid=abs(frac(pos/float2(1.59,1.717)+float2(.22,.509))-.5);
                    float2 joint=(.5-grid)*float2(1.59,1.717);
                    float bore=length((grid-.407)*float2(1.59,1.717));
                    base=float3(.23,.21,.19)*(.57+1.55*grit+.25*wear);
                    base*=.69+.31*smoothstep(.001,.005,min(joint.x,joint.y));
                    base*=.50+.5*smoothstep(.011,.016,bore);
                    reflection=.014;
                    occ*=.43+.57*smoothstep(.02,.5,min(p.y,2.94-p.y));
                } else if(k==2) {
                    float3 oak=SAMPLE_TEXTURE2D(_Oak,sampler_Steel,uv*float2(.92,1.65)).rgb;
                    base=oak*float3(.302,.32,.314);
                    float2 lamp=(p.xz-float2(-4.59,-2.358));
                    occ*=.28+.72*smoothstep(.082,.162,length(lamp));
                    occ*=.58+.42*smoothstep(.015,.19,abs(p.z+2.68));
                    reflection=.061;
                } else if(k==3) {
                    base*=float3(.47,.63,.66)*(.49+.75*grain+wear*.34);
                    reflection=.073;
                    rough=.72;
                } else if(k==5) return half4(2.15,1.72,1.16,1);
                else if(k==10) base*=1.14;
                else if(k==11) { base=float3(.49,.38,.247);m=.54; }
                else if(k==4 || k==7) {
                    base*=.606+.17*grain;
                    reflection=.027;
                } else {
                    float brush=saturate(wear*2.98);
                    base*=.71+brush*.57+.23*grain;
                    rough=.67-.37*brush;
                    if(k==6) {
                        base*=.91+1.95*wear;
                        reflection=.165;
                    }
                    if(k==9) {base*=.58;reflection=.092;}
                }
                float3 axis=abs(n.x)>.75 ? float3(0,0,1) : float3(1,0,0);
                float bump=k==1?.65:k==2?.15:k==3?.24:.18;
                n=normalize(n+(axis*d.x+cross(n,axis)*d.y)*bump);
                float fres=pow(max(0,1-saturate(dot(n,v))),3);
                float3 r=reflect(-v,n);
                float3 warm=float3(1,.703,.47), cool=float3(.80,.86,1);
                float inside=smoothstep(-2.97,-2.48,p.z);
                float3 lamp=float3(-3.2,2.768,-1.44)-p;
                // Indirect bounce from the concrete, subdued near kick panels.
                float3 diffuse=base*(float3(.178,.155,.149)+.046*n.y);
                diffuse+=pool(lamp,n,v,base,m,rough)*warm*(.21+2.05*inside);
                diffuse+=pool(float3(-1.09,3.04,-4.88)-p,n,v,base,m,rough)*cool*2.67;
                diffuse+=pool(float3(-4.22,2.97,-4.88)-p,n,v,base,m,rough)*cool*2.14;
                diffuse+=pool(float3(.12,2.45,-.50)-p,n,v,base,m,rough)*warm*1.39;
                float edge=pow(saturate(dot(r,normalize(float3(.08,.65,-.72)))),15);
                float stripe=exp2(-abs(r.y-.48)*16)*saturate(-r.z);
                float3 spec=reflection*(.28+.92*m)*(.21+grain*.67)*
                    (cool*(.073+.45*fres+.39*stripe)+warm*(.55*edge+.08*saturate(r.y)));
                float3 lit=diffuse+spec;
                if(k==1) lit*=.51;
                if(k==0 && m>.32)lit*=.58;
                if(k==6)lit+=float3(.015,.012,.010)*saturate(3.12*wear)*occ;
                if(k==7)lit*=float3(.89,.85,.79);
                if(k==10)lit+=float3(.33,.228,.123);
                if(k==11)lit+=float3(.06,.041,.023);
                // The clock, seat and cabinet keep their own AO as the door moves.
                if(k!=5)occ*=.36+.64*smoothstep(.001,.095,p.y);
                return half4(lit*occ,1);
            }
            ENDHLSL
        }
    }
}
