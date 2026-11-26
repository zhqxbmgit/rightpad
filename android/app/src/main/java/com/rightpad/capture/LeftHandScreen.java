package com.rightpad.capture;

import android.app.Activity;
import android.view.Gravity;
import android.view.MotionEvent;
import android.widget.Button;
import java.net.InetSocketAddress;
import java.util.Objects;

final class LeftHandScreen {
    private final LeftHandSender sender = new LeftHandSender();
    private final ReceiverDiscoveryClient discovery;
    private final FaceButton surface;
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
        surface.setGravity(Gravity.CENTER);
        surface.setTextSize(24);
        updateLabel();
        activity.setContentView(surface);
        removeBack = android.os.Build.VERSION.SDK_INT >= 33
                ? BackRegistration.register(activity, this::showMenu) : null;
        discovery = new ReceiverDiscoveryClient(activity, this::setReceiver);
    }

    void showMenu() {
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

    private void updateLabel() {
        int state = target == null ? R.string.left_waiting : R.string.left_button;
        int back = switchToRight == null ? R.string.left_back_exit : R.string.left_back_role;
        surface.setText(activity.getString(R.string.left_surface, activity.getString(state), activity.getString(back)));
    }

    private final class FaceButton extends Button {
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
        pointer = -1; // setTarget retires the old route, including locked MOVE.
        sender.setTarget(null);
        target = next;
        receiverId = id;
        sender.setTarget(next);
        updateLabel();
    }

    void resume() { discovery.setForeground(true); }
    void pause() {
        discovery.setForeground(false);
        setReceiver(null, null);
    }
    void close() {
        if (removeBack != null) removeBack.run();
        discovery.close();
        sender.close();
    }
}
