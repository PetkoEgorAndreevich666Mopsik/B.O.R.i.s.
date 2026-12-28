#ifndef BORIS_COASTAL_SKY_INCLUDED
#define BORIS_COASTAL_SKY_INCLUDED
// Same view ray, sidereal clock and volume for the sky shell and upper works.
float _BorisCloudShadow;
#define DAY _BorisSky.x
#define NIGHT _BorisSky.y
#define STORM _BorisSky.z
float hash(float2 p)
{
    float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y)*q.z);
}
float noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f*f*(3-2*f);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
        lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
}
float clouds(float2 p)
{
    float a=0, w=.52;
    [unroll] for(int j=0;j<5;j++)
    {
        a+=noise(p)*w;
        p=mul(float2x2(1.7,-1.2,1.2,1.7),p)+13;
        w*=.5;
    }
    return a;
}
#define sun lerp(float3(-.413,.083,.907),_BorisSun,_BorisSky.w)
#include "MarineAir.hlsl"
float3 weather(float3 col) { return AirTint(col); }
float3 seaHorizon(float3 d) { return MarineRim(d,sun); }
// Rounded J2000 sky directions in degrees. Bright stars have true
// geometry. Fainter unresolved points provide the background.
float pointSource(float3 eq, float ra, float dec, float power)
{
    float3 axis=float3(cos(radians(ra))*cos(radians(dec)),
        sin(radians(ra))*cos(radians(dec)),sin(radians(dec)));
    float3 delta=eq-axis;
    float mask=saturate(1-dot(delta,delta)*168000);
    return power*mask*mask;
}

float3 nightLights(float3 d,float cloud,float h)
{
    float3 pole=float3(.6022,.7880,.1280);
    float3 east=float3(.20791,0,-.97815);
    float3 meridian=normalize(cross(pole,east));
    float u=dot(d,meridian),v=dot(d,east);
    float sn,cs;
    sincos(_BorisAir.z,sn,cs);
    float3 eq=normalize(float3(cs*u-sn*v,sn*u+cs*v,dot(d,pole)));
    float2 coords=float2(atan2(eq.y,eq.x),asin(clamp(eq.z,-.99999,.99999)));
    float2 field=coords*144;
    float seed=hash(floor(field));
    float faint=step(.985,seed)*(1-smoothstep(.012,.186,length(frac(field)-.5)));
    // Orion, including the three belt stars, and winter neighbours.
    float cool=pointSource(eq,83.000,-.30,.67)+pointSource(eq,84.05,-1.20,.78)
        +pointSource(eq,85.19,-1.94,.75)+pointSource(eq,78.64,-8.20,1.16)
        +pointSource(eq,81.28,6.35,.81)+pointSource(eq,86.94,-9.67,.67)
        +pointSource(eq,101.287,-16.716,1.84)+pointSource(eq,114.83,5.22,1.07)
        +pointSource(eq,113.65,31.89,.77)+pointSource(eq,152.09,11.97,.86)
        +pointSource(eq,279.24,38.78,1.21)+pointSource(eq,297.70,8.87,1.03)
        +pointSource(eq,310.36,45.28,.91)+pointSource(eq,201.30,-11.16,.91)
        +pointSource(eq,37.95,89.264,.68);
    float gold=pointSource(eq,88.79,7.407,1.1)+pointSource(eq,68.98,16.51,.97)
        +pointSource(eq,116.33,28.03,.91)+pointSource(eq,79.17,46,1.17)
        +pointSource(eq,213.92,19.18,1.13)+pointSource(eq,247.35,-26.43,1);
    float galactic=dot(eq,float3(-.867666,-.198076,.455984));
    float band=exp(-abs(galactic)*8)*(.14+.86*clouds(eq.xy*15+eq.z*7));
    float moon=saturate(_BorisMoon.y*6)*_BorisMoon.w;
    float inside=1-smoothstep(2.5,3.55,_WorldSpaceCameraPos.z);
    float tremor=1+.19*sin(_Time.y*4+seed*89)*(1-smoothstep(.04,.44,h));
    float3 stars=float3(.79,.87,1)*cool+float3(1,.78,.581)*gold;
    stars+=float3(.64,.716,.98)*(faint*(.26+.26*seed)+.039*band)*(1-.76*inside);
    return stars*smoothstep(.02,.23,h)*tremor*cloud*(1-.67*moon)*(1-.37*inside);
}

