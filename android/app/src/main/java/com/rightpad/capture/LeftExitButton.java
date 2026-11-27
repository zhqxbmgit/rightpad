package com.rightpad.capture;

import android.content.Context;
import android.graphics.Canvas;
import android.view.MotionEvent;
import android.widget.Button;

final class LeftExitButton extends Button {
    private final BatteryPowerPainter painter;
    private final PowerGestureTracker gesture = new PowerGestureTracker();
    private final float slop = 8 * getResources().getDisplayMetrics().density;
    private int pointerId = MotionEvent.INVALID_POINTER_ID;

    LeftExitButton(Context context, BatteryPowerPainter painter, Runnable exit) {
        super(context);
        this.painter = painter;
        setBackground(null);
        setStateListAnimator(null);
        setContentDescription(getResources().getString(R.string.left_exit));
        setOnClickListener(v -> exit.run());
    }

    @Override protected void onDraw(Canvas canvas) {
        painter.drawPower(canvas, getWidth() / 2f, getHeight() / 2f, Math.min(getWidth(), getHeight()) / 2f);
    }

    void cancelGesture() {
        pointerId = MotionEvent.INVALID_POINTER_ID;
        gesture.onCancel();
    }

    @Override public boolean onTouchEvent(MotionEvent event) {
        float cx = getWidth() / 2f, cy = getHeight() / 2f, radius = Math.min(cx, cy);
        int action = event.getActionMasked();
        if (action == MotionEvent.ACTION_DOWN) {
            cancelGesture();
            if (event.getPointerCount() != 1 || !gesture.onDown(event.getX(), event.getY(),
                    event.getEventTime(), cx, cy, radius)) return false;
            pointerId = event.getPointerId(0);
            return true;
        }
        if (action == MotionEvent.ACTION_CANCEL || event.getPointerCount() != 1
                || event.getPointerId(0) != pointerId) {
            cancelGesture();
            return true;
        }
        if (action == MotionEvent.ACTION_MOVE || action == MotionEvent.ACTION_UP) {
            for (int i = 0; i < event.getHistorySize(); i++)
                gesture.onMove(event.getHistoricalX(i), event.getHistoricalY(i), slop);
            gesture.onMove(event.getX(), event.getY(), slop);
            if (action == MotionEvent.ACTION_UP) {
                pointerId = MotionEvent.INVALID_POINTER_ID;
                if (gesture.onUp(event.getX(), event.getY(), event.getEventTime(), cx, cy, radius, 300))
                    performClick();
            }
        }
        return true;
    }
}
