package al.moveit.motion;

import android.app.Activity;
import android.app.Application;
import android.content.ContentProvider;
import android.content.ContentValues;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.os.Process;
import android.util.Log;

import java.lang.ref.WeakReference;

/**
 * Unity runs once in a process: a second one crashes over and over and the box stands on the start picture for good. Android
 * makes a second copy of the app's screen all the same: started as an ordinary app (a shortcut, adb's am start) it lives
 * among the apps, and the remote's Home then opens it anew as the home screen. So the moment that second screen appears,
 * before its engine starts, the first one is taken away and the process ends; Android starts the home screen again by itself,
 * in a fresh one, and from then on Home finds that one. (A box that starts into Tundu never comes here.)
 *
 * <p>A content provider only because Android makes those before any screen.
 */
public final class OneEngine extends ContentProvider implements Application.ActivityLifecycleCallbacks {
    private static final String TAG = "MoveItMotion", GAME = "com.unity3d.player.UnityPlayerActivity";
    private WeakReference<Activity> first = new WeakReference<>(null);

    @Override
    public boolean onCreate() {
        if (getContext() != null && getContext().getApplicationContext() instanceof Application)
            ((Application) getContext().getApplicationContext()).registerActivityLifecycleCallbacks(this);
        return true;
    }

    /** Called from inside the screen's own onCreate, before Unity's part of it. */
    @Override
    public void onActivityCreated(Activity screen, Bundle state) {
        if (!screen.getClass().getName().equals(GAME)) return;
        Activity before = first.get();
        first = new WeakReference<>(screen);
        if (before == null || before == screen || before.isDestroyed()) return;
        Log.w(TAG, "A second Tundu screen (it was started as an ordinary app before): starting again as the home screen");
        before.finishAndRemoveTask();
        Process.killProcess(Process.myPid());
        System.exit(0);
    }

    @Override public void onActivityStarted(Activity a) { }
    @Override public void onActivityResumed(Activity a) { }
    @Override public void onActivityPaused(Activity a) { }
    @Override public void onActivityStopped(Activity a) { }
    @Override public void onActivitySaveInstanceState(Activity a, Bundle state) { }
    @Override public void onActivityDestroyed(Activity a) { }

    // (nothing to provide)
    @Override public Cursor query(Uri uri, String[] what, String where, String[] with, String order) { return null; }
    @Override public String getType(Uri uri) { return null; }
    @Override public Uri insert(Uri uri, ContentValues values) { return null; }
    @Override public int delete(Uri uri, String where, String[] with) { return 0; }
    @Override public int update(Uri uri, ContentValues values, String where, String[] with) { return 0; }
}
