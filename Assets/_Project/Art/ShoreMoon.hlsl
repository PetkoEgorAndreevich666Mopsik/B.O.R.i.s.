#ifndef BORIS_SHORE_MOON_INCLUDED
#define BORIS_SHORE_MOON_INCLUDED

// CoastShade covers four quadrants of the lunar disc. Bilinear filtering
// at the centre averages them identically on the sea and the solid shore.
TEXTURE2D(_BorisLunarTransmission); SAMPLER(sampler_BorisLunarTransmission);

float MoonThroughCloud()
{
    return SAMPLE_TEXTURE2D_LOD(_BorisLunarTransmission,sampler_BorisLunarTransmission,float2(.5,.5),0).r;
}

float3 ShoreMoonlight()
{
    // The factory fills the landward hemisphere. When the Moon passes
    // behind it the open sky is still visible but the rail is in shadow.
    float horizon=smoothstep(.005,.149,_BorisMoon.y)*smoothstep(.015,.21,_BorisMoon.z);
    float clear=(1-smoothstep(.04,.85,_BorisSky.z))*(1-smoothstep(.015,.76,_BorisCoast.z));
    float beam=horizon*_BorisSky.y*_BorisMoon.w*clear*(1-_BorisWinter.x);
    [branch] if(beam<=0) return 0;
    return float3(.54,.737,1)*beam*MoonThroughCloud();
}

#endif