// A vertical curtain in front of the upper cloud layer. Sampling
// by direction retains the folds low down where horizontal slabs
// would be compressed into a set of parallel lines.
float3 stormFront(float3 d,float3 background,float trans,float high)
{
    float h=d.y;
    float drift=_Time.y*.0061;
    float2 q=float2(atan2(d.x,d.z)-drift,h);
    float2 baseUV=q*float2(3.9,7.8);
    float fold=clouds(baseUV+float2(7.36,2.31));
    float2 curl=baseUV*2.42+float2(.24,-.77)*fold;
    float detail=clouds(curl+float2(-.72*drift,5.46));
    float ridge=abs(.55-detail);
    float profile=.097+.13*(fold-.5)+.079*(detail-.5);
    float veil=1-smoothstep(profile-.048,profile+.057,h);
    float turbulence=.64*fold+.36*detail;
    // Open breaks in the underside, with cool silver light on
    // the higher cloud visible just inside their ragged rims.
    float aperture=smoothstep(.54,.754,turbulence+.026*high);
    float seam=exp(-abs(turbulence-.624)*32)*(1-smoothstep(.012,.125,ridge));
    float3 deep=float3(.006,.016,.04);
    float3 body=lerp(deep,float3(.043,.089,.162),
                     saturate(.19+1.23*(detail-.39)+.68*(fold-.52)+.45*trans));
    float3 cloud=body+float3(.165,.259,.38)*(aperture+.21*seam);
    cloud*=.75+.51*high;
    // Sheared shafts of precipitation hang below only some of
    // the lobes. The streaks fall to the right like nearby drops.
    float slant=q.x+h*.42;
    float apron=clouds(float2(slant*3.64,2.28+h*2.4));
    // The sheets lose contrast in sea spray at different heights.
    // Bend the distant rain with the gusts instead of a hard cutoff.
    float strand=slant+.019*(fold-.5)+.052*h*(detail-.5);
    float threads=noise(float2(strand*163,h*9+_Time.y*.39));
    float shaft=smoothstep(.315,.75,apron+.062*(threads-.5));
    float3 scattered=lerp(float3(.055,.109,.184),float3(.011,.031,.064),shaft);
    float3 front=lerp(cloud,scattered,veil*(.62+.28*shaft));
    front*=lerp(.62,1,DAY)*(1-.87*NIGHT);
    return lerp(front,background,smoothstep(.4,.78,h));
}

// Fixed control points for one discharge. Moving the path while
// its afterglow decays gives an unintended flickering effect.
float course(float t,float id)
{
    float2 uv=float2(t,id);
    return .029*(noise(uv*float2(5,1))-.5)
          +.011*(noise(uv*float2(17,1)+13)-.5)
          +.005*(noise(uv*float2(46,1)+21)-.5);
}
float flashOverWater(float3 d,float trans)
{
    // Same 57.6 second period as CoastAtmosphere. Some strokes
    // stay inside the cloud, others fork below its base.
    float id=floor(_Time.y/57.6);
    float seed=hash(float2(id,11.71));
    float2 p=float2(atan2(d.x,d.z)+.17+.26*seed,d.y);
    float2 halo=(p-float2(0,.137))*float2(4.1,6.4);
    float scatter=exp(-dot(halo,halo))*(.105+.28*(1-trans));
    if(seed<.28 || abs(p.x)>.1 || p.y>.165) return scatter;
    float t=saturate((.153-p.y)/.141);
    float dx=p.x-course(t,id+9)+.031*t;
    float fork1=dx-.122*max(0,t-.29);
    float fork2=dx+.148*max(0,t-.57);
    float core=exp(-abs(dx)*1190);
    float branches=exp(-abs(fork1)*1820)*(1-smoothstep(.41,.65,t))
                  +exp(-abs(fork2)*1940)*(1-smoothstep(.62,.86,t));
    float falloff=smoothstep(0,.22,t)*(1-smoothstep(.85,1,t));
    return scatter+falloff*(.14*exp(-abs(dx)*177)+1.68*core+.48*branches);
}

