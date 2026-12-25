// Vrapo!'s valley and everything standing in it (2026-12-23): a corner knows its own colour (as its square root), how much sky it sees and how much
// sun it gets (uv: painted in Blender, art/vrapo/bake.py), and how much the wind moves it (alpha). Here they are only multiplied with the hour's
// light, at the corners; a pixel has nothing to do.
// _PACKED: the stretches, whose corners are packed small (Editor/VrapoPack.cs): the box's CPU, GPU and NPU share one memory, and a jungle's corners read
// sixty times a second in full size kept all three waiting. Where a corner is (and its sway) lies by itself, so the ones that aren't seen cost only that.
Shader "Tundu/VrapoPlace"
{
    Properties
    {
        [Toggle] _Far ("The backdrop: it never comes nearer, its haze is in its corners' alpha", Float) = 0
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
            #pragma multi_compile_instancing
            #pragma shader_feature_local_vertex _PACKED
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VrapoCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Far;
            CBUFFER_END

            struct Attributes { float4 at : POSITION; half4 colour : COLOR; half4 light : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : COLOR; };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
            #if defined(_PACKED)
                // (VrapoPack.Range, VrapoPack.Brightest)
                float3 at = v.at.xyz * float3(48, 24, 30);
                half sway = v.at.w;
                half2 light = v.light.xy * 1.5h;
            #else
                float3 at = v.at.xyz;
                half sway = v.colour.a;
                half2 light = v.light.xy;
            #endif
                float3 w = TransformObjectToWorld(at);
                half haze = _Far > 0.5 ? sway : Hazy(w.z);
                half3 lit = v.colour.rgb * v.colour.rgb * (_VrapoSkyLight.rgb * light.x + _VrapoSunLight.rgb * light.y);
                o.colour = InAir(lit, haze);
                if (_Far > 0.5)
                    w.x += sway < 0.15h ? 14.0 * sin(_Time.y * 0.05) : 0.0;    // (what has so little haze are the clouds: they drift)
                else
                {
                    // a breeze: leaves and grass lean to and fro, what's rooted stays
                    w.x += sway * 0.09 * sin(_Time.y * 1.9 + at.z * 0.7 + at.x * 0.5);
                    w = Falling(w);
                }
                o.cs = TransformWorldToHClip(w);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(i.colour, 1); }
            ENDHLSL
        }
    }
}
