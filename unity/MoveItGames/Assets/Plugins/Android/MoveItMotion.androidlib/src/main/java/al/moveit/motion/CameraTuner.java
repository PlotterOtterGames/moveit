package al.moveit.motion;

import android.graphics.ImageFormat;
import android.util.Log;

import androidx.camera.core.ImageProxy;

import java.io.File;
import java.nio.ByteBuffer;
import java.util.LinkedHashMap;
import java.util.Map;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/**
 * Keeps the USB camera's picture usable in a dim living room. In the user's evening room the camera's own settings
 * (gain 0, gamma 100) gave a nearly black picture (Vishu!'s mirror: mean 31 of 255 on the X98K Pro); gain 100,
 * gamma 160 and saturation 100 brought it to ~107 at the same 30 fps. This measures the picture a few times a second
 * and steps those controls up a ladder in the dark and back down in the light (hysteresis, one step at a time while
 * the camera's auto exposure settles), and keeps exposure priority off so the frame rate never drops in the dark
 * (fewer, longer frames blur and delay every move). The controls themselves: {@link CameraControls} (the camera's
 * node where the firmware allows it, else root on test boxes, else nothing: the camera keeps its own settings).
 */
final class CameraTuner {
    private static final String TAG = "MoveItMotion";
    // The ladder: gain as a share of its range, gamma and saturation as multiples of their defaults. Level 4 = what
    // worked in the user's evening room (gain 100, gamma 160, saturation 100 on the X98K Pro's camera).
    private static final float[] GAIN = {0f, 0.4f, 0.8f, 1f, 1f, 1f};
    private static final float[] GAMMA = {1f, 1f, 1.1f, 1.3f, 1.6f, 1.9f};
    private static final float[] SATURATION = {1f, 1.17f, 1.33f, 1.5f, 1.67f, 1.83f};
    // Mean brightness (0..255) of the middle of the picture, where the player is.
    private static final int VERY_DARK = 55, DARK = 90, BRIGHT = 170, VERY_BRIGHT = 210;
    // From this mean a level less is tried (each step takes 10-25 % off): only above BRIGHT until 2026-12-21, so a ladder
    // climbed on a dark morning stayed at the top all day (full gain, gamma 190, mean 130-150 in full daylight: grain and
    // washed-out contrast nobody needed). A step down that turned out too dark goes back up and isn't tried again until the
    // picture is this much brighter than it was then, or after a while.
    private static final int ENOUGH = 118, BRIGHTER = 18;
    private static final long TRY_AGAIN_MS = 10 * 60_000;
    private static final int TOO_DARK = 70, PLENTY = 110;
    private int neededLevel = -1;          // analysis thread: the level below which it was too dark, then ...
    private float neededMean, meanBefore;  // ... at this mean
    private long neededAt;
    private int steppedFrom = -1;          // the level the last step down left
    private static final long SAMPLE_MS = 250, SETTLE_MS = 2000, GAP_MS = 2000;

    // The camera's fast mode (CameraSource): the exposure is ours. With the camera's own automatic exposure the X98K Pro's
    // camera stopped sending pictures within seconds in this mode (7 of 10 runs of 12 s, 2026-12-21). Fixed it runs without
    // a gap, and sets the rate too: 99 pictures a second up to 6 ms, 77 at 10, 64 at 16, 48 at 20, 31 at 25 (a minute with
    // twelve changes on the way: none lost). Only around 8 ms it stopped again: not used; a short one brings it back (wake).
    // 16 ms is the best of them: 2.7 times the light of 6, and a third fewer pictures than at 6, which all cost work in
    // Android's camera service (at 96 a second the pose AI fell from 30 to 23 poses a second and Boks! from 49 to 39 fps).
    // In units of 0.1 ms; then the gain and the gamma as above. The mean stays between DARK and FAST_BRIGHT, before a
    // shorter exposure (more pictures) up to BRIGHT.
    // (Steps so small that none jumps from under DARK to over FAST_BRIGHT: with bigger ones a cloudy noon went up and down.)
    private static final int[] EXPOSURE = {20, 40, 60, 100, 160, 160, 160, 160, 160, 200, 200, 200};
    private static final float[] FAST_GAIN = {0f, 0f, 0f, 0f, 0f, 0.25f, 0.5f, 0.8f, 1f, 1f, 1f, 1f};
    private static final float[] FAST_GAMMA = {1f, 1f, 1f, 1f, 1f, 1f, 1.05f, 1.1f, 1.2f, 1.35f, 1.6f, 1.9f};
    private static final float[] FAST_SATURATION = {1f, 1f, 1f, 1f, 1f, 1.1f, 1.2f, 1.33f, 1.4f, 1.5f, 1.67f, 1.83f};
    private static final int FAST_TOP = EXPOSURE.length - 1, FAST_START = 5, FAST_BRIGHT = 150, WAKING = 20;
    private static final int FAST_BEST = 4;   // the first with the best exposure
    private static final long FAST_SETTLE_MS = 700;
    private static final int LASTS = 4;    // samples in a row (1 s) that ask for the same step
    private int wanted, wantedWay;         // analysis thread
    private volatile float darkest = 255, brightest = 0;   // the samples since the last stats line
    private boolean fast;                  // the mode the controls are for (set on the worker before the camera is bound)
    private volatile boolean fastNow;

