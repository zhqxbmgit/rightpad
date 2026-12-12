package com.rightpad.capture;

final class PowerGestureTracker {
    private boolean claimed;
    private boolean cancelled;
    private float downX;
    private float downY;
    private long downTimeMs;

    boolean onDown(float x, float y, long eventTimeMs, float centerX, float centerY,
            float radius) {
        if (!inside(x, y, centerX, centerY, radius)) {
            onCancel();
            return false;
        }
        begin(x, y, eventTimeMs);
        return true;
    }

    // The capture view has already hit-tested the winning tool before it starts tracking.
    void begin(float x, float y, long eventTimeMs) {
        claimed = true;
        cancelled = false;
        downX = x;
        downY = y;
        downTimeMs = eventTimeMs;
    }

    void onMove(float x, float y, float maximumMovement) {
        if (!claimed || cancelled) return;
        float dx = x - downX;
        float dy = y - downY;
        if (dx * dx + dy * dy > maximumMovement * maximumMovement) cancelled = true;
    }

    boolean onUp(float x, float y, long eventTimeMs, float centerX, float centerY,
            float radius, long maximumDurationMs) {
        if (!claimed) return false;
        claimed = false;
        return !cancelled
                && eventTimeMs - downTimeMs >= 0L
                && eventTimeMs - downTimeMs <= maximumDurationMs
                && inside(x, y, centerX, centerY, radius);
    }

    void onCancel() {
        cancelled = true;
        claimed = false;
    }

    boolean isClaimed() {
        return claimed;
    }

    static boolean inside(float x, float y, float centerX, float centerY, float radius) {
        float dx = x - centerX;
        float dy = y - centerY;
        return dx * dx + dy * dy <= radius * radius;
    }
}
