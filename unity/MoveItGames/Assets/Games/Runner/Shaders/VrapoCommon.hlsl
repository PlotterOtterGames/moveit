#ifndef TUNDU_VRAPO_COMMON
#define TUNDU_VRAPO_COMMON

// The hour over Vrapo!'s valley (RunnerWorld): the sky's and the sun's light, what the distance fades into (first the warm air, then the blue of far away), the
// tint on what moves; how much the world falls away ahead (metres a square metre); where the haze begins and 1 / how far it goes on; toward the sun
half4 _VrapoSkyLight, _VrapoSunLight, _VrapoHaze, _VrapoFar, _VrapoTint;
float4 _VrapoWorld;     // the fall, the haze's start, 1 / its length, -
float4 _VrapoSun;       // toward it

// The world is a ball: what's ahead sinks (z is what the camera sees ahead: Dino stays at 0)
float3 Falling(float3 w) { w.y -= _VrapoWorld.x * w.z * w.z; return w; }
half Hazy(float z) { return saturate((z - _VrapoWorld.y) * _VrapoWorld.z); }
half3 InAir(half3 c, half h) { return lerp(c, lerp(_VrapoHaze.rgb, _VrapoFar.rgb, h), h); }

#endif
