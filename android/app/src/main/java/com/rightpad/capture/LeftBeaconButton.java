package com.rightpad.capture;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.RadialGradient;
import android.graphics.Shader;
import android.graphics.Typeface;
import android.text.TextPaint;
import android.text.TextUtils;
import android.util.TypedValue;
import android.view.DisplayCutout;
import android.view.Gravity;
import android.view.WindowInsets;
import android.widget.Button;
import java.util.Objects;

/** The existing full-screen button, with a static lamp showing the current discovery route. */
class LeftBeaconButton extends Button {
    private static final int BACKGROUND = 0xff0b171c;
    private static final int MINT = 0xff90f0ca;
    private static final int AMBER = 0xfff5ba79;
    private static final Typeface LABEL_FACE = Typeface.create("sans-serif-medium", Typeface.NORMAL);
    private static final Typeface BRAND_FACE = Typeface.create("sans-serif", Typeface.BOLD);
    private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final TextPaint bindingPaint = new TextPaint(Paint.ANTI_ALIAS_FLAG);
    private final String hand = getResources().getString(R.string.left_hand_label);
    private final float density = getResources().getDisplayMetrics().density;
    final BatteryPowerPainter batteryPower;
    private float batteryLeft;
    private float toolCenterY;
    private boolean connected;
    private String bindingLabel;
    private Shader mist;

    LeftBeaconButton(Context context) {
        super(context);
        batteryPower = new BatteryPowerPainter(getResources());
        setBackgroundColor(BACKGROUND);
        setStateListAnimator(null);
        setPadding(0, 0, 0, 0);
        setAllCaps(false);
        setGravity(Gravity.CENTER);
        setIncludeFontPadding(false);
        setTypeface(LABEL_FACE);
        setTextSize(36);
        setTextColor(0xffeef3f5);
        bindingPaint.setColor(0xffb4ccc4);
        bindingPaint.setTextAlign(Paint.Align.CENTER);
        bindingPaint.setTypeface(LABEL_FACE);
        bindingPaint.setTextSize(TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_SP, 17,
                getResources().getDisplayMetrics()));
    }

    void setConnected(boolean value) {
        if (mist != null && value == connected) return;
        connected = value;
        if (!value) bindingLabel = null;
        mist = new RadialGradient(0, 0, 1, value ? 0x33338a72 : 0x3280522a,
                value ? 0x00338a72 : 0x0080522a, Shader.TileMode.CLAMP);
        setText(value ? R.string.left_connected : R.string.left_disconnected);
        updateDescription();
        invalidate();
    }

    void setBindingLabel(String label) {
        String next = connected ? label : null;
        if (Objects.equals(next, bindingLabel)) return;
        bindingLabel = next;
        updateDescription();
        invalidate();
    }

    void positionBattery(float powerLeft, float centerY) {
        batteryLeft = powerLeft - 8 * density - batteryPower.batteryWidth();
        toolCenterY = centerY;
        invalidate();
    }

    void setBatteryLevel(int level, int scale) {
        if (batteryPower.setLevel(level, scale)) {
            updateDescription();
            invalidate();
        }
    }

    private void updateDescription() {
        CharSequence status = bindingLabel == null ? getText() :
                getResources().getString(R.string.left_status_with_binding, getText(), bindingLabel);
        setContentDescription(getResources().getString(R.string.left_accessible_surface, status, batteryPower.label()));
    }

    @Override protected void onDraw(Canvas canvas) {
        float width = getWidth();
        float height = getHeight();
        if (width <= 0 || height <= 0) return;
        canvas.save();
        canvas.translate(width / 2, height * .46f);
        canvas.scale(width * .85f, height * .34f);
        paint.setColor(0xffffffff);
        paint.setShader(mist);
        canvas.drawCircle(0, 0, 1, paint);
        paint.setShader(null);
        canvas.restore();

        drawHeader(canvas);
        float textHeight = getLayout() == null ? getTextSize() : getLayout().getHeight();
        float barHeight = Math.min(width * .024f, 9 * density);
        float gap = Math.min(width * .089f, 32 * density);
        float groupTop = height * .47f - (barHeight + gap + textHeight) / 2;
        drawLamp(canvas, width / 2, groupTop, barHeight);

        canvas.save();
        canvas.translate(0, groupTop + barHeight + gap + textHeight / 2 - height / 2);
        super.onDraw(canvas);
        canvas.restore();
        if (bindingLabel != null) {
            float available = Math.max(0, width - 48 * density);
            CharSequence line = TextUtils.ellipsize(bindingLabel, bindingPaint, available, TextUtils.TruncateAt.END);
            float baseline = groupTop + barHeight + gap + textHeight + 9 * density - bindingPaint.ascent();
            canvas.drawText(line, 0, line.length(), width / 2, baseline, bindingPaint);
        }
    }

    private void drawHeader(Canvas canvas) {
        float margin = Math.min(getWidth() * .08f, 30 * density);
        WindowInsets insets = getRootWindowInsets();
        DisplayCutout cutout = insets == null ? null : insets.getDisplayCutout();
        if (cutout != null) margin += cutout.getSafeInsetLeft();
        float baseline = toolCenterY + 7 * density;
        paint.setColor(0xfff3a24d);
        canvas.save();
        canvas.translate(margin + 2 * density, baseline);
        canvas.skew(-.36f, 0);
        for (int i = 0; i < 3; i++) {
            float x = i * 6 * density;
            canvas.drawRect(x, -12 * density, x + 3.5f * density, 0, paint);
        }
        canvas.restore();
        paint.setColor(0xffc9d7d9);
        paint.setTypeface(BRAND_FACE);
        paint.setTextSize(21 * density);
        float nameX = margin + 27 * density;
        canvas.drawText("rightpad", nameX, baseline, paint);
        float handX = nameX + paint.measureText("rightpad") + 8 * density;
        paint.setColor(0xffa3b0b3);
        paint.setTypeface(LABEL_FACE);
        paint.setTextSize(16 * density);
        if (handX + paint.measureText(hand) + 8 * density > batteryLeft) {
            handX = nameX;
            baseline += 20 * density;
        }
        canvas.drawText(hand, handX, baseline, paint);
        batteryPower.drawBattery(canvas, batteryLeft, toolCenterY);
    }

    private void drawLamp(Canvas canvas, float cx, float top, float height) {
        float unit = Math.min(getWidth(), 400 * density);
        if (connected) {
            float half = unit * .19f;
            // Concentric translucent strokes give the stationary light a soft edge.
            for (int i = 4; i >= 1; i--) {
                float spread = i * 1.5f * density;
                paint.setColor(0x0890f0ca);
                canvas.drawRoundRect(cx - half - spread, top - spread, cx + half + spread,
                        top + height + spread, height + spread, height + spread, paint);
            }
            paint.setColor(MINT);
            canvas.drawRoundRect(cx - half, top, cx + half, top + height, height, height, paint);
        } else {
            float halfGap = unit * .037f;
            float end = halfGap + unit * .128f;
            paint.setColor(AMBER);
            paint.setStyle(Paint.Style.STROKE);
            paint.setStrokeWidth(1.5f * density);
            canvas.drawRoundRect(cx - end, top, cx - halfGap, top + height, height, height, paint);
            canvas.drawRoundRect(cx + halfGap, top, cx + end, top + height, height, height, paint);
            paint.setStyle(Paint.Style.FILL);
        }
    }
}
