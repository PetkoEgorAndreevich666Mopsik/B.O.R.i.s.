#ifndef BORIS_COAST_RAIN_GLASS
#define BORIS_COAST_RAIN_GLASS

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

float4 _BorisRain; // local rain, gale, crosswind m/s, retained water

// Return dark rim, reflected light and two components of the lens slope.
// The highlight belongs to the curved surface, never to an outline texture.
float4 GlassLens(float2 delta,float radius,float contour,float pixel)
{
    float2 q=delta/max(radius,pixel);
    float aa=max(.00008,.6*pixel);
    float coverage=(1-smoothstep(-aa,aa,contour))*saturate(1.5*radius/pixel);
    float edge=smoothstep(.48,.91,length(q));
    float2 glint=q-float2(-.33,-.5);
    float spec=.42*exp2(-19*dot(glint,glint))+.11*edge*saturate(.55+q.y);
    return coverage*float4(.13+.29*edge,spec,q);
}

// Vary both age and offset between cells so beads arrive and shrink in place.
// At oblique angles subpixel droplets fade into the pane instead of sparkling.
float4 GlassBeads(float2 p,float spacing,float pixel,float t)
{
    float2 uv=p/spacing;
    float2 cell=floor(uv);
    float size=hash21(cell+3.17);
    float clock=frac(hash21(cell+2.5)+t*(.063+.16*size));
    float life=smoothstep(0,.087,clock)*(1-smoothstep(.68,1,clock));
    float2 centre=.16+.68*float2(hash21(cell),hash21(cell-8.31));
    float2 offset=(frac(uv)-centre)*spacing;
    float radius=spacing*(.023+.102*size*size)*(.55+.45*life);
    offset.y*=1-.26*size;
    offset.x*=1+.14*sin(cell.y+83*p.y);
    float detail=1-smoothstep(.065,.27,pixel/spacing);
    return GlassLens(offset,radius,length(offset)-radius,pixel)*life*detail;
}

// Each winding track is fixed on the glass. A heavy bead accelerates and
// stalls along it. Tiny remnants pinch off as its trail drains from the top.
float4 GlassChannel(float2 p,float pitch,float pixel,float flow,float gust,out float swept)
{
    float lane=floor(p.x/pitch);
    float seed=hash21(float2(lane,43.11));
    float channel=(lane+.20+.60*seed)*pitch;
    float presence=smoothstep(.16,.59,seed+.28*flow)*(1-smoothstep(.006,.022,pixel));
    swept=0;
    [branch] if(abs(p.x-channel)>.036 || presence<.001) return 0;

    float f=seed*37;
    float x=p.x-channel+.0048*sin(p.y*12+f)+.0017*sin(p.y*43+lane)+.0006*sin(p.y*91+f);
    float t=_Time.y*(.099+.21*seed);
    float speed=t+.057*sin(t*11+f)+.021*sin(t*16+lane);
    float trail=frac(p.y+speed+f)-.10;
    float r=.0026+(.0034+.00084*flow)*seed;
    float2 lobe=float2(x*(1+.75*smoothstep(0,.014,trail)),.56*trail);
    float contour=length(lobe)-r;
    float pickup=0;
    // In the wider lanes the runner meets pinned beads. Their centres stay
    // on the pane. Both offsets increase upwards, so their difference is
    // constant across each bead and crosses zero as the runner overtakes it.
    if(pitch>.12)
    {
        float band=.17+.061*seed;
        float site=hash21(float2(lane,floor(p.y/band)));
        float dy=(frac(p.y/band)-.34-.32*site)*band;
        float gap=trail-dy;
        float transfer=smoothstep(-.014,-.001,gap);
        float pinned=.0017+.0023*site;
        pickup=transfer*(1-smoothstep(.006,.028,gap));
        r+=.32*pinned*pickup;
        float2 bead=float2(x-.011*(site-.5)*(1-transfer),dy);
        float beadR=pinned*(1-transfer+smoothstep(.34,.78,gap));
        // Smooth union before shading gives a single rim and one lens sample.
        float a=length(lobe)-r;
        float b=length(bead)-beadR;
        float k=saturate(.5+(a-b)/.004);
        contour=lerp(a,b,k)-.002*k*(1-k);
        r=lerp(r,beadR,k);
        lobe=lerp(lobe,bead,k);
    }
    float4 head=GlassLens(lobe,r,contour,pixel);
    float reach=.22+.42*seed;
    float film=smoothstep(-.004,.014,trail)*(1-smoothstep(.055,reach,trail));
    // The cleared strip outlasts the meniscus. Mist beads grow back as the
    // wake thins. Only the thin tail is pushed sideways by the current gust.
    float sweepWidth=.006+.008*seed;
    swept=presence*film*(1-smoothstep(.42*sweepWidth,sweepWidth,abs(x)));
    x+=clamp(trail,0,.42)*.009*gust;
    float neck=.71+.16*sin(p.y*121+f)+.13*sin(p.y*332+lane);
    float width=(.00052+(.0021+.00094*flow*seed+.0011*pickup)*film)*neck;
    float aa=max(pixel*.61,.00009);
    float edge=(1-smoothstep(width-aa,width+aa,abs(x)))*saturate(width/aa);
    float dx=clamp(x/max(width,aa),-1.,1.);
    float4 ribbon=float4(.19,.077*saturate(.52+dx),.46*dx,0)*edge*film;
    return (head+ribbon)*presence;
}

