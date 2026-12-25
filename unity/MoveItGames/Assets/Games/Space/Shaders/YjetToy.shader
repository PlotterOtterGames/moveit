// The astronaut's jetpack, the launch stars and the sun: Vrapo!'s way of drawing Dino (one read of a small picture of a ball by which way the surface faces the
// eye), with this game's light (a corner's colour as its square root; uv2: gloss, whose colour).
Shader "Tundu/YjetToy"
{
    Properties
    {
        [NoScaleOffset] _Ball ("The light ball", 2D) = "gray" {}
        _Coat ("The coat", Color) = (1, 1, 1, 1)
        _Trim ("Its trim", Color) = (1, 1, 1, 1)
        _Flash ("White", Range(0, 1)) = 0
        _Glow ("Light of its own", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "YjetCommon.hlsl"
            TEXTURE2D(_Ball); SAMPLER(sampler_Ball);
            CBUFFER_START(UnityPerMaterial)
                half4 _Coat, _Trim;
                half _Flash, _Glow;
            CBUFFER_END

            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; half4 colour : COLOR; half2 a : TEXCOORD0; half2 b : TEXCOORD1; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; half4 dark : TEXCOORD1; float2 ball : TEXCOORD0; half4 haze : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                o.cs = TransformWorldToHClip(w);
                half3 c = v.colour.rgb * v.colour.rgb;
                half open = v.a.x, gloss = v.b.x, glow = v.a.y;
                c *= v.b.y > 0.75h ? _Trim.rgb : v.b.y > 0.25h ? _Coat.rgb : half3(1, 1, 1);
                glow = max(glow, _Glow);
                half3 tint = lerp(half3(0.80h, 0.84h, 1.0h), half3(1.04h, 1.0h, 0.94h), (half)_YjetUp.w);
                half3 lit = c * tint;
                o.colour = half4(lerp(lit, c, glow), gloss);
                o.dark = half4(lerp(lit * half3(0.30h, 0.35h, 0.52h), c, glow), open);
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldNormal(v.normal)));
                float3 e = normalize(TransformWorldToView(w));
                float3 q = cross(e, n);
                o.ball = float2(-q.y, q.x) * 0.49 + 0.5;
                o.haze = Hazed(w, 0);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_Ball, sampler_Ball, i.ball);
                half3 c = lerp(i.dark.rgb, i.colour.rgb, m.r * i.dark.a) + (m.g * 0.07h + m.b * i.colour.a + m.a * half3(0.52h, 0.50h, 0.42h)) * i.dark.a;
                c = lerp(c, half3(1, 1, 1), _Flash);
                return half4(lerp(c, i.haze.rgb, i.haze.a), 1);
            }
            ENDHLSL
        }
    }
}
