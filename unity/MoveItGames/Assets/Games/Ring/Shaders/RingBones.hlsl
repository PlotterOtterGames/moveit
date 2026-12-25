#ifndef TUNDU_RING_BONES
#define TUNDU_RING_BONES

// A boxer is one mesh whose corners are kept relative to the joint they hang on (art/boks/export.py: TEXCOORD1.x says which);
// RingFigure hands over where the eleven joints are, three rows each: no skinning, one thing to draw.
float4 _Bones[33];
half4 _Look;    // x: the face's column (0 .. 7/8), y: how solid, z: how much more at its edge

float3 Posed(float3 at, float bone)
{
    int b = (int)(bone + 0.5) * 3;
    float4 p = float4(at, 1);
    return float3(dot(_Bones[b], p), dot(_Bones[b + 1], p), dot(_Bones[b + 2], p));
}

float3 Turned(float3 n, float bone)
{
    int b = (int)(bone + 0.5) * 3;
    return normalize(float3(dot(_Bones[b].xyz, n), dot(_Bones[b + 1].xyz, n), dot(_Bones[b + 2].xyz, n)));
}

#endif
