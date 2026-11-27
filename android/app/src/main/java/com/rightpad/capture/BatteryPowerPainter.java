package com.rightpad.capture;

import android.content.res.Resources;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.Typeface;

/** Both hand screens use the same battery gauge and power symbol. Coordinates are in pixels. */
final class BatteryPowerPainter {
    private final float dp;
    private final Paint outline = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Paint fill = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Paint text = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Paint symbol = new Paint(Paint.ANTI_ALIAS_FLAG);
    private int percent = BatteryDisplay.UNKNOWN_PERCENT;
    private String label = BatteryDisplay.text(percent);
    private int levelColor = 0xff00f0b5;

    BatteryPowerPainter(Resources resources) {
        dp = resources.getDisplayMetrics().density;
        outline.setStyle(Paint.Style.STROKE);
        outline.setStrokeWidth(dp);
        outline.setColor(0xffaab5c9);
        text.setColor(0xffa4aec2);
        text.setTextSize(13 * resources.getDisplayMetrics().scaledDensity);
        text.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
        symbol.setStyle(Paint.Style.STROKE);
        symbol.setStrokeCap(Paint.Cap.ROUND);
        symbol.setStrokeWidth(2.1f * dp);
        symbol.setColor(Color.WHITE);
    }

    boolean setLevel(int level, int scale) {
        int next = BatteryDisplay.percent(level, scale);
        if (next == percent) return false;
        percent = next;
        label = BatteryDisplay.text(next);
        levelColor = switch (BatteryDisplay.colorBand(next)) {
            case BatteryDisplay.COLOR_LOW -> 0xffd36a68;
            case BatteryDisplay.COLOR_MEDIUM -> 0xffc6a85d;
            default -> 0xff00f0b5;
        };
        return true;
    }

    String label() { return label; }
    float percentSlotWidth() { return text.measureText("100%"); }
    float batteryWidth() { return 32 * dp + percentSlotWidth(); }

    void drawBattery(Canvas canvas, float left, float cy) {
        float right = left + 24 * dp;
        canvas.drawRoundRect(left, cy - 6 * dp, right, cy + 6 * dp, 2 * dp, 2 * dp, outline);
        fill.setColor(outline.getColor());
        canvas.drawRoundRect(right + 1.5f * dp, cy - 3 * dp, right + 3.5f * dp, cy + 3 * dp, dp, dp, fill);
        if (percent > 0) {
            fill.setColor(levelColor);
            float start = left + 2 * dp;
            canvas.drawRoundRect(start, cy - 4 * dp, start + 20 * dp * percent / 100f,
                    cy + 4 * dp, dp, dp, fill);
        }
        canvas.drawText(label, right + 8 * dp, cy - (text.ascent() + text.descent()) / 2, text);
    }

    void drawPower(Canvas canvas, float cx, float cy, float radius) {
        fill.setColor(0xfffc1a17);
        canvas.drawCircle(cx, cy, radius, fill);
        float r = 8 * dp;
        canvas.drawArc(cx - r, cy - r, cx + r, cy + r, -44, 268, false, symbol);
        canvas.drawLine(cx, cy - 10 * dp, cx, cy - dp, symbol);
    }
}
