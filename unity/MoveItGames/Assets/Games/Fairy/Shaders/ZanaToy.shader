// Everybody in Zana!'s garden (2026-12-24): colours in the corners, lit by one small picture of a ball that stood in the rendered garden
// (tools/zana/light.py: RGB the light / 1.6 by which way a surface faces, A what shines), the hour's own. No lamps. Corner alpha: how much it
// flaps (wings). uv: how glossy; what it is: 1 it glows (the glint in an eye, a rune's sign), 2 and 3 it takes the colour of the sign its owner wears.
Shader "Tundu/ZanaToy"
{
    Properties
    {
        _Flash ("A colour over all of it", Color) = (1, 1, 1, 0)
        _Rim ("Light round its edge", Color) = (0, 0, 0, 0)
        _Flap ("Its wings: how far up", Float) = 0
        _TintA ("The colour of its hide", Color) = (1, 1, 1, 1)
        _TintB ("The colour of what stands out from it", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_ZanaBall); SAMPLER(sampler_ZanaBall);
            CBUFFER_START(UnityPerMaterial)
                half4 _Flash, _Rim, _TintA, _TintB;
                float _Flap;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; half4 colour : COLOR; half2 shine : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; half4 colour : COLOR; half4 add : TEXCOORD1; float2 ball : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = v.at.xyz;
                float a = v.colour.a * _Flap;
                p.y += a * abs(p.x);
                p.x *= 1 - 0.35 * a * a;
                float3 w = TransformObjectToWorld(p);
                o.cs = TransformWorldToHClip(w);
                float3 n = TransformObjectToWorldNormal(v.normal);
                // by the way to the eye, not only the camera's own axis: a thing at the picture's side is lit as one in its middle
                float3 e = normalize(GetCameraPositionWS() - w), r = normalize(cross(float3(0, 1, 0), -e)), u = cross(-e, r);
                float3 q = normalize(float3(dot(n, r), dot(n, u), dot(n, e)));
                o.ball = q.xy * 0.485 + 0.5;
                half edge = saturate(1 - q.z);
                half what = v.shine.y;
                half3 own = v.colour.rgb * (what > 2.5h ? _TintB.rgb : what > 1.5h ? _TintA.rgb : half3(1, 1, 1));
                o.colour = half4(lerp(own, _Flash.rgb, _Flash.a) * 1.6h, v.shine.x * (1 - _Flash.a));
                o.add = half4(_Rim.rgb * (edge * edge * _Rim.a), max(what > 0.5h && what < 1.5h ? 1.0h : 0.0h, _Flash.a));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_ZanaBall, sampler_ZanaBall, i.ball);
                half3 c = i.colour.rgb * lerp(m.rgb, half3(0.62h, 0.62h, 0.62h), i.add.a) + m.a * m.a * i.colour.a + i.add.rgb;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
