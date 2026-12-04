// Shpata!'s duelling places (URP), the overhaul of 2026-11-24: art/sword/places.py's kit lit at the vertices like
// Superboks!'s arenas (Tundu/Arena: on the box at 200-300 MHz every vertex runs the light and the pixel is nearly free).
//
// The kit carries its own colours: vertex colour rgb = the colour (linear), a = baked ambient occlusion (the water's: its
// foam); uv0.y = how much it glows (lanterns, torches, windows, runes). The light: a soft toon terminator (wrapped), the
// shade a colour of its own per place, the sky's light from above and the water's bounce from below, a rim of light on
// the edges, the occlusion; then the haze: the further and the lower, the more it melts into the place's air.
// Globals set by SwordWorld for each place: _PlaceShade, _PlaceSky, _PlaceBounce, _PlaceRim (rgb, a = strength),
// _PlaceRimShade, _PlaceHaze (near), _PlaceHazeFar, _PlaceFog (start, end, most, height falloff), _PlaceNight (0 .. 1),
// _PlaceWater (wave height m, glint, fresnel, ripple scale), _PlaceFoam (rgb), _PlaceSplash (x, z, start time, strength).
//
//   _PLANKS  the walkway: uv0.x = the plank's index; _PlankDrop[i] = how far it has dropped (m: the game shakes it a little
//            before it falls in sudden death), tipping as it goes; past 11 m it's gone. _PlankInfo = (the first plank's
//            middle z, a plank's length, its middle's height)
//   _WATER   the water: waves at the vertices, the light, the sky's reflection at grazing angles and a glint at the
//            vertices, the foam (vertex alpha) rippling per pixel, the rings of a splash
//   _SKY     a dome round the camera, its colours painted in by the kit (unlit), drawn at the far plane; uv0.x = 1 (the sun,
//            the moon) a hair in front of it
//   _LITE    far things: no rim
Shader "Tundu/Place"
{
    Properties
    {
        _Softness ("Terminator Softness", Range(0.02, 0.8)) = 0.22
        _Wrap ("Light Wrap", Range(0, 1)) = 0.45
        _Ambient ("Sky Ambient", Range(0, 1.5)) = 0.55
        _AOStrength ("Ambient Occlusion", Range(0, 1)) = 0.85
        _Glow ("Glow Boost", Range(0, 4)) = 1.35
        _FogScale ("Haze taken", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _SKY _WATER _PLANKS
            #pragma multi_compile_local _ _LITE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Softness;
                half _Wrap;
                half _Ambient;
                half _AOStrength;
                half _Glow;
                half _FogScale;
                half _Cull;
            CBUFFER_END

            float4 _PlaceShade, _PlaceSky, _PlaceBounce, _PlaceRim, _PlaceRimShade, _PlaceHaze, _PlaceHazeFar, _PlaceFog;
            float4 _PlaceWater, _PlaceFoam, _PlaceSplash, _PlankInfo;
            float _PlaceNight;
            float _PlankDrop[24];

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 colour : TEXCOORD0;
            #if defined(_WATER)
                half4 foam : TEXCOORD1;      // rgb: the foam's lit colour, a: how much foam
                float3 water : TEXCOORD2;    // world x, z, the haze kept for the foam
            #endif
            };

            // the haze: further away and lower, more of it (glowing things shine through)
            half3 Haze(half3 colour, float3 ws, half glow)
            {
                float dist = distance(ws, _WorldSpaceCameraPos);
                half k = saturate((dist - _PlaceFog.x) / max(1.0, _PlaceFog.y - _PlaceFog.x));
                k = k * (2.0h - k);
                half low = saturate(1.0h - max(0.0, ws.y) * _PlaceFog.w);
                k *= lerp(0.6h, 1.0h, low) * _PlaceFog.z * _FogScale * (1.0h - glow * 0.65h);
                half3 haze = lerp(_PlaceHaze.rgb, _PlaceHazeFar.rgb, saturate((dist - _PlaceFog.x) / max(1.0, _PlaceFog.y * 1.5 - _PlaceFog.x)));
                return lerp(colour, haze, k);
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
            #if defined(_SKY)
                // the dome follows the camera (it's far): its colours as painted, at the far plane (the sun and the moon a
                // hair in front of it)
                float3 ws = TransformObjectToWorld(v.positionOS.xyz) + _WorldSpaceCameraPos;
                o.positionCS = TransformWorldToHClip(ws);
                float nudge = v.uv.x * 4e-6;
            #if UNITY_REVERSED_Z
                o.positionCS.z = o.positionCS.w * (1e-6 + nudge);
            #else
                o.positionCS.z = o.positionCS.w * (1.0 - 1e-6 - nudge);
            #endif
                o.colour = v.color.rgb;
                return o;
            #else
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = normalize(TransformObjectToWorldNormal(v.normalOS));
            #if defined(_PLANKS)
                // sudden death: this plank drops, tipping round its middle as it goes; deep enough, it's gone
                int plank = (int)(v.uv.x + 0.5);
                float drop = _PlankDrop[plank];
                if (drop > 11.0)
                {
                    o.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                    return o;
                }
                if (drop > 0.0)
                {
                    float zc = _PlankInfo.x + _PlankInfo.y * plank;
                    float tip = min(drop * 0.55, 1.3) * ((plank & 1) ? 1.0 : -0.8);
                    float s, c;
                    sincos(tip, s, c);
                    float dz = ws.z - zc, dy = ws.y - _PlankInfo.z;
                    ws.z = zc + dz * c - dy * s;
                    ws.y = _PlankInfo.z + dz * s + dy * c - drop;
                }
            #endif
                float3 view = normalize(GetWorldSpaceViewDir(ws));
                Light light = GetMainLight();
            #if defined(_WATER)
                // little waves at the vertices; their slopes tip the normal
                float t = _Time.y;
                float a1 = ws.x * 0.9 + t * 1.3, a2 = ws.z * 0.7 - t * 1.05;
                ws.y += _PlaceWater.x * (sin(a1) + sin(a2)) * 0.5;
                n = normalize(float3(-cos(a1) * 0.45 * _PlaceWater.x * 4.0, 1.0, -cos(a2) * 0.35 * _PlaceWater.x * 4.0));
                view = normalize(GetWorldSpaceViewDir(ws));
                o.positionCS = TransformWorldToHClip(ws);
                half3 albedo = v.color.rgb;
                half ndl = saturate(dot(n, light.direction));
                half3 colour = albedo * (light.color * lerp(0.7h, 1.0h, ndl) + lerp(_PlaceBounce.rgb, _PlaceSky.rgb, 0.8h) * _Ambient);
                half fresnel = pow(1.0h - saturate(dot(n, view)), 3.0h) * _PlaceWater.z;
                colour = lerp(colour, _PlaceSky.rgb * 1.15h, fresnel);
                half3 h = normalize(light.direction + view);
                colour += light.color * pow(saturate(dot(n, h)), 48.0h) * _PlaceWater.y;
                o.colour = Haze(colour, ws, 0.0h);
                half3 foamLit = _PlaceFoam.rgb * (light.color * 0.75h + _PlaceSky.rgb * 0.35h);
                o.foam = half4(Haze(foamLit, ws, 0.0h), v.color.a);
                o.water = float3(ws.x, ws.z, 0.0);
                return o;
            #else
                o.positionCS = TransformWorldToHClip(ws);
                half3 albedo = v.color.rgb;
                half glow = saturate(v.uv.y);

                half ndl = dot(n, light.direction);
                half wrapped = (ndl + _Wrap) / (1.0h + _Wrap);
                half lit = smoothstep(0.5h - _Softness, 0.5h + _Softness, wrapped);
                half3 direct = lerp(_PlaceShade.rgb, light.color, lit);
                half3 ambient = lerp(_PlaceBounce.rgb, _PlaceSky.rgb, saturate(n.y * 0.5h + 0.5h)) * _Ambient;
                half occ = lerp(1.0h, v.color.a, _AOStrength);
                half3 colour = albedo * (direct * lerp(1.0h, occ, 0.6h) + ambient * occ);
            #if !defined(_LITE)
                half f = 1.0h - saturate(dot(n, view));
                half rim = f * f * f * _PlaceRim.a * (0.35h + 0.65h * occ);
                colour += lerp(_PlaceRimShade.rgb * 0.6h, _PlaceRim.rgb, lit) * rim;
            #endif
                // glowing parts: their own colour, brighter at night
                colour = lerp(colour, albedo * _Glow * (1.0h + _PlaceNight * 0.5h), glow);
                o.colour = Haze(colour, ws, glow);
                return o;
            #endif
            #endif
            }

            half4 frag(Varyings i) : SV_Target
            {
            #if defined(_WATER)
                // the foam ripples (two sines a pixel), and the rings of a splash
                float t = _Time.y;
                float2 p = i.water.xy * _PlaceWater.w;
                half ripple = 0.5h + 0.5h * sin(p.x * 4.1 + t * 1.7) * sin(p.y * 3.7 - t * 1.3);
                half foam = saturate(i.foam.a * 1.6h - 0.35h + (ripple - 0.5h) * 0.9h * i.foam.a);
                float age = t - _PlaceSplash.z;
                if (age > 0.0 && age < 2.2)
                {
                    float d = distance(i.water.xy, _PlaceSplash.xy);
                    half ring = saturate(1.0 - abs(d - (0.4 + age * 2.6)) / 0.35) * saturate(1.0 - age / 2.2);
                    foam = max(foam, ring * _PlaceSplash.w);
                }
                return half4(lerp(i.colour, i.foam.rgb, foam), 1.0h);
            #else
                return half4(i.colour, 1.0h);
            #endif
            }
            ENDHLSL
        }
    }
}
