#ifndef TUNDU_YJET_COMMON
#define TUNDU_YJET_COMMON

// What the air and the light are like where the camera is (SpaceSky.cs sets them for every camera): which way is up there (w: how much air there is, 0 out in
// space), where the sun is, its light and the sky's, the air's colour low and high; where the haze begins, 1 / how far it goes on, how thick it gets
float4 _YjetUp, _YjetSun, _YjetHaze;
half4 _YjetSkyLight, _YjetSunLight, _YjetAir, _YjetHigh;

// the haze between the camera and a place; a planet far away in the sky takes a little of the sky's colour instead (far = 1)
half4 Hazed(float3 w, half far)
{
    float d = distance(w, _WorldSpaceCameraPos);
    half h = saturate((d - _YjetHaze.x) * _YjetHaze.y);
    h = h * (2.0h - h) * (half)_YjetHaze.z;
    return half4(lerp(_YjetAir.rgb, _YjetHigh.rgb, far * 0.6h), lerp(h, (half)_YjetHaze.w, far) * (half)_YjetUp.w);
}

// the light on something that faces n and is so open to the sky: a warm soft sun, a cool sky, never black
half3 Lit(half3 n, half open)
{
    half sun = saturate((dot(n, (half3)_YjetSun.xyz) + 0.30h) * 0.77h);
    half sky = 0.66h + 0.34h * dot(n, (half3)_YjetUp.xyz);
    return _YjetSkyLight.rgb * (sky * (0.35h + 0.65h * open)) + _YjetSunLight.rgb * (sun * sun * (3.0h - 2.0h * sun) * (0.40h + 0.60h * open));
}

#endif
