// Everything of light and vapour (SpaceFx: one mesh a camera): a corner's colour times the sheet's shape (yjet_fx.png). uv.z: 1 adds light, 0 covers.
Shader "Tundu/YjetGlow"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Shapes", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes { float4 at : POSITION; half4 colour : COLOR; float3 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; float3 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.cs = TransformWorldToHClip(TransformObjectToWorld(v.at.xyz));
                o.colour = v.colour;
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy);
                half a = t.a * i.colour.a;
                return half4(i.colour.rgb * a, a * (1.0h - (half)i.uv.z));
            }
            ENDHLSL
        }
    }
}
