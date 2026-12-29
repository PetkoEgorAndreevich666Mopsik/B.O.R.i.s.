#ifndef BORIS_COASTAL_SKY_INCLUDED
#define BORIS_COASTAL_SKY_INCLUDED
// Same view ray, sidereal clock and volume for the sky shell and upper works.
float _BorisCloudShadow;
#ifndef BORIS_RAIN_GLOBALS_INCLUDED
#define BORIS_RAIN_GLOBALS_INCLUDED
float4 _BorisRain;   // local rain, gale, crosswind, lingering moisture
float4 _BorisSquall; // strike X/Z, seed, offshore rain, veil
#endif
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

// A faster, lower bank in front of the rain. Take an oblique slice of
// the existing density volume and probe towards the light for self-shadow.
// Its leading edge and its eroded upper edge move together in the gusts.
float3 squallShelf(float3 beyond,float azimuth,float h,float drift,float silver,float shaft)
{
    float2 plane=float2(azimuth-1.72*drift,h);
    float3 uv=float3(plane*float2(.86,1.32),.12*plane.x+drift*.097);
    float roll=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,uv,0).r;
    float3 eddy=uv*2.64+float3(.14,-.54,.23)*roll;
    float lobe=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,eddy,0).r;
    float fringe=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,eddy*3.34+.21*lobe,0).r;
    float lit=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,eddy+float3(-.032,.067,.04),0).r;
    float cavities=.094*(lobe-.5)+.043*(fringe-.5);
    float base=.116-.186*(roll-.5)-cavities+.021*sin(2.71*plane.x-.8);
    float depth=.143+.47*(roll-.5)+2.43*cavities-.078*silver;
    float lower=h-base;
    float upper=depth-lower;
    float opacity=smoothstep(-.022,.036,lower)*smoothstep(-.039,.051,upper);
    float transmitted=saturate(.49+1.64*(lobe-lit)-.82*(roll-.5)+.57*(fringe-.5));
    float3 body=lerp(float3(.003,.008,.021),float3(.027,.061,.11),transmitted*transmitted);
    // Cool light grazes the upper curls. At the base, sea spray softens
    // their silhouette gradually and narrows to a few wind-torn fingers.
    float lip=exp(-abs(upper-.013)*29)*(.21+.79*transmitted);
    body+=float3(.068,.128,.206)*lip*(.21+silver);
    body+=float3(.014,.025,.043)*(1-smoothstep(-.019,.059,lower))*(1-.62*shaft);
    float gap=exp(-abs(lower+.039)*25)*(1-shaft);
    beyond+=float3(.035,.059,.099)*(gap+.29*silver);
    return lerp(beyond,body,.93*opacity);
}

