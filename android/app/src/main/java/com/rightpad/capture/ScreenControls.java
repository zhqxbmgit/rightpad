package com.rightpad.capture;

import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.os.SystemClock;
import android.util.Log;
import android.view.MotionEvent;
import android.view.View;
import java.io.File;
import java.io.IOException;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/** Canvas adapter and UI-thread deadline scheduling for registered controls. */
final class ScreenControls {
    static final String MODE_ID = ScreenControlRouter.MODE_ID;
    final List<ScreenControlDefinition> definitions;
    final Map<String, ScreenControlInstance> instances = new LinkedHashMap<>();
    final ScreenControlLayoutStore store;
    private final View host;
    private final Paint fill = new Paint();
    private final Paint text = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Paint selection = new Paint();
    private final float density;
    ScreenControlLayoutEditor layout;
    long localLayoutRevision;
    Runnable draftChanged = () -> { };
    Runnable boundsChanged = () -> { };
    private boolean editorContact;
    private final GamepadAggregator gamepad;
    ScreenControlFeedback feedback;
    final ControlConfigCache config = new ControlConfigCache();

    ScreenControls(View host, GamepadAggregator.Sink sink) {
        this.host = host;
        feedback = new ScreenControlFeedback(new ScreenControlHapticFeedback(host.getContext()));
        gamepad = new GamepadAggregator(sink);
        density = host.getResources().getDisplayMetrics().density;
        definitions = ScreenControlDefinition.rightHand(density);
        for (var definition : definitions) register(definition);
        store = new ScreenControlLayoutStore(new File(host.getContext().getFilesDir(), "screen-controls.properties"));
        text.setColor(Color.WHITE);
        text.setTextAlign(Paint.Align.CENTER);
        selection.setColor(Color.WHITE);
    }
    private void register(ScreenControlDefinition definition) {
        instances.put(definition.id, new ScreenControlInstance(definition,
                (buttons, hold) -> {
                    Log.i("RightpadControl", "id=" + definition.id + " action=" + instances.get(definition.id).gesture.action().name()
                            + " logicalNs=" + System.nanoTime());
                    gamepad.contribute(definition.id, buttons, hold);
                }));
    }
    void resize(int width, int height) {
        if (width < ControlRect.MIN_SIZE || height < ControlRect.MIN_SIZE) return;
        if (layout != null && layout.width == width && layout.height == height) return;
        cancel();
        boundsChanged.run(); // A real View resize discards draft rather than saving stale coordinates.
        Map<String, ControlRect> loaded;
        try { loaded = store.load(definitions, width, height); }
        catch (IOException error) {
            Log.e("RightpadControl", "layout_load_failed", error);
            loaded = new LinkedHashMap<>();
            for (ScreenControlDefinition d : definitions) loaded.put(d.id, d.defaultRect(width, height));
        }
        layout = new ScreenControlLayoutEditor(definitions, loaded, width, height);
    }
    boolean editing() { return layout != null && layout.editing(); }
    Map<String, ControlRect> rects() {
        return layout == null ? java.util.Collections.emptyMap() : layout.layout();
    }
    void draw(Canvas canvas, ScreenControlRouter.Profile profile) {
        if (layout == null) return;
        var rectangles = rects();
        for (ScreenControlInstance instance : instances.values()) {
            ControlRect r = rectangles.get(instance.definition.id);
            fill.setColor(instance.active() ? 0xFFFF3B30 : 0xFF00C853);
            canvas.drawRect(r.x, r.y, r.right(), r.bottom(), fill);
            text.setTextSize(Math.min(28 * density, Math.min(r.width, r.height) * .55f));
            String label = MODE_ID.equals(instance.definition.id) && !editing()
                    ? profile.label : instance.definition.label;
            canvas.drawText(label, r.x + r.width / 2f,
                    r.y + r.height / 2f - (text.ascent() + text.descent()) / 2, text);
        }
        if (!editing()) return;
        ControlRect r = layout.selectedRect();
        selection.setStyle(Paint.Style.STROKE);
        selection.setStrokeWidth(2);
        canvas.drawRect(r.x + 1, r.y + 1, r.right() - 1, r.bottom() - 1, selection);
        selection.setStyle(Paint.Style.FILL);
        float size = ScreenControlLayoutEditor.Handle.size(r, 7 * density);
        for (var h : ScreenControlLayoutEditor.Handle.RESIZE) {
            float x = h.centerX(r, size), y = h.centerY(r, size);
            canvas.drawRect(x - size / 2, y - size / 2, x + size / 2, y + size / 2, selection);
        }
    }
    void down(String id, MotionEvent event) {
        if (MODE_ID.equals(id)) return;
        ScreenControlInstance c = instances.get(id);
        var snapshot = config.gesture(c.definition.protocolId, density, c.definition.slide);
        Log.i("RightpadControl", "gesture_config id=" + id + " epoch=" + Long.toUnsignedString(config.epoch(), 16)
                + " revision=" + Long.toUnsignedString(config.revision()) + " upPx=" + snapshot.upThresholdPx
                + " downPx=" + snapshot.downThresholdPx + " tapMs=" + snapshot.tapHoldMs + " longMs=" + snapshot.longPressMs);
        gamepad.batch(() -> c.gesture.down(event.getY(), event.getEventTime(), snapshot));
        schedule();
        feedback.emit(ScreenControlFeedback.Event.PRESS, c.definition.feedbackStyle);
    }
    void touch(String id, MotionEvent event) {
        if (MODE_ID.equals(id)) return;
        ScreenControlInstance control = instances.get(id);
        int action = event.getActionMasked();
        if (action == MotionEvent.ACTION_CANCEL) {
            cancel();
            return;
        }
        if (action != MotionEvent.ACTION_MOVE && action != MotionEvent.ACTION_UP) return;
        boolean previousDirection = control.directionActive();
        gamepad.batch(() -> {
            // B resolves vertical motion from the complete history, including UP.
            for (int i = 0; i < event.getHistorySize(); i++)
                control.gesture.move(event.getHistoricalY(i), event.getHistoricalEventTime(i));
            if (action == MotionEvent.ACTION_UP)
                control.gesture.up(event.getY(), event.getEventTime(), SystemClock.uptimeMillis());
            else control.gesture.move(event.getY(), event.getEventTime());
        });
        schedule();
        // Only a new direction committed by MOVE requests feedback, after publication.
        if (action == MotionEvent.ACTION_MOVE && !previousDirection && control.directionActive())
            feedback.emit(ScreenControlFeedback.Event.DIRECTION_COMMIT, control.definition.feedbackStyle);
    }
    private final Runnable deadlineTick = this::tick;
    private void tick() {
        long now = SystemClock.uptimeMillis();
        gamepad.batch(() -> { for (ScreenControlInstance c : instances.values()) c.gesture.advance(now); });
        schedule();
    }
    private void schedule() {
        host.removeCallbacks(deadlineTick);
        long deadline = Long.MAX_VALUE;
        for (ScreenControlInstance c : instances.values()) deadline = Math.min(deadline, c.gesture.deadline());
        if (deadline != Long.MAX_VALUE) host.postDelayed(deadlineTick, Math.max(0, deadline - SystemClock.uptimeMillis()));
        host.invalidate();
    }
    void cancel() {
        host.removeCallbacks(deadlineTick);
        gamepad.batch(() -> {
            for (ScreenControlInstance c : instances.values()) c.gesture.cancel();
            gamepad.safetyClear();
        });
        editorContact = false;
        if (editing()) layout.endDrag();
        host.invalidate();
    }
    void editTouch(MotionEvent event) {
        int action = event.getActionMasked();
        if (event.getPointerCount() != 1 || action == MotionEvent.ACTION_POINTER_DOWN
                || action == MotionEvent.ACTION_CANCEL) {
            editorContact = false;
            layout.endDrag();
            return;
        }
        if (action == MotionEvent.ACTION_DOWN) {
            editorContact = layout.startDrag(event.getX(), event.getY(), 7 * density);
            if (editorContact) draftChanged.run();
        } else if (editorContact && (action == MotionEvent.ACTION_MOVE || action == MotionEvent.ACTION_UP)) {
            layout.drag(event.getX(), event.getY());
            draftChanged.run();
            if (action == MotionEvent.ACTION_UP) {
                editorContact = false;
                layout.endDrag();
            }
        }
        host.invalidate();
    }
}
