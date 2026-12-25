// The sun's shadow of a person: a plain copy of them laid flat on the sand along the sunlight, once a pixel, only where there is sand (it left a 1 in the stencil).
Shader "Tundu/VolleyShadow"
{
    Properties { _Shade ("What it leaves of the light", Color) = (0.66, 0.60, 0.66, 1) }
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
            Stencil { Ref 1 Comp Equal Pass IncrSat }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VolleyCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shade;
            CBUFFER_END
            float4 vert(float4 at : POSITION) : SV_POSITION
            {
                float3 w = TransformObjectToWorld(at.xyz);
                w.xz -= _VolleySun.xz / _VolleySun.y * max(w.y, 0.0);
                w.y = 0.016;
                return TransformWorldToHClip(w);
            }
            half4 frag() : SV_Target { return _Shade; }
            ENDHLSL
        }
    }
}
