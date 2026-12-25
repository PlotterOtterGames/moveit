// A boxer's shadow: its own (plainer) mesh laid flat on the canvas along the light, each pixel once. _RingSun: how far it goes across
// and ahead for a metre up; _RingShade: what the canvas looks like in it.
Shader "Tundu/RingShade"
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
            #include "RingBones.hlsl"
            float4 _RingSun;
            half4 _RingShade;

            float4 vert(float4 at : POSITION, float2 bone : TEXCOORD1) : SV_POSITION
            {
                float3 w = Posed(at.xyz, bone.x);
                w.xz += _RingSun.xz * max(w.y, 0);
                w.y = 0.012;
                return TransformWorldToHClip(w);
            }
            half4 frag() : SV_Target { return _RingShade; }
            ENDHLSL
        }
    }
}
