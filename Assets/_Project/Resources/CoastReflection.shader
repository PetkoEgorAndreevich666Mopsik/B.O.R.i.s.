Shader "Hidden/BORis/Reflected workshop"
{
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Cull Off ZTest LEqual ZWrite On
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _BorisVirtualEye, _BorisReflectionRect, _BorisReflectionPaint, _BorisRoom;
   struct V { float4 pos:SV_POSITION; half3 color:TEXCOORD0; };
   V Vert(float3 pos:POSITION,float3 normal:NORMAL)
   {
       V o;
       float3 world=TransformObjectToWorld(pos);
       float3 n=TransformObjectToWorldNormal(normal);
       // Off-axis projection from the reflected eye through z=3. Retain
       // homogeneous depth so silhouettes occlude one another naturally.
       float depth=_BorisVirtualEye.z-world.z;
       float2 pane=(_BorisVirtualEye.xy-_BorisReflectionRect.xy)*depth+
           (world.xy-_BorisVirtualEye.xy)*_BorisVirtualEye.w;
       o.pos=float4(pane*_BorisReflectionRect.zw,0,depth);
       #if UNITY_UV_STARTS_AT_TOP
           o.pos.y=-o.pos.y;
       #endif
       #if UNITY_REVERSED_Z
           o.pos.z=.5;
       #else
           o.pos.z=depth-1;
       #endif
       float3 delta=float3(.715,2.818,-2.061)-world;
       float diffuse=.38+.62*saturate(dot(n,normalize(float3(-.28,.84,.54))));
       float pendant=(.29+.71*saturate(dot(n,normalize(delta))))/(1+.32*dot(delta,delta));
       float3 light=_BorisRoom.x*diffuse*float3(.46,.36,.275)+
           _BorisRoom.y*pendant*float3(1,.62,.34);
       o.color=(.064+.84*_BorisReflectionPaint.rgb)*light+
           _BorisReflectionPaint.a*float3(.035,.57,.61);
       return o;
   }
   half4 Frag(V i):SV_Target { return half4(i.color,1); }
   ENDHLSL
  }
 }
}
