// What a thing on the path takes from the light round it (2026-12-23): a patch of ground with its shadow worked out in Blender (art/vrapo/bake.py shade),
// soft-edged; the floor under it is multiplied with it.
Shader "Tundu/VrapoShade"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+35" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            Cull Off
            Offset -1, -8

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VrapoCommon.hlsl"
            half4 _VrapoShade;
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; };
            struct Varyings { float4 cs : SV_POSITION; half3 left : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                o.cs = TransformWorldToHClip(Falling(w));
                o.left = lerp(half3(1, 1, 1), _VrapoShade.rgb, v.colour.r * v.colour.r * (1.0h - Hazy(w.z)));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(i.left, 1); }
            ENDHLSL
        }
    }
}
