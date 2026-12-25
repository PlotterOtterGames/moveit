// Boks!'s boxers (2026-12-25): no lamps, one read of a small picture of a white ball standing in this very ring (boks_<place>_light.png,
// art/boks/bake.py: seen from this side and from the other; its light, and in the alpha what a shiny one mirrors). A corner's colour is
// its stuff's, its alpha how much that shines (0 cloth .. 0.6 leather .. 1 gold). _FACE: the painted face is read too. _GHOST: one's own
// boxer, see-through, a little less at its edge; drawn after RingDepth, so that only its nearest side shows.
Shader "Tundu/RingBody"
{
    Properties
    {
        [Toggle(_FACE)] _HasFace ("A painted face", Float) = 0
        [Toggle(_GHOST)] _IsGhost ("See-through", Float) = 0
        [NoScaleOffset] _Faces ("Faces", 2D) = "black" {}
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Source", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Target", Float) = 0
        [Toggle] _ZWrite ("Depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _FACE
            #pragma shader_feature_local _GHOST
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RingCommon.hlsl"
            #include "RingBones.hlsl"

            TEXTURE2D(_RingLight); SAMPLER(sampler_RingLight);
            TEXTURE2D(_Faces); SAMPLER(sampler_Faces);

            struct Attributes { float4 at : POSITION; float3 n : NORMAL; half4 colour : COLOR; float2 uv : TEXCOORD0; float2 bone : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 colour : COLOR;
            #if _FACE
                float4 ball : TEXCOORD0;
            #else
                float2 ball : TEXCOORD0;
            #endif
            #if _GHOST
                half solid : TEXCOORD1;
            #endif
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = Posed(v.at.xyz, v.bone.x);
                o.positionCS = TransformWorldToHClip(world);
                o.colour = half4(ToLinear(v.colour.rgb), v.colour.a);
                // the ball as the eye sees it from here, whichever side of the ring the eye is on
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_V, Turned(v.n, v.bone.x)));
                float3 e = normalize(TransformWorldToView(world));
                float3 c = cross(e, n);
                float other = UNITY_MATRIX_V[2].z > 0 ? 1 : 0;
                o.ball.xy = float2((-c.y * 0.485 + 0.5 + other) * 0.5, c.x * 0.485 + 0.5);
            #if _FACE
                // (an empty corner of the picture stays where it is)
                o.ball.zw = v.uv + float2(v.uv.x > 0.001 ? _Look.x : 0, 0);
            #endif
            #if _GHOST
                half edge = 1 - saturate(-dot(n, e));
                o.solid = saturate(_Look.y + _Look.z * edge * edge);
            #endif
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_RingLight, sampler_RingLight, i.ball.xy);
                half3 base = i.colour.rgb;
            #if _FACE
                half4 d = SAMPLE_TEXTURE2D(_Faces, sampler_Faces, i.ball.zw);
                base = lerp(base, d.rgb, d.a);
            #endif
                half gold = saturate(i.colour.a * 5 - 4), gloss = m.a * m.a;
                half3 c = base * (m.rgb * m.rgb * 2 + gloss * gold * 5) + gloss * i.colour.a * (1 - gold) * 1.5;
            #if _GHOST
                return half4(c * i.solid, i.solid);
            #else
                return half4(c, 1);
            #endif
            }
            ENDHLSL
        }
        // (no depth or shadow passes: the game has no lamps and no depth texture)
    }
}
