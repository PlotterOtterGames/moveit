// What Vishu!'s garments, the body under them and the wardrobe's pictures share: the corners carried by the bones (OutfitBody), the garment's
// own swing, the room's light.
#ifndef TUNDU_DRESS_COMMON
#define TUNDU_DRESS_COMMON

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float4 _DressBones[72];      // three rows a bone: from the template to the screen's space (OutfitRenderer; z squeezed: only its order matters)
float4 _DressSway[3];        // how far skirts, capes and hair lag behind (xy, on the screen)
TEXTURE2D(_TunduAmbient);
SAMPLER(sampler_TunduAmbient);
float _TunduAmbientOn;

struct DressCorner
{
    float3 position : POSITION;
    half4 shade : COLOR;          // the body only: how much light the clothes leave it
    float2 uv : TEXCOORD0;
    float2 sway : TEXCOORD1;      // x: how much it swings
    float4 bones : TEXCOORD2;
    float4 shares : TEXCOORD3;
};

float3 DressPlace(DressCorner v, float4 pop, float swing)
{
    float4 p = float4(pop.xyz + (v.position - pop.xyz) * pop.w, 1.0);       // growing in out of its middle
    int4 b = int4(v.bones * 255.0 + 0.5) * 3;
    float4 r0 = _DressBones[b.x] * v.shares.x + _DressBones[b.y] * v.shares.y;
    float4 r1 = _DressBones[b.x + 1] * v.shares.x + _DressBones[b.y + 1] * v.shares.y;
    float4 r2 = _DressBones[b.x + 2] * v.shares.x + _DressBones[b.y + 2] * v.shares.y;
    r0 += _DressBones[b.z] * v.shares.z + _DressBones[b.w] * v.shares.w;
    r1 += _DressBones[b.z + 1] * v.shares.z + _DressBones[b.w + 1] * v.shares.w;
    r2 += _DressBones[b.z + 2] * v.shares.z + _DressBones[b.w + 2] * v.shares.w;
    float3 q = float3(dot(r0, p), dot(r1, p), dot(r2, p));
    if (swing >= 0.0) q.xy += _DressSway[(int)swing].xy * v.sway.x;
    return q;
}

// a touch of the room's colour, darker in a dim room, never much
half3 DressRoomLight()
{
    if (_TunduAmbientOn < 0.5) return half3(1, 1, 1);
    half3 amb = SAMPLE_TEXTURE2D_LOD(_TunduAmbient, sampler_TunduAmbient, float2(0.5, 0.5), 8).rgb;
    half l = dot(amb, half3(0.299, 0.587, 0.114));
    half3 hue = clamp(amb / max(l, 0.01), 0.5, 1.8);
    return lerp(half3(1, 1, 1), hue, 0.10) * lerp(1.0, clamp(l / 0.16, 0.6, 1.15), 0.3);
}

#endif
