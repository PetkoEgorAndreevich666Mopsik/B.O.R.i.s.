// C-07 only. All masks are locked to the structure in metres. Keep the
// pooled layer (slowly drying) separate from impacts (active rain only).
float4 _BorisRoom;

float2 TerraceImpact(float2 q,float time,float rain)
{
    float2 cell=floor(q);
    float seed=randomCell(cell);
    float cycle=time*(.68+.4*seed)+seed*19;
    float age=frac(cycle);
    float2 delta=frac(q)-.22-.56*float2(randomCell(cell+floor(cycle)),randomCell(cell.yx-13-floor(cycle)));
    float r=length(delta);
    float wave=r-.29*age;
    float envelope=(1-age)*smoothstep(0,.09,age)*(1-smoothstep(.11,.22,r));
    float band=sin(wave*112)*exp2(-240*wave*wave);
    return delta/max(.001,r)*band*envelope*step(seed,rain);
}

// The slope is encoded by where the last thin film stays. It follows
// joints and small low spots behind the drain, not a second water mesh.
void TerraceConcrete(float3 p,float joint,float socket,float edge,float grit,float rough,float wet,
                     inout float3 albedo,inout float2 micro,out float paint,out float film)
{
    float2 q=p.xz;
    float footprint=max(fwidth(q.x),fwidth(q.y));
    float detail=1-smoothstep(.002,.012,footprint);
    float panel=floor((p.x+3.9)*.7);
    float pour=randomCell(float2(panel,19));
    float mottle=noise2(q*1.83+pour*13)*.61+noise2(q*5.1)*.39;
    float fines=noise2(q*149);
    float pores=detail*smoothstep(.73,.92,fines);
    float bed=1-smoothstep(.006,.09+.08*mottle,joint);
    float ferric=(1-smoothstep(.02,.072,socket))*(.29+.71*grit);
    float runs=noise2(float2(q.x*27,q.y*1.7));
    float scour=smoothstep(5.88,6.32,q.y)*runs;
    albedo*=lerp(float3(.78,.79,.84),float3(1.06,1.01,.934),pour)
          *(.61+.67*mottle+.36*(grit-.5)+.22*(rough-.5)+.16*detail*(fines-.5)-.38*pores);
    albedo=lerp(albedo,float3(.11,.053,.019),ferric*.78);
    albedo*=1-.24*bed*(1-grit)-.36*scour;
    albedo+=float3(.052,.046,.037)*smoothstep(.59,.8,grit)*(.21+bed+scour);
    // Feathered boundaries reveal primer and isolated flakes down to the aggregate.
    float stripe=abs(q.y-6.186)+.012*(grit-.5)+.002*(runs-.5);
    float aa=.0015+min(.014,fwidth(q.y)*.51);
    float mask=(1-smoothstep(.021-aa,.021+aa,stripe))*smoothstep(.004,.026,joint);
    float loss=grit+.29*(noise2(q*float2(6,39))-.5)+.19*detail*(fines-.5);
    paint=mask*smoothstep(.32,.515,loss);
    albedo=lerp(albedo,float3(.302,.161,.063),mask*smoothstep(.23,.39,loss));
    albedo=lerp(albedo,float3(.626,.324,.072)*(.52+.71*mottle+.39*(fines-.5)*detail),paint);

    float exposure=smoothstep(3.23,3.91,q.y+.21*(runs-.5));
    exposure*=1-.6*_Fittings.x*(1-smoothstep(.02,.23,box2(q-float2(-2.48,3.82),float2(.81,.17))));
    float hollows=.37*mottle+.23*noise2(q*float2(4,1.7))+.17*grit+.12*bed+.16*scour
                 +.075*noise2(q*float2(13,6));
    float water=wet*(.52+.48*exposure);
    film=smoothstep(.485,.663,hollows+.51*water-.326)*smoothstep(.06,.42,water);
    film*=smoothstep(.0,.022,edge)*(1-saturate(_BorisAir.y));
    albedo*=1-water*(.09+.26*film);
    micro*=lerp(1.27,.185,film);
    micro+=float2(grit-.5,mottle-.5)*(.095-.061*film);
    micro+=float2(runs-.5,noise2(q*float2(4,19))-.5)*.034*film;
    float rain=_BorisRain.x*exposure;
    [branch] if(rain>.01 && film>.01)
    {
        float2 ripple=TerraceImpact(q*4.1,_Time.y*2.15,rain);
        ripple+=TerraceImpact(q.yx*5.8+7.1,_Time.y*2.63,rain).yx;
        micro+=ripple*(.16*film*(1-smoothstep(.005,.019,footprint)));
    }
}

