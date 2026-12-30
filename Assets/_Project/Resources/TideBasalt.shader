Shader "BORis/Basalt and splash zone"
{
    Properties
    {
        [HideInInspector] _WakeTime("Seconds after arrival",Float)=999
        _BaseMap("Stone",2D)="gray" {}
        [Normal] _RockNormal("Breaks",2D)="bump" {}
        _Roughness("Pores",2D)="gray" {}
        _TideTile("Ripple, foam, caustic",2D)="gray" {}
        _WaterLevel("Datum",Float)=-1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _WaterLevel, _WakeTime;
                float4 _ShoalCast[6], _CrabContact;
            CBUFFER_END
            #include "TideCommon.hlsl"
            #include "../Art/ShoreMoon.hlsl"
            float4 _BorisSquall;
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_RockNormal);
            TEXTURE2D(_Roughness);
            float _BorisCloudShadow;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 p : TEXCOORD0;
                float3 n : TEXCOORD1;
                // The inner and outer lips of a barnacle can be narrower
                // than one pixel. Read tint at a covered MSAA sample.
                centroid float2 finish : TEXCOORD2;
                float2 runup : TEXCOORD3;
                float2 form : TEXCOORD4;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 finish : TEXCOORD0, float2 form : TEXCOORD1)
            {
                Varyings v;
                v.p = TransformObjectToWorld(position);
                v.n = TransformObjectToWorldNormal(normal);
                v.finish = finish;
                v.form = form;
                float t = _Time.y;
                float2 q = v.p.xz;
                float2 unused;
                float shelter = Shelter(q);

                if (finish.x > 2.5 && finish.x < 3.5)
                {
                    // Attached end stays seated on the gravel.
                    float flood = shelter * Spill(t - .63*length(q-float2(2.24,10.38)));
                    float a = finish.y * finish.y;
                    v.p.x -= .043 * a * flood;
                    v.p.z += a * (.042 * sin(t * 1.15 + v.p.x * 5) - .12 * flood);
                    v.p.y += a * (.027 * sin(t * 2.27 + v.p.z * 6) + .07 * flood);
                }
                float mean = BasinHeight(q);
                float response = 1 - (.933-.19*_BorisSky.z*_BorisSky.z)*shelter;
                v.runup.x = mean + response * Swell(q,t,unused);
                v.runup.y = mean + response * max(Swell(q,t-.39,unused),Swell(q,t-.97,unused)-.074);
                v.positionCS = TransformWorldToHClip(v.p);
                return v;
            }

            // Weighted gradients in the three planes. UVs are world metres
            // so that the rock grain retains scale across individual facets.
            void Plane(float2 uv, out float3 base, out float2 gradient, out float rough)
            {
                base = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                gradient = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal,sampler_BaseMap,uv)).xy;
                rough = SAMPLE_TEXTURE2D(_Roughness,sampler_BaseMap,uv).r;
            }

            // Local x,z on the tilted deck of the mooring block. Rust starts
            // at the two cast lugs, follows the fall and stains the broken end.
            float3 SlabColour(float2 coords,float3 rock,float3 patina,float salt,float moss)
            {
                float2 q=coords-float2(-.22,.02);
                float down=-q.x;
                float track=abs(abs(q.y+.42*down+.051*(patina.x-.5)+.018*(patina.y-.5))-.095);
                float trail=(1-smoothstep(.006,.051+.082*saturate(down),track))
                    *smoothstep(-.06,.022,down)*(.49+.39*patina.x);
                float imprint=1-smoothstep(.019,.088,abs(length(q-float2(.236,0))-.25));
                float core=1-smoothstep(.069,.25,length(q));
                float rust=saturate(.9*trail+.61*core+imprint*(.31+.38*patina.z));
                float border=max(abs(coords.x)*.91,abs(coords.y)*1.5);
                float edge=smoothstep(.74,1,border+.2*(patina.x-.56));
                float3 concrete=rock*.85+float3(.112,.101,.088)*(.59+.65*patina.x);
                concrete*=1-.42*edge*(.56+patina.z);
                concrete+=salt*float3(.033,.031,.028);
                concrete=lerp(concrete,float3(.137,.041,.013),rust);
                return lerp(concrete,float3(.031,.041,.026),moss*.7);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p=i.p;
                float3 N=SafeNormalize(i.n);
                float3 eye=_WorldSpaceCameraPos-p;
                float dist=length(eye);
                float3 V=eye/max(.0001,dist);
                float3 L=_BorisSun.xyz;
                float storm=_BorisSky.z;
                float night=_BorisSky.y;
                float day=_BorisSky.x;
                float kind=i.finish.x;
                bool stone=kind<.5;
                bool weed=kind>2.5 && kind<3.5;
                float roundness=stone?saturate(i.form.y):1;
                // TideShore bakes eight horizon samples and fracture occlusion
                // into UV1.x. The block stores local deck coordinates instead.
                bool slab=kind>1.5 && kind<2.5;
                float exposure=slab ? 1 : 1-.67*saturate(i.form.x);

                float3 w=pow(abs(N),4);
                w/=max(.001,w.x+w.y+w.z);
                float3 x,y,z;
                float2 dx,dy,dz;
                float a,b,c;
                Plane(p.zy*.46,x,dx,a);
                Plane(p.xz*.46,y,dy,b);
                Plane(p.xy*.46,z,dz,c);
                float3 base=(x*w.x+y*w.y+z*w.z)*float3(.89,.982,1.21);
                base=base/(1+base*5.1);
                float rough=dot(float3(a,b,c),w);
                float3 g=w.x*float3(0,dx.y,dx.x)+w.y*float3(dy.x,0,dy.y)+w.z*float3(dz,0);
                g-=N*dot(g,N);

                // Shear follows the long ridge at C-07. Thin dark joints and
                // the light lip immediately beside them die out on the gravel.
                float2 uv=float2(p.x+p.z*.73,p.y+p.z*.42);
                float3 patina=Tile(uv*.236).rgb;
                float variation=patina.x;
                float grit=Tile(uv*.735).b;
                float2 bedding=float2(p.x+.18*p.z,p.z-.18*p.x+1.48*(p.y-.135*p.x));
                float4 strata=Tile(bedding*float2(.067,.245)+.005*patina.xy);
                float ridge=(1-roundness)*(1-smoothstep(9,24,dist));
                float joint=ridge*smoothstep(.29,.81,strata.a)*smoothstep(.37,.66,patina.y);
                float rim=ridge*smoothstep(.07,.31,strata.a)*(1-smoothstep(.22,.46,strata.a));
                float growth=Tile((p.xz+p.y*.61)*.091).g;
                float roughLine=p.y+.147*(variation-.5)+.057*(grit-.4)+.041*(strata.g-.5);
                float recent=max(i.runup.x,i.runup.y-.021);
                float below=smoothstep(.001,.084,i.runup.x-p.y);
                float shelter=Shelter(p.xz);
                float spray=saturate(.21+.48*N.z+.54*storm+.27*variation)*(1-.74*shelter);
                float dampMark=roughLine-.145*spray;
                float wash=1-smoothstep(.025,.205+.175*spray,roughLine-recent);
                float wet=max(wash,_BorisAir.x);
                wet=max(wet,.65*(1-smoothstep(-.89,-.47,dampMark)));
                // Salt settles in porous patches as the spray dries. Use only
                // low-frequency gradients here, never the foam or cell edges.
                float pores=.62*variation+.38*strata.r+.41*(rough-.82);
                float salt=smoothstep(-.83,-.59,dampMark)*(1-smoothstep(-.49,-.23,dampMark))
                    *smoothstep(.492,.729,pores)*(1-wet*.81);
                float moss=(1-smoothstep(-.85,-.41,roughLine+.19*(variation-.5)))
                    *smoothstep(.41,.81,growth+.21*(grit-.4)+.16*(1-exposure));

                // Keep the fracture planes on the ridge and soften worn stones.
                float3 facet=SafeNormalize(cross(ddy(p),ddx(p)));
                if(dot(facet,N)<0) facet=-facet;
                float3 face=SafeNormalize(lerp(N,facet,stone ? .47-.39*roundness:(slab ? .58:.05)));
                float3 n=SafeNormalize(face+g*(stone ? .46-.19*wet-.09*roundness:.26));
                if(dot(n,V)<0) n=-n;

                if(stone)
                {
                    base*=.87+.24*variation+.26*(strata.g-.5);
                    base*=1-.42*joint+.092*rim;
                    base+=salt*float3(.031,.029,.027);
                    float3 olive=base*float3(.89,1.18,.63)+float3(.011,.014,.002);
                    base=lerp(base,olive,moss*.84);
                }
                else if(kind<1.5)
                {
                    base=lerp(float3(.03,.024,.021),float3(.157,.051,.016),smoothstep(.42,.71,variation+.16*grit));
                    rough=.57;
                }
                else if(kind<2.5)
                {
                    base=SlabColour(i.form,base,patina,salt,moss);
                }
                else if(weed)
                {
                    base=lerp(float3(.048,.038,.014),float3(.24,.217,.044),saturate(i.finish.y));
                    rough=.38;
                }
                else base=float3(.35,.303,.243);

                // Stone tints can exceed one. Shell pigment is a fraction.
                float magnitude=weed ? 1 : (kind>3.5 ? saturate(i.finish.y) : i.finish.y);
                float depthFill=.64+.36*saturate((p.y+1.32)*1.05);
                float darkening=lerp(1,stone ? .5 : .67,wet);
                base*=magnitude*depthFill*darkening;
                float3 H=SafeNormalize(V+L);
                float sky=saturate(.5+.5*n.y);
                float3 fill=lerp(float3(.12,.096,.084),float3(.471,.52,.642),sky);
                fill*=(.82+.27*day)*(1-.25*storm);
                float3 sunTint=lerp(float3(1,.45,.173),float3(.996,.939,.85),day);
                float sunlit=(1-storm)*(1-night)*smoothstep(-.038,.038,L.y)
                    *(1-.85*_BorisCoast.z)*(1-.87*_BorisCloudShadow);
                float diffuse=saturate(dot(n,L));
                float3 col=base*(fill+sunTint*diffuse*1.13*sunlit);
                float glancing=saturate(dot(n,H));
                float spec=pow(glancing,lerp(14,128,wet))*(.034+.64*wet)*(1-.72*rough);
                float grazing=pow(1-saturate(dot(V,n)),4);

                // The wet skin picks up the broad horizon at an oblique angle.
                // Leave reflection to the refracting surface under the water.
                float3 reflected=reflect(-V,n);
                float path=saturate(dot(reflected,L));
                float film=wet*(.21+.79*wet)*(1-.84*joint)*saturate(1.17-.57*moss+.28*(variation-.5));
                float reflection=smoothstep(-.11,.25,reflected.y)*(.17+.83*sky);
                float3 skylight=lerp(float3(.151,.14,.201),float3(.169,.281,.402),day);
                skylight*=lerp(1,.52,storm);
                float broad=pow(path,9)*(.16+.29*grazing)*(1-.65*day);
                float sheen=film*reflection*lerp(.74,1.14,strata.r);
                float3 coat=skylight*(.061+.23*grazing)*sheen;
                // Fine wet asperities face the evening sky even on the
                // broken upper edge that only receives occasional spray.
                float flecks=smoothstep(.39,.76,.71*variation+.29*grit+.17*strata.r);
                // Water held by the open grain gives the broken crown a
                // grazing sheen. Preserve a dark cut face under the bevel.
                float3 filmNormal=SafeNormalize(face+.173*g);
                float reflectedSun=saturate(dot(reflect(-V,filmNormal),L));
                float edge=ridge*smoothstep(.21,.61,face.y)*smoothstep(.008,.19,dot(filmNormal,L));
                float retained=saturate(.52*wet+.46*spray+.17*flecks);
                // Follow the grain of the rock across the planar cuts. Small
                // wet patches interrupt the glints between adjacent fractures.
                float grain=saturate(.54+2.4*(.47*patina.y+.32*grit+.21*strata.r-.5));
                float streak=pow(reflectedSun,4)*(.17+.83*grain);
                float ledge=edge*retained*streak*(1-.68*moss)*(1-.65*joint);
                float rimWet=stone ? smoothstep(.09,.61,wet+spray*.36)*flecks : 0;
                coat+=sunTint*sunlit*(1-.78*day)*rimWet*pow(path,6)*.16;
                float3 copper=lerp(float3(1,.391,.12),sunTint,day);
                float sunBand=pow(saturate(filmNormal.y),3);
                float fleckLight=pow(reflectedSun,14)*grain*grain*edge;
                coat+=copper*sunlit*(1-day)*(.38*ledge+.144*fleckLight)*sunBand;
                // Sky fill grazing the flat wet beds. It stays visible when
                // looking along the coast, outside the direct solar highlight.
                float crown=smoothstep(.59,.93,face.y)*ridge*(1-.84*joint);
                float skyBand=saturate(.29+.78*dot(filmNormal,L))*sunBand;
                float broken=crown*skyBand*(.24+.76*grain)*(.52+.48*retained);
                coat+=lerp(skylight,copper,.55)*broken*sunlit*(1-day)*.108;
                coat+=sunTint*sunlit*(spec*saturate(diffuse*4)+broad*sheen);
                col+=(1-below)*coat;

                // A draining bead runs down a fixed furrow, fading as it
                // reaches the lower water line. No bright lines on dry tops.
                float fall=smoothstep(.025,.36,recent-i.runup.x);
                float exposed=smoothstep(.008,.119,p.y-i.runup.x)
                    *(1-smoothstep(-.11,.047,roughLine-recent));
                float wall=(1-smoothstep(.26,.89,abs(face.y)))*(1-step(2.5,kind));
                float gutter=uv.x+.046*variation+.023*grit;
                float vein=Tile(float2(gutter*.71,p.y*.059)).a;
                float4 runoff=Tile(float2(gutter*1.36+.018*vein,p.y*.196+_Time.y*.221));
                float thread=smoothstep(.36,.91,vein*.78+runoff.b*.42);
                float beads=smoothstep(.29,.79,runoff.a+.26*grit)*thread;
                float drainage=exposed*fall*wall*(.022+.138*thread+.197*beads);
                col+=drainage*lerp(float3(.72,.64,.57),float3(.55,.74,.93),day);
                // Spray and tidal wash clear the shelf long before the higher ledges.
                float snowLine=smoothstep(.21,.69,p.y-recent+.12*(variation-.5));
                float crust=smoothstep(.18,.55,_BorisAir.y*snowLine+.44*(variation-.5)+.24*(grit-.5));
                float snowfall=crust*snowLine*saturate(_BorisAir.y*5)*smoothstep(.56,.89,face.y+.19*(grit-.5));
                col=lerp(col,float3(.45,.524,.628)*(.74+.21*variation+.14*grit),snowfall);

                // Two slowly crossing caustic fields on the sheltered floor.
                // Each boundary survives even if the other is between peaks.
                float2 bed=p.xz+n.xz*.026;
                float ca=Tile(bed*.278+_Time.y*float2(.013,.021)).a;
                float cb=Tile(bed.yx*.197+_Time.y*float2(.018,-.011)).a;
                float lightNet=ca*cb+.49*max(ca,cb);
                col*=1+below*(shelter+.32)*lightNet*1.73*sunlit;
                col*=1+below*shelter*float3(.42,.31,.17);
                // Soft contact on the actual irregular stone, before the
                // surface bends both the animals and their shadows together.
                [branch] if(_CrabContact.w>0 && abs(p.x-.78)<1.74 && abs(p.z-9.35)<.87)
                {
                    float3 foot=p-_CrabContact.xyz;
                    float3 penumbra=foot*float3(14,29,18);
                    col*=1-.68*exp2(-dot(penumbra,penumbra));
                    [branch] if(p.y< -1.24 && below>.1 && night<.96)
                    {
                        float height=-1.224+.123*saturate((_WaterLevel+1.12)/.34)-p.y;
                        float2 ray=p.xz+L.xz*(height*.43);
                        float blur=.012+.061*height;
                        float shadow=0;
                        [unroll] for(int k=0;k<6;k++)
                        {
                            float4 cast=_ShoalCast[k];
                            float2 v=ray-cast.xy;
                            float2 uv=float2(dot(v,cast.zw),dot(v,float2(-cast.w,cast.z)));
                            uv/=max(.35,dot(cast.zw,cast.zw))*float2(.049+blur,blur);
                            shadow+=saturate(1-dot(uv,uv));
                        }
                        col*=1-.38*saturate(shadow)*sunlit*below;
                    }
                }
                col*=exposure;
                col=lerp(col,col*float3(.12,.19,.32)+float3(.002,.003,.008),night);
                // A thin wet film on the exposed stone catches the Moon. The
                // long, rough lobe follows the grain, the tight catch follows
                // the water skin. Keep shaded cracks and underwater faces dark.
                [branch] if(stone && night>0 && below<1 && wet>.001)
                {
                    float3 moon=_BorisMoon.xyz;
                    float facing=smoothstep(.014,.36,dot(filmNormal,moon));
                    float reflectedMoon=saturate(dot(reflect(-V,filmNormal),moon));
                    float sharp=pow(reflectedMoon,lerp(23,88,wet))*(.25+.75*grain);
                    float broadMoon=pow(saturate(dot(reflected,moon)),7)*(.34+.66*flecks);
                    float polished=film*(1-.73*moss)*(1-snowfall);
                    float rim=sky*ridge*retained*grain*grain;
                    float gloss=polished*(.128*sharp+.042*broadMoon+.028*rim+.006*sky);
                    col+=ShoreMoonlight()*gloss*facing*exposure*(1-below);
                }
                // A cold glint on wet facets facing the stroke. Preserve the
                // shadowed recesses and occlusion of the submerged basalt.
                [branch] if(_BorisAir.w>.001)
                {
                    float3 strikeDir=normalize(float3(_BorisSquall.x,.22,1));
                    float catchLight=pow(saturate(dot(reflect(-V,filmNormal),strikeDir)),27);
                    float flashRim=saturate(dot(filmNormal,strikeDir));
                    col+=_BorisAir.w*(.009*sky+.04*flashRim+.184*catchLight)
                         *float3(.55,.71,.89)*exposure*(1-.91*below);
                }
                float visibility=exp(-dist*(.0014+.007*storm))*MarineTransmission(dist,p);
                return half4(lerp(SeaHaze(-V),col,visibility),1);
            }
            ENDHLSL
        }
    }
}
