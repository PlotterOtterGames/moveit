// The ground of the fair: a painted picture of all of it from above, and what light falls there (R sun, G sky, B where grass grows). Its corners as RidePlace's.
Shader "Tundu/RideGround"
{
    Properties
    {
        [NoScaleOffset] _Ground ("The ground from above", 2D) = "green" {}
        [NoScaleOffset] _Light ("Sun, sky, grass", 2D) = "white" {}
        _Map ("Where it lies: x0, z0, 1/width, 1/depth", Vector) = (-84, -40, 0.00595, 0.00694)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RideCommon.hlsl"
            TEXTURE2D(_Ground); SAMPLER(sampler_Ground);
            TEXTURE2D(_Light); SAMPLER(sampler_Light);
            CBUFFER_START(UnityPerMaterial)
                float4 _Map;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 air : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                o.cs = TransformWorldToHClip(w);
                o.uv = (w.xz - _Map.xy) * _Map.zw;
                o.air.a = RideHazy(w);
                o.air.rgb = RideAir(w) * o.air.a;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D(_Ground, sampler_Ground, i.uv).rgb;
                half3 l = SAMPLE_TEXTURE2D(_Light, sampler_Light, i.uv).rgb;
                half3 lit = c * (_RideSkyLight.rgb * l.g + _RideSunLight.rgb * l.r);
                return half4(lit * (1.0h - i.air.a) + i.air.rgb, 1);
            }
            ENDHLSL
        }
    }
}
