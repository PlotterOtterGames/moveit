// Dueli!'s effects (2026-12-22): plain coloured triangles in one mesh (BladeFx.cs). A corner's colour as designed (sRGB numbers) with
// its alpha; uv.x = how much it adds light instead of covering (0 paint .. 1 glow).
Shader "Tundu/BladeFx"
{
    Properties { [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 4 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+100" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BladeCommon.hlsl"
            struct Attributes { float4 positionOS : POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 colour : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                half3 rgb = v.colour.rgb * v.colour.rgb * (v.colour.rgb * 0.305h + 0.695h);
                rgb *= lerp(_BladeTint.rgb, half3(1, 1, 1), saturate((half)v.uv.x * 4.0h));   // (paint stands in the day's light, light doesn't)
                o.colour = half4(rgb * v.colour.a, v.colour.a * (1.0h - (half)v.uv.x));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return i.colour; }
            ENDHLSL
        }
    }
}
