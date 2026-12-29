Shader "BORis/Sector C interior"
{
    Properties {
        _Concrete("Concrete",2D)="white"{}
        _Tooling("Oxide",2D)="white"{}
        [Normal]_Pore("Concrete normal",2D)="bump"{}
        [Normal]_Grain("Steel normal",2D)="bump"{}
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
            TEXTURE2D(_Concrete); SAMPLER(sampler_Concrete);
            TEXTURE2D(_Pore); TEXTURE2D(_Grain); TEXTURE2D(_Tooling);
            struct Out {
                float4 clip:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 N:TEXCOORD1;
                float2 uv:TEXCOORD2;
                nointerpolation float2 material:TEXCOORD3;
                half3 color:COLOR;
            };
            Out Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,float2 mat:TEXCOORD1,float4 c:COLOR) {
                Out o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.N=TransformObjectToWorldNormal(n);
                o.color=c.rgb;
                o.uv=uv;o.material=mat;
                return o;
            }
            // The sun never reaches this sector. The local lamps and their
            // highlights remain stable through weather, blackout and time of day.
            float3 pool(float3 l, float3 n,float3 v,float3 albedo,float power,float gloss){
                float d=max(.02,dot(l,l));
                float3 dir=l*rsqrt(d);
                float ndl=saturate(dot(dir,n));
                float3 h=SafeNormalize(dir+v);
                float spec=pow(saturate(dot(n,h)),power)*gloss;
                return (albedo*(ndl*.94+.06)+spec*(.3+.7*ndl))/(.22+d);
            }
            half4 Frag(Out i):SV_Target {
                float3 p=i.world+float3(2.72,0,6.6);
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                float3 n=normalize(i.N);
                int k=(int)round(i.material.x);
                bool floorFace=k==2 || k==5;
                bool metal=k==1 || k==6;
                float2 coord=i.uv/(floorFace?3.2:2.53);
                float3 rock=SAMPLE_TEXTURE2D(_Concrete,sampler_Concrete,coord).rgb;
                float3 wear=SAMPLE_TEXTURE2D(_Tooling,sampler_Concrete,i.uv*.64).rgb;
                float3 bump=metal?UnpackNormal(SAMPLE_TEXTURE2D(_Grain,sampler_Concrete,i.uv*.64)):UnpackNormal(SAMPLE_TEXTURE2D(_Pore,sampler_Concrete,coord));
                float3 t=abs(n.x)>.75 ? float3(0,0,1):float3(1,0,0);
                float3 b=cross(n,t);
                n=normalize(n+(t*bump.x+b*bump.y)*(floorFace?.16:metal?.45:.7));
                float3 col=i.color*i.material.y;
                if(k==5)col=lerp(float3(.25,.225,.201),col,smoothstep(.038,.09,wear.r)*.91);
                col*=metal?(.64+3.4*wear):(.48+1.17*rock.ggg);
                float3 warm=float3(1,.48,.18);
                float3 cold=float3(.84,.88,1);
                float3 neutral=float3(1,.91,.78);
                float gloss=metal?.19:floorFace?.28:.012;
                float power=metal?46:floorFace?84:12;
                float3 lit=col*float3(.124,.12,.128)*(.81+n.y*.19);
                float dx=p.x-clamp(round(p.x/4.0),-5,5)*4.0;
                float3 roof=float3(-dx,3.06-p.y,-4.88-p.z);
                lit+=pool(roof,n,v,col,power,gloss)*cold*2.34;
                lit+=pool(float3(0,2.46,-.52)-p,n,v,col,power,gloss)*warm*1.31;
                lit+=pool(float3(3.53,.43,-3.14)-p,n,v,col,power,gloss)*neutral*.52;
                lit+=pool(float3(-5.53,.43,-3.17)-p,n,v,col,power,gloss)*neutral*.57;
                // Recessed lamps at the two lift jambs only affect the landing.
                // A wide, broken highlight follows the nearer lamp on the floor.
                if (p.z < -4.9 && abs(p.x)<3.6) {
                    float3 lightPos=float3(p.x<0?-1.563:1.563,.192,-6.656);
                    float3 delta=lightPos-p;
                    lit+=pool(delta,n,v,col,power,gloss)*warm*.64*saturate(1.-.32*dot(delta,delta));
                    if(floorFace){
                        float2 streak=(delta.xz+v.xz*(.192/max(.1,v.y)))*float2(5.8,1.63);
                        lit+=warm*.76*exp(-dot(streak,streak))*(.24+rock.g);
                    }
                }
                if(p.x < -2.26 && p.z > -2.82)
                    lit+=pool(float3(-4.06,2.65,-1.44)-p,n,v,col,power,gloss)*neutral*1.34;
                if(floorFace){
                    float2 q=p.xz+v.xz*(2.56/max(.08,v.y))*(-1);
                    float2 delta=q-float2(0,-.33);
                    float2 mirror=delta*float2(1.8,.35);
                    lit+=warm*.27*exp(-dot(mirror,mirror))*rock.g;
                    float a=min(abs(p.x-3.6),abs(p.x+5.6));
                    float wall=min(abs(p.z+.23),abs(p.z+6.92));
                    // Follow all three faces of the post, including the chamfered hatch.
                    float2 edge=float2(p.x+2.337,-p.z-2.773);
                    float booth=max(max(edge.x,edge.y),.707107*(edge.x+edge.y+.605));
                    wall=min(wall,abs(booth));
                    wall=min(wall,length(p.xz-float2(3.207,-2.39))-.156);
                    wall=min(wall,abs(p.x-3.49)+max(-p.z-2.84,0));
                    lit*=.90+smoothstep(.03,.26,wear.g)*.20;
                    lit*=.48+.52*smoothstep(.0,.46,min(wall,a+.65*saturate(abs(p.z+4.88)-2.04)));
                }else if(k==7){
                    float3 reflection=reflect(-v,n);
                    lit=lerp(float3(.009,.013,.016),float3(.13,.093,.064),smoothstep(.33,.55,reflection.y))+.05*pow(1-abs(dot(n,v)),2);
                }else lit*=.61+.39*smoothstep(0,.33,p.y);
                // Scuffed enamel, reveal at the foot of each wall, folded edge catchlights.
                lit*=metal?.72:(floorFace?.56:.41);
                if(k==5)lit*=1.62;
                if(k==0){
                    float near=min(abs(p.z+.22),abs(p.z+6.92));
                    float joint=smoothstep(.003,.012,abs(frac((p.x+.35)/2.1)-.5));
                    if(abs(n.z)>.8)lit*=.8+.2*joint;
                    lit*=.72+.28*smoothstep(0,.32,3.46-p.y+near*.27);
                }
                if(k==3||k==4)lit=i.color*(k==4?4.6:1.81);
                float fade=exp2(-.32*max(0,abs(p.x)-5.65));
                return half4(lerp(float3(.003,.004,.006),lit,fade),1);
            }
            ENDHLSL
        }
    }
}
