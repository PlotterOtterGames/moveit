package al.moveit.motion;

import android.Manifest;
import android.app.Activity;
import android.content.pm.PackageManager;
import android.graphics.Bitmap;
import android.graphics.Matrix;
import android.os.SystemClock;
import android.util.Log;

import androidx.annotation.NonNull;
import androidx.camera.core.ImageProxy;
import androidx.lifecycle.Lifecycle;
import androidx.lifecycle.LifecycleOwner;
import androidx.lifecycle.LifecycleRegistry;

import java.nio.ByteBuffer;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/**
 * The box's motion service: camera → pose AI → skeleton packets to the game on 127.0.0.1 (Motion Protocol v1.1).
 * Called from Unity (Assets/MoveSDK/Runtime/Android/AndroidMotionService.cs):
 * {@code start(activity, port, model)}, {@code pause()}, {@code getStatus()}, and {@code setVideo(port, width, on)} for
 * the camera preview stream (Pikturo's camera mode).
 */
public final class MotionService implements LifecycleOwner {
    private static final String TAG = "MoveItMotion";
    private static MotionService instance;

    private final Activity activity;
    private final LifecycleRegistry lifecycle;
    private final ExecutorService analysisThread = Executors.newSingleThreadExecutor();
    private final CameraTuner tuner = new CameraTuner();   // the USB camera's brightness in a dim room
    private final CameraSource camera = new CameraSource(tuner::prepare);
    private final VideoStreamer video = new VideoStreamer();
    private long videoFrame;
    private final PoseEngine engine;
    private PacketWriter writer;

    private volatile String state = "starting";
    private volatile String error = "";
    private volatile String cameraName = "";
    private volatile float fps, inferenceMs, cameraFps;
    private volatile long lastResultAt;    // the analysis thread's or the NPU thread's result, never both at once
    private long lastFrameNs, lastStatsLogAt;
    /** Nobody seen for this long: the pose AI only looks every IDLE_INTERVAL_MS (4 times a second). On the NPU the
     *  frames of the last IDLE_WATCH_MS before a look (three at 30 fps) go into the person detector's running average
     *  (it looks at one frame and at the average of four by turns: in a dark room it finds people in the average). Until
     *  2026-11-10: a look every 150 ms at a single frame. */
    private static final long IDLE_AFTER_MS = 2000, IDLE_INTERVAL_MS = 250, IDLE_WATCH_MS = 105;
    private volatile long lastPersonAt;    // also set by pipelined results (the NPU thread)
    private long lastAiAt;                 // analysis thread only
    private final float[] inference = new float[1];
    private final Pose pose = new Pose();  // analysis thread only
    private Bitmap reusedFrame;  // analysis thread only
    private final CameraFrame buffers = new CameraFrame();   // the frame's buffers read in place (analysis thread)
    private long checkedLayout = -1;                          // the YUV layout last checked against CameraX's conversion
    private volatile boolean snapshotRequested;

    // Stutter diagnostics, counted between stats lines (synchronized: results also come from the NPU thread when
    // pipelined; tools/motion/frame_timing_sim.py): camera frames
    // the AI never saw (a gap between the capture times of two analysed frames, in camera frame intervals; the camera
    // keeps only the newest frame while the AI is busy), people lost (a frame with a person, the next without: the
    // detector runs again, ~43 ms on the box's NPU, and the smoothing starts over), and the slowest frame.
    private long lastAnalysedNs;
    private boolean lastAnalysedIdle = true, lastFound;
    private float frameIntervalMs, shortestGapMs;   // the camera's frame interval: the shortest gap between analysed frames
    private int skippedFrames, peopleLost;
    private int poseGaps, longGaps;        // the time between two pictures the AI looked at: how many, over 40 ms, their sum
    private float poseGapSum;
    private float worstMs;
    private volatile int lastSkipped = -1, lastLost = -1;   // the last stats window's counts, for getStatus()
    private volatile float frameAgeMs;                       // capture to the start of the analysis, smoothed
    private volatile String frameClock = "";                 // the clock the camera stamps frames on (captureWallTime)

    private MotionService(Activity activity, int port, String model) {
        this.activity = activity;
        this.lifecycle = new LifecycleRegistry(this);
        this.engine = new PoseEngine(activity, model);
        try {
            writer = new PacketWriter(port);
        } catch (Exception e) {
            fail("udp: " + e.getMessage());
        }
        // The manifest asks the TV for its game mode (ALLM); this says whether this box + TV can do it at all.
        if (android.os.Build.VERSION.SDK_INT >= 30 && activity.getDisplay() != null)
            Log.i(TAG, "TV game mode (ALLM) supported: " + activity.getDisplay().isMinimalPostProcessingSupported());
    }

