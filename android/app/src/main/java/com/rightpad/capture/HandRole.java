package com.rightpad.capture;

enum HandRole {
    LEFT_ONLY, CHOOSE, LEFT, RIGHT;

    static HandRole onStartup(int api, Boolean savedLeft, boolean hasRightLayout) {
        // Right-hand motion uses the public API 34 nanosecond timestamps.
        if (api < 34) return LEFT_ONLY;
        if (savedLeft != null) return savedLeft ? LEFT : RIGHT;
        return hasRightLayout ? RIGHT : CHOOSE;
    }
}
