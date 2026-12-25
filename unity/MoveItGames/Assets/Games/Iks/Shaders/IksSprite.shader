// Iks!'s sheet (tools/iks/hud.py) and its lamps as one mesh of pictures in booth pixels. uv.z: 0 it lies over what's there, 1 it is light added to it.
Shader "Tundu/IksSprite"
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
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; float3 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; float3 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.cs = TransformObjectToHClip(v.at.xyz);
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
