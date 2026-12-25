// Zana's wings (2026-12-25): clear panes with a picture (zana_wings.png, tools/zana/wings.py), seen from both sides; half of their light is their own, half the
// hour's, and a soft shine runs over them. One read a pixel; the light and the shine are worked out at the corners.
Shader "Tundu/ZanaWing"
{
    Properties { [NoScaleOffset] _MainTex ("The panes", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off ZTest LEqual Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_ZanaBall); SAMPLER(sampler_ZanaBall);
            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 light : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                o.cs = TransformWorldToHClip(w);
                o.uv = v.uv;
                half3 hour = SAMPLE_TEXTURE2D_LOD(_ZanaBall, sampler_ZanaBall, float2(0.42, 0.68), 0).rgb * 1.6h;
                float run = sin(v.at.x * 5 + v.at.y * 3.2 - _Time.y * 1.9);
                half shine = saturate(run - 0.62) * 1.1h;
                o.light = half4(lerp(half3(1, 1, 1), hour, 0.5h) * 1.04h, shine);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                return half4(c.rgb * i.light.rgb * c.a + i.light.a * c.a * half3(0.55, 0.62, 0.72), c.a * 0.94h);
            }
            ENDHLSL
        }
    }
}
