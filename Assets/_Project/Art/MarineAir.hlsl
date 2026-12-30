#ifndef BORIS_MARINE_AIR_INCLUDED
#define BORIS_MARINE_AIR_INCLUDED

float4 _BorisWinter; // falling snow, settled cover, meltwater, reserved
float4 _BorisFront; // swell bias, residual rain bank, leading wind, opening behind rain

// The eastern edge of the opening crosses the right-hand channel last.
// Share its angular footprint between the wet horizon and the rough mirror.
float ChannelRain(float3 ray)
{
    float edge=lerp(-.32,.19,_BorisFront.w);
    float sector=smoothstep(edge-.32,edge+.29,ray.x)*smoothstep(-.1,.54,ray.z);
    return sector*_BorisFront.w;
}

float3 SnowHaze()
{
    float3 pearl=lerp(float3(.173,.151,.181),float3(.219,.256,.323),_BorisSky.x);
    return pearl*lerp(float3(1,1,1),float3(.046,.079,.154),_BorisSky.y);
}

// Use the same linear radiance on the sky dome, sea mesh and shop window.
// Fading daylight loses its red component once the sun is below the water.
float3 AirTint(float3 color)
{
    float3 stormy = dot(color, float3(.25,.55,.2)) * float3(.236,.346,.502);
    color = lerp(color, stormy, _BorisSky.z * .95);
    return lerp(color, color * float3(.017,.05,.115) + float3(.003,.006,.014), _BorisSky.y);
}

// Western light reaches the humid horizon before the sunset palette
// takes over. Sky, water and glass must meet at the same colour.
float AfternoonWarmth(float3 solar)
{
    return smoothstep(.21,.68,solar.z)*(1-smoothstep(.315,.595,solar.y));
}

float MaritimeDaylight(float3 solar)
{
    return smoothstep(.105,.218,solar.y)*(1-smoothstep(.20,.36,_BorisSky.z));
}

// Solar depression, not the clock, drives both sides of the waterline.
// The opening faces west. Before sunrise we see the Earth's shadow and a
// sliver of rose above it, in the evening we look into the last warm light.
float TwilightWeight(float3 solar)
{
    float fair=1-smoothstep(.09,.55,max(_BorisSky.z,_BorisWinter.x));
    return _BorisSky.w*fair*(1-smoothstep(-.056,.012,solar.y));
}

float NightDepth(float3 solar)
{
    return smoothstep(.088,.222,-solar.y);
}

// Dawn lights the back of the factory. Carry the cool anti-solar gradient
// past sunrise until the daytime maritime field has taken over.
float DawnWeight(float3 solar)
{
    float fair=_BorisSky.w*(1-smoothstep(.09,.55,max(_BorisSky.z,_BorisWinter.x)));
    return fair*smoothstep(.14,.62,-solar.z)*smoothstep(-.098,-.056,solar.y)
        *(1-smoothstep(.112,.222,solar.y));
}

float3 FirstLight(float h,float solarHeight)
{
    float rise=smoothstep(-.089,.172,solarHeight);
    float3 top=lerp(float3(.002,.028,.117),float3(.054,.205,.487),rise);
    float3 low=lerp(float3(.03,.057,.154),float3(.325,.458,.644),rise);
    float3 sky=lerp(top,low,exp2(-max(h,0)*lerp(10,5,rise)));
    // The upper rim of the Earth's shadow descends towards the waterline.
    float rim=h-lerp(.036,.013,smoothstep(-.089,.018,solarHeight));
    float pink=exp2(-lerp(1920,353,rise)*rim*rim)*(1-smoothstep(.018,.144,solarHeight));
    return sky+float3(.081,.017,.013)*pink;
}

