// Boks!'s boxers, gloves, posts and ropes (2026-12-17), after how Wii Sports lights its own: no lights at all, one read of a
// small picture of a ball (ring_light.png, tools/ring/light.py) by which way the surface faces the eye: R how lit, G a soft
// sheen, B the arena's lamps and the canvas mirrored, A the edge. The look-up is worked out at the corners; a pixel costs one
// read, two with a painted face (_DECAL). A corner's colour: sRGB numbers; its alpha = how much of the material's colour it takes.
// The person's own see-through boxer: the same with _BaseColor.a under 1, after a pass that only writes depth (RingDepth).
Shader "Tundu/RingShine"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Dark ("Its shade (linear)", Vector) = (0.3, 0.3, 0.35, 0)
        _Shine ("Sheen, gloss, edge", Vector) = (0.1, 0, 0, 0)
        [NoScaleOffset] _Ball ("The light ball", 2D) = "gray" {}
        [Toggle(_DECAL)] _UseDecal ("A painted face", Float) = 0
        [NoScaleOffset] _Decal ("Faces", 2D) = "black" {}
        _Tile ("The face's tile: scale, offset", Vector) = (1, 1, 0, 0)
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
            #pragma shader_feature_local _DECAL
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RingCommon.hlsl"

            TEXTURE2D(_Ball); SAMPLER(sampler_Ball);
            TEXTURE2D(_Decal); SAMPLER(sampler_Decal);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Dark, _Shine;
                float4 _Tile;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 colour : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 colour : COLOR;
            #if _DECAL
                float4 ball : TEXCOORD0;
            #else
                float2 ball : TEXCOORD0;
            #endif
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.colour = ToLinear(v.colour.rgb) * lerp(half3(1, 1, 1), _BaseColor.rgb, v.colour.a);
                // the ball as the eye sees it from here: the same light at the middle of the picture and at its sides
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldNormal(v.normalOS)));
                float3 e = normalize(TransformWorldToView(world));
                float3 c = cross(e, n);
                o.ball.xy = float2(-c.y, c.x) * 0.49 + 0.5;
            #if _DECAL
                o.ball.zw = v.uv * _Tile.xy + _Tile.zw;
            #endif
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_Ball, sampler_Ball, i.ball.xy);
                half3 base = i.colour;
            #if _DECAL
                half4 d = SAMPLE_TEXTURE2D(_Decal, sampler_Decal, i.ball.zw);
                base = lerp(base, d.rgb, d.a);
            #endif
                half3 lit = base * lerp(_Dark.rgb, half3(1.06h, 1.05h, 1.02h), m.r);
                half shine = m.g * _Shine.x + m.b * _Shine.y + m.a * _Shine.z;
                // (see-through, the body thins out but its shine doesn't)
                return half4(lit * _BaseColor.a + shine * half3(1.0h, 0.99h, 0.97h), _BaseColor.a);
            }
            ENDHLSL
        }
        // (no depth or shadow passes: the game has no shadows and no depth texture)
    }
}
