package al.moveit.motion;

import android.graphics.ImageFormat;

import androidx.camera.core.ImageProxy;

import java.nio.ByteBuffer;

/**
 * One camera frame as the native code reads it, in place (CameraX's buffers: valid until the ImageProxy is closed).
 * Since 2026-12-03 the camera's own YUV_420_888 planes: the native code converts only the pixels it reads (the landmark
 * crop's area, the person detector's rows, the game's picture while one is shown; src/main/cpp/yuv_rgb.h), each exactly
 * as CameraX did. Until then CameraX converted every frame to RGBA on its own thread first (still the frames where
 * {@link CameraSource#frames} asks for RGBA: then {@link #y} holds them). docs/hardware.md "The camera frames as YUV".
 */
final class CameraFrame {
    /** The planes are YUV_420_888 (else RGBA in {@link #y}). */
    boolean yuv;
    /** YUV: the luma, U and V planes (U and V may be one interleaved plane, one byte apart); RGBA: y = the frame. */
    ByteBuffer y, u, v;
    int width, height;
    /** Bytes a row: of the luma (YUV), or of the frame (RGBA). */
    int yStride;
    /** YUV: bytes a chroma row, and from one chroma sample to the next (1 = planar, 2 = interleaved). */
    int uvStride, uvPixelStride;

    /**
     * Takes the image's buffers. False when they aren't laid out the way the native code reads them (a Bitmap is made
     * of the frame then): the same checks as src/main/cpp/yuv_jni.h makes before it reads a byte.
     */
    boolean set(ImageProxy image) {
        y = u = v = null;
        width = image.getWidth();
        height = image.getHeight();
        ImageProxy.PlaneProxy[] planes = image.getPlanes();
        yuv = image.getFormat() == ImageFormat.YUV_420_888;
        if (yuv) {
            if (planes.length < 3 || width < 2 || height < 2) return false;
            ImageProxy.PlaneProxy py = planes[0], pu = planes[1], pv = planes[2];
            ByteBuffer by = py.getBuffer(), bu = pu.getBuffer(), bv = pv.getBuffer();
            int ps = pu.getPixelStride(), cw = (width + 1) / 2, ch = (height + 1) / 2;
            yStride = py.getRowStride();
            uvStride = pu.getRowStride();
            uvPixelStride = ps;
            long chromaBytes = (long) (ch - 1) * uvStride + (long) (cw - 1) * ps + 1;
            if (py.getPixelStride() != 1 || yStride < width || (ps != 1 && ps != 2) || pv.getPixelStride() != ps
                    || pv.getRowStride() != uvStride || uvStride < (cw - 1) * ps + 1
                    || !by.isDirect() || !bu.isDirect() || !bv.isDirect()
                    || by.capacity() < (long) (height - 1) * yStride + width
                    || bu.capacity() < chromaBytes || bv.capacity() < chromaBytes) return false;
            y = by;
            u = bu;
            v = bv;
            return true;
        }
        if (planes.length < 1) return false;
        ImageProxy.PlaneProxy plane = planes[0];
        ByteBuffer rgba = plane.getBuffer();
        yStride = plane.getRowStride();
        if (plane.getPixelStride() != 4 || !rgba.isDirect() || yStride < width * 4) return false;
        y = rgba;
        return true;
    }
}
