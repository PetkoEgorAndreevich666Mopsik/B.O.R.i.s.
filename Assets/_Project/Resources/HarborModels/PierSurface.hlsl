#ifndef BORIS_PIER_SURFACE_INCLUDED
#define BORIS_PIER_SURFACE_INCLUDED

// Oblique grains keep small chips independent of the projected UV grid.
float PierFlake(float2 xy, float footprint)
{
    float2 d=float2(.8*xy.x+.6*xy.y,.8*xy.y-.6*xy.x);
    float chip=grit(d*57.1);
    return lerp(chip,grit(float2(d.y,-d.x)*153.7),.4*(1-smoothstep(.003,.011,footprint)));
}

void GateWear(float2 xy, float grain, float streak, float footprint,
              inout float3 base, inout float metal, inout float gloss)
{
    float chip=PierFlake(xy,footprint);
    float joint=min(abs(xy.x),abs(abs(xy.x)-1.45));
    float seam=1-smoothstep(.008,.044+footprint,joint);
    float hem=1-smoothstep(.025,.218,xy.y+.11*(grain-.5)+.073*(chip-.5));
    float2 hinge=float2(abs(xy.x)-1.409,min(abs(xy.y-.422),abs(xy.y-2.24)));
    float source=1-smoothstep(.052,.169,length(hinge));
    float rust=smoothstep(.747,.932,.64*chip+.24*grain+.12*streak+.206*hem+.133*source+.068*seam);
    base*=.91+.194*grain-.19*hem-.20*seam-.24*source;
    base=lerp(base,float3(.164,.061,.027),rust);

    // Fingers darken the push area. The tip sweeps a shallow arc about the
    // spindle. Only scattered contact marks survive along the old paint.
    float2 h=xy-float2(-.156,.975);
    float palm=1-smoothstep(.23,1.08,length((h+float2(.171,.045))*float2(3.2,5.6))+.19*(chip-.5));
    float arc=abs(length(h)-.392+.007*(chip-.5));
    float nick=(1-smoothstep(.001,.006+footprint,arc))*step(h.x,-.29)
                *smoothstep(-.24,-.14,h.y)*(1-smoothstep(-.026,.018,h.y));
    float drop=(1-smoothstep(.001,.021,abs(h.x+.013*(chip-.5))))
                *smoothstep(-.29,-.177,h.y)*(1-smoothstep(-.111,-.08,h.y));
    base*=1-.31*palm-.38*drop;
    base+=float3(.117,.106,.083)*nick*smoothstep(.35,.79,chip);
    metal=.24+.12*palm-.20*rust;
    gloss=.29+.16*palm-.13*rust;
}

// Boards are laid on 311 mm centres. A fixed seed per board carries the
// ring lines around a knot and the split along the grain to the end.
void PlankWear(float3 p, float grain, float footprint, inout float3 base,
               inout float gloss, inout float3 normal)
{
    float row=round((p.z-6.969)/.311);
    float across=p.z-(6.969+.311*row);
    float seed=HarborCell(float2(row,11.61));
    float end=abs(p.x);
    float fine=1-smoothstep(.006,.034,footprint);
    bool replaced=row==7 || row==8 || row==25 || row==32;
    float knotX=5.86*(seed-.5);
    float knotY=.153*(HarborCell(float2(row,-3.17))-.5);
    float2 knot=float2((p.x-knotX)*.46,across-knotY);
    float ring=length(knot);
    float curl=exp2(-235*dot(knot,knot));
    float slope=grit(float2(p.x*.72+seed,row*7.3))-.5;
    // Frayed, interrupted fibres. Short changes in the cut and patches of
    // chalky weathering break up the grain along a long run of wood.
    float2 cut=float2(p.x*1.21+seed*41,across*9.1+row*5);
    float silver=grit(cut);
    float pores=grit(cut*float2(18.3,8.71));
    float weave=across+.026*slope+.92*knot.y*curl+.013*silver+.002*pores;
    float fibre=grit(float2(p.x*4.73+seed*73,weave*(57+49*seed)+row*16));
    float opened=smoothstep(.23,.62,silver+.24*(pores-.5));
    float vein=fine*(.26*(fibre-.5)*opened+.16*(pores-.5)+.126*(silver-.5));
    float heart=1-smoothstep(.009,.035,ring+.006*(fibre-.5));
    base*=1+vein-.45*heart-.1*curl+.108*slope;
    base*=1-.205*smoothstep(.118,.155,abs(across)+.013*(grain-.5));

    // A more recent repair has paired spikes and a shorter check. Iron
    // tannate bleeds into the wood along the fibres around each head.
    float spikeY=replaced ? abs(across)-.071 : across;
    float2 head=float2((end-3.063)*.73,spikeY);
    float stain=1-smoothstep(.017,.067,length(head)+.033*(fibre-.5)+.012*(pores-.5));
    float splitY=.17*(HarborCell(float2(row,sign(p.x)*8.4))-.5);
    float split=across-splitY+.015*slope+.007*(silver-.5)+.003*(pores-.5);
    float reach=smoothstep(1.53+seed,2.95+.26*seed,end);
    float strength=replaced ? .28 : .49+.49*seed;
    float check=1-smoothstep(.0004,.002+.006*reach+.46*footprint,abs(split));
    float bare=1-smoothstep(.0009,.004+.33*footprint,abs(split-.007));
    float wear=fine*reach*strength*(.65+.35*opened);
    base*=1+.31*bare*wear-.89*check*wear;
    base=lerp(base,base*float3(.53,.421,.32),stain*(.37+.63*fine)*(.75+.25*seed));
    gloss=saturate(gloss+.032*vein-.085*check*wear);
    normal=normalize(normal+float3(0,0,vein*.21+.11*wear*(bare-check)));
}