    private final ExecutorService worker = Executors.newSingleThreadExecutor(r -> {
        Thread t = new Thread(r, "camera-tuner");
        t.setDaemon(true);
        return t;
    });
    private CameraControls controls;          // worker thread only
    private volatile boolean ready, busy, unavailable;
    private volatile String how = "";
    private volatile int level, appliedLevel = -1;
    private volatile float mean = -1;
    private long lastSample, lastChange, lastFrameAt;   // analysis thread only

    /** The camera started: tune it. cameraId from CameraX ("109" on the X98K Pro = /dev/video9). */
    void cameraStarted(String cameraId) {
        final String device = devicePath(cameraId);
        worker.execute(() -> {
            if (device == null) {
                giveUp("no video node for camera " + cameraId);
                return;
            }
            if (controls == null) controls = CameraControls.open(device);
            if (controls == null) {
                giveUp("can't reach " + device + " (not open to the app, no root)");
                return;
            }
            how = controls.how();
            ready = true;
            Log.i(TAG, "Camera tuning " + device + " (" + how + "): " + describeRanges());
        });
    }

    /**
     * Before the camera is bound in its fast mode (fast) or an ordinary one: the controls it needs. then gets whether they
     * could be set, on the tuner's thread: without them the fast mode can't be used. Back to an ordinary mode the camera's
     * own exposure is switched on with that mode's first picture (while the fast one still runs it could stop it).
     */
    void prepare(String cameraId, boolean fast, java.util.function.Consumer<Boolean> then) {
        worker.execute(() -> {
            boolean ok = !fast;
            try {
                if (fast) {
                    if (controls == null) {
                        String device = devicePath(cameraId);
                        controls = device != null ? CameraControls.open(device) : null;
                    }
                    if (controls != null && controls.range("exposure_auto") != null && controls.range("exposure_absolute") != null) {
                        if (!this.fast) level = FAST_START;
                        ok = controls.set(java.util.Collections.singletonMap("exposure_auto", 1)) && controls.set(fastValues(level));
                    }
                } else if (this.fast) level = 0;
            } catch (Throwable e) {
                Log.w(TAG, "Fast camera mode: its exposure can't be set: " + e);
                ok = false;
            }
            this.fast = fastNow = fast && ok;
            appliedLevel = fastNow ? level : -1;
            neededLevel = steppedFrom = -1;
            then.accept(ok);
        });
    }

    private Map<String, Integer> fastValues(int target) {
        Map<String, Integer> values = new LinkedHashMap<>();
        values.put("exposure_absolute", clamp(EXPOSURE[target], controls.range("exposure_absolute")));
        int[] r = controls.range("gain");
        if (r != null) values.put("gain", Math.round(r[0] + FAST_GAIN[target] * (r[1] - r[0])));
        r = controls.range("gamma");
        if (r != null) values.put("gamma", clamp(Math.round(r[2] * FAST_GAMMA[target]), r));
        r = controls.range("saturation");
        if (r != null) values.put("saturation", clamp(Math.round(r[2] * FAST_SATURATION[target]), r));
        return values;
    }

    /** The fast mode's pictures stopped: a short exposure starts them again; the first ones set the right one. */
    void wake() {
        worker.execute(() -> {
            if (!fast || controls == null) return;
            try {
                controls.set(java.util.Collections.singletonMap("exposure_absolute", WAKING));
                appliedLevel = -1;
            } catch (Throwable e) {
                Log.w(TAG, "Couldn't wake the camera: " + e);
            }
        });
    }