    // ---------------------------------------------------------------- API for Unity

    /** Starts (or resumes) the camera and pose AI. model: "auto", "full" or "lite". */
    public static synchronized void start(Activity activity, int port, String model) {
        if (activity.checkSelfPermission(Manifest.permission.CAMERA) != PackageManager.PERMISSION_GRANTED) {
            Log.w(TAG, "Camera permission not granted");
            if (instance != null) instance.state = "no-permission";
            else statusWithoutInstance = "no-permission";
            return;
        }
        statusWithoutInstance = "stopped";
        if (instance == null) {
            instance = new MotionService(activity, port, model);
            instance.boot();
        } else {
            instance.resume();
        }
    }

    /** Stops the camera while the app is in the background (the engine stays loaded for a quick resume). */
    public static synchronized void pause() {
        if (instance != null) instance.activity.runOnUiThread(() -> {
            instance.lifecycle.handleLifecycleEvent(Lifecycle.Event.ON_STOP);  // camera off
            instance.state = "paused";
        });
    }

    /** Small JSON status for the game's Settings / camera test screens. */
    public static String getStatus() {
        MotionService s = instance;
        if (s == null) return "{\"state\":\"" + statusWithoutInstance + "\"}";
        return "{\"state\":\"" + s.state + "\",\"camera\":\"" + s.cameraName + "\",\"delegate\":\"" + s.engine.delegate()
                + "\",\"model\":\"" + s.engine.model() + "\",\"fps\":" + round(s.fps) + ",\"inf\":" + round(s.inferenceMs)
                + ",\"cam\":" + round(s.cameraFps) + ",\"skipped\":" + s.lastSkipped + ",\"lost\":" + s.lastLost
                + ",\"age\":" + round(s.frameAgeMs) + ",\"clock\":\"" + s.frameClock
                + "\",\"error\":\"" + s.error.replace("\"", "'") + "\"}";
    }

    private static volatile String statusWithoutInstance = "stopped";

    /**
     * Camera preview stream: while on, small JPEG frames of what the camera sees go to the game on 127.0.0.1:port
     * (never off the device). The game repeats on = true about once a second; it stops by itself 3 s after the last.
     */
    public static void setVideo(int port, int width, boolean on) {
        MotionService s = instance;
        if (s != null) s.video.request(port, width, on);
    }

    /**
     * The camera frame size to ask for while running (the nearest the camera offers, larger first); 0 x 0 = the
     * default: 640 x 480, the camera's fast mode where it has one ({@link CameraSource#fastFrameMs}: 120 frames a second on
     * the X98K Pro; until 2026-12-21 1024 x 768 at 30), and in a room too dark for it the sharp one ({@link #watchLight}).
     * 1024 x 768 = the sharp one always (a game that shows the picture large: Vishu!). PerfLab's camera= too.
     */
    public static void setCameraSize(int width, int height) {
        android.util.Size size = width > 0 && height > 0 ? new android.util.Size(width, height) : CameraSource.DEFAULT_SIZE;
        cameraSize = size;   // a request before the service exists (PerfLab at startup) is used when it starts
        MotionService s = instance;
        if (s != null) s.activity.runOnUiThread(() -> s.camera.request(s.sizeNow()));
    }

    /** Poses a second at most while the camera runs in a fast mode; 0 = the default ({@link #POSE_RATE}). PerfLab's poserate=. */
    public static void setPoseRate(float perSecond) {
        poseRate = perSecond;
    }

    /**
     * A fast camera delivers far more frames than the pose AI can use: it takes this many a second at most, each as fresh as
     * it can be. 30 a second is what the NPU did for the 30 fps camera (its heat, and its share of the memory bus the games
     * need: docs/hardware.md); a few more shorten the wait for the next one.
     */
    private static final float POSE_RATE = 36f;
    private static volatile float poseRate;
    private long lastTakenNs;              // analysis thread only
    private long paidUntilNs;              // the pictures taken so far, each worth 1 / rate s: up to when they pay (analysis thread)
    /** How much longer than its crop a picture may wait for the NPU, as a share of the time to the next picture. Until
     *  2026-12-22 it was 1 ms: with the NPU at 28-31 ms a pose in a game and a picture every 15.6 ms, a picture that would have
     *  waited 3 ms was left for the next one, and the poses came 31 or 47 ms apart by turns (41 % of the user's bout that evening
     *  over 40 ms, 26 poses a second; in dimmer light, a picture every 20.8 ms, all of them 42). Waiting a little costs less than
     *  another picture: 31 a second, 7 % over 40 ms, and the newest pose no older (docs/hardware.md). */
    private static final float MAY_WAIT = 0.6f;

