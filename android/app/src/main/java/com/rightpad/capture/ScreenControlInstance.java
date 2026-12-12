package com.rightpad.capture;

final class ScreenControlInstance {
    interface Listener { void changed(int buttons, long minimumHoldMs); }
    final ScreenControlDefinition definition;
    final SlideControlGesture gesture;

    ScreenControlInstance(ScreenControlDefinition definition, Listener listener) {
        this.definition = definition;
        gesture = new SlideControlGesture(action -> listener.changed(definition.buttonsFor(action), minimumHoldMs()));
    }

    private long minimumHoldMs() { return gesture.minimumWireHoldMs(); }
    boolean active() { return gesture.active(); }
    boolean neutral() { return gesture.action() == SlideControlGesture.Action.NEUTRAL; }
    boolean directionActive() {
        return gesture.action() == SlideControlGesture.Action.SLIDE_UP
                || gesture.action() == SlideControlGesture.Action.SLIDE_DOWN;
    }
}