float4 GlassWater(float2 p)
{
    // Wet aggregates dissolve on the warm panes even when there is no rain.
    float water=saturate(_BorisRain.w+.31*_BorisWinter.x);
    float flow=saturate(_BorisRain.x+.072*_BorisWinter.x);
    float2 span=fwidth(p);
    float pixel=max(.000065,max(span.x,span.y));
    float cluster=.78+.22*sin(p.x*6.3+p.y*1.9)*sin(p.y*7.7-p.x*1.5);
    float gust=clamp(_BorisRain.z*.19,-1.,1.);
    float4 fine=GlassBeads(p+9,.018,pixel,_Time.y*.54);
    float4 drops=GlassBeads(p,.046,pixel,_Time.y);
    float clearedA,clearedB;
    float narrow=.31+.53*flow;
    float4 streams=GlassChannel(p,.154,pixel,flow,gust,clearedA)
                  +GlassChannel(p+float2(3.19,7.31),.093,pixel,flow,gust,clearedB)*narrow;
    float activity=smoothstep(.07,.74,water)*(.38+.62*flow);
    float cleared=.96*activity*max(clearedA,narrow*clearedB);
    return saturate(water*1.25)*cluster*(.59*fine+drops)*(1-cleared)+streams*activity;
}

// URP's opaque copy does not contain the transparent sea. Keep the glass
// highlights there but refract only opaque objects or sky above the horizon.
float GlassRefraction(float4 pos,float3 world,float3 eye,float2 slope,out float3 sampleColor)
{
    sampleColor=0;
    float weight=saturate(dot(slope,slope)*1.5);
    [branch] if(weight<.005 || _CameraOpaqueTexture_TexelSize.z<16 || _CameraDepthTexture_TexelSize.z<16)
        return 0;
    float2 screen=GetNormalizedScreenSpaceUV(pos);
    // The droplet slope is in pane space, including on the hinged leaf.
    float3 tangent=normalize(unity_ObjectToWorld._m00_m10_m20);
    float3 bitangent=normalize(unity_ObjectToWorld._m01_m11_m21);
    float2 shift=mul((float3x3)UNITY_MATRIX_V,tangent*slope.x+bitangent*slope.y).xy;
    shift*=float2(_ScreenParams.y/_ScreenParams.x,_ProjectionParams.x);
    float2 uv=saturate(screen+shift*.014);
    float sceneDepth=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
    float glassDepth=-TransformWorldToView(world).z;
    float behind=step(glassDepth+.025,sceneDepth);
    float above=step(0,eye.z)+(1-step(0,eye.z))*(1-smoothstep(-.031,-.008,eye.y));
    sampleColor=SampleSceneColor(uv);
    return .38*weight*behind*above;
}

#endif
