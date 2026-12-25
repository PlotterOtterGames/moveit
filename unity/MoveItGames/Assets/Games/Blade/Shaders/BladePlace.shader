// Dueli!'s field (2026-12-25): its light is painted into the corners' colours (art/blade/field.py), so a pixel is one colour.
// _WIND: a corner's alpha says how far it moves: gusts run over the grass and light it as they pass, a tree that is run into shakes.
// _GROUND: the way between the trees from one picture taken from above, as much of it as the corner's alpha says.
Shader "Tundu/BladePlace"
{
    Properties
    {
        [Toggle(_WIND)] _Wind ("Wind", Float) = 0
        [Toggle(_GROUND)] _Ground ("Ground", Float) = 0
        [NoScaleOffset] _Way ("The way from above", 2D) = "white" {}
        _Covers ("The way's picture: 1 / its size (x, z)", Vector) = (0.1, 0.0556, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Stencil ("Shadows fall on it (1) or not (0)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            Stencil { Ref [_Stencil] Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ _WIND _GROUND
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BladeCommon.hlsl"

            TEXTURE2D(_Way); SAMPLER(sampler_Way);
            CBUFFER_START(UnityPerMaterial)
                float4 _Covers;
            CBUFFER_END
            float _BladeClock;
            float4 _BladeStir;   // how much the tree behind you, the other's shakes; their distance from the middle

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 colour : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 colour : COLOR;
            #if _GROUND
                float3 uv : TEXCOORD0;
            #endif
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                half3 c = ToLinear(v.colour.rgb);
            #if _WIND
                // two waves with the wind and one across it; the gusts, slow and wide, come over the field
                float t = _BladeClock, a = v.colour.a, along = world.x + 0.35 * world.z;
                float gust = sin(along * 0.42 - t * 1.25) * 0.6 + sin(along * 0.17 + world.z * 0.23 - t * 0.7) * 0.4;
                gust = saturate(gust * 0.75 + 0.35);
                float sway = sin(along * 2.1 - t * 3.1 + world.z * 0.9) * (0.05 + 0.10 * gust) + 0.30 * gust;
                float shake = dot(_BladeStir.xy, saturate(3.6 - float2(length(world.xz + float2(0, _BladeStir.z)), length(world.xz - float2(0, _BladeStir.z)))));
                world.x += a * (sway + shake * sin(t * 31 + world.z * 7 + world.y * 5) * 0.5);
                world.z += a * (0.16 * sway * sin(t * 1.7 + world.x * 0.8) + shake * sin(t * 27 + world.x * 6) * 0.4);
                world.y -= a * (0.16 * gust + shake * 0.25 * (0.5 + 0.5 * sin(t * 36 + world.x * 9)));
                c *= 1 + (gust - 0.4) * 0.34 * saturate(a * 2.2) * saturate(1.7 - world.y);
            #endif
            #if _GROUND
                o.uv = float3(world.xz * _Covers.xy + 0.5, v.colour.a);
            #endif
                o.colour = InTheDay(c, world);
                o.positionCS = TransformWorldToHClip(world);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 c = i.colour;
            #if _GROUND
                c = lerp(c, SAMPLE_TEXTURE2D(_Way, sampler_Way, i.uv.xy).rgb * _BladeTint.rgb, i.uv.z);
            #endif
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
