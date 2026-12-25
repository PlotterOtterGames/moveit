// Vishu!'s garments (URP, unlit: the light is baked into their picture by Blender, art/dress/export.py): real meshes carried by the body's bones on the
// graphics chip. _MainTex: where alpha is 1 the stuff takes the colour the player chose (red = the light on it / 1.6, green = the shine over it), where
// it is 0 the colours are as they are. The magic fabrics are keywords: a plain garment pays nothing for them.
Shader "Tundu/Dress"
{
    Properties
    {
        [MainTexture] _MainTex ("Light, shine, chosen colour's mask", 2D) = "white" {}
        _Tint ("Chosen colour (linear: a Vector, or Unity would take it to linear again)", Vector) = (1, 1, 1, 1)
        _Deep ("The same colour in its folds (linear)", Vector) = (0.6, 0.6, 0.6, 1)
        _Pop ("Growing in: the middle (xyz), how big (w)", Vector) = (0, 0, 0, 1)
        _Swing ("Swings as: -1 not, 0 skirt, 1 cape, 2 hair", Float) = -1
        _Hat ("Hair under a hat: the brim's height (0 = no hat), the head's middle (depth), how wide and how high the hat is inside", Vector) = (0, 0, 0, 0)
        _Coat ("A skirt under a long coat: the coat's hem (height), how wide it is inside there, the body's middle (depth), how much wider than deep (0 = none)", Vector) = (0, 0, 0, 0)
        _Slim ("A stiff skirt under a coat: how much narrower", Float) = 1
        _Tuck ("A top tucked into a skirt's waistband (1)", Float) = 0
        _Front ("Hair hanging in front, a cape's yoke: this much nearer (depth)", Float) = 0
        _FrontFrom ("... from this height down", Float) = 0.22
        _Flash ("White flash of a new piece", Range(0, 1)) = 0
        _Alpha ("See-through (fairy wings)", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination", Float) = 0
        [KeywordEnum(Plain, Rainbow, Glitter, Gold, Galaxy)] _Fabric ("Magic fabric", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite On
        ZTest LEqual
        Cull [_Cull]
        Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_fragment _FABRIC_PLAIN _FABRIC_RAINBOW _FABRIC_GLITTER _FABRIC_GOLD _FABRIC_GALAXY
            #include "TunduDressCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Pop, _Hat, _Coat;
                float _Front, _FrontFrom, _Tuck, _Slim;
                half4 _Tint, _Deep;
                float _Swing, _Fabric, _Cull, _SrcBlend, _DstBlend;
                half _Flash, _Alpha;
            CBUFFER_END
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 cloth : TEXCOORD1;     // the place on the garment, in torso lengths: the magic fabrics stay on it
                half3 light : TEXCOORD2;
            };

            Varyings vert(DressCorner v)
            {
                Varyings o;
                if (_Hat.x > 0.0)          // hair stays under a hat: inside its crown, below its brim (that dips a little further out)
                {
                    float r = length(v.position.xz - float2(0.0, _Hat.y)) / _Hat.z;
                    float top = r < 0.9 ? _Hat.w * sqrt(1.0 - r * r * 1.234) - 0.012 : -0.012 - 0.30 * _Hat.z * min(r - 0.9, 1.0);
                    v.position.y = min(v.position.y, _Hat.x + top);
                }
                if (_Coat.w > 0.5)          // a skirt under a long coat stays inside it and opens out below its hem (slowly: a gown's folds are long triangles)
                {
                    float up = v.position.y - _Coat.x;
                    v.position.xz *= lerp(_Slim, 1.0, smoothstep(-0.95, -0.80, v.position.y));
                    float2 r = v.position.xz - float2(0.0, _Coat.z);
                    float k = length(r * float2(1.0, _Coat.w)) / max(0.3, _Coat.y - 0.19 * up);
                    v.position.xz = float2(0.0, _Coat.z) + r * lerp(1.0, 1.0 / max(k, 1.0), smoothstep(-0.62, -0.06, up));
                }
                if (_Tuck > 0.5 && abs(v.position.x) < 0.45)          // (the sleeves hang further out)
                {
                    float2 r = v.position.xz - float2(0.0, 0.008);
                    float k = length(r * float2(1.0, 1.6)) / (0.315 - 0.25 * min(v.position.y + 0.8, 0.0));
                    v.position.xz = float2(0.0, 0.008) + r * lerp(1.0, 1.0 / max(k, 1.0), 1.0 - smoothstep(-0.79, -0.70, v.position.y));
                }
                float3 place = DressPlace(v, _Pop, _Swing);
                place.z -= _Front * saturate((_FrontFrom - v.position.y) * 6.0);
                o.positionCS = TransformObjectToHClip(place);
                o.uv = v.uv;
                o.cloth = v.position.xy;
                o.light = DressRoomLight();
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // small round specks strewn over the cloth, one in some of its cells, each its own size and place (as filled cells they were white blocks
            // on the TV): how bright here; which: the cell's own number
            half Speck(float2 p, half share, half2 size, out half which)
            {
                float2 cell = floor(p);
                float h = Hash(cell);
                which = h;
                float2 at = p - cell - 0.5 - (float2(frac(h * 17.31), frac(h * 43.17)) - 0.5) * 0.45;
                half r = lerp(size.x, size.y, frac(h * 91.7));
                return saturate((1.0 - dot(at, at) / (r * r)) * 1.7) * step(1.0 - share, h);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half light = c.r * 1.6;
                half3 stuff = lerp(_Deep.rgb, _Tint.rgb, saturate(light));
                half shine = c.g;
                #if defined(_FABRIC_RAINBOW)
                    half3 k = saturate(abs(frac(i.cloth.y * 0.55 + i.cloth.x * 0.25 + _Time.y * 0.10 + half3(0.0, 0.6667, 0.3333)) * 6.0 - 3.0) - 1.0);
                    k = lerp(half3(1, 1, 1), k * k, 0.72);
                    stuff = k * lerp(k, half3(1, 1, 1), saturate(light));
                #elif defined(_FABRIC_GLITTER)
                    half h;
                    half speck = Speck(i.cloth * 62.0, 0.30, half2(0.24, 0.42), h);
                    shine += speck * (0.25 + 0.75 * saturate(sin(_Time.y * (1.5 + h * 3.0) + h * 140.0) * 2.0 - 0.8));
                #elif defined(_FABRIC_GOLD)
                    stuff = lerp(half3(0.24, 0.10, 0.012), half3(0.95, 0.62, 0.16), saturate(light * 0.95));
                    shine = shine * 1.6 + saturate(1.0 - abs(frac((i.cloth.x + i.cloth.y) * 0.5 - _Time.y * 0.22) - 0.5) * 9.0) * 0.16;
                #elif defined(_FABRIC_GALAXY)
                    half n = sin(i.cloth.x * 4.1 + _Time.y * 0.3) * sin(i.cloth.y * 5.3 - _Time.y * 0.2) * 0.5 + 0.5;
                    stuff = lerp(half3(0.018, 0.012, 0.14), half3(0.22, 0.045, 0.42), n);
                    half h;
                    half speck = Speck(i.cloth * 30.0, 0.13, half2(0.10, 0.26), h);
                    shine += speck * (0.6 + 0.4 * sin(_Time.y * 2.0 + h * 150.0));
                #endif
                half3 rgb = lerp(c.rgb, stuff * light + shine, c.a) * i.light;
                rgb = lerp(rgb, half3(1, 1, 1), _Flash);
                return half4(rgb, _Alpha);
            }
            ENDHLSL
        }
    }
}
