// Dino's shadow (2026-12-23): his own mesh laid flat along the sunlight, once a pixel. It leaves his feet when he jumps: that is how one sees how high he is.
Shader "Tundu/VrapoShadow"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+40" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            Offset -1, -8
            Cull Off
            Stencil { Ref 1 Comp NotEqual Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VrapoCommon.hlsl"
            half4 _VrapoShade;

            float4 vert(float4 at : POSITION) : SV_POSITION
            {
                float3 w = TransformObjectToWorld(at.xyz);
                w.xz -= _VrapoSun.xz / _VrapoSun.y * max(w.y, 0);
                // the grass beside the path lies higher
                w.y = 0.024 + saturate((abs(w.x) - 3.6) * 0.36) * 0.2;
                return TransformWorldToHClip(Falling(w));
            }
            half4 frag() : SV_Target { return _VrapoShade; }
            ENDHLSL
        }
    }
}
