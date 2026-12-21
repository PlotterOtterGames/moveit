// Boks!'s effects (2026-12-16): the burst, streaks, sparks, sweat, trails, rings and the lines over the screen, all plain
// coloured triangles in one mesh (RingFx.cs): no textures, nothing worked out per pixel. A vertex's colour as designed (sRGB
// numbers) with its alpha; uv.x = how much it adds light instead of covering (0 paint .. 1 glow).
Shader "Tundu/RingFx"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+100" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 colour : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                half3 rgb = v.colour.rgb * v.colour.rgb * (v.colour.rgb * 0.305h + 0.695h);  // sRGB to linear, near enough
                o.colour = half4(rgb * v.colour.a, v.colour.a * (1.0h - (half)v.uv.x));
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return i.colour; }
            ENDHLSL
        }
    }
}
