Shader "BORis/Coast patina"
{
    Properties
    {
        _BaseColor("Finish", Color)=(1,1,1,1)
        _BaseMap("Photometric base", 2D)="white" {}
        _BumpMap("Relief", 2D)="bump" {}
        _Rough("Roughness", 2D)="gray" {}
        _Kind("Surface",Float)=0
        _Gloss("Gloss",Float)=.3
        [HideInInspector] _Fittings ("Balcony",Vector)=(0,0,0,0)
        [HideInInspector] _Cull ("Cull",Float)=2
        [HideInInspector] _Cutoff ("Cutout",Float)=0
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Kind, _Gloss;
            float4 _Fittings;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Rough); SAMPLER(sampler_Rough);
            float4 _BorisSky,_BorisCoast,_BorisAir;
            struct V {float4 clip:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1;};
            V Vert(float3 p:POSITION,float3 n:NORMAL)
            {
                V o;o.p=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n);
                return o;
            }
            float randomCell(float2 x)
            {
                float3 p=frac(x.xyx*float3(.1031,.103,.0973));
                p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);
            }
            float noise2(float2 x)
            {
                float2 a=floor(x), f=frac(x);f=f*f*(3-2*f);
                return lerp(lerp(randomCell(a),randomCell(a+float2(1,0)),f.x),
                  lerp(randomCell(a+float2(0,1)),randomCell(a+1),f.x),f.y);
            }
            float box2(float2 p,float2 h){float2 a=abs(p)-h;return length(max(a,0))+min(max(a.x,a.y),0);}
            float stencil(float2 p,float digit)
            {
                float glyph=floor((p.x+1.7)/.85);
                float2 q=float2(p.x+1.275-.85*glyph,p.y);
                float ring=abs(box2(q,float2(.147,.296))-.118)-.076;
                if(glyph<0||glyph>3)return 1;
                if(glyph<.5)return max(ring,max(.026-abs(q.x),min(q.x,.18-abs(q.y))));
                if(glyph<1.5)return box2(q,float2(.219,.062));
                if(glyph<2.5)return max(ring,.026-abs(q.x));
                if(digit==7)return min(box2(q-float2(0,.411),float2(.312,.077)),box2(float2(q.x-.365*q.y-.088,q.y+.017),float2(.082,.457)));
                if(digit==6)
                {
                    // Closed lower counter, open shoulder and an uninterrupted
                    // left stem. A full-height ring here read like a capital G.
                    float bowl=abs(box2(q+float2(0,.202),float2(.149,.093))-.117)-.076;
                    float hook=max(ring,min(q.x-.074,.317-q.y));
                    return max(min(hook,bowl),min(.018-abs(q.x),.36-abs(q.y)));
                }
                return max(min(ring,box2(q,float2(.216,.063))),.024-abs(q.x));
            }
            float warm(float3 d,float r){return pow(saturate(1-dot(d,d)/(r*r)),3);}
            float lightOnDeck(float3 lightDir,float3 eye,float3 n,float wet)
            {
                float3 h=normalize(normalize(lightDir)+eye);
                float spec=saturate(dot(n,h));
                // Porous concrete scatters the reflection. Water leaves a
                // tighter highlight inside the broad lobe of the concrete.
                return .12*pow(spec,28)+(.19+.56*wet)*pow(spec,118+98*wet);
            }
            half4 Frag(V i):SV_Target
            {
                float3 p=i.p, n=normalize(i.n), v=_WorldSpaceCameraPos-p;
                float dist=length(v);v/=max(.001,dist);
                float day=_BorisSky.x,night=_BorisSky.y,storm=_BorisSky.z;
                float wet=_BorisAir.x, flakes=_BorisAir.y;
                float metal=step(2.5,_Kind), painted=step(3.5,_Kind);
                float3 a=abs(n);
                float3 u=a.x>a.z&&a.x>a.y?float3(0,0,1):float3(1,0,0);
                float3 w=normalize(cross(n,u));u=cross(w,n);
                float2 uv=a.y>max(a.x,a.z) ? p.xz : (a.x>a.z ? p.zy : p.xy);
                float2 tex=uv*lerp(.365,1.2,metal);
                float3 grain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,tex).rgb;
                float rough=SAMPLE_TEXTURE2D(_Rough,sampler_Rough,tex).r;
                float2 micro=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,tex)).xy;
                float2 pp=float2(p.x-1.1,p.y-4.4);
                float runs=noise2(uv*float2(2.7,.145))*.56+noise2(uv*float2(18,.56))*.44;
                float grit=noise2(uv*93)*.55+noise2(uv*18)*.32+noise2(uv*4.1)*.13;
                float3 albedo=_BaseColor.rgb*lerp(1,clamp(grain*float3(3.15,4.13,6.18),.35,1.9),.86);
                float ao=1, edgePaint=0;
                float diffWidth=max(.0035,.63*fwidth(pp.x)+.4*fwidth(pp.y));
                if(_Kind<.5||(_Kind>1.5&&_Kind<2.5))
                {
                    float2 q=pp/float2(6,4);
                    // A single wide lintel over the glazing keeps the number
                    // clear of vertical panel joints.
                    if(abs(pp.x)<6)q.x=pp.x/12+.5;
                    float2 edge=(.5-abs(frac(q)-.5))*float2(6,4);
                    float seam=min(edge.x,edge.y);
                    float pin=length(edge-.146);
                    float nearDetail=1-smoothstep(.035,.36,diffWidth);
                    ao*=1-.68*nearDetail*(1-smoothstep(.008,.049+diffWidth,seam));
                    ao*=1-.4*nearDetail*(1-smoothstep(.029,.045+diffWidth,pin));
                    float runoff=.38*runs+.25*noise2(uv*float2(38,.75))+.37*noise2(uv*float2(.49,.252));
                    float scale=smoothstep(.566,.76,runoff+.06*(grit-.5));
                    float repair=step(1.5,_Kind);
                    float belowJoint=1-smoothstep(.04,1.27,4*frac(1-q.y));
                    albedo*=.845+.19*randomCell(floor(q))+.13*(runs-.54);
                    albedo*=1+.066*scale*nearDetail-.39*smoothstep(.62,.8,1-runoff)*belowJoint*(1-repair);
                    // Chips and residue decay with distance, unlike the wide
                    // discolouration around each precast panel.
                    albedo*=1-.11*(1-smoothstep(.025,.3,seam))*(.32+runs);
                    float2 bevel=nearDetail*(1-smoothstep(.008,.041+diffWidth,edge))*sign(frac(q)-.5);
                    micro+=bevel*.45;
                    float y=p.y+grit*.12+runs*.62;
                    albedo=lerp(albedo,float3(.057,.078,.037),.87*(1-smoothstep(-.21,1.14,y)));
                    albedo+=float3(.045,.04,.033)*scale*(1-smoothstep(.1,2.8,p.y));
                    float mark=abs(p.y-5.72)-.176;
                    if(abs(pp.x)<3&&p.y>6&&p.y<8.4)
                        mark=min(mark,stencil(float2(-pp.x,p.y-7.07)/1.27,7));
                    float coverage=(1-smoothstep(-diffWidth,diffWidth,mark))*step(.9,n.z);
                    float loss=smoothstep(.253,.462,grit+.116*(runs-.55)+.3*repair);
                    float3 paint=lerp(float3(.52,.245,.052),float3(.66,.312,.043),repair);
                    albedo=lerp(albedo,paint*(.72+grain.g),coverage*loss*(.88+.12*repair));
                    float side=abs(frac((pp.x+18)/36)-.5)*36;
                    ao*=1-.43*(1-smoothstep(1.17,1.91,18-side))*step(p.z,3.42-max(0,p.y-4.4)*.0524);
                    if(p.y<4.4)
                    {
                        ao*=.64+.36*smoothstep(-1,1.5,p.y);
                        float door=box2(float2(abs(pp.x)-7.22,p.y-1.21),float2(.695,1.22));
                        float window=box2(p.xy-float2(-7.65,1.68),float2(.685,.64));
                        ao*=.44+.56*smoothstep(0,.194,min(door,window));
                        float pipeX=p.x<0?-8.54:10.243;
                        ao*=1-.23*(1-smoothstep(0,.155,abs(p.x-pipeX)))*(1-smoothstep(2.75,2.94,p.y));
                    }
                }
                if(_Kind>.5&&_Kind<1.5)
                {
                    float edge=min(p.z-3.22,6.34-p.z);
                    float dx=frac((pp.x+.82)/1.64)*1.64-.82;
                    float flank=abs(pp.x)-4.92;
                    float dpost=min(length(float2(dx,p.z-6.57)),
                        length(float2(flank,abs(p.z-4.26)-.77)));
                    float joint=(.5-abs(frac(pp.x*.7+.5)-.5))*(10./7.);
                    ao*=.27+.73*smoothstep(0,.36,edge+.043*grit);
                    ao*=.28+.72*smoothstep(.084,.29,dpost);
                    ao*=1-.36*(1-smoothstep(.02,.65,dpost));
                    ao*=1-.38*(1-smoothstep(0,.66,p.z-3.21));
                    ao*=.23+.77*smoothstep(.006,.016+.018*grit,joint);
                    float socket=length(float2(joint-.0543,abs(p.z-4.8275)-1.4575));
                    ao*=.47+.53*smoothstep(.018,.043,socket);
                    albedo*=.64+.32*noise2(uv*1.3)+.32*(grit-.52)+.13*randomCell(float2(floor(pp.x*.7+.5),9));
                    // A single old safety stripe follows the drain. Break the
                    // enamel at chips and joints; keep intact flakes glossier.
                    float rim=abs(p.z-6.186)+.018*(grit-.5);
                    float patch=noise2(p.xz*float2(7,39));
                    float paint=1-smoothstep(.017,.026,rim);
                    edgePaint=paint*smoothstep(.27,.51,grit+.31*(patch-.5))*smoothstep(.004,.028,joint);
                    albedo=lerp(albedo,float3(.72,.375,.097)*(.64+grain.g),edgePaint);
                    float2 seat=abs(p.xz-float2(-2.48,3.82));
                    float feet=length(seat-float2(.722,.184));
                    ao*=1-.76*_Fittings.x*(1-smoothstep(.045,.16,feet));
                    ao*=1-.49*_Fittings.x*(1-smoothstep(-.081,.34,box2(seat,float2(.81,.225))));
                    ao*=1-.66*_Fittings.z*(1-smoothstep(.07,.28,length(p.xz-float2(-3.57,3.96))));
                    float3 lamp=p-float3(-1.793,.213+.508*_Fittings.x,3.82);
                    albedo+=float3(.33,.085,.016)*_Fittings.y*warm(lamp,1.08);
                    ao*=1-.74*_Fittings.y*(1-_Fittings.x)*(1-smoothstep(.07,.18,length(lamp.xz)));
                }
                if(metal>.5)
                {
                    albedo=_BaseColor.rgb*clamp(.53+grain*float3(3.6,5.2,6.8),.57,1.38);
                    float exposed=1-smoothstep(.19,.32,grit+.18*(runs-.57));
                    albedo*=1+painted*(.19*(grit-.52)+.19*(runs-.52));
                    albedo=lerp(albedo,lerp(float3(.097,.052,.035),float3(.05,.039,.032),painted),exposed*.84);
                    float doorX=p.x<0?-6.12:8.32;
                    if(abs(p.y)<.12 && p.z>3.12)
                    {
                        // Grating and side landings use steel. Their contact
                        // shadows must continue past the end of each slab.
                        float x=abs(pp.x);
                        if(x<5.02)
                        {
                            float dx=frac((pp.x+.82)/1.64)*1.64-.82;
                            float foot=length(float2(dx,p.z-6.57));
                            ao*=.29+.71*smoothstep(.05,.21,foot+.9*abs(p.y));
                            ao*=.43+.57*smoothstep(0,.32,p.z-3.11);
                        }
                        else
                        {
                            float centre=p.x<0?-7.38:9.42;
                            float span=p.x<0?2.014:1.869;
                            float dx=abs(p.x-centre);
                            float foot=length(float2(min(dx,abs(dx-span)),p.z-4.717));
                            ao*=.38+.62*smoothstep(.027,.162,foot+abs(p.y));
                            ao*=.32+.68*smoothstep(0,.53,p.z-3.47);
                        }
                    }
                    if(abs(p.x-doorX)<.65 && abs(p.z-3.5835)<.003)
                    {
                        float2 reveal=float2(.61,1.147)-abs(float2(p.x-doorX,p.y-1.16));
                        ao*=.39+.61*smoothstep(0,.105,min(reveal.x,reveal.y));
                        albedo*=.87+.17*runs;
                    }
                    if(abs(p.z-3.5835)<.003&&abs(p.x-doorX)<.54&&abs(p.y-1.73)<.21)
                    {
                        float ink=stencil(float2(doorX-p.x,p.y-1.73)/.247,p.x<0?6:8);
                        albedo=lerp(albedo,float3(.75,.423,.119),(.78+.22*grit)*(1-smoothstep(-.03,.03,ink)));
                    }
                }
                float pool=saturate(.33+n.y*.56+noise2(uv*.84)*.42-.37*rough);
                albedo*=1-wet*pool*.31;
                albedo=lerp(albedo,float3(.73,.76,.78),smoothstep(.34,.86,n.y)*flakes*smoothstep(.25,.56,grit));
                n=normalize(n+(u*micro.x+w*micro.y)*lerp(.82,.43,metal));
                Light sun=GetMainLight(TransformWorldToShadowCoord(p));
                float3 halfDir=normalize(v+sun.direction);
                float facing=saturate(dot(n,sun.direction));
                float gloss=saturate(_Gloss+.31*(.55-rough)+wet*pool*.39+.24*edgePaint);
                float reflection=pow(1-saturate(dot(n,v)),4);
                float3 hemi=lerp(float3(.33,.358,.515),float3(.53,.625,.72),day)*(.67+.41*n.y);
                hemi=lerp(hemi,float3(.041,.063,.116),night);
                float diffuse=lerp(.092+.15*painted+.15*abs(n.y),.69,day);
                float3 col=albedo*(hemi+sun.color*sun.shadowAttenuation*facing*diffuse);
                col+=sun.color*sun.shadowAttenuation*facing*pow(saturate(dot(n,halfDir)),exp2(4+7*gloss))*gloss*(.24+.52*metal+.46*wet);
                float3 rr=reflect(-v,n);
                float3 reflected=lerp(float3(.63,.258,.137),float3(.34,.52,.69),day)*saturate(.34+rr.y);
                col+=reflected*(1-.82*night)*(.09+.8*reflection)*gloss*gloss;
                float lamps=warm(float3(abs(pp.x)-4,p.y-4.116,p.z-3.564),.88)
                    +warm(float3(pp.x,p.y-4.116,p.z-3.564),.85)
                    +warm(float3(abs(pp.x)-7.22,p.y-2.64,p.z-3.58),.83)
                    +warm(p-float3(-7.46,2.07,3.32),.82);
                col+=float3(1,.43,.13)*lamps*(albedo*1.54+.012);
                if(_Kind>.5&&_Kind<1.5)
                {
                    // Same positions as the three fittings in Facade().
                    float dx=abs(frac(pp.x*.25+.5)-.5)*4;
                    float3 lampDir=float3(1.1,4.16,3.56)-p;
                    float glint=lightOnDeck(lampDir,v,n,wet)
                               +lightOnDeck(lampDir-float3(4,0,0),v,n,wet)
                               +lightOnDeck(lampDir+float3(4,0,0),v,n,wet);
                    float poolLight=warm(float3(dx,0,p.z-3.49),1.78);
                    float spill=warm(float3(dx*1.82,0,p.z-3.26),1.15);
                    float grainReflection=clamp(.69+.6*grit+.68*(.59-rough),.34,1.5);
                    float3 amber=float3(1,.47,.177);
                    float3 bounce=amber*albedo*(.98*poolLight+.35*spill);
                    bounce+=amber*grainReflection*(glint+.051*spill);
                    col+=bounce*(1-.62*day)*(1-.86*flakes);
                    col+=float3(.122,.066,.017)*edgePaint*(.36+reflection)*(1-.8*night)*(1-flakes);
                }
                col*=ao;
                float haze=max(smoothstep(26,240-88*storm,dist),1-exp(-dist*_BorisCoast.z*.024));
                float bank=noise2(float2(p.x*.024+_Time.y*.006,p.y*.017));
                float height=smoothstep(76,202,p.y+(bank-.5)*47);
                float3 fogCol=lerp(float3(.17,.111,.16),float3(.194,.29,.42),day);
                fogCol=lerp(fogCol,float3(.081,.119,.165),storm)*(1-.934*night);
                // The distant flash should skim wet edges without bleaching
                // the shaded grating or erasing the paint on the handrail.
                float3 flash=_BorisAir.w*float3(.34,.52,.79)*(.039+.37*max(0,col));
                return half4(lerp(col+flash,fogCol,max(haze,height)),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
