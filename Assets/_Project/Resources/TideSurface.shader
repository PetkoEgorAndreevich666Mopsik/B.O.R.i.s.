Shader "BORis/Coastal swell"
{
    Properties
    {
        _TideTile("Surface gradients and foam",2D)="gray" {}
        _Shelf("Bed height",2D)="black" {}
        _Breaker("Stretched foam and capillary slopes",2D)="gray" {}
        [HideInInspector] _BorisCumulus("Maritime bank",3D)="black" {}
        [HideInInspector] _BorisCumulusScale("Bank scale",Vector)=(0,0,0,0)
        _WaterLevel("Water level in metres",Float)=-1
        _WakeTime("Seconds after arrival",Float)=999
        _Refract("Opaque texture available",Float)=0
        [HideInInspector] _Packet("Ferry position and axis",Vector)=(0,0,0,0)
        [HideInInspector] _Launch("Launch position and axis",Vector)=(0,0,0,0)
        [HideInInspector] _RouteVisibility("Packet and launch visibility",Vector)=(0,0,0,0)
    }
    SubShader
    {
        // After opaque rocks. Before the old ferry's glint layer, rain and glazing.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-100" }
        Pass
        {
            ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _WaterLevel;
                float _WakeTime;
                float _Refract;
                float4 _Packet;
                float4 _Launch;
                float4 _RouteVisibility;
                float4 _BorisCumulusScale;
            CBUFFER_END
            #include "TideCommon.hlsl"
            #include "../Art/ShoreMoon.hlsl"
            #include "../Art/MaritimeField.hlsl"
            float _BorisCloudShadow;
            float4 _BorisRain,_BorisSquall;
            float4 _BorisOffshore;
            TEXTURE2D(_Shelf);
            SAMPLER(sampler_Shelf);
            float4 _BorisTower, _BorisAnnex;
            TEXTURE2D(_Breaker);
            SAMPLER(sampler_Breaker);

            float4 Aeration(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_Breaker,sampler_Breaker,uv);
            }

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 p : TEXCOORD0;
                float2 slope : TEXCOORD1;
                float4 flow : TEXCOORD3; // horizontal parcel excursion, compression, upward speed
                float4 detail : TEXCOORD2; // shelter, crest, spill, trailing wash
            };

            Varyings Vert(float3 position : POSITION)
            {
                Varyings v;
                v.p = TransformObjectToWorld(position);
                float2 p = v.p.xz;
                float t = _Time.y;
                float sheltered = Shelter(p);
                WaveField field=Ocean(p,t,_WakeTime);
                float wave=field.height;
                float2 slope=field.slope;
                float2 delta=p-float2(2.24,10.38);
                float radius=length(delta);
                float surge=0, tail=0, bore=0;
                float2 boreSlope=0;
                [branch] if (radius<3.68 && delta.y<.26)
                {
                    // Use the history at the sill, so a single crest can leave
                    // the notch dry while the leading edge still crosses the pool.
                    float travel=t-radius*.63;
                    float fan=(1-smoothstep(.016,.26,delta.y))*(1-smoothstep(2.34,3.66,radius));
                    float pulse=Spill(travel);
                    float past=Spill(travel-.16);
                    surge=pulse*fan;
                    tail=Spill(travel-.43)*fan;
                    float falloff=rcp(1+.76*radius);
                    float edge=fan*(pulse-past);
                    bore=falloff*(.034*surge+.011*tail+.008*edge);
                    float gradient=-.135*edge-.025*(surge-tail)-.76*bore;
                    boreSlope=delta/max(.08,radius)*gradient*falloff;
                }
                float storm=_BorisSky.z;
                float shelterFactor=1-(.933-.19*storm*storm)*sheltered;
                // Displace only outside the surveyed coast. Buoys, stone and
                // spray all sample the unwarped field within the surf line.
                float2 lateral=field.drift*smoothstep(11.4,17,p.y);
                v.p.xz += lateral;
                v.p.y = BasinHeight(p)+wave*shelterFactor+sheltered*bore;
                // A receding crest can already lie below the sill while a
                // shallow tongue of water still drains down its inner face.
                float throat=(1-smoothstep(.09,.26,abs(delta.x-.1*delta.y)))
                    *smoothstep(-.54,-.28,delta.y)*(1-smoothstep(-.04,.08,delta.y));
                float apron=-.947+.026*surge-.39*delta.y*delta.y;
                v.p.y+=max(0,apron-v.p.y)*throat*smoothstep(.05,.62,surge);
                v.detail = float4(sheltered,wave,surge,tail);
                v.flow=float4(lateral,field.compression,field.speed);
                v.slope=slope*shelterFactor+boreSlope*sheltered;
                v.positionCS=TransformWorldToHClip(v.p);
                return v;
            }

            // Height of the mirrored ray where it meets an upright silhouette.
            // This lets the lantern glint fall below the actual tower, including
            // when the player walks from one end of the terrace to the other.
            float3 HarbourReflection(float3 sky, float3 p, float3 reflected, float2 rough)
            {
                float3 eye = _WorldSpaceCameraPos;
                float t = _Time.y;
                float2 lamp = _BorisTower.xz;
                float ahead = (lamp.y-p.z) / max(.012,reflected.z);
                float2 hit = p.xy + reflected.xy * ahead;
                float tower = (1-smoothstep(1.2,2.15,abs(hit.x-lamp.x))) * (1-smoothstep(11.5,13.5,hit.y));
                float rocks = (1-smoothstep(7,13,abs(hit.x-lamp.x+1))) * (1-smoothstep(1,3.1,hit.y));
                float permitted = step(.001,ahead) * smoothstep(.04,.14,reflected.z) * smoothstep(-1.1,1.1,hit.y);
                float shade = saturate(tower + rocks) * permitted;
                // Only the reflected leg here. The eye-to-water segment
                // is shared with the rest of the sea at the end of Frag.
                [branch] if(shade>0 && _BorisCoast.z>0)
                    shade*=exp(-BankDepth(p,p+reflected*ahead,ahead));
                sky *= 1 - shade * .66;
                float along = (p.z - eye.z) / max(1,lamp.y - eye.y);
                float lightX = (p.x - eye.x) - (lamp.x-eye.x)*along;
                float spread = .16 + along * (.93 + .85 * _BorisSky.z);
                float path = (1-smoothstep(.05,spread,abs(lightX + rough.x * (1.2+3*along))));
                path *= smoothstep(.035,.24,along) * (1-smoothstep(.64,.99,along));
                path *= smoothstep(.13,.43,.23 + .5*rough.y + .12*sin(p.z*6.1+t*3.1));
                [branch] if(path*_BorisCoast.y>0 && _BorisCoast.z>0)
                    path*=exp(-.5*BankDepth(p,_BorisTower.xyz,distance(p,_BorisTower.xyz)));
                // Short fragmented reflection of the lower window. Keep the
                // central patch near the mirror point of a low light source.
                [branch] if(_BorisAnnex.w>.001)
                {
                    float u=(p.z-eye.z)/max(1,_BorisAnnex.z-eye.z);
                    float crossTrack=p.x-eye.x-(_BorisAnnex.x-eye.x)*u+.93*rough.x;
                    float center=(eye.y-p.y)/max(1.,eye.y+_BorisAnnex.y-2*p.y);
                    float alongTrack=(u-center)*4.3;
                    float pool=exp2(-6.4*crossTrack*crossTrack-2*alongTrack*alongTrack);
                    [branch] if(pool>.0001 && _BorisCoast.z>0)
                        pool*=exp(-.5*BankDepth(p,_BorisAnnex.xyz,distance(p,_BorisAnnex.xyz)));
                    float shard=smoothstep(.17,.58,.34+.7*rough.y+.13*sin(p.z*4.7+t*2));
                    sky+=pool*shard*_BorisAnnex.w*float3(.29,.096,.018);
                }
                // Factory and pier are only visible in the facets facing them.
                // Intersect the near row of piles. The canopy only survives
                // over the three landward bays of the old passenger pier.
                float side = (34.037-p.x)/max(.012,reflected.x);
                float2 quay = p.zy + reflected.zy * side;
                float quayEdge = smoothstep(.1,.25,reflected.x) * step(0,side)
                    * smoothstep(6,9,quay.x) * (1-smoothstep(24,27,quay.x));
                float piles = 1-smoothstep(.08,.18,abs(frac((quay.x-10.597)/2.114+.5)-.5));
                float deck = smoothstep(-.21,.14,quay.y)*(1-smoothstep(.82,1.23,quay.y));
                float roof = smoothstep(3.21,3.6,quay.y)*(1-smoothstep(4.37,5.2,quay.y))
                    * smoothstep(8.73,9.4,quay.x)*(1-smoothstep(16.71,17.3,quay.x));
                sky *= 1-.67*quayEdge*saturate(piles*(1-smoothstep(.36,.83,quay.y)) + deck);
                sky *= 1-float3(.35,.69,.74)*roof*quayEdge;
                float wall = smoothstep(.02,.28,-reflected.z);
                float lamps = (p.x + reflected.x*(p.z-3.4)/max(-reflected.z,.03)-1.1)/4;
                sky = lerp(sky, float3(.047,.05,.067),wall*.76);
                sky += wall*float3(.58,.228,.059)*smoothstep(.43,.5,abs(frac(lamps)-.5)) * (.36+rough.y);
                return sky + path * _BorisCoast.y * float3(1.48,.776,.206);
            }

            // Intersect a reflected viewing ray with the near side of the
            // moving vessel. In plan view its outline is a box with a tapered
            // bow. All distances are in metres, including the window pitch.
            float3 Vessel(float3 color, float3 p, float4 pose, float2 size, float2 rough,
                          float2 slope, float lace, float liner)
            {
                float2 axis = normalize(pose.zw);
                float2 across = float2(-axis.y,axis.x);
                float2 eye = _WorldSpaceCameraPos.xz-pose.xy;
                float2 localEye = float2(dot(eye,axis),dot(eye,across));
                float2 delta = p.xz-pose.xy;
                float2 local = float2(dot(delta,axis),dot(delta,across));
                float taper = size.y/(.36*size.x);
                float edge = max(abs(local.x)-size.x,
                    abs(local.y)-size.y + taper*max(0,local.x-size.x*.64));
                float3 waterline=float3(pose.x,p.y,pose.y);
                float fade = exp(-length(eye)*.0018-BankDepth(_WorldSpaceCameraPos,waterline,length(eye)));
                float distortion = smoothstep(.05,size.y*2.3,edge);
                float2 ray = local-localEye + rough * size.y * (.035+.48*distortion);
                float2 inverse = (step(0,ray)*2-1)/max(abs(ray),.001);
                float2 a = (-size-localEye)*inverse;
                float2 b = ( size-localEye)*inverse;
                float2 enter = min(a,b), leave = max(a,b);
                float first = max(enter.x,enter.y);
                float last = min(leave.x,leave.y);
                // Clip the ray against both sides of the narrowing forefoot.
                float2 d = ray.x*taper + float2(ray.y,-ray.y);
                float2 origin = localEye.x*taper + float2(localEye.y,-localEye.y);
                float2 limit = (size.x*taper-origin)*(step(0,d)*2-1)/max(abs(d),.001);
                first=max(first,max(d.x<0 ? limit.x : -1e5,d.y<0 ? limit.y : -1e5));
                last=min(last,min(d.x>=0 ? limit.x : 1e5,d.y>=0 ? limit.y : 1e5));
                float2 hit = localEye+first*ray;
                float silhouette = smoothstep(-.033,.041,last-first)*smoothstep(.77,1,first);
                float run = max(0,first-1);
                float height = run * max(.1,_WorldSpaceCameraPos.y-p.y);
                float chop = dot(slope,normalize(p.xz-_WorldSpaceCameraPos.xz));
                height += clamp(14*chop+2.3*rough.y,-3.2,3.2)*distortion*min(1,run*2);
                float h = max(0,height) / size.y;
                float shadow = (1-smoothstep(.1,1.12,edge/size.y));
                float hull = silhouette * (1-smoothstep(.43,2.04,h)) * (.85+.19*rough.x);
                float cover = saturate(max(hull,shadow)*fade);
                color = lerp(color,color*.18 + float3(.004,.008,.015)*(1-.8*_BorisSky.y),cover);
                // Red boot stripe directly below the ferry. The two rows of
                // broken amber highlights move with the saloons, not the sky.
                float stripe = (1-smoothstep(.018,.18,h))*cover*liner;
                color += stripe * float3(.052,.009,.003)*(.65+rough.y);
                float band = min(abs(height-7.86),abs(height-11.73)+1.18);
                float row = 1-smoothstep(.24,2.65,band);
                float cabin = 1-smoothstep(18.6,22.8,abs(hit.x+2.3));
                float window = 1-smoothstep(.18,.47,abs(frac((hit.x+22.77)/2.16+.5)-.5));
                float glints = smoothstep(.037,.472,rough.x+rough.y*.51+chop*.74);
                float dusk = 1-.89*_BorisSky.x;
                float streak = glints*silhouette*fade;
                color += float3(.48,.201,.051)*row*cabin*window*streak*liner*dusk;
                float house = (1-smoothstep(.86,1.52,abs(hit.x-1.02)))*(1-smoothstep(.46,1.38,abs(height-1.76)));
                float3 enamel = lerp(float3(.017,.063,.119),float3(.25,.216,.169),house);
                color += enamel*streak*(1-liner)*(1-smoothstep(2.4,3.7,height))*(1-.84*_BorisSky.y);
                color += float3(.19,.082,.018)*house*streak*(1-liner)*dusk;
                float foam = 1-smoothstep(.057,.21+rough.x*.097,abs(edge)/size.y);
                foam *= smoothstep(.127,.698,lace + .28*rough.y)*(.38+.43*saturate(chop+.32));
                return lerp(color,AirTint(float3(.58,.575,.53)),saturate(foam*fade*lerp(1,_RouteVisibility.z,liner)));
            }

            // The shelf stores the highest triangle in each 6.25 cm square.
            // Look towards land at two scales. This keeps a short apron of wash
            // on the exposed side of even a sheer cliff where depth jumps.
            float WashFootprint(float2 p, float lod, float level)
            {
                float2 uv = (p - float2(-19,3)) / float2(64,16);
                float bed = SAMPLE_TEXTURE2D_LOD(_Shelf,sampler_Shelf,uv,lod).r * 3 - 3;
                return smoothstep(-.31,.018,bed-level);
            }

            // Short cone tracing is sufficient here. The nearest ridge can
            // eclipse the sky in a ripple even when it is outside the frame.
            float OcclusionAt(float2 origin,float3 ray,float waterY,float distanceAlong,float lod)
            {
                float2 sampleUV=origin+ray.xz*distanceAlong/float2(64,16);
                float height=SAMPLE_TEXTURE2D_LOD(_Shelf,sampler_Shelf,sampleUV,lod).r*3-3;
                float clearance=height-waterY-distanceAlong*max(.08,ray.y);
                return smoothstep(-.046-distanceAlong*.14,.032+distanceAlong*.12,clearance);
            }

            float LocalWash(float2 p, float waterPath, float3 V, float4 detail, float2 drift, float pixels, float speed)
            {
                float t = _Time.y;
                float storm = _BorisSky.z;
                float lift = smoothstep(-.048,.128+.295*storm,detail.y);
                float exposed = 1-detail.x;
                float lod = log2(max(3.8,1024*pixels));
                // Two distinct currents. Translation speed stays independent
                // of surge, shelter and weather to avoid time-dependent shear.
                float2 eddy = SAMPLE_TEXTURE2D_LOD(_TideTile,sampler_TideTile,
                    p*.098 + t*float2(-.008,.012),max(4.6,lod-3.3)).rg - .5;
                float2 q = p + eddy*.19 + drift*.009;
                float2 film = SAMPLE_TEXTURE2D_LOD(_TideTile,sampler_TideTile,
                    q*float2(.224,.317) + t*float2(-.024,.061),lod-1.52).ba;
                float2 wisps = SAMPLE_TEXTURE2D_LOD(_TideTile,sampler_TideTile,
                    q.yx*float2(.28,.507) + t*float2(-.036,-.022),lod-.76).ba;
                float walls = saturate(.69*film.y+.49*wisps.y+.27*wisps.x);
                float cover = smoothstep(.225,.682,film.x*.79+wisps.x*.21+eddy.x*.46);

                float depth = waterPath * max(.19,V.y);
                float rim = 1-smoothstep(.026,.105+.055*storm,depth);
                float wet = 1-smoothstep(.031,.216+.15*storm+.076*lift,depth);
                // At peak run-up the bed is covered, not a permanently
                // foaming plane. Follow the instantaneous depth of the wash.
                float datum = _WaterLevel + detail.y * (.82-.69*detail.x);
                float front = WashFootprint(q-float2(.023,.164),1.45,datum);
                float backwash = WashFootprint(p+eddy*.38-float2(.08,.39),2.63,datum-.09);
                // The incoming wave presses a short bright edge against the
                // stone. On the retreat a separate torn film drifts out to sea.
                float retreat=smoothstep(.037,.27+.49*storm,-speed);
                float strike=max(wet,front)*(.47+.49*lift+.09*storm)*(1-.28*retreat);
                float contact=rim*(.17+.23*lift)+strike*(.58*cover+.44*walls);
                float2 residueUV=(p+eddy*.37)*float2(.255,.377)-t*float2(.033,.087);
                float2 residue=SAMPLE_TEXTURE2D_LOD(_Breaker,sampler_Breaker,residueUV,lod-1.34).rg;
                float islands=smoothstep(.32,.69,residue.x*.66+wisps.x*.34+eddy.y*.48);
                float trail=backwash*islands*(.28+.74*retreat+.13*lift)*(.26+.69*residue.y+.38*walls);
                // The lee of the eastern lip is also sheltered where the
                // bed shoals. Break up the rim instead of outlining the basin.
                float quiet=1-smoothstep(1.33,2.23,abs(p.x-1.1));
                quiet*=smoothstep(8.1,8.92,p.y)*(1-smoothstep(9.78,10.34,p.y));
                exposed*=1-quiet*(.95-.42*storm);
                float wash=lerp(rim*(.026+.23*walls)*smoothstep(.26,.57,film.x+.17*eddy.x),
                    max(contact,trail)+.31*min(contact,trail),exposed);
                float froth=0;

                // Spill and bore travel time come from the displaced surface.
                // A submerged lip no longer produces a continuous white cascade.
                float2 lip = p-float2(2.24,10.38);
                [branch] if (abs(lip.x)<.94 && abs(lip.y)<1.52)
                {
                    float down = -lip.y;
                    float stream = lip.x + .102*down + .113*eddy.x;
                    float width = .165 + .146*smoothstep(.26,.72,down);
                    float jet = (1-smoothstep(width*.31,width,abs(stream)))
                        * smoothstep(-.3,.082,down) * (1-smoothstep(.44,.69,down));
                    float2 threads = SAMPLE_TEXTURE2D_LOD(_TideTile,sampler_TideTile,
                        float2(stream*1.08,lip.y*.228+t*.216),lod+.27).ba;
                    float fall = jet*(.21+.64*smoothstep(.24,.64,threads.x)+.28*threads.y);
                    float2 landing = float2(stream,down-.47) + .17*eddy;
                    float radius = length(landing*float2(1.14,.92));
                    float pool = smoothstep(.24,.54,down)*(1-smoothstep(.16,.62,radius));
                    float2 micro=SAMPLE_TEXTURE2D_LOD(_TideTile,sampler_TideTile,
                        landing*float2(1.22,.83)+float2(-.082,-.25)*t,lod+.41).ba;
                    float beads=smoothstep(.4,.81,micro.x+.32*micro.y+.22*wisps.y);
                    float bubbles=pool*(.065+.63*beads+.36*walls);
                    float fizz=pool*islands*(.085+.52*beads+.23*micro.y);
                    froth=max(fall,bubbles)*detail.z+fizz*detail.w;
                    wash*=1-.66*jet;
                }
                float2 scum = SAMPLE_TEXTURE2D_LOD(_Breaker,sampler_Breaker,
                    (p+eddy*.28)*float2(.184,.253)+float2(-.026,.052)*t,lod-2.1).rg;
                float sponge=smoothstep(.32,.68,.64*scum.r+.36*scum.g);
                float filmCover=wash*(.17+.92*sponge)*(.98-.28*storm);
                return filmCover+(1-saturate(filmCover))*froth*(.74+.27*sponge);
            }

            float Foam(float2 p, float waterPath, float3 V, float4 detail, float2 drift, float shore, float speed)
            {
                // Capture derivatives before branching. Resolve the lace at the
                // pixel footprint even when sighting down the coast at a grazing angle.
                float pixels = max(length(ddx(p)),length(ddy(p)));
                float coast = shore * smoothstep(-19,-16,p.x) * (1-smoothstep(42,45,p.x));
                float wash = 0;
                [branch] if (coast > 0)
                    wash = LocalWash(p,waterPath,V,detail,drift,pixels,speed);
                return saturate(wash*coast);
            }

            // Foam forms where neighbouring wave orbits converge. A lower,
            // ragged patch is left behind on the receding face. Erode it
            // across the wind so the entire crest never turns white at once.
            float Whitewater(float2 p, float4 flow, float height, float2 chop, float footprint)
            {
                float wind=_BorisSky.z;
                float2 q=p-flow.xy*.84;
                float t=_Time.y;
                float2 trail=float2(-.044,.133)*t;
                float2 map=q*float2(.066,.189)+trail*.46+chop*.023;
                float4 foam=Aeration(map);
                float4 torn=Aeration(mul(float2x2(.82,-.57,.57,.82),map)*2.13+trail*.24);
                float rough=foam.g*.46+torn.r*.54;
                float av=foam.r*.56+rough*.44;
                float rise=saturate(.53+flow.w*.47);
                float pressure=flow.z+.025*height+.38*(av-.5);
                float edge=lerp(.246,.202,wind*wind);
                float lip=smoothstep(edge-.046,edge+.19,pressure)*(.37+.63*rise);
                float fall=smoothstep(.14,.54,height)*(1-rise)*smoothstep(-.01,.37,pressure);
                float lace=smoothstep(.34,.71,.54*av+.46*torn.g);
                float remnant=fall*(.025+.29*lace)*smoothstep(.26,.68,rough);
                float tips=lip*(.141+.91*lace)*(.38+.62*smoothstep(.21,.81,foam.r));
                float mist=lip*lip*smoothstep(.21,.82,rough)*.23;
                float coverage=saturate(tips+mist+remnant)*smoothstep(.042,.46,wind);
                return saturate(coverage*(1.35+.22*wind))*(1-smoothstep(.73,3.2,footprint));
            }

            // Integrate the broad silhouette seen from the wave, not from the
            // camera. Sample more closely around the shaded lifting level.
            // Successive slices overlap softly even on a low, glancing ray.
            float2 BankCover(BankFrame frame,float3 p,float3 ray)
            {
                float3 dir=ray/max(ray.y,.042);
                float3 basePoint=BankPosition(frame,p+dir*(BankBase-p.y));
                float3 stepDir=BankVector(frame,dir)/frame.stretch.y;
                float base=min(BankDistance(basePoint+stepDir*18),
                               BankDistance(basePoint+stepDir*33));
                float middle=min(BankDistance(basePoint+stepDir*51),
                                 BankDistance(basePoint+stepDir*73));
                float top=min(BankDistance(basePoint+stepDir*102),
                              BankDistance(basePoint+stepDir*137));
                float blur=16+20*(1-smoothstep(.06,.23,ray.y));
                float2 cover=1-smoothstep(-blur,blur,float2(base,min(middle,top))+frame.thinning);
                return float2(max(cover.x,cover.y),cover.y);
            }

            float3 MirrorSky(float3 ray,float3 p,float openSea,BankFrame frame)
            {
                float day = _BorisSky.x;
                float h = saturate(ray.y);
                float glow = exp(-3.6*length(ray-_BorisSun.xyz));
                float3 copper=float3(.214,.092,.061)+glow*float3(.31,.117,.032);
                float3 clear=lerp(copper,float3(.052,.055,.122),smoothstep(.012,.43,h));
                clear=lerp(clear,lerp(float3(.154,.253,.354),float3(.029,.092,.186),smoothstep(0,.82,h)),day);
                float2 uv=ray.xz*.073/max(.082,h)+_Time.y*float2(.0023,.00058);
                float vapor=Tile(uv).g;
                float cloud=smoothstep(.33,.74,vapor)*(.31+.44*_BorisSky.z);
                float3 lit=AirTint(lerp(clear,lerp(float3(.148,.073,.076),float3(.185,.232,.365),day),cloud));
                float twilight=TwilightWeight(_BorisSun.xyz);
                [branch] if(twilight>0)
                {
                    float3 evening=TwilightSky(ray,_BorisSun.xyz);
                    float depth=NightDepth(_BorisSun.xyz);
                    evening=evening*lerp(.66,.87,depth)*(1-.51*cloud)+float3(.002,.006,.018)*depth;
                    lit=lerp(lit,evening,twilight);
                }
                float dawn=DawnWeight(_BorisSun.xyz);
                [branch] if(dawn>0)
                {
                    float3 morning=FirstLight(h,_BorisSun.y)*float3(.49,.66,.73);
                    lit=lerp(lit,morning*(1-.39*cloud),dawn);
                }
                float visible=openSea*smoothstep(.046,.12,h)*(1-smoothstep(.46,.78,h))
                    *smoothstep(-.06,.44,ray.z)*smoothstep(.045,.26,length(ray-_BorisSun.xyz));
                [branch] if(visible>.001)
                {
                    float2 bank=BankCover(frame,p,ray);
                    // Chop mixes bright crowns with much cooler undersides.
                    // Keep the broad sky reflection below the solar streak.
                    float3 blue=clear*float3(.74,.91,1.04);
                    float3 pearl=lerp(float3(.32,.411,.537),float3(.46,.336,.225),frame.warmth);
                    float3 sheen=lerp(blue,float3(.18,.242,.335),bank.x);
                    sheen=lerp(sheen,pearl,bank.y*.82);
                    lit=lerp(lit,AirTint(sheen),visible*.81);
                }
                float3 dark=lerp(float3(.054,.105,.162),float3(.017,.033,.064),smoothstep(0,.4,h));
                dark*=.6+.71*vapor;
                return lerp(lit,dark,smoothstep(.69,1,_BorisSky.z)*(1-_BorisSky.y));
            }

            float2 DropRing(float2 p, float t)
            {
                float2 cell = floor(p);
                float3 seed = frac(cell.xyx * float3(.1031,.11369,.13787));
                seed += dot(seed,seed.yzx+19.19);
                seed = frac((seed.xxy+seed.yzz)*seed.zyx);
                float phase = frac(t * (1.52+.89*seed.x) + seed.z);
                float2 q = frac(p)-.5 + .32*(seed.xy-.5);
                float r = length(q);
                float ring = (r-.32*phase);
                float weight = smoothstep(0,.038,r) * (1-smoothstep(.257,.337,r));
                float amplitude = exp(-abs(ring)*24) * (1-phase) * weight;
                return q * sin(ring * 103) * amplitude / max(.015,r);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.p;
                float3 offset = _WorldSpaceCameraPos - p;
                float dist = length(offset);
                float3 V = offset / max(dist,.001);
                float2 uv = p.xz;
                float t = _Time.y;
                float shelter = i.detail.x;
                float calm = 1-shelter*.81;
                float storm = _BorisSky.z;
                float night = _BorisSky.y;
                float day = _BorisSky.x;
                float shore = 1-smoothstep(10,20,p.z);
                // Break capillary highlights into groups carried by the orbital
                // displacement, not a scrolling mask stuck to world space.
                float2 materialUV=uv-i.flow.xy*.79;
                float2 longChop=Tile(materialUV*float2(.038,.092)+t*float2(-.009,.047)).rg-.5;
                float2 crossUV=mul(float2x2(.846,-.533,.533,.846),materialUV);
                float2 small=Tile(crossUV*float2(.128,.251)+t*float2(.031,.086)+longChop*.013).gr-.5;
                float2 ripples=Tile(materialUV*float2(.465,.971)+t*float2(-.057,.166)).rg-.5;
                float2 windRipples=Aeration(materialUV*float2(.066,.123)+float2(-.007,.082)*t).ba-.5;
                float2 textureSlope=.236*longChop+.16*small+(.071+.092*storm)*ripples;
                textureSlope+=windRipples*(.126+.236*storm)*(.78+1.1*longChop.y);
                // A broad, broken patch of wind reaches the channel ahead
                // of the first drops. Leave the sheltered basin untouched.
                float reach=lerp(109,8,smoothstep(.21,.56,storm));
                float band=p.z-.18*p.x-reach+9*longChop.x+4*windRipples.y;
                float gust=_BorisFront.z*(1-smoothstep(8,39,abs(band)))*smoothstep(11,23,p.z);
                textureSlope+=gust*(.23*windRipples+.13*small);
                float footprint=max(length(ddx(uv)),length(ddy(uv)));
                float resolved=1-.88*smoothstep(.42,2.37,footprint);
                float swellMask=smoothstep(7,16,p.z);
                float2 slope=i.slope*resolved*(.81-.12*storm) + textureSlope*calm*(.73+.83*storm);
                float2 bore=uv-float2(2.24,10.38);
                // Fine ripples spread from the landing, not from the centre of
                // the pool. Resolve their normals per pixel below the grid pitch.
                [branch] if (shelter>.001)
                {
                    float2 centre=bore+float2(.057,.39);
                    float r=length(centre);
                    float2 dir=centre/max(.043,r);
                    float spread=smoothstep(.02,.27,r)*(1-smoothstep(1.18,2.64,r));
                    float crest=i.detail.z, tail=i.detail.w;
                    float activity=(.74*crest+.52*tail+.46*abs(crest-tail))*spread*shelter;
                    float phase=r+.016*longChop.x+.028*small.y+.022*dir.x;
                    float ripple=sin(phase*24.8-t*17.4)+.48*sin(phase*39.5-t*21.7+.74*dir.y);
                    slope+=dir*activity*ripple*(.054/(.58+r));
                    slope+=textureSlope*shelter*crest*(1-smoothstep(.16,.68,r))*.78;
                }
                float rain = _BorisRain.x*(1-smoothstep(3.5,11,dist));
                if (rain>.001)
                {
                    float2 drops = DropRing(uv*2.06,t) + DropRing(uv*2.73+.237,t*.78);
                    slope += rain * drops * .096;
                }
                float3 N = normalize(float3(-slope.x,1,-slope.y));
                float3 reflected = reflect(-V,N);
                float cosine = saturate(dot(V,N));
                float fresnel = .026 + .684 * pow(1-cosine,4.44);
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float eyeDepth = max(.01,-TransformWorldToView(p).z);
                float2 shelfUV = (uv-float2(-19,3))/float2(64,16);
                float bed = SAMPLE_TEXTURE2D(_Shelf,sampler_Shelf,shelfUV).r*3-3;
                float survey = smoothstep(-19,-16,p.x)*(1-smoothstep(42,45,p.x))*(1-smoothstep(14,18,p.z));
                float localDepth = max(.026,p.y-bed);
                float path = lerp(20,localDepth/max(.19,V.y),survey);
                float3 beneath = 0;
                float refractAmount = 0;
                if (_Refract > .5)
                {
                    float ground = LinearEyeDepth(SampleSceneDepth(screen),_ZBufferParams);
                    float worldPerEye = dist/eyeDepth;
                    float optical = max(0,ground-eyeDepth)*worldPerEye;
                    float depthValid = smoothstep(.001,.017,optical)*(1-smoothstep(1.94,4.34,optical));
                    path = lerp(path,min(path,optical),depthValid*.66);
                    // Do not pull in front-facing stones or railing at the
                    // silhouettes, even when the player stands at the door.
                    float2 refracted = screen + mul((float3x3)UNITY_MATRIX_V,N-float3(0,1,0)).xy
                        * (.16 / max(1,eyeDepth)) * smoothstep(.01,.31,path);
                    float other = LinearEyeDepth(SampleSceneDepth(refracted),_ZBufferParams);
                    float safe = step(eyeDepth+.01,other);
                    beneath = SampleSceneColor(lerp(screen,refracted,safe));
                    refractAmount = (.57+.15*shelter) * depthValid * safe;
                }
                // The measured shelf is finite. At shallow viewing angles
                // rays can miss the seabed and expose sky under the water.
                // Fade *transmission* over the drop-off before this happens.
                float visibility = (1-smoothstep(10.85,13.85,p.z))*smoothstep(.26,.55,V.y);
                float shallow = (1-smoothstep(.29,3.02,path))*visibility;
                float3 abyss=lerp(float3(.004,.021,.043),float3(.004,.039,.078),day);
                float3 water=lerp(abyss,float3(.009,.058,.062),shallow*.91);
                float lift=i.detail.y/(.34+.31*storm);
                float crest=smoothstep(-.08,.92,lift)*calm;
                float face=smoothstep(-.14,.27,i.slope.y+.084*longChop.y);
                float curl=smoothstep(-.032,.32,i.flow.z);
                float scatter=crest*(.38+.62*face)*(.53+.47*curl);
                float3 swellLight=lerp(float3(.002,.044,.041),float3(.005,.074,.085),day);
                water+=scatter*swellLight*(.89+.32*longChop.r);
                water=AirTint(water);
                float blueHour=TwilightWeight(_BorisSun.xyz);
                float darkSea=NightDepth(_BorisSun.xyz);
                water=lerp(water,water*float3(.57,.94,1.24)+float3(.001,.004,.012),blueHour*(1-shallow));
                BankFrame frame=MaritimeFrame();
                float openSea=MaritimeFair()*smoothstep(12,23,p.z)*(1-shelter)
                    *(1-smoothstep(142,245,dist));
                float shadeBank=0;
                [branch] if(openSea>.001)
                    shadeBank=openSea*BankCover(frame,p,_BorisSun.xyz).x;
                float3 skyLight=MirrorSky(reflected,p,openSea,frame);
                // Smear the distant shower across moving facets, only in
                // the open channel and in the same direction as the cloud.
                [branch] if (_BorisOffshore.y>.001 && p.z>9)
                {
                    float sectorCentre=_BorisOffshore.x;
                    float az=dot(reflected.xz,float2(cos(sectorCentre),-sin(sectorCentre)));
                    float sector=smoothstep(.3,.77,reflected.z)*(1-smoothstep(.09,.49,abs(az)));
                    float wet=sector*smoothstep(9,23,p.z)*(1-shelter);
                    skyLight*=1-.24*_BorisOffshore.y*wet;
                    float2 spot=float2(az+.092,reflected.y-.212)*float2(5,7);
                    skyLight+=float3(.045,.065,.122)*_BorisOffshore.z*wet*exp2(-dot(spot,spot));
                }
                float channel=ChannelRain(reflected)*smoothstep(9,23,p.z)*(1-shelter);
                [branch] if(channel>.001)
                    skyLight=lerp(skyLight,MarineRim(reflected,_BorisSun.xyz)*.77,.72*channel);
                [branch] if(_BorisCoast.z>0)
                    skyLight=lerp(skyLight,MarineFog(reflected)*(.66+.15*reflected.y),_BorisCoast.z);
                float3 mirror=HarbourReflection(skyLight,p,reflected,longChop+small);
                float trough=smoothstep(-.72,.64,lift+.24*face);
                mirror*=lerp(1,.49+.63*trough,swellMask);
                float gale=smoothstep(.43,1,storm);
                // A short optical path through the steepest shoulder transmits
                // blue-green light. Keep the trough and the reflected sky cool.
                float lipLight=smoothstep(.094,.46,i.flow.z+.062*longChop.x);
                float through=lipLight*crest*face*(1-night)*(.74+.26*day);
                water+=float3(.002,.026,.032)*scatter*storm*(1-night);
                water+=float3(.001,.076,.041)*through*(.55+.45*storm);
                // Wind-blown capillaries catch a strip of skylight on the face.
                float glitter=smoothstep(.01,.31,i.flow.z+.41*windRipples.y);
                water+=float3(.004,.014,.021)*gale*glitter*(.38+face)*(1-night);
                mirror+=float3(.023,.038,.063)*gale*face*trough*(1-night);
                // On the lee side the reflected ray strikes the next crest
                // before reaching the sky. Keep that side cool and shaded.
                float blocker=(1-smoothstep(-.14,.11,reflected.y))*swellMask;
                mirror=lerp(mirror,water*.69,blocker*.76);
                // Diffuse water loses direct illumination under the moving
                // bank. Leave the reflected sky, boats and beacon independent.
                water*=1-shadeBank*float3(.53,.447,.327);
                water*=1-.31*channel-.13*gust;
                float3 extinction = exp(-path * float3(.94,.68,.64))*visibility;
                float3 transmitted = extinction * (1-fresnel);
                float3 col = water * (1-extinction) * (1-fresnel) + mirror*fresnel;
                col += transmitted * refractAmount * beneath;
                // In a sheltered pocket a dark basalt reflection breaks the
                // band of sky. Tint the shallow contact with the same light.
                float occlusion=0;
                [branch] if (survey>.001 && p.z<14)
                {
                    float close=OcclusionAt(shelfUV,reflected,p.y,.116,.34);
                    float middle=OcclusionAt(shelfUV,reflected,p.y,.312,1.03);
                    float farSide=OcclusionAt(shelfUV,reflected,p.y,.667,1.66);
                    occlusion=max(close,max(middle,farSide*.88))*survey;
                    col*=1-occlusion*(.18+.57*fresnel);
                }
                float sunGlint = saturate(dot(reflected,_BorisSun.xyz));
                float light = smoothstep(-.052,.056,_BorisSun.y)*(1-night)*(1-storm)*(1-.88*_BorisCoast.z);
                float3 tint = lerp(float3(1,.454,.149),float3(1,.92,.751),day);
                float streak = pow(sunGlint,654)*(.24 + .49*fresnel) + pow(sunGlint,87)*.031;
                float sparkle = pow(sunGlint,3560)*1.12;
                // The pool reflects a narrow band of the sunlit western sky.
                // Trace the view in the solar frame. Short ripples break the
                // reflection, the near rock rim masks it on the shaded side.
                float sunlit=light*(1-.9*max(_BorisCloudShadow,shadeBank))*(1-.96*occlusion);
                col+=tint*sunlit*(streak+sparkle);
                float evening=shelter*(1-day)*smoothstep(.24,.83,_BorisSun.z)*sunlit;
                [branch] if (evening>.001)
                {
                    float2 sunAxis=normalize(_BorisSun.xz);
                    float across=dot(reflected.xz,float2(sunAxis.y,-sunAxis.x));
                    float toward=saturate(dot(reflected.xz,sunAxis));
                    float height=reflected.y-.55-.27*_BorisSun.y;
                    float skyBand=height+.06*longChop.x+.042*ripples.y;
                    float edge=exp2(-178*across*across-186*skyBand*skyBand);
                    float haze=exp2(-18*across*across-56*skyBand*skyBand);
                    float facet=saturate(.41+2.8*slope.y+1.07*ripples.y+.66*windRipples.x);
                    float flicker=smoothstep(.25,.84,facet+.68*small.x);
                    float energy=(.027*haze+.37*edge)*(.28+.94*facet)
                        +.57*edge*edge*flicker*(.24+.76*i.detail.z);
                    // A thin reflected cloud edge continues beyond the direct
                    // path. Its broken colour is visible across the basin.
                    float cloudEdge=skyBand-.052*across+.066*small.x;
                    float copper=exp2(-1.9*across*across-415*cloudEdge*cloudEdge);
                    energy+=.34*copper*(.13+.87*flicker)*(.51+.49*facet);
                    float depthFade=smoothstep(.03,.25,path);
                    col+=float3(1,.394,.112)*evening*smoothstep(.08,.62,toward)*energy*depthFade;
                }
                // Short folds of reflected skylight survive even on moonless nights.
                // The longer path follows the direction of the disc, never the camera.
                float facets=smoothstep(.067,.235,abs(slope.y+.56*small.y+.53*ripples.x));
                float folds=facets*smoothstep(.016,.128,reflected.y)*(1-smoothstep(.16,.31,reflected.y));
                float sheen=folds*(.39+.61*trough)*fresnel*blueHour*darkSea*(1-occlusion);
                col+=float3(.027,.046,.087)*sheen;
                // Keep a trace of the path until the low disc fades into
                // the marine haze. The night-time response stays unchanged.
                float dawnPath=DawnWeight(_BorisSun.xyz)*.20*(1-smoothstep(-.048,.014,_BorisSun.y));
                float lunar=max(night,dawnPath)*(1-storm)*_BorisMoon.w*smoothstep(0,.066,_BorisMoon.y);
                [branch] if(lunar>0)
                {
                    float trans=MoonThroughCloud();
                    float2 axis=normalize(_BorisMoon.xz);
                    float offAxis=dot(V.xz,float2(axis.y,-axis.x));
                    float ribbon=exp2(-219*offAxis*offAxis)*smoothstep(.01,.41,dot(-V.xz,axis));
                    float glint=saturate(dot(reflected,_BorisMoon.xyz));
                    float fleck=.54*pow(glint,1100)+.093*pow(glint,115);
                    float lightPath=(.19+.81*ribbon)*fleck+.014*ribbon*facets;
                    col+=float3(.57,.76,1)*lunar*lightPath*(.09+.91*trans)*(1-occlusion)*(1-_BorisCoast.z);
                }
                // A broken reflection under the flash. Away from the strike
                // the foam stays readable against the water.
                float bearing=reflected.x-_BorisSquall.x*max(0,reflected.z);
                float lane=exp2(-73*bearing*bearing)*smoothstep(.21,.84,reflected.z);
                col += _BorisAir.w * (.014+.043*fresnel+.25*lane*(.27+.73*face))*float3(.713,.85,1);
                float foam=Foam(uv,path,V,i.detail,small+longChop,shore,i.flow.w);
                float surfFoam=foam;
                float caps=Whitewater(uv,i.flow,i.detail.y,longChop,footprint)*smoothstep(9.5,14.8,p.z);
                foam=saturate(foam+(1-foam)*caps);
                // Only the shallow, fractured apron around the island. Follow
                // the wave and its orbital drift without changing its height.
                float2 stationDelta=uv-_BorisTower.xz;
                [branch] if(dot(stationDelta,stationDelta)<320 && _BorisTower.w>.5)
                {
                    float2 q=mul(float2x2(.8660254,-.5,.5,.8660254),stationDelta);
                    float2 spur=max(0,abs(q+float2(1.52,.39))-float2(6.35,.22));
                    float rim=length(spur)+longChop.x*1.27+small.y*.86;
                    float ledge=smoothstep(4.7,6.1,rim)*(1-smoothstep(6.46,7.97+1.1*storm,rim));
                    float wash=smoothstep(-.19,.31,i.detail.y+.27*i.flow.w+.39*longChop.y);
                    float lace=smoothstep(.23,.73,.38+small.x+.7*longChop.y+.38*ripples.y);
                    foam=max(foam,ledge*lace*(.24+.69*wash));
                }
                // Local contact only: broken collars and the shadow below
                // the planks. Never alter the wave field or ferry route.
                float2 landing=uv-float2(37.1,3.4);
                [branch] if(abs(landing.x)<5 && landing.y>0 && landing.y<25)
                {
                    float bay=clamp(round((landing.y-7.197)/2.114),0,6);
                    float d=length(float2(abs(landing.x)-3.063,landing.y-7.197-bay*2.114))-.233;
                    float2 pair=landing+float2(3.254,-21.864);
                    pair.y-=step(.691,pair.y)*1.382;
                    float2 twin=float2(-.099,.264);
                    d=min(d,min(length(pair+twin),length(pair-twin))-.219);
                    float2 slab=abs(landing-float2(0,3.31))-float2(3.562,3.44);
                    d=min(d,length(max(slab,0)));
                    float shade=(1-smoothstep(3.16,3.96,abs(landing.x)))
                               *(1-smoothstep(19.52,20.72,landing.y));
                    float wash=smoothstep(-.19,.32,i.detail.y+.19*i.flow.w+.43*longChop.y);
                    float lace=smoothstep(.145,.68,.48+small.x+.68*longChop.y+.72*ripples.y);
                    float ring=1-smoothstep(.012,.239+.25*wash+.145*storm,d+small.y*.19+longChop.x*.18);
                    col*=1-.45*shade-.25*(1-smoothstep(.04,.57,d));
                    foam=max(foam,ring*lace*(.41+.48*wash+.11*storm));
                }
                float3 froth=AirTint(lerp(float3(.337,.243,.198),float3(.496,.55,.583),day));
                froth*=lerp(.56,1.04,saturate(.43*face+.57*trough))*(1+.43*storm);
                froth+=float3(.23,.29,.37)*_BorisAir.w;
                col=lerp(col,froth,foam);
                // Plankton flashes in rising, compressed crests and in the
                // spill over the basalt lip. Exclude static pier foam.
                [branch] if (_BorisOffshore.w>0 && p.z<40)
                {
                    float rise=smoothstep(-.16,.23,i.flow.w);
                    float strain=i.flow.z+.09*i.detail.y+.035*longChop.x;
                    float ridge=smoothstep(.065,.185,strain)*(.34+.66*rise)
                        *smoothstep(10.2,13.5,p.z)*(1-shelter);
                    float contact=surfFoam*(.16+.84*smoothstep(.035,.31,abs(i.flow.w)))*(1-shelter);
                    float spill=smoothstep(.02,.57,max(i.detail.z,.54*i.detail.w))*surfFoam*shelter;
                    float churn=saturate(max(1.1*contact,1.34*spill)+max(.78*ridge,.6*caps));
                    float2 cells=SAMPLE_TEXTURE2D_LOD(_Breaker,sampler_Breaker,
                        materialUV*float2(.16,.34)+float2(-.014,.057)*t+.034*longChop,
                        log2(max(1,footprint*290))).rg;
                    float colony=smoothstep(.27,.66,.56*cells.r+.44*cells.g+.44*windRipples.x);
                    float grain=smoothstep(.31,.7,cells.r+.52*small.y+.27*ripples.x);
                    float pulse=saturate(churn*(.15+.85*colony)*(.45+.65*grain))*(1-smoothstep(18,40,p.z));
                    // Keep this contribution bounded even when the visible
                    // seabed requires unpremultiplication at the end.
                    float cover=saturate(1-transmitted.y*(1-refractAmount)*(1-foam));
                    float3 glow=lerp(float3(.001,.034,.115),float3(.002,.102,.134),pulse);
                    col+=glow*(pulse*cover*saturate(_BorisOffshore.w));
                }
                float mist = 1-exp(-dist*(.00038+.0027*storm))*MarineTransmission(dist,p);
                float fade=smoothstep(60,245-storm*65,dist);
                // At grazing angles the last few pixels span hundreds of
                // metres. Carry broad patches of wind into that distance,
                // then converge to the same rim as the sky dome. Keep the
                // low fog bank, snow and twilight on their own extinction.
                float fair=MaritimeFair()*smoothstep(62,155,dist);
                [branch] if(fair>.001)
                {
                    float2 drift=uv*float2(.0031,.0094)+t*float2(-.0012,.0047);
                    float2 wind=SAMPLE_TEXTURE2D_LOD(_TideTile,sampler_TideTile,drift,
                                      log2(max(1.,footprint*1.9))).rg-.5;
                    float veil=drift.x*.73+drift.y*1.6+.48*wind.x;
                    float patches=.5*wind.y+.28*wind.x+.07*sin(6.283185*veil);
                    float distanceFade=smoothstep(91,620,dist);
                    float bankHaze=lerp(.28,.82,distanceFade)+patches*(1-distanceFade);
                    fade*=1-fair*(1-saturate(bankHaze))*(1-smoothstep(510,870,dist));
                }
                mist=max(mist,fade);
                col = lerp(col,SeaHaze(-V),mist);
                // Keep the contact dark even on a bright reflection of the
                // setting sun. Off-duty vessels have a zero length axis.
                if (_Packet.y>0 || _Launch.y>0)
                {
                    float2 distortion = longChop+.72*small+.36*ripples;
                    float lace = Tile(uv*float2(.098,.25)+float2(.018,.053)*t).b;
                    if (_Packet.y>0)
                        col = lerp(col,Vessel(col,p,_Packet,float2(31.5,7),distortion,slope,lace,1),_RouteVisibility.x);
                    if (_Launch.y>0)
                        col = lerp(col,Vessel(col,p,_Launch,float2(4.29,1.46),distortion,slope,lace,0),_RouteVisibility.y);
                }
                float alpha = 1 - transmitted.y*(1-refractAmount)*(1-foam)*(1-mist);
                // The fallback uses standard alpha blending over the visible
                // bed. With opaque input the compositing is already complete.
                return half4(col/max(.001,alpha),alpha);
            }
            ENDHLSL
        }
    }
}
