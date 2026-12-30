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
            // Local lighting in the coordinate system of sector.py. No sky probe,
            // sunlight or weather in this part of the building. Each branch only
            // shades the nearby rungs of the service tray.
            float3 spill(float3 l, float3 n, float3 v, float3 albedo, float power, float gloss) {
                float d=max(.026,dot(l,l));
                float3 dir=l*rsqrt(d);
                float ndl=saturate(dot(dir,n));
                float sheen=pow(saturate(dot(n,SafeNormalize(dir+v))),power)*gloss;
                return (albedo*(ndl*.95+.05)+sheen*(.18+.82*ndl))/(.23+d);
            }

            float stripe(float u, float radius) {
                return 1-smoothstep(radius,radius+max(.001,fwidth(u)),abs(u));
            }

            float2 bayPosition(float x) {
                // X of the nearest lamp and the distance to the nearest pier.
                float cell=clamp(round((-x-8.1)/3.4),0,10);
                return float2(-8.1-cell*3.4,abs(frac((x+6.4)/3.4+.5)-.5)*3.4);
            }

            half4 Frag(Out i):SV_Target {
                float3 p=i.world+float3(2.72,0,6.6);
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                float3 n=normalize(i.N);
                int k=(int)round(i.material.x);
                bool floorFace=k==2 || k==5;
                bool metal=k==1 || k==6;
                float2 uv=i.uv;
                float2 coord=uv/(floorFace?2.92:2.53);
                float3 rock=SAMPLE_TEXTURE2D(_Concrete,sampler_Concrete,coord).rgb;
                float3 wear=SAMPLE_TEXTURE2D(_Tooling,sampler_Concrete,uv*.64).rgb;
                float motes=SAMPLE_TEXTURE2D(_Concrete,sampler_Concrete,uv.yx*.857+float2(.29,.47)).g;
                float3 bump=metal ? UnpackNormal(SAMPLE_TEXTURE2D(_Grain,sampler_Concrete,uv*.64))
                                  : UnpackNormal(SAMPLE_TEXTURE2D(_Pore,sampler_Concrete,coord));
                float3 t=abs(n.x)>.75 ? float3(0,0,1) : float3(1,0,0);
                float3 b=cross(n,t);
                n=normalize(n+(t*bump.x+b*bump.y)*(floorFace?.33:metal?.56:.79));
                float3 col=i.color*i.material.y;
                float2 bay=bayPosition(p.x);
                float crossZ=abs(p.z+4.88);
                float west=1-smoothstep(-7.6,-5.27,p.x);
                float2 gateD=abs(p.xx-float2(-6.4,2.85));
                float screen=min(gateD.x,gateD.y);
                float post=max(max(p.x+2.337,-p.z-2.773),.707107*(p.x-p.z+.169));
                float tube=length(p.xz-float2(2.637,-2.43))-.211;
                float wallZ=min(abs(p.z+.219),abs(p.z+6.922));
                float limit=lerp(3.446,5.31,smoothstep(2.78,3.0,p.x)*step(p.z,-2.8));
                float dirt=saturate(wear.g*4.3+.52*motes+.38*rock.g);
                float3 abrasion=SAMPLE_TEXTURE2D(_Tooling,sampler_Concrete,uv.yx*1.327+coord*.26).rgb;
                float polish=saturate(.25+1.01*rock.g-.44*dirt+1.7*abrasion.g);
                float grit=clamp(.48+1.28*abrasion.r+.81*motes+.44*wear.g,.54,1.57);
                float3 warm=float3(1,.501,.21);
                float3 cold=float3(.872,.925,1);
                float3 neutral=float3(1,.919,.787);
                float cavity=1;
                if(floorFace) {
                    // Rubbed concrete in the traffic lane. The tyre marks change
                    // the specular response as well as the colour of the paint.
                    float edgeLoss=smoothstep(.017,.051,abs(crossZ-1.043));
                    float chip=smoothstep(.275,.52,dirt-.28*edgeLoss-.13*abrasion.r);
                    float3 slab=float3(.217,.202,.185)*(.38+1.39*rock.g+.36*motes);
                    float lanes=1-smoothstep(.0,.162,abs(crossZ-.648));
                    float turn=abs(length(p.xz-float2(-2.63,-2.088))-2.23);
                    float trail=exp(-turn*turn*99)*smoothstep(-3.35,-2.6,p.x)*smoothstep(1.1,2.79,-p.z);
                    float track=lanes*.14+trail*.29;
                    polish=saturate(polish+track);
                    col=lerp(slab,col*(.83+.64*motes),k==5?chip:0)*(1-track*(.28+.77*dirt))*grit;
                    float side=min(wallZ,min(abs(post),max(0,tube)));
                    side=min(side,abs(p.x-3.49)+max(-p.z-2.84,0));
                    side=min(side,max(0,2.04-crossZ)+max(0,p.x+6.38));
                    side=min(side,max(0,screen-.15)+max(0,1.86-crossZ));
                    float foot=max(bay.y-.13,1.76-crossZ)+max(0,p.x+6.8);
                    side=min(side,foot);
                    cavity=(.19+.81*smoothstep(.0,.7,side))*(.79+.21*smoothstep(0,.20,screen));
                    if(p.x< -2.34 && p.z> -2.81) {
                        float2 seat=p.xz-float2(-5.085,-1.77);
                        float2 bench=(p.xz-float2(-4.74,-2.53))*float2(.54,1.76);
                        float2 drawer=(p.xz-float2(-5.876,-2.47))*float2(1,1.18);
                        float wheel=length(seat);
                        float theta=atan2(-seat.y,seat.x)-.27925;
                        float tread=length(float2(wheel-.348,sin(theta*2.5)*.139));
                        cavity*=1-.56*exp(-dot(seat,seat)*5.1)-.39*exp(-tread*tread*251);
                        cavity*=1-.62*exp(-dot(bench,bench)*1.35);
                        cavity*=.27+.73*smoothstep(.19,.54,length(drawer));
                        cavity*=.31+.69*smoothstep(0,.51,p.x+6.174);
                    }
                    float seam=min(abs(frac((p.x+.15)/3.4+.5)-.5)*3.4,abs(crossZ-1.814));
                    col*=1-.33*stripe(seam,.0025)*(1-smoothstep(3,10,length(p.xz)));
                } else if(metal) {
                    col*=.51+3.58*wear+.37*motes;
                    // Rolled edges catch the soft rectangular lights.
                    float glint=pow(1-saturate(dot(n,v)),3);
                    col+=.023*glint*polish;
                    cavity=.50+.5*smoothstep(.01,.28,p.y);
                } else {
                    float2 q=float2(abs(n.x)>.8?p.z:p.x,abs(n.y)>.8?p.z:p.y);
                    float2 grid=frac((q+float2(.374,.015))/float2(2.23,1.717))-.5;
                    float2 joint=(.5-abs(grid))*float2(2.23,1.717);
                    float form=min(joint.x,joint.y);
                    float holes=length((abs(grid)-float2(.411,.399))*float2(2.23,1.717));
                    float structure=.52+rock.g*1.16+.39*motes+.32*(dirt-.49);
                    structure*=1-.31*stripe(form,.002)-.35*stripe(holes,.013);
                    col*=structure;
                    cavity=(.48+.52*smoothstep(.015,.36,p.y))*(.59+.41*smoothstep(0,.51,limit-p.y+wallZ*.48));
                    if(p.x<-6.4 && abs(n.z)>.7)
                        cavity*=.57+.43*smoothstep(.05,.39,bay.y);
                    if(abs(n.y)>.72)
                        cavity*=.55+.45*smoothstep(.52,1.19,crossZ);
                }
                if (p.x>3.05 && p.y>2.67)
                    cavity*=.49+.51*smoothstep(0,.54,5.312-p.y+max(0,1.96-crossZ));
                float gloss=metal?.23:floorFace?.68:.019;
                float power=metal?51:floorFace?lerp(34,93,polish):16;
                float3 lit=col*float3(.074,.073,.079)*(.78+n.y*.22);
                float3 strip=float3(0,3.006,-4.88)-p;
                float junction=smoothstep(-6.42,-3.97,p.x);
                if(junction<1) {
                    // Blend overlapping pools so individual bays remain visible.
                    float nearest=bay.x;
                    float other=nearest+(p.x>nearest?3.4:-3.4);
                    other=other>-5?-2.2:other;
                    lit+=spill(strip+float3(nearest,0,0),n,v,col,power,gloss)*cold*(1-junction)*1.74;
                    lit+=spill(strip+float3(other,0,0),n,v,col,power,gloss)*cold*(1-junction)*1.04;
                    float xl=clamp(round((-p.x-6.4)/3.4),0,11);
                    float3 foot=float3(-6.4-xl*3.4,.29,-4.88+(p.z<-4.88?-1.69:1.69))-p;
                    lit+=spill(foot,n,v,col,power,gloss)*lerp(neutral,warm,step(.5,xl))*(1-junction)*.74;
                    lit+=spill(float3(-14.9,2.32,-2.3)-p,n,v,col,power,gloss)*warm*(1-junction)*1.08;
                }
                if(junction>0) {
                    // Upper service passage above the conveyor. Only the nearest
                    // two fixtures affect each bay, so the pools join smoothly.
                    if(p.x>3.2 && p.y>2.76) {
                        float first=floor((p.x-7.92)/4.4);
                        for (int j=0;j<2;j++) {
                            float index=first+j;
                            if(index<0 || index>3) continue;
                            float3 source=float3(7.92+4.4*index,4.94,-4.88);
                            lit+=spill(source-p,n,v,col,power,gloss)*cold*2.03;
                        }
                    }
                    for (int j=-1;j<=1;j++) {
                        float3 l=strip+float3(j*2.2,0,0);
                        lit+=spill(l,n,v,col,power,gloss)*cold*(1.26*junction);
                    }
                    lit+=spill(float3(2.85,.331,-3.166)-p,n,v,col,power,gloss)*neutral*(.69*junction);
                    lit+=spill(float3(3.29,.34,-.52)-p,n,v,col,power,gloss)*neutral*(.48*junction);
                    // Riser and the separate landing at the top of the stair.
                    if(p.x>2.6 && p.z< -2.78 && !floorFace) {
                        float jj=clamp(round((-p.z-6.385)/1.08),0,3);
                        float3 stepLamp=float3(3.715,.528+jj*.752,-6.385-jj*1.08);
                        lit+=spill(stepLamp-p,n,v,col,35,.064)*neutral*.8;
                        lit+=spill(float3(3.42,5.18,-6.22)-p,n,v,col,power,gloss)*cold*2.23;
                        lit+=spill(float3(3.42,5.18,-10.70)-p,n,v,col,power,gloss)*cold*2.23;
                        lit+=spill(float3(3.65,.40,-4.08)-p,n,v,col,36,.057)*neutral*.58;
                    }
                }
                lit+=spill(float3(0,2.46,-.517)-p,n,v,col,power,gloss)*warm*1.72;
                if (p.z< -4.88 && abs(p.x)<3.6) {
                    float3 delta=float3(p.x<0?-1.563:1.563,.192,-6.656)-p;
                    lit+=spill(delta,n,v,col,power,gloss)*warm*.66*saturate(1.-.32*dot(delta,delta));
                }
                float cabin=(1-smoothstep(-2.52,-2.24,p.x))*smoothstep(-3.25,-2.4,p.z);
                lit+=spill(float3(-4.36,2.65,-1.44)-p,n,v,col,power,gloss)*neutral*cabin*1.25;
                if(floorFace){
                    // Long glancing reflections under the wall and column lamps.
                    float2 offset=v.xz/max(.08,v.y);
                    float2 panel=(p.xz-offset*2.562-float2(0,-.33))*float2(1.74,.39);
                    float2 low=p.xz-offset*.285-float2(p.x<-5?-6.40:2.85,-3.166);
                    low.x+=west*3.4*clamp(round(-low.x/3.4),0,11);
                    low*=float2(3.4,1.4);
                    float2 streak=p.xz-offset*.295;
                    float2 nearPier=float2(bayPosition(streak.x).y,abs(streak.y+4.88)-1.68);
                    float elongated=abs(v.x)>abs(v.z)?length(nearPier*float2(.87,4.8)):length(nearPier*float2(3.5,1.3));
                    float2 lamp=(p.xz-offset*3.06)-float2(bay.x,-4.88);
                    float ribbon=exp(-dot(lamp*float2(.12,1.53),lamp*float2(.12,1.53)));
                    lit+=(warm*.53*exp(-dot(panel,panel))+neutral*.52*exp(-dot(low,low))
                        +west*(.48*warm*exp(-elongated*elongated)+cold*.12*ribbon))*polish*grit;
                    lit*=.49;
                } else if(k==7){
                    float3 r=reflect(-v,n);
                    lit=lerp(float3(.009,.013,.016),float3(.13,.093,.064),smoothstep(.33,.55,r.y))+.05*pow(1-saturate(dot(n,v)),2);
                } else lit*=metal?.78:.378;
                // Local metal returns, oil-darkened edges and dust at the bases.
                if(metal)lit*=.87+.16*grit;
                if(k==0 && p.x< -6.5)lit*=.78;
                if(k==0 && n.y<-.7)lit*=.79;
                if(k==0 && p.z>-.24 && p.x< -2.35) {
                    // Mounting shadow on the concrete around the distribution box.
                    float2 edge=max(abs(p.xy-float2(-3.68,1.48))-float2(.387,.351),0);
                    float conduit=abs(p.x+4.231)+max(0,1.605-p.y);
                    lit*=1-.72*exp(-8*length(edge));
                    lit*=1-.48*exp(-11*conduit);
                }
                lit*=cavity;
                if(k==3||k==4)lit=i.color*(k==4?4.8:1.89);
                float distanceInHall=max(0,abs(p.x)-6.45);
                float fade=exp2(-distanceInHall*(k==3||k==4?.079:.106));
                return half4(lerp(float3(.0027,.003,.004),lit,fade),1);
            }
            ENDHLSL
        }
    }
}