float3 TwilightSky(float3 ray,float3 solar)
{
    float h=max(0,ray.y);
    float night=NightDepth(solar);
    float west=smoothstep(-.63,.54,dot(ray.xz,solar.xz));
    float afterglow=exp2(-9.5*dot(ray.xz-solar.xz,ray.xz-solar.xz));
    float3 top=lerp(float3(.0016,.026,.106),float3(.016,.037,.181),west);
    float3 low=lerp(float3(.026,.056,.152),float3(.063,.048,.136),west);
    float3 blue=lerp(top,low,exp2(-10*h));
    float belt=h-.036;
    blue+=float3(.065,.014,.003)*exp2(-2350*belt*belt)*(1-west);
    // The last light is confined to the solar azimuth. The humid layer at
    // the waterline already broadens its reflection across the chop.
    float arc=afterglow*exp2(-3560*h*h);
    blue=lerp(blue,float3(.406,.106,.105),arc);
    blue*=1+.34*smoothstep(-.112,-.029,solar.y);
    float3 deep=lerp(float3(.00019,.00068,.0034),float3(.0038,.011,.034),exp2(-13*h));
    return lerp(blue,deep,night);
}

float3 MarineRim(float3 ray, float3 solar)
{
    float3 horizon = lerp(float3(.179,.089,.076),float3(.12,.29,.428),_BorisSky.x);
    float west=AfternoonWarmth(solar)*MaritimeDaylight(solar)*(1-smoothstep(.02,.54,_BorisWinter.x));
    horizon=lerp(horizon,float3(.265,.283,.313),west*smoothstep(-.06,.44,ray.z));
    float path = exp(-abs(ray.x-solar.x)*8) * (1-_BorisSky.x) * (1-_BorisSky.z) * (1-_BorisSky.y);
    path*=smoothstep(-.05,.19,dot(ray.xz,solar.xz));
    float3 rim=AirTint(horizon + path * float3(.583,.142,.021));
    float twilight=TwilightWeight(solar);
    [branch] if(twilight>0)
        rim=lerp(rim,TwilightSky(float3(ray.x,0,ray.z),solar),twilight);
    float dawn=DawnWeight(solar);
    [branch] if(dawn>0) rim=lerp(rim,FirstLight(0,solar.y),dawn);
    // In continuous rain both sides of the waterline meet in the same
    // slate-grey haze. The storm shelf is darker than a passing shower.
    float storm=_BorisSky.z;
    float3 wet=lerp(float3(.095,.132,.169),float3(.044,.075,.124),smoothstep(.86,1,storm));
    wet*=lerp(.61,1,_BorisSky.x)*(1-.937*_BorisSky.y);
    rim=lerp(rim,wet,smoothstep(.58,.875,storm)*.88);
    rim=lerp(rim,wet*float3(.74,.77,.85),.88*ChannelRain(ray));
    return lerp(rim,SnowHaze(),smoothstep(.015,.89,_BorisWinter.x));
}

// The low stratus advects across the channel in world metres. Interpolate
// stationary cells, never the time seed, so a pause freezes the whole front.
float DriftCell(float2 p)
{
    float2 cell=floor(p), t=frac(p);
    t=t*t*(3-2*t);
    float4 n=frac(dot(cell,float2(.1031,.11369))+float4(0,.1031,.11369,.21679));
    n*=n+19.19;
    n=frac(n*(n+n));
    return lerp(lerp(n.x,n.y,t.x),lerp(n.z,n.w,t.x),t.y);
}

float2 StraitFlow(float2 xz)
{
    float2 p=xz+float2(-1.56,.41)*_Time.y;
    return float2(p.x-.32*p.y,p.y+.32*p.x);
}

// Wind stretches the lowest stratus along the channel. A broad curl
// lifts its ragged edge, with clearer pockets between the strands.
float LowMist(float3 p)
{
    float height=smoothstep(-1.33,-.58,p.y)*(1-smoothstep(1.25,3.4,p.y));
    [branch] if(height<=0) return 0;
    float2 w=StraitFlow(p.xz);
    float curl=DriftCell(w*float2(.044,.027)+float2(4.87,7.22));
    float2 q=float2(.059*w.x+.015*w.y,.019*w.y+.79*p.y+.67*curl);
    float core=DriftCell(q+float2(9.17,5.55));
    float fringe=DriftCell(q*float2(2.91,1.81)+float2(.76*curl,11+.32*core));
    return height*(smoothstep(.42,.80,.66*core+.34*fringe)-.20);
}

