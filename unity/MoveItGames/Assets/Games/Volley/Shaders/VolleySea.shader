// The sea: turquoise over the sand, blue further out (its corners' colours); little waves run up the beach and leave their foam (one read of tools/volley/sand.py's
// volley_sea.png), far out the sun glitters on it. A corner's alpha is how far out it lies: (metres + 1.6) / 16.
Shader "Tundu/VolleySea"
{
    Properties { [NoScaleOffset] _Foam ("R foam, G glints", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+12" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VolleyCommon.hlsl"
            TEXTURE2D(_Foam); SAMPLER(sampler_Foam);
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; };
            struct Varyings { float4 cs : SV_POSITION; float4 uv : TEXCOORD0; half4 colour : TEXCOORD1; float3 waves : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.at.xyz);
                float t = _VolleyClock, out_ = v.colour.a * 16.0 - 1.6;
                // it breathes: the edge comes up the sand and goes back
                float up = 0.030 * sin(t * 0.75 + w.x * 0.10) + 0.012 * sin(t * 1.31 - w.x * 0.23);
                w.y += up;
                half k = saturate(distance(w.xz, _WorldSpaceCameraPos.xz) / 420.0);
                o.colour = half4(lerp(v.colour.rgb * v.colour.rgb * _VolleySeaLight.rgb, _VolleyFar.rgb, k * 0.55h), v.colour.a >= 0.995h ? 1 : 0);
                // where the water meets the sand now; the wave on its way in (one after the other, not everywhere at once)
                float edge = 0.4 - 10.0 * up;
                float go = frac(t * 0.085 + 0.13 * sin(w.x * 0.11) + 0.07 * sin(w.x * 0.31));
                o.waves = float3(edge, lerp(8.5, edge, go), sin(go * 3.14159) );
                o.uv = float4(w.x * 0.13 + 0.02 * t, out_ * 0.17 + 0.05 * t, out_, w.x);
                o.cs = TransformWorldToHClip(w);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // (far out the same picture, pressed flat by the distance)
                half far = i.colour.a;
                half2 n = SAMPLE_TEXTURE2D(_Foam, sampler_Foam, i.uv.xy).rg;
                float d = i.uv.z;
                half lace = n.r;
                half shore = saturate(1.0 - (d - i.waves.x) / (0.30 + 0.55 * lace));
                half line_ = saturate(1.0 - abs(d - i.waves.y) / (0.16 + 0.30 * lace)) * i.waves.z;
                half behind = saturate((d - i.waves.y) / 2.4) * saturate(1.0 - (d - i.waves.y) / 2.4) * lace * 1.5 * i.waves.z;
                half foam = saturate(shore * 0.95h + line_ * 0.85h + behind * 0.55h) * (1.0h - far);
                half3 c = i.colour.rgb * (0.94h + 0.13h * n.g);
                c = lerp(c, (_VolleySkyLight.rgb * 0.9h + _VolleySunLight.rgb * 0.75h), foam);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
