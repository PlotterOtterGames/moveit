package al.moveit.motion;

import android.os.SystemClock;
import android.util.Log;

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.util.concurrent.TimeUnit;

/**
 * The USB camera's fast modes, let through Android's external camera HAL (2026-12-21, docs/hardware.md "The delay from a
 * hand to the TV"). The box's camera does 640 x 480 at up to 120 frames a second, but the HAL drops every rate above the
 * bound its settings file gives that size (/vendor/etc/external_camera_config.xml: 60 for 640 x 480, and the camera lists
 * nothing between 30 and 120 there), so apps only saw 1024 x 768 at 30: a picture then trickles in over USB for ~38 ms
 * before anybody can look at it, exposed for up to 33.
 * <p>
 * The file sits on a read-only partition: a copy with the bound raised is laid over it (a bind mount) and the camera's HAL
 * started again, so it reads it. <b>Nothing is written to the box's own partitions, and a restart of the box undoes it</b>;
 * Tundu lays it there again when it starts. It needs root like the heat policy ({@link BoxPower}): a box without a usable
 * {@code su}, or without that file, keeps the modes it offers and the camera runs as before.
 */
final class CameraModes {
    private static final String TAG = "MoveItMotion";
    private static final String CONFIG = "/vendor/etc/external_camera_config.xml", COPY = "/data/local/tmp/tundu_extcam.xml";
    private static final String BOUND = "121.0";
    private static boolean tried;

    private CameraModes() { }

    /**
     * Raises the bound if it isn't yet (once per process; ~0.1 s when it's there already, ~3 s the first time after the box
     * started: the HAL's restart). Blocking: call before the camera is opened, off the main thread.
     */
    static synchronized void unlock() {
        if (tried) return;
        tried = true;
        // in init's own mount namespace (nsenter): an app's mounts are its own, the HAL wouldn't see them
        String line = "width=\"640\" height=\"480\" fpsBound=\"";
        String script = "[ -f " + CONFIG + " ] || { echo none; exit 0; }; "
                + "grep -q '" + line + BOUND + "' " + CONFIG + " && { echo there; exit 0; }; "
                + "sed 's/\\(" + line + "\\)60\\.0/\\1" + BOUND + "/' " + CONFIG + " > " + COPY + " && "
                + "grep -q '" + BOUND + "' " + COPY + " || { echo no such line; exit 0; }; "
                + "chmod 644 " + COPY + "; chcon u:object_r:vendor_configs_file:s0 " + COPY + "; "
                + "mount -o bind " + COPY + " " + CONFIG + " || { echo mount refused; exit 0; }; "
                + "S=$(getprop | grep -oE 'init.svc.[a-z.0-9-]*camera-provider[a-z.0-9-]*ext' | head -1 | sed 's/init.svc.//'); "
                + "[ -n \"$S\" ] && setprop ctl.restart \"$S\"; echo raised $S";
        String said = run(script);
        if (said == null) {
            Log.i(TAG, "Camera modes: as the box offers them (no root)");
            return;
        }
        Log.i(TAG, "Camera modes: 640 x 480's bound " + said);
        if (!said.startsWith("raised")) return;
        // the HAL comes back and tells Android about its camera again
        for (int i = 0; i < 12; i++) {
            SystemClock.sleep(400);
            String n = run("dumpsys media.camera | grep -c 8326");   // (its shortest frame: 8.326 ms)
            if (n != null && !n.startsWith("0")) break;
        }
        SystemClock.sleep(300);
    }

    /** The camera's HAL started again: it waits for ever for a picture when the camera has stopped sending them. */
    static void restartHal() {
        run("S=$(getprop | grep -oE 'init.svc.[a-z.0-9-]*camera-provider[a-z.0-9-]*ext' | head -1 | sed 's/init.svc.//'); "
                + "[ -n \"$S\" ] && setprop ctl.restart \"$S\"");
        SystemClock.sleep(3000);
    }

    private static String run(String script) {
        Process p = null;
        try {
            p = new ProcessBuilder("su", "0", "nsenter", "-t", "1", "-m", "--", "sh", "-c", script).redirectErrorStream(true).start();
            StringBuilder out = new StringBuilder();
            try (BufferedReader in = new BufferedReader(new InputStreamReader(p.getInputStream()))) {
                String line;
                while ((line = in.readLine()) != null) out.append(line.trim()).append(' ');
            }
            if (!p.waitFor(6, TimeUnit.SECONDS)) return null;
            return out.toString().trim();
        } catch (Exception e) {
            return null;
        } finally {
            if (p != null) p.destroy();
        }
    }
}
