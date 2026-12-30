Shader "Hidden/BORis/Cloud light"
{
    Properties
    {
        _MainTex("Transmission",2D)="white" {}
        _CloudVolume("Cloud density",3D)="white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct Vertex { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
        Vertex vert(float3 pos:POSITION, float2 uv:TEXCOORD0)
        {
            Vertex o;
            o.pos=TransformObjectToHClip(pos);
            o.uv=uv;
            return o;
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment trace
            TEXTURE3D(_CloudVolume); SAMPLER(sampler_CloudVolume);
            float4 _BorisSky, _BorisMoon, _BorisAir, _BorisCoast;
            float3 _BorisSun, _Center, _Across, _Up;
            float _Lunar;
            // At the solar disc only the overhead layer casts a shadow.
            static const float4 _BorisCumulusScale=0;
            #include "../Art/CoastalSky.hlsl"
            float4 trace(Vertex i):SV_Target
            {
                float3 origin=_Center+_Across*(i.uv.x-.5)+_Up*(i.uv.y-.5);
                float morning=smoothstep(.02,.195,sun.y)*smoothstep(.05,.6,-sun.z);
                float3 scatter;
                float high,belt;
                float3 dir=sun;
                if(_Lunar>.5)
                {
                    origin=_Center;
                    float3 axis=_BorisMoon.xyz;
                    float3 right=normalize(cross(NorthPole,axis));
                    float2 shift=(i.uv-.5)*1.76*LunarRadius;
                    dir=normalize(axis+right*shift.x+cross(axis,right)*shift.y);
                }
                float trans=cloudBank(origin,dir,morning,1,0,0,scatter,high,belt);
                if(_Lunar>.5) trans=NightTransmission(dir.y,trans,high);
                return trans.xxxx;
            }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment penumbra
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Strength;
            // Sample the footprint of the solar disc, including a little light
            // from the thin bright cloud edge. Fade to clear outside the room.
            float4 penumbra(Vertex i):SV_Target
            {
                float2 uv=i.uv;
                float t=0;
                [unroll] for(int x=-1;x<=1;x++)
                [unroll] for(int y=-1;y<=1;y++)
                    t+=SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,uv+float2(x,y)*.034,1).r;
                float edge=max(abs(uv.x-.5),abs(uv.y-.5));
                float shade=(1-smoothstep(.30,.48,edge))*(1-smoothstep(.01,.55,t/9));
                return (1-_Strength*shade).xxxx;
            }
            ENDHLSL
        }
    }
}
