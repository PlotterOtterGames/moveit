// Boks!'s canvas, hall, lamps and people (2026-12-17): the light is painted into the corners' colours (art/ring/arena.py), so a
// pixel is one colour; the people read their small faces (_PEOPLE: alpha = the light on them; uv2 = when each moves, and
// which part: 0.5 the body, 1 the head, 2 a hand) and hop as _RingCheer (how worked up they are, 0..1) rises. The lamps add.
Shader "Tundu/RingHall"
{
    Properties
    {
        [Toggle(_PEOPLE)] _People ("People", Float) = 0
        [NoScaleOffset] _Decal ("Faces", 2D) = "black" {}
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Source", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Target", Float) = 0
        [Toggle] _ZWrite ("Depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _PEOPLE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RingCommon.hlsl"

            TEXTURE2D(_Decal); SAMPLER(sampler_Decal);
            CBUFFER_START(UnityPerMaterial)
                half4 _None;
            CBUFFER_END
            float _RingCheer, _RingClock;

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 colour : COLOR;
            #if _PEOPLE
                float2 uv : TEXCOORD0;
                float2 who : TEXCOORD1;
            #endif
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 colour : COLOR;
            #if _PEOPLE
                float2 uv : TEXCOORD0;
            #endif
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                o.colour = half4(ToLinear(v.colour.rgb), v.colour.a);
            #if _PEOPLE
                // each in its own time: a sway always, hops the louder it gets, the hands up and waving with them
                float own = v.who.x * 6.2832;
                float hop = abs(sin(_RingClock * (4.2 + v.who.x * 1.6) + own * 3.0));
                float beat = sin(_RingClock * (1.5 + v.who.x) + own);
                float much = saturate(_RingCheer * 1.7 - v.who.x * 0.6);
                world.y += hop * much * 0.34 + beat * 0.018 * v.who.y;
                if (v.who.y > 1.5) world.y += much * 0.42 + (0.05 + 0.10 * much) * sin(_RingClock * 9.0 + own * 5.0 + world.x * 9.0);
                o.uv = v.uv;
                o.colour.a = ToLinear(v.colour.aaa).r;
            #endif
                o.positionCS = TransformWorldToHClip(world);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 c = i.colour.rgb;
            #if _PEOPLE
                half4 d = SAMPLE_TEXTURE2D(_Decal, sampler_Decal, i.uv);
                c = lerp(c, d.rgb * i.colour.a, d.a);
            #endif
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
