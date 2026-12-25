// Volejboll!'s people and the ball: Boks!'s way of light (no lamps: one read of a small picture of a ball by which way the surface faces the eye: R how lit, G a
// soft sheen, B the sun and the sky mirrored). A corner's colour is its own, its alpha says what it is of (skin, hair, cloth, gloss); the faces, the shirts' numbers and the
// ball's leather are a second picture. _Look: which of a face's five looks (only a face's corners move: they lie in the picture's first eighth).
Shader "Tundu/VolleyFolk"
{
    Properties
    {
        _Flash ("White of a hit", Range(0, 1)) = 0
        _Look ("Which look (an eighth each)", Float) = 0
        [NoScaleOffset] _Ball ("The light ball", 2D) = "gray" {}
        [NoScaleOffset] _Decal ("Faces, numbers", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VolleyCommon.hlsl"
            TEXTURE2D(_Ball); SAMPLER(sampler_Ball);
            TEXTURE2D(_Decal); SAMPLER(sampler_Decal);
            CBUFFER_START(UnityPerMaterial)
                half _Flash;
                float _Look;
            CBUFFER_END

            // what each stuff's shade is (linear), its sheen; its gloss: skin, hair, cloth, gloss
            static const half4 Shade[4] = { half4(0.40, 0.23, 0.17, 0.13), half4(0.26, 0.24, 0.27, 0.17), half4(0.27, 0.30, 0.38, 0.08), half4(0.20, 0.20, 0.26, 0.10) };
            static const half Gloss[4] = { 0.03, 0.06, 0.0, 0.70 };

            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; half4 colour : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; half4 shade : TEXCOORD1; float4 ball : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.at.xyz);
                o.cs = TransformWorldToHClip(world);
                int stuff = clamp((int)(v.colour.a * 255.0 / 16.0 + 0.5), 0, 3);
                half3 c = v.colour.rgb * v.colour.rgb * (v.colour.rgb * 0.305h + 0.695h);
                o.colour = half4(c * _VolleyTint.rgb, Gloss[stuff]);
                o.shade = Shade[stuff];
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldNormal(v.normal)));
                float3 e = normalize(TransformWorldToView(world));
                float3 t = cross(e, n);
                o.ball.xy = float2(-t.y, t.x) * 0.49 + 0.5;
                o.ball.zw = float2(v.uv.x + (v.uv.x < 0.125 ? _Look * 0.125 : 0.0), v.uv.y);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_Ball, sampler_Ball, i.ball.xy);
                half4 d = SAMPLE_TEXTURE2D(_Decal, sampler_Decal, i.ball.zw);
                half3 base = lerp(i.colour.rgb, d.rgb * _VolleyTint.rgb, d.a);
                half3 lit = base * lerp(i.shade.rgb, half3(1.10h, 1.07h, 1.02h), m.r);
                lit += (m.g * i.shade.a + m.b * i.colour.a) * (1.0h - 0.8h * d.a);
                return half4(lerp(lit, half3(1, 1, 1), _Flash), 1);
            }
            ENDHLSL
        }
    }
}