    /** Every camera frame (analysis thread). Cheap: a 32 x 24 grid of pixels a few times a second. */
    void onFrame(ImageProxy image, long nowMs) {
        if (unavailable) return;
        boolean quick = fastNow;
        if (quick != (image.getWidth() <= CameraSource.DEFAULT_SIZE.getWidth())) return;   // the last pictures of the mode before
        if (lastFrameAt > 0 && nowMs - lastFrameAt > GAP_MS) appliedLevel = -1;  // the camera restarted: set it again
        lastFrameAt = nowMs;
        if (nowMs - lastSample < SAMPLE_MS) return;
        lastSample = nowMs;
        float m = brightness(image);
        mean = mean < 0 ? m : quick ? 0.5f * mean + 0.5f * m : 0.7f * mean + 0.3f * m;
        darkest = Math.min(darkest, m);
        brightest = Math.max(brightest, m);
        if (!ready || busy) return;
        int next = level;
        if (quick) {
            if (appliedLevel >= 0 && nowMs - lastChange > FAST_SETTLE_MS) {
                if (mean < VERY_DARK) next = level + 2;
                else if (mean < DARK) next = level + 1;
                else if (mean > VERY_BRIGHT) next = level - 2;
                else if (mean > (level > FAST_BEST ? FAST_BRIGHT : BRIGHT)) next = level - 1;
                next = Math.max(0, Math.min(FAST_TOP, next));
                // only when it lasts: the TV's own picture lights the room, a dark or bright moment of it isn't the room's
                int way = Integer.signum(next - level);
                wanted = way != 0 && way == wantedWay ? wanted + 1 : 1;
                wantedWay = way;
                if (way != 0 && wanted < LASTS && mean > VERY_DARK && mean < VERY_BRIGHT) next = level;
            }
        } else if (appliedLevel >= 0 && nowMs - lastChange > SETTLE_MS) {
            if (mean < VERY_DARK) next = level + 2;
            else if (mean < DARK) next = level + 1;
            else if (mean > VERY_BRIGHT) next = level - 2;
            else if (mean > BRIGHT) next = level - 1;
            else if (mean > ENOUGH && (neededLevel != level || mean > neededMean + BRIGHTER || nowMs - neededAt > TRY_AGAIN_MS))
                next = level - 1;
            next = Math.max(0, Math.min(GAIN.length - 1, next));
            if (next > level && next == steppedFrom) {   // that step down was one too many
                neededLevel = steppedFrom;
                neededMean = meanBefore;
                neededAt = nowMs;
            }
            if (next != level) {
                steppedFrom = next < level ? level : -1;
                meanBefore = mean;
            }
        }
        if (next == level && appliedLevel == level) return;
        level = next;
        lastChange = nowMs;
        busy = true;
        final int target = next;
        final float seen = mean;
        worker.execute(() -> apply(target, seen));
    }

    /** The fast mode at its brightest and the picture still dark (analysis thread). */
    boolean tooDark() {
        return !unavailable && ready && fastNow && appliedLevel == FAST_TOP && level == FAST_TOP && mean >= 0 && mean < TOO_DARK;
    }

    /** Bright without any help (analysis thread). */
    boolean plentyOfLight() {
        return !unavailable && ready && !fastNow && appliedLevel == 0 && level == 0 && mean > PLENTY;
    }

    /** For the stats line: "light 4 (mean 107, root)". */
    String describe() {
        if (unavailable) return "";
        String range = darkest <= brightest ? ", " + Math.round(darkest) + "-" + Math.round(brightest) : "";
        darkest = 255;
        brightest = 0;
        return "light " + (appliedLevel >= 0 ? appliedLevel : "-") + " (mean " + Math.round(mean) + range + (how.isEmpty() ? "" : ", " + how) + ")";
    }

    private void apply(int target, float seen) {
        try {
            Map<String, Integer> values;
            if (fast) values = fastValues(Math.min(target, FAST_TOP));
            else {
                target = Math.min(target, GAIN.length - 1);
                values = new LinkedHashMap<>();
                int[] r = controls.range("gain");
                if (r != null) values.put("gain", Math.round(r[0] + GAIN[target] * (r[1] - r[0])));
                r = controls.range("gamma");
                if (r != null) values.put("gamma", clamp(Math.round(r[2] * GAMMA[target]), r));
                r = controls.range("saturation");
                if (r != null) values.put("saturation", clamp(Math.round(r[2] * SATURATION[target]), r));
                if (controls.range("exposure_auto_priority") != null) values.put("exposure_auto_priority", 0);
                r = controls.range("exposure_auto");
                if (r != null && r[1] >= 3) values.put("exposure_auto", 3);   // its own again after the fast mode
            }
            if (controls.set(values)) {
                appliedLevel = target;
                Log.i(TAG, "Camera light level " + target + " (picture mean " + Math.round(seen) + "): " + values);
            } else {
                Log.w(TAG, "Camera light level " + target + " refused: " + values);
                appliedLevel = target;  // don't retry every frame; the next change tries again
            }
        } catch (Throwable e) {
            giveUp("tuning failed: " + e);
        } finally {
            busy = false;
        }
    }

