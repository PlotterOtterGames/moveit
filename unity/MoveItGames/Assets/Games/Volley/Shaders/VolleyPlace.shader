// What stands on Volejboll!'s beach and round its bay: a corner knows its colour (as its square root), how much sky and sun reach it (uv: worked out in
// Blender, art/volley/beach.py), how much the wind moves it (alpha). _Far: the bay and the clouds, whose alpha is the haze on them.
// _WATCH: the people along the court: they look after the ball and throw their arms up when it was a good one (uv2: where they sit; uv3, uv4: the way each corner
// goes then, whether it is a head's; alpha: which way they face).
Shader "Tundu/VolleyPlace"
{
    Properties
    {
        [Toggle] _Far ("The bay, the clouds: their haze is in their corners", Float) = 0
        [Toggle(_WATCH)] _Watch ("People watching", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_vertex _WATCH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VolleyCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Far;
                float _Watch;
            CBUFFER_END

            struct Attributes
            {
                float4 at : POSITION; half4 colour : COLOR; half2 light : TEXCOORD0;
            #if defined(_WATCH)
                float2 seat : TEXCOORD1; float2 raise : TEXCOORD2; float2 more : TEXCOORD3;
            #endif
            };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 at = v.at.xyz;
            #if defined(_WATCH)
                float who = frac(sin(dot(v.seat, float2(12.9898, 78.233))) * 43758.5453);
                // some throw their arms up at once, some a little later, a few only clap along
                float up = saturate(_VolleyBall.w * 1.5 - who * 0.5) * (0.78 + 0.22 * sin(_VolleyClock * 10.0 + who * 40.0));
                at += float3(v.raise, v.more.x) * up;
                at.y += up * 0.07 * abs(sin(_VolleyClock * 7.5 + who * 20.0)) + 0.006 * sin(_VolleyClock * 1.7 + who * 30.0);
                // the head goes after the ball, as far as a neck does
                float2 to = _VolleyBall.xz - v.seat;
                float turn = atan2(to.x, to.y) - v.colour.a * 6.2831853;
                turn = turn - 6.2831853 * floor(turn / 6.2831853 + 0.5);
                turn = clamp(turn, -1.15, 1.15) * v.more.y * (0.8 + 0.3 * who);
                float s, c;
                sincos(turn, s, c);
                float2 q = at.xz - v.seat;
                at.xz = v.seat + float2(q.x * c + q.y * s, -q.x * s + q.y * c);
            #endif
                float3 w = TransformObjectToWorld(at);
                half3 lit = v.colour.rgb * v.colour.rgb * (_VolleySkyLight.rgb * v.light.x + _VolleySunLight.rgb * v.light.y);
                if (_Far > 0.5)
                {
                    o.colour = lerp(lit, _VolleyFar.rgb, v.colour.a);
                }
                else
                {
            #if !defined(_WATCH)
                    // the breeze off the sea
                    w.xz += v.colour.a * (0.075 * sin(_VolleyClock * 1.7 + at.x * 0.6 + at.z * 0.4) + 0.03 * sin(_VolleyClock * 4.3 + at.x * 2.1)) * float2(0.8, -0.5);
            #endif
                    o.colour = VolleyInAir(lit, VolleyHazy(w));
                }
                o.cs = TransformWorldToHClip(w);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(i.colour, 1); }
            ENDHLSL
        }
    }
}
