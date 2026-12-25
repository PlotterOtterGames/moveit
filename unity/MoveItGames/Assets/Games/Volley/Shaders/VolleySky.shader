// The sky over the bay: pale at the water, deep above; behind everything.
Shader "Tundu/VolleySky"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+500" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VolleyCommon.hlsl"
            struct Varyings { float4 cs : SV_POSITION; half3 colour : COLOR; };
            Varyings vert(float4 at : POSITION)
            {
                Varyings o;
                float3 d = normalize(at.xyz);
                o.cs = TransformWorldToHClip(_WorldSpaceCameraPos + at.xyz);
            #if UNITY_REVERSED_Z
                o.cs.z = 0.0;
            #else
                o.cs.z = o.cs.w;
            #endif
                half k = saturate(d.y * 1.9);
                half3 c = lerp(_VolleyFar.rgb, _VolleyTop.rgb, k * (2.0h - k));
                // warmer round the sun
                half s = saturate(dot(d, _VolleySun.xyz));
                o.colour = c + _VolleySunLight.rgb * (s * s * s * s * 0.10h);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(i.colour, 1); }
            ENDHLSL
        }
    }
}
