// The sun's shadow of a person: the same mesh laid flat on the floor along the sunlight, once a pixel and only where there is a floor
// (the places write a 1 into the stencil; the sea and the sky don't).
Shader "Tundu/BladeShadow"
{
    Properties
    {
        _Shade ("What it leaves of the light", Color) = (0.60, 0.66, 0.80, 1)
        _Floor ("The floor's height", Float) = 0
    }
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
            CBUFFER_START(UnityPerMaterial)
                half4 _Shade;
                float _Floor;
            CBUFFER_END
            float4 _BladeSun;   // toward it

            float4 vert(float4 at : POSITION) : SV_POSITION
            {
                float3 w = TransformObjectToWorld(at.xyz);
                float up = max(w.y - _Floor, 0);
                w.xz -= _BladeSun.xz / _BladeSun.y * up;
                w.y = _Floor + 0.004;
                return TransformWorldToHClip(w);
            }
            half4 frag() : SV_Target { return _Shade; }
            ENDHLSL
        }
    }
}
