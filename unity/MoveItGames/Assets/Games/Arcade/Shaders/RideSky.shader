// The sky: a dome that goes with the camera, its colours worked out at its corners.
Shader "Tundu/RideSky"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+100" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RideCommon.hlsl"
            struct Varyings { float4 cs : SV_POSITION; half3 colour : COLOR; };
            Varyings vert(float4 at : POSITION)
            {
                Varyings o;
                float3 d = normalize(at.xyz);
                float3 w = _WorldSpaceCameraPos + d * 900.0;
                o.cs = TransformWorldToHClip(w);
                half s = saturate(dot(d, _RideSun.xyz) * 0.5 + 0.5);
                half3 low = lerp(_RideHaze.rgb, _RideHazeSun.rgb, s * s * s);
                half up = saturate(d.y * 1.55);
                o.colour = lerp(low, _RideTop.rgb, 1.0h - (1.0h - up) * (1.0h - up)) + _RideHazeSun.rgb * pow(s, 24.0) * 0.30h;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(i.colour, 1); }
            ENDHLSL
        }
    }
}
