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
   float4 _BorisReflectionRect;
   TEXTURE2D(_BorisReflection); SAMPLER(sampler_BorisReflection);
   float3 _BorisSun;
   float _BorisCloudShadow;
   #include "../Art/MarineAir.hlsl"
   struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float2 local:TEXCOORD1;};
   V Vert(float3 p:POSITION)
   {
       V o;
       o.world=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.world);
       o.local=p.xy*float2(length(unity_ObjectToWorld._m00_m10_m20),length(unity_ObjectToWorld._m01_m11_m21));return o;
   }
   float hash21(float2 p)
   {
       float3 q=frac(p.xyx*float3(.1031,.11369,.13787));
       q+=dot(q,q.yzx+19.19);return frac((q.x+q.y)*q.z);
   }
   // Distances are in pane metres. Each rivulet keeps its own vertical track.
   float2 drops(float2 p,float scale,float speed)
   {
       float2 uv=p*scale;
       float lane=hash21(floor(uv.xx));
       float t=_Time.y*speed;
       uv.y+=t*(.29+lane)+.17*sin(t*1.6+lane*56);
       float2 id=floor(uv);
       float k=hash21(id);
       float2 q=frac(uv)-.224-.552*float2(hash21(id+5.6),hash21(id+13));
       float r=.021+.068*k*k;
       float width=clamp(fwidth(p.x)*scale*.69,.007,.16);
       float trail=saturate(speed)*(1-smoothstep(.0,.031,abs(q.x+.006*sin(27*q.y))))*
                   smoothstep(.0,.11,q.y)*(1-smoothstep(.11,.36,q.y));
       q.x*=1+saturate(speed)*smoothstep(.0,.15,q.y)*1.3;
       q.y*=lerp(1,.54,saturate(speed));
       float body=1-smoothstep(r-width,r+width,length(q));
       float mask=smoothstep(.32,.84,k)*saturate(r/width);
       float kick=1-smoothstep(.006,.024+width,length(q-float2(-.35,-.46)*r));
       float rim=smoothstep(.63,.94,length(q)/r)*saturate(.42+.59*q.y/r);
       return float2(.22*body+.12*trail,body*(.45*kick+.24*rim))*mask;
   }

   // A few heavy drops find a channel. The path is fixed on the pane
   // while the meniscus moves down and the thin wake dries behind it.
   float2 runnel(float2 p)
   {
       float lane=floor(p.x*5.6);
       float seed=hash21(float2(lane,13.6));
       float channel=(lane+.18+.64*seed)/5.6;
       float x=p.x-channel-.0029*sin(p.y*23+seed*17)-.0013*sin(p.y*71+lane);
       float y=frac(p.y*.81+_Time.y*(.071+.18*seed)+9.8*seed)-.22;
       float film=smoothstep(-.005,.014,y)*(1-smoothstep(.031,.53,y));
       float w=.00058+.0013*film;
       float px=max(.0001,.75*fwidth(p.x));
       float strength=saturate(w/px)*smoothstep(.26,.81,seed);
       float lobe=length(float2(x,y*.31));
       float head=1-smoothstep(.002-px,.0037+px,lobe);
       float streak=film*(1-smoothstep(w-px,w+px,abs(x)));
       float specular=saturate(.42+.38*x/max(w,px));
       return float2(.14*streak+.22*head,specular*(.19*streak+.36*head))*strength;
   }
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
       float3 d=reflect(-eye,float3(0,0,1));
       float f=pow(1-saturate(abs(eye.z)),5);
       float exterior=step(0,eye.z);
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
       float3 outside=lerp(lerp(sea,sky,horizon),MarineFog(),_BorisCoast.z);
       float3 col=lerp(float3(.087,.066,.052),outside,exterior);
       float tint=lerp(.014,.087,exterior)+f*.68;
       if(i.world.x<-6.9)tint*=.31;
       float3 reflected=0;
       float3 wetGlow=0;
       half4 furniture=0;
       if(exterior<.5 && i.world.x>-6.9)
       {
           float low=max(_BorisSky.y,.54*_BorisSky.z);
           float room=max(_BorisRoom.x,_BorisRoom.y);
           col=lerp(float3(.012,.017,.024),float3(.093,.068,.053),room);
           tint+=.024*low*room;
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
                   (.054+.046*f)*(1-smoothstep(.46,.5,edge));
           }
           // Droplets close to the mirror image catch a broader, softer
           // reflection. Respect the actual circuits and curtain travel.
           wetGlow=lamps*low;
       }
       float wet=_BorisAir.x*(1-.88*_BorisAir.y);
       float2 rain=0;
       if(wet>.001)
       {
           float2 q=i.local;
           float cluster=sin(q.x*6.3+q.y*1.9)*sin(q.y*7.7-q.x*1.5);
           float2 beads=.85*drops(q,34,0)+drops(q+17,16,1.64);
           rain=wet*(beads*(.71+.36*cluster)+runnel(q)*smoothstep(.26,.9,wet));
       }
       float3 light=lerp(float3(.51,.68,.83),float3(1,.525,.21),_BorisRoom.w)*(1-.81*_BorisSky.y)
           +float3(1,.64,.27)*_BorisCoast.y+float3(.43,.64,.89)*_BorisAir.w;
       float weight=tint+rain.x+rain.y+reflected.r+furniture.a;
       float3 radiance=col*tint+rain.x*float3(.029,.049,.068)
           +(light+wetGlow*.54)*rain.y+reflected*(1+2*rain.y)+furniture.rgb;
       return half4(radiance/max(weight,.001),saturate(weight));
   }
   ENDHLSL
  }
 }
}
