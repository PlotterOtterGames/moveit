// Iks!'s wet paint (tools/iks/ink.py: R how light the paint is there (0.5 its own colour), G the gloss on it, B the edge it throws on what is under it, A the paint).
// uv.zw: where in the stroke, in its widths along and -1 .. 1 across; more.x: how far it is painted (widths), more.y: 1 = only inside the mirror (_Clip, booth pixels).
Shader "Tundu/IksInk"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("The paint", 2D) = "gray" {}
        _Clip ("The mirror", Vector) = (0, 0, 9999, 9999)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off ZTest Always Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Clip;
                float4 _MainTex_TexelSize;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; float4 uv : TEXCOORD0; float2 more : TEXCOORD1; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; float4 uv : TEXCOORD0; float4 more : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.cs = TransformObjectToHClip(v.at.xyz);
                o.colour = v.colour;
                o.uv = v.uv;
                o.more = float4(v.more, v.at.xy);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // how fine: from across the stroke alone. Along it the inside of a bend is squeezed to nothing, and the texture's blurriest pictures showed there as ragged edges and specks
                float2 across = float2(ddx(i.uv.y), ddy(i.uv.y)) * _MainTex_TexelSize.w;
                half4 t = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, i.uv.xy, max(0.0, 0.5 * log2(max(1e-6, dot(across, across)))));
                // the wet front is round
                half there = saturate((i.more.x - i.uv.z - 0.28 * i.uv.w * i.uv.w) * 14.0);
                float2 in2 = min(i.more.zw - _Clip.xy, _Clip.zw - i.more.zw);
                there *= lerp(1.0, saturate(min(in2.x, in2.y)), i.more.y) * i.colour.a;
                half a = t.a * there, edge = t.b * 0.45h * there;
                half3 p = i.colour.rgb;
                half3 c = t.r < 0.5h ? p * (0.42h + 1.16h * t.r) : p + (1.0h - p) * (t.r - 0.5h) * 0.9h;
                c = SRGBToLinear(c + (1.0h - c) * t.g * 0.85h);
                return half4(c * a, a + edge * (1.0h - a));
            }
            ENDHLSL
        }
    }
}
