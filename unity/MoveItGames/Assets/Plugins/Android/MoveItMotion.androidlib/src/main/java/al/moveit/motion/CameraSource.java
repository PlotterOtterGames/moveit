package al.moveit.motion;

import android.app.Activity;
import android.graphics.ImageFormat;
import android.hardware.camera2.CameraCharacteristics;
import android.hardware.camera2.CaptureRequest;
import android.hardware.camera2.params.StreamConfigurationMap;
import android.util.Log;
import android.util.Range;
import android.util.Size;

import androidx.annotation.OptIn;
import androidx.camera.camera2.interop.Camera2CameraInfo;
import androidx.camera.camera2.interop.Camera2Interop;
import androidx.camera.camera2.interop.ExperimentalCamera2Interop;
import androidx.camera.core.CameraInfo;
import androidx.camera.core.CameraSelector;
import androidx.camera.core.ImageAnalysis;
import androidx.camera.core.resolutionselector.ResolutionSelector;
import androidx.camera.core.resolutionselector.ResolutionStrategy;
import androidx.camera.lifecycle.ProcessCameraProvider;
import androidx.core.content.ContextCompat;
import androidx.lifecycle.LifecycleOwner;

import com.google.common.util.concurrent.ListenableFuture;

import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.concurrent.Executor;

/**
 * CameraX frames for the pose engine. Prefers the box's USB camera (external), then a back camera, then a front one
 * (phones, emulators). 640×480 (or the nearest larger size the camera offers: 1024×768 on the X98K Pro; another size on
 * request, {@link #request}), keep-only-latest: frames are never queued, so there's no hidden latency. The camera's own
 * YUV_420_888 frames since 2026-12-03 (the native code reads them in place and converts only the pixels it needs:
 * {@link CameraFrame}); before, CameraX converted every frame to RGBA on its own thread, ~13-17 % of a core on the box
 * ({@link #frames}: still there, PerfLab's yuv=0).
 *
 * Frame rate: cameras slow down to ~15 fps in a dim room to expose longer, which adds ~33 ms of delay and blurs
 * fast moves. We ask auto-exposure for a range that never goes below ~30 fps (a slightly darker, noisier image
 * tracks far better than a blurred one). If the camera refuses it, it runs with its default range. USB cameras on
 * the TV boxes offer no such range (Android's external camera HAL only lists [f/2, f]): there {@link CameraTuner}
 * switches the camera's own exposure priority off and brightens it in the dark.
 *
 * <b>Fast</b> (2026-12-21): a size the camera delivers at 55 frames a second or more is asked for at that rate (the X98K
 * Pro's 640 x 480 "at 120", once {@link CameraModes} has let it through; ~64 with the exposure {@link CameraTuner} sets,
 * which the mode needs): the picture is over USB in ~10 ms instead of 33 and exposed for 16, so it is ~27 ms fresher when
 * the pose AI reads it. {@link MotionService} looks at the frames it needs only. Without that mode, or without control of
 * the exposure, the same request gets 1024 x 768 at 30 as before.
 */
final class CameraSource {
    /** Sets what the camera needs for a mode before it is bound; then hears whether that worked (any thread). */
    interface Preparer {
        void prepare(String cameraId, boolean fast, java.util.function.Consumer<Boolean> then);
    }

    interface Callback {
        void onStarted(String description);
        void onError(String message);
    }

    private static final String TAG = "MoveItMotion";
    private static final int LENS_FACING_EXTERNAL = 2;  // CameraSelector.LENS_FACING_EXTERNAL (marked experimental)
    static final Size DEFAULT_SIZE = new Size(640, 480);
    /** The camera's sharper picture, its full height at 30 frames a second: for a game that shows it large, and in the dark. */
    static final Size SHARP_SIZE = new Size(1024, 768);
    /** A size whose frames come at least this quickly is run at its own top rate. */
    private static final long FAST_NS = 18_000_000L;

    private final Preparer preparer;
    private final android.os.Handler main = new android.os.Handler(android.os.Looper.getMainLooper());
    private int bindings;   // main thread: a mode still being prepared when another is asked for is dropped
    private ProcessCameraProvider provider;
    private volatile String cameraId = "";
    private Size target = DEFAULT_SIZE;
    private boolean yuv;   // the frames as the camera's YUV (else CameraX converts them to RGBA)
    // what start() bound, for binding again at another size (main thread)
    private LifecycleOwner owner;
    private CameraInfo info;
    private Range<Integer> fps;
    private boolean fastRefused;
    private volatile float frameMs;   // the frame interval of a fast mode, 0 = an ordinary one
    private Executor analysisExecutor;
    private ImageAnalysis.Analyzer analyzer;

