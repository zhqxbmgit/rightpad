package com.rightpad.capture;

import java.net.InetSocketAddress;

public final class ActivityLifecycleTests {
    private static final InetSocketAddress TARGET = new InetSocketAddress("192.0.2.1", 50000);
    private static int failures;

    private static void check(boolean ok, String what) {
        if (!ok) {
            failures++;
            System.out.println("FAIL " + what);
        }
    }

    private static MainActivity start(int api, Boolean left) {
        Build.VERSION.SDK_INT = api;
        MainActivity activity = new MainActivity();
        activity.left = left;
        activity.onCreate(null);
        activity.onResume();
        check(activity.awake, "foreground keeps screen on");
        return activity;
    }

    private static void right() {
        MainActivity activity = start(34, false);
        var discovery = activity.discoveryFake;
        var sender = activity.view.sender;
        var feedback = HapticFeedbackListener.last;
        check(activity.registrations == 1 && activity.batteryQueries == 1, "one battery subscription and initial reading");
        check(discovery.enabled && !sender.enabled, "search before first offer");
        discovery.offer.accept(TARGET, "one");
        long first = sender.run;
        int updates = feedback.updates;
        discovery.offer.accept(TARGET, "one");
        check(feedback.updates == updates && sender.run == first, "duplicate offer does not reconfigure feedback");
        activity.onPause();
        check(!activity.awake && activity.registrations == 0, "right pause releases screen and battery");
        check(!discovery.enabled && !sender.enabled && !feedback.active && activity.view.address == null, "right pause");
        discovery.offer.accept(TARGET, "stale");
        check(sender.run == first && !sender.enabled, "paused discovery callback ignored");
        activity.onResume();
        discovery.offer.accept(TARGET, "one");
        check(sender.enabled && sender.run == first && feedback.active, "same receiver reuses route after confirmation");
        activity.onPause();
        activity.onResume();
        // Cancellation timed out in the background. The sender posts a route rotation to the UI.
        sender.run++;
        sender.resync.run();
        check(!sender.enabled && !feedback.active && !activity.view.healthyRoute && activity.view.address == null,
                "late resync must wait for fresh offer");
        discovery.offer.accept(TARGET, "one");
        check(sender.enabled && feedback.active && feedback.run == first + 1 && activity.view.healthyRoute,
                "confirmation activates rotated run");
        sender.run++;
        sender.resync.run();
        check(feedback.run == sender.run && feedback.active, "confirmed resync refreshes feedback");
        discovery.offer.accept(TARGET, "two");
        check(sender.run == first + 3 && feedback.run == sender.run, "new identity on same IP rotates route");
        discovery.offer.accept(null, null);
        check(!sender.enabled && !feedback.active && !activity.view.healthyRoute && activity.view.address == null,
                "discovery loss disconnects all paths");
        discovery.offer.accept(TARGET, "two");
        activity.view.exit.run();
        check(activity.finished && !discovery.enabled && !sender.enabled, "power closes before finish");
        activity.onPause();
        activity.onDestroy();
        check(sender.closes == 1 && feedback.closes == 1 && discovery.closes == 1 && activity.registrations == 0,
                "power then destruction closes each resource once");
    }

    private static void roles() {
        var chooser = start(34, null);
        check(chooser.view == null && chooser.leftFake == null && chooser.registrations == 0
                && chooser.discoveryFake == null, "chooser has no input or discovery");
        chooser.onPause();
        chooser.onDestroy();
        check(!chooser.awake, "chooser releases screen");
        for (int api : new int[]{31, 33, 34}) {
            var left = start(api, api == 34);
            check(left.leftFake.active && left.view == null && left.registrations == 1, "left resume " + api);
            check((left.leftFake.switchHand != null) == (api >= 34), "left-only boundary " + api);
            left.onPause();
            check(!left.awake && !left.leftFake.active && left.registrations == 0, "left pause " + api);
            left.onDestroy();
            check(left.leftFake.closed, "left close " + api);
        }
    }

    public static void main(String[] args) {
        right();
        roles();
        var editor = start(34, false);
        editor.view.settings.run();
        AlertDialog.items.accept(null, 0);
        check(editor.backRegistered, "editor registers back");
        editor.onPause();
        editor.onDestroy();
        check(!editor.backRegistered && !editor.view.controls.editing(), "destroy cancels editor and removes back");
        if (failures != 0) throw new AssertionError(failures + " activity lifecycle failures");
        System.out.println("PASS MainActivity roles, pause/resume, discovery, cancellation resync, editor and exit");
    }
}
