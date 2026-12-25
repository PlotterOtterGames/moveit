package al.moveit.motion;

import android.os.Build;
import android.util.Log;

import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

/**
 * When Android collects the games' finished frames for the TV. Its compositor (SurfaceFlinger) wakes once a refresh, takes
 * what is ready and needs 3-5 ms to hand it on, for the refresh after. The X98K Pro's firmware wakes it 1 ms after a refresh:
 * the frame it took then lay there for the ~11 ms to the next one, and one finished just after it waited a whole refresh
 * more. Woken 9.5 ms after the refresh (its work over by ~14 of the 16.7) every frame of every game is on the HDMI ~7 ms
 * sooner (26 -> 19-20 ms after the game handed it over, 2026-12-22; docs/hardware.md "What was still laggy").
 * <p>
 * Android 11's compositor has a call for it (1019, for its own developers), open to root only: the box's {@code su} again,
 * like {@link BoxPower}. Nothing is stored: a restart of the box, or of its compositor, brings the firmware's own time back.
 * Other Android versions are left alone (the call means something else there or is gone), a box without root too.
 */
public final class BoxDisplay {
    private static final String TAG = "MoveItMotion";
    private static final int SET_PHASE = 1019;
    private static final ExecutorService worker = Executors.newSingleThreadExecutor(r -> {
        Thread t = new Thread(r, "box-display");
        t.setDaemon(true);
        return t;
    });
    private static boolean unavailable;
    private static int said = -1;

    private BoxDisplay() { }

    /**
     * Android collects frames this long after each refresh (ns, 0-13 ms). Asked again on every scene: the compositor forgets
     * it when the TV is plugged in anew. Runs on its own thread (a su takes 50-100 ms).
     */
    public static synchronized void collectAfter(final int ns) {
        if (unavailable || Build.VERSION.SDK_INT != Build.VERSION_CODES.R || ns < 0 || ns > 13_000_000) return;
        worker.execute(() -> {
            try {
                Process p = new ProcessBuilder("su", "0", "service", "call", "SurfaceFlinger", Integer.toString(SET_PHASE), "i32",
                        Integer.toString(ns)).redirectErrorStream(true).start();
                StringBuilder out = new StringBuilder();
                try (java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(p.getInputStream()))) {
                    String line;
                    while ((line = in.readLine()) != null) out.append(line.trim()).append(' ');
                }
                if (!p.waitFor(3, TimeUnit.SECONDS)) p.destroy();
                if (p.exitValue() != 0) fail(out.toString().trim());
                else if (said != ns) Log.i(TAG, "Frames collected " + ns / 1e6f + " ms after each refresh");
                said = ns;
            } catch (Exception e) {
                fail(e.getClass().getSimpleName() + ": " + e.getMessage());
            }
        });
    }

    private static synchronized void fail(String why) {
        if (!unavailable) Log.i(TAG, "Frames are collected when the box likes (no root): " + why);
        unavailable = true;
    }
}
