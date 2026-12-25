// The beach's floor: its colour comes with the corners; one picture of the whole place says where the sun is kept off and where the sand is trodden
// (art/volley/beach.py: volley_ground.png), one that repeats gives it its ripples and footprints (tools/volley/sand.py). Leaves a 1 in the stencil: here shadows fall.
Shader "Tundu/VolleySand"
{
    Properties
    {
        [NoScaleOffset] _Ground ("R the sun, G the sky, B trodden", 2D) = "white" {}
        [NoScaleOffset] _Grain ("R ripples, G footprints, B sparkle", 2D) = "gray" {}
        _Map ("The picture's place: x, z, its size", Vector) = (-22, -22, 44, 44)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Stencil { Ref 1 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VolleyCommon.hlsl"
            TEXTURE2D(_Ground); SAMPLER(sampler_Ground);
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
                float4 _Map;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; half2 light : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; float4 uv : TEXCOORD0; half4 sky : TEXCOORD1; half3 sun : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                half3 c = v.colour.rgb * v.colour.rgb;
                half k = VolleyHazy(w);
                o.sky = half4(c * _VolleySkyLight.rgb * v.light.x, k);
                o.sun = c * _VolleySunLight.rgb * v.light.y;
                o.uv = float4((w.xz - _Map.xy) / _Map.zw, w.xz * 0.27);
                o.cs = TransformWorldToHClip(w);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 g = SAMPLE_TEXTURE2D(_Ground, sampler_Ground, i.uv.xy).rgb;
                half3 d = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, i.uv.zw).rgb;
                half h = lerp(d.r, d.g, g.b);
                // (a slope shows in the sun, hardly in the shade)
                half3 c = i.sky.rgb * (g.g * (0.80h + 0.40h * h)) + i.sun * (g.r * (0.36h + 1.28h * h) + d.b * g.r * 0.35h);
                c *= 1.0h - 0.07h * g.b;
                return half4(VolleyInAir(c, i.sky.a), 1);
            }
            ENDHLSL
        }
    }
}
