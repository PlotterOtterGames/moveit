// The fair (art/ride/world.py): one mesh a stretch of the ride, its light worked out beforehand in every corner; nothing is left for the pixels. A corner is 16 bytes: where
// (its w: how much the wind moves it), its colour (the root of it), how much sky and sun it has, how much it glows.
Shader "Tundu/RidePlace"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RideCommon.hlsl"
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; half4 light : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : COLOR; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                float a = _RideClock * 1.7 + w.x * 0.21 + w.z * 0.17;
                w.xz += v.at.w * float2(sin(a), cos(a * 0.8)) * 0.16;
                o.cs = TransformWorldToHClip(w);
                half3 c = v.colour.rgb * v.colour.rgb;
                half3 lit = c * (_RideSkyLight.rgb * (v.light.x * 1.275h) + _RideSunLight.rgb * (v.light.y * 1.275h));
                lit = lerp(lit, c * _RideLamp.rgb, v.light.z);
                o.colour = lerp(lit, RideAir(w), RideHazy(w));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(i.colour, 1); }
            ENDHLSL
        }
    }
}
