// Who steps out of a card (art/home/pack.py): one picture of its loop. uv is the place in parts of the card; each picture is cut to what is on it.
Shader "Tundu/HomeFigure"
{
    Properties { [NoScaleOffset] _MainTex ("The loop", 2D) = "black" {} }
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
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _At, _Uv;        // where the picture is on the card, and on its sheet (from xy, so large zw)
            float4 _Look;           // x how much it shows, y how dark
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; float2 t : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.cs = TransformObjectToHClip(v.at.xyz);
                o.t = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 k = (i.t - _At.xy) / _At.zw;
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, _Uv.xy + k * _Uv.zw);
                float2 in_ = step(0, k) * step(k, 1);
                c.rgb *= 1 - _Look.y;
                return c * _Look.x * in_.x * in_.y;
            }
            ENDHLSL
        }
    }
}
