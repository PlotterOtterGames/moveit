// Cartoon sky for Tundu (URP skybox): a soft gradient from the horizon to the top, a pale band under the horizon,
// and a warm sun glow. Use as RenderSettings.skybox; set the fog colour to _HorizonColor so the world melts into it.
Shader "Tundu/Sky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.36, 0.72, 0.95, 1)
        _HorizonColor ("Horizon", Color) = (0.82, 0.93, 0.96, 1)
        _BottomColor ("Below Horizon", Color) = (0.74, 0.88, 0.86, 1)
        _SunColor ("Sun Glow", Color) = (1, 0.93, 0.7, 1)
        _SunDirection ("Sun Direction", Vector) = (-0.3, 0.35, 1, 0)
        _SunSize ("Sun Glow Size", Range(1, 64)) = 10
        _Exponent ("Gradient Curve", Range(0.1, 2)) = 0.55
        _Clouds ("Clouds (0 = none)", Range(0, 1)) = 0
        _CloudColor ("Cloud Colour", Color) = (1, 1, 1, 1)
        _CloudShade ("Cloud Shade", Color) = (0.78, 0.84, 0.95, 1)
        _CloudScale ("Cloud Scale", Range(0.2, 6)) = 1.6
        [NoScaleOffset] _SkyMap ("Baked Sky (SkyBake, at runtime)", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // TUNDU_LITE (global, set by BoxGraphics for the TV box's two-player split screens): the clouds from two
            // octaves of noise instead of four (four texture reads a sky pixel instead of eight), a little softer
            #pragma multi_compile _ TUNDU_LITE
            // _SKY_BAKED (2026-12-04, the box's heat budget): the sky above the horizon read from a map drawn once when the
            // daylight was set (SkyBake: the same colours, the clouds held still) instead of worked out every pixel: the
            // gradient, the sun and eight noise reads were ~13 % of Gara!'s GPU at the product's 600 MHz
            #pragma multi_compile_local _ _SKY_BAKED
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _BottomColor;
                half4 _SunColor;
                float4 _SunDirection;
                half _SunSize;
                half _Exponent;
                half _Clouds;
                half4 _CloudColor;
                half4 _CloudShade;
                half _CloudScale;
            CBUFFER_END

            #include "Assets/Games/Common/Shaders/TunduSkyCommon.hlsl"

            TEXTURE2D(_SkyMap);
            SAMPLER(sampler_SkyMap);

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                #if defined(_SKY_BAKED)
                    if (d.y >= 0.0) return half4(SAMPLE_TEXTURE2D(_SkyMap, sampler_SkyMap, TunduSkyMapUv(d)).rgb, 1);
                    // below the horizon (mostly behind the ground): the pale band and the sun's glow, worked out
                    half3 below = lerp(_HorizonColor.rgb, _BottomColor.rgb, saturate(-d.y * 4));
                    half sun = pow(saturate(dot(d, normalize(_SunDirection.xyz))), _SunSize);
                    return half4(below + _SunColor.rgb * sun * 0.6, 1);
                #else
                    return half4(TunduSkyColour(d, _Time.y), 1);
                #endif
            }
            ENDHLSL
        }
    }
}
