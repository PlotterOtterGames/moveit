// What Volejboll!'s shaders share (2026-12-25): the hour's light (VolleyStage.cs), the ball, the clock. All colours linear.
#ifndef VOLLEY_COMMON
#define VOLLEY_COMMON
float4 _VolleySkyLight, _VolleySunLight, _VolleyHaze, _VolleyFar, _VolleyTop, _VolleySeaLight, _VolleyTint;
float4 _VolleySun;      // toward it
float4 _VolleyBall;     // where the ball is; w: how much the people cheer (0..1)
float4 _VolleyNet;      // where the net was hit (x, y), how hard, how long ago
float _VolleyClock;

// How much of the distance's air lies before a thing (nothing on the beach itself).
half VolleyHazy(float3 w)
{
    half k = saturate((distance(w, _WorldSpaceCameraPos) - 34.0) / 190.0);
    return k;
}
half3 VolleyInAir(half3 c, half k) { return c * (1.0h - k) + lerp(_VolleyHaze.rgb, _VolleyFar.rgb, k) * k; }
#endif
