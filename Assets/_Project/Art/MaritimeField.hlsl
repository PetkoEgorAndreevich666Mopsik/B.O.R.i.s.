#ifndef BORIS_MARITIME_FIELD_INCLUDED
#define BORIS_MARITIME_FIELD_INCLUDED

TEXTURE3D(_BorisCumulus); SAMPLER(sampler_BorisCumulus);
static const float BankBase = 126;

float MaritimeFair()
{
    float fair=MaritimeDaylight(_BorisSun.xyz);
    return _BorisCumulusScale.w*fair*(1-smoothstep(.02,.54,max(_BorisCoast.z,_BorisWinter.x)));
}

// Use the same moving volume for view rays, sun rays and wave reflections.
// The water samples only the larger forms, as small curls blur in the chop.
struct BankFrame
{
    float wind, dawn, warmth, thinning;
    float3 stretch, offset;
};

BankFrame MaritimeFrame()
{
    BankFrame f;
    f.wind=smoothstep(.02,.24,_BorisSky.z);
    f.dawn=smoothstep(.02,.195,_BorisSun.y)*smoothstep(.05,.6,-_BorisSun.z)
        *(1-smoothstep(.24,.53,_BorisSun.y));
    f.warmth=AfternoonWarmth(_BorisSun.xyz);
    // A change in coverage must not rescale kilometres of moving cloud.
    // Wind builds density in place while the bank keeps its advection.
    f.stretch=float3(1,1+1.15*f.dawn,1);
    f.offset=float3(2.64,0,.72)*_Time.y;
    f.thinning=12*f.dawn-6*f.wind;
    return f;
}

float3 BankVector(BankFrame f,float3 dir)
{
    return dir*f.stretch;
}

float3 BankPosition(BankFrame f,float3 world)
{
    return BankVector(f,world-float3(0,BankBase,0))+f.offset;
}

float BankDistance(float3 p)
{
    float3 uv=p*_BorisCumulusScale.xyz;
    return 174-255*SAMPLE_TEXTURE3D_LOD(_BorisCumulus,sampler_BorisCumulus,uv,0).r;
}

#endif
