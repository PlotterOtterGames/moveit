// Shpata!'s portraits put into one texture for the HUD's batch (2026-11-25): a fighter's face (SwordPortraits' render
// texture, drawn by its own camera) cut round with a soft edge into its place in the atlas (drawn with GL in a viewport
// of the atlas, Blend Off: the atlas keeps the face's alpha). The atlas is an sRGB texture: the colour goes in linear and
// is encoded as it is written; the batch decodes it and takes it back to sRGB (TunduHudBatch). The faces show in the HUD
// in their true colours on the box too (IMGUI's Graphics.DrawTexture drew them pale there: Tundu/Portrait's sample taken
// to sRGB and then encoded again by the box's screen).
Shader "Hidden/Tundu/PortraitAtlas"
{
    Properties
    {
        _MainTex ("Portrait", 2D) = "white" {}
        _Edge ("Edge Softness", Range(0.001, 0.2)) = 0.02
        _Radius ("Radius (share of the half size)", Range(0.5, 1)) = 0.98
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend Off
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _Edge, _Radius;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float d = length(i.uv - 0.5) * 2.0 / _Radius;
                half round = saturate((1.0 - d) / _Edge);
                // the clear background stays clear; the face's own alpha kept (straight, not premultiplied)
                return half4(c.rgb, saturate(c.a) * round);
            }
            ENDHLSL
        }
    }
}
