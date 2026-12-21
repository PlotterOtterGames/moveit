#ifndef TUNDU_RING_COMMON
#define TUNDU_RING_COMMON

// sRGB to linear, near enough
half3 ToLinear(half3 c) { return c * (c * (c * 0.305306011h + 0.682171111h) + 0.012522878h); }

#endif
