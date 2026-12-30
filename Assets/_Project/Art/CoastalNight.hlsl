#ifndef BORIS_COASTAL_NIGHT_INCLUDED
#define BORIS_COASTAL_NIGHT_INCLUDED

static const float3 NorthPole=float3(.6022,.7880,.1280);
static const float LunarRadius=.013;

// Angular footprint at the optical axis. Unlike derivatives this works
// inside the narrow disc branch and on every triangle of the sky shell.
float SkyPixel()
{
    return 2/max(1,abs(UNITY_MATRIX_P._m11)*_ScreenParams.y);
}

float StarImage(float r2,float power)
{
    float pixel=SkyPixel();
    float variance=.45*pixel*pixel+.00000038*(.65+power);
    float core=exp2(-r2/variance);
    float halo=.035*power*exp2(-r2/(6*variance));
    return (core+halo)*power*min(1.22,.00000128/variance);
}

// Sample jittered points on a shell in equatorial space. Keeping their
// centres inside each cell avoids a longitude seam or a whirl at the poles.
float3 StarField(float3 eq,float density,float veil,float h)
{
    float3 p=eq*density;
    float3 cell=floor(p);
    float2 key=cell.xy+cell.z*float2(.713,2.379);
    float pick=hash(key);
    float3 offset=float3(hash(key+3.23),hash(key-1.87),hash(key+6.14));
    float3 delta=frac(p)-(.18+.64*offset);
    float size=max(.00077,.74*SkyPixel());
    float r2=dot(delta,delta);
    float intensity=exp2(-r2/(size*size*density*density))*(1-smoothstep(.016,.032,r2));
    float seed=hash(key+15.61);
    float tremor=1+.105*sin(_Time.y*(2.6+1.7*pick)+seed*89)*(1-smoothstep(.04,.52,h));
    float energy=lerp(.044,.51,seed*seed*seed*seed);
    float3 tint=lerp(float3(.59,.746,1),float3(1,.831,.661),smoothstep(.68,1,pick));
    return tint*intensity*energy*tremor*smoothstep(veil-.009,veil+.009,pick)*min(1.16,.00000075/(size*size));
}

// Galactic longitude is a unit circle. Sample its two projections rather
// than a flat longitude texture so the dust never has a meridian seam.
// x is unresolved starlight, y is the density of the resolved knots.
float2 GalacticLight(float3 eq)
{
    float lat=dot(eq,float3(-.867666,-.198076,.455984));
    [branch] if(abs(lat)>.36) return 0;
    float2 arc=float2(dot(eq,float3(-.054876,-.873437,-.483835)),
                      dot(eq,float3(.494109,-.444830,.746982)));
    float2 q=arc*8+float2(3.11,-4.71);
    float warp=noise(q);
    float b=lat+.067*(warp-.5);
    float knots=noise(q*2.69+float2(13,-19)*b);
    float2 dust=q*5.4+float2(-32,54)*b+1.63*knots;
    float curl=noise(dust);
    float flecks=noise(dust*2.37+1.45*curl);
    float mist=.44*warp+.28*knots+.18*curl+.10*flecks;
    float rift=b+.035*(knots-.5)+.016*(curl-.5);
    float split=rift-.061+.038*warp;
    float lanes=exp2(-2050*rift*rift)+.55*exp2(-5200*split*split)*knots;
    float dustCover=1-saturate(lanes*(.52+.52*curl));
    float envelope=exp2(-47*b*b)*(1-smoothstep(.23,.36,abs(lat)));
    float main=exp2(-164*b*b);
    float clumps=smoothstep(.29,.77,mist);
    float arm=.61+.39*smoothstep(-.85,.75,arc.y+.46*arc.x);
    return float2(envelope*(.22+.40*mist)+main*(.14+.86*clumps),
                  envelope*(.18+.82*clumps))*dustCover*arm;
}

float HighVeil(float h,float high)
{
    return smoothstep(.46,.77,high)*smoothstep(.023,.20,h);
}

float NightTransmission(float h,float trans,float high)
{
    return lerp(1,trans,smoothstep(.046,.164,h))*(1-.42*HighVeil(h,high));
}

