// Zana!'s garden (2026-12-24): a picture (art/zana/garden.py) on a grid of the screen, its leaves and grass moved a little by the wind at the corners.
// One read a pixel. The back one is opaque; the front one, and the next hour's while the hour turns, lie over it.
Shader "Tundu/ZanaPlate"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("The garden", 2D) = "gray" {}
        _Alpha ("How much of it", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Dst", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Background" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off ZTest Always Cull Off
            Blend [_Src] [_Dst]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half _Alpha;
            CBUFFER_END
            float4 _ZanaView;       // the middle of what's shown (-1 .. 1), how near, the picture's half width in screens
            struct Attributes { float4 at : POSITION; float2 uv : TEXCOORD0; half4 sway : COLOR; };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float2 p = v.at.xy;
                float t = _Time.y;
                // gusts from the left; leaves up and down as well
                float2 w = float2(sin(t * 1.1 + p.x * 3.1 + p.y * 1.7) + 0.6 * sin(t * 2.3 + p.x * 6.3), 0.5 * sin(t * 1.7 + p.x * 4.7 + p.y * 5.1)) * v.sway.r * 0.0021;
                o.uv = v.uv + w * float2(1, 1.9);
                p.x *= _ZanaView.w;
                p = (p - _ZanaView.xy) * _ZanaView.z;
                #if UNITY_UV_STARTS_AT_TOP
                    p.y *= _ProjectionParams.x < 0 ? -1 : 1;
                #endif
                o.cs = float4(p, UNITY_NEAR_CLIP_VALUE * 0.5, 1);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                c.a *= _Alpha;
                return c;
            }
            ENDHLSL
        }
    }
}
