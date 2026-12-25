// Sand thrown up, the ball's streak, paper at the end, the ball's own shade: plain coloured triangles in one mesh (VolleyFx.cs). A corner's colour as designed with its
// alpha; uv.x: how much it adds light instead of covering (0 paint .. 1 glow).
Shader "Tundu/VolleyFx"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VolleyCommon.hlsl"
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.cs = TransformObjectToHClip(v.at.xyz);
                half3 c = v.colour.rgb * v.colour.rgb * (v.colour.rgb * 0.305h + 0.695h) * lerp(_VolleyTint.rgb, 1.0h, (half)v.uv.x);
                o.colour = half4(c * v.colour.a, v.colour.a * (1.0h - (half)v.uv.x));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return i.colour; }
            ENDHLSL
        }
    }
}