    /** The bound camera's Camera2 id ("109" for the X98K Pro's USB camera), "" before it starts. */
    String cameraId() {
        return cameraId;
    }

    CameraSource(Preparer preparer) {
        this.preparer = preparer;
    }

    /** The fast mode failed on this box: ordinary modes from now on, binding again. Main thread. */
    void giveUpFast() {
        fastRefused = true;
        if (provider == null || info == null) return;
        try {
            bind(owner, info, fps, analysisExecutor, analyzer);
        } catch (Throwable e) {
            Log.w(TAG, "Camera refused after its fast mode: " + e);
        }
    }

    /** The camera's frame interval (ms) while it runs in a fast mode (55 frames a second or more), else 0. */
    float fastFrameMs() {
        return frameMs;
    }

    /**
     * Lets the camera go and forgets which cameras there were: CameraX looks once, as it starts, so it has to be stopped and
     * started for one that was plugged in later. Main thread; then runs there too, whether it worked or not.
     */
    @SuppressWarnings("RestrictedApi")
    void close(Runnable then) {
        ListenableFuture<Void> done;
        try {
            if (provider != null) {
                provider.unbindAll();
                done = provider.shutdownAsync();
            } else done = ProcessCameraProvider.shutdown();   // (it failed to start: that answer is kept until then)
        } catch (Throwable e) {
            Log.w(TAG, "Camera didn't close: " + e);
            done = null;
        }
        provider = null;
        info = null;
        cameraId = "";
        frameMs = 0f;
        fastRefused = false;
        if (done == null) then.run();
        else done.addListener(then, activityExecutor);
    }

    private Executor activityExecutor = Runnable::run;

    /** Must be called on the main thread. */
    void start(Activity activity, LifecycleOwner owner, Executor analysisExecutor, ImageAnalysis.Analyzer analyzer,
               Callback callback) {
        activityExecutor = ContextCompat.getMainExecutor(activity);
        ListenableFuture<ProcessCameraProvider> future = ProcessCameraProvider.getInstance(activity);
        future.addListener(() -> {
            try {
                provider = future.get();
                CameraInfo info = pick(provider.getAvailableCameraInfos());
                if (info == null) {
                    callback.onError("no-camera");
                    return;
                }
                Range<Integer> fps = pickFpsRange(info);
                try {
                    bind(owner, info, fps, analysisExecutor, analyzer);
                } catch (Throwable e) {
                    if (fps == null) throw e;
                    Log.w(TAG, "Camera refused " + fps + " fps, using its default range: " + e);
                    fps = null;
                    bind(owner, info, null, analysisExecutor, analyzer);
                }
                cameraId = idOf(info);
                this.owner = owner;
                this.info = info;
                this.fps = fps;
                this.analysisExecutor = analysisExecutor;
                this.analyzer = analyzer;
                Log.i(TAG, "Camera " + describe(info) + " " + cameraId + ", fps range " + (fps != null ? fps : "default")
                        + ", " + (yuv ? "YUV" : "RGBA") + " frames");
                callback.onStarted(describe(info));
            } catch (Throwable e) {
                Log.e(TAG, "Camera start failed", e);
                callback.onError("camera: " + e.getMessage());
            }
        }, ContextCompat.getMainExecutor(activity));
    }

    /**
     * The camera's own YUV frames (true) or RGBA frames converted by CameraX (false: as before 2026-12-03), binding the
     * camera again if it runs. YUV only where the native code reads them ({@link FrameShare#available}). Must be called
     * on the main thread.
     */
    void frames(boolean yuv) {
        if (yuv == this.yuv) return;
        this.yuv = yuv;
        if (provider == null || info == null) return;   // start() binds with it
        try {
            bind(owner, info, fps, analysisExecutor, analyzer);
            Log.i(TAG, "Camera frames: " + (yuv ? "YUV" : "RGBA"));
        } catch (Throwable e) {
            Log.w(TAG, "Camera frames " + (yuv ? "YUV" : "RGBA") + " refused: " + e);
        }
    }

    /** Must be called on the main thread. */
    void stop() {
        if (provider != null) provider.unbindAll();
    }

