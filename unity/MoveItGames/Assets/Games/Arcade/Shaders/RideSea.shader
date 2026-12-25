// The sea (togame.py: a corner's red = how deep it is there, 1/6 at the water's edge): green at the beach, blue further out, a line of foam that comes and goes, glints toward the sun.
Shader "Tundu/RideSea"
{
    Properties { _Shallow ("At the beach", Color) = (0.42, 0.85, 0.80, 1) _Deep ("Further out", Color) = (0.17, 0.57, 0.83, 1) [NoScaleOffset] _Foam ("Foam (R), glints (G)", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+30" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RideCommon.hlsl"
            TEXTURE2D(_Foam); SAMPLER(sampler_Foam);
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; };
            struct Varyings { float4 cs : SV_POSITION; half4 air : TEXCOORD0; float4 uv : TEXCOORD1; half4 colour : COLOR; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                half deep = v.colour.r * v.colour.r * 1.2h - 0.2h;
                w.y += sin(_RideClock * 1.1 + w.x * 0.16 + w.z * 0.09) * 0.07 * saturate(deep * 3.0);
                o.cs = TransformWorldToHClip(w);
                half3 light = _RideSkyLight.rgb * 0.95h + _RideSunLight.rgb * 0.62h;
                o.colour = half4(lerp(_Shallow.rgb, _Deep.rgb, smoothstep(0.02h, 0.85h, deep)) * light, deep);
                o.air.a = RideHazy(w);
                o.air.rgb = RideAir(w) * o.air.a;
                o.uv = float4(w.xz * 0.045 + float2(_RideClock * 0.012, _RideClock * 0.02), w.xz * 0.11 + float2(-_RideClock * 0.02, _RideClock * 0.015));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_Foam, sampler_Foam, i.uv.xy).g, b = SAMPLE_TEXTURE2D(_Foam, sampler_Foam, i.uv.zw).g;
                half deep = i.colour.a;
                half edge = 0.012h + 0.014h * sin(_RideClock * 0.9);
                half foam = smoothstep(edge + 0.022h, edge, deep + (a - 0.5h) * 0.05h);
                half3 c = i.colour.rgb * (0.93h + 0.18h * a) + smoothstep(0.62h, 0.80h, a * b * 2.2h) * 0.35h * _RideSunLight.rgb;
                c = lerp(c, _RideSkyLight.rgb * 0.9h + _RideSunLight.rgb * 0.75h, foam);
                return half4(c * (1.0h - i.air.a) + i.air.rgb, 1);
            }
            ENDHLSL
        }
    }
}
