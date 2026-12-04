// Muri!'s moving wall in 3D (the Lunapark! rework of 2026-11-22; its holes made crisp on 2026-11-23, the user: "make more
// defined the silhouette"): a thick board on the track with a hole for each player in the shape of their pose, coming
// down the runway at the chibis. The board's picture (_BaseMap: tools/arcade's wall board, a pale foam panel) lit at the
// vertices with the fair's light (Tundu/Fair's globals); the holes come as a distance field (_HoleTex, RG8: R 0.5 on the
// edge, more inside a hole, over WallMask.Range metres either way; G which player's hole is nearest), so their edges are
// crisp at any distance: cut out (clip: the only alpha test in the fair), a lip round each hole in its player's colour
// (_RimColor, _RimColor2: green while the shape is held, gold when exact), a dark line round the lip and a soft shadow
// beyond it, all in metres on the board. uv1 = 1 on the faces with the holes (front and back), 0 on the board's edges.
Shader "Tundu/WallPanel"
{
    Properties
    {
        [MainTexture] _BaseMap ("Board", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _EdgeColor ("Edges", Color) = (0.35, 0.27, 0.84, 1)
        _HoleTex ("Holes' distance field (R) and owner (G)", 2D) = "black" {}
        _RimColor ("Player 1's lip", Color) = (0.24, 0.16, 0.5, 1)
        _RimColor2 ("Player 2's lip", Color) = (0.19, 0.78, 0.96, 1)
        _LineColor ("The line round the lips", Color) = (0.1, 0.07, 0.2, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _EdgeColor;
                half4 _RimColor;
                half4 _RimColor2;
                half4 _LineColor;
            CBUFFER_END
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_HoleTex);
            SAMPLER(sampler_HoleTex);
            float4 _FairShade, _FairSky, _FairBounce;

            // WallMask.Range (metres the field covers either way from an edge); the lip's, the line's and the shadow's
            // outer edges, metres out from a hole's edge
            #define RANGE 0.12h
            #define LIP 0.038h
            #define LINE 0.058h
            #define SHADOW 0.11h

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 face : TEXCOORD1;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 board : TEXCOORD1;
                half3 light : TEXCOORD2;
                half face : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.board = TRANSFORM_TEX(v.uv, _BaseMap);
                float3 n = normalize(TransformObjectToWorldNormal(v.normalOS));
                Light l = GetMainLight();
                half lit = smoothstep(0.25h, 0.75h, (dot(n, l.direction) + 0.45h) / 1.45h);
                half3 direct = lerp(_FairShade.rgb, l.color, lit);
                half3 ambient = lerp(_FairBounce.rgb, _FairSky.rgb, saturate(n.y * 0.5h + 0.5h)) * 0.6h;
                o.light = direct + ambient;
                o.face = v.face.x;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 c;
                if (i.face > 0.5h)
                {
                    half2 f = SAMPLE_TEXTURE2D(_HoleTex, sampler_HoleTex, i.uv).rg;
                    clip(0.5h - f.r);
                    // metres out from the nearest hole's edge, and a pixel's worth of them (the edges anti-aliased)
                    half m = (0.5h - f.r) * 2.0h * RANGE;
                    half aa = fwidth(m) * 0.8h + 0.002h;
                    half lip = 1.0h - smoothstep(LIP - aa, LIP + aa, m);
                    half line_ = 1.0h - smoothstep(LINE - aa, LINE + aa, m);
                    half shadow = 1.0h - smoothstep(LINE, SHADOW, m);
                    half3 rim = lerp(_RimColor.rgb, _RimColor2.rgb, step(0.5h, f.g));
                    // the lip a rounded edge: brightest where it turns into the hole
                    rim *= lerp(1.2h, 0.82h, saturate(m / LIP)) * i.light;
                    c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.board).rgb * _BaseColor.rgb * i.light;
                    c *= 1.0h - 0.28h * shadow;
                    c = lerp(c, _LineColor.rgb * i.light, line_);
                    c = lerp(c, rim, lip);
                }
                else c = _EdgeColor.rgb * i.light;
                return half4(c, 1.0h);
            }
            ENDHLSL
        }
    }
}
