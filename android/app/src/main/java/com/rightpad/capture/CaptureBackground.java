package com.rightpad.capture;

import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.LinearGradient;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.RadialGradient;
import android.graphics.Shader;

/** Decorative layers depend on the View size, never on tool insets or touch state. */
final class CaptureBackground {
    private static final int FLAGS = Paint.ANTI_ALIAS_FLAG | Paint.DITHER_FLAG;
    private final Paint backgroundPaint = new Paint(FLAGS);
    private final Paint ambientPaint = new Paint(FLAGS);
    private final Paint topArcPaint = new Paint(FLAGS);
    private final Paint topArcStrokePaint = new Paint(FLAGS);
    private final Paint bottomBackPaint = new Paint(FLAGS);
    private final Paint bottomMiddlePaint = new Paint(FLAGS);
    private final Paint bottomFrontPaint = new Paint(FLAGS);
    private final Path bottomBackPath = new Path();
    private final Path bottomMiddlePath = new Path();
    private final Path bottomFrontPath = new Path();
    private float topArcX, topArcY, topArcRadius;

    CaptureBackground(float density) {
        topArcStrokePaint.setStyle(Paint.Style.STROKE);
        topArcStrokePaint.setStrokeCap(Paint.Cap.ROUND);
        topArcStrokePaint.setStrokeJoin(Paint.Join.ROUND);
        topArcStrokePaint.setStrokeWidth(0.45f * density);
        topArcStrokePaint.setColor(Color.argb(86, 69, 87, 119));
    }

    void resize(int width, int height) {
        if (width <= 0 || height <= 0) return;

        backgroundPaint.setShader(new LinearGradient(0f, 0f, width * 0.72f, height,
                new int[] {Color.rgb(25, 33, 48), Color.rgb(13, 19, 31), Color.rgb(6, 10, 17)},
                new float[] {0f, 0.48f, 1f}, Shader.TileMode.CLAMP));
        ambientPaint.setShader(new RadialGradient(width * 0.37f, height * 0.12f,
                width * 0.72f,
                new int[] {Color.argb(112, 42, 57, 83), Color.argb(30, 24, 34, 52), Color.TRANSPARENT},
                new float[] {0f, 0.52f, 1f}, Shader.TileMode.CLAMP));

        topArcX = width * 1.14f;
        topArcY = -width * 0.39f;
        topArcRadius = width * 0.67f;
        topArcPaint.setShader(new RadialGradient(width * 0.72f, -width * 0.04f,
                width * 0.76f,
                new int[] {Color.rgb(43, 59, 86), Color.rgb(24, 35, 55), Color.rgb(11, 17, 28)},
                new float[] {0f, 0.58f, 1f}, Shader.TileMode.CLAMP));
        topArcPaint.setAlpha(205);

        bottomBackPaint.setShader(new LinearGradient(0f, height * 0.72f, width * 0.62f, height,
                Color.rgb(18, 27, 42), Color.rgb(8, 13, 22), Shader.TileMode.CLAMP));
        bottomBackPaint.setAlpha(170);
        bottomMiddlePaint.setShader(new LinearGradient(0f, height * 0.83f, width * 0.73f, height,
                Color.rgb(18, 27, 43), Color.rgb(9, 15, 25), Shader.TileMode.CLAMP));
        bottomMiddlePaint.setAlpha(145);
        bottomFrontPaint.setShader(new LinearGradient(0f, height * 0.85f, width * 0.52f, height,
                Color.rgb(19, 28, 44), Color.rgb(11, 18, 29), Shader.TileMode.CLAMP));
        bottomFrontPaint.setAlpha(160);

        bottomBackPath.reset();
        bottomBackPath.moveTo(0f, height * 0.727f);
        bottomBackPath.cubicTo(width * 0.19f, height * 0.765f,
                width * 0.13f, height * 0.875f, width * 0.31f, height * 0.914f);
        bottomBackPath.cubicTo(width * 0.48f, height * 0.953f,
                width * 0.58f, height * 0.962f, width * 0.72f, height);
        bottomBackPath.lineTo(0f, height);
        bottomBackPath.close();

        bottomMiddlePath.reset();
        bottomMiddlePath.moveTo(0f, height * 0.856f);
        bottomMiddlePath.cubicTo(width * 0.22f, height * 0.850f,
                width * 0.36f, height * 0.902f, width * 0.51f, height * 0.953f);
        bottomMiddlePath.cubicTo(width * 0.57f, height * 0.973f,
                width * 0.62f, height * 0.988f, width * 0.66f, height);
        bottomMiddlePath.lineTo(0f, height);
        bottomMiddlePath.close();

        bottomFrontPath.reset();
        bottomFrontPath.moveTo(0f, height * 0.861f);
        bottomFrontPath.cubicTo(width * 0.18f, height * 0.858f,
                width * 0.35f, height * 0.903f, width * 0.50f, height);
        bottomFrontPath.lineTo(0f, height);
        bottomFrontPath.close();
    }

    void draw(Canvas canvas, int width, int height) {
        canvas.drawRect(0f, 0f, width, height, backgroundPaint);
        canvas.drawRect(0f, 0f, width, height, ambientPaint);
        canvas.drawCircle(topArcX, topArcY, topArcRadius, topArcPaint);
        canvas.drawCircle(topArcX, topArcY, topArcRadius, topArcStrokePaint);
        canvas.drawPath(bottomBackPath, bottomBackPaint);
        canvas.drawPath(bottomMiddlePath, bottomMiddlePaint);
        canvas.drawPath(bottomFrontPath, bottomFrontPaint);
    }
}
