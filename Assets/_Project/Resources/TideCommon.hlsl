#ifndef BORIS_TIDE_INCLUDED
#define BORIS_TIDE_INCLUDED

TEXTURE2D(_TideTile);
SAMPLER(sampler_TideTile);
float4 _BorisSky;   // daylight, night, storm, valid
float4 _BorisSun;
float4 _BorisMoon;
float4 _BorisCoast; // lunar days, lantern facing us, fog, local hour
float4 _BorisAir;   // residual wetness, snow, sidereal angle, lightning

// TideNotch also compiles the wave functions outside any camera pass.
#if !defined(SHADER_STAGE_COMPUTE)
#include "../Art/MarineAir.hlsl"

float3 SeaHaze(float3 ray)
{
    return MarineVeil(ray,MarineRim(ray,_BorisSun.xyz));
}
#else
float4 _BorisFront;
#endif

float4 Tile(float2 uv)
{
    return SAMPLE_TEXTURE2D(_TideTile,sampler_TideTile,uv);
}

// A low pocket behind the fractured slab. The west rim is open at one
// notch (2.24, 10.38). Retained water rests above the open-sea low tide.
float Shelter(float2 p)
{
    float2 d = abs(p - float2(1.1,9.38));
    float cut = (1-smoothstep(.12,.5,abs(p.x-2.24))) * smoothstep(9.74,10.31,p.y);
    return (1-smoothstep(1.62,2.36,d.x)) * (1-smoothstep(.69,1.24,d.y)) * (1-cut);
}

float BasinHeight(float2 p)
{
    float held = max(-1.125, _WaterLevel - .032);
    return lerp(_WaterLevel, held, Shelter(p));
}

#include "SeaWaves.hlsl"

float Swell(float2 p,float t,out float2 slope)
{
    WaveField sampleField=Ocean(p,t,_WakeTime+(t-_Time.y));
    slope=sampleField.slope;
    return sampleField.height;
}

float Spill(float t)
{
    float2 unused;
    float level = _WaterLevel + Swell(float2(2.24,10.38), t, unused);
    // Only the portion crossing the surveyed sill drives a bore. Once the
    // inlet is drowned the head difference vanishes and both sides move together.
    return smoothstep(-.948,-.867,level) * (1-smoothstep(-.927,-.788,_WaterLevel));
}

#endif
