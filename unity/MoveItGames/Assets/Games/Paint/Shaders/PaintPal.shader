// Pikturo!'s character (2026-12-24, art/paint/pal.blend) and its light, as Dino's (Tundu/VrapoToy): no lamps, one read of a small picture of a ball
// (tools/paint/hud_art.py: R how lit, G a soft sheen, B the window mirrored in lacquer and eyes, A the rim) by which way the surface faces the eye.
// Its mesh: colour linear, alpha how much of the paint is on it (the tip of its hair); uv: how glossy, how much it glows (the glint in its eye).
// Drawn after the room, the paper and the painting, which leave no depth.
Shader "Tundu/PaintPal"
{
    Properties
    {
        [NoScaleOffset] _Ball ("The light ball", 2D) = "gray" {}
        _Paint ("The paint on its hair", Color) = (1, 0.35, 0.31, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+50" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Ball); SAMPLER(sampler_Ball);
            CBUFFER_START(UnityPerMaterial)
                half4 _Paint;
            CBUFFER_END

            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; half4 colour : COLOR; half2 shine : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; half4 dark : TEXCOORD1; float2 ball : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.cs = TransformObjectToHClip(v.at.xyz);
                half3 c = lerp(v.colour.rgb, _Paint.rgb, v.colour.a);
                o.colour = half4(c, v.shine.x);
                // the shade: a deeper, warmer version of the colour (the room's own light); what glows has none
                o.dark = half4(lerp(c * half3(0.40h, 0.36h, 0.42h), c, v.shine.y), 1.0h - v.shine.y);
                // (seen straight on by an orthographic camera: the way to the eye is the same everywhere)
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldNormal(v.normal)));
                o.ball = n.xy * 0.49 + 0.5;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_Ball, sampler_Ball, i.ball);
                half3 c = lerp(i.dark.rgb, i.colour.rgb, m.r) + (m.g * 0.05h + m.b * i.colour.a * 0.85h + m.a * half3(0.30h, 0.27h, 0.22h)) * i.dark.a;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
