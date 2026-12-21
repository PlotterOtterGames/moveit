// Only depth: drawn before the person's see-through boxer, so that of all its parts only the nearest shows (Wii's: one clear
// shape, no parts seen through each other).
Shader "Tundu/RingDepth"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ColorMask 0
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _None;
            CBUFFER_END
            float4 vert(float4 at : POSITION) : SV_POSITION { return TransformObjectToHClip(at.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
