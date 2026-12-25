// Pikturo!'s camera mode (2026-12-24): the camera's picture made fit to paint on, once per camera frame (PaintCameraLook), graded as Vishu! grades its
// player (Tundu/DressPerson): exposed for the player's face and not for the wall (_TunduMeter, measured and eased by MirrorLook), half of the room's tint
// taken out, a little warmer, the colour from a small average (grain is mostly coloured), a little sharper where there is light.
Shader "Hidden/Tundu/PaintCamera"
{
    Properties
    {
        _MainTex ("The picture without its grain", 2D) = "white" {}
        _Target ("Brightness to aim for (linear)", Float) = 0.24
        _MaxGain ("Most it brightens", Float) = 4.2
        _Black ("Black point after that", Float) = 0.008
        _Shoulder ("Bright parts held back", Float) = 0.8
        _Saturation ("Saturation", Float) = 1.35
        _Balance ("How much of the room's tint is taken out", Range(0, 1)) = 0.45
        _Warm ("Warmth (rgb)", Vector) = (1.05, 1.0, 0.94, 0)
        _Sharp ("Sharper where there is light", Float) = 0.45
    }
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); float4 _MainTex_TexelSize;
            TEXTURE2D(_TunduMeter); SAMPLER(sampler_TunduMeter);   // left: the room's average colour, right: the light on the player
            half _Target, _MaxGain, _Black, _Shoulder, _Saturation, _Balance, _Sharp;
            half4 _Warm;
            static const half3 Luma = half3(0.299, 0.587, 0.114);

            struct Attributes { float4 at : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; float4 uv : TEXCOORD0; half4 grade : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.cs = TransformObjectToHClip(v.at.xyz);
                o.uv = float4(v.uv, _MainTex_TexelSize.xy * 2.0);
                half3 room = SAMPLE_TEXTURE2D_LOD(_TunduMeter, sampler_TunduMeter, float2(0.25, 0.5), 0).rgb;
                half light = SAMPLE_TEXTURE2D_LOD(_TunduMeter, sampler_TunduMeter, float2(0.75, 0.5), 0).r;
                o.grade.rgb = lerp(1.0, clamp(dot(room, Luma) / max(room, 0.004), 0.75, 1.3), _Balance) * _Warm.rgb;
                o.grade.a = clamp(_Target / max(light, 0.01), 1.0, _MaxGain);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy).rgb;
                half3 round = (SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy + float2(0.0, i.uv.w)).rgb
                             + SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy + float2(-0.87, -0.5) * i.uv.zw).rgb
                             + SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy + float2(0.87, -0.5) * i.uv.zw).rgb) * 0.3333;
                half l = dot(c, Luma), la = dot(round, Luma);
                half y = max(l + (l - la) * _Sharp * saturate(l * i.grade.a * 6.0), l * 0.6);
                y = max(y * i.grade.a - _Black, 0.0);
                y = y * (1.0 + _Shoulder) / (1.0 + y * _Shoulder);
                round *= i.grade.rgb;
                half3 hue = round / max(dot(round, Luma), 0.004);
                half s = y < 0.08 ? 0.1 + 11.0 * y : 1.0 + (_Saturation - 1.0) * saturate(y * 5.0);   // (near black there is only grain: no colour)
                return half4(max(y * (1.0 + (hue - 1.0) * s), 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
