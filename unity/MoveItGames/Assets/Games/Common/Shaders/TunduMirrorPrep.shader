// Vishu!'s camera picture without its grain (a quad drawn into a texture by MirrorLook): the new frame mixed with the last result where nothing moved (a
// dim room's picture is noisy; still parts settle over a few frames, moving parts take the new frame at once: no ghosts). _Region (xy origin, zw size, in
// the texture's 0..1): only the part of the picture the player is in.
Shader "Hidden/Tundu/MirrorPrep"
{
    Properties
    {
        _MainTex ("New frame", 2D) = "white" {}
        _PrevTex ("Last result", 2D) = "black" {}
        _Keep ("How much of the last result a still pixel keeps", Range(0, 0.95)) = 0.62
        _Still ("Changes below this are noise (sqrt space)", Float) = 0.035
        _Moving ("Changes above this are movement", Float) = 0.10
    }

    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_PrevTex);
            SAMPLER(sampler_PrevTex);
            float4 _Region;
            half _Keep, _Still, _Moving;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float4 region = any(_Region.zw) ? _Region : float4(0, 0, 1, 1);
                o.positionCS = TransformObjectToHClip(float3(region.xy + v.positionOS.xy * region.zw, v.positionOS.z));
                o.uv = region.xy + v.uv * region.zw;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 cur = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                half3 prev = SAMPLE_TEXTURE2D(_PrevTex, sampler_PrevTex, i.uv).rgb;
                half3 d = abs(sqrt(cur) - sqrt(prev));
                half diff = max(d.r, max(d.g, d.b));
                half keep = _Keep * (1.0 - smoothstep(_Still, _Moving, diff));
                return half4(lerp(cur, prev, keep), 1.0);
            }
            ENDHLSL
        }

        // The light the player stands in (2 x 1 pixels): left the room's average colour, right the light on their face with a little of the room's.
        // Mixed into the last measurement (_Ease), so the picture's brightness never jumps.
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);        // the picture small, with mip levels
            SAMPLER(sampler_MainTex);
            float4 _FaceAt;             // xy: the face in it
            half _Ease;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 room = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, float2(0.5, 0.5), 8).rgb;
                half3 face = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, _FaceAt.xy, 1).rgb;
                half3 light = dot(room * 0.35 + face * 0.65, half3(0.299, 0.587, 0.114)).xxx;
                return half4(i.uv.x < 0.5 ? room : light, _Ease);
            }
            ENDHLSL
        }
    }
}