    private void giveUp(String why) {
        unavailable = true;
        Log.i(TAG, "Camera tuning off: " + why + ". The camera keeps its own settings.");
    }

    private String describeRanges() {
        StringBuilder sb = new StringBuilder();
        for (String name : CameraControls.NAMES) {
            int[] r = controls.range(name);
            if (r == null) continue;
            if (sb.length() > 0) sb.append(", ");
            sb.append(name).append(' ').append(r[0]).append("..").append(r[1]).append(" (default ").append(r[2])
              .append(", now ").append(r[3]).append(')');
        }
        return sb.toString();
    }

    private static int clamp(int v, int[] range) {
        return Math.max(range[0], Math.min(range[1], v));
    }

    /**
     * Mean brightness of the picture's middle (x 15-85 %, y 10-90 %): where the player stands. The luma of the RGB the
     * AI sees: from YUV frames each sample is converted to RGB first, exactly as CameraX converts (yuv_rgb.h), so the
     * levels above mean what they meant when CameraX handed over RGBA (until 2026-12-03).
     */
    private static float brightness(ImageProxy image) {
        ImageProxy.PlaneProxy[] planes = image.getPlanes();
        boolean yuv = image.getFormat() == ImageFormat.YUV_420_888 && planes.length >= 3;
        ImageProxy.PlaneProxy plane = planes[0];
        ByteBuffer b = plane.getBuffer();
        ByteBuffer bu = yuv ? planes[1].getBuffer() : null, bv = yuv ? planes[2].getBuffer() : null;
        int w = image.getWidth(), h = image.getHeight(), rs = plane.getRowStride(), ps = plane.getPixelStride();
        int crs = yuv ? planes[1].getRowStride() : 0, cps = yuv ? planes[1].getPixelStride() : 0;
        long sum = 0;
        int n = 0;
        int[] rgb = new int[3];
        for (int j = 0; j < 24; j++) {
            int y = h * (10 + 80 * j / 23) / 100;
            for (int i = 0; i < 32; i++) {
                int x = w * (15 + 70 * i / 31) / 100;
                int o = y * rs + x * ps;
                if (yuv) {
                    int c = (y >> 1) * crs + (x >> 1) * cps;
                    if (o >= b.limit() || c >= bu.limit() || c >= bv.limit()) continue;
                    toRgb(b.get(o) & 255, bu.get(c) & 255, bv.get(c) & 255, rgb);
                } else {
                    if (o + 2 >= b.limit()) continue;
                    rgb[0] = b.get(o) & 255;
                    rgb[1] = b.get(o + 1) & 255;
                    rgb[2] = b.get(o + 2) & 255;
                }
                sum += (77 * rgb[0] + 150 * rgb[1] + 29 * rgb[2]) >> 8;
                n++;
            }
        }
        return n > 0 ? (float) sum / n : 0f;
    }

    /** One pixel's RGB as CameraX makes it of Y, U, V (libyuv, full range: src/main/cpp/yuv_rgb.h YuvPixel). */
    private static void toRgb(int y, int u, int v, int[] rgb) {
        int y1 = (int) (((long) y * 0x0101 * 16320) >> 16) + 32;
        rgb[0] = clamp255((y1 + 90 * (v - 128)) >> 6);
        rgb[1] = clamp255((y1 - 22 * (u - 128) - 46 * (v - 128)) >> 6);
        rgb[2] = clamp255((y1 + 113 * (u - 128)) >> 6);
    }

    private static int clamp255(int v) {
        return v < 0 ? 0 : Math.min(v, 255);
    }

    /**
     * The camera's V4L2 node. Android's external camera HAL numbers USB cameras 100 + the node number ("109" =
     * /dev/video9); otherwise the first node the UVC driver made.
     */
    private static String devicePath(String cameraId) {
        try {
            int id = Integer.parseInt(cameraId);
            if (id >= 100 && new File("/dev/video" + (id - 100)).exists()) return "/dev/video" + (id - 100);
        } catch (Exception ignored) {
            // not a number: look for the UVC node below
        }
        File[] nodes = new File("/sys/class/video4linux").listFiles();
        if (nodes == null) return null;
        String best = null;
        int bestNumber = Integer.MAX_VALUE;
        for (File node : nodes) {
            try {
                if (!new File(node, "device/driver").getCanonicalPath().endsWith("uvcvideo")) continue;
                int number = Integer.parseInt(node.getName().replace("video", ""));
                if (number < bestNumber) {
                    bestNumber = number;
                    best = "/dev/" + node.getName();
                }
            } catch (Exception ignored) {
                // not readable: skip
            }
        }
        return best;
    }
}
