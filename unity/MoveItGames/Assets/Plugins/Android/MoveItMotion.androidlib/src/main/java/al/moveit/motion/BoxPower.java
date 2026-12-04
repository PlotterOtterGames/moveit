package al.moveit.motion;

import android.util.Log;

import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

/**
 * The box's power policy while a game runs: the CPU's top clock and the kernel power allocator's weights for the CPU
 * and the GPU (docs/hardware.md "Where the box's power goes", docs/box-os.md item 20). On a hot RK3566 the allocator
 * shares one power budget between the CPU and the GPU in proportion to what each asks for, and the CPU's governor asks
 * for its top clock on any burst, so the GPU was left at 200-300 MHz.
 * <p>
 * It needs root, so it works on the development box only (its {@code su}); a family's box gets the same settings from
 * its firmware, which has no root (item 15). Without a usable {@code su} it does nothing and says so once.
 */
public final class BoxPower {
    private static final String TAG = "MoveItMotion";
    private static final String CPU_MAX = "/sys/devices/system/cpu/cpufreq/policy0/scaling_max_freq";
    private static final String GPU_WEIGHT = "/sys/class/thermal/thermal_zone0/cdev0_weight";  // thermal-devfreq-0: the GPU
    private static final String CPU_WEIGHT = "/sys/class/thermal/thermal_zone0/cdev1_weight";  // thermal-cpufreq-0
    private static final ExecutorService worker = Executors.newSingleThreadExecutor(r -> {
        Thread t = new Thread(r, "box-power");
        t.setDaemon(true);
        return t;
    });
    private static String applied = "";
    private static boolean unavailable;

    private BoxPower() { }

    /**
     * Sets the policy (only when it changes): the CPU's top clock in kHz (0 = the box's own top), the allocator's weights
     * (1024 = the box's default). Runs on its own thread: a {@code su} takes ~50-100 ms.
     */
    public static synchronized void apply(final int cpuMaxKhz, final int cpuWeight, final int gpuWeight) {
        final String key = cpuMaxKhz + "/" + cpuWeight + "/" + gpuWeight;
        if (unavailable || key.equals(applied)) return;
        applied = key;
        worker.execute(() -> {
            String top = cpuMaxKhz > 0 ? Integer.toString(cpuMaxKhz)
                : "$(cat /sys/devices/system/cpu/cpufreq/policy0/cpuinfo_max_freq)";
            String script = "echo " + top + " > " + CPU_MAX + "; echo " + cpuWeight + " > " + CPU_WEIGHT
                + "; echo " + gpuWeight + " > " + GPU_WEIGHT + "; cat " + CPU_MAX + " " + CPU_WEIGHT + " " + GPU_WEIGHT;
            try {
                Process p = new ProcessBuilder("su", "0", "sh", "-c", script).redirectErrorStream(true).start();
                StringBuilder out = new StringBuilder();
                try (java.io.BufferedReader in = new java.io.BufferedReader(
                        new java.io.InputStreamReader(p.getInputStream()))) {
                    String line;
                    while ((line = in.readLine()) != null) out.append(line.trim()).append(' ');
                }
                if (!p.waitFor(3, TimeUnit.SECONDS)) p.destroy();
                if (p.exitValue() == 0)
                    Log.i(TAG, "Power policy: CPU top " + out.toString().trim().replace(' ', '/')
                        + " kHz/CPU weight/GPU weight");
                else fail("su refused: " + out.toString().trim());
            } catch (Exception e) {
                fail(e.getClass().getSimpleName() + ": " + e.getMessage());
            }
        });
    }

    private static synchronized void fail(String why) {
        if (!unavailable) Log.i(TAG, "Power policy not set (no root on this box: the firmware's job): " + why);
        unavailable = true;
    }
}
