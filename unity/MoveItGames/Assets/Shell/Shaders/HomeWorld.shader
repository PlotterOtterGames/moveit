// The world behind the home screen's cards (art/home: rendered pictures), and the next one opening out of its card. One full-screen quad.
Shader "Tundu/HomeWorld"
{
    Properties
    {
        [NoScaleOffset] _A ("The world", 2D) = "black" {}
        [NoScaleOffset] _B ("The next world", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Background" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_A); SAMPLER(sampler_A);
            TEXTURE2D(_B); SAMPLER(sampler_B);
            CBUFFER_START(UnityPerMaterial)
            float4 _ViewA, _ViewB;      // xy: how much of the picture shows, zw: from where
            float4 _Open;               // the next world's window: its middle (xy), half its size (zw)
            float4 _Shape;              // x its corners, y a screen's pixel, z whether it is open at all, w the rim's width
            half4 _Rim;
            float4 _Look;               // x blurred so much (a mip), y darker so much
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float2 p : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.cs = TransformObjectToHClip(v.at.xyz);
                o.uv = v.uv;
                o.p = v.at.xy;
                return o;
            }
            half3 Blurred(TEXTURE2D_PARAM(t, s), float2 uv, float lod)
            {
                float2 d = exp2(lod) * 0.75 / float2(1920, 1080);
                half3 c = SAMPLE_TEXTURE2D_LOD(t, s, uv, lod).rgb * 0.28h;
                c += SAMPLE_TEXTURE2D_LOD(t, s, uv + float2(d.x, d.y), lod).rgb * 0.18h;
                c += SAMPLE_TEXTURE2D_LOD(t, s, uv + float2(-d.x, d.y), lod).rgb * 0.18h;
                c += SAMPLE_TEXTURE2D_LOD(t, s, uv + float2(d.x, -d.y), lod).rgb * 0.18h;
                c += SAMPLE_TEXTURE2D_LOD(t, s, uv - float2(d.x, d.y), lod).rgb * 0.18h;
                return c;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 a = i.uv * _ViewA.xy + _ViewA.zw, b = i.uv * _ViewB.xy + _ViewB.zw;
                half3 c;
                UNITY_BRANCH
                if (_Look.x > 0.01) c = Blurred(TEXTURE2D_ARGS(_A, sampler_A), a, _Look.x);
                else c = SAMPLE_TEXTURE2D(_A, sampler_A, a).rgb;
                UNITY_BRANCH
                if (_Shape.z > 0.5)
                {
                    float2 q = abs(i.p - _Open.xy) - _Open.zw + _Shape.x;
                    float d = length(max(q, 0)) + min(max(q.x, q.y), 0) - _Shape.x;
                    half inside = saturate(0.5 - d / _Shape.y), rim = saturate(0.5 - (d - _Shape.w) / _Shape.y);
                    half3 next = SAMPLE_TEXTURE2D_LOD(_B, sampler_B, b, 0).rgb;
                    // (a soft shade before its rim: the window lies in front of the old world)
                    c *= 1 - 0.30h * saturate(1 - (d - _Shape.w) / 46) * _Rim.a;
                    c = lerp(c, _Rim.rgb, rim * _Rim.a);
                    c = lerp(c, next, inside);
                }
                return half4(c * (1 - _Look.y), 1);
            }
            ENDHLSL
        }
    }
}