    /** Whether the pose AI should look at this frame of a fast camera (frames fastMs apart): not before the next is due, not
     *  more than the rate on average, and not while the NPU is busy for so long that the next one is the better choice. */
    private boolean due(long captureNs, float fastMs) {
        float gap = (captureNs - lastTakenNs) / 1e6f, rate = poseRate > 0 ? poseRate : POSE_RATE;
        long each = (long) (1e9 / rate);
        if (gap >= 0 && gap < 1000f / rate - 0.5f * fastMs) return false;
        if (gap >= 0 && gap < 60f) {
            if (captureNs < paidUntilNs - each) return false;
            if (engine.tooEarly(MAY_WAIT * fastMs)) return false;
        }
        paidUntilNs = Math.max(paidUntilNs, captureNs) + each;
        if (paidUntilNs > captureNs + 4 * each) paidUntilNs = captureNs + each;   // (the camera's clock jumped)
        lastTakenNs = captureNs;
        return true;
    }

    // The camera's fast mode can stop sending pictures (its firmware; CameraTuner keeps the exposure where it doesn't): then
    // Android's camera HAL waits for the next one for ever. A shorter exposure starts them again; if not, the HAL is started
    // again and the camera stays in its ordinary mode.
    private static final long STOPPED_MS = 400, WATCH_MS = 150;
    private static final int WAKES = 5;
    private volatile long lastFrameWall;   // when a camera frame last came (elapsedRealtime), 0 = none since the last trouble
    private int wakes;                     // watch thread only
    private long wokenAt;
    private final java.util.concurrent.ScheduledExecutorService watch = Executors.newSingleThreadScheduledExecutor(r -> {
        Thread t = new Thread(r, "camera-watch");
        t.setDaemon(true);
        return t;
    });

    // Which cameras there are, asked now and then: one plugged in later is opened, one pulled out is let go
    private static final long LOOK_MS = 1000;
    private final CameraPresence presence = new CameraPresence();
    private static volatile boolean pretendGone;

    /** PerfLab's camgone=1: as if the camera had been pulled out (for trying this without a hand at the box). */
    public static void setCameraGone(boolean gone) {
        pretendGone = gone;
    }

    private java.util.List<String> camerasThere() {
        if (pretendGone) return java.util.Collections.emptyList();
        try {
            android.hardware.camera2.CameraManager m =
                    (android.hardware.camera2.CameraManager) activity.getSystemService(android.content.Context.CAMERA_SERVICE);
            return java.util.Arrays.asList(m.getCameraIdList());
        } catch (Throwable e) {
            return java.util.Collections.emptyList();   // (its service is being started again)
        }
    }

    private void lookForCamera() {
        try {
            if (state.equals("paused")) return;
            java.util.List<String> there = camerasThere();
            switch (presence.look(there, SystemClock.elapsedRealtime())) {
                case OPEN:
                    Log.i(TAG, "Cameras now: " + there + ", opening one");
                    presence.opening(there);
                    activity.runOnUiThread(() -> camera.close(this::openCamera));
                    break;
                case CLOSE:
                    Log.w(TAG, "The camera was pulled out");
                    error = "no-camera";
                    state = "no-camera";
                    cameraName = "";
                    lastFrameWall = 0;
                    activity.runOnUiThread(() -> camera.close(() -> { }));
                    break;
                default:
            }
        } catch (Throwable e) {
            Log.w(TAG, "Looking for the camera: " + e);
        }
    }

    /** Main thread. */
    private void openCamera() {
        camera.start(activity, this, analysisThread, this::analyze, new CameraSource.Callback() {
            @Override
            public void onStarted(String description) {
                presence.opened(camera.cameraId());
                cameraName = description;
                error = "";
                lastFrameWall = 0;
                if (!state.equals("paused")) state = "running";
                Log.i(TAG, "Camera " + description + " started");
                if ("USB".equals(description)) tuner.cameraStarted(camera.cameraId());
            }

            @Override
            public void onError(String message) {
                presence.failed(SystemClock.elapsedRealtime());
                boolean paused = state.equals("paused");
                fail(message);
                if (paused) state = "paused";
            }
        });
    }

