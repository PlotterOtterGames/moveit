// Round a planet up in the sky: its air as a soft rim (a quad facing the camera, uv from its middle, 1 at the planet's edge), and a gas giant's ring (_RING:
// a flat band; uv.x across it).
Shader "Tundu/YjetAir"
{
    Properties
    {
        [NoScaleOffset] _Bands ("The ring's bands", 2D) = "white" {}
        _Tint ("Colour", Color) = (0.6, 0.8, 1, 1)
        _Wide ("How far the air reaches (radii)", Float) = 1.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _RING
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "YjetCommon.hlsl"
            TEXTURE2D(_Bands); SAMPLER(sampler_Bands);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Wide;
            CBUFFER_END

            struct Attributes { float4 at : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 more : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                o.cs = TransformWorldToHClip(w);
                o.uv = v.uv;
                half near = saturate((half)((distance(w, _WorldSpaceCameraPos) - 12.0) / 40.0));
                o.more = half4(Lit(half3(0, 1, 0), 1) * 0.72h + 0.22h, near);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
            #if defined(_RING)
                half4 b = SAMPLE_TEXTURE2D(_Bands, sampler_Bands, float2(i.uv.x, 0.5));
                half a = b.a * _Tint.a * i.more.w * smoothstep(0.0h, 0.04h, i.uv.x) * smoothstep(1.0h, 0.96h, i.uv.x);
                a *= 0.86h;
                return half4((0.62h + 0.38h * b.rgb) * _Tint.rgb * i.more.rgb * a, a);     // (soft bands: the picture's own are for far away)
            #else
                half r = length(i.uv);
                half a = saturate(1.0h - (r - 1.0h) / ((half)_Wide - 1.0h));
                a = a * a * a * smoothstep(0.90h, 1.0h, r) * _Tint.a * (1.0h - 0.75h * (half)_YjetUp.w);
                return half4(_Tint.rgb * a, a * 0.25h);
            #endif
            }
            ENDHLSL
        }
    }
}
