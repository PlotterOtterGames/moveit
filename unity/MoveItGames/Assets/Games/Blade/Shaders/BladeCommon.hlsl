#ifndef TUNDU_BLADE_COMMON
#define TUNDU_BLADE_COMMON

// The day over Dueli!'s places (BladeStage.Light): a tint on everything (the evening), the distance's haze (rgb, a = how thick a metre)
half4 _BladeTint;
float4 _BladeHaze;

half3 ToLinear(half3 c) { return c * (c * (c * 0.305306011h + 0.682171111h) + 0.012522878h); }

half3 InTheDay(half3 c, float3 world)
{
    c *= _BladeTint.rgb;
    float far = distance(world, _WorldSpaceCameraPos);
    return lerp(c, _BladeHaze.rgb, saturate(1 - exp(-far * _BladeHaze.a)));
}

#endif
