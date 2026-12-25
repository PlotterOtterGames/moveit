// The player in Vishu!'s boutique: the camera's picture inside the body's own shape (soft shapes round the joints, OutfitRenderer), graded to stand
// beside the clothes. The box sees dim evening rooms: grey, greenish, full of grain. Exposed for the player and not for the wall behind them (the light on
// their face and a little of the room's, measured and eased by DressGame: _TunduMeter), half of the room's tint taken out, a little warmer. The colour
// comes from a small average round the pixel (grain is mostly coloured), the brightness from the pixel itself, a little sharper where there is light.
// Tuned on five of the box camera's recordings, dim and bright.
Shader "Tundu/DressPerson"
{
    Properties
    {
        [MainTexture] _BaseMap ("Camera picture", 2D) = "white" {}
        _Screen ("The screen's size (xy: 1 / size)", Vector) = (0.0005, 0.001, 0, 0)
        _Show ("How much of the player shows", Range(0, 1)) = 1
        _Target ("Brightness to aim for (linear)", Float) = 0.34
        _MaxGain ("Most it brightens", Float) = 4.6
        _Black ("Black point after that", Float) = 0.010
        _Shoulder ("Bright parts held back", Float) = 0.8
        _Saturation ("Saturation", Float) = 1.5
        _Balance ("How much of the room's tint is taken out", Range(0, 1)) = 0.45
        _Warm ("Warmth (rgb)", Vector) = (1.08, 1.0, 0.91, 0)
        _Sharp ("Sharper where there is light", Float) = 0.55
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _BaseMap_TexelSize;
                float4 _Screen;
                half4 _Warm;
                half _Show, _Target, _MaxGain, _Black, _Shoulder, _Saturation, _Balance, _Sharp;
            CBUFFER_END
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_TunduMeter);         // left: the room's average colour, right: the light on the player
            SAMPLER(sampler_TunduMeter);
            float _TunduAmbientOn;
            static const half3 Luma = half3(0.299, 0.587, 0.114);

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;        // xy: the picture, zw: two of its pixels
                half4 grade : TEXCOORD1;      // rgb: the tint to multiply by, a: how much brighter
                half there : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.uv = float4(TRANSFORM_TEX(world.xy * _Screen.xy, _BaseMap), _BaseMap_TexelSize.xy * 2.0);
                half3 room = SAMPLE_TEXTURE2D_LOD(_TunduMeter, sampler_TunduMeter, float2(0.25, 0.5), 0).rgb;
                half light = SAMPLE_TEXTURE2D_LOD(_TunduMeter, sampler_TunduMeter, float2(0.75, 0.5), 0).r;
                half3 neutral = clamp(dot(room, Luma) / max(room, 0.004), 0.75, 1.3);
                bool on = _TunduAmbientOn > 0.5;
                o.grade.rgb = (on ? lerp(1.0, neutral, _Balance) : half3(1, 1, 1)) * _Warm.rgb;
                o.grade.a = on ? clamp(_Target / max(light, 0.01), 1.0, _MaxGain) : 1.0;
                o.there = v.color.a;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).rgb;
                half3 round = (SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy + float2(0.0, i.uv.w)).rgb
                             + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy + float2(-0.87, -0.5) * i.uv.zw).rgb
                             + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy + float2(0.87, -0.5) * i.uv.zw).rgb) * 0.3333;
                half l = dot(c, Luma), la = dot(round, Luma);
                half y = max(l + (l - la) * _Sharp * saturate(l * i.grade.a * 6.0), l * 0.6);
                y = max(y * i.grade.a - _Black, 0.0);
                y = y * (1.0 + _Shoulder) / (1.0 + y * _Shoulder);
                round *= i.grade.rgb;
                half3 hue = round / max(dot(round, Luma), 0.004);
                // near black there is only grain: no colour there
                half s = y < 0.08 ? 0.1 + 11.0 * y : 1.0 + (_Saturation - 1.0) * saturate(y * 5.0);
                half a = i.there;
                return half4(max(y * (1.0 + (hue - 1.0) * s), 0.0), a * a * (3.0 - 2.0 * a) * _Show);
            }
            ENDHLSL
        }
    }
}