// Stationary traces of long exposure sit above a moving wet edge. UV0 is
// projected in metres; all colour variation stays fixed to the structure.
void PierSurface(float3 p, inout float3 n, float2 uv, int kind, float worldY,
                 float grain, float stain, float streak, float footprint,
                 inout float3 base, inout float metal, inout float gloss,
                 inout float wet)
{
    float fine = 1-smoothstep(.026,.119,footprint);
    float gritMask = lerp(.5,grit(uv*33.71+stain),fine);
    float erosion = .35*stain+.27*grain+.38*gritMask;
    float runoff = smoothstep(.44,.8,streak*.67+grain*.33);
    float above = worldY-_WaterLevel;
    wet=1-smoothstep(.03,.44,above+.22*(erosion-.5));

    if(kind==6)
    {
        // Rain cuts down the barrel in narrow streaks. Oxide freckles at
        // standing seams, bare folds and the turned-under drip edge.
        float seam=abs(frac((p.z-5.64)/1.312+.5)-.5)*1.312;
        float joint=1-smoothstep(.023,.113+footprint,seam);
        float fall = atan2(p.y-2.744,p.x-.592)*1.56;
        float striae=lerp(.5,grit(float2(p.z*21,fall*1.75)+grain*.57),fine);
        float rim=1-smoothstep(.04,.36,p.y-2.74);
        float rub=smoothstep(.57,.773,.47*striae+.53*erosion+.13*rim+.134*joint);
        base=lerp(base,float3(.154,.107,.095),.13+.24*striae);
        base*=.69+.41*grain+.36*(striae-.5);
        base=lerp(base,float3(.166,.073,.046),rub);
        // Small exposed flecks sit in the larger worn patches, away from
        // the dark underskin of the torn edge.
        base=lerp(base,float3(.26,.201,.162),smoothstep(.5,.83,rub*gritMask)*.37);
        // Run-off follows the barrel below the fixing points. Angles are
        // shared with the bolts on the exposed hoops in pier_shelter.py.
        float hoop=abs(fall*(24/(1.56*PI))-12);
        float pin=min(min(hoop,abs(hoop-4)),min(abs(hoop-7),abs(hoop-10)));
        float fastener=length(float2(seam-.038,pin*.204));
        float oxide=(1-smoothstep(.01,.092,fastener+.04*(gritMask-.5)))*fine;
        float tear=smoothstep(13.52,13.73,p.z);
        float3 radial=normalize(float3(p.x-.592,p.y-2.744,0));
        float lip=tear*(1-smoothstep(.05,.62,abs(dot(radial,n))));
        base*=float3(.91,.96,1.01)*(1-.34*oxide-.19*tear);
        base=lerp(base,float3(.178,.113,.072),lip*(.35+.48*gritMask));
        base*=1-.32*joint-.44*saturate(-n.y);
        metal=.23;
        gloss=.25+.14*striae;
    }
    else if(kind==9)
    {
        GateWear(p.xy,grain,streak,footprint,base,metal,gloss);
    }
    else if(kind==10 || kind==7)
    {
        // Dark safety glass, rubber and sealant never sample the Fresnel lamp.
        base*=.78+.38*grain;
        gloss=kind==10 ? .46 : .13;
        if(kind==10) base+=float3(.015,.026,.034)*smoothstep(1.55,2.76,p.y);
    }
    else if(kind==0 && p.z<0)
    {
        // Printed ferry mark, clock face and unlit diffuser under cover.
        base*=.83+.21*grain-.14*smoothstep(.53,.78,erosion);
        if(p.z<-2.2 && abs(p.x-.72)<.43 && abs(p.y-1.68)<.23)
        {
            // The stencil thins over the hull. Keep the fine wave and mast.
            float hull=1-smoothstep(.04,.066,abs(p.y-1.592));
            float loss=smoothstep(.68,.852,PierFlake(p.xy,footprint)+.084*hull+.078*(grain-.5));
            base=lerp(base*.89,float3(.081,.091,.102),loss*fine);
        }
        gloss=.19;
    }
    else if(kind==8)
    {
        // End paint wears through in broad patches with a few pinholes.
        // Break the line between planks even from the C-07 sightline.
        float chips=lerp(.5,PierFlake(uv,footprint),fine);
        float peeled=smoothstep(.442,.597,.42*stain+.24*grain+.14*gritMask+.20*chips);
        base=lerp(base*(.47+.14*grain),float3(.115,.098,.076)*(.68+.64*chips),peeled);
        gloss=.17;
    }
    else if(kind==2)
    {
        // The bench slats run along Z. Deck boards run across them along X.
        // On vertical faces UV0.y follows height, including the pile grain.
        bool seat=p.y>.32;
        bool board=p.y>-.22 && !seat;
        bool bearer=p.y<-.22 && p.y>-.52 && abs(n.x)>.8;
        float2 wood=board && abs(n.y)>.58 ? p.xz : uv;
        bool alongU=(board && abs(n.x)<.7) || (seat && abs(n.y)<.58) || bearer;
        float2 axis=alongU ? float2(.82,18) : float2(12,.76);
        float longGrain=lerp(.5,grit(wood*axis+stain*.74),1-smoothstep(.05,.19,footprint));
        float fibre=lerp(.5,grit(wood*axis*3.6+2.4*longGrain),fine);
        float top=board ? smoothstep(.62,.9,n.y) : 0;
        base*=lerp(.52+.44*longGrain+.34*fibre,.907+.19*(longGrain-.5)+.08*(fibre-.5),top);
        float edge = smoothstep(2.89,3.55,abs(p.x));
        float dark = 1-smoothstep(-.02,.05,p.y);
        float split = smoothstep(.574,.791,fibre*.74+.26*longGrain);
        base*=1-.25*edge*dark-(.24-.16*top)*split;
        // Open grain on the board ends, darkened by driving spray.
        float head=smoothstep(.77,.96,abs(n.x))*smoothstep(3.392,3.51,abs(p.x));
        float rings=lerp(.5,grit(float2(uv.x*16,uv.y*39)+longGrain),fine);
        base*=1-head*(.19+.34*rings);
        float silver=smoothstep(.39,.87,.67*longGrain+.33*grain);
        base=lerp(base,float3(.22,.212,.202),silver*.36*smoothstep(-.39,.03,p.y));
        base*=1-.26*(1-smoothstep(-.88,-.24,p.y));
        gloss=.14+fibre*.09;
        if(board && n.y>.68 && p.z>6.81 && p.z<20.19)
            PlankWear(p,grain,footprint,base,gloss,n);
    }
    else
    {
        float foot=(1-smoothstep(.07,.46,p.y)) * smoothstep(-.41,-.03,p.y);
        float rust=smoothstep(.589,.775,erosion+.093*foot+.081*runoff);
        metal=(kind==1 ? .53 : .12)*(1-rust);
        base=lerp(base*(.72+.39*grain+.18*gritMask),float3(.127,.059,.036),rust*.74);
        gloss=.314-.12*rust;
        if(p.z < -2.09 && abs(p.y-.967)<.22)
        {
            float lever=(1-smoothstep(.084,.193,abs(p.x+.364)))*smoothstep(-2.2,-2.16,p.z);
            float dial=1-smoothstep(.04,.118,length(p.xy-float2(-1.886,.992)));
            float polish=max(lever,dial)*(.56+.44*grain);
            base=lerp(base,float3(.362,.246,.128),polish*.61);
            gloss+=.215*polish;
            metal+=.29*polish;
        }
    }
    if(worldY<.49 && kind!=7)
    {
        float tide=worldY+.46*(streak-.5)+.32*(grain-.5)+.16*(gritMask-.5);
        float band=1-smoothstep(-.59,-.178,tide);
        float salt=smoothstep(.54,.74,erosion)*(1-smoothstep(.075,.296,abs(tide+.31)));
        base=lerp(base,float3(.055,.063,.023)*(.64+.73*grain),band*(.47+.23*streak));
        base=lerp(base,float3(.44,.38,.29),.53*salt);
    }
}