    private void watchCamera() {
        try {
            long last = lastFrameWall, now = SystemClock.elapsedRealtime();
            if (camera.fastFrameMs() <= 0 || last == 0 || !state.equals("running")) {
                wakes = 0;
                return;
            }
            if (now - last < STOPPED_MS) {
                if (wakes > 0) Log.i(TAG, "Camera: pictures again after " + wakes + " tries");
                wakes = 0;
                return;
            }
            if (now - wokenAt < STOPPED_MS) return;   // give the last try its time
            wokenAt = now;
            if (++wakes <= WAKES) {
                Log.w(TAG, "Camera: no picture for " + (now - last) + " ms in its fast mode, waking it (" + wakes + ")");
                tuner.wake();
                return;
            }
            Log.w(TAG, "Camera: its fast mode stopped for good, back to the ordinary one");
            wakes = 0;
            lastFrameWall = 0;
            CameraModes.restartHal();
            activity.runOnUiThread(camera::giveUpFast);
        } catch (Throwable e) {
            Log.w(TAG, "Camera watch: " + e);
        }
    }

    // The light: a fast mode exposes each picture for 8 ms at most, a dim room needs up to 33
    private volatile boolean tooDark;      // the sharp mode, because of the dark
    private long lightSince;               // analysis thread: since when it has been too dark, or bright again
    private static final long LIGHT_MS = 5000;

    /** The size to ask for: what the game wants, or the sharp mode while the room is too dark for the fast one. */
    private android.util.Size sizeNow() {
        android.util.Size size = cameraSize;
        return tooDark && size.equals(CameraSource.DEFAULT_SIZE) ? CameraSource.SHARP_SIZE : size;
    }

    /** Too dark for the fast mode (the brightest the camera can be made and still dark for 5 s): the sharp one, 30 frames a
     *  second and four times the light. Back once the room is plainly bright and nobody is playing. */
    private void watchLight(long now, boolean idle, float fastMs) {
        boolean change = tooDark ? idle && tuner.plentyOfLight() : fastMs > 0 && tuner.tooDark();
        if (!change) lightSince = 0;
        else if (lightSince == 0) lightSince = now;
        else if (now - lightSince > LIGHT_MS) {
            lightSince = 0;
            tooDark = !tooDark;
            Log.i(TAG, tooDark ? "Too dark for the fast camera mode: 1024 x 768 at 30" : "Light enough for the fast camera mode again");
            activity.runOnUiThread(() -> camera.request(sizeNow()));
        }
    }

    private static volatile android.util.Size cameraSize = CameraSource.DEFAULT_SIZE;

    /**
     * The camera frames' format: "1" = the camera's own YUV, read in place by the native code (only the pixels it needs
     * converted), "0" = RGBA converted by CameraX on its own thread first (as until 2026-12-03), "" = the default
     * ({@link #YUV_BY_DEFAULT}). PerfLab's yuv=, for comparing the two in one build on the box. YUV only where the native
     * code loads. Rebinds the camera when it changes; a request before the service exists is used when it starts.
     */
    public static void setCameraFrames(String frames) {
        framesRequest = frames == null ? "" : frames;
        MotionService s = instance;
        if (s != null) s.activity.runOnUiThread(() -> s.camera.frames(yuvFrames()));
    }

    /**
     * YUV frames unless asked otherwise ({@link #setCameraFrames}): since 2026-12-03, checked on the box (the same poses
     * and pictures; CameraX's thread 15 % -> 2.6 % of a core; docs/hardware.md "The camera frames as YUV").
     */
    private static final boolean YUV_BY_DEFAULT = true;
    private static volatile String framesRequest = "";

    /** A YUV layout converted here differed from CameraX's conversion: RGBA frames from then on, whatever is asked. */
    private static volatile boolean conversionDiffers;

    private static boolean yuvFrames() {
        String f = framesRequest;
        return !conversionDiffers && (f.isEmpty() ? YUV_BY_DEFAULT : !"0".equals(f)) && FrameShare.available();
    }

    /** Switches the pose model ("auto", "full" or "lite") while running; the engine re-opens on the analysis thread. */
    public static void setModel(String model) {
        MotionService s = instance;
        if (s != null) s.analysisThread.execute(() -> {
            // (a model takes ~0.8 s to open, on the thread the pictures come to: none meanwhile isn't a stopped camera)
            if (s.lastFrameWall > 0) s.lastFrameWall = SystemClock.elapsedRealtime() + 1500;
            try {
                s.engine.setModel(model);
            } catch (Throwable e) {
                s.fail("model: " + e.getMessage());
            }
        });
    }

