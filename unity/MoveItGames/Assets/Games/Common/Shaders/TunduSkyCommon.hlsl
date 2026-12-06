// Tundu/Sky's colour for a direction: the gradient, the sun's glow and the clouds. Shared by Tundu/Sky (drawn per pixel,
// or read from the baked map) and Hidden/Tundu/SkyBake (which draws it once into that map). The including shader declares
// the material's properties (_TopColor, _HorizonColor, _BottomColor, _SunColor, _SunDirection, _SunSize, _Exponent,
// _Clouds, _CloudColor, _CloudShade, _CloudScale).
#ifndef TUNDU_SKY_COMMON_INCLUDED
#define TUNDU_SKY_COMMON_INCLUDED

TEXTURE2D(_TunduNoise);  // 256x256 random values, global (SkyNoise)
SAMPLER(sampler_TunduNoise);

// Value noise: one bilinear sample of the table, placed so the blend between the four corners follows the smoothstep
// curve. Four sin() hashes per octave made Sporte!'s clouds cost ~14 ms a frame on the X98K Pro.
float TunduSkyNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return SAMPLE_TEXTURE2D_LOD(_TunduNoise, sampler_TunduNoise, (i + f + 0.5) / 256.0, 0).r;
}

float TunduSkyFbm(float2 p)
{
    float v = 0.0, a = 0.5;
    #if defined(TUNDU_LITE)
        // two octaves, scaled to the four's range (0 .. 0.94) so the cover stays about the same
        for (int k = 0; k < 2; k++) { v += TunduSkyNoise(p) * a; p *= 2.03; a *= 0.5; }
        return v * 1.25;
    #else
        for (int k = 0; k < 4; k++) { v += TunduSkyNoise(p) * a; p *= 2.03; a *= 0.5; }
        return v;
    #endif
}

// The sky toward d (normalized) at time t (s: the clouds drift).
half3 TunduSkyColour(float3 d, float t)
{
    half up = saturate(d.y);
    half3 sky = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(up, _Exponent));
    sky = d.y < 0 ? lerp(_HorizonColor.rgb, _BottomColor.rgb, saturate(-d.y * 4)) : sky;
    half sun = pow(saturate(dot(d, normalize(_SunDirection.xyz))), _SunSize);
    sky += _SunColor.rgb * sun * 0.6;
    if (_Clouds > 0.001 && d.y > 0.0)
    {
        // puffy cartoon clouds on a plane above: soft-edged blobs, lit on top, bluish underneath, thinning toward the
        // horizon; drifting slowly
        float2 p = d.xz / (d.y + 0.18) * _CloudScale + float2(t * 0.012, t * 0.004);
        float n = TunduSkyFbm(p);
        float cover = smoothstep(1.0 - _Clouds * 0.62, 1.0 - _Clouds * 0.62 + 0.12, n);
        float lightSide = saturate((TunduSkyFbm(p + float2(0.06, 0.09)) - n) * 6.0 + 0.6);
        half3 cloud = lerp(_CloudShade.rgb, _CloudColor.rgb, lightSide);
        half fade = smoothstep(0.02, 0.2, d.y);
        sky = lerp(sky, cloud, cover * fade);
    }
    return sky;
}

// The baked map's layout: the upper half of the sky seen from below by a stereographic projection (the horizon a circle
// of radius 0.5 round the middle, the zenith the middle): ~9 texels a degree at the horizon in a 1024 map, ~4.5 at the
// zenith, and a direction's place costs one division.
float2 TunduSkyMapUv(float3 d) { return d.xz / (1.0 + d.y) * 0.5 + 0.5; }

// The direction a place of the map shows (outside the horizon's circle: the horizon).
float3 TunduSkyMapDirection(float2 uv)
{
    float2 x = uv * 2.0 - 1.0;
    float r2 = min(dot(x, x), 1.0);
    x *= rsqrt(max(dot(x, x), 1e-8)) * sqrt(r2);
    return float3(2.0 * x.x, 1.0 - r2, 2.0 * x.y) / (1.0 + r2);
}

#endif