// Soft open-sided shelter. Keep the two lost bays exposed to sky and rain.
float CoveredDeck(float3 p)
{
    float canopy=(1-smoothstep(1.38,1.82,abs(p.x-.592))) * smoothstep(5.28,5.92,p.z)
        * (1-smoothstep(13.25,13.82,p.z)) * (1-smoothstep(2.23,2.84,p.y));
    // Positive Z is outside. Only the lip and its drain catch blown spray.
    return max(canopy,1-smoothstep(-1.15,.03,p.z));
}

// Project like CoastPatina, with the actual 1.72 m caisson joints instead
// of the panel grid and fittings on the facade. The landing is stationary.
float3 Caisson(float3 world, float3 p, float3 n, float3 v, float contact)
{
    float3 a=abs(n);
    float3 u=a.x>max(a.y,a.z) ? float3(0,0,1) : float3(1,0,0);
    float3 w=normalize(cross(n,u));
    u=cross(w,n);
    float2 uv=a.y>max(a.x,a.z) ? world.xz : (a.x>a.z ? world.zy : world.xy);
    float2 tex=ConcreteUV(uv);
    float3 albedo=ConcreteTint(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,tex).rgb,_BaseColor.rgb);
    float2 micro=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,tex)).xy;
    float rough=SAMPLE_TEXTURE2D(_Rough,sampler_Rough,tex).r;
    float fines=noise2(uv*93)*.55+noise2(uv*18)*.32+noise2(uv*4.1)*.13;
    float cloud=noise2(uv*.62)+.44*(noise2(uv*2.7)-.5);
    float runs=noise2(uv*float2(2.7,.145))*.56+noise2(uv*float2(18,.56))*.44;
    runs=lerp(runs,.5+.26*(cloud-.5),a.y);
    float course=(p.z+.087)/1.72;
    float joint=1.72*abs(frac(course+.5)-.5);
    float pour=.37+.26*randomCell(float2(floor(course),3));
    AgeConcrete(uv,runs,fines,cloud,pour,.73,albedo,rough);

    // Leaching starts under the projecting coping. Keep the sheltered top
    // free of vertical streaks, algae and the salt applied to timber piles.
    float vertical=1-a.y;
    float drip=1-smoothstep(.012,.127,abs(joint+.063*(runs-.5)));
    float runoff=ConcreteRunoff(uv,runs);
    float scale=smoothstep(.55,.754,runoff+.06*(fines-.5)+.08*drip)*vertical;
    float belowLip=smoothstep(.37,.41,-p.y);
    // The exposed apron is washed by waves. Leave islands of bare cast
    // concrete between colonies instead of a continuous green band.
    float fringe=noise2(uv*float2(1.46,.59)+float2(6.17,9.4));
    float growth=1-smoothstep(-.57,.32,world.y+.42*(cloud-.5)+.63*(fringe-.5)+.27*(runs-.5));
    float3 stained=albedo;
    ConcreteSplash(world.y,fines,runs,cloud,scale,stained);
    albedo=lerp(albedo,stained,vertical*(.23+.57*growth));
    albedo+=float3(.068,.059,.051)*scale*(.32+.68*belowLip);
    albedo*=1-vertical*(.14*drip+.21*belowLip*(1-smoothstep(.39,.58,-p.y)));

    float shelter=CoveredDeck(p);
    float tide=1-smoothstep(.035,.49,world.y-_WaterLevel+.16*(fines-.5));
    float wet=max(tide,_BorisAir.x*(1-.87*shelter));
    float pool=saturate(.33+n.y*.56+noise2(uv*.84)*.42-.37*rough);
    albedo*=1-wet*pool*.31;
    float snow=_Optics.w*(1-.95*shelter)*smoothstep(.49,.94,n.y+(cloud-.6)*.29);
    albedo=lerp(albedo,float3(.76,.81,.86),snow);
    n=normalize(n+(u*micro.x+w*micro.y)*.82*(1-.79*snow));
    float gloss=lerp(saturate(_Gloss+.31*(.55-rough)+wet*pool*.39),.145,snow);
    Light sun=GetMainLight(TransformWorldToShadowCoord(world));
    float facing=saturate(dot(n,sun.direction))*(1-.69*shelter);
    float reflection;
    float3 rr;
    float3 lit=FacadeLight(albedo,n,v,sun,facing,gloss,wet,0,a,min(.43,p.z),.8+.2*belowLip,reflection,rr);
    // Baked occlusion interpolates the shadow of the lip over the entire
    // tall face. Localise it to the joint, keeping it intact on the deck.
    float cavity=lerp(1,contact,1-.78*vertical*smoothstep(.39,.63,-p.y));
    return lit*cavity*(1-.21*shelter);
}

