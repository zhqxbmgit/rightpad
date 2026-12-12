package com.rightpad.capture;

import java.io.IOException;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/** One draft model; invalid text is UI input, never a second rectangle model. */
final class ScreenControlLayoutEditor {
    enum Handle {
        NONE(0,0), MOVE(0,0), LEFT(-1,0), RIGHT(1,0), TOP(0,-1), BOTTOM(0,1),
        TOP_LEFT(-1,-1), TOP_RIGHT(1,-1), BOTTOM_LEFT(-1,1), BOTTOM_RIGHT(1,1);

        static final List<Handle> RESIZE = List.of(LEFT, RIGHT, TOP, BOTTOM,
                TOP_LEFT, TOP_RIGHT, BOTTOM_LEFT, BOTTOM_RIGHT);
        private final int horizontal, vertical;
        Handle(int horizontal, int vertical) {
            this.horizontal = horizontal;
            this.vertical = vertical;
        }
        static float size(ControlRect r, float requested) {
            return Math.min(requested, Math.min(r.width, r.height) / 3f);
        }
        // Inset centers keep all eight handles reachable at View boundaries.
        float centerX(ControlRect r, float size) {
            return horizontal < 0 ? r.x + size / 2 : horizontal > 0 ? r.right() - size / 2 : r.x + r.width / 2f;
        }
        float centerY(ControlRect r, float size) {
            return vertical < 0 ? r.y + size / 2 : vertical > 0 ? r.bottom() - size / 2 : r.y + r.height / 2f;
        }
    }
    final int width, height;
    private final List<ScreenControlDefinition> definitions;
    private Map<String, ControlRect> committed;
    private Map<String, ControlRect> draft;
    private String selected;
    private boolean numericValid = true;
    private Handle handle = Handle.NONE;
    private ControlRect dragStart;
    private float startX, startY;

    ScreenControlLayoutEditor(List<ScreenControlDefinition> definitions,
            Map<String, ControlRect> committed, int width, int height) {
        this.definitions = definitions;
        this.committed = new LinkedHashMap<>(committed);
        this.width = width;
        this.height = height;
    }
    void begin() {
        draft = new LinkedHashMap<>(committed);
        selected = definitions.get(0).id;
        numericValid = true;
    }
    boolean editing() { return draft != null; }
    Map<String, ControlRect> committedLayout() { return java.util.Collections.unmodifiableMap(committed); }
    Map<String, ControlRect> layout() {
        return java.util.Collections.unmodifiableMap(editing() ? draft : committed);
    }
    String selectedId() { return selected; }
    ControlRect selectedRect() { return draft.get(selected); }
    boolean canSave(List<RemoteLayoutProtocol.Item> tools) {
        return editing() && numericValid && draft.values().stream().allMatch(r -> r.valid(width, height))
                && LayoutCoverage.leavesMouseArea(width, height, draft.values(), tools);
    }
    boolean numeric(String x, String y, String w, String h) {
        try {
            ControlRect next = new ControlRect(Integer.parseInt(x), Integer.parseInt(y),
                    Integer.parseInt(w), Integer.parseInt(h));
            numericValid = next.valid(width, height);
            if (numericValid) draft.put(selected, next);
        } catch (NumberFormatException error) { numericValid = false; }
        return numericValid;
    }
    void save(ScreenControlLayoutStore store, List<RemoteLayoutProtocol.Item> tools) throws IOException {
        if (!canSave(tools)) throw new IllegalStateException("Invalid draft layout");
        store.save(draft, width, height);
        committed = new LinkedHashMap<>(draft);
        draft = null;
        endDrag();
    }
    void cancel() { draft = null; numericValid = true; endDrag(); }
    void reset() {
        for (ScreenControlDefinition d : definitions) draft.put(d.id, d.defaultRect(width, height));
        numericValid = true;
        endDrag();
    }
    Handle hitHandle(float x, float y, float size) {
        ControlRect r = selectedRect();
        size = Handle.size(r, size);
        for (Handle h : Handle.RESIZE) {
            if (Math.abs(x - h.centerX(r, size)) <= size / 2
                    && Math.abs(y - h.centerY(r, size)) <= size / 2) return h;
        }
        return r.contains(x, y) ? Handle.MOVE : Handle.NONE;
    }
    boolean startDrag(float x, float y, float size) {
        handle = hitHandle(x, y, size);
        if (handle == Handle.NONE) {
            for (Map.Entry<String, ControlRect> entry : draft.entrySet()) {
                if (entry.getValue().contains(x, y)) {
                    selected = entry.getKey();
                    handle = hitHandle(x, y, size);
                    break;
                }
            }
        }
        dragStart = selectedRect();
        startX = x;
        startY = y;
        if (handle != Handle.NONE) numericValid = true;
        return handle != Handle.NONE;
    }
    void drag(float x, float y) {
        if (handle == Handle.NONE) return;
        int dx = Math.round(x - startX), dy = Math.round(y - startY);
        ControlRect r = dragStart;
        ControlRect next;
        if (handle == Handle.MOVE) {
            next = new ControlRect(r.x + dx, r.y + dy, r.width, r.height).clamp(width, height);
        } else {
            int l = r.x, t = r.y, right = r.right(), bottom = r.bottom();
            if (handle.horizontal < 0) l = Math.max(0, Math.min(r.x + dx, right - ControlRect.MIN_SIZE));
            if (handle.horizontal > 0) right = Math.max(l + ControlRect.MIN_SIZE, Math.min(r.right() + dx, width));
            if (handle.vertical < 0) t = Math.max(0, Math.min(r.y + dy, bottom - ControlRect.MIN_SIZE));
            if (handle.vertical > 0) bottom = Math.max(t + ControlRect.MIN_SIZE, Math.min(r.bottom() + dy, height));
            next = new ControlRect(l, t, right - l, bottom - t);
        }
        draft.put(selected, next);
        numericValid = true;
    }
    void endDrag() { handle = Handle.NONE; dragStart = null; }
}
