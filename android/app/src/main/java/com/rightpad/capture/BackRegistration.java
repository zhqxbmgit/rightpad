package com.rightpad.capture;

import android.app.Activity;
import android.os.Build;

/** Loaded only on API 33+. Callers store a cleanup action, independent of the API 33 type. */
final class BackRegistration {
    static Runnable register(Activity activity, Runnable action) {
        if (Build.VERSION.SDK_INT < 33) throw new IllegalStateException("Requires API 33 back dispatcher");
        var dispatcher = activity.getOnBackInvokedDispatcher();
        android.window.OnBackInvokedCallback callback = action::run;
        dispatcher.registerOnBackInvokedCallback(
                android.window.OnBackInvokedDispatcher.PRIORITY_DEFAULT, callback);
        return () -> dispatcher.unregisterOnBackInvokedCallback(callback);
    }
}
