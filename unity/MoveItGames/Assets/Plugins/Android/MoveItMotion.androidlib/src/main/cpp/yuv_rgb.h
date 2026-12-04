// The camera's own frames, read in place (2026-12-03; docs/hardware.md "The camera frames as YUV"). Until then CameraX
// handed every frame over as RGBA: it converted the camera's YUV_420_888 on its own thread, ~13-17 % of a core on the box
// in every game, whatever of the frame the engine then read. Now the camera thread takes the YUV planes and converts only
// the pixels it reads (the landmark crop's area, the detector's rows, the game's picture while one is shown), each one
// exactly as CameraX did, so the engine sees the same colours to the bit:
//
// CameraX (camera-core's image_processing_util_jni.cc, unchanged since 2025-01) converts with libyuv's Android420ToABGR
// and its JPEG constants (full range: "assuming YUV in JFIF", since 2022-09), on the box's ARM cores with libyuv's NEON
// rows, which give exactly libyuv's C reference:
//   y1 = (Y * 0x0101 * 16320) >> 16                     (Y * 64, rounded the libyuv way)
//   R  = clamp((y1 + 32 + 90 * (V - 128)) >> 6)          (1.402 * 64 = 90)
//   G  = clamp((y1 + 32 - 22 * (U - 128) - 46 * (V - 128)) >> 6)   (0.344, 0.714)
//   B  = clamp((y1 + 32 + 113 * (U - 128)) >> 6)         (1.772 * 64 = 113)
// each pixel with the chroma of its 2 x 2 block (no interpolation), alpha 255. pose_npu_test --selftest checks the ARM
// rows here against the plain C, and the plain C against the libyuv NEON steps for every Y, U, V; the app compares the
// first frame of each camera layout with CameraX's own conversion of it, byte for byte (MotionService.checkConversion:
// the log says how many bytes differ, and any difference sends the camera back to CameraX's RGBA frames for good).
#pragma once

#include <cstddef>
#include <cstdint>

#if defined(__aarch64__)
#include <arm_neon.h>
#endif

namespace tundu {

// A camera frame as Android's YUV_420_888 hands it over: a luma byte per pixel, one chroma pair for each 2 x 2 block,
// the chroma planar (I420: pixel stride 1) or interleaved (NV12 or NV21: pixel stride 2, U and V one byte apart).
struct Yuv {
    const uint8_t* y = nullptr;
    const uint8_t* u = nullptr;
    const uint8_t* v = nullptr;
    int width = 0, height = 0;
    int yStride = 0;            // bytes a luma row
    int uvStride = 0;           // bytes a chroma row (U and V alike)
    int uvPixelStride = 1;      // bytes from one chroma sample to the next: 1 or 2
};

inline uint8_t Clamp255(int v) { return v < 0 ? 0 : v > 255 ? 255 : (uint8_t)v; }

// One pixel's colour, as CameraX makes it (above): rgb[0..2] = R, G, B.
inline void YuvPixel(int y, int u, int v, uint8_t* rgb) {
    const int y1 = int((uint32_t(y) * 0x0101u * 16320u) >> 16) + 32;
    rgb[0] = Clamp255((y1 + 90 * (v - 128)) >> 6);
    rgb[1] = Clamp255((y1 - 22 * (u - 128) - 46 * (v - 128)) >> 6);
    rgb[2] = Clamp255((y1 + 113 * (u - 128)) >> 6);
}

#if defined(__aarch64__)
// 16 pixels' colours, the way CameraX converted them: libyuv's steps (row_neon64.cc), the chroma's parts unsigned. y8 =
// the pixels' luma; ub = 113 U, g = 22 U + 46 V, vr = 90 V of their 8 blocks, each for its two pixels.
struct Rgb16 {
    uint8x16_t r, g, b;
};

inline Rgb16 YuvToRgb16(uint8x16_t y8, uint16x8_t ub, uint16x8_t g, uint16x8_t vr) {
    // Y * 0x0101 (each byte twice), times 16320, the high halves
    const uint8x16x2_t yy = vzipq_u8(y8, y8);
    uint8x8_t r[2], gg[2], b[2];
    for (int h = 0; h < 2; h++) {
        const uint16x8_t y16 = vreinterpretq_u16_u8(yy.val[h]);
        const uint32x4_t lo = vmull_u16(vget_low_u16(y16), vdup_n_u16(16320));
        const uint32x4_t hi = vmull_high_u16(y16, vdupq_n_u16(16320));
        const uint16x8_t y1 = vuzp2q_u16(vreinterpretq_u16_u32(lo), vreinterpretq_u16_u32(hi));
        const uint16x8_t ubd = h ? vzip2q_u16(ub, ub) : vzip1q_u16(ub, ub);
        const uint16x8_t gd = h ? vzip2q_u16(g, g) : vzip1q_u16(g, g);
        const uint16x8_t vrd = h ? vzip2q_u16(vr, vr) : vzip1q_u16(vr, vr);
        // y1 + 113 U - 14432 = y1 + 32 + 113 (U - 128), floored at 0, then >> 6 up to 255: the clamp
        b[h] = vqshrn_n_u16(vqsubq_u16(vaddq_u16(y1, ubd), vdupq_n_u16(14432)), 6);
        gg[h] = vqshrn_n_u16(vqsubq_u16(vaddq_u16(y1, vdupq_n_u16(8736)), gd), 6);
        r[h] = vqshrn_n_u16(vqsubq_u16(vaddq_u16(y1, vrd), vdupq_n_u16(11488)), 6);
    }
    return {vcombine_u8(r[0], r[1]), vcombine_u8(gg[0], gg[1]), vcombine_u8(b[0], b[1])};
}
#endif

// Rows of a YUV frame as RGBA (opaque), the way CameraX converted them.
class YuvRows {
public:
    // false = the plain C path (the reference the ARM path is checked against, byte for byte).
    void Simd(bool on) { simd_ = on; }
    bool simd() const { return simd_; }

