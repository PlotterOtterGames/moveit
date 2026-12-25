package al.moveit.motion;

import al.moveit.motion.CameraPresence.Do;
import java.util.Arrays;
import java.util.Collections;
import java.util.List;

/** The camera plugged in late, pulled out, back under another name: run by run.sh (no Android, no JUnit). */
public final class CameraPresenceTest {
    static final List<String> NONE = Collections.emptyList();
    static int checks;

    static void is(Object want, Object got, String what) {
        checks++;
        if (!want.equals(got)) throw new AssertionError(what + ": wanted " + want + ", got " + got);
    }

    public static void main(String[] a) {
        // no camera as the box starts, plugged in a minute later
        CameraPresence p = new CameraPresence();
        p.opening(NONE);
        is(Do.NOTHING, p.look(NONE, 0), "while it opens");
        p.failed(1000);
        for (long t = 2000; t < 60000; t += 1000) is(Do.NOTHING, p.look(NONE, t), "nothing there, nothing tried");
        is(Do.OPEN, p.look(Arrays.asList("109"), 60000), "plugged in");
        p.opening(Arrays.asList("109"));
        is(Do.NOTHING, p.look(Arrays.asList("109"), 61000), "not twice at once");
        p.opened("109");
        is(Do.NOTHING, p.look(Arrays.asList("109"), 62000), "in use");
        // the camera service starts again: gone for a moment is not pulled out
        is(Do.NOTHING, p.look(NONE, 63000), "gone for a moment");
        is(Do.NOTHING, p.look(NONE, 65000), "still a moment");
        is(Do.NOTHING, p.look(Arrays.asList("109"), 65400), "there again");
        is(Do.NOTHING, p.look(NONE, 70000), "gone");
        is(Do.CLOSE, p.look(NONE, 72600), "pulled out");
        is(false, p.isOpen(), "closed");
        is(Do.NOTHING, p.look(NONE, 73600), "once");
        is(Do.OPEN, p.look(Arrays.asList("110"), 80000), "back in another socket");
        p.opening(Arrays.asList("110"));
        p.opened("110");
        is(Do.NOTHING, p.look(Arrays.asList("110"), 81000), "in use again");
        // pulled out and in again under its own name before anybody looked long enough
        is(Do.NOTHING, p.look(NONE, 82000), "out");
        is(Do.NOTHING, p.look(Arrays.asList("110"), 83000), "in");

        // it is there but doesn't open: 5, 10, 20, 30, 30 s
        p = new CameraPresence();
        p.opening(Arrays.asList("0"));
        p.failed(0);
        long now = 0;
        for (long wait : new long[]{5000, 10000, 20000, 30000, 30000}) {
            is(Do.NOTHING, p.look(Arrays.asList("0"), now + wait - 1), "not before " + wait);
            is(Do.OPEN, p.look(Arrays.asList("0"), now + wait), "after " + wait);
            now += wait;
            p.opening(Arrays.asList("0"));
            p.failed(now);
        }
        // the box's own camera that isn't one, and the USB camera pulled out beside it: not opened in its stead
        p = new CameraPresence();
        p.opening(Arrays.asList("0", "109"));
        p.opened("109");
        is(Do.NOTHING, p.look(Arrays.asList("0"), 1000), "out");
        is(Do.CLOSE, p.look(Arrays.asList("0"), 4000), "pulled out");
        is(Do.NOTHING, p.look(Arrays.asList("0"), 60000), "the other one was there all the time");
        is(Do.OPEN, p.look(Arrays.asList("0", "109"), 61000), "plugged in again");
        System.out.println("CameraPresence: " + checks + " checks, all right");
    }
}
