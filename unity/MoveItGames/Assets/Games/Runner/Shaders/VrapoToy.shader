// Dino (2026-12-23): no lamps: one read of a small picture of a ball (tools/vrapo/light.py: R how lit, G a soft sheen, B what shines, A the rim) by which
// way the surface faces the eye, as Dueli!'s people. His mesh (art/vrapo/export.py, the same Vishu! and Gara! draw with Tundu/Hero): colour linear, alpha how open;
// uv: how glossy, how much it glows (the glint in his eye).
Shader "Tundu/VrapoToy"
{
    Properties
    {
        [NoScaleOffset] _Ball ("The light ball", 2D) = "gray" {}
        _Flash ("White of a bump", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VrapoCommon.hlsl"
            TEXTURE2D(_Ball); SAMPLER(sampler_Ball);
            CBUFFER_START(UnityPerMaterial)
                half _Flash;
            CBUFFER_END

            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; half4 colour : COLOR; half2 shine : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; half4 dark : TEXCOORD1; float3 ball : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                o.cs = TransformWorldToHClip(Falling(w));
                half3 lit = v.colour.rgb * _VrapoTint.rgb;
                o.colour = half4(lerp(lit, v.colour.rgb, v.shine.y), v.shine.x);
                // the shade: a deeper, cooler version of the colour; darker still where he folds
                o.dark = half4(lit * half3(0.27h, 0.34h, 0.52h), v.colour.a);
                o.dark.rgb = lerp(o.dark.rgb, v.colour.rgb, v.shine.y);
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldNormal(v.normal)));
                float3 e = normalize(TransformWorldToView(w));
                float3 c = cross(e, n);
                o.ball = float3(float2(-c.y, c.x) * 0.49 + 0.5, 0);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_Ball, sampler_Ball, i.ball.xy);
                half3 c = lerp(i.dark.rgb, i.colour.rgb, m.r * i.dark.a) + (m.g * 0.07h + m.b * i.colour.a + m.a * half3(0.52h, 0.48h, 0.37h)) * i.dark.a * _VrapoTint.rgb;
                return half4(lerp(c, half3(1, 1, 1), _Flash), 1);
            }
            ENDHLSL
        }
    }
}
