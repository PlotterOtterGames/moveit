// Zana!'s sheet (zana_ui.png) as one mesh of pictures in screen pixels (ZanaPaint): soft shades under everybody's feet, and over everybody the signs, the
// wand, petals and light. uv.z: 0 it lies over what's there, 1 it is light added to it.
Shader "Tundu/ZanaInk"
{
    Properties { [NoScaleOffset] _MainTex ("The sheet", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off ZTest Always Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _ZanaView;
            float _ZanaWide;
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; float3 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; float3 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float2 p = float2(v.at.x / _ZanaWide * 2 - 1, 1 - v.at.y / 540);
                #if UNITY_UV_STARTS_AT_TOP
                    p.y *= _ProjectionParams.x < 0 ? -1 : 1;
                #endif
                o.cs = float4(p, UNITY_NEAR_CLIP_VALUE * 0.5, 1);
                o.colour = half4(SRGBToLinear(v.colour.rgb), v.colour.a);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy) * i.colour;
                return half4(c.rgb * c.a, c.a * (1 - i.uv.z));
            }
            ENDHLSL
        }
    }
}
