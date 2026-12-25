// The sky (2026-12-24): bright air over the planet's edge, deeper and deeper upward, night and stars at the top; out in space night all round. One dome round
// the camera, its colours at the corners; _STARS: the stars, little quads on the same dome (uv: across one; colour: its light, alpha: how it twinkles).
Shader "Tundu/YjetSky"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+100" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _STARS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "YjetCommon.hlsl"
            float4 _YjetDip;    // the horizon's dip: sine, cosine
            half4 _YjetNightHigh, _YjetNightLow;    // the night's own colours (w: 1 = given)

            struct Attributes { float4 at : POSITION; half4 colour : COLOR; half2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; half2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 d = v.at.xyz;
                o.cs = TransformWorldToHClip(d * 100.0 + _WorldSpaceCameraPos);
            #if UNITY_REVERSED_Z
                o.cs.z = o.cs.w * 0.000002;
            #else
                o.cs.z = o.cs.w * 0.999998;
            #endif
                d = normalize(d);
                // how high over the planet's edge (its sine)
                float s = dot(d, _YjetUp.xyz);
                float up = s * _YjetDip.y + sqrt(saturate(1.0 - s * s)) * _YjetDip.x;
                o.uv = v.uv;
            #if defined(_STARS)
                half seen = lerp(1.0h, smoothstep(0.34h, 0.95h, (half)up), (half)_YjetUp.w);
                half tw = 0.80h + 0.20h * sin(_Time.y * (1.0 + 2.0 * v.colour.a) + v.colour.a * 40.0);
                o.colour = half4(v.colour.rgb * tw * seen, 0);
            #else
                half k = saturate((half)up);
                half3 night = lerp(half3(0.030h, 0.034h, 0.120h), half3(0.012h, 0.014h, 0.062h), saturate((half)d.y * 0.5h + 0.5h));
                night = lerp(night, lerp(_YjetNightLow.rgb, _YjetNightHigh.rgb, smoothstep(0.0h, 1.0h, saturate((half)d.y * 0.62h + 0.46h))), _YjetNightHigh.w);
                // the galaxy's own band, where most of the stars are (SpaceSky.Stars)
                half band = (half)dot(d, float3(0.2106, 0.7880, 0.5785));
                night += _YjetNightLow.rgb * (exp(-band * band * 14.0h) * 0.42h * _YjetNightHigh.w);
                half3 day = lerp(lerp(_YjetAir.rgb, half3(1, 1, 1), 0.42h), _YjetAir.rgb, saturate(k * 7.0h));
                day = lerp(day, _YjetHigh.rgb, smoothstep(0.04h, 0.52h, k));
                day = lerp(day, _YjetHigh.rgb * half3(0.34h, 0.36h, 0.52h), smoothstep(0.42h, 1.0h, k));
                o.colour = half4(lerp(night, day, (half)_YjetUp.w), 1);
            #endif
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
            #if defined(_STARS)
                half r = saturate(1.0h - dot(i.uv, i.uv));
                return half4(i.colour.rgb * r * r, 0);
            #else
                return half4(i.colour.rgb, 1);
            #endif
            }
            ENDHLSL
        }
    }
}
