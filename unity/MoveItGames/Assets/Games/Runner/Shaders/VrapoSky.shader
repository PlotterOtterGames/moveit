// The sky over the valley (2026-12-23): from what the distance fades into, up to the hour's blue; stars at night. Drawn last, where nothing else is.
// The dome's corners carry how high they are (uv.x 0 the horizon .. 1) and, for the stars, how bright (uv.y).
Shader "Tundu/VrapoSky"
{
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
            #include "VrapoCommon.hlsl"
            half4 _VrapoTop;    // a: how much night it is

            struct Attributes { float4 at : POSITION; half2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.cs = TransformWorldToHClip(v.at.xyz + _WorldSpaceCameraPos);
            #if UNITY_REVERSED_Z
                o.cs.z = o.cs.w * 0.000002;
            #else
                o.cs.z = o.cs.w * 0.999998;
            #endif
                // warm right over the ground, then the light blue of the distance, then the top's
                half3 blue = lerp(lerp(_VrapoHaze.rgb, _VrapoFar.rgb, saturate(v.uv.x * 3.4h)), _VrapoTop.rgb, saturate(v.uv.x * 1.35h - 0.30h));
                o.colour = lerp(blue, half3(1.0h, 0.97h, 0.86h), saturate(v.uv.y * _VrapoTop.a));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(i.colour, 1); }
            ENDHLSL
        }
    }
}
