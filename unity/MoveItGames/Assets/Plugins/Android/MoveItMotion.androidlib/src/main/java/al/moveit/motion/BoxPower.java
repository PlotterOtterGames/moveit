package al.moveit.motion;

import android.util.Log;

import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

/**
 * The box's heat policy (docs/hardware.md "Fixed clocks and the heat they hold", docs/box-os.md item 20): the CPU's and
 * the GPU's top clocks, the kernel power allocator's weights for the CPU and the GPU, its switch-on and target
 * temperatures (thermal_zone0's trip points 0 and 1) and its integral cutoff. With the target at 78 °C the SoC never
 * passes ~78 °C whatever the game and the room; the caps keep the clocks off their costliest steps.
 * <p>
 * It needs root: the X98K Pro's stock firmware lets any app use its {@code su} (the camera's brightness goes the same
 * way, CameraControls), so Tundu sets the policy itself on every start instead of the box maker baking it into a
 * firmware (these settings don't survive a restart). A box without a usable {@code su} keeps its own policy: nothing is
 * set, and it says so once.
 */
public final class BoxPower {
    private static final String TAG = "MoveItMotion";
    private static final String CPU_MAX = "/sys/devices/system/cpu/cpufreq/policy0/scaling_max_freq";
    private static final String GPU_WEIGHT = "/sys/class/thermal/thermal_zone0/cdev0_weight";  // thermal-devfreq-0: the GPU
    private static final String CPU_WEIGHT = "/sys/class/thermal/thermal_zone0/cdev1_weight";  // thermal-cpufreq-0
    private static final String GPU = "/sys/class/devfreq/fde60000.gpu";
    private static final String ZONE = "/sys/class/thermal/thermal_zone0";
    private static final ExecutorService worker = Executors.newSingleThreadExecutor(r -> {
        Thread t = new Thread(r, "box-power");
        t.setDaemon(true);
        return t;
    });
    private static String applied = "";
    private static boolean unavailable;

    private BoxPower() { }

    /**
     * Sets the policy (only when it changes): the CPU's top clock in kHz and the GPU's in MHz (0 = the box's own top),
     * the allocator's weights (1024 = the box's default), its switch-on and target temperatures and its integral cutoff
     * in millidegrees (the box's own: 75000, 85000, 0). Runs on its own thread: a {@code su} takes ~50-100 ms.
     */
    public static synchronized void apply(final int cpuMaxKhz, final int cpuWeight, final int gpuWeight,
                                          final int gpuMaxMhz, final int switchOnMilli, final int targetMilli,
                                          final int integralCutoffMilli) {
        final String key = cpuMaxKhz + "/" + cpuWeight + "/" + gpuWeight + "/" + gpuMaxMhz + "/" + switchOnMilli + "/"
            + targetMilli + "/" + integralCutoffMilli;
        if (unavailable || key.equals(applied)) return;
        applied = key;
        worker.execute(() -> {
            String top = cpuMaxKhz > 0 ? Integer.toString(cpuMaxKhz)
                : "$(cat /sys/devices/system/cpu/cpufreq/policy0/cpuinfo_max_freq)";
            // the GPU's top from its list of clocks (the first is the highest on this kernel), or the one asked for
            String gpuTop = gpuMaxMhz > 0 ? gpuMaxMhz + "000000"
                : "$(tr ' ' '\\n' < " + GPU + "/available_frequencies | sort -n | tail -1)";
            // the target before the switch-on: either way round the switch-on stays under the target
            String script = "echo " + top + " > " + CPU_MAX + "; echo " + gpuTop + " > " + GPU + "/max_freq; echo "
                + cpuWeight + " > " + CPU_WEIGHT + "; echo " + gpuWeight + " > " + GPU_WEIGHT + "; echo " + targetMilli
                + " > " + ZONE + "/trip_point_1_temp; echo " + switchOnMilli + " > " + ZONE + "/trip_point_0_temp; echo "
                + integralCutoffMilli + " > " + ZONE + "/integral_cutoff; cat " + CPU_MAX + " " + GPU + "/max_freq "
                + CPU_WEIGHT + " " + GPU_WEIGHT + " " + ZONE + "/trip_point_0_temp " + ZONE + "/trip_point_1_temp " + ZONE
                + "/integral_cutoff";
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
                    Log.i(TAG, "Power policy: " + out.toString().trim().replace(' ', '/')
                        + " (CPU top kHz/GPU top Hz/CPU weight/GPU weight/switch-on/target/integral cutoff m°C)");
                else fail("su refused: " + out.toString().trim());
            } catch (Exception e) {
                fail(e.getClass().getSimpleName() + ": " + e.getMessage());
            }
        });
    }

    private static synchronized void fail(String why) {
        if (!unavailable) Log.i(TAG, "Power policy not set (no root on this box: its own policy stays): " + why);
        unavailable = true;
    }
}