    /**
     * Up to how many people the pose AI follows (1 or 2: two-player games ask for 2 while they want a second player) and,
     * on the NPU, the landmark model's runs per second shared by them (0 = each one every frame; 30 = they take turns, the
     * same NPU load as one person). twin: one person's landmarks run twice (a second person's cost, PerfLab). Fewer than
     * followed: keepTrack (a packet's "tid") stays followed, the others end. bench: the NPU runs maxPeople fixed crops as
     * if they were people, their cost with nobody in front of the camera (PerfLab). Applied on the analysis thread; a
     * request before the service exists is used when it starts.
     */
    public static void setPeople(int maxPeople, float runsPerSecond, boolean twin, int keepTrack, boolean bench) {
        people = new float[]{maxPeople, runsPerSecond, twin ? 1 : 0, keepTrack, bench ? 1 : 0};
        MotionService s = instance;
        if (s != null) s.analysisThread.execute(s::applyPeople);
    }

    private static volatile float[] people = {1, 0, 0, 0, 0};

    /**
     * While two people share the NPU's landmark runs: the one followed as track (a packet's "tid") gets share of them
     * (0.67 = two frames in three, ~20 poses a second; the other ~10), 0 = they take turns evenly. A two-player game
     * gives it to the player who has to move now (Tenis!: the one the ball is coming to). Applied on the analysis thread.
     */
    public static void setFocus(int track, float share) {
        focus = new float[]{track, share};
        MotionService s = instance;
        if (s != null) s.analysisThread.execute(s::applyFocus);
    }

    private static volatile float[] focus = {0, 0};

    private void applyFocus() {
        float[] f = focus;
        try {
            engine.setFocus((int) f[0], f[1]);
        } catch (Throwable e) {
            Log.w(TAG, "focus: " + e);   // the runs stay shared evenly
        }
    }

    private void applyPeople() {
        float[] p = people;
        try {
            engine.setPeople((int) p[0], p[1], p[2] > 0, (int) p[3], p[4] > 0);
        } catch (Throwable e) {
            fail("people: " + e.getMessage());
        }
    }

    /**
     * Saves the next camera frame (exactly what the AI sees) as camera-snapshot.jpg in the app's files folder, for
     * checking camera framing and lighting. Only on request, overwritten each time, never sent anywhere.
     * Returns the file path.
     */
    public static String requestSnapshot() {
        MotionService s = instance;
        if (s == null) return "";
        s.snapshotRequested = true;
        return new java.io.File(s.activity.getExternalFilesDir(null), "camera-snapshot.jpg").getAbsolutePath();
    }

    @NonNull
    @Override
    public Lifecycle getLifecycle() {
        return lifecycle;
    }

    // ---------------------------------------------------------------- internals

    private void boot() {
        analysisThread.execute(() -> {
            try {
                applyPeople();
                applyFocus();
                engine.open();
                CameraModes.unlock();   // before the camera: Android asks its HAL for the modes only then
            } catch (Throwable e) {
                fail("model: " + e.getMessage());
                return;
            }
            activity.runOnUiThread(() -> {
                lifecycle.handleLifecycleEvent(Lifecycle.Event.ON_CREATE);
                camera.request(sizeNow());   // not bound yet: only remembered for start()
                camera.frames(yuvFrames());
                presence.opening(camerasThere());
                openCamera();
                lifecycle.handleLifecycleEvent(Lifecycle.Event.ON_RESUME);  // camera on
            });
            watch.scheduleWithFixedDelay(this::watchCamera, 3000, WATCH_MS, java.util.concurrent.TimeUnit.MILLISECONDS);
            watch.scheduleWithFixedDelay(this::lookForCamera, 3000, LOOK_MS, java.util.concurrent.TimeUnit.MILLISECONDS);
        });
    }

    private void resume() {
        activity.runOnUiThread(() -> {
            lastFrameWall = 0;   // the camera starts again: nothing has stopped
            lifecycle.handleLifecycleEvent(Lifecycle.Event.ON_RESUME);
            if (state.equals("paused")) state = presence.isOpen() ? "running" : error.startsWith("no-camera") ? "no-camera" : "starting";
        });
    }

