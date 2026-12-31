Shader "BORis/Coast glazing"
{
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+9" "RenderType"="Transparent"}
  Pass
  {
   ZWrite Off Cull Back Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma target 3.5
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _BorisSky, _BorisAir, _BorisCoast, _BorisRoom;
   float4 _BorisReflectionRect, _BorisAssembly;
   TEXTURE2D(_BorisReflection); SAMPLER(sampler_BorisReflection);
   float3 _BorisSun;
   float _BorisCloudShadow;
   #include "../Art/MarineAir.hlsl"
   struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float2 local:TEXCOORD1;};
   V Vert(float3 p:POSITION)
   {
       V o;
       o.world=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.world);
       // Droplets stay attached to the surface as the leaf opens.
       float2 size=float2(length(unity_ObjectToWorld._m00_m10_m20),length(unity_ObjectToWorld._m01_m11_m21));
       o.local=p.xy*size+frac(size.xx*float2(7.17,13.21))*5;
       return o;
   }
   float hash21(float2 p)
   {
       float3 q=frac(p.xyx*float3(.1031,.11369,.13787));
       q+=dot(q,q.yzx+19.19);return frac((q.x+q.y)*q.z);
   }
   #include "../Art/CoastRainGlass.hlsl"
   // Intersect the reflected view ray with the real lamp planes. The
   // reflections move across individual panes when the viewer moves.
   float3 RoomLights(float3 p,float3 d)
   {
       float3 warm=float3(1,.535,.23);
       float2 pendant=p.xy+d.xy*((p.z+2.061)/max(.05,-d.z))-float2(.715,2.818);
       float cone=length(pendant*float2(3.55,15));
       float bulb=.39*(1-smoothstep(.27,.96,cone))+.16*exp(-.72*cone);
       float2 ceiling=p.xz+d.xz*((3.54-p.y)/max(.05,d.y));
       float2 tube=abs(abs(ceiling-float2(1.1,-2.715))-float2(3.16,1.545));
       float fixture=length(max(0,tube-float2(.046,.43)));
       float panel=(.42*(1-smoothstep(.025,.125,fixture))+.107*exp(-3*fixture))
           *smoothstep(.052,.18,d.y)*step(p.y,3.54);
       float3 lamps=warm*bulb*_BorisRoom.y+float3(.99,.82,.61)*panel*_BorisRoom.x;
       return lamps*_BorisRoom.z;
   }

   half4 ReflectionSample(float2 uv)
   {
       return SAMPLE_TEXTURE2D_LOD(_BorisReflection,sampler_BorisReflection,uv,0);
   }
   half4 Frag(V i):SV_Target
   {
       float3 eye=normalize(_WorldSpaceCameraPos-i.world);
       float3 normal=normalize(unity_ObjectToWorld._m02_m12_m22);
       float incidence=dot(eye,normal);
       float3 d=reflect(-eye,normal);
       float f=pow(1-saturate(abs(incidence)),5);
       float exterior=step(0,incidence);
       float horizon=smoothstep(-.007,.014,d.y);
       float3 rim=MarineRim(d,_BorisSun);
       float3 upper=AirTint(lerp(float3(.099,.083,.167),float3(.109,.28,.53),_BorisSky.x));
       float3 sky=lerp(rim,upper,smoothstep(0,.34,d.y));
       float3 sea=lerp(.71*rim,.24*upper,smoothstep(.0,.087,-d.y));
       float ripple=sin(1080*d.y+sin(d.x*96+_Time.y*1.17)*1.6);
       float path=exp(-abs(d.x-_BorisSun.x)*33)*saturate(_BorisSun.y*42)*(1-_BorisSky.z)*smoothstep(0,.14,_BorisSun.z);
       float3 sunTint=float3(1,.42,.105)*path*(1-.9*_BorisCloudShadow);
       sky+=sunTint*(.22+5*exp(-111*abs(d.y-_BorisSun.y)));
       sea+=sunTint*(.22+.2*ripple)*exp(-6*abs(d.y));
       float3 outside=MarineVeil(d,lerp(sea,sky,horizon));
       float3 col=lerp(float3(.087,.066,.052),outside,exterior);
       float tint=lerp(.014,.087,exterior)+f*.68;
       float3 reflected=0;
       float3 wetGlow=0;
       half4 furniture=0;
       [branch] if(i.world.x<-6.9)
       {
           // C-06. The deep upper reveal shades the weathered laminated pane.
           // Keep the horizon visible at grazing angles without obscuring the tool.
           float2 glass=i.world.xy-float2(-8.87,1.68);
           float border=min(.587-abs(glass.x),.522-abs(glass.y));
           float salt=(1-smoothstep(.006,.105,border))*(.29+.71*hash21(floor(glass*float2(145,68))));
           float fade=MarineTransmission(distance(i.world,_WorldSpaceCameraPos),i.world);
           float2 lamp=glass-float2(.263,.43);
           float2 tool=i.world.xy-_BorisAssembly.xy;
           float halo=.11*exp2(-27*dot(lamp,lamp))+.027*exp2(-29*dot(tool,tool))*_BorisAssembly.w;
           tint=.024+.275*f+.044*salt;
           reflected=fade*(halo*float3(1,.53,.177)+.012*salt*float3(.85,.86,.91));
           col=lerp(MarineVeil(-eye,rim),col*.73,fade);
       }
       if(exterior<.5 && i.world.x>-6.9)
       {
           float low=max(_BorisSky.y,.54*_BorisSky.z);
           float room=max(_BorisRoom.x,_BorisRoom.y);
           col=lerp(float3(.012,.017,.024),float3(.093,.068,.053),room);
           // Only the diffuse veil recedes. Keep the reflected fittings,
           // room lights and wet glass tied to the actual light circuits.
           float clearNight=TwilightWeight(_BorisSun)*NightDepth(_BorisSun)*(1-_BorisCoast.z);
           col*=1-.91*clearNight;
           tint+=.024*low*room*(1-clearNight);
           float3 lamps=RoomLights(i.world,d);
           reflected=lamps*(.011+.057*low+.034*f);
           if(_BorisReflectionRect.z>0)
           {
               float2 uv=.5+.5*(i.world.xy-_BorisReflectionRect.xy)*_BorisReflectionRect.zw;
               float2 texel=.64/float2(512,208);
               // Slightly diffuse the small secondary image in the old glass.
               furniture=.25*(ReflectionSample(uv+texel)+ReflectionSample(uv-texel)
                   +ReflectionSample(uv+texel*float2(1,-1))+ReflectionSample(uv+texel*float2(-1,1)));
               float edge=max(abs(uv.x-.5),abs(uv.y-.5));
               furniture*=smoothstep(.12,.94,_BorisSky.y)*_BorisRoom.z*room*
                   (.054+.046*f)*(1-smoothstep(.46,.5,edge))*smoothstep(.92,.999,abs(normal.z));
           }
           // Droplets close to the mirror image catch a broader, softer
           // reflection. Respect the actual circuits and curtain travel.
           wetGlow=lamps*low;
       }
       float4 rain=0;
       float3 refracted=0;
       float bent=0;
       [branch] if(_BorisRain.w+_BorisWinter.x>.001)
       {
           rain=GlassWater(i.local);
           bent=GlassRefraction(i.pos,i.world,eye,rain.zw,refracted);
       }
       float3 light=lerp(float3(.51,.68,.83),float3(1,.525,.21),_BorisRoom.w)*(1-.81*_BorisSky.y)
           +float3(1,.64,.27)*_BorisCoast.y+float3(.43,.64,.89)*_BorisAir.w;
       float weight=tint+rain.x+rain.y+reflected.r+furniture.a+bent;
       float3 radiance=col*tint+rain.x*float3(.016,.026,.043)*(1-.8*_BorisSky.y)+refracted*bent
           +(light+wetGlow*.54)*rain.y+reflected*(1+2*rain.y)+furniture.rgb;
       return half4(radiance/max(weight,.001),saturate(weight));
   }
   ENDHLSL
  }
 }
}
