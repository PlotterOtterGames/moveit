// The net: cords worked out from the place on it (never thinner than what a pixel can show), its white tapes solid (uv2.x = 1). It gives where the ball hits it.
Shader "Tundu/VolleyNet"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VolleyCommon.hlsl"
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                float loose = v.uv.x < 0.0 ? 0.35 : 1.0;
                float2 far = float2(w.x - _VolleyNet.x, (w.y - _VolleyNet.y) * 1.3);
                float age = _VolleyNet.w;
                w.z += _VolleyNet.z * exp(-dot(far, far) * 0.9) * exp(-age * 3.2) * cos(age * 15.0) * loose;
                w.z += 0.012 * sin(_VolleyClock * 1.6 + w.x * 1.4) * loose;
                o.cs = TransformWorldToHClip(w);
                o.colour = half4(v.colour.rgb * v.colour.rgb * (_VolleySkyLight.rgb * 0.75 + _VolleySunLight.rgb * 0.62), v.colour.a);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 wide = max(fwidth(i.uv), 1e-4);
                float2 off = abs(frac(i.uv - 0.5) - 0.5);
                float2 cord = saturate((0.075 + wide * 0.6 - off) / wide);
                cord = lerp(cord, 0.15, saturate(wide * 2.0 - 0.6));
                half a = i.uv.x < 0.0 ? 1.0h : (half)(1.0 - (1.0 - cord.x) * (1.0 - cord.y)) * 0.86h;
                return half4(i.colour.rgb, a * i.colour.a);
            }
            ENDHLSL
        }
    }
}
