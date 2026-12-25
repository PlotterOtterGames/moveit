// Puffs, stars and paper (2026-12-23, RunnerFx: one mesh): flat round puffs with a clean edge (uv -1..1) or solid shapes (uv 0).
Shader "Tundu/VrapoBits"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VrapoCommon.hlsl"
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.cs = TransformWorldToHClip(Falling(v.at.xyz));
                o.colour = half4(v.colour.rgb * _VrapoTint.rgb, v.colour.a);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.uv);
                half a = saturate((1 - r) / max(fwidth(r), 0.001) + 0.5);
                // (a puff is a little ball of dust: darker below)
                half3 c = i.colour.rgb * (1.0h - half3(0.16h, 0.24h, 0.34h) * saturate(0.15h - i.uv.y * 1.1h) * step(0.001, r));
                return half4(c, i.colour.a * a * (r > 0.001 ? 0.92h : 1.0h));
            }
            ENDHLSL
        }
    }
}
