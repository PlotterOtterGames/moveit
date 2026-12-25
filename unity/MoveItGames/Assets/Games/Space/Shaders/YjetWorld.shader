// A small round world (2026-12-24 night): one ball of 6 500 corners, near and far the same. Its colours are its map's heights through its own ramp, as in the
// galaxy of 2026-11-14; the light and a rim of air at the corners. Nobody has been there: it sleeps in the moonlight. Somebody lands: its colours run round it
// from there (_Wake: that place; w: how far they have come, m), only as far as he has seen it. One he doesn't know is a dark ball from far away (_Mist).
Shader "Tundu/YjetWorld"
{
    Properties
    {
        [NoScaleOffset] _Faces ("The maps' cube faces", 2DArray) = "" {}
        [NoScaleOffset] _Dabs ("Brush dabs", 2D) = "gray" {}
        [NoScaleOffset] _Ramp ("This planet's colours by height", 2D) = "white" {}
        _Place ("First slice, the sea's height, by latitude, how much the map counts beside the ground", Vector) = (0, 0.5, 0, 0.5)
        _Feel ("How ragged, how strong the fine dabs, foam, the dabs' size", Vector) = (0.05, 0.3, 1, 5)
        _Own ("Its air", Color) = (0.6, 0.8, 1, 1)
        _Wake ("Where its colours come from, how far they are (m)", Vector) = (0, 1, 0, 1000)
        _Middle ("Its middle, its radius", Vector) = (0, 0, 0, 20)
        _Mist ("How dark it is from far away, how much the colours' front glows", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "YjetCommon.hlsl"
            TEXTURE2D_ARRAY(_Faces); SAMPLER(sampler_Faces);
            TEXTURE2D(_Dabs); SAMPLER(sampler_Dabs);
            TEXTURE2D(_Ramp); SAMPLER(sampler_Ramp);
            CBUFFER_START(UnityPerMaterial)
                float4 _Place, _Feel, _Wake, _Middle, _Mist;
                half4 _Own;
            CBUFFER_END

            // uv: where on the face, which face, the ground's own height on the map; colour: how open to the sky
            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; half4 colour : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 cs : SV_POSITION;
                float3 uv : TEXCOORD0;
                half4 light : TEXCOORD1;    // (w: the ground's height)
                half4 rim : TEXCOORD2;      // (w: latitude)
                float wave : TEXCOORD3;     // how long ago the colours came by here (m; under 0: not yet)
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                o.cs = TransformWorldToHClip(w);
                o.uv = float3(v.uv.xy, v.uv.z + _Place.x);
                half3 up = (half3)normalize(v.at.xyz), n = (half3)normalize(v.normal);
                half3 light = Lit(n, v.colour.r);
                o.light = half4(light, v.uv.w);
                // the air one looks through at its edge: brighter on the day's side
                half3 to = (half3)normalize(_WorldSpaceCameraPos - w);
                half edge = pow(1.0h - saturate(dot(up, to)), 3.0h);
                o.rim = half4(_Own.rgb * edge * (0.22h + 0.72h * saturate(light.g)), up.y * 0.5h + 0.5h);
                o.wave = _Wake.w - acos(clamp(dot(up, _Wake.xyz), -1.0, 1.0)) * _Middle.w;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half map = SAMPLE_TEXTURE2D_ARRAY(_Faces, sampler_Faces, i.uv.xy, i.uv.z).r;
                half2 dab = SAMPLE_TEXTURE2D(_Dabs, sampler_Dabs, i.uv.xy * _Feel.w).rg - 0.5h;
                half sea = (half)_Place.y;
                half h = lerp(i.light.w, map, (half)_Place.w);
                half ragged = h + dab.r * (half)_Feel.x;
                half water = sea > 0.0h ? 1.0h - smoothstep(sea - 0.003h, sea + 0.003h, h + dab.r * 0.018h) : 0.0h;
                half c = lerp(max(ragged, sea + 0.002h), min(h, sea - 0.002h), water);
                c = lerp(c, saturate(i.rim.w + (c - 0.5h) * 0.3h), (half)_Place.z);
                half4 ramp = SAMPLE_TEXTURE2D(_Ramp, sampler_Ramp, float2(c, 0.5));
                half3 albedo = ramp.rgb * (1.0h + dab.g * (half)_Feel.y * (1.0h - water));
                UNITY_BRANCH if (water > 0.01h && _Feel.z > 0.0)
                {
                    half3 wave = SAMPLE_TEXTURE2D(_Dabs, sampler_Dabs, i.uv.xy * _Feel.w * 0.62 + float2(_Time.y * 0.011, _Time.y * 0.007)).rgb;
                    half shore = (sea - h) * 34.0h + wave.r * 1.1h - 0.75h - 0.35h * sin(_Time.y * 0.9 + wave.g * 5.0h);
                    half foam = saturate(1.0h - abs(shore) * 2.6h);
                    half glint = wave.b * saturate((dab.r + 0.16h + 0.18h * sin(_Time.y * 0.7 + i.uv.x * 40.0)) * 3.0h);
                    albedo = lerp(albedo, half3(1, 1, 1), saturate(foam * 0.75h + glint * 0.5h) * water * (half)_Feel.z);
                }
                // asleep: the same land in the moonlight
                half grey = dot(albedo, half3(0.30h, 0.50h, 0.20h));
                half3 night = lerp(albedo, grey * half3(0.62h, 0.78h, 1.30h), 0.72h) * 0.62h;
                half awake = smoothstep(-0.7h, 0.7h, (half)clamp(i.wave, -8.0, 8.0) + dab.r * 4.0h);
                half3 colour = lerp(night, albedo, awake) * i.light.rgb;
                colour = lerp(colour, ramp.rgb * 1.15h, ramp.a * lerp(0.45h, 1.0h, awake));
                // the front of the colours glows as it goes by
                half front = saturate(1.0h - abs((half)clamp(i.wave - 0.6, -8.0, 8.0) + dab.r * 4.0h) * 0.55h);
                colour += half3(1.0h, 0.80h, 0.42h) * (front * front * 0.85h * (half)_Mist.y);
                return half4(colour * (1.0h - 0.80h * (half)_Mist.x) + i.rim.rgb * (lerp(0.75h, 1.0h, awake) * (1.0h - 0.92h * (half)_Mist.x)), 1);
            }
            ENDHLSL
        }
    }
}
