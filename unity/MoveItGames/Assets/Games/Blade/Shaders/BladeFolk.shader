// Dueli!'s people, swords and the things that get cut (2026-12-22): Boks!'s way of light (no lamps: one read of a small picture of a
// ball by which way the surface faces the eye: R how lit, G a soft sheen, B the sun and the sky mirrored, A the edge), for one
// mesh a person (BladeFolk.cs): a corner's colour is its own already, its alpha says what stuff it is of (skin, hair, cloth,
// leather, bare).
Shader "Tundu/BladeFolk"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Flash ("White of a hit", Range(0, 1)) = 0
        [NoScaleOffset] _Ball ("The light ball", 2D) = "gray" {}
        [NoScaleOffset] _Decal ("Faces", 2D) = "black" {}
        _Tile ("The face's tile: scale, offset", Vector) = (1, 1, 0, 0)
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
            #include "BladeCommon.hlsl"

            TEXTURE2D(_Ball); SAMPLER(sampler_Ball);
            TEXTURE2D(_Decal); SAMPLER(sampler_Decal);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _Tile;
                half _Flash;
            CBUFFER_END

            // what each stuff's shade is (linear), its sheen; its gloss (in step with art/ring/common.py SHINE)
            static const half4 Shade[5] = { half4(0.30, 0.17, 0.13, 0.15), half4(0.20, 0.20, 0.24, 0.17), half4(0.17, 0.21, 0.29, 0.10), half4(0.17, 0.17, 0.23, 0.10), half4(0.20, 0.20, 0.26, 0.05) };
            static const half Gloss[5] = { 0.03, 0.05, 0.0, 0.75, 0.40 };

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 colour : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 colour : COLOR;       // and the gloss
                half4 shade : TEXCOORD1;    // and the sheen
                float4 ball : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                int stuff = (int)(v.colour.a * 255.0 / 16.0 + 0.5);
                stuff = clamp(stuff, 0, 4);
                o.colour = half4(ToLinear(v.colour.rgb) * _BaseColor.rgb * _BladeTint.rgb, Gloss[stuff]);
                o.shade = Shade[stuff];
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldNormal(v.normalOS)));
                float3 e = normalize(TransformWorldToView(world));
                float3 c = cross(e, n);
                o.ball.xy = float2(-c.y, c.x) * 0.49 + 0.5;
                o.ball.zw = v.uv * _Tile.xy + _Tile.zw;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_Ball, sampler_Ball, i.ball.xy);
                half4 d = SAMPLE_TEXTURE2D(_Decal, sampler_Decal, i.ball.zw);
                half3 base = lerp(i.colour.rgb, d.rgb, d.a);
                half3 lit = base * lerp(i.shade.rgb, half3(1.06h, 1.05h, 1.02h), m.r);
                half shine = (m.g * i.shade.a + m.b * i.colour.a) * (1.0h - 0.8h * d.a);   // (the face's ink stays dark)
                lit = lit * (1.0h + 1.7h * _Flash) + 0.10h * _Flash;   // (brighter, still in their own colours)
                return half4(lit + shine * half3(1.0h, 0.99h, 0.97h), 1);
            }
            ENDHLSL
        }
    }
}
