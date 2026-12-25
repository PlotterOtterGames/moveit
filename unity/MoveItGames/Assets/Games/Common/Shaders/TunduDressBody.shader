// The body inside Vishu!'s clothes. The doll: her picture, darker where the clothes shade her. A player: only that shade on the camera's picture (a
// multiply) and their depth, so a crown's far side, a sleeve's inside and a skirt's back disappear behind them as they should.
Shader "Tundu/DressBody"
{
    Properties
    {
        [MainTexture] _MainTex ("The doll", 2D) = "white" {}
        _Pop ("(unused, as the garments')", Vector) = (0, 0, 0, 1)
        _Doll ("1 the doll, 0 a player", Float) = 1
        _Behind ("This much further away (depth): a sleeve on a bent or raised arm is never cut by the arm in it", Float) = 0
        _Sleeve ("A player's bare arm starts here (torso lengths along the arm)", Float) = 0.34
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite On
        ZTest LEqual
        Cull Back
        Blend [_SrcBlend] [_DstBlend], One One

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "TunduDressCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Pop;
                float _Doll, _Behind, _Sleeve, _SrcBlend, _DstBlend;
            CBUFFER_END
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 shade : TEXCOORD1;
            };

            // The doll's arms are a child's in a drawing: thin, a small hand. For a player the bare part of the arm is as thick as a real one and the hand as
            // big, or a hand in front of a skirt is a thin stump in it. No shade there either: it lay on the arm as a dark stripe.
            void RealArm(inout DressCorner v)
            {
                int bone = (int)(v.bones.x * 255.0 + 0.5);
                if (bone < 4 || bone > 11) return;
                const float S = 0.642788, C = 0.766044;             // the arms at rest: 40 degrees out (ties.py)
                float side = bone < 8 ? -1.0 : 1.0;
                float2 q = float2((v.position.x - side * 0.4) * side, v.position.y);
                float along = q.x * S - q.y * C, across = q.x * C + q.y * S;
                float hand = smoothstep(1.16, 1.24, along);
                float thick = 1.0 + lerp(lerp(0.25, 0.45, saturate((along - 0.6) * 2.0)), 0.45, hand) * smoothstep(_Sleeve, _Sleeve + 0.10, along);
                across = (across + 0.02 * hand) * thick - 0.02 * hand;
                along += 0.30 * max(0.0, along - 1.21);
                v.position = float3(side * (0.4 + along * S + across * C), -along * C + across * S, v.position.z * thick);
                v.shade.r = lerp(v.shade.r, 1.0, smoothstep(0.12, 0.36, along));
            }

            Varyings vert(DressCorner v)
            {
                Varyings o;
                if (_Doll < 0.5) RealArm(v);
                float3 place = DressPlace(v, _Pop, -1.0);
                place.z += _Behind;
                o.positionCS = TransformObjectToHClip(place);
                o.uv = v.uv;
                // a soft, slightly warm shade; a player's own light is in the picture already: gentler
                half s = lerp(1.0, v.shade.r, _Doll > 0.5 ? 0.62 : 0.50);
                o.shade = lerp(half3(1.0, 0.94, 0.92) * s, half3(1, 1, 1), s);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 c = i.shade;
                if (_Doll > 0.5) c *= SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
