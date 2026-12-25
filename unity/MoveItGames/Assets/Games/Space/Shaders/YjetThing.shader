// What stands on the planets (art/space): a corner's colour (its square root), how open it is, how it glows; all of the light at the corners.
Shader "Tundu/YjetThing"
{
    Properties
    {
        _Flash ("White", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nolightprobe nolightmap nolodfade
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "YjetCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Flash;
            CBUFFER_END

            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; half4 colour : COLOR; half2 sky : TEXCOORD0; half2 kind : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : COLOR; };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                float3 foot = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float3 side = float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20);
                w += side * (v.colour.a * 0.10 * sin(_Time.y * 1.7 + dot(foot, float3(0.31, 0.23, 0.29)) + v.at.y * 0.5));
                o.cs = TransformWorldToHClip(w);
                half3 n = (half3)normalize(mul((float3x3)UNITY_MATRIX_M, v.normal));
                half3 c = v.colour.rgb * v.colour.rgb;
                // no two of them quite alike
                half tone = 0.94h + 0.12h * (half)frac(dot(foot, float3(0.137, 0.271, 0.193)));
                half3 lit = lerp(c * tone * Lit(n, v.sky.x) * lerp(1.34h, 1.0h, (half)_YjetUp.w), c * 1.1h, v.sky.y);     // (out in the night a little brighter: they stand against the dark)
                half4 haze = Hazed(w, 0);
                o.colour = lerp(lerp(lit, half3(1, 1, 1), _Flash), haze.rgb, haze.a);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(i.colour, 1); }
            ENDHLSL
        }
    }
}
