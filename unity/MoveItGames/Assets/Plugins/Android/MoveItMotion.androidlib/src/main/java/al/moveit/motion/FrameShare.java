package al.moveit.motion;

import android.graphics.Bitmap;

import java.nio.ByteBuffer;

/**
 * The camera picture for the game, handed over inside the process (src/main/cpp/frame_share.cpp): the newest frame,
 * downscaled, which the game copies straight into its texture (CameraFeed.cs). Replaces {@link VideoStreamer}'s JPEG
 * over UDP on the box, which cost a JPEG encode here and a decode on the game's main thread for every frame. Since
 * 2026-12-03 the frames come as the camera's YUV planes and are converted to RGBA here, only while a game shows them.
 */
final class FrameShare {
    private FrameShare() { }

    /** True where the native library loads (the game then reads frames from it too, and the camera's YUV is read). */
    static boolean available() {
        return NpuPose.libraryLoaded();
    }

    /** On the camera thread: the frame (YUV or RGBA, read in place), at the size the game gets for targetWidth. ~2 ms. */
    static void offer(CameraFrame f, int targetWidth, long captureWallMs, long frameNumber) {
        if (f.yuv)
            nativeOfferYuv(f.y, f.u, f.v, f.width, f.height, f.yStride, f.uvStride, f.uvPixelStride, targetWidth,
                    captureWallMs, frameNumber);
        else
            nativeOffer(f.y, f.width, f.height, f.yStride, targetWidth, captureWallMs, frameNumber);
    }

    /**
     * A YUV frame into an RGBA_8888 Bitmap of its size, every pixel as CameraX converts it (the camera snapshot, and
     * MediaPipe where the NPU isn't). False if the Bitmap doesn't fit.
     */
    static boolean toBitmap(CameraFrame f, Bitmap bitmap) {
        return f.yuv && nativeToBitmap(f.y, f.u, f.v, f.width, f.height, f.yStride, f.uvStride, f.uvPixelStride, bitmap);
    }

    /**
     * A YUV frame converted here against the same frame converted by CameraX (its Bitmap, ImageProxy.toBitmap: libyuv,
     * the conversion its RGBA frames get), byte for byte: -1 when they can't be compared, else the bytes that differ
     * times 256 plus the largest difference (0 = the same picture).
     */
    static long check(CameraFrame f, Bitmap cameraX) {
        return f.yuv ? nativeCheck(f.y, f.u, f.v, f.width, f.height, f.yStride, f.uvStride, f.uvPixelStride, cameraX) : -1;
    }

    /** The YUV planes' layout for the log: "NV21 (V, U interleaved), rows 1024 / 1024 bytes". */
    static String layout(CameraFrame f) {
        return f.yuv ? nativeLayout(f.y, f.u, f.v, f.width, f.height, f.yStride, f.uvStride, f.uvPixelStride) : "RGBA";
    }

    private static native void nativeOffer(ByteBuffer rgba, int width, int height, int rowStride, int targetWidth,
                                           long captureWallMs, long frameNumber);
    private static native void nativeOfferYuv(ByteBuffer y, ByteBuffer u, ByteBuffer v, int width, int height,
                                              int yStride, int uvStride, int uvPixelStride, int targetWidth,
                                              long captureWallMs, long frameNumber);
    private static native boolean nativeToBitmap(ByteBuffer y, ByteBuffer u, ByteBuffer v, int width, int height,
                                                 int yStride, int uvStride, int uvPixelStride, Bitmap bitmap);
    private static native long nativeCheck(ByteBuffer y, ByteBuffer u, ByteBuffer v, int width, int height,
                                           int yStride, int uvStride, int uvPixelStride, Bitmap cameraX);
    private static native String nativeLayout(ByteBuffer y, ByteBuffer u, ByteBuffer v, int width, int height,
                                              int yStride, int uvStride, int uvPixelStride);
}