// The shelf is seen almost edge on. Sample it in azimuth and elevation
// below the volumetric ceiling, so lobe shapes survive at the horizon.
float3 stormFront(float3 d,float3 background,float trans,float high,float gale,float landfall)
{
    float h=d.y;
    float azimuth=atan2(d.x,d.z);
    float drift=_Time.y*.0061;
    float2 q=float2(azimuth-drift,h);
    float2 baseUV=q*float2(3.36,6.84);
    baseUV.y+=.21*sin(azimuth*3.4+drift*2.9)+.14*sin(h*8-azimuth*2.9);
    float fold=clouds(baseUV+float2(7.36,2.31));
    float2 curl=baseUV*2.42+float2(.31,-.94)*fold;
    float detail=clouds(curl+float2(-.72*drift,5.46));
    float turbulence=.56*fold+.44*detail;
    float profile=.127+.19*(fold-.5)+.087*(detail-.5);
    float underside=smoothstep(profile-.066,profile+.042,h);
    float3 deep=lerp(float3(.042,.057,.083),float3(.006,.014,.032),gale);
    float3 belly=lerp(float3(.149,.191,.245),float3(.045,.087,.151),gale);
    float shade=saturate(.265+.81*(detail-.5)+.96*(fold-.5)+.25*(high-.5)+.075*trans);
    float3 cloud=lerp(deep,belly,shade);
    // A silver lining rims the ragged break in the high bank. Scatter the
    // light through the layers instead of cutting white holes in the shelf.
    float2 opening=(float2(azimuth,h)-float2(-.31,.31))*float2(2.5,5.2);
    opening.y+=gale*(.16+.29*(fold-.5));
    float silver=exp(-dot(opening,opening));
    float thin=turbulence+.09*(high-.5)+.18*silver;
    float aperture=smoothstep(.568,.826,thin);
    float seam=exp(-abs(thin-.647)*34)*smoothstep(.32,.68,detail);
    cloud+=lerp(float3(.036,.049,.064),float3(.081,.152,.278),gale)
          *(aperture+.23*seam)*(.32+.81*silver+.18*trans);
    cloud*=.77+.41*high+.09*underside;
    // Below the shelf, precipitation fans out into long, wind-sheared
    // shafts. Faster filaments stay coherent inside the slower front.
    float slant=q.x+h*(.17+.25*gale);
    float apron=clouds(float2(slant*3.64,2.28+h*2.4));
    float strand=slant+.023*(fold-.5)+.072*h*(detail-.5);
    float threads=noise(float2(strand*158,h*10+_Time.y*.39));
    float sheets=noise(float2(strand*35,h*4+_Time.y*.099));
    float streak=.078*(threads-.5)+.16*(sheets-.5);
    float shaft=smoothstep(.29,.74,apron+streak+.12*(_BorisSquall.w-.5));
    float3 mist=lerp(float3(.145,.183,.22),float3(.071,.121,.18),gale);
    float3 rain=lerp(float3(.073,.097,.124),float3(.023,.045,.079),gale);
    float3 scattered=lerp(mist,rain,.25+.61*shaft);
    float curtain=1-smoothstep(profile-.069,profile+.055,h+.065*streak);
    float3 front=lerp(cloud,scattered,curtain*(.63+.27*shaft));
    front*=1-.17*smoothstep(.4,.94,fold)*(1-underside);
    front=lerp(front,background*.66,.12*underside);
    [branch] if(gale>.001 && h<.55)
    {
        float3 nearer=squallShelf(front,azimuth,h,drift,silver,shaft);
        front=lerp(front,nearer,gale*(1-smoothstep(.37,.55,h)));
    }
    front*=lerp(.56,1,DAY)*(1-.919*NIGHT);

    // Once the rain has passed, keep a retreating shelf above the right
    // channel. The dry gap starts low over the water and follows the sun.
    float bank=h-.134+.156*clamp(azimuth,-1,1)+.157*(turbulence-.5)+.04*(high-.5);
    float boundary=smoothstep(-.055,.062,bank);
    float fringe=exp(-abs(bank)*22);
    float clearSun=smoothstep(-.09,.065,sun.y)*(1-smoothstep(.08,.4,sun.y));
    float sunset=clearSun*saturate(1.28-dot(d-sun,d-sun))*(1-landfall);
    float rimLight=fringe*(.43+.67*detail)+.12*trans;
    front=lerp(front,float3(.046,.048,.066)+.34*cloud,.46*sunset);
    front+=float3(.24,.087,.038)*sunset*rimLight;
    front=lerp(front,scattered*(.73+.17*detail),.51*sunset*curtain*shaft);
    float receding=lerp(boundary,.93,curtain*shaft*smoothstep(.18,.6,azimuth));
    float weight=lerp(receding,1,landfall)*(1-smoothstep(.39,.76,h));
    return lerp(background,front,weight);
}

