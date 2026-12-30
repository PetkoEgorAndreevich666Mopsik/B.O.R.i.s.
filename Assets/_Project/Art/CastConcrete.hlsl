#ifndef BORIS_CAST_CONCRETE_INCLUDED
#define BORIS_CAST_CONCRETE_INCLUDED

// The facade and the pier are separate meshes. Project the same set of
// maps in world metres so grain, relief and weathering share one scale.
float randomCell(float2 x)
{
    float3 p=frac(x.xyx*float3(.1031,.103,.0973));
    p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);
}
float noise2(float2 x)
{
    float2 a=floor(x), f=frac(x);f=f*f*(3-2*f);
    return lerp(lerp(randomCell(a),randomCell(a+float2(1,0)),f.x),
      lerp(randomCell(a+float2(0,1)),randomCell(a+1),f.x),f.y);
}

float2 ConcreteUV(float2 uv)
{
    float2 warp=float2(noise2(uv*.47),noise2(uv*.31+31));
    return uv*float2(.295,.248)+.165*(warp-.5);
}

float3 ConcreteTint(float3 grain, float3 paint)
{
    return paint*lerp(1,clamp(grain*float3(3.15,4.13,6.18),.35,1.9),.86);
}

void AgeConcrete(float2 uv,float runs,float fines,float cloud,float pour,float age,
                 inout float3 albedo,inout float rough)
{
    float mottling=noise2(uv*float2(1.23,.82)+pour*5+float2(runs,cloud)*.31);
    float weathering=.57*mottling+.27*cloud+.16*fines;
    float chalk=smoothstep(.53,.73,weathering+.17*(runs-.5));
    float damp=1-smoothstep(.26,.49,weathering+.12*(runs-.5));
    albedo*=.756+.326*pour+.225*(runs-.54)+.26*(cloud-.5);
    albedo*=1-.35*age*damp;
    albedo+=float3(.056,.049,.041)*chalk*age;
    rough=saturate(rough+.14*age*(chalk-damp));
    albedo*=lerp(float3(.96,.98,1.027),float3(1.06,1,.945),pour);
}

float ConcreteRunoff(float2 uv,float runs)
{
    return .38*runs+.25*noise2(uv*float2(38,.75))+.37*noise2(uv*float2(.49,.252));
}

// Old growth is fixed to the masonry. The moving wet line on the caisson
// is evaluated separately against the current tide.
void ConcreteSplash(float worldY,float fines,float runs,float cloud,float scale,inout float3 albedo)
{
    float y=worldY+.12*fines+.55*(runs-.52)+.51*(cloud-.5);
    float splash=1-smoothstep(-.28,1.46,y);
    float bloom=1-smoothstep(-.27,.81,y+.28*scale);
    albedo*=1-.37*splash;
    albedo=lerp(albedo,float3(.043,.062,.02)*(.7+.58*fines),.78*bloom);
    albedo+=float3(.045,.04,.033)*scale*(1-smoothstep(.1,2.8,worldY));
}

// Use one lighting response across the joint, including the low western
// sun on the returns and the much cooler reflected light off the water.
float3 FacadeLight(float3 albedo,float3 n,float3 v,Light sun,float facing,
                   float gloss,float wet,float kind,float3 a,float relief,float returnDist,
                   out float reflection,out float3 rr)
{
    float day=_BorisSky.x,night=_BorisSky.y,storm=_BorisSky.z;
    float metal=step(2.5,kind), painted=step(3.5,kind)*(1-step(5.5,kind));
    float3 halfDir=normalize(v+sun.direction);
    reflection=pow(1-saturate(dot(n,v)),4);
    float3 hemi=lerp(float3(.33,.358,.515),float3(.53,.625,.72),day)*(.67+.41*n.y);
    hemi=lerp(hemi,float3(.041,.063,.116),night);
    float diffuse=lerp(.092+.15*painted+.15*abs(n.y),.69,day);
    float3 col=albedo*(hemi+sun.color*sun.shadowAttenuation*facing*diffuse);
    col+=sun.color*sun.shadowAttenuation*facing*pow(saturate(dot(n,halfDir)),exp2(4+7*gloss))*gloss*(.24+.52*metal+.46*wet);
    // Warm grazing light skims the chamfers while the returns
    // receive cooler light from the sea. Keep the daylight white.
    float lowSun=(1-day)*(1-night)*(1-storm)*(1-_BorisCoast.z)*saturate(sun.direction.z*1.6);
    if(kind<.5)
    {
        float ridge=step(kind,-.5)*smoothstep(.16,.66,a.x)*smoothstep(.13,.68,a.z);
        float bounce=saturate(.18+.76*a.x)*smoothstep(.1,1.14,relief);
        col+=lowSun*float3(1,.39,.128)*(.041*ridge+.31*bounce*albedo);
        col+=.032*lowSun*float3(.85,.39,.18)*saturate(-n.x+.12)*(1-saturate(returnDist));
        col*=1-saturate(.122*reflection*abs(n.z));
        col*=lerp(1,float3(1.09,1.03,.95),lowSun);
        col*=1-.16*day;
    }
    rr=reflect(-v,n);
    float3 reflected=lerp(float3(.63,.258,.137),float3(.34,.52,.69),day)*saturate(.34+rr.y);
    col+=reflected*(1-.82*night)*(.09+.8*reflection)*gloss*gloss;
    return col;
}

float3 FacadeAir(float3 p,float dist,float3 col,out float bank)
{
    float day=_BorisSky.x,night=_BorisSky.y,storm=_BorisSky.z;
    float haze=smoothstep(26,240-88*storm,dist);
    float2 drift=float2(p.x*.021+_Time.y*.006,p.y*.015);
    bank=noise2(drift)*.69+noise2(3.21*drift+17)*.31;
    float height=smoothstep(58,185,p.y+(bank-.5)*73);
    float3 fogCol=lerp(float3(.17,.111,.16),float3(.194,.29,.42),day);
    fogCol=lerp(fogCol,float3(.081,.119,.165),storm)*(1-.934*night);
    float3 upperAir=lerp(float3(.252,.155,.191),float3(.41,.55,.685),day);
    upperAir=lerp(upperAir,float3(.085,.132,.193),storm)*(1-.935*night);
    fogCol=lerp(fogCol,upperAir*(.73+.52*bank),height);
    // The distant flash should skim wet edges without bleaching
    // the shaded grating or erasing the paint on the handrail.
    float3 flash=_BorisAir.w*float3(.34,.52,.79)*(.039+.37*max(0,col));
    float3 wall=lerp(col+flash,fogCol,max(haze,height));
    float3 ray=(p-_WorldSpaceCameraPos)/max(dist,.001);
    wall=lerp(MarineVeil(ray,fogCol),wall,MarineTransmission(dist,p));
    return wall;
}
#endif
