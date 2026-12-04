// Pikturo!'s stroke mode (2026-11-20): a stroke drawn into the paint canvas as a ribbon along its path, textured like a
// vector "art brush" (Illustrator's, Procreate's) from tools/paint/art.py's paint_strokes.png: four rows of 128 px (row 0
// at the bottom), each a stroke laid along x one width tall: a head (1 width: the brush landing), a body that repeats
// (5 widths), a tail (2 widths: the brush lifting). The ribbon's head end shows the head, its tail end the tail, and the
// body repeats in between; a stroke shorter than head + tail squeezes both to fit. The texture is white: RGB = the
// paint's shading (bristle streaks), alpha = where paint is; the colour comes from the vertices (straight, with their
// alpha), and the canvas holds PREMULTIPLIED colour (see Tundu/Brush).
//
// Vertex data (PaintRibbon): position = canvas pixels (the command buffer sets an orthographic pixel projection),
// uv0 = (distance from the start in widths, across 0..1 + the row), uv1 = (the colouring page's area to stay inside,
// 0 = anywhere; the stroke's length in widths), colour = straight colour and opacity.
// Pass 0 paints over, pass 1 erases, pass 2 paints behind (only where the canvas is still clear), like Tundu/Brush.
Shader "Tundu/PaintStroke"
{
    Properties
    {
        [MainTexture] _BaseMap ("Strokes (paint_strokes.png)", 2D) = "white" {}
        [NoScaleOffset] _RegionTex ("Colouring page areas (R = number / 255)", 2D) = "black" {}
        _CanvasSize ("Canvas size in pixels (x, y)", Vector) = (1056, 792, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_RegionTex);
        SAMPLER(sampler_RegionTex);
        float4 _CanvasSize;

        // the texture's layout (tools/paint/art.py: HEAD, BODY, TAIL in widths; 8 widths a row, 4 rows)
        #define HEAD 1.0
        #define BODY 5.0
        #define TAIL 2.0
        #define ROW_WIDTHS 8.0
        #define ROWS 4.0

        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 extra : TEXCOORD1; half4 color : COLOR; };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;      // along (widths), across + row
            float4 data : TEXCOORD1;    // canvas uv (xy), area, length (widths)
            half4 color : COLOR;
        };

        Varyings vert(Attributes v)
        {
            Varyings o;
            o.positionCS = TransformWorldToHClip(v.positionOS.xyz);
            o.uv = v.uv;
            o.data = float4(v.positionOS.xy / _CanvasSize.xy, v.extra.x, v.extra.y);
            o.color = v.color;
            return o;
        }

        half4 Sample(Varyings i)
        {
            float along = i.uv.x, length = max(i.data.w, 1e-3);
            // a short stroke: head and tail squeezed to share it
            float squeeze = saturate(length / (HEAD + TAIL));
            float head = HEAD * squeeze, tail = TAIL * squeeze;
            float u;
            if (along < head) u = along / max(squeeze, 1e-3);                                     // 0 .. HEAD
            else if (along > length - tail) u = HEAD + BODY + (along - (length - tail)) / max(squeeze, 1e-3);
            else u = HEAD + fmod(along - head, BODY);
            u = clamp(u, 0.0, ROW_WIDTHS - 0.002);
            float2 coord = float2(u / ROW_WIDTHS, clamp(i.uv.y, floor(i.uv.y) + 0.004, floor(i.uv.y) + 0.996) / ROWS);
            // the mip from the stroke's own continuous coordinates (the repeat's jump would pick a tiny mip: a seam)
            float2 smooth = float2(along / ROW_WIDTHS, i.uv.y / ROWS);
            return SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, coord, ddx(smooth), ddy(smooth));
        }

        half Clip(Varyings i)
        {
            if (i.data.z < 0.5) return 1.0;
            float area = SAMPLE_TEXTURE2D(_RegionTex, sampler_RegionTex, i.data.xy).r * 255.0;
            return step(abs(area - i.data.z), 0.5);
        }
        ENDHLSL

        Pass
        {
            Name "Paint"
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                half4 t = Sample(i);
                half a = t.a * i.color.a * Clip(i);
                return half4(i.color.rgb * t.rgb * a, a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Erase"
            Blend Zero OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                return half4(0, 0, 0, Sample(i).a * i.color.a * Clip(i));
            }
            ENDHLSL
        }

        Pass
        {
            Name "Behind"
            Blend OneMinusDstAlpha One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                half4 t = Sample(i);
                half a = t.a * i.color.a * Clip(i);
                return half4(i.color.rgb * t.rgb * a, a);
            }
            ENDHLSL
        }
    }
}
