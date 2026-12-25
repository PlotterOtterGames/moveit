// The room behind Vishu!: one painted picture across the screen (the boutique, the stage), its darker edges worked out at the corners of a coarse grid.
Shader "Tundu/DressBackdrop"
{
    Properties
    {
        [MainTexture] _BaseMap ("The room", 2D) = "black" {}
        _VignetteColor ("Darker edges (alpha = how much)", Color) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _VignetteColor;
            CBUFFER_END
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 edge : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                float2 a = abs(v.uv * 2.0 - 1.0);
                a *= a;
                a *= a;
                half k = smoothstep(0.62, 1.18, sqrt(sqrt(a.x + a.y))) * 0.62 * _VignetteColor.a;
                o.edge = half4(_VignetteColor.rgb * k, 1.0 - k);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return half4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * i.edge.a + i.edge.rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
