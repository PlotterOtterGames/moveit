// The valley's floor (2026-12-23): the grass's colour, the light and how trodden the sand is come with the corners (art/vrapo/valley.py ground); one
// read of tools/vrapo/ground.py's picture gives the grass its blades, the path its pebbles, and the line between them its ragged edge.
Shader "Tundu/VrapoGround"
{
    Properties
    {
        [NoScaleOffset] _Detail ("Blades, pebbles, the edge", 2D) = "gray" {}
        _Sand ("The path", Color) = (0.953, 0.745, 0.463, 1)
        _Trod ("Where it's trodden", Color) = (0.80, 0.545, 0.33, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VrapoCommon.hlsl"
            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
            CBUFFER_START(UnityPerMaterial)
                half4 _Sand, _Trod;
            CBUFFER_END

            struct Attributes { float4 at : POSITION; half4 colour : COLOR; half2 light : TEXCOORD0; };
            // (it covers half the picture: what a pixel is handed is packed as tight as it goes, the grass's colour and the sand's in six numbers)
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 grassSand : TEXCOORD1; half2 sand : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                half haze = Hazy(w.z);
                half3 light = _VrapoSkyLight.rgb * v.light.x + _VrapoSunLight.rgb * v.light.y;
                half3 sand = InAir(lerp(_Sand.rgb, _Trod.rgb, v.colour.a * 0.62h) * light, haze);
                o.grassSand = half4(InAir(v.colour.rgb * v.colour.rgb * light, haze), sand.r);
                o.sand = sand.gb;
                o.uv = v.at.xz * float2(0.2272727, 0.2083333);
                o.cs = TransformWorldToHClip(Falling(w));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 d = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.uv).rgb;
                // (3.65 m from the middle, give or take)
                half edge = (half)(abs(i.uv.x) * 4.4 - 4.1) + d.b * 0.9h;
                half3 grass = i.grassSand.rgb * (0.70h + 0.60h * d.r);
                // the sand is darker right under the grass's edge
                half3 sand = half3(i.grassSand.a, i.sand) * ((0.5h + d.g) * (1.0h - 0.26h * saturate(1.0h + edge * 3.2h)));
                return half4(lerp(sand, grass, saturate(edge * 9.0h + 0.5h)), 1);
            }
            ENDHLSL
        }
    }
}