float LowMistContrast(float fog)
{
    return smoothstep(.12,.54,fog)*(1-.48*smoothstep(.82,1,fog))*(1-.68*_BorisSky.y);
}

// Saturated air at the waterline is darker than the luminous cloud above.
// Sample the same stretch of air for the sea, sky and silhouettes. In
// particular, a completely obscured object must leave no coloured cutout.
float3 MarineFog(float3 ray)
{
    float3 p=_WorldSpaceCameraPos+ray*57;
    float2 wind=StraitFlow(p.xz);
    float2 uv=wind*float2(.032,.018)+float2(.006,.133)*p.y;
    float rolls=DriftCell(uv);
    float wisps=DriftCell(uv*float2(2.56,3.4)+float2(9.4,rolls+.015*_Time.y));
    float high=smoothstep(.005,.32,ray.y+.092*(rolls-.5));
    float value=1+.45*high+(.32*(rolls-.5)+.127*(wisps-.5))*
                (.43+.57*smoothstep(-.08,.084,ray.y));
    float3 light=lerp(float3(.211,.176,.202),float3(.205,.269,.357),_BorisSky.x);
    return value*lerp(light,float3(.010,.019,.038),_BorisSky.y);
}

float3 MarineVeil(float3 ray,float3 clear)
{
    float f=_BorisCoast.z;
    [branch] if(f<=0) return clear;
    float overhead=smoothstep(.045,.54,ray.y);
    float3 air=MarineFog(ray);
    // Light scattered in the far bank crosses both sides of the horizon.
    [branch] if(f>.12)
        air*=1+.205*LowMistContrast(f)*LowMist(_WorldSpaceCameraPos+ray*57);
    return lerp(clear,air,f*(1.56-.56*f)*(1-.43*overhead));
}

// Optical depth through the shallow, rolling bank. A representative
// sample in the dense part of the path avoids a per-pixel ray march.
// Past the outer harbour, the remaining path is in the background haze.
float BankDepth(float3 origin,float3 target,float dist)
{
    float f=_BorisCoast.z;
    float travel=max(0,dist-3.5);
    [branch] if(f<=0 || travel<=0) return 0;
    float3 p=lerp(origin,target,min(.67,57/max(1,dist)));
    float2 wind=StraitFlow(p.xz);
    float bank=DriftCell(wind*float2(.042,.027)+2.67);
    float strand=DriftCell(wind*float2(.099,.078)+float2(8.17,.109*p.y+bank));
    float mass=smoothstep(.18,.83,bank*.76+strand*.24);
    float cap=2.4+5.4*mass+1.5*(strand-.5);
    float base=1-smoothstep(cap-2.3,cap+3.9,p.y);
    float column=.014+.005*mass+(.016+.023*mass)*base;
    float path=travel*lerp(.29,1,smoothstep(3.5,61,dist));
    float depth=f*(.64+.36*f)*(min(path,95)*column+max(0,path-95)*.023);
    // Closer wisps affect transmission along the actual sight line.
    // Leave the inlet untouched, including the short paths in reflections.
    [branch] if(f>.12 && dist>24)
    {
        float3 samplePos=lerp(origin,target,min(.94,27/dist));
        depth+=.43*LowMistContrast(f)*smoothstep(24,40,dist)*LowMist(samplePos);
    }
    return depth;
}

float MarineTransmission(float dist,float3 target)
{
    float column=lerp(1.07,.78,smoothstep(1,18,target.y));
    float snow=max(dist-3.5,0)*.00154*_BorisWinter.x*column;
    return exp(-snow-BankDepth(_WorldSpaceCameraPos,target,dist));
}
#endif
