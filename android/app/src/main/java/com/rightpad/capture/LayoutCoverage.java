package com.rightpad.capture;

import java.util.ArrayList;
import java.util.Collection;
import java.util.Comparator;
import java.util.List;
import java.util.TreeSet;

/** Local saves and remote trials reserve the same fixed tool bounds. */
final class LayoutCoverage {
    private LayoutCoverage() { }

    static boolean leavesMouseArea(int width, int height, Collection<ControlRect> controls,
            List<RemoteLayoutProtocol.Item> tools) {
        var rects = new ArrayList<>(controls);
        for (var tool : tools) rects.add(tool.rect());
        // Within each vertical strip the set of covering rectangles is constant.
        var edges = new TreeSet<Integer>();
        edges.add(0);
        edges.add(width);
        for (var r : rects) {
            if (r.x > 0 && r.x < width) edges.add(r.x);
            if (r.right() > 0 && r.right() < width) edges.add(r.right());
        }
        rects.sort(Comparator.comparingInt(r -> r.y));
        int left = 0;
        for (int right : edges) {
            if (right <= left) continue;
            int covered = 0;
            for (var r : rects) {
                if (r.x > left || r.right() < right) continue;
                if (r.y > covered) break;
                covered = Math.max(covered, r.bottom());
            }
            if (covered < height) return true;
            left = right;
        }
        return false;
    }
}