// A bounded, rough reflection of the actual three rail runs and glazed bay.
// Intersect the reflected ray with the nearest side of the landing. No extra
// camera, screen buffer or animated reflection texture is required.
float3 TerraceReflection(float3 p,float3 ray,float film,float fresnel,float3 col)
{
    float2 d=ray.xz;
    float2 hits=(lerp(float2(-3.82,3),float2(6.02,6.57),step(0,d))-p.xz)
              *sign(d)/max(abs(d),.0001);
    hits=lerp(float2(1000,1000),hits,step(.0001,abs(d)));
    float side=step(hits.x,hits.y);
    float3 hit=p+ray*max(0,min(hits.x,hits.y));
    float day=_BorisSky.x, night=_BorisSky.y, storm=_BorisSky.z;
    float3 light=lerp(float3(.79,.36,.192),float3(.48,.62,.79),day);
    light=lerp(light,float3(.26,.36,.53),storm)*(1-.91*night);
    float3 env=light*(.67+.44*ray.y);
    float blur=lerp(.107,.027,film)+.017*length(hit-p);
    float toWall=smoothstep(3.09,3.7,hit.z);
    if(side==0 && d.y<0)
    {
        float frame=min(min(abs(hit.x+1.15),abs(hit.x-1.39)),min(abs(hit.x-2.85),abs(hit.x-5.25)));
        float inside=(1-smoothstep(3.5,3.81,hit.y))*smoothstep(.015,blur+.06,frame);
        inside*=smoothstep(.04,.8,4.85-abs(hit.x-1.1));
        float amber=_BorisRoom.z*max(_BorisRoom.x,_BorisRoom.y);
        env=lerp(light*.105,float3(.47,.215,.077)*amber+light*.19,inside);
    }
    else
    {
        float stepLength=lerp(1.64,1.54,side);
        float axis=lerp(hit.x+3.82,hit.z-3.49,side);
        float dx=abs(frac(axis/stepLength+.5)-.5)*stepLength;
        float post=(1-smoothstep(.016,.04+blur,dx))*(1-smoothstep(.99,1.04,hit.y));
        float tube=1-smoothstep(.015,.045+blur,abs(hit.y-1.014));
        float wood=_Fittings.w*(1-side)*(1-smoothstep(1.28,1.34,abs(hit.x-1.1)));
        float3 ochre=lerp(float3(.47,.205,.037),float3(.155,.061,.018),wood*tube);
        float wire=abs(frac(hit.y/.253+.5)-.5)*.253;
        env*=lerp(.105,1.,toWall)*(1-.21*(1-smoothstep(.0,.014+blur*.36,wire))*step(hit.y,.815));
        float railing=max(post,tube)*smoothstep(-.04,.04,axis);
        env=lerp(env,ochre*(.28+.68*day)*(1-.85*night),railing);
    }
    float reflectance=film*(.139+.435*fresnel)*smoothstep(0,.1,4.92-abs(p.x-1.1));
    return lerp(col,env,reflectance);
}

// Separate the undercoat of the old yellow tube from worn edges and bright
// handling marks. The inside of the grip is cleaner than the spray side.
void TerraceEnamel(float3 p,float3 n,float wet,inout float3 albedo,inout float2 micro,inout float polish)
{
    float hand=smoothstep(.972,1.005,p.y);
    float2 local=float2(p.x+p.z,p.y+.69*min(6.57-p.z,4.92-abs(p.x-1.1)));
    // BuildTerraceRails: unwrap the 72 mm grip in metres. Projecting
    // height onto its curved face stretched paint chips into long stripes.
    // Leave the square posts, saddles and terminal collars in world space.
    const float elbow=.078, grip=.036;
    const float halfRun=4.92-elbow, frontZ=6.57-elbow, endZ=3.49+elbow;
    if(p.y>.988 || (p.y>.975 && n.y<-.4) || (p.z<endZ && p.y>.939))
    {
        // Follow the centreline from the middle of the seaward span,
        // around either corner and down into the return by the window.
        float x=p.x-1.1;
        float2 corner=max(0,float2(abs(x)-halfRun,p.z-frontZ));
        float2 endArc=float2(max(0,endZ-p.z),p.y-(1.014-elbow));
        float run=min(abs(x),halfRun)+clamp(frontZ-p.z,0,frontZ-endZ);
        run+=elbow*(atan2(corner.x,max(.000001,corner.y))+atan2(endArc.x,endArc.y));
        float outward=length(corner)-elbow, up=length(endArc)-elbow;
        // Place the unwrap seam underneath, facing away from the player.
        float angle=atan2(outward+up,up-outward)-.78539816;
        local=float2(1.1+6.57+sign(x)*run,1.014+grip*(1+angle));
    }
    local.y+=.035*noise2(local*.89);
    float detail=1-smoothstep(.002,.009,max(fwidth(local.x),fwidth(local.y)));
    float scatter=noise2(local*float2(6,16));
    float flake=noise2(local*float2(51,97));
    float fine=noise2(local*161);
    float band=noise2(local*float2(2,45));
    float handled=hand*smoothstep(.3,.93,n.y)*(1-smoothstep(3.77,4.76,abs(p.x-1.1)));
    float wear=.34*scatter+.44*flake+.22*lerp(.5,fine,detail)+.085*(band-.5)-.078*handled;
    wear+=.073*(1-smoothstep(.06,.21,p.y))+.04*saturate(-n.y);
    float primer=smoothstep(.626,.713,wear);
    float bare=smoothstep(.697,.767,wear);
    float3 gold=_BaseColor.rgb*(.81+.26*scatter+.18*(band-.5)+.18*(fine-.5)*detail);
    gold=lerp(gold,float3(.71,.406,.097),.37*handled);
    albedo=lerp(gold,float3(.258,.098,.026),primer);
    albedo=lerp(albedo,lerp(float3(.048,.041,.036),float3(.19,.165,.123),handled),bare);
    float2 bead=frac(local*107)-.5;
    float beadMask=wet*detail*step(.58,fine)*(1-smoothstep(.08,.35,length(bead)));
    micro*=.67+.32*primer;
    micro+=bead*beadMask*1.19;
    polish=.62*handled*(1-bare)+beadMask-.62*primer;
}

float TerraceStrands(float3 p,float3 n)
{
    float side=step(4.86,abs(p.x-1.1));
    float run=lerp(p.x,p.z,side);
    float phase=run*71;
    float fade=1-smoothstep(.16,.58,fwidth(phase));
    // Six wound bundles without an atan seam or geometry thinner than a pixel.
    float2 a=float2(lerp(n.z,n.x,side),n.y);
    float2 triple=a*(4*a*a-3);
    float2 pair=float2(triple.x*triple.x-triple.y*triple.y,2*triple.x*triple.y);
    return fade*dot(pair,float2(cos(6.28318*phase),sin(6.28318*phase)));
}
