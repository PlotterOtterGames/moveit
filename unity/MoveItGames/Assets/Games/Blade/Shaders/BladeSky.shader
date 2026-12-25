// The sky over Dueli!'s places: blue from the horizon up at the corners, the clouds from one small picture (tools/blade/sky.py: R how
// bright, G how much), drawn last where nothing else is. It wanders a little (_BladeClock).
Shader "Tundu/BladeSky"
{
    Properties { [NoScaleOffset] _Clouds ("Clouds", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+60" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            half4 _BladeSkyLow, _BladeSkyHigh, _BladeCloudDark, _BladeCloudLight;
            float _BladeClock;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 blue : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = v.positionOS.xyz + _WorldSpaceCameraPos;
                o.positionCS = TransformWorldToHClip(world);
            #if UNITY_REVERSED_Z
                o.positionCS.z = o.positionCS.w * 0.000002;
            #else
                o.positionCS.z = o.positionCS.w * 0.999998;
            #endif
                o.blue = lerp(_BladeSkyLow.rgb, _BladeSkyHigh.rgb, saturate(v.uv.y * 1.5));
                o.uv = v.uv + float2(_BladeClock * 0.00035, 0);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half2 c = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, i.uv).rg;
                return half4(lerp(i.blue, lerp(_BladeCloudDark.rgb, _BladeCloudLight.rgb, c.r), c.g), 1);
            }
            ENDHLSL
        }
    }
}
