// ChemLabSim: asks Google Play whether a newer version of the app is published, and installs it with
// Google Play's own update screen (Play In-App Updates; the library is added by AndroidBuild.cs).
// Google Play answers only for an app that was installed from it. Used by AppUpdateService.cs.
package com.chemlabsim.app;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.net.Uri;
import android.util.Log;
import com.google.android.play.core.appupdate.AppUpdateInfo;
import com.google.android.play.core.appupdate.AppUpdateManager;
import com.google.android.play.core.appupdate.AppUpdateManagerFactory;
import com.google.android.play.core.appupdate.AppUpdateOptions;
import com.google.android.play.core.install.model.ActivityResult;
import com.google.android.play.core.install.model.AppUpdateType;
import com.google.android.play.core.install.model.UpdateAvailability;
import com.unity3d.player.UnityPlayer;

public final class AppUpdate {
    private static final String TAG = "ChemLabUpdate";
    private static AppUpdateManager manager;

    private AppUpdate() {}

    private static AppUpdateManager manager(Activity activity) {
        if (manager == null) manager = AppUpdateManagerFactory.create(activity.getApplicationContext());
        return manager;
    }

    /** Sends the new version code to receiver.OnUpdateAvailable; sends nothing when there is no update. */
    public static void check(final Activity activity, final String receiver) {
        manager(activity).getAppUpdateInfo()
            .addOnSuccessListener(info -> {
                Log.i(TAG, "availability " + info.updateAvailability() + ", version " + info.availableVersionCode());
                if (info.updateAvailability() == UpdateAvailability.UPDATE_AVAILABLE)
                    UnityPlayer.UnitySendMessage(receiver, "OnUpdateAvailable", String.valueOf(info.availableVersionCode()));
                else
                    continueStarted(activity, info);
            })
            .addOnFailureListener(e -> Log.i(TAG, "no answer from Google Play: " + e.getMessage()));
    }

    /** The app came back to the front: an update the user has already started goes on. */
    public static void resume(final Activity activity) {
        manager(activity).getAppUpdateInfo().addOnSuccessListener(info -> continueStarted(activity, info));
    }

    private static void continueStarted(Activity activity, AppUpdateInfo info) {
        if (info.updateAvailability() == UpdateAvailability.DEVELOPER_TRIGGERED_UPDATE_IN_PROGRESS) install(activity, info);
    }

    /** The user pressed "Update". Falls back to the app's page in the Play Store. */
    public static void start(final Activity activity) {
        manager(activity).getAppUpdateInfo()   // an AppUpdateInfo can start only one update, so ask again
            .addOnSuccessListener(info -> {
                if (info.isUpdateTypeAllowed(AppUpdateType.IMMEDIATE)) install(activity, info);
                else openStore(activity);
            })
            .addOnFailureListener(e -> openStore(activity));
    }

    private static void install(final Activity activity, AppUpdateInfo info) {
        manager(activity).startUpdateFlow(info, activity, AppUpdateOptions.defaultOptions(AppUpdateType.IMMEDIATE))
            .addOnSuccessListener(result -> {
                Log.i(TAG, "update screen closed: " + result);
                if (result == ActivityResult.RESULT_IN_APP_UPDATE_FAILED) openStore(activity);
            })
            .addOnFailureListener(e -> openStore(activity));
    }

    private static void openStore(Activity activity) {
        String page = "details?id=" + activity.getPackageName();
        try {
            activity.startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse("market://" + page)));
        } catch (ActivityNotFoundException noStore) {
            try {
                activity.startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse("https://play.google.com/store/apps/" + page)));
            } catch (ActivityNotFoundException noBrowser) {
                Log.i(TAG, "neither the Play Store nor a browser is there");
            }
        }
    }
}