// The light-space map needs the same optical depth as the visible sun.
// When only transmittance is used the compiler drops the scattering branch.
float cloudBank(float3 origin,float3 d,float morning,float glow,float3 overcast,float3 edgeLight,
                out float3 scatter,out float high,out float belt)
{
    float h=max(0,d.y);
    // March between cloud base and top. All rays use the same moving world-space volume.
    float facing=smoothstep(-.05,.58,-d.z);
    // Change density in place; keep the sampling slab fixed as the front passes.
    float bottom=lerp(134,107,facing);
    float thickness=lerp(53,84,facing);
    float start=max(0,(bottom-origin.y)/max(h,.025));
    float stride=thickness/(max(h,.025)*22);
    float3 pos=origin+d*(start+.5*stride);
    float3 wind=float3(.83,.013,.21)*_Time.y;
    float trans=1;
    scatter=0;
    // A thin veil runs across the taller banks, with its own wind shear.
    float2 wisps=d.xz/max(.105,h+.065)*float2(1.43,3.66)+wind.xz*.01;
    high=clouds(wisps+1.86*clouds(wisps*.62));
    // Directional coverage prevents the 64³ field from forming rows on the horizon.
    belt=noise(wisps*.54+high*.32);
    float footprint=smoothstep(.058,.26,h);
    float3 uvWind=wind*.0017;
    float3 solarProbe=sun*float3(.044,.086,.064);
    [loop] for(int stepIndex=0;stepIndex<22;stepIndex++)
    {
        float alt=(pos.y-bottom)/thickness;
        float profile=smoothstep(.025,.22,alt)*(1-smoothstep(.58,1,alt));
        float3 uv=(pos+wind)*float3(.00138,.0062,.00213);
        uv.xz=mul(float2x2(.941,.339,-.339,.941),uv.xz)+alt*float2(.104,.037);
        float base=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,uv,0).r;
        float detail=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,uv*3.37+uvWind,0).r;
        float finer=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,uv*12.43+detail*.15,0).r;
        float threshold=.516+.054*morning-.092*facing-.183*STORM+.155*(1-profile)+.132*(belt-.5);
        float structure=base+.31*(detail-.5)+(.064+.134*footprint)*(finer-.5);
        float density=saturate((structure-threshold)*7.5)*profile;
        if(density>.002)
        {
            float sunward=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,uv+solarProbe,0).r;
            float shade=saturate((sunward-threshold)*4.7+.49*density);
            float source=saturate(.526+.185*alt-.72*shade+1.3*(structure-sunward));
            float rim=(1-smoothstep(.025,.095,structure-threshold))*(1-.53*shade);
            source=saturate(.035+.85*source*source+rim*(.21+.24*glow));
            float opacity=1-exp(-density*min(stride,6)*.222);
            scatter+=trans*opacity*lerp(overcast,edgeLight,source);
            trans*=1-opacity;
        }
        if(trans<.022) break;
        pos+=d*stride;
    }
    return trans;
}