    /**
     * Asks for frames of about this size (the nearest the camera offers, larger first), binding the camera again if
     * it runs. More pixels on a player standing at TV distance for the pose AI, at the cost of converting bigger
     * frames. Must be called on the main thread.
     */
    void request(Size size) {
        if (size.equals(target)) return;
        boolean same = info != null && sameHere(size, target);
        target = size;
        if (provider == null || info == null || same) return;   // start() binds with it
        try {
            bind(owner, info, fps, analysisExecutor, analyzer);
            Log.i(TAG, "Camera size requested: " + size);
        } catch (Throwable e) {
            Log.w(TAG, "Camera size " + size + " refused: " + e);
        }
    }

    @OptIn(markerClass = ExperimentalCamera2Interop.class)
    private void bind(LifecycleOwner owner, CameraInfo info, Range<Integer> fps, Executor analysisExecutor,
                      ImageAnalysis.Analyzer analyzer) {
        int mine = ++bindings;
        boolean canBeFast = fastRange(info, target) != null;
        Range<Integer> fast = fastRefused || !canBeFast ? null : fastRange(info, target);
        // (the fast size without its rate would run at that rate all the same: the sharp one instead)
        Size ordinary = canBeFast ? SHARP_SIZE : target;
        if (fast == null) {
            preparer.prepare(idOf(info), false, ok -> { });
            bind(owner, info, ordinary, fps, false, analysisExecutor, analyzer);
            return;
        }
        preparer.prepare(idOf(info), true, ok -> main.post(() -> {
            if (mine != bindings) return;
            try {
                if (ok) {
                    bind(owner, info, target, fast, true, analysisExecutor, analyzer);
                    return;
                }
                Log.i(TAG, "Camera: no control of its exposure here, so not its fast mode");
            } catch (Throwable e) {
                Log.w(TAG, "Camera refused " + fast + " fps: " + e);
            }
            fastRefused = true;
            preparer.prepare(idOf(info), false, x -> { });
            try {
                bind(owner, info, ordinary, fps, false, analysisExecutor, analyzer);
            } catch (Throwable e) {
                Log.e(TAG, "Camera refused: " + e);
            }
        }));
    }

    @OptIn(markerClass = ExperimentalCamera2Interop.class)
    private void bind(LifecycleOwner owner, CameraInfo info, Size size, Range<Integer> fps, boolean fast,
                      Executor analysisExecutor, ImageAnalysis.Analyzer analyzer) {
        ImageAnalysis.Builder builder = new ImageAnalysis.Builder()
                .setResolutionSelector(new ResolutionSelector.Builder()
                        .setResolutionStrategy(new ResolutionStrategy(size,
                                ResolutionStrategy.FALLBACK_RULE_CLOSEST_HIGHER_THEN_LOWER))
                        .setResolutionFilter((sizes, rotation) -> exactFirst(sizes, size))
                        .build())
                .setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
                .setOutputImageFormat(yuv ? ImageAnalysis.OUTPUT_IMAGE_FORMAT_YUV_420_888
                        : ImageAnalysis.OUTPUT_IMAGE_FORMAT_RGBA_8888);
        if (fps != null)
            new Camera2Interop.Extender<>(builder).setCaptureRequestOption(CaptureRequest.CONTROL_AE_TARGET_FPS_RANGE, fps);
        ImageAnalysis analysis = builder.build();
        analysis.setAnalyzer(analysisExecutor, analyzer);
        provider.unbindAll();
        provider.bindToLifecycle(owner, info.getCameraSelector(), analysis);
        frameMs = fast ? 1000f / fps.getUpper() : 0f;
        Log.i(TAG, "Camera asked for " + size + (fast ? " at " + fps + " fps (fast)" : ""));
    }

    /**
     * The frame rate range to ask for when the camera delivers exactly this size quickly ({@link #FAST_NS}): the range that
     * tops out at the size's own rate (Android's external camera HAL offers [f/2, f] of each rate and runs the camera at the
     * range's top; without a request it asks for 30, can't, and logs a warning for every single frame). Null: an ordinary
     * size.
     */
    @OptIn(markerClass = ExperimentalCamera2Interop.class)
    private static Range<Integer> fastRange(CameraInfo info, Size size) {
        try {
            if (info.getLensFacing() != LENS_FACING_EXTERNAL) return null;   // phones choose their own (pickFpsRange)
            Camera2CameraInfo camera = Camera2CameraInfo.from(info);
            StreamConfigurationMap map = camera.getCameraCharacteristic(CameraCharacteristics.SCALER_STREAM_CONFIGURATION_MAP);
            if (map == null || !map.isOutputSupportedFor(ImageFormat.YUV_420_888)) return null;
            Size[] sizes = map.getOutputSizes(ImageFormat.YUV_420_888);
            if (sizes == null || !Arrays.asList(sizes).contains(size)) return null;
            long shortest = map.getOutputMinFrameDuration(ImageFormat.YUV_420_888, size);
            if (shortest <= 0 || shortest > FAST_NS) return null;
            Range<Integer>[] ranges = camera.getCameraCharacteristic(CameraCharacteristics.CONTROL_AE_AVAILABLE_TARGET_FPS_RANGES);
            Range<Integer> best = null;
            if (ranges != null)
                for (Range<Integer> r : ranges)
                    if (r.getUpper() <= 1e9 / shortest + 1.5 && (best == null || r.getUpper() > best.getUpper())) best = r;
            return best != null && best.getUpper() >= 1e9 / FAST_NS ? best : null;
        } catch (Throwable e) {
            Log.w(TAG, "Can't read the camera's fast modes: " + e);
            return null;
        }
    }