    // Pixels [x0, x1) of row y into dst (RGBA, dst[0] = pixel x0). ARM: 16 pixels at a time for NV12, NV21 and I420.
    void Row(const Yuv& f, int y, int x0, int x1, uint8_t* dst) const {
        const uint8_t* yr = f.y + (size_t)y * f.yStride;
        const size_t c = (size_t)(y >> 1) * f.uvStride;
        const uint8_t* ur = f.u + c;
        const uint8_t* vr = f.v + c;
        const int ps = f.uvPixelStride;
        int x = x0;
        // an odd first pixel shares its block's chroma with the pixel before it: on its own, then pairs
        if (x < x1 && (x & 1)) {
            YuvPixel(yr[x], ur[(x >> 1) * ps], vr[(x >> 1) * ps], dst);
            dst[3] = 255;
            dst += 4;
            x++;
        }
#if defined(__aarch64__)
        if (simd_ && (ps == 1 || (ps == 2 && (vr - ur == 1 || ur - vr == 1)))) {
            const uint8x16_t opaque = vdupq_n_u8(255);
            const bool interleaved = ps == 2, uFirst = ur < vr;
            const uint8_t* base = uFirst ? ur : vr;   // NV12 / NV21: the pair's first byte
            for (; x + 16 <= x1; x += 16, dst += 64) {
                uint8x8_t u8, v8;   // the 8 blocks' chroma
                if (interleaved) {
                    const uint8x8x2_t p = vld2_u8(base + x);
                    u8 = uFirst ? p.val[0] : p.val[1];
                    v8 = uFirst ? p.val[1] : p.val[0];
                } else {
                    u8 = vld1_u8(ur + (x >> 1));
                    v8 = vld1_u8(vr + (x >> 1));
                }
                const Rgb16 c = YuvToRgb16(vld1q_u8(yr + x), vmull_u8(u8, vdup_n_u8(113)),
                                           vmlal_u8(vmull_u8(u8, vdup_n_u8(22)), v8, vdup_n_u8(46)),
                                           vmull_u8(v8, vdup_n_u8(90)));
                uint8x16x4_t out;
                out.val[0] = c.r;
                out.val[1] = c.g;
                out.val[2] = c.b;
                out.val[3] = opaque;
                vst4q_u8(dst, out);
            }
        }
#endif
        for (; x < x1; x++, dst += 4) {
            YuvPixel(yr[x], ur[(x >> 1) * ps], vr[(x >> 1) * ps], dst);
            dst[3] = 255;
        }
    }

    // The rectangle [x0, x1) x [y0, y1) into an RGBA picture of the frame's size (stride bytes a row), at the same
    // place: what the landmark crop reads from it.
    void Rect(const Yuv& f, int x0, int y0, int x1, int y1, uint8_t* dst, int stride) const {
        for (int y = y0; y < y1; y++) Row(f, y, x0, x1, dst + (size_t)y * stride + (size_t)x0 * 4);
    }