    /**
     * CameraX analyzer, on the analysis thread. Nobody seen for a couple of seconds: the pose AI only looks a few
     * times a second ({@link #IDLE_INTERVAL_MS}), and when the game doesn't want the camera picture either, the thread
     * sleeps in between, so CameraX doesn't even convert those frames: on the box the person detector on every frame
     * kept the NPU ~80 % busy for an empty room (heat). On the NPU the frame is read straight from CameraX's buffer.
     */
    private void analyze(@NonNull ImageProxy image) {
        long now = SystemClock.elapsedRealtime();
        boolean idle = now - lastPersonAt > IDLE_AFTER_MS && !engine.bench();
        boolean videoOn = video.streaming();
        try {
            long stamp = image.getImageInfo().getTimestamp();
            if (lastFrameNs > 0 && stamp > lastFrameNs) cameraFps = smooth(cameraFps, 1e9f / (stamp - lastFrameNs));
            lastFrameNs = stamp;
            lastFrameWall = now;
            float fastMs = camera.fastFrameMs();
            if (fastMs > 0 && !due(stamp, fastMs)) return;   // (the next one is 8 ms away)

            tuner.onFrame(image, now);
            watchLight(now, idle, fastMs);
            if (now - lastStatsLogAt > 5000) {
                lastStatsLogAt = now;
                String detail = engine.detail(), light = tuner.describe();
                synchronized (this) {
                    Log.i(TAG, "stats: camera " + round(cameraFps) + " fps, AI " + round(fps) + " fps, "
                            + round(inferenceMs) + " ms, " + engine.delegate() + " " + engine.model()
                            + (detail.isEmpty() ? "" : " (" + detail + ")") + ", " + state + (idle ? " (idle)" : "")
                            + ", frame " + image.getWidth() + "x" + image.getHeight() + (fastMs > 0 ? " fast" : "") + (light.isEmpty() ? "" : ", " + light)
                            + ", gaps: " + skippedFrames + " camera frames skipped, " + peopleLost + " lost, "
                            + (poseGaps > 0 ? "poses " + round(poseGapSum / poseGaps) + " ms apart (" + Math.round(100f * longGaps / poseGaps)
                               + "% over 40), " : "")
                            + engine.takeDips() + " dips, " + engine.takeGhosts() + " ghosts, worst "
                            + round(worstMs) + " ms, frame age " + round(frameAgeMs) + " ms (" + frameClock + " clock)");
                    lastSkipped = skippedFrames;
                    lastLost = peopleLost;
                    if (shortestGapMs > 0) frameIntervalMs = shortestGapMs;
                    shortestGapMs = 0;
                    skippedFrames = peopleLost = poseGaps = longGaps = 0;
                    poseGapSum = 0;
                    worstMs = 0;
                }
            }
            boolean runAi = !idle || now - lastAiAt >= IDLE_INTERVAL_MS;
            int rotation = image.getImageInfo().getRotationDegrees();
            // the camera's buffers as they are (its YUV planes since 2026-12-03, else CameraX's RGBA), when nothing needs
            // them turned or as a Bitmap
            boolean readable = buffers.set(image) && FrameShare.available();
            if (readable && buffers.yuv) checkConversion(image);
            boolean direct = rotation == 0 && readable;
            boolean needBitmap = snapshotRequested || (!direct && (videoOn || runAi)) || (runAi && !engine.usesNpu());
            Bitmap frame = null;
            if (needBitmap) {
                frame = toBitmap(image, readable);
                if (rotation != 0) {
                    Matrix m = new Matrix();
                    m.postRotate(rotation);
                    frame = Bitmap.createBitmap(frame, 0, 0, frame.getWidth(), frame.getHeight(), m, true);
                }
            }
            if (snapshotRequested) {
                snapshotRequested = false;
                java.io.File file = new java.io.File(activity.getExternalFilesDir(null), "camera-snapshot.jpg");
                try (java.io.FileOutputStream out = new java.io.FileOutputStream(file)) {
                    frame.compress(Bitmap.CompressFormat.JPEG, 85, out);
                    Log.i(TAG, "Camera snapshot saved: " + file);
                }
            }
            long captureWall = captureWallTime(image);
            if (videoOn) {
                if (direct) FrameShare.offer(buffers, video.width(), captureWall, ++videoFrame);
                else video.offer(frame, captureWall, videoFrame++);  // copies the frame; encoded on its own thread
            }
            if (!runAi) {
                // idle: the frames just before the next look, for the detector's running average
                if (direct && engine.usesNpu() && now - lastAiAt >= IDLE_INTERVAL_MS - IDLE_WATCH_MS)
                    engine.watch(buffers, image.getImageInfo().getTimestamp());
                return;
            }
            lastAiAt = now;
            long captureNs = image.getImageInfo().getTimestamp();   // the sensor's monotonic clock
            // blocking: the camera keeps only the newest frame meanwhile
            boolean ok;
            int width, height;
            if (frame == null) {
                width = image.getWidth();
                height = image.getHeight();
                // someone followed on the NPU: the crop here, the rest on the NPU's thread, which sends the pose itself
                final int w = width, h = height;
                if (engine.submit(buffers, captureNs,
                        (result, ms) -> onPipelinedResult(result, ms, captureNs, idle, now, captureWall, w, h))) return;
                ok = engine.detect(buffers, inference, captureNs, pose);
            } else {
                width = frame.getWidth();
                height = frame.getHeight();
                ok = engine.detect(frame, inference, captureNs, pose);
            }
            if (ok) {
                countGaps(captureNs, idle, pose.found, pose.coasting, inference[0]);
                if (pose.found) lastPersonAt = now;
                onPoseResult(pose, captureWall, width, height, inference[0]);
            }
        } catch (Throwable e) {
            Log.e(TAG, "Frame failed", e);
        } finally {
            image.close();
        }
        // idle with no picture wanted: wait for the next look (CameraX keeps only the newest frame meanwhile); on the
        // NPU, up to the frames the detector's running average wants before it
        if (idle && !videoOn) {
            long wait = lastAiAt + IDLE_INTERVAL_MS - (engine.usesNpu() ? IDLE_WATCH_MS : 0) - SystemClock.elapsedRealtime();
            if (wait > 0) SystemClock.sleep(Math.min(wait, IDLE_INTERVAL_MS));
        }
    }

