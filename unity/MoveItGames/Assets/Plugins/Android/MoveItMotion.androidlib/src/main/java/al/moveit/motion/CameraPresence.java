package al.moveit.motion;

import java.util.Collection;
import java.util.Collections;
import java.util.HashSet;
import java.util.Set;

/**
 * Whether the camera has to be opened (again) or has been pulled out, from the list of cameras Android has now, asked every
 * second or so. Until 2026-12-25 the camera was looked for once, as the app started: one plugged in later was never found,
 * and one pulled out and plugged in again was gone until the box was switched off and on.
 * <p>
 * A camera is tried when the list has one it didn't have at the last try. One that is there but didn't open is tried again
 * after 5, 10, 20, then every 30 seconds (opening is slow on a box that claims cameras it hasn't got: ~6 s). A camera
 * counts as pulled out once it has been missing for {@link #GONE_MS}: the box's camera service vanishes for a moment when it
 * is started again ({@link CameraModes}). No Android in here: tools/motion-java-tests runs it on the PC.
 */
final class CameraPresence {
    enum Do { NOTHING, OPEN, CLOSE }

    static final long GONE_MS = 2500, FIRST_RETRY_MS = 5000, LONGEST_RETRY_MS = 30000;

    private Set<String> tried = Collections.emptySet();   // what was there at the last try
    private String open;                                  // the camera in use, null = none
    private boolean opening;
    private long missingSince = -1, retryAt = -1, retry = FIRST_RETRY_MS;

    /** A try begins (the first one too, as the app starts). */
    synchronized void opening(Collection<String> there) {
        opening = true;
        tried = new HashSet<>(there);
    }

    synchronized void opened(String id) {
        opening = false;
        open = id == null ? "" : id;
        missingSince = retryAt = -1;
        retry = FIRST_RETRY_MS;
    }

    synchronized void failed(long now) {
        opening = false;
        open = null;
        retryAt = now + retry;
        retry = Math.min(LONGEST_RETRY_MS, retry * 2);
    }

    synchronized boolean isOpen() {
        return open != null;
    }

    /** What to do now that these cameras are there. */
    synchronized Do look(Collection<String> there, long now) {
        if (opening) return Do.NOTHING;
        if (open != null) {
            if (open.isEmpty() ? !there.isEmpty() : there.contains(open)) {   // (empty: it wouldn't say its name)
                missingSince = -1;
                return Do.NOTHING;
            }
            if (missingSince < 0) missingSince = now;
            if (now - missingSince < GONE_MS) return Do.NOTHING;
            open = null;
            missingSince = retryAt = -1;
            retry = FIRST_RETRY_MS;
            tried = new HashSet<>(there);   // the others were there all the time and weren't chosen
            return Do.CLOSE;
        }
        if (there.isEmpty()) {
            tried = Collections.emptySet();
            retry = FIRST_RETRY_MS;
            return Do.NOTHING;
        }
        boolean another = !tried.containsAll(there);
        if (!another) tried.retainAll(there);   // one that went and comes back is another one
        return another || retryAt >= 0 && now >= retryAt ? Do.OPEN : Do.NOTHING;
    }
}