// All segments of a flash share the seed of their parent stroke. The
// afterglow can decay without redrawing the path between return strokes.
float course(float t,float id)
{
    float2 uv=float2(t,id);
    return .035*(noise(uv*float2(5,1))-.5)
          +.014*(noise(uv*float2(17,1)+13)-.5)
          +.005*(noise(uv*float2(48,1)+21)-.5);
}
float flashOverWater(float3 d,float trans)
{
    float id=frac(_BorisSquall.y*.1031)*127+9;
    float2 p=float2(d.x/max(.05,d.z)-_BorisSquall.x,d.y);
    float2 halo=(p-float2(0,.146))*float2(4.15,7.45);
    float scatter=exp(-dot(halo,halo))*(.038+.146*(1-trans));
    [branch] if(abs(p.x)>.114 || p.y>.176) return scatter;
    float t=saturate((.167-p.y)/.165);
    float dx=p.x-course(t,id)+.031*t;
    float fork1=p.x-course(.29,id)+.031*t-.133*(t-.29)-.43*(course(t,id+4)-course(.29,id+4));
    float fork2=p.x-course(.58,id)+.031*t+.123*(t-.58)-.38*(course(t,id+7)-course(.58,id+7));
    float width=max(.00059,.84/_ScreenParams.y);
    float core=exp(-abs(dx)/width);
    float branches=exp(-abs(fork1)*1.43/width)*step(.29,t)*(1-smoothstep(.45,.68,t))
                  +exp(-abs(fork2)*1.67/width)*step(.58,t)*(1-smoothstep(.68,.94,t));
    float falloff=smoothstep(0,.21,t)*(1-smoothstep(.87,1,t));
    return scatter+falloff*(.24*exp(-abs(dx)*156)+2.1*core+.75*branches);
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
    skyColor+=(bow*.112+second*.042*smoothstep(.58,.83,high))*rainBand*(1-_BorisWinter.x);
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
    float gale=_BorisRain.y;
    float rainStrength=max(_BorisRain.x,_BorisSquall.z);
    float arrival=smoothstep(.035,.51,rainStrength);
    float remnants=.94*smoothstep(.04,.84,_BorisRain.w);
    float shelfCover=max(arrival,remnants);
    [branch] if(shelfCover>.001 && h<.76)
    {
        float landfall=smoothstep(.11,.7,rainStrength);
        float3 squall=stormFront(d,skyColor,trans,high,gale,landfall);
        skyColor=lerp(skyColor,squall,shelfCover);
    }
    skyColor+=float3(.008,.015,.029)*NIGHT*gale*(.43+.57*high)*smoothstep(0,.11,h);
    [branch] if(_BorisAir.w>.002 && d.z>0)
        skyColor+=_BorisAir.w*float3(.59,.79,1.14)*flashOverWater(d,trans);
    // A winter veil behind the falling flakes. Carry existing cloud motion
    // into the underside of the bank and lose chroma towards the waterline.
    float flurry=smoothstep(0,.94,_BorisWinter.x);
    [branch] if(flurry>.001)
    {
        float mass=saturate(.6*(1-trans)+.24*high+.16*belt);
        float streak=clouds(d.xz*float2(6,9)+d.yy*4+float2(_Time.y*.009,-_Time.y*.005));
        float3 grey=SnowHaze()*(1.18-.68*mass+.37*(streak-.52)-.15*smoothstep(.09,.74,h));
        float lightness=dot(skyColor,float3(.26,.57,.17));
        float3 winterSky=grey*.84+min(grey*1.8,lightness)*.16;
        skyColor=lerp(skyColor,winterSky,flurry);
    }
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
    float wetAir=.024+.048*STORM+.117*flurry;
    skyColor=lerp(skyColor,seaHorizon(d),.39*arrival*(1-smoothstep(.003,.084,h)));
    if(gale>0) wetAir+=gale*(-.003+.057*(noise(d.xz*5.71+_Time.y*.027)-.5));
    skyColor=lerp(seaHorizon(d),skyColor,smoothstep(0,wetAir,h));
    skyColor=lerp(skyColor,farRock,(1-smoothstep(relief-.001,relief+.001,h))*smoothstep(.001,.006,relief)*(.84-.27*spine)*(1-.83*flurry));
    return lerp(skyColor,fog,
        _BorisCoast.z*(1-smoothstep(.02,.45,h)*.48));
}
#endif