    /**
     * The requested size first when the camera offers exactly that size: CameraX otherwise prefers 4:3 sizes, so a
     * request for the X98K Pro's 1280 x 1024 (5:4) or 1920 x 1080 still got 1024 x 768. No exact match: as CameraX sorted
     * them.
     */
    private static List<Size> exactFirst(List<Size> sizes, Size target) {
        if (!sizes.contains(target) || sizes.get(0).equals(target)) return sizes;
        List<Size> out = new ArrayList<>(sizes.size());
        out.add(target);
        for (Size s : sizes) if (!s.equals(target)) out.add(s);
        return out;
    }

    /**
     * The auto-exposure range whose lowest frame rate is closest to 30 fps (at least 25), preferring a higher top
     * (up to 60: in a bright room fresher frames mean less delay). Null if the camera has no such range.
     */
    @OptIn(markerClass = ExperimentalCamera2Interop.class)
    private static Range<Integer> pickFpsRange(CameraInfo info) {
        Range<Integer>[] ranges;
        try {
            ranges = Camera2CameraInfo.from(info).getCameraCharacteristic(
                    CameraCharacteristics.CONTROL_AE_AVAILABLE_TARGET_FPS_RANGES);
        } catch (Throwable e) {
            Log.w(TAG, "Can't read camera fps ranges: " + e);
            return null;
        }
        if (ranges == null) return null;
        Log.i(TAG, "Camera fps ranges: " + Arrays.toString(ranges));
        Range<Integer> best = null;
        for (Range<Integer> r : ranges) {
            int low = r.getLower(), high = r.getUpper();
            if (low < 25 || low > 30 || high > 60) continue;
            if (best == null || low > best.getLower() || (low == best.getLower() && high > best.getUpper())) best = r;
        }
        return best;
    }

    /** On this box asking for either size gives the same frames (no fast mode: both get 1024 x 768): no need to bind again,
     *  which stops the pictures for half a second. */
    @OptIn(markerClass = ExperimentalCamera2Interop.class)
    private boolean sameHere(Size a, Size b) {
        try {
            StreamConfigurationMap map = Camera2CameraInfo.from(info).getCameraCharacteristic(
                    CameraCharacteristics.SCALER_STREAM_CONFIGURATION_MAP);
            List<Size> sizes = Arrays.asList(map.getOutputSizes(ImageFormat.YUV_420_888));
            return !sizes.contains(DEFAULT_SIZE) && sizes.contains(SHARP_SIZE)
                    && (a.equals(DEFAULT_SIZE) || a.equals(SHARP_SIZE)) && (b.equals(DEFAULT_SIZE) || b.equals(SHARP_SIZE));
        } catch (Throwable e) {
            return false;
        }
    }

    @OptIn(markerClass = ExperimentalCamera2Interop.class)
    private static String idOf(CameraInfo info) {
        try {
            return Camera2CameraInfo.from(info).getCameraId();
        } catch (Throwable e) {
            return "";
        }
    }

    private static CameraInfo pick(List<CameraInfo> infos) {
        int[] preference = {LENS_FACING_EXTERNAL, CameraSelector.LENS_FACING_BACK, CameraSelector.LENS_FACING_FRONT};
        for (int facing : preference)
            for (CameraInfo info : infos)
                if (info.getLensFacing() == facing) return info;
        return infos.isEmpty() ? null : infos.get(0);
    }

    private static String describe(CameraInfo info) {
        switch (info.getLensFacing()) {
            case LENS_FACING_EXTERNAL: return "USB";
            case CameraSelector.LENS_FACING_BACK: return "back";
            case CameraSelector.LENS_FACING_FRONT: return "front";
            default: return "camera";
        }
    }
}