    /**
     * Copies the RGBA frame into one reused Bitmap instead of a new 1.2 MB one per frame (ImageProxy.toBitmap), so the
     * box's garbage collector has ~36 MB/s less to clean up. Safe because detection is synchronous: the Bitmap is free
     * again before the next frame. Rows with padding fall back to CameraX's own copy.
     */
    private Bitmap toBitmap(ImageProxy image, boolean readable) {
        int width = image.getWidth(), height = image.getHeight();
        if (buffers.yuv) {   // YUV: the native rows (CameraX's colours), or CameraX itself for a layout they don't read
            if (!readable) return image.toBitmap();
            Bitmap b = reusedFrame(width, height);
            return FrameShare.toBitmap(buffers, b) ? b : image.toBitmap();
        }
        ImageProxy.PlaneProxy plane = image.getPlanes()[0];
        if (plane.getPixelStride() != 4 || plane.getRowStride() != width * 4) return image.toBitmap();
        Bitmap b = reusedFrame(width, height);
        ByteBuffer pixels = plane.getBuffer();
        pixels.rewind();
        b.copyPixelsFromBuffer(pixels);
        return b;
    }

    private Bitmap reusedFrame(int width, int height) {
        if (reusedFrame == null || reusedFrame.getWidth() != width || reusedFrame.getHeight() != height)
            reusedFrame = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888);
        return reusedFrame;
    }

    /**
     * Each time the camera's YUV layout (size, strides) starts: this frame as the native rows convert it against
     * CameraX's own conversion of it (ImageProxy.toBitmap: libyuv, what its RGBA frames get), byte for byte, in the log.
     * Should they ever differ, the camera goes back to CameraX's RGBA frames: the pose AI must see what it saw before.
     */
    private void checkConversion(ImageProxy image) {
        long key = ((long) buffers.width << 48) ^ ((long) buffers.height << 32) ^ ((long) buffers.yStride << 16)
                ^ ((long) buffers.uvStride << 2) ^ buffers.uvPixelStride;
        if (key == checkedLayout) return;
        checkedLayout = key;
        String layout = FrameShare.layout(buffers);
        long start = SystemClock.elapsedRealtime();
        Bitmap theirs;
        try {
            theirs = image.toBitmap();
        } catch (Throwable e) {
            Log.w(TAG, "YUV frames: " + layout + "; CameraX can't convert them to compare: " + e);
            return;
        }
        long result = FrameShare.check(buffers, theirs);
        theirs.recycle();
        long ms = SystemClock.elapsedRealtime() - start;
        long bytes = 4L * buffers.width * buffers.height;
        if (result < 0) {
            Log.w(TAG, "YUV frames: " + layout + "; couldn't compare them with CameraX's conversion");
        } else if (result == 0) {
            Log.i(TAG, "YUV frames: " + layout + "; converted here = CameraX's own conversion, all " + bytes
                    + " bytes of a frame (checked in " + ms + " ms)");
        } else {
            Log.w(TAG, "YUV frames: " + layout + "; converted here DIFFERS from CameraX's own conversion: "
                    + (result >> 8) + " bytes of " + bytes + ", by up to " + (result & 255) + ": back to RGBA frames");
            conversionDiffers = true;
            activity.runOnUiThread(() -> camera.frames(false));
        }
    }

    /** A pipelined frame's pose (PoseEngine.submit), on the NPU's thread: handled like a synchronous one. */
    private void onPipelinedResult(Pose result, float ms, long captureNs, boolean idle, long frameAt, long captureWall,
                                   int width, int height) {
        countGaps(captureNs, idle, result.found, result.coasting, ms);
        if (result.found) lastPersonAt = frameAt;
        onPoseResult(result, captureWall, width, height, ms);
    }

    /** The stutter diagnostics for one analysed frame (see the fields). Gaps count only between frames analysed while
     *  someone was being followed (not idle: then the AI looks every {@link #IDLE_INTERVAL_MS} on purpose). coasting: the
     *  NPU engine kept following someone through a low pose score: no pose from this frame, but nobody lost. */
    private synchronized void countGaps(long captureNs, boolean idle, boolean found, boolean coasting, float ms) {
        if (!idle && !lastAnalysedIdle && lastAnalysedNs > 0) {
            float gapMs = (captureNs - lastAnalysedNs) / 1e6f;
            if (gapMs > 0 && gapMs < 250) {
                poseGaps++;
                poseGapSum += gapMs;
                if (gapMs > 40f) longGaps++;
                shortestGapMs = shortestGapMs <= 0 ? gapMs : Math.min(shortestGapMs, gapMs);
                float interval = frameIntervalMs > 0 ? frameIntervalMs : shortestGapMs;
                skippedFrames += Math.max(0, Math.round(gapMs / interval) - 1);
            }
            if (lastFound && !found && !coasting) peopleLost++;
            worstMs = Math.max(worstMs, ms);
        }
        lastAnalysedNs = captureNs;
        lastAnalysedIdle = idle;
        if (!coasting) lastFound = found;   // a dip isn't a loss: a later frame without a pose and without a dip is
    }

    /**
     * Converts the frame's sensor timestamp to Unix ms: the game times the samples on this clock (the hand cursors, the
     * figures and the skeleton are drawn between samples by their capture times) and measures capture-to-screen latency.
     * Cameras whose timestamp source is REALTIME stamp frames on the boot clock (SystemClock.elapsedRealtimeNanos); with
     * source UNKNOWN (likely the external camera HAL that runs the TV boxes' USB cameras) Android only promises "roughly
     * uptimeMillis", the monotonic clock (System.nanoTime). The two are the same until the device first sleeps; after
     * that only the right one gives an age under a second (the stats line and the log say which one it is).
     * Before 2026-10-31 only the boot clock was tried, and on a miss every frame counted as captured "now", which times
     * the samples by when their analysis started (it moves with the AI's time: uneven motion between samples).
     */
    private long captureWallTime(ImageProxy image) {
        long timestamp = image.getImageInfo().getTimestamp();
        long wall = System.currentTimeMillis();
        long boot = (SystemClock.elapsedRealtimeNanos() - timestamp) / 1_000_000L;
        long monotonic = (System.nanoTime() - timestamp) / 1_000_000L;
        long ageMs;
        String clock;
        if (boot >= 0 && boot < 1000) {
            ageMs = boot;
            clock = "boot";
        } else if (monotonic >= 0 && monotonic < 1000) {
            ageMs = monotonic;
            clock = "monotonic";
        } else {
            ageMs = 0;
            clock = "unknown";  // neither: count the frame as captured now
        }
        if (!clock.equals(frameClock)) {
            Log.i(TAG, "Camera frames are stamped on the " + clock + " clock (frame age " + ageMs + " ms)");
            frameClock = clock;
        }
        frameAgeMs = smooth(frameAgeMs, ageMs);
        return wall - ageMs;
    }

    private void onPoseResult(Pose result, long captureWallMs, int width, int height, float inf) {
        long now = SystemClock.elapsedRealtime();
        if (lastResultAt > 0) fps = smooth(fps, 1000f / Math.max(1, now - lastResultAt));
        lastResultAt = now;
        inferenceMs = smooth(inferenceMs, inf);
        if (writer != null)
            writer.send(result, engine.source(), engine.model(), captureWallMs, width, height, fps, inferenceMs, cameraFps);
    }

    private void fail(String message) {
        Log.e(TAG, message);
        error = message;
        state = message.startsWith("no-camera") ? "no-camera" : "error";
    }

    private static float smooth(float current, float sample) {
        return current <= 0 ? sample : 0.9f * current + 0.1f * sample;
    }

    private static String round(float v) {
        return String.valueOf(Math.round(v * 10f) / 10f);
    }
}
