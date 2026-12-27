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
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _BorisSky, _BorisAir, _BorisCoast;
   float3 _BorisSun;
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
       float2 q=frac(uv)-.265-.47*float2(k,hash21(id+13));
       float r=.028+.066*k;
       float width=clamp(fwidth(p.x)*scale*.69,.007,.16);
       float trail=saturate(speed)*(1-smoothstep(.0,.031,abs(q.x+.006*sin(27*q.y))))*
                   smoothstep(.0,.11,q.y)*(1-smoothstep(.11,.36,q.y));
       q.x*=1+saturate(speed)*smoothstep(.0,.15,q.y)*1.3;
       q.y*=lerp(1,.54,saturate(speed));
       float body=1-smoothstep(r-width,r+width,length(q));
       float mask=smoothstep(.42,.86,k)*saturate(r/width);
       float kick=1-smoothstep(.012,.043+width,length(q-float2(-.35,-.46)*r));
       return float2(.28*body+.13*trail,body*(.57*kick+.17*smoothstep(.71,1,length(q)/r)))*mask;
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
       float path=exp(-abs(d.x-_BorisSun.x)*33)*saturate(_BorisSun.y*42)*(1-_BorisSky.z);
       float3 sunTint=float3(1,.42,.105)*path;
       sky+=sunTint*(.22+5*exp(-111*abs(d.y-_BorisSun.y)));
       sea+=sunTint*(.22+.2*ripple)*exp(-6*abs(d.y));
       float3 outside=lerp(lerp(sea,sky,horizon),MarineFog(),_BorisCoast.z);
       float3 col=lerp(float3(.087,.066,.052),outside,exterior);
       float tint=lerp(.014,.087,exterior)+f*.68;
       if(i.world.x<-6.9)tint*=.31;
       float wet=_BorisAir.x*(1-.88*_BorisAir.y);
       float2 rain=0;
       if(wet>.001) rain=wet*(drops(i.local,39,0)+drops(i.local+17,18,1.95));
       float3 light=float3(.51,.68,.83)*(1-.81*_BorisSky.y)+float3(1,.64,.27)*_BorisCoast.y;
       float weight=tint+rain.x+rain.y;
       return half4((col*tint+rain.x*float3(.029,.049,.068)+light*rain.y)/max(weight,.001),saturate(weight));
   }
   ENDHLSL
  }
 }
}
