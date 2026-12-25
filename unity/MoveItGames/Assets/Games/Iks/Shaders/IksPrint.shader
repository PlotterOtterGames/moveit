// A photo of Iks!'s on its paper, with the shade it throws: one quad. _Shape: the paper's width and height, the border round the picture, the shade's reach (booth pixels).
Shader "Tundu/IksPrint"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("The photo", 2D) = "white" {}
        _Paper ("The paper", Color) = (1, 0.98, 0.93, 1)
        _Shape ("Width, height, border, shade", Vector) = (400, 300, 14, 20)
        _Alpha ("There", Range(0, 1)) = 1
        _Top ("Nothing of it above this (from its middle, booth pixels, y down)", Float) = -100000
    }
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
                half4 _Paper;
                float4 _Shape;
                half _Alpha;
                float _Top;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; };
            struct Varyings { float4 cs : SV_POSITION; float4 p : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float2 p = v.at.xy * (_Shape.xy + 2.0 * _Shape.w);           // from its middle, booth pixels (y down)
                o.cs = TransformObjectToHClip(float3(p, 0));
                float2 in2 = _Shape.xy - 2.0 * _Shape.z;
                o.p = float4(p, p.x / in2.x + 0.5, 0.5 - p.y / in2.y);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 h = _Shape.xy * 0.5;
                float r = _Shape.z * 0.35;
                float2 q = abs(i.p.xy) - h + r;
                float d = length(max(q, 0.0)) - r;                             // out of the paper's edge
                float2 s = abs(i.p.xy - float2(0.0, _Shape.w * 0.3)) - h + _Shape.w * 0.5;
                half shade = 1.0 - saturate((length(max(s, 0.0)) - _Shape.w * 0.3) / (_Shape.w * 0.95));
                half paper = saturate(0.5 - d);
                float2 e = h - _Shape.z - abs(i.p.xy);
                half in1 = saturate(min(e.x, e.y) + 0.5);
                half3 c = lerp(_Paper.rgb, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.p.zw).rgb, in1);
                half a = paper + (1.0h - paper) * shade * shade * 0.42h;
                return half4(c * paper, a) * (_Alpha * saturate(i.p.y - _Top));
            }
            ENDHLSL
        }
    }
}
