#ifndef BORIS_MARITIME_CLOUDS_INCLUDED
#define BORIS_MARITIME_CLOUDS_INCLUDED

#include "MaritimeField.hlsl"

// The sun cookie, the factory crown and the sky at high elevations keep the
// existing ceiling. The lower maritime layer takes over on the open water.
float StraitWeight(float3 d,float sunDistance)
{
    float field=smoothstep(-.06,.44,d.z)*(1-smoothstep(.46,.78,d.y));
    return MaritimeFair()*field*smoothstep(.045,.26,sunDistance);
}

float BillowNoise(float3 q)
{
    return SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,q,0).r-.5;
}

// The flat lifting level breaks up slightly along the base. Larger lobes
// travel together, while the fine erosion drifts across their sunward faces.
float BillowSurface(float3 p,float3 drift,float coarse,float detail,float thinning)
{
    float3 q=p*.0087+drift;
    float fold=BillowNoise(q);
    float curl=BillowNoise(q.zxy*2.89+.19*fold+drift.yzx);
    float fringe=BillowNoise(q.yzx*8.06+.31*curl+drift.zxy);
    float surface=coarse+52*fold+detail*(21*curl+8*fringe)+thinning;
    return max(surface,11-p.y+8*fold+3*curl);
}

float3 BillowLight(float3 p,float3 drift,float surface,BankFrame f,float forward)
{
    // A short sample resolves the lip. Two longer paths find the shade
    // cast by an adjacent tower, including a tower in a separate cluster.
    float3 toward=BankVector(f,sun);
    float3 nearPoint=p+toward*15;
    float local=BankDistance(nearPoint)+f.thinning+45*BillowNoise(nearPoint*.0087+drift);
    float middle=BankDistance(p+toward*46)+f.thinning;
    float deep=BankDistance(p+toward*103)+f.thinning;
    float optical=1.35*(1-smoothstep(-12,9,local))
                  +1.95*(1-smoothstep(-19,14,middle))
                  +2.2*(1-smoothstep(-26,18,deep));
    float visibility=exp(-optical);
    float sculpt=saturate(.47+(local-surface)*.032);
    float height=smoothstep(7,131,p.y);
    float3 fill=lerp(float3(.068,.095,.169),float3(.265,.345,.463),height);
    float bounce=.032+.088*sculpt+.116*height;
    float edge=smoothstep(-12,4,surface)*saturate(.67+forward);
    float direct=visibility*(.17+sculpt*.88+.28*edge)*lerp(.23,1,smoothstep(8,35,p.y));
    // A low western sun catches the thin lips first. The underbelly
    // still sees cold skylight through the gaps between the towers.
    float3 key=lerp(float3(1.05,1,.925),float3(1.14,.555,.22),f.warmth);
    float lip=edge*visibility*(.22+.78*sculpt);
    fill*=lerp(1,float3(.91,.66,.51),f.warmth);
    return fill+key*(direct+bounce*(.4+visibility))+
        float3(.24,.091,.015)*f.warmth*lip;
}

float3 MaritimeDay(float3 origin,float3 d,float glow,float high,float3 daylight,out float through)
{
    float h=saturate(d.y);
    BankFrame f=MaritimeFrame();
    // C-07 sees only the first few degrees of sky. Keep the light marine
    // haze low, with most of the blue gradient visible below the transom.
    float3 zenith=lerp(float3(.017,.117,.635),float3(.012,.059,.241),smoothstep(.15,.59,h));
    zenith+=float3(.054,.065,.013)*f.dawn;
    zenith=lerp(zenith,float3(.026,.084,.235),f.warmth);
    float3 horizon=float3(.255,.415,.651)+float3(.138,.045,.007)*f.dawn;
    horizon=lerp(horizon,float3(.432,.372,.335),f.warmth);
    float3 clearSky=lerp(zenith,horizon,exp(-h*15.6));
    clearSky+=glow*float3(.148,.142,.104);
    float feathers=smoothstep(.545,.779,high)*smoothstep(.024,.21,h);
    clearSky=lerp(clearSky,daylight,feathers*(.082+.076*f.dawn));
    float3 drift=float3(.0014,.0026,-.0012)*_Time.y;
    float3 march=BankVector(f,d);
    float t=max(0,(BankBase-origin.y)/max(h,.022));
    float stop=min(4920,(BankBase+224/f.stretch.y-origin.y)/max(h,.022));
    through=1;
    float3 light=0;
    [loop] for(int i=0;i<72;i++)
    {
        if(t>=stop || through<.014) break;
        float3 p=BankPosition(f,origin+d*t);
        float coarse=BankDistance(p);
        float stride=4.6+.0029*t+.79*max(0,coarse-18);
        if(coarse<31)
        {
            float detail=1-smoothstep(1530,4320,t);
            float surface=BillowSurface(p,drift,coarse,detail,f.thinning);
            // A long grazing step can cross a whole curl at the lifting
            // level. Subdivide the thin shell, leaving dense cores and
            // distant banks on the original march. Opacity below integrates
            // the actual path length, independent of the number of samples.
            float edge=1-smoothstep(5,19,abs(surface));
            stride*=1-.59*edge*(1-smoothstep(780,1720,t));
            float density=1-smoothstep(-9,6,surface);
            // At the near cloud base successive rays can miss the same
            // filaments. Integrate three densities along the step, lighting
            // their centroid once. Fade back to the regular march in depth
            // and height so the moving bank never crosses a hard LOD seam.
            float refine=(1-smoothstep(6,16,abs(surface)))
                         *(1-smoothstep(29,65,p.y))*(1-smoothstep(670,1250,t));
            [branch] if(refine>.001)
            {
                float3 delta=march*(stride/3);
                float3 a=p+delta, b=p+2*delta;
                float sa=BillowSurface(a,drift,BankDistance(a),detail,f.thinning);
                float sb=BillowSurface(b,drift,BankDistance(b),detail,f.thinning);
                float w=refine/3;
                float w0=density*(1-2*w);
                float w1=w*(1-smoothstep(-9,6,sa));
                float w2=w*(1-smoothstep(-9,6,sb));
                density=w0+w1+w2;
                float norm=rcp(max(.0001,density));
                p+=delta*((w1+2*w2)*norm);
                surface=(w0*surface+w1*sa+w2*sb)*norm;
            }
            if(density>.002)
            {
                float3 lit=BillowLight(p,drift,surface,f,glow);
                float aerial=exp(-max(0,t-720)*.00077)*(1-smoothstep(1350,3160,t));
                lit=lerp(clearSky,lit,aerial);
                float opacity=1-exp(-.099*density*stride);
                light+=through*opacity*lit;
                through*=1-opacity;
            }
        }
        t+=stride;
    }
    return clearSky*through+light;
}
#endif
