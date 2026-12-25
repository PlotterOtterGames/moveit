// Boks!'s three places (2026-12-25): their light is worked out beforehand (art/boks/bake.py), the big flat things in one picture, all else
// in the corners' colours (whose place in the picture is white): a pixel is one read and nothing more. _PEOPLE: the ones who watch, their
// painted faces instead of the picture (alpha = the light there; TEXCOORD1 = when each moves, and which part: 0.5 the body, 1 the head,
// 2 a hand); they sway, and hop as _RingCheer (how worked up they are, 0..1) rises.
Shader "Tundu/RingPlace"
{
    Properties
    {
        [Toggle(_PEOPLE)] _People ("People", Float) = 0
        [NoScaleOffset] _Picture ("Picture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _PEOPLE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RingCommon.hlsl"

            TEXTURE2D(_Picture); SAMPLER(sampler_Picture);
            CBUFFER_START(UnityPerMaterial)
                half4 _None;
            CBUFFER_END
            float _RingCheer, _RingClock;

            struct Attributes { float4 at : POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; float2 who : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.at.xyz);
                o.colour = half4(ToLinear(v.colour.rgb), 1);
                o.uv = v.uv;
            #if _PEOPLE
                float own = v.who.x * 6.2832;
                float hop = abs(sin(_RingClock * (4.2 + v.who.x * 1.6) + own * 3.0));
                float beat = sin(_RingClock * (1.5 + v.who.x) + own);
                float much = saturate(_RingCheer * 1.7 - v.who.x * 0.6);
                world.y += hop * much * 0.22 + beat * 0.014 * v.who.y;
                if (v.who.y > 1.5) world.y += much * 0.34 + (0.03 + 0.08 * much) * sin(_RingClock * 9.0 + own * 5.0 + world.x * 9.0);
                o.colour.a = ToLinear(v.colour.aaa).r;
            #endif
                o.positionCS = TransformWorldToHClip(world);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 d = SAMPLE_TEXTURE2D(_Picture, sampler_Picture, i.uv);
            #if _PEOPLE
                return half4(lerp(i.colour.rgb, d.rgb * i.colour.a, d.a), 1);
            #else
                return half4(i.colour.rgb * d.rgb, 1);
            #endif
            }
            ENDHLSL
        }
    }
}
