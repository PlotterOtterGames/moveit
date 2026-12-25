// What Lunapark!'s shaders share (2026-12-25): the hour's light (RideWorld.cs), the distance's air, the clock. All colours linear.
#ifndef RIDE_COMMON
#define RIDE_COMMON
float4 _RideSkyLight, _RideSunLight, _RideLamp, _RideHaze, _RideHazeSun, _RideTop, _RideTint;
float4 _RideSun;        // toward it
float _RideClock;

// How much of the distance's air lies before a thing: nothing in the fair, the hills behind it go blue.
half RideHazy(float3 w)
{
    half k = saturate((distance(w, _WorldSpaceCameraPos) - 60.0) / 560.0);
    return k * (2.0h - k) * 0.86h;
}
// The air toward the sun is warmer.
half3 RideAir(float3 w)
{
    half s = saturate(dot(normalize(w - _WorldSpaceCameraPos), _RideSun.xyz) * 0.5 + 0.5);
    return lerp(_RideHaze.rgb, _RideHazeSun.rgb, s * s * s);
}
#endif
