// A card of the home screen: a thick board with round corners, a picture let into it, its shade on the floor. Everything but the picture is worked out here, so its edges are sharp at every size.
// The quad is larger than the card; uv is the place on it in the card's own pixels (440 x 587, the middle is 0, 0).
Shader "Tundu/HomeCard"
{
    Properties { [NoScaleOffset] _MainTex ("The nine pictures", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off ZTest Always Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _Uv;                 // the picture on the sheet (xy its size, zw from where)
            float4 _Half;               // xy half the card, z its corners, w its rim
            float4 _Look;               // x a screen's pixel in the card's, y how much it shows, z how dark, w the floor's shade
            half4 _Rim, _Side;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; float2 p : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.cs = TransformObjectToHClip(v.at.xyz);
                o.p = v.uv;
                return o;
            }
            float Board(float2 p, float2 h, float r)
            {
                float2 q = abs(p) - h + r;
                return length(max(q, 0)) + min(max(q.x, q.y), 0) - r;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 h = _Half.xy;
                float px = _Look.x, r = _Half.z;
                float face = Board(i.p, h, r);
                // the board's side: the same shape a little lower and to the right, and the way between
                float side = min(Board(i.p - float2(2.5, -5), h, r), Board(i.p - float2(5, -10), h, r));
                half onFace = saturate(0.5 - face / px), onSide = saturate(0.5 - side / px);
                // the shade: under its foot on the floor, and a soft one round it
                float2 q = (i.p - float2(8, -h.y - 8)) / float2(h.x * 1.10, 26);
                half shade = _Look.w * 0.55h * exp(-dot(q, q) * 1.5);
                shade = max(shade, _Look.w * 0.26h * saturate(1 - max(side + 4, 0) / 40) * saturate(1 - max(side + 4, 0) / 40));
                half4 c = half4(0, 0, 0, shade);
                c = lerp(c, half4(_Side.rgb, 1), onSide);
                float2 t = i.p / (2 * h) + 0.5;
                half3 pic = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, t * _Uv.xy + _Uv.zw).rgb;
                float in_ = face + _Half.w;      // under 0: inside the rim
                pic *= 1 - 0.22h * saturate(1 + in_ / 12) * saturate(1 + in_ / 12);
                half3 board = lerp(_Rim.rgb, pic, saturate(0.5 - in_ / px));
                c = lerp(c, half4(board, 1), onFace);
                c.rgb *= 1 - _Look.z;
                return c * _Look.y;
            }
            ENDHLSL
        }
    }
}