    // Half size, as FrameScaler halves RGBA rows, one camera row at a time and in order (2026-12-04): HalfSums adds the
    // upper row's pixel pairs per colour into sums (w reds, then greens, blues), HalfRow adds the lower row's and writes
    // the four's rounded average into dst (RGBA, opaque). Each row's colours stay in registers: no row is written out and
    // read back. (Two camera rows side by side in one loop stalled the A55: 2.85 ms a frame against 2.75 for the rows
    // written as lines; the line way's structured loads and stores are what this saves.) ARM: 8 output pixels at a time
    // for NV12, NV21 and I420; the plain C works each pixel out by the definition.
    void HalfSums(const Yuv& f, int y, int w, uint16_t* sums) const {
        int x = 0;
#if defined(__aarch64__)
        Chroma c;
        if (simd_ && c.Set(f, y)) {
            const uint8_t* yr = f.y + (size_t)y * f.yStride;
            for (; x + 8 <= w; x += 8) {   // 16 camera pixels
                uint16x8_t ub, g, vr;
                c.Terms(2 * x, &ub, &g, &vr);
                const Rgb16 p = YuvToRgb16(vld1q_u8(yr + 2 * x), ub, g, vr);
                vst1q_u16(sums + x, vpaddlq_u8(p.r));
                vst1q_u16(sums + w + x, vpaddlq_u8(p.g));
                vst1q_u16(sums + 2 * w + x, vpaddlq_u8(p.b));
            }
        }
#endif
        const uint8_t* yr = f.y + (size_t)y * f.yStride;
        const size_t cr = (size_t)(y >> 1) * f.uvStride;
        const int ps = f.uvPixelStride;
        for (; x < w; x++) {
            const int u = f.u[cr + (size_t)x * ps], v = f.v[cr + (size_t)x * ps];
            uint8_t a[3], b[3];
            YuvPixel(yr[2 * x], u, v, a);
            YuvPixel(yr[2 * x + 1], u, v, b);
            for (int k = 0; k < 3; k++) sums[k * w + x] = uint16_t(a[k] + b[k]);
        }
    }

    void HalfRow(const Yuv& f, int y, int w, const uint16_t* sums, uint8_t* dst) const {
        int x = 0;
#if defined(__aarch64__)
        Chroma c;
        if (simd_ && c.Set(f, y)) {
            const uint8_t* yr = f.y + (size_t)y * f.yStride;
            for (; x + 8 <= w; x += 8) {
                uint16x8_t ub, g, vr;
                c.Terms(2 * x, &ub, &g, &vr);
                const Rgb16 p = YuvToRgb16(vld1q_u8(yr + 2 * x), ub, g, vr);
                uint8x8x4_t out;
                out.val[0] = vrshrn_n_u16(vaddq_u16(vld1q_u16(sums + x), vpaddlq_u8(p.r)), 2);
                out.val[1] = vrshrn_n_u16(vaddq_u16(vld1q_u16(sums + w + x), vpaddlq_u8(p.g)), 2);
                out.val[2] = vrshrn_n_u16(vaddq_u16(vld1q_u16(sums + 2 * w + x), vpaddlq_u8(p.b)), 2);
                out.val[3] = vdup_n_u8(255);
                vst4_u8(dst + x * 4, out);
            }
        }
#endif
        const uint8_t* yr = f.y + (size_t)y * f.yStride;
        const size_t cr = (size_t)(y >> 1) * f.uvStride;
        const int ps = f.uvPixelStride;
        for (; x < w; x++) {
            const int u = f.u[cr + (size_t)x * ps], v = f.v[cr + (size_t)x * ps];
            uint8_t a[3], b[3];
            YuvPixel(yr[2 * x], u, v, a);
            YuvPixel(yr[2 * x + 1], u, v, b);
            for (int k = 0; k < 3; k++) dst[x * 4 + k] = uint8_t((sums[k * w + x] + a[k] + b[k] + 2) >> 2);
            dst[x * 4 + 3] = 255;
        }
    }

private:
#if defined(__aarch64__)
    // A chroma row read the way Row's NEON reads it: 8 blocks' U and V at a time, and their parts.
    struct Chroma {
        const uint8_t* u = nullptr;
        const uint8_t* v = nullptr;
        const uint8_t* pair = nullptr;   // NV12 / NV21: the pair's first byte
        bool interleaved = false, uFirst = true;

        // false: a layout the NEON doesn't read (U and V apart, every other byte)
        bool Set(const Yuv& f, int y) {
            const size_t c = (size_t)(y >> 1) * f.uvStride;
            u = f.u + c;
            v = f.v + c;
            if (f.uvPixelStride == 1) return true;
            if (f.uvPixelStride != 2 || (v - u != 1 && u - v != 1)) return false;
            interleaved = true;
            uFirst = u < v;
            pair = uFirst ? u : v;
            return true;
        }

        // the 8 blocks of pixels [x, x + 16) (x even)
        void Terms(int x, uint16x8_t* ub, uint16x8_t* g, uint16x8_t* vr) const {
            uint8x8_t u8, v8;
            if (interleaved) {
                const uint8x8x2_t p = vld2_u8(pair + x);
                u8 = uFirst ? p.val[0] : p.val[1];
                v8 = uFirst ? p.val[1] : p.val[0];
            } else {
                u8 = vld1_u8(u + (x >> 1));
                v8 = vld1_u8(v + (x >> 1));
            }
            *ub = vmull_u8(u8, vdup_n_u8(113));
            *g = vmlal_u8(vmull_u8(u8, vdup_n_u8(22)), v8, vdup_n_u8(46));
            *vr = vmull_u8(v8, vdup_n_u8(90));
        }
    };
#endif

    bool simd_ = true;
};

}  // namespace tundu
