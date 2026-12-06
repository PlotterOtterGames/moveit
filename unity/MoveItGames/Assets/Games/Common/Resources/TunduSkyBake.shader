// Tundu/Sky drawn once into its map (SkyBake, 2026-12-04): the upper half of the sky by TunduSkyMapUv's stereographic
// layout, the clouds as they stand at time 0. A shader of its own: a skybox draws every pass of its shader.
Shader "Hidden/Tundu/SkyBake"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.36, 0.72, 0.95, 1)
        _HorizonColor ("Horizon", Color) = (0.82, 0.93, 0.96, 1)
        _BottomColor ("Below Horizon", Color) = (0.74, 0.88, 0.86, 1)
        _SunColor ("Sun Glow", Color) = (1, 0.93, 0.7, 1)
        _SunDirection ("Sun Direction", Vector) = (-0.3, 0.35, 1, 0)
        _SunSize ("Sun Glow Size", Range(1, 64)) = 10
        _Exponent ("Gradient Curve", Range(0.1, 2)) = 0.55
        _Clouds ("Clouds (0 = none)", Range(0, 1)) = 0
        _CloudColor ("Cloud Colour", Color) = (1, 1, 1, 1)
        _CloudShade ("Cloud Shade", Color) = (0.78, 0.84, 0.95, 1)
        _CloudScale ("Cloud Scale", Range(0.2, 6)) = 1.6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _BottomColor;
                half4 _SunColor;
                float4 _SunDirection;
                half _SunSize;
                half _Exponent;
                half _Clouds;
                half4 _CloudColor;
                half4 _CloudShade;
                half _CloudScale;
            CBUFFER_END

            #include "Assets/Games/Common/Shaders/TunduSkyCommon.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return half4(TunduSkyColour(TunduSkyMapDirection(i.uv), 0.0), 1);
            }
            ENDHLSL
        }
    }
}
