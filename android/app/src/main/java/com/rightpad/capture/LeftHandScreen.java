package com.rightpad.capture;

import android.app.Activity;
import android.graphics.Insets;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.WindowInsets;
import android.widget.FrameLayout;
import java.net.InetSocketAddress;
import java.util.Objects;

final class LeftHandScreen {
    private final LeftHandSender sender = new LeftHandSender();
    private final ReceiverDiscoveryClient discovery;
    private final FaceButton surface;
    private final LeftExitButton exit;
    private final Activity activity;
    private final Runnable switchToRight;
    private final Runnable removeBack;
    private InetSocketAddress target;
    private String receiverId;
    private int pointer = -1;

    LeftHandScreen(Activity activity, Runnable switchToRight) {
        this.activity = activity;
        this.switchToRight = switchToRight;
        surface = new FaceButton(activity);
        surface.setConnected(false);
        exit = new LeftExitButton(activity, surface.batteryPower, activity::finishAndRemoveTask);
        FrameLayout root = new FrameLayout(activity);
        root.setMotionEventSplittingEnabled(false);
        root.addView(surface);
        float density = activity.getResources().getDisplayMetrics().density;
        int size = Math.round(38 * density);
        FrameLayout.LayoutParams place = new FrameLayout.LayoutParams(size, size, Gravity.TOP | Gravity.RIGHT);
        place.rightMargin = Math.round(17 * density);
        place.topMargin = Math.round(25.5f * density);
        root.addView(exit, place);
        root.setOnApplyWindowInsetsListener((v, insets) -> {
            Insets safe = insets.getInsets(WindowInsets.Type.displayCutout());
            int right = safe.right + Math.round(17 * density);
            int top = Math.max(Math.round(25.5f * density), safe.top + Math.round(4 * density));
            if (place.rightMargin != right || place.topMargin != top) {
                place.rightMargin = right;
                place.topMargin = top;
                exit.setLayoutParams(place);
            }
            return insets;
        });
        exit.addOnLayoutChangeListener((v, l, t, r, b, oldL, oldT, oldR, oldB) -> {
            if (l != oldL || t != oldT || r != oldR || b != oldB) exit.cancelGesture();
            surface.positionBattery(l, (t + b) / 2f);
        });
        activity.setContentView(root);
        removeBack = android.os.Build.VERSION.SDK_INT >= 33
                ? BackRegistration.register(activity, this::showMenu) : null;
        discovery = new ReceiverDiscoveryClient(activity, this::setReceiver, surface::setBindingLabel);
    }

    void showMenu() {
        exit.cancelGesture();
        pointer = -1;
        sender.resetContactRoute();
        String[] actions = switchToRight == null ? new String[] {"继续使用左手", "退出"}
                : new String[] {"继续使用左手", "切换为右手", "退出"};
        new android.app.AlertDialog.Builder(activity).setTitle("左手")
                .setItems(actions, (dialog, which) -> {
                    if (which == actions.length - 1) activity.finishAndRemoveTask();
                    else if (which == 1) switchToRight.run();
                }).show();
    }

    private final class FaceButton extends LeftBeaconButton {
        FaceButton(Activity activity) { super(activity); }
        @Override public boolean onTouchEvent(MotionEvent event) {
            switch (event.getActionMasked()) {
                case MotionEvent.ACTION_DOWN -> {
                    if (target != null && event.getPointerCount() == 1) {
                        pointer = event.getPointerId(0);
                        sender.touch(true);
                    }
                }
                case MotionEvent.ACTION_MOVE -> {
                    if (event.findPointerIndex(pointer) < 0 || event.getPointerCount() != 1) release();
                }
                case MotionEvent.ACTION_UP -> {
                    if (pointer != -1 && pointer == event.getPointerId(0)) performClick();
                    else release();
                }
                case MotionEvent.ACTION_CANCEL,
                        MotionEvent.ACTION_POINTER_DOWN, MotionEvent.ACTION_POINTER_UP -> release();
            }
            return true;
        }

        @Override public boolean performClick() {
            // Accessibility can request a click directly, without a preceding touch DOWN.
            if (pointer == -1 && target != null) sender.touch(true);
            pointer = -1;
            sender.touch(false);
            super.performClick();
            return true;
        }
    }

    private void release() {
        pointer = -1;
        sender.cancelContact();
    }

    private void setReceiver(InetSocketAddress next, String id) {
        if (Objects.equals(target, next) && Objects.equals(receiverId, id)) return;
        pointer = -1;
        // An unchanged endpoint can now belong to a different receiver.
        if (next != null && next.equals(target)) sender.resetContactRoute();
        else sender.setTarget(next);
        target = next;
        receiverId = id;
        surface.setConnected(next != null);
    }

    void resume() { discovery.setForeground(true); }
    void setBatteryLevel(int level, int scale) {
        surface.setBatteryLevel(level, scale);
        discovery.setBattery(level, scale);
    }
    void pause() {
        exit.cancelGesture();
        discovery.setForeground(false);
        setReceiver(null, null);
    }
    void close() {
        if (removeBack != null) removeBack.run();
        discovery.close();
        sender.close();
    }
}
