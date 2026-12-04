// A camera frame's YUV_420_888 planes from Java (CameraFrame.java: CameraX's direct buffers, read in place), checked
// against their buffers' sizes before anything reads them.
#pragma once

#include <jni.h>

#include "yuv_rgb.h"

namespace tundu {

inline bool YuvFromJava(JNIEnv* env, jobject y, jobject u, jobject v, jint width, jint height, jint yStride,
                        jint uvStride, jint uvPixelStride, Yuv* out) {
    if (!y || !u || !v || width < 2 || height < 2 || yStride < width || (uvPixelStride != 1 && uvPixelStride != 2))
        return false;
    const uint8_t* py = (const uint8_t*)env->GetDirectBufferAddress(y);
    const uint8_t* pu = (const uint8_t*)env->GetDirectBufferAddress(u);
    const uint8_t* pv = (const uint8_t*)env->GetDirectBufferAddress(v);
    if (!py || !pu || !pv) return false;
    // each plane holds its own samples (an interleaved pair's planes overlap: NV12's U buffer stops at its last U byte,
    // one before the last V byte; the pair's reads end there, inside the V plane)
    const int cw = (width + 1) / 2, ch = (height + 1) / 2;
    const jlong lumaBytes = (jlong)(height - 1) * yStride + width;
    const jlong chromaBytes = (jlong)(ch - 1) * uvStride + (jlong)(cw - 1) * uvPixelStride + 1;
    if (uvStride < (cw - 1) * uvPixelStride + 1 || env->GetDirectBufferCapacity(y) < lumaBytes ||
        env->GetDirectBufferCapacity(u) < chromaBytes || env->GetDirectBufferCapacity(v) < chromaBytes)
        return false;
    out->y = py;
    out->u = pu;
    out->v = pv;
    out->width = width;
    out->height = height;
    out->yStride = yStride;
    out->uvStride = uvStride;
    out->uvPixelStride = uvPixelStride;
    return true;
}

}  // namespace tundu
