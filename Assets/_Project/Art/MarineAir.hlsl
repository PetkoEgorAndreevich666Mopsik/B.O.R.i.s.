#ifndef BORIS_MARINE_AIR_INCLUDED
#define BORIS_MARINE_AIR_INCLUDED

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
    return AirTint(horizon + path * float3(.583,.142,.021));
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
    return exp(-max(eyeDistance-3.5,0)*.023*density*column);
}
#endif