float3 TwilightClouds(float3 d,float trans,float high,float3 scatter,float3 base,float3 edge,float dawn)
{
    float night=NightDepth(sun);
    float amber=smoothstep(-.7,.6,dot(d.xz,sun.xz));
    float3 air=TwilightSky(d,sun);
    float3 cloudLow=lerp(float3(.006,.026,.079),float3(.023,.031,.106),amber);
    float3 cloudSun=lerp(float3(.075,.10,.179),float3(.192,.088,.148),amber);
    [branch] if(dawn>0)
    {
        float rise=smoothstep(-.085,.18,sun.y);
        air=lerp(air,FirstLight(d.y,sun.y),dawn);
        cloudLow=lerp(cloudLow,lerp(float3(.008,.024,.082),float3(.167,.237,.369),rise),dawn);
        float3 edgeTint=lerp(float3(.089,.116,.189),float3(.896,.956,1.046),rise);
        float blush=exp2(-387*(sun.y-.004)*(sun.y-.004));
        cloudSun=lerp(cloudSun,edgeTint+float3(.156,.026,.004)*blush,dawn);
    }
    // Recover illumination from the integrated in-scattering. This leaves the
    // silhouette and self-shadow in exactly the same place as the daylight bank.
    float light=saturate((scatter.r/max(.001,1-trans)-base.r)/max(.001,edge.r-base.r));
    float silver=exp2(-6*length(d-_BorisMoon.xyz))*_BorisMoon.w*smoothstep(0,.09,_BorisMoon.y);
    float3 nightCloud=float3(.00064,.0017,.0041)+float3(.0025,.0044,.009)*light;
    nightCloud+=float3(.023,.037,.064)*silver*(.1+.9*light);
    float3 bank=lerp(lerp(cloudLow,cloudSun,light),nightCloud,night);
    float3 cirrus=lerp(lerp(air,cloudSun,.36),nightCloud+float3(.002,.004,.007),night);
    air=lerp(air,cirrus,.51*HighVeil(d.y,high));
    return lerp(air,bank,(1-trans)*smoothstep(.046,.164,d.y));
}

float Mare(float2 uv,float2 centre,float2 radii)
{
    float2 q=(uv-centre)/radii;
    return 1-smoothstep(.51,1.21,dot(q,q));
}

// A painted near side in a frame tied to celestial north. Foreshorten the
// outer basins towards the limb. Small relief fades before it can shimmer.
float LunarAlbedo(float2 uv,float footprint)
{
    float grain=clouds(uv*7.3+15);
    float2 q=uv+float2(grain-.5,noise(uv*8)-.5)*.16;
    float ocean=Mare(q,float2(-.57,.11),float2(.265,.466))
               +Mare(q,float2(-.286,.418),float2(.332,.28))
               +Mare(q,float2(-.245,-.316),float2(.239,.207));
    float seas=Mare(q,float2(.206,.377),float2(.21,.201))
              +Mare(q,float2(.429,.12),float2(.263,.175))
              +Mare(q,float2(.71,.286),float2(.096,.132))
              +Mare(q,float2(.64,-.10),float2(.131,.152));
    float2 crater=uv-float2(-.13,-.696);
    float radius=length(crater*float2(1,1.38));
    float ejecta=exp2(-10*radius)*(.47+noise(crater/max(radius,.01)*9));
    float relief=(noise(uv*38)-.5)*(1-smoothstep(.009,.038,footprint));
    return clamp(.81+.41*(grain-.5)+.13*relief-.49*saturate(ocean+seas)+.31*ejecta,.25,1.09);
}

float3 LunarLight(float3 background,float3 d,float transmission)
{
    float3 axis=_BorisMoon.xyz;
    float phase=_BorisMoon.w;
    float visibility=(1-STORM)*smoothstep(-LunarRadius,.016,axis.y)*smoothstep(.001,.018,phase);
    [branch] if(visibility<=0) return background;
    float3 rel=(d-axis)/LunarRadius;
    float r=length(rel);
    float angle=LunarRadius*r;
    float3 tint=lerp(float3(1,.641,.413),float3(.922,.95,1),smoothstep(.008,.178,axis.y));
    float halo=.057*exp2(-.89*r)+.023*exp2(-13*angle)+.0032*exp2(-4*angle);
    float scatter=transmission+.27*(1-transmission)*transmission;
    background+=float3(.62,.76,1)*halo*phase*visibility*scatter*(.08+.92*NIGHT);
    [branch] if(r>1.35) return background;
    float pixel=min(.34,SkyPixel()/LunarRadius);
    float3 tangent=rel-axis*dot(rel,axis);
    float mu=sqrt(saturate(1-dot(tangent,tangent)));
    float incidence=dot(tangent-axis*mu,sun);
    float shade=smoothstep(-pixel,.034+pixel,incidence)*(.61+.39*sqrt(saturate(incidence)));
    float3 right=normalize(cross(NorthPole,axis));
    float2 uv=float2(dot(tangent,right),dot(tangent,cross(axis,right)));
    float albedo=LunarAlbedo(uv,pixel)*(.78+.22*mu);
    float3 earthshine=float3(.008,.014,.025)*(1-phase)*NIGHT;
    float3 disc=albedo*(earthshine+tint*shade*(.35+.77*NIGHT));
    float cover=(1-smoothstep(1-.67*pixel,1+.67*pixel,r))*visibility*transmission;
    return background*(1-cover*.92*NIGHT)+disc*cover;
}

#endif
