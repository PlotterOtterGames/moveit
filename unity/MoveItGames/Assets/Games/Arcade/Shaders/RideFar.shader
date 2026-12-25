// What lies round the fair on every side: hills, woods, clouds (togame.py: floats, a normal). Lit at the corners. _Air: how much of the distance's air it takes.
Shader "Tundu/RideFar"
{
    Properties { _Air ("The air before it", Range(0, 1)) = 1 _Soft ("How evenly it is lit (clouds)", Range(0, 1)) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+20" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RideCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Air, _Soft;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; half4 normal : NORMAL; half4 colour : COLOR; half4 light : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : COLOR; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                o.cs = TransformWorldToHClip(w);
                half3 n = normalize(TransformObjectToWorldDir(v.normal.xyz));
                half sun = smoothstep(0.0h, 1.0h, saturate((dot(n, _RideSun.xyz) + 0.12h) / 0.80h));
                half3 c = v.colour.rgb * v.colour.rgb;
                half3 lit = c * (_RideSkyLight.rgb * (0.76h + 0.24h * n.y) * (0.40h + 0.60h * v.light.x) + _RideSunLight.rgb * lerp(sun, 0.35h + 0.65h * sun, _Soft));
                o.colour = lerp(lit, RideAir(w), RideHazy(w) * _Air * (v.colour.a > 0.01h ? v.colour.a : 1.0h));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(i.colour, 1); }
            ENDHLSL
        }
    }
}
