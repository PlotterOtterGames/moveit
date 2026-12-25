// What moves on the ride (car, balloons, bars, boards, wheel, carousel; togame.py): one read of a small picture of a ball by which way the surface faces the eye (tools/volley/light.py:
// R how lit, G a soft sheen, B the sun and the sky mirrored), as the people beside it. _Tint: a balloon's colour.
Shader "Tundu/RideToy"
{
    Properties
    {
        [NoScaleOffset] _Ball ("The light ball", 2D) = "gray" {}
        _Tint ("Its colour", Color) = (1, 1, 1, 1)
        _Own ("How much of the tent's dark it doesn't take", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RideCommon.hlsl"
            TEXTURE2D(_Ball); SAMPLER(sampler_Ball);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Own;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; half4 normal : NORMAL; half4 colour : COLOR; half4 light : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; half4 shade : TEXCOORD1; float2 ball : TEXCOORD0; half4 air : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                o.cs = TransformWorldToHClip(w);
                half3 tint = lerp(_RideTint.rgb, 1.0h, _Own);
                half3 c = v.colour.rgb * v.colour.rgb * lerp(_Tint.rgb, 1.0h, v.light.y) * tint;       // (light.y: it keeps its own colour, a board's outline)
                half open = 0.45h + 0.55h * v.light.x;
                o.colour = half4(c * (0.6h + 0.4h * open), v.light.z * open);
                // (its shade: deeper, a little cooler)
                o.shade = half4(c * half3(0.36h, 0.36h, 0.47h) * open, 0);
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldDir(v.normal.xyz)));
                float3 e = normalize(TransformWorldToView(w));
                float3 t = cross(e, n);
                o.ball = float2(-t.y, t.x) * 0.49 + 0.5;
                o.air.a = RideHazy(w);
                o.air.rgb = RideAir(w) * o.air.a;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_Ball, sampler_Ball, i.ball);
                half3 c = lerp(i.shade.rgb, i.colour.rgb * half3(1.10h, 1.07h, 1.02h), m.r) + (m.g * 0.10h + m.b * 0.8h) * i.colour.a;
                return half4(c * (1.0h - i.air.a) + i.air.rgb, 1);
            }
            ENDHLSL
        }
    }
}
