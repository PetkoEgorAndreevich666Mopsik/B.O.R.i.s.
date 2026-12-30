#ifndef BORIS_RARE_LIGHT_INCLUDED
#define BORIS_RARE_LIGHT_INCLUDED
float4 _BorisOptics;   // bow, secondary bow, signed ice veil, openings
float4 _BorisOffshore; // bearing in radians, rain, sheet flash, plankton

// Is the rain itself sunlit? Trace from the offshore curtain towards
// the sun through the sloping plane of the rear wall of C-07.
float RainSunlight(float3 d,float3 solar)
{
    float3 p=_WorldSpaceCameraPos+d*1200;
    float t=(p.z-3.4+.05241*(p.y-4.4))/max(.01,-solar.z-.05241*solar.y);
    float3 hit=p+solar*t;
    return max(smoothstep(292,336,hit.y),smoothstep(404,444,abs(hit.x-1.1)));
}

float3 RainArc(float3 col,float3 d,float sheet)
{
    float3 solar=sun;
    float dist=acos(clamp(dot(d,-solar),-1,1));
    float lit=sheet*RainSunlight(d,solar);
    float light=lit*_BorisOptics.x;
    float3 primary=(dist-float3(.736,.719,.702))*62;
    float3 second=(dist-float3(.874,.894,.914))*54;
    // Soft luminous inner edge and slightly darker interval between
    // the caustics. Keep the secondary diffuse, in reversed order.
    float interval=smoothstep(.737,.77,dist)*(1-smoothstep(.834,.878,dist));
    col*=1-light*.116*interval;
    float3 spectrum=exp2(-primary*primary)*float3(.174,.146,.154);
    spectrum+=float3(.05,.055,.067)*(1-smoothstep(.624,.73,dist));
    float3 outer=exp2(-second*second)*float3(.084,.072,.081);
    return col+light*spectrum+outer*lit*_BorisOptics.y;
}

float3 PassingShower(float3 col,float3 d,float trans,float high)
{
    float bearing=_BorisOffshore.x;
    float side=dot(d.xz,float2(cos(bearing),-sin(bearing)));
    float height=d.y;
    float time=_Time.y;
    // Winds aloft carry the head of the shower faster than the foot.
    float x=side+.137*height;
    if(d.z<=0 || abs(x)>.66 || height>.83) return col;
    float2 uv=float2(x-.004*time,height+.019*time);
    float eddy=noise(uv*float2(6,4)+.72);
    float drift=noise(uv*float2(13,7)+1.8);
    float2 threads=float2(uv.x+.038*(eddy-.5)+.014*(drift-.5),uv.y);
    float grain=.47*noise(threads*float2(35,3))+.34*noise(threads*float2(105,7))
                 +.19*noise(threads*float2(271,11));
    float cap=noise(uv*float2(11,9)+5.2);
    float body=1-smoothstep(.127,.535,abs(x)+.17*(eddy-.5));
    float highRain=_BorisOptics.x;
    float baseHeight=.178+.32*highRain+.098*cap+.089*eddy;
    float lip=baseHeight-height;
    float shadow=body*smoothstep(-.132,.015,lip)*smoothstep(.02,.31,d.z);
    float streaks=saturate(.17+.52*grain+.18*eddy+.32*drift);
    float shaft=shadow*smoothstep(-.06,.12,lip)*streaks;
    float hardEdge=smoothstep(-.039,.037,lip)*(1-smoothstep(.008,.12,lip));
    float bank=shadow*(.22+.5*hardEdge+.28*(1-trans));
    float night=NIGHT;
    float fall=_BorisOffshore.y;
    float3 shade=lerp(float3(.095,.136,.207),float3(.008,.012,.034),night);
    // The veil gets its light from behind. A dark rain shelf must stay
    // dark, even where the narrow streaks are densest in projection.
    float3 rain=lerp(float3(.175,.217,.292),float3(.009,.016,.037),night);
    float3 under=col*float3(.59,.68,.79);
    rain=lerp(under,min(rain,under*1.44+shade*.21),.63);
    col=lerp(col,min(shade,col*.92),bank*fall*.68);
    col=lerp(col,rain,shaft*fall*.76);
    col*=1-.16*shaft*fall*(1-grain);
    if(highRain>.001)
        col=RainArc(col,d,shadow*lerp(.53,1,streaks)*smoothstep(-.053,.064,lip));
    if(_BorisOffshore.z>0)
    {
        float2 local=float2((x+.088)*4.8,(height-.267)*8.4);
        float rumble=clouds(uv*float2(6,11)+3.57);
        float light=exp2(-dot(local,local));
        float depth=.17+.24*high+.58*rumble+.51*(1-trans);
        col+=float3(.072,.094,.148)*_BorisOffshore.z*body*light*depth*smoothstep(.04,.23,height);
    }
    return col;
}

float3 IceVeil(float3 col,float3 d,float trans,float high,float blocked)
{
    bool lunar=_BorisOptics.z<0;
    float3 axis=lunar ? _BorisMoon.xyz : sun;
    float radius=length(d-axis);
    if(radius>.66 || d.y<.009) return col;
    // Chord of a 22-degree cone. A warm, sharp inner boundary disperses
    // into a much wider cool shoulder. Cirrus is continuous across the ring.
    float2 uv=float2(d.x+.57*d.z,d.y-.28*d.x)+_Time.y*float2(.0031,-.0008);
    float veil=.56*noise(uv*float2(5,8))+.44*high;
    float crystals=smoothstep(.126,.70,veil)*smoothstep(.008,.86,trans);
    float source=lunar ? 1 : 1-.84*blocked;
    float strength=abs(_BorisOptics.z)*source*crystals*smoothstep(.011,.16,d.y);
    float3 offset=radius-float3(.375,.383,.393);
    float3 core=exp2(-offset*offset*lerp(4070,8900,saturate(veil)));
    float shoulder=radius-.4;
    float skirt=exp2(-shoulder*shoulder*419)*smoothstep(.352,.397,radius);
    float gauze=.092*(1-smoothstep(.29,.625,radius));
    float3 spectrum=core*.71+skirt*.49+gauze;
    if(lunar) spectrum=lerp(spectrum,spectrum.ggg,.72);
    float3 tint=lunar ? float3(.017,.025,.042) : float3(.206,.188,.164);
    return col+tint*spectrum*strength;
}
#endif
