#ifndef BORIS_STRAIT_RAYS_INCLUDED
#define BORIS_STRAIT_RAYS_INCLUDED

// One cut through the seaward half of cloudBank, sharing its advection,
// shear and height. All points on a shaft look through the same aperture.
float StraitAperture(float3 ray)
{
    const float level=.46;
    float3 drift=float3(.83,.013,.21)*_Time.y;
    float t=(134+53*level-_WorldSpaceCameraPos.y)/max(.043,ray.y);
    float3 uv=(_WorldSpaceCameraPos+ray*t+drift)*float3(.00138,.0062,.00213);
    uv.xz=mul(float2x2(.941,.339,-.339,.941),uv.xz)+level*float2(.104,.037);
    float mass=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,uv,0).r;
    float curl=SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,uv*3.37+drift*.0017,0).r;
    return mass+.31*(curl-.5);
}

float3 StraitRays(float3 d,float3 background,float trans,float high,float amount)
{
    float3 solar=sun;
    // The facade faces west. Keep the glow out of the upper factory
    // panels and let the light die in the moist air above the waterline.
    float offshore=smoothstep(.04,.47,d.z)*smoothstep(.03,.32,solar.z);
    float low=smoothstep(.056,.164,solar.y)*(1-smoothstep(.39,.67,solar.y));
    float cosine=dot(d,solar);
    if(offshore*low<=0 || d.y<=.009 || cosine<.79) return background;

    // Tangent plane at the disc. A constant lateral slope projects to a
    // straight line meeting the sun even in the corners of a wide view.
    float3 right=normalize(float3(solar.z,0,-solar.x));
    float down=dot(d,cross(right,solar))/cosine;
    float across=dot(d,right)/cosine;
    float footprint=smoothstep(.019,.081,down)*(1-smoothstep(.185,.416,down))
                  *smoothstep(.009,.086,d.y)*smoothstep(.79,.936,cosine);
    if(footprint<=0 || across<-.012 || across>2.19*down+.025) return background;

    // Two unequal breaks under the ragged lip. Sample their silhouette
    // close to the source, then soften each edge through the wet air.
    float3 aperture=solar+.061*(cross(right,solar)+right*(across/down));
    float opening=1-smoothstep(.30,.67,StraitAperture(aperture));
    float2 widths=float2(.0041,.0057)+down*float2(.142,.213);
    float2 axis=(across-down*float2(.71,1.49))/widths;
    float2 veil=exp2(-.49*axis*axis);
    float2 edge=axis+float2(.31,-.39);
    float2 core=exp2(-2.96*edge*edge);
    float2 shafts=.58*veil+.42*core;
    float breaks=lerp(.46,1.12,opening)*lerp(.81,1.08,high);
    float scatter=footprint*breaks*dot(shafts,float2(1,.59));
    float luminance=dot(background,float3(.21,.72,.07));
    float contrast=(1-.62*smoothstep(.24,.9,luminance))*(1-.15*trans);
    float3 tint=lerp(float3(1,.507,.22),float3(1,.819,.591),smoothstep(.12,.46,solar.y));
    return background+tint*(amount*.248*offshore*low*scatter*contrast);
}
#endif