// In driven rain the concrete, timbers and the water in front share
// the same short path through spray, fading back to facade air aloft.
float3 PierSpray(float3 body,float3 lit,float3 v,float dist,float height,float visibility,float pier)
{
    float storm=_BorisSky.z;
    float spray=pier*smoothstep(.50,.90,storm)*(1-_BorisWinter.x)*(1-smoothstep(.46,3.67,height));
    [branch] if (spray>0)
    {
        float3 seaAir=lerp(MarineRim(-v,_BorisSun),MarineFog(),_BorisCoast.z);
        float through=exp(-dist*(.00038+.0027*storm))*visibility;
        body=lerp(body,lerp(seaAir,lit,through),spray);
    }
    return body;
}

float3 PierLighting(float3 p, float3 n, float3 sun, float3 ambient, float3 bounce,
                    float occ, float contact, float cover, float day, float night, float storm)
{
    float underside=1-smoothstep(-.47,.08,p.y);
    float waterFill=1-smoothstep(-1.4,-.45,p.y);
    float wall=(1-smoothstep(1.8,6.9,p.z));
    float shadow=1-.36*cover-.16*wall;
    float3 sky=ambient*float3(.97,.951,.95)+waterFill*float3(.065,.105,.16)*(1-night);
    float warm=(1-day)*(1-night)*(1-storm)*(1-_BorisCoast.z);
    float wrap=saturate(.38+dot(n,_BorisSun));
    sky+=float3(.85,.409,.18)*warm*(.32+.93*wrap);
    // Roll off the grazing metal highlights before bloom.
    float3 key=.92*sun/(1+.63*sun);
    // A low western sun still catches the side of the canopy. Shelter the
    // boardwalk from overhead light even beyond the shadow cascade.
    float boards = (1-smoothstep(.05,.265,abs(p.y)))*smoothstep(6.65,7,p.z);
    float landing=1-smoothstep(6.6,7.1,p.z);
    // The separate concrete shell is outside the shadow cascades. Project
    // the sun ray through its real opening, leaving sky fill under the lintel.
    if(p.z<0)
    {
        float2 mouth=p.xy-p.z*_BorisSun.xy/max(.01,_BorisSun.z);
        float aperture=min(2.8-abs(mouth.x),3.5-mouth.y);
        key*=smoothstep(-.09,.09,aperture)*smoothstep(0,.06,_BorisSun.z);
    }
    float deck = (1-smoothstep(.03,.29,abs(p.y)))*saturate(n.y);
    float projected = 0;
    if(deck>.001)
    {
        float2 top=p.xz+3.47*_BorisSun.xz/max(.137,_BorisSun.y);
        projected=(1-smoothstep(1.37,1.88,abs(top.x-.592)))
            *smoothstep(5.26,5.91,top.y)*(1-smoothstep(13.14,13.78,top.y));
        float post=abs(p.z-5.64-2.624*clamp(round((p.z-5.64)/2.624),0,3));
        if(p.z>14.4) post=min(abs(p.z-15.31),abs(p.z-17.13));
        float pad=length(float2(abs(p.x-.592)-1.49,post));
        float2 bench=abs(p.xz-float2(1.60,6.952));
        float seat=length(abs(bench-float2(.239,.855)));
        float bollard=length(p.xz-float2(-3.092,10.756));
        float foot=length(p.xz-float2(-2.67,19.117));
        float d = min(min(pad-.17,seat-.078),min(bollard-.39,foot-.26));
        d=min(d,length(float2(max(0,2.8-abs(p.x)),max(0,p.z))));
        shadow*=1-.62*deck*(1-smoothstep(0,.373,d));
    }
    float glare=1-.57*boards-.41*landing;
    float3 light=key*glare*(1-.69*deck*projected)+bounce*sky*occ;
    return light*contact*shadow*(1-.42*underside)*(1-.16*landing);
}
#endif
