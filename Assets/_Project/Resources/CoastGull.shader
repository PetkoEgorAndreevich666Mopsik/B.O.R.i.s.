Shader "BORis/Sea silver"
{
    Properties
    {
        [HideInInspector] _AirCoverage("Distant glide", Range(0,1)) = 0
        [HideInInspector] _ShoreSpecies("Flight rig", Float) = 0
        [HideInInspector] _Remiges("Flight joints", Vector) = (0,0,0,0)
        [HideInInspector] _ShorePelvis("Hip and thigh", Vector) = (0,0,0,0)
        [HideInInspector] _ShoreHock("Hock and shank", Vector) = (0,0,0,0)
        [HideInInspector] _ShoreWeb("Webbed foot", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _GullHead, _GullChest;
            float4 _Remiges;
            float4 _ShorePelvis, _ShoreHock, _ShoreWeb;
            float _ShoreSpecies;
            float _AirCoverage;
        CBUFFER_END
        struct Varyings
        {
            float4 clip : SV_POSITION;
            float3 p : TEXCOORD0;
            centroid half3 n : TEXCOORD1;
            centroid half4 tint : COLOR;
            float3 feather : TEXCOORD2;
        };
        float2 FeatherTurn(float2 p,float2 sc)
        {
            return p*sc.y+float2(-p.y,p.x)*sc.x;
        }
        // Hinge the bones in local space. The same frame drives depth,
        // normals and colour, including the smallest split primary tips.
        void Articulate(inout float3 p,inout float3 n,float2 mask)
        {
            float2 sc;
            float side=sign(p.z);
            float span=abs(p.z);
            bool drying=_ShoreSpecies>1.5;
            if(drying && mask.x>1.5)
            {
                float2 pivot=float2(.007,.162);
                float3 link=_ShorePelvis.xyw;
                if(mask.x>3.5) {pivot=float2(-.021,.011); link=_ShoreWeb.xyz;}
                else if(mask.x>2.5) {pivot=float2(-.054,.077); link=_ShoreHock.xyz;}
                sincos(link.z,sc.x,sc.y);
                p.xy=link.xy+FeatherTurn(p.xy-pivot,sc);
                n.xy=FeatherTurn(n.xy,sc);
                return;
            }
            if(mask.x>.5)
            {
                if(!drying)
                {
                    float wrist=-side*_Remiges.y*smoothstep(.272,.421,span);
                    sincos(wrist,sc.x,sc.y);
                    float2 joint=float2(.054,side*.335);
                    p.yz=joint+FeatherTurn(p.yz-joint,sc);
                    n.yz=FeatherTurn(n.yz,sc);
                }
                float lift=(_Remiges.x+side*_Remiges.w)*smoothstep(.058,.113,span);
                sincos(-side*lift,sc.x,sc.y);
                float2 root=float2(drying ? .344 : 0,side*.075);
                p.yz=root+FeatherTurn(p.yz-root,sc);
                n.yz=FeatherTurn(n.yz,sc);
            }
            else if(mask.y>.5 && drying)
            {
                // The base of the neck remains seated in the shoulders.
                float bend=smoothstep(.415,.611,p.y);
                float2 pivot=float2(.069,.547);
                sincos(bend*_Remiges.z,sc.x,sc.y);
                p.xy=pivot+FeatherTurn(p.xy-pivot,sc);
                n.xy=FeatherTurn(n.xy,sc);
                sincos(bend*_Remiges.y,sc.x,sc.y);
                p.xz=float2(.068,0)+FeatherTurn(p.xz-float2(.068,0),sc);
                n.xz=FeatherTurn(n.xz,sc);
            }
            else if(mask.y>.5)
            {
                sincos(_Remiges.z*smoothstep(.16,.22,-p.x),sc.x,sc.y);
                float2 pivot=float2(-.15,-.01);
                p.xy=pivot+FeatherTurn(p.xy-pivot,sc);
                n.xy=FeatherTurn(n.xy,sc);
            }
            if(drying)
            {
                sincos(_ShorePelvis.z,sc.x,sc.y);
                p.xy=_ShorePelvis.xy+FeatherTurn(p.xy-float2(.007,.162),sc);
                n.xy=FeatherTurn(n.xy,sc);
            }
        }
        Varyings Vert(float3 p : POSITION, float3 n : NORMAL, half4 tint : COLOR, float3 uv : TEXCOORD0)
        {
            Varyings o;
            if(_ShoreSpecies>.5)
            {
                float3 rest=p;
                Articulate(p,n,uv.xy);
                uv=float3(rest.x,rest.z+.27*rest.y,uv.x==1 ? 1 : 0);
            }
            o.p=TransformObjectToWorld(p);
            o.clip=TransformWorldToHClip(o.p);
            o.n=TransformObjectToWorldNormal(n);
            o.tint=tint;
            o.feather=uv;
            return o;
        }
        // As with the ships, thin out sub-pixel details in the distance.
        // The forward, depth and normal passes must keep the same samples.
        void AirSample(float2 pixel)
        {
            if(_AirCoverage<1)
            {
                float mask=frac(52.982*frac(dot(floor(pixel),float2(.06711056,.00583715))));
                clip(_AirCoverage-max(mask,.0001));
            }
        }
        half4 Depth(Varyings i) : SV_Target
        {
            AirSample(i.clip.xy);
            return half4(SafeNormalize(float3(i.n)),0);
        }
        ENDHLSL
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _BorisSky, _BorisCoast, _BorisAir;
            float3 _BorisSun;
            #include "../Art/MarineAir.hlsl"

            // Broad occlusion under the chin and above the legs follows the pose.
            float Shelter(float3 delta, float radius, float3 n)
            {
                float inv=rsqrt(dot(delta,delta)+.00001);
                return saturate(radius*inv)*saturate(.65+dot(n,delta)*inv);
            }

            float HashBarb(float2 p)
            {
                float3 a=frac(p.xyx*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }

            float Strand(float2 p)
            {
                float2 f=frac(p), q=floor(p);
                f=f*f*(3-2*f);
                return lerp(lerp(HashBarb(q),HashBarb(q+float2(1,0)),f.x),
                            lerp(HashBarb(q+float2(0,1)),HashBarb(q+1),f.x),f.y)-.5;
            }

            // Rest coordinates keep each barb attached through the stroke.
            // Average the finest streaks away before they shimmer in the window.
            half FeatherDetail(float3 uv)
            {
                float width=length(fwidth(uv.xy));
                float fine=1-smoothstep(.0007,.0023,width);
                float soft=1-smoothstep(.002,.007,width);
                if(uv.z>.5)
                {
                    float y=abs(uv.y);
                    float2 barbs=float2(uv.x-1.21*y,uv.y+.13*uv.x);
                    float spine=1-smoothstep(.00016,.00075+width,y);
                    return 1+fine*(.4*Strand(barbs*float2(631,77))+.17*spine)
                           +soft*.26*Strand(barbs*float2(215,41));
                }
                float2 down=float2(uv.x+.43*uv.y,uv.y-.33*uv.x)+.46*uv.z;
                return 1+soft*.14*Strand(down*float2(72,186))+fine*.18*Strand(down*float2(146,590));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                AirSample(i.clip.xy);
                // With MSAA the pixel centre can miss a thin triangle. Keep the
                // highlight exponent positive even on extrapolated edge samples.
                i.tint=saturate(i.tint);
                float3 n=SafeNormalize(float3(i.n));
                float3 v=GetWorldSpaceNormalizeViewDir(i.p);
                float dist=distance(_WorldSpaceCameraPos,i.p);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.p),i.p,half4(1,1,1,1));
                half day=_BorisSky.x, storm=_BorisSky.z, night=_BorisSky.y;
                float chin=Shelter(_GullHead.xyz-i.p,.065,n);
                float breast=Shelter(_GullChest.xyz-i.p,.095,n);
                float ao=(1-.39*chin*chin)*(1-.42*breast*breast);
                half3 sky=lerp(half3(.51,.54,.65),half3(.038,.057,.09),night)*(1-.39*storm);
                half3 bounce=lerp(half3(.178,.134,.117),half3(.034,.025,.021),night);
                half3 ambient=lerp(bounce,sky,saturate(.54+.55*n.y))*lerp(.38,.83,max(day,night));
                half3 light=sun.color*sun.shadowAttenuation;
                half nl=dot(n,sun.direction);
                half nv=saturate(dot(n,v));
                half grazing=pow(1-nv,3);
                half gloss=i.tint.a;
                half down=1-smoothstep(.20,.32,gloss);
                half3 albedo=i.tint.rgb*lerp(1,FeatherDetail(i.feather),down);
                // Less skylight reaches the undersides of the overlapping coverts.
                half vane=step(.5,i.feather.z);
                albedo*=lerp(1,half3(.94,.864,.788),vane);
                // The pale rim of the flight feathers catches the low sun. Keep
                // the dark primaries, eye and beak distinct even against the sky.
                half rim=grazing*saturate(.47+.53*nl)*down;
                half wrapped=saturate(.07+.93*nl);
                half3 diffuse=albedo*(ambient*ao+light*(wrapped*.74+.18*rim));
                half3 h=SafeNormalize(sun.direction+v);
                half sheen=pow(saturate(dot(h,n)),lerp(12,104,gloss))*gloss*gloss;
                half3 colour=diffuse+light*(sheen*.34+rim*.072)+sky*grazing*(.051+.26*gloss);
                half backlit=saturate(-dot(v,sun.direction));
                half dusk=(1-day)*(1-night)*(1-storm)*(1-_BorisCoast.z);
                half fringe=saturate(.61+nl)*pow(1-nv,2.3);
                half3 gold=half3(1,.39,.10)*dusk*backlit;
                // A vane is only a few pixels wide. Keep its bevel from
                // producing a bright dashed outline under the adjacent tier.
                half exposed=lerp(1,.08+.28*saturate(n.y),vane);
                colour+=gold*(.1+.9*sun.shadowAttenuation)*fringe*(2.16+.76*down)*exposed;
                half3 horizon=MarineVeil(-v,MarineRim(-v,_BorisSun));
                float path=exp(-max(dist-7,0)*(.0025+.003*storm))*MarineTransmission(dist,i.p);
                return half4(lerp(horizon,colour,path),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        Pass
        {
            Tags {"LightMode"="DepthOnly"}
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
        Pass
        {
            Tags {"LightMode"="DepthNormalsOnly"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
    }
}
