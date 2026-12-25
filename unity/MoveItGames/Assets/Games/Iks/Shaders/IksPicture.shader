// Iks!: a plain picture in the scene (the booth, the camera's picture in its mirror), as light as it is: one read, no lamps. _Fade: how much of it is there.
Shader "Tundu/IksPicture"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("The picture", 2D) = "white" {}
        _Fade ("There", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half _Fade;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.cs = TransformObjectToHClip(v.at.xyz);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb, _Fade); }
            ENDHLSL
        }
    }
}
