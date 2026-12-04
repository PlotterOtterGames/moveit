// IMGUI's pictures drawn as one mesh (HudBatch): images from a game's interface sheet and shapes (rounded panels, frame
// rings) from a small second texture, words from a font's texture (its alpha: a glyph's coverage), each quad saying which
// (uv.z: 0, 1, 2). Drawn inside OnGUI like IMGUI's own pieces: the texture's sample times the vertex colour, blended the
// same way, so a picture shows its texture's colours times the colour it's given (a tint, a word's colour) wherever it's
// drawn. Where it's drawn (2026-11-21):
//   - the editor, and the box with its screen's encode switched off for the batch (HudBatch.GammaBlend): nothing is
//     encoded on the way out and translucent pieces blend in gamma, but an sRGB texture's sample still comes decoded, so
//     the sample goes back to sRGB here (as sampled, Pikturo!'s wood (223, 163, 101) showed as (182, 90, 32)); the colour
//     as given (taken to linear, Pikturo!'s ink (59, 38, 71) showed as (11, 5, 16)). _SrgbScreen 0.
//   - the box where the GPU can't switch the encode off (HudBatch.SrgbScreen without GammaBlend: _SrgbScreen 1): an sRGB
//     screen that encodes what it's written; the decoded sample comes out as it is; the colour goes in linear (written
//     as given, Pikturo!'s red paint dollop came out salmon pink, 2026-11-20; IMGUI does that for a label's colour there,
//     not for a picture's tint). Translucent pieces blend in linear: dark panels over bright scenes come out lighter.
// The colour is converted per vertex, from its 8 bits (a linear colour stored in 8 bits would lose dark tints' levels).
// Every texture the batch reads is sRGB (the games' sheets, Gara!'s and Vishu!'s runtime ones, a font's alpha).
// The sample's way back to sRGB (three pow() a pixel) costs nothing measurable on the box: Vishu!'s HUD, much of the
// screen, ran the same with it and without (PerfLab hudgamma=0) at the hot box's 200 MHz (2026-11-24).
Shader "Hidden/Tundu/HudBatch"
{
    Properties
    {
        _MainTex ("Interface sheet", 2D) = "white" {}
        _ShapeTex ("Shapes", 2D) = "white" {}
        _FontTex ("Font", 2D) = "white" {}
        [HideInInspector] _SrgbScreen ("Drawn into an sRGB screen that encodes it (the box without GammaBlend)", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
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
            TEXTURE2D(_ShapeTex);
            SAMPLER(sampler_ShapeTex);
            TEXTURE2D(_FontTex);
            SAMPLER(sampler_FontTex);
            float _SrgbScreen;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 uv : TEXCOORD0;
                float4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                float3 c = v.color.rgb;
                // the box with the encode on: the colour to linear, the sRGB curve as Color.linear (alpha stays: it isn't
                // encoded)
                if (_SrgbScreen > 0.5) c = c <= 0.04045 ? c / 12.92 : pow((c + 0.055) / 1.055, 2.4);
                o.color = half4(c, v.color.a);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t;
                // one texture per quad: a branch, not three samples
                if (i.uv.z < 0.5) t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy);
                else if (i.uv.z < 1.5) t = SAMPLE_TEXTURE2D(_ShapeTex, sampler_ShapeTex, i.uv.xy);
                else return half4(i.color.rgb, i.color.a * SAMPLE_TEXTURE2D(_FontTex, sampler_FontTex, i.uv.xy).a);
                // the editor and the box in gamma: the decoded sample back to sRGB (nothing encodes it on the way out)
                if (_SrgbScreen < 0.5)
                {
                    float3 s = t.rgb;
                    t.rgb = s <= 0.0031308 ? s * 12.92 : 1.055 * pow(s, 1.0 / 2.4) - 0.055;
                }
                return t * i.color;
            }
            ENDHLSL
        }
    }
}
