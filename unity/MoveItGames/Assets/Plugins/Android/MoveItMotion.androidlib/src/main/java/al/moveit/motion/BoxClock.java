package al.moveit.motion;

import android.app.Activity;
import android.app.admin.DevicePolicyManager;
import android.content.ComponentName;
import android.content.Context;
import android.util.Log;

import java.util.TimeZone;
import java.util.concurrent.TimeUnit;

/**
 * The box's time zone. Boxes come set to the maker's own idea of it (the X98K Pro: London, so its clock is an hour behind in
 * Albania). As the device's owner (provision.ps1 -DeviceOwner) Android lets the app set it; else the box's own {@code su}
 * does, like {@link BoxPower}; a box with neither keeps its own.
 */
public final class BoxClock {
    private static final String TAG = "MoveItMotion", ADMIN = "al.moveit.cloud.AdminReceiver";

    private BoxClock() { }

    /** Sets it on a thread of its own (a su takes 50-100 ms). */
    public static void setZone(final Activity activity, final String id) {
        Thread t = new Thread(() -> {
            String was = TimeZone.getDefault().getID();
            if (was.equals(id)) {
                Log.i(TAG, "Time zone: " + id + " already");
                return;
            }
            Log.i(TAG, "Time zone: " + was + " -> " + id + (asOwner(activity, id) || asRoot(id) ? "" : ": not allowed here"));
        }, "box-clock");
        t.setDaemon(true);
        t.start();
    }

    private static boolean asOwner(Context c, String id) {
        try {
            DevicePolicyManager dpm = (DevicePolicyManager) c.getSystemService(Context.DEVICE_POLICY_SERVICE);
            return dpm != null && dpm.isDeviceOwnerApp(c.getPackageName()) && dpm.setTimeZone(new ComponentName(c.getPackageName(), ADMIN), id);
        } catch (Throwable e) {
            Log.i(TAG, "Time zone as the box's owner: " + e);
            return false;
        }
    }

    private static boolean asRoot(String id) {
        // Android 11's alarm service has a shell command for it; the call behind it where that is missing
        return run("su", "0", "cmd", "alarm", "set-timezone", id) || run("su", "0", "service", "call", "alarm", "3", "s16", id);
    }

    private static boolean run(String... command) {
        try {
            Process p = new ProcessBuilder(command).redirectErrorStream(true).start();
            byte[] buffer = new byte[1024];
            while (p.getInputStream().read(buffer) >= 0) { /* (let it finish) */ }
            if (!p.waitFor(3, TimeUnit.SECONDS)) {
                p.destroy();
                return false;
            }
            return p.exitValue() == 0;
        } catch (Exception e) {
            return false;
        }
    }
}
