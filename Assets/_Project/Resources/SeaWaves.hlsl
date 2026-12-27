#ifndef BORIS_SEA_WAVES_INCLUDED
#define BORIS_SEA_WAVES_INCLUDED
// Chop and height follow one 16-component directional sea. A phase pair
// with similar wave numbers beats at a lower frequency. No weather term
// multiplies the clock: passing fronts change the energy, not the phase.
struct WaveField
{
    float height;
    float2 slope;
    float2 drift;
    float compression;
    float speed;
};

void Train(inout WaveField field, float2 p, float t, float4 kx, float4 kz,
           float4 omega, float4 phase, float4 a, float chop)
{
    float4 s,c;
    sincos(kx*p.x + kz*p.y + omega*t + phase, s, c);
    float4 rising = a*c;
    float4 k = sqrt(kx*kx + kz*kz);
    float4 lateral = chop*rising/k;
    field.height += dot(a,s);
    field.slope += float2(dot(rising,kx),dot(rising,kz));
    field.drift += float2(dot(lateral,kx),dot(lateral,kz));
    field.compression += dot(k*a,s);
    field.speed += dot(rising,omega);
}

WaveField Ocean(float2 p,float t)
{
    float storm=_BorisSky.z;
    float gale=smoothstep(.32,1,storm);
    float wind=storm*(.68+.32*storm);
    float2 apron=abs(p-float2(1.1,3.1));
    float farField=max(.97*apron.x,apron.y);
    float deep=smoothstep(9,24,p.y);
    float front=smoothstep(6,14,p.y);
    float longBand=(.43+.57*deep)*(1-smoothstep(76,169,farField));
    float bodyBand=(.74+.26*front)*(1-smoothstep(42,86,farField));
    float shortBand=1-smoothstep(27,56,farField);
    float chop=lerp(.78,.54,gale)*front;
    WaveField v=(WaveField)0;

    // Wavelengths 16–33 m. Long, cross-running swell, dispersed by gravity.
    Train(v,p,t,float4(-.045,.081,-.147,.063),float4(.191,.224,.256,.384),
          float4(1.3874,1.5287,1.7017,1.9538),float4(.74,4.68,1.94,5.54),
          longBand*(float4(.174,.107,.073,.048)+wind*float4(.164,.128,.104,.063)
                   +gale*float4(.588,.272,.167,.139)),chop);
    // 7–13 m. Two crossing directions break up the long, parallel ridges.
    Train(v,p,t,float4(.072,-.267,.394,-.108),float4(.486,.534,.602,.851),
          float4(2.1954,2.4201,2.6567,2.9009),float4(3.32,1.94,2.46,.14),
          bodyBand*(float4(.086,.055,.032,.038)+wind*float4(.139,.086,.073,.087)),chop);
    // 3–6 m. Shorter waves lose their geometry first as the grid opens out.
    Train(v,p,t,float4(-.54,.236,-.776,.648),float4(.854,1.218,1.326,1.817),
          float4(3.1484,3.4887,3.8823,4.3505),float4(.12,3.684,2.63,5.61),
          shortBand*(float4(.042,.024,.015,.013)+wind*float4(.046,.033,.022,.012)),chop*.68);
    // Opposing trains rebound from the wall, attenuating outside the cut.
    float rebound=(1-smoothstep(6,17,p.y))*(1-smoothstep(23,44,farField));
    Train(v,p,t,float4(.191,-.126,.86,-.45),float4(-.71,-1.324,2.164,2.588),
          float4(2.6856,3.6121,4.7794,5.0763),float4(1.7,2.5,4.3,.72),
          float4(rebound*.037,rebound*.023,shortBand*.008,shortBand*.005)*(1+1.37*wind),.16*front);
    // Compress the windward face. Limit the Jacobian before it can fold.
    float squeeze=chop*smoothstep(.07,.72,v.compression);
    v.drift *= 1-.23*squeeze;
    v.slope /= max(.56,1-clamp(v.compression,-.55,.74)*chop);
    // Submerged rock shelves blunt the largest breakers at the base of the wall.
    float clamped=rsqrt(1+v.height*v.height*lerp(.72,.048,deep));
    v.slope *= clamped*clamped*clamped;
    v.height *= clamped;
    return v;
}
#endif
