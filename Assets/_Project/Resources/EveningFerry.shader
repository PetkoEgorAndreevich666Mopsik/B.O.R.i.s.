Shader "BORis/Evening Ferry"
{
    Properties
    {
        [HideInInspector] _Passage ("Position, time, visibility", Vector) = (0,290,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Passage; // centre XZ, seconds, visibility in the channel
            CBUFFER_END
            float4 _BorisSky;
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 aboard : TEXCOORD2;
                half4 tint : COLOR;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, half4 tint : COLOR)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.clipPos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.aboard = position.xy;
                o.tint = tint;
                return o;
            }
            half4 Water(float2 p)
            {
                float t = _Passage.z;
                float2 d = p - _Passage.xy;
                float2 eye = _WorldSpaceCameraPos.xz;
                float ray = (p.y - eye.y) / (_Passage.y - eye.y);
                float x = (p.x - eye.x) / ray + eye.x - _Passage.x;
                // Grazing incidence compresses each crest into a horizontal dash.
                float wave = sin(.074*p.y + .83*t + .35*sin(.38*p.x+.45*t));
                float detail = sin(p.y*.19 - .72*t + p.x*.07);
                float scatter = smoothstep(.14, .91, .56*wave + .44*detail);
                float streaks = saturate(.58 + .45*sin(x*.35 + wave*3) * sin(x*.55 + t + detail));
                float reflection = saturate(1-abs(x+2)/27) * smoothstep(.13,.56,ray)
                    * (1-smoothstep(.91,1,ray)) * scatter * streaks;
                float trail = saturate((-d.x - 21)/75);
                float foam = saturate(1 - abs(d.y+.105*d.x+6+10*trail+wave)/(4+8*trail))
                    * (1-trail) * (1-smoothstep(17,28,d.x)) * (.36+.57*scatter);
                float opacity = max(.24*foam, .36*reflection) * _Passage.w * (1-.51*_BorisSky.z);
                clip(opacity - .003);
                return half4(lerp(float3(.55,.27,.095),float3(.22,.24,.32),step(reflection,foam)), opacity);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                if (i.tint.a < .1) return Water(i.world.xz);
                float night = _BorisSky.y, storm = _BorisSky.z;
                float lamp = 1-step(.8, i.tint.a);
                float light = saturate(dot(i.normal, float3(-.62,.65,-.44)));
                float3 ambient = lerp(float3(.55,.54,.69),float3(.08,.11,.22),night);
                float3 colour = i.tint.rgb * (ambient + float3(.49,.23,.10) * light * (1-night));
                // Between the ferry and the terrace the air takes on the
                // colour of the horizon. The white paint recedes with it.
                float3 fog = lerp(float3(.28,.225,.31),float3(.017,.024,.074),night);
                fog += float3(.028,.016,.009)*smoothstep(5,22,i.aboard.y)*(1-.8*storm);
                float mist = saturate(.56 + .16*storm + .25*(1-_Passage.w));
                colour = lerp(colour, fog, mist);

                // A soft pool of tungsten light along each saloon. Vary the
                // cabin lights in ship space, never in screen space or time.
                float2 deck = (i.aboard - float2(-22.77,7.86)) / float2(2.16,3.87);
                float2 cabin = floor(deck + .5);
                float brightness = .5 + .5*sin(dot(cabin, float2(4.21, 9.52)));
                float spill = exp2(-8*pow(abs(deck.y-clamp(cabin.y,0,1)),2))
                    * (1-smoothstep(17,24,abs(i.aboard.x+2)));
                float transmission = (1-.47*storm) * (.72+.28*_Passage.w);
                colour += float3(.050,.021,.006) * spill * transmission;
                colour += i.tint.rgb * float3(1,.82,.55) * lamp * transmission
                    * (.115 + .265*brightness) * lerp(.37,1,smoothstep(4,6,i.aboard.y));
                return half4(colour, _Passage.w);
            }
            ENDHLSL
        }
    }
}
