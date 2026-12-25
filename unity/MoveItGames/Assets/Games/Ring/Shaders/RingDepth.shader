// Only depth: drawn before one's own see-through boxer, so that of all its parts only the nearest shows (one clear shape, no
// parts seen through each other).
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
            #include "RingBones.hlsl"
            float4 vert(float4 at : POSITION, float2 bone : TEXCOORD1) : SV_POSITION { return TransformWorldToHClip(Posed(at.xyz, bone.x)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
