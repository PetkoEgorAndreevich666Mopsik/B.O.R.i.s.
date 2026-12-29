#ifndef BORIS_MARINE_AIR_INCLUDED
#define BORIS_MARINE_AIR_INCLUDED

float4 _BorisWinter; // falling snow, settled cover, meltwater, reserved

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

float3 MarineRim(float3 ray, float3 solar)
{
    float3 horizon = lerp(float3(.179,.089,.076),float3(.12,.29,.428),_BorisSky.x);
    float path = exp(-abs(ray.x-solar.x)*8) * (1-_BorisSky.x) * (1-_BorisSky.z) * (1-_BorisSky.y);
    float3 rim=AirTint(horizon + path * float3(.583,.142,.021));
    // In continuous rain both sides of the waterline meet in the same
    // slate-grey haze. The storm shelf is darker than a passing shower.
    float storm=_BorisSky.z;
    float3 wet=lerp(float3(.095,.132,.169),float3(.044,.075,.124),smoothstep(.86,1,storm));
    wet*=lerp(.61,1,_BorisSky.x)*(1-.937*_BorisSky.y);
    rim=lerp(rim,wet,smoothstep(.58,.875,storm)*.88);
    return lerp(rim,SnowHaze(),smoothstep(.015,.89,_BorisWinter.x));
}

float3 MarineFog()
{
    return lerp(float3(.46,.43,.49),float3(.47,.56,.62),_BorisSky.x)*(1-.914*_BorisSky.y);
}

// A single sea-level fog bank for water, walls, vessels and harbour works.
// Start in front of the player so the near rail keeps its contact contrast.
// Low mist thins toward the lantern and upper factory panels.
float MarineTransmission(float eyeDistance, float worldHeight, float density)
{
    float column = lerp(1.07,.78,smoothstep(1,18,worldHeight));
    return exp(-max(eyeDistance-3.5,0)*(.023*density+.00154*_BorisWinter.x)*column);
}
#endif