float3 sky(float3 d)
{
    if(d.y<0) return lerp(seaHorizon(d),MarineFog(),_BorisCoast.z);
    float h = max(0,d.y);
    float r = length(d-sun);
    float glow = exp(-3.6*r);
    float dusk=1-smoothstep(-.095,.021,sun.y);
    float3 low=lerp(float3(.39,.137,.101)+float3(.74,.156,.002)*glow,
                    float3(.194,.065,.085),dusk);
    float3 col=lerp(low,lerp(float3(.081,.077,.168),float3(.023,.043,.146),dusk),
                    smoothstep(.01,.33-.15*dusk,h));
    col=lerp(col,float3(.034,.048,.119),smoothstep(.32,1,h));
    // West-facing glass looks into the blue, anti-solar half of the sky
    // after dawn. Keep the warm belt narrow once the sun clears the ridge.
    float morning=smoothstep(.02,.195,sun.y)*smoothstep(.05,.6,-sun.z);
    float blue=lerp(DAY,1,morning);
    float3 clearWest=lerp(float3(.32,.493,.675),float3(.046,.19,.464),smoothstep(.005,.269,h));
    col=lerp(col,lerp(float3(.42,.6,.8),float3(.032,.185,.493),smoothstep(0,.82,h)),blue);
    col=lerp(col,clearWest,morning);
    float3 edgeLight=lerp(lerp(float3(.94,.294,.102)*(.66+1.38*glow),
                          float3(.25,.098,.117),dusk),float3(1.13,1.2,1.28),blue);
    float3 overcast=lerp(lerp(float3(.062,.056,.099),float3(.021,.031,.085),dusk),
                         float3(.135,.21,.342),blue);
    float3 scatter;
    float high,belt;
    float trans=cloudBank(_WorldSpaceCameraPos,d,morning,glow,overcast,edgeLight,scatter,high,belt);
    col=lerp(col,lerp(overcast,edgeLight,.4),smoothstep(.43,.74,high)*.49*smoothstep(.034,.23,h));
    float cloudCover=smoothstep(.046,.164,h);
    float haze=exp(-14*r);
    col+=float3(1,.262,.047)*(1-STORM)*(1-dusk)*(glow*.21+haze*.77);
    col=lerp(col,scatter+trans*col,cloudCover);
    // Keep the whole disc behind the passing cloud. The nearby rays
    // around its rim can hit gaps in the bank before the centre does.
    float occluded=smoothstep(.10,.78,_BorisCloudShadow);
    col*=1-.25*occluded*exp(-8*r);
    float sunDisc=1-smoothstep(.012,.014,r);
    col+=(1-STORM)*(1-dusk)*(1-.99*occluded)*lerp(1,trans,cloudCover)*
         (float3(6,2.14,.34)*sunDisc + float3(.56,.16,.01)*exp(-53*r));
    // Equatorial directions stay fixed while the local sky rotates.
    float bank=smoothstep(.04,.32,h)*(.57+.43*smoothstep(.14,.69,belt+high*.21));
    col*=lerp(1,float3(.74,.53,.43),saturate((1-blue)*(1-dusk)*.94));
    col*=1-.71*bank*STORM*STORM;
    float3 skyColor=weather(col);
    // A drifting grey veil between broken cloud and the dark rain shelf.
    float veil=smoothstep(.16,.36,STORM)*(1-smoothstep(.49,.85,STORM))*blue;
    float grey=dot(skyColor,float3(.21,.72,.07));
    skyColor=lerp(skyColor,float3(.77,.859,.975)*(.075+.465*grey),veil*.84);
    if(NIGHT>.04) skyColor+=nightLights(d,trans,h)*NIGHT*(1-STORM);
    float3 rel=(d-_BorisMoon.xyz)/.013;
    float rm=length(rel);
    float3 moonNormal=rel-sqrt(saturate(1-rm*rm))*_BorisMoon.xyz;
    float lit=smoothstep(-.05,.074,dot(moonNormal,sun));
    float disk=(1-smoothstep(.89,1.08,rm))*(.014+lit*1.32);
    float halo=exp(-rm*.153)*.086*_BorisMoon.w;
    skyColor+=float3(.78,.871,1)*(disk+halo)*trans*(1-STORM)*(.26+.74*NIGHT);
    float angle=acos(clamp(dot(-sun,d),-.9999,.9999));
    float3 bow=saturate(1-abs((angle-float3(.737,.720,.703))*52));
    float rainBand=saturate(1-abs(STORM-.51)*8)*saturate(sun.y*13)*(1-DAY);
    float3 second=saturate(1-abs((angle-float3(.872,.892,.912))*38));
    skyColor+=(bow*.112+second*.042*smoothstep(.58,.83,high))*rainBand;
    // Ice-halo rings follow the luminary and fade into thick cloud.
    float cirrus=smoothstep(.49,.72,high)*smoothstep(.68,.93,trans)*(1-STORM);
    float solarRing=1-smoothstep(.004,.026,abs(r-.382));
    float lunarRing=1-smoothstep(.007,.031,abs(length(d-_BorisMoon.xyz)-.382));
    skyColor+=float3(.146,.111,.08)*solarRing*cirrus*DAY;
    skyColor+=float3(.061,.078,.12)*lunarRing*cirrus*NIGHT*_BorisMoon.w;
    // Tie the high wall to the same bank of cloud around its crown.
    float ceiling=smoothstep(.76,.985,h)*smoothstep(-.125,.018,-d.z);
    float3 bankTint=lerp(float3(.17,.111,.16),float3(.194,.29,.42),DAY);
    bankTint=lerp(bankTint,float3(.081,.119,.165),STORM)*(1-.934*NIGHT);
    skyColor=lerp(skyColor,bankTint,ceiling*(.76+.24*high));
    float gale=smoothstep(.844,.997,STORM);
    if(gale>0 && h<.78)
        skyColor=lerp(skyColor,stormFront(d,skyColor,trans,high),gale);
    skyColor+=float3(.011,.024,.046)*NIGHT*gale*(.43+.57*high)*smoothstep(0,.11,h);
    if(_BorisAir.w>.002 && d.z>0)
        skyColor+=_BorisAir.w*float3(.59,.79,1.14)*flashOverWater(d,trans);
    float3 fog=MarineFog();
    // Two rock outcrops down the coast leave the main channel clear.
    float shelf=smoothstep(.48,.91,abs(d.x))*smoothstep(-.11,.28,d.z);
    float ridges=clouds(float2(24*d.z,9.72+sign(d.x)));
    float broad=clouds(float2(8*d.z,3.55+sign(d.x)));
    // Two long basalt shoulders and a saddle. A broken tree line
    // against the light is visible only on the landward bearings.
    float coast=d.z+.038*sign(d.x);
    float saddle=1-smoothstep(.035,.155,abs(coast-.35));
    float spine=1-smoothstep(.076,.181,abs(coast-.68));
    float woods=noise(float2(463*d.z,5))*smoothstep(.22,.53,broad);
    float relief=shelf*(.011+.047*broad+.019*ridges+.006*woods)*
                 (saddle+.78*spine);
    float3 farRock=weather(lerp(float3(.072,.052,.074),float3(.081,.163,.217),DAY));
    float wetAir=.024+.048*STORM;
    if(gale>0) wetAir+=gale*(.014+.116*(noise(d.xz*5.71+_Time.y*.027)-.5));
    skyColor=lerp(seaHorizon(d),skyColor,smoothstep(0,wetAir,h));
    skyColor=lerp(skyColor,farRock,(1-smoothstep(relief-.001,relief+.001,h))*smoothstep(.001,.006,relief)*(.84-.27*spine));
    return lerp(skyColor,fog,
        _BorisCoast.z*(1-smoothstep(.02,.45,h)*.48));
}
#endif
