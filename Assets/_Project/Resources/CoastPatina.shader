Shader "BORis/Coast patina"
{
    Properties
    {
        _BaseColor("Finish", Color)=(1,1,1,1)
        _BaseMap("Photometric base", 2D)="white" {}
        _BumpMap("Relief", 2D)="bump" {}
        _Rough("Roughness", 2D)="gray" {}
        [HideInInspector] _CloudVolume("Cloud density",3D)="white" {}
        [HideInInspector] _BorisCumulus ("Maritime bank", 3D) = "black" {}
        [HideInInspector] _BorisCumulusScale ("Bank scale", Vector) = (0,0,0,0)
        _Kind("Surface",Float)=0
        _Gloss("Gloss",Float)=.3
        [HideInInspector] _ServiceOffset("Service axis", Float)=8.44
        [HideInInspector] _Walk("Landing widths, door margin, post line",Vector)=(4.24,3.9,.81,4.507)
        [HideInInspector] _DoorFace("Closed door Z", Float)=3.408
        [HideInInspector] _RepairSockets("Repair centre and socket offsets",Vector)=(-14.55,1.295,1.364,.883)
        [HideInInspector] _RepairHalfWidth("Repair half width",Float)=1.76
        [HideInInspector] _Ribs("Jamb centre, half width, column pitch, half width",Vector)=(5.88,.878,36,1.4)
        [HideInInspector] _Hatch("Equipment opening",Vector)=(15.32,1.42,1.36,1.242)
        [HideInInspector] _PierLobby("Pier recess, X, sill, half width, depth", Vector)=(0,0,0,0)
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
            float4 _BorisCumulusScale;
            float _Kind, _Gloss, _ServiceOffset;
            float4 _Fittings,_Ribs,_Hatch,_PierLobby;
            float4 _Walk,_RepairSockets;
            float _DoorFace,_RepairHalfWidth;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Rough); SAMPLER(sampler_Rough);
            float4 _BorisSky,_BorisCoast,_BorisAir;
            float4 _BorisMoon;
            float4 _BorisAssembly, _BorisProbe, _BorisCarriage;
            float3 _BorisSun;
            TEXTURE3D(_CloudVolume); SAMPLER(sampler_CloudVolume);
            #include "../Art/CoastalSky.hlsl"
            #include "../Art/ShoreMoon.hlsl"
            #undef sun
            #undef DAY
            #undef NIGHT
            #undef STORM
            struct V {float4 clip:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1;};
            V Vert(float3 p:POSITION,float3 n:NORMAL)
            {
                V o;o.p=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n);
                return o;
            }
            #include "../Art/CastConcrete.hlsl"
            float box2(float2 p,float2 h){float2 a=abs(p)-h;return length(max(a,0))+min(max(a.x,a.y),0);}
            #include "../Art/CoastTerrace.hlsl"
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
                float metal=step(2.5,_Kind), painted=step(3.5,_Kind)*(1-step(5.5,_Kind));
                float3 a=abs(n);
                float3 u=a.x>a.z&&a.x>a.y?float3(0,0,1):float3(1,0,0);
                float3 w=normalize(cross(n,u));u=cross(w,n);
                float2 uv=a.y>max(a.x,a.z) ? p.xz : (a.x>a.z ? p.zy : p.xy);
                float2 tex=uv*lerp(.365,1.2,metal);
                // Break the short repeat on the long cast faces. Keep the
                // normal, colour and roughness in register across a pour.
                if(_Kind<.5) tex=ConcreteUV(uv);
                if(_Kind==1) tex+=float2(.46,.175)*floor((p.x+3.9)*.7);
                float3 grain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,tex).rgb;
                float rough=SAMPLE_TEXTURE2D(_Rough,sampler_Rough,tex).r;
                float2 micro=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,tex)).xy;
                float2 pp=float2(p.x-1.1,p.y-4.4);
                float service=abs(pp.x)-_ServiceOffset;
                float doorX=1.1+sign(pp.x)*_ServiceOffset;
                float runs=noise2(uv*float2(2.7,.145))*.56+noise2(uv*float2(18,.56))*.44;
                float grit=noise2(uv*93)*.55+noise2(uv*18)*.32+noise2(uv*4.1)*.13;
                float3 albedo=ConcreteTint(grain,_BaseColor.rgb);
                float ao=1, edgePaint=0, film=0, polish=0;
                float diffWidth=max(.0035,.63*fwidth(pp.x)+.4*fwidth(pp.y));
                // Continuous cast spines have cold joints, not panel seams.
                // Measure their side faces along the canted wall; world Z alone
                // would drag the streaks sideways toward the top of the tower.
                float cant=max(0,pp.y)*.05241;
                float relief=p.z+cant-3.4;
                float3 lobby=float3(p.xy-_PierLobby.xy,-relief);
                bool insidePier=_PierLobby.z>0 && abs(lobby.x)<_PierLobby.z+.071 &&
                                lobby.y>=-.001 && lobby.y<3.58 && lobby.z>.001;
                float jambDist=abs(abs(pp.x)-_Ribs.x)-_Ribs.y;
                float ribDist=abs(frac(pp.x/_Ribs.z)-.5)*_Ribs.z-_Ribs.w;
                float returnDist=min(jambDist,ribDist);
                if(_Kind<-.5)
                {
                    float2 form=float2(lerp(pp.x,relief,step(.64,a.x)),pp.y);
                    float mixLine=frac((form.y+.16)/12);
                    float liftJoint=12*min(mixLine,1-mixLine);
                    float wash=noise2(form*float2(3.7,.165))*.68+noise2(form*float2(19,.52))*.32;
                    float seam=1-smoothstep(.003,.024+diffWidth,liftJoint);
                    ao*=1-.41*seam*(1-smoothstep(.028,.36,diffWidth));
                    ao*=lerp(.34,1,smoothstep(-.12,.84,relief));
                    float patina=smoothstep(.62,.82,wash+.18*(grit-.5));
                    float formAge=noise2(float2(p.x*.21,p.y*.084));
                    albedo*=.72+.35*wash+.16*noise2(form*.44)+.16*(formAge-.5);
                    albedo+=float3(.039,.036,.032)*patina;
                    albedo*=lerp(1,.66,step(.82,a.x));
                    albedo=lerp(albedo,float3(.038,.056,.022),.76*(1-smoothstep(-.51,1.27,p.y+wash*.53)));
                }
                else if(_Kind<.5||(_Kind>1.5&&_Kind<2.5))
                {
                    float2 q=pp/float2(6,4);
                    float rainOnWall=1;
                    // Turn the formwork around the reveals. Projecting the
                    // vertical wall joints onto the floor would stretch them.
                    if(insidePier)
                    {
                        float back=_PierLobby.w-lobby.z;
                        float side=_PierLobby.z-abs(lobby.x);
                        float h=min(lobby.y,3.5-lobby.y);
                        float corner=a.y>.7 ? min(side,back) : (a.x>.7 ? min(back,h) : min(side,h));
                        ao*=lerp(.43,1,smoothstep(-.045,.31,corner)) *
                            lerp(1,.76,smoothstep(0,2.4,lobby.z));
                        float shield=smoothstep(0,.85,lobby.z);
                        wet*=1-.94*shield;
                        flakes*=1-shield;
                        // Rain runs down exposed vertical concrete only. Keep
                        // the aggregate, joints and scuffs under the lintel.
                        rainOnWall=(1-shield)*(1-a.y);
                        runs=lerp(.5+.26*(noise2(uv*2.7)-.5),runs,rainOnWall);
                        if(a.y>.7)
                            q=float2(lobby.x/1.4,lobby.z/1.2);
                        else if(a.x>.7)
                            q=float2(lobby.z/2.4,lobby.y/3.5);
                        else
                            q=float2(lobby.x/5.6+.5,lobby.y/3.5);
                        // Shadows behind the door frame, blind and sill.
                        if(back<.03)
                        {
                            ao*=.51+.49*smoothstep(-.03,.17,box2(lobby.xy-float2(0,1.34),float2(1.54,1.34)));
                            // Shadow of the isolator and a restrained fan of
                            // hand grime on the concrete beside the enclosure.
                            float2 boxOffset=lobby.xy-float2(-1.886,.992);
                            float housing=box2(boxOffset,float2(.161,.188));
                            ao*=.48+.52*smoothstep(-.01,.085,housing);
                            float touch=length((boxOffset-float2(.123,-.023))*float2(3.6,4.1));
                            ao*=1-.22*(1-smoothstep(.59,1.26,touch+.27*grit));
                        }
                        if(lobby.x>2.76)
                        {
                            ao*=.57+.43*smoothstep(-.04,.2,box2(lobby.zy-float2(1.53,1.63),float2(.70,.73)));
                            ao*=.59+.41*smoothstep(-.02,.12,box2(lobby.zy-float2(1.53,.937),float2(.73,.032)));
                        }
                    }
                    // Full central panel between half-width returns. No seam
                    // crosses the C-07 stencil or the inspector's 4 m course.
                    float width=6;
                    if(abs(pp.x)<6)
                    {
                        if(abs(pp.x)<3)q.x=pp.x/6+.5;
                        else { width=3;q.x=pp.x/3; }
                    }
                    float2 edge=(.5-abs(frac(q)-.5))*float2(width,4);
                    float seam=min(edge.x,edge.y);
                    float pin=length(edge-.146);
                    float nearDetail=1-smoothstep(.035,.36,diffWidth);
                    // New panel has its own real seals and lifting plugs.
                    float repair=step(1.5,_Kind);
                    float oldDetail=nearDetail*(1-repair);
                    ao*=1-.72*oldDetail*(1-smoothstep(.008,.032+diffWidth,seam));
                    ao*=1-.5*oldDetail*(1-smoothstep(.032,.049+diffWidth,pin));
                    ao*=1-.25*oldDetail*(1-smoothstep(.002,.01+diffWidth,abs(pin-.064)));
                    float runoff=ConcreteRunoff(uv,runs);
                    runoff=lerp(.48+.18*(grit-.5),runoff,rainOnWall);
                    float scale=smoothstep(.566,.76,runoff+.06*(grit-.5));
                    float belowJoint=1-smoothstep(.04,1.27,4*frac(1-q.y));
                    // Replaced precast is one panel, including the continuous
                    // repair stripe. It must not inherit a second random grid.
                    float pour=lerp(randomCell(floor(q)),.48,repair);
                    float cloud=noise2(uv*.62)+.44*(noise2(uv*2.7)-.5);
                    // Different batches have a distinct aggregate and porosity.
                    // Keep the variation inside a pour. Water and lime cross it.
                    float age=(1-repair)*(.31+.69*randomCell(floor(q)+41.53));
                    AgeConcrete(uv,runs,grit,cloud,pour,age,albedo,rough);
                    // A rolled seal catches light along only one lip of a joint.
                    float2 lip=abs(edge-.034);
                    float catchLight=1-smoothstep(.002,.012+diffWidth,min(lip.x,lip.y));
                    albedo+=.036*catchLight*oldDetail*step(.5,frac(edge.x<edge.y?q.x:q.y));
                    // Rain leaches lime at seams and leaves an oxide trail
                    // directly beneath each old embedded fixing.
                    float fall=4*frac(1-q.y);
                    float trail=abs(edge.x-.146+.035*(grit-.5)+.045*(runs-.5));
                    float seep=(1-smoothstep(.018,.09+diffWidth,trail))*smoothstep(.1,.24,fall)*(1-smoothstep(.24,2.08,fall));
                    float runoffTail=smoothstep(.16,.28,fall)*(1-smoothstep(.27,2.65,fall));
                    float rill=(1-smoothstep(.036,.168+diffWidth,trail))*runoffTail;
                    albedo*=1-.28*rill*oldDetail*(.23+runs)*rainOnWall;
                    albedo=lerp(albedo,float3(.08,.036,.018),.74*oldDetail*seep*rainOnWall);
                    albedo+=float3(.075,.064,.052)*scale*oldDetail*(.32+.68*belowJoint);
                    albedo*=1+.066*scale*nearDetail-.39*smoothstep(.62,.8,1-runoff)*belowJoint*(1-repair);
                    // Chips and residue decay with distance, unlike the wide
                    // discolouration around each precast panel.
                    albedo*=1-.17*oldDetail*(1-smoothstep(.025,.23,seam))*(.32+runs);
                    float2 bevel=oldDetail*(1-smoothstep(.008,.041+diffWidth,edge))*sign(frac(q)-.5);
                    micro+=bevel*.45;
                    ConcreteSplash(p.y,grit,runs,cloud,scale,albedo);
                    float mark=abs(p.y-5.72)-.176;
                    if(abs(pp.x)<3&&p.y>6&&p.y<8.4)
                        mark=min(mark,stencil(float2(-pp.x,p.y-7.09)/float2(1.5,1.91),7));
                    float coverage=(1-smoothstep(-diffWidth,diffWidth,mark))*step(.9,n.z);
                    float flake=grit+.18*(runs-.55)+.22*(cloud-.5);
                    float loss=smoothstep(.263,.447,flake+.27*repair);
                    float3 paint=lerp(float3(.447,.197,.036),float3(.623,.287,.047),repair);
                    albedo=lerp(albedo,paint*(.72+grain.g),coverage*loss*(.88+.12*repair));
                    float haunch=saturate(pp.y/3.78);
                    float depth=lerp(lerp(1.04,1.84,haunch),lerp(.45,1.32,haunch),step(jambDist,ribDist));
                    ao*=.42+.58*smoothstep(-.055,depth*.69,returnDist);
                    // Dried salts and dark run-off under the old panel bed.
                    float2 socketPlane=pp-_RepairSockets.xy;
                    float2 jointLine=socketPlane+float2(0,1.299);
                    float apron=(1-smoothstep(-.02,.136,abs(jointLine.x)-_RepairHalfWidth))*step(jointLine.y,0)
                                *smoothstep(-1.8,.01,jointLine.y+.45*(grit-.5));
                    albedo+=float3(.084,.074,.068)*apron*scale;
                    albedo*=1-.24*apron*(1-runs);
                    // Contact under the protruding replacement and the cage brackets.
                    float plug=box2(socketPlane,float2(_RepairHalfWidth+.034,1.29));
                    if(repair>.5)
                    {
                        float2 d=abs(socketPlane)-_RepairSockets.zw;
                        float gap=length(d);
                        float bed=1-smoothstep(.09,.108,relief);
                        ao*=1-.62*bed*(1-smoothstep(.151,.22+diffWidth,gap));
                        float dripY=_RepairSockets.w-socketPlane.y;
                        float bleed=1-smoothstep(.03,.125+diffWidth,abs(d.x+.045*(runs-.5)));
                        albedo*=1-.22*bleed*bed*smoothstep(.1,.21,dripY)*(1-smoothstep(.21,.83,dripY));
                    }
                    ao*=1-.48*(1-repair)*(1-smoothstep(-.018,.123,plug));
                    float rung=min(abs(pp.x-4.26),abs(service-(pp.x<0?2.98:2.658)));
                    ao*=1-.20*(1-smoothstep(.16,.57,rung))*smoothstep(.44,1.17,p.y);
                    if(p.y<4.4)
                    {
                        // Old rectangular equipment pad behind the four orphaned
                        // anchors. Water follows the studs down to the tide line.
                        float2 old=p.xy-float2(-13.93,1.5);
                        float pad=box2(old,float2(.819,.361));
                        float drip=smoothstep(.028,.064,abs(abs(old.x)-.73)+.028*(grit-.5));
                        float below=1-smoothstep(.26,.294,old.y);
                        float stain=(1-drip)*below*smoothstep(-1.24,-.27,old.y+.52*(runs-.5));
                        albedo*=1+.28*(1-smoothstep(.0,.038,pad));
                        albedo=lerp(albedo,float3(.115,.045,.016),.74*stain);
                        // Faded ventilation arrows point along the wall.
                        float cy=abs(p.y-2.156);
                        float cx=-p.x-12.96-.52*(.104-cy);
                        float chevron=abs(frac(cx/.182)-.5)*.182;
                        float ink=step(0,cx)*step(cx,.546)*(1-smoothstep(.092,.113,cy))
                                  *(1-smoothstep(.01,.028+diffWidth*.5,chevron));
                        albedo=lerp(albedo,float3(.51,.236,.046),ink*.74*smoothstep(.25,.5,grit));
                        ao*=.64+.36*smoothstep(-1,1.5,p.y);
                        float door=box2(float2(service,p.y-1.21),float2(.695,1.22));
                        float window=box2(p.xy-float2(1.1-_ServiceOffset-1.53,1.68),float2(.685,.64));
                        ao*=.44+.56*smoothstep(0,.194,min(door,window));
                        float duct=box2(p.xy-float2(-12.1,1.975),float2(.735,.495));
                        float cover=box2(p.xy-float2(1.1-_ServiceOffset-1.53,.785),float2(.49,.174));
                        ao*=.55+.45*smoothstep(-.022,.161,min(duct,cover));
                        float fromSill=saturate((p.y-.94)*1.34);
                        float tail=1-smoothstep(.055,.21,abs(abs(p.x+12.1)-.7+.037*(runs-.5)));
                        albedo*=1-.47*tail*fromSill*step(p.y,1.55);
                        float2 gap=p.xy-_Hatch.xy;
                        float reveal=box2(gap,_Hatch.zw);
                        ao*=.35+.65*smoothstep(.016,.225,reveal);
                        float brine=1-smoothstep(.032,.125,abs(abs(gap.x)-1.218+.053*(runs-.5)));
                        albedo=lerp(albedo,float3(.093,.045,.019),brine*.59*smoothstep(.36,1.65,gap.y)*step(gap.y,1.68));
                        float pipeX=doorX+(p.x<0?-2.42:1.923);
                        ao*=1-.23*(1-smoothstep(0,.155,abs(p.x-pipeX)))*(1-smoothstep(2.75,2.94,p.y));
                    }
                }
                if(_Kind>.5&&_Kind<1.5)
                {
                    float edge=min(p.z-3.25,6.32-p.z);
                    float dx=frac((pp.x+.82)/1.64)*1.64-.82;
                    float flank=abs(pp.x)-4.92;
                    float dpost=min(length(float2(dx,p.z-6.57)),
                        length(float2(flank,abs(p.z-4.26)-.77)));
                    float joint=(.5-abs(frac(pp.x*.7+.5)-.5))*(10./7.);
                    ao*=.47+.53*smoothstep(0,.215,edge+.038*grit);
                    ao*=.28+.72*smoothstep(.084,.29,dpost);
                    ao*=1-.36*(1-smoothstep(.02,.65,dpost));
                    ao*=1-.38*(1-smoothstep(0,.66,p.z-3.21));
                    ao*=.23+.77*smoothstep(.006,.016+.018*grit,joint);
                    float socket=length(float2(joint-.0543,abs(p.z-4.8275)-1.4575));
                    ao*=.47+.53*smoothstep(.018,.043,socket);
                    TerraceConcrete(p,joint,socket,edge,grit,rough,wet,albedo,micro,edgePaint,film);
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
                    // Do not carry marine corrosion through the glass onto the
                    // clean parts or tooling travelling on the indoor line.
                    if(abs(p.x-(1.1-_ServiceOffset-1.53))<.611 && p.z<3.4)exposed=0;
                    albedo*=1+painted*(.19*(grit-.52)+.19*(runs-.52));
                    albedo=lerp(albedo,lerp(float3(.097,.052,.035),float3(.05,.039,.032),painted),exposed*.84);
                    if(_Kind==5) TerraceEnamel(p,n,wet,albedo,micro,polish);
                    if(_Kind==6)
                    {
                        float strand=TerraceStrands(p,n);
                        albedo=_BaseColor.rgb*(.86+.41*strand);
                        polish=.76*strand;
                    }
                    // Exposed sill and lintel stay brighter than the deep slats.
                    if(abs(p.x-_Hatch.x)<_Hatch.z && abs(p.y-_Hatch.y)<_Hatch.w && p.z<3.395)
                    {
                        float2 edge=_Hatch.zw-abs(p.xy-_Hatch.xy);
                        ao*=.49+.38*smoothstep(0,.21,min(edge.x,edge.y));
                        albedo*=.69+.22*runs;
                    }
                    // The door stencil and its contact shadows share the same axis.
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
                            float halfWidth=.5*(p.x<0?_Walk.x:_Walk.y);
                            float centre=doorX+sign(pp.x)*(halfWidth-_Walk.z);
                            float span=halfWidth-.056;
                            float dx=abs(p.x-centre);
                            float foot=length(float2(min(dx,abs(dx-span)),p.z-_Walk.w));
                            ao*=.38+.62*smoothstep(.027,.162,foot+abs(p.y));
                            ao*=.32+.68*smoothstep(0,.53,p.z-3.47);
                        }
                    }
                    if(abs(p.x-doorX)<.65 && abs(p.z-_DoorFace)<.003)
                    {
                        float2 reveal=float2(.59,1.126)-abs(float2(p.x-doorX,p.y-1.167));
                        ao*=.39+.61*smoothstep(0,.105,min(reveal.x,reveal.y));
                        albedo*=.87+.17*runs;
                    }
                    if(abs(p.z-_DoorFace)<.003&&abs(p.x-doorX)<.54&&abs(p.y-1.73)<.21)
                    {
                        float ink=stencil(float2(doorX-p.x,p.y-1.73)/.247,p.x<0?6:8);
                        float enamel=.54+.46*smoothstep(.208,.47,grit+.23*(runs-.5));
                        albedo=lerp(albedo,float3(.75,.423,.119),enamel*(1-smoothstep(-.03,.03,ink)));
                    }
                }
                float pool=saturate(.33+n.y*.56+noise2(uv*.84)*.42-.37*rough);
                albedo*=1-wet*pool*.31;
                // Separate cold, exposed caps from the sheltered walk. Patches
                // recede at their margins, leaving a rough rim over wet enamel.
                float cap=0;
                [branch] if(flakes>.001 && n.y>.28)
                {
                    float lee=smoothstep(3.24,4.61,p.z+.22*(runs-.5));
                    float streak=noise2(p.xz*float2(1.67,4.2)+.28*runs);
                    float patchiness=.42*streak+.26*runs+.32*grit;
                    float capture=lerp(.74,1,metal)*lerp(.39,1,lee);
                    if(_Kind==1)
                    {
                        float drift=noise2(p.xz*float2(.79,2.63)+streak*.42);
                        capture*=.36+.43*drift+.14*smoothstep(5.68,6.31,p.z);
                    }
                    float mass=flakes*capture+1.03*(patchiness-.5);
                    // Salt and small hollows leave broken margins on the slabs.
                    float border=smoothstep(.16,.43,mass);
                    cap=border*smoothstep(.32,.88,n.y+.22*(grit-.5))*saturate(flakes*7);
                    albedo=lerp(albedo,float3(.655,.719,.791)*(.75+.25*border+.19*(grit-.5)),cap);
                    micro*=1-.79*cap;
                    film*=1-cap;
                }
                n=normalize(n+(u*micro.x+w*micro.y)*lerp(.82,.43,metal));
                Light sun=GetMainLight(TransformWorldToShadowCoord(p));
                float facing=saturate(dot(n,sun.direction));
                if(insidePier)
                {
                    // Clip sunlight to the rectangular mouth even beyond
                    // the last shadow cascade.
                    float2 hit=lobby.xy+sun.direction.xy*lobby.z/max(.01,sun.direction.z);
                    float rim=min(_PierLobby.z-abs(hit.x),3.5-hit.y);
                    facing*=smoothstep(-.09,.09,rim)*step(.001,sun.direction.z);
                }
                float gloss=saturate(_Gloss+.31*(.55-rough)+wet*pool*.39+.24*(edgePaint+polish));
                gloss=lerp(gloss,.145,cap);
                float reflection;
                float3 rr;
                float3 col=FacadeLight(albedo,n,v,sun,facing,gloss,wet,_Kind,a,relief,returnDist,reflection,rr);
                float lamps=warm(float3(abs(pp.x)-4,p.y-4.116,p.z-3.564),.88)
                    +warm(float3(pp.x,p.y-4.116,p.z-3.564),.85)
                    +warm(float3(service,p.y-2.64,p.z-3.58),.83)
                    +warm(p-float3(1.1-_ServiceOffset-1.34,2.07,3.32),.82);
                col+=float3(1,.43,.13)*lamps*(albedo*1.54+.012);
                if(metal>.5&&abs(service)<3.96&&p.z<4.86)
                {
                    float doorDx=service;
                    float drop=2.78-p.y;
                    float beam=warm(float3(1.75*doorDx,0,p.z-3.6),.54+.28*saturate(drop));
                    float shade=smoothstep(.008,.127,drop)*(1-smoothstep(.07,1.78,drop));
                    float floorGlow=warm(float3(doorDx,p.y*2,p.z-3.79),1.25)*saturate(n.y);
                    col+=float3(1,.398,.112)*(beam*shade*(.054+.71*albedo)+floorGlow*.096);
                }
                if(_Kind>.5&&_Kind<1.5)
                {
                    [branch] if(film>.002 && n.y>.7)
                        col=TerraceReflection(p,rr,film,reflection,col);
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
                    bounce+=amber*grainReflection*((.7+.68*film)*glint+.038*spill);
                    float3 portable=float3(-1.793,.184+.508*_Fittings.x,3.82)-p;
                    bounce+=amber*_Fittings.y*lightOnDeck(portable,v,n,wet)*(.13+.53*film)
                        *(1-smoothstep(.95,2.83,length(portable)));
                    col+=bounce*(1-.62*day)*(1-.86*flakes);
                    col+=float3(.122,.066,.017)*edgePaint*(.36+reflection)*(1-.8*night)*(1-flakes);
                }
                if(metal>.5)
                {
                    // The top of the enamel tube forms a thin silver line.
                    // Worn paint scatters it, exposed strands catch pinpoints.
                    // Stop before the glazed assembly bay and recessed doors.
                    [branch] if(night>0 && p.z>3.46 && !insidePier && dist<30)
                    {
                        float3 L=_BorisMoon.xyz;
                        float lit=smoothstep(.006,.41,dot(n,L));
                        float mirror=saturate(dot(reflect(-v,n),L));
                        float lobe=pow(mirror,lerp(18,65,gloss));
                        float ridge=pow(mirror,5)*smoothstep(.08,.74,n.y);
                        float finish=saturate(gloss+.24*polish);
                        float glimmer=(.024+.142*finish+.086*wet)*lobe+.026*ridge;
                        float edge=.009*saturate(n.y)*(.28+.72*finish);
                        float falloff=1-smoothstep(12,30,dist);
                        col+=ShoreMoonlight()*(glimmer+edge)*lit*falloff*(1-cap);
                    }
                    if(_Kind==5)
                    {
                        // A narrow sky catch along the curved crown. Wet enamel
                        // carries a cooler horizon line and warmer light above it.
                        float crown=smoothstep(.975,1.007,p.y);
                        float glancing=exp2(-145*(rr.y-.128)*(rr.y-.128));
                        col+=lerp(float3(.78,.31,.089),float3(.41,.58,.74),max(day,storm))
                            *crown*(.043+.32*wet)*glancing*(1-.8*night)*saturate(gloss+polish*.22);
                    }
                    // Recessed behind the C-06 window, the workpieces receive
                    // a pool of warm task light instead of direct sunlight.
                    float2 bay=p.xy-float2(1.1-_ServiceOffset-1.53,1.68);
                    [branch] if(p.z<3.402 && abs(bay.x)<.61 && abs(bay.y)<.58)
                    {
                        float3 bulb=float3(.263,.43,3.298)-float3(bay,p.z);
                        float3 l=SafeNormalize(bulb);
                        float pool=1/(1+2.85*dot(bulb,bulb));
                        float facing=saturate(.13+.87*dot(n,l));
                        float highlight=pow(saturate(dot(n,SafeNormalize(l+v))),26);
                        float3 key=float3(1,.59,.294)*pool*(1.8*facing*albedo+.46*gloss*highlight);
                        float3 fill=albedo*(float3(.235,.147,.081)+float3(.092,.112,.129)*saturate(n.z));
                        float3 tool=p-_BorisAssembly.xyz;
                        float task=warm(tool,.168)*_BorisAssembly.w;
                        float lip=smoothstep(.007,.095,min(.61-abs(bay.x),.57-abs(bay.y)));
                        col=col*.048+(fill+key+float3(.99,.53,.18)*(.095+albedo)*task)*(.34+.66*lip);
                    }
                    // No hard black undersides or bright yellow bars up at
                    // cloud height. Surface rust softens the distant railings.
                    float high=smoothstep(6.2,22,p.y);
                    if(abs(pp.x)>5.5 && painted>.5)
                        col=lerp(col,col*float3(.64,.65,.78),.88-.38*wet);
                    col=lerp(col,col*float3(.76,.69,.64),painted*high);
                    col+=float3(.013,.014,.021)*high*saturate(-n.y)*(1-night);
                }
                // The shoe follows a horizontal joint on the inclined face.
                // Keep the seal dark through the light pool by shading before AO.
                float2 underCarriage=p.xy-_BorisCarriage.xy;
                [branch] if(_Kind==0 && _BorisCarriage.w>0 && all(abs(underCarriage)<1.72))
                {
                    float2 shadow=max(abs(underCarriage)-float2(.37,.205),0);
                    col*=1-.51*exp2(-21*dot(shadow,shadow));
                    float2 spot=p.xy-_BorisProbe.xy;
                    float edge=spot.x*.62+spot.y*.25;
                    float radius=max(0,dot(spot,spot)-edge*edge);
                    float light=.93*exp2(-27*radius)+.28*exp2(-5*radius);
                    col+=float3(1,.515,.156)*(.057+2.75*albedo)*light*_BorisProbe.w;
                }
                // Muted warm aggregate on the dry, sheltered faces only.
                if(insidePier)
                    col*=lerp(float3(1,1,1),float3(1.12,1.015,.876),smoothstep(.04,1.34,lobby.z));
                col*=ao;
                float bank;
                float3 wall=FacadeAir(p,dist,col,bank);
                // Only march clouds in the narrow strip where masonry
                // disappears into the bank. No extra sky pass near the player.
                [branch] if(p.y>42)
                {
                    float veil=smoothstep(57,156,p.y+(bank-.5)*74-12*storm);
                    float cloud=veil*smoothstep(42,63,p.y);
                    wall=lerp(wall,sky(-v),cloud);
                }
                return half4(wall,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
