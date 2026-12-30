Shader "BORis/Coast rain"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+6" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _BorisRain,_BorisSquall,_BorisSky,_BorisAir,_BorisCoast,_BorisWinter;
            struct V
            {
                float4 clip:SV_POSITION;
                float2 q:TEXCOORD0;
                half4 tint:COLOR;
            };

            V Vert(float3 site:POSITION,float2 q:TEXCOORD0,float4 key:TEXCOORD1)
            {
                V o;
                o.q=q;
                float time=_Time.y;
                float intensity=_BorisRain.x,gale=_BorisRain.y,wind=_BorisRain.z,film=_BorisRain.w;
                float layer=key.w;
                // Residual runoff does not keep the three airborne layers alive.
                float depth=saturate(layer*.5);
                float power=lerp(intensity,_BorisSquall.z,depth);
                [branch] if(layer<3 && power<.0001)
                {
                    o.clip=float4(0,0,0,1);
                    o.tint=0;
                    return o;
                }
                float3 p=site;
                float luminance=.52+.48*key.y;
                float alpha=0,width=.002,len=.025;
                float3 velocity=float3(0,-1,0);
                float flash=_BorisAir.w;
                float nearMist=0;
                if(layer<3)
                {
                    float height=lerp(9,29,depth*depth);
                    float speed=lerp(7.3,11.4,key.z);
                    float period=height/speed;
                    float clock=time/period+key.x;
                    float phase=frac(clock);
                    float cycle=floor(clock);
                    float2 variation=frac((cycle+key.y)*float2(.618034,.41377))-.5;
                    float3 landing=site;
                    landing.x+=variation.x*(.36+depth);
                    landing.z+=variation.y*min(.65,max(0,(site.z-3.48)*2));
                    // Re-test the actual drifted hit against the C-07 deck.
                    // Off the edge, let the depth of the sea or rocks stop
                    // the streak. Snapping to the lip creates a row of crowns.
                    landing.y=landing.z<6.65 && abs(landing.x-1.1)<5 ? .01 : -2.6;
                    velocity=float3(wind*(.84+.3*key.y),-speed,-.56-.78*gale);
                    // Use a shared local clock for a falling streak and the very
                    // short crown above its actual point of contact on the deck.
                    float remain=(1-phase)*period;
                    p=landing-velocity*max(0,remain-(landing.y>0 ? .081 : 0));
                    float gust=saturate(.61+.39*sin(.65*site.x+.26*site.z-time*1.18));
                    float density=power*(.81+.19*gust);
                    // A sparse shower must cull the impact with its parent drop.
                    float present=smoothstep(key.z-.08,key.z+.04,density)*smoothstep(0,.06,power);
                    alpha=present*smoothstep(0,.09,phase)*smoothstep(.0,.018,remain);
                    alpha*=lerp(.29,.175,depth)*luminance*(.64+.36*power);
                    len=(.038+.045*key.y+.026*gale)*lerp(1,1.9,depth);
                    width=(.0019+.0018*key.y)*lerp(1,4.8,depth*depth);
                    if(landing.y>0 && remain<.081)
                    {
                        float t=1-remain/.081;
                        float s=sign(variation.x);
                        float rise=.045+.038*key.y;
                        p=landing+float3((s*.064+wind*.008)*t,4*t*(1-t)*rise,.077*t*variation.y);
                        velocity=float3(s*.064+wind*.008,4*(1-2*t)*rise,.077*variation.y);
                        alpha=.49*present*power*luminance*(1-t);
                        len=.006+.011*(1-t);
                        width=.0038;
                    }
                    nearMist=depth;
                }
                else
                {
                    // Small beads gather under the rounded grip and flashing.
                    // After detaching they accelerate, drift and die at the grate.
                    bool scupper=layer>4.5;
                    bool upper=layer>3.5 && !scupper;
                    float dist=scupper?1.37:site.y-.012;
                    float release=sqrt(dist/4.905);
                    float period=release+lerp(.32,1.74,key.y);
                    float clock=time/period+key.x;
                    float t=frac(clock)*period+release-period;
                    float available=max(intensity*.83,film*.73);
                    float roll=frac(key.z+floor(clock)*.357611);
                    float count=scupper?smoothstep(.52,.96,available+.14):
                                  (upper ? .32:.39)*smoothstep(.12,.63,available);
                    float growth=smoothstep(-.36,0,t);
                    float f=max(0,t);
                    p.y-=4.905*f*f;
                    float drift=(upper ? .09:.055)*wind;
                    p.x+=drift*f*f;
                    p.z+=(scupper ? .173:-.025)*f;
                    velocity=float3(2*f*drift,-.1-9.81*f,scupper ? .173:-.025);
                    width=(.0036+.0037*key.y)*growth;
                    len=width*(1.48+9*f);
                    alpha=.68*growth*(1-smoothstep(count-.07,count+.03,roll))*smoothstep(.14,.32,available);
                    alpha*=1-smoothstep(.87,1,f/release);
                    // At rest the crown of a bead meets the underside of the
                    // grip. Each site grows slowly, then releases under gravity.
                    // Stagger evaporation on the way out of the same front.
                    float dew=smoothstep(.24,.91,_BorisCoast.z)*(1-smoothstep(0,.5,_BorisWinter.x));
                    if(layer==3 && dew>0 && available<.27)
                    {
                        float capacity=smoothstep(key.z,key.z+.29,.55*dew);
                        float periodFog=11+14*key.y;
                        float phase=frac(time/periodFog+key.x);
                        float fall=max(0,(phase-1)*periodFog+release);
                        float size=capacity*smoothstep(.05,.79,phase);
                        float opacity=.74*size*(1-smoothstep(.12,.27,available))*(1-smoothstep(.08,.38,fall));
                        if(opacity>alpha)
                        {
                            width=(.0029+.0021*key.y)*size;
                            len=width*(1.38+.75*phase+6*fall);
                            p=site+float3(.024*wind*fall*fall,-.48*len-4.905*fall*fall,-.008*fall);
                            velocity=float3(.048*wind*fall,-.1-9.81*fall,-.008*fall);
                            alpha=opacity;
                        }
                    }
                }
                float3 eye=_WorldSpaceCameraPos-p;
                float dist=length(eye);
                float3 axis=normalize(velocity);
                float3 side=cross(axis,eye);
                side*=rsqrt(max(1e-7,dot(side,side)));
                // The projection can flip with an intermediate URP target.
                // Broaden to a raster pixel, keeping the energy of the
                // original streak even when the camera render scale drops.
                float pixel=dist*2/max(1,GetScaledScreenParams().y*abs(UNITY_MATRIX_P._m11));
                float radius=max(width,pixel*.92);
                float away=smoothstep(.47,1.81,dist);
                alpha*=away*width/max(radius,1e-6);
                len=min(len,.032*dist);
                float3 offset=side*(q.x*radius)+axis*(q.y*len);
                // Soft leading and trailing ends, capped in angular size.
                o.clip=TransformWorldToHClip(p+offset*step(.001,alpha));
                float3 sky=lerp(float3(.68,.733,.759),float3(.52,.68,.88),gale);
                if(layer>=3)sky=lerp(sky,float3(1,1,.98),smoothstep(.06,.95,key.x));
                float tungsten=(1-smoothstep(3.3,5.6,p.z))*(1-_BorisSky.x);
                float3 light=lerp(sky,float3(.91,.58,.31),tungsten*.79);
                light*=lerp(1,.136,_BorisSky.y);
                light+=flash*float3(.42,.59,.78);
                o.tint=half4(light,alpha*(1-.18*nearMist));
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                half radial=saturate(1-dot(i.q,i.q));
                return half4(i.tint.rgb,i.tint.a*radial*radial);
            }
            ENDHLSL
        }
    }
}
