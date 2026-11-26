package com.rightpad.capture;

import android.annotation.SuppressLint;
import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.LinearGradient;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.RadialGradient;
import android.graphics.RectF;
import android.graphics.Shader;
import android.graphics.Typeface;
import android.graphics.Insets;
import android.view.MotionEvent;
import android.view.View;
import android.view.WindowInsets;

final class TouchCaptureView extends View {
    Runnable beforeRemoteDown = () -> { };
    Runnable remoteGeometryChanged = () -> { };
    boolean remoteIdle() { return !inputModal && !controls.editing() && router.owner() == ScreenControlRouter.Owner.NONE; }
    java.util.List<RemoteLayoutProtocol.Item> remoteTools() {
        return java.util.List.of(remoteTool("settings", "设置", settingsCenterX, settingsCenterY, settingsRadius),
                remoteTool("power", "电源", powerCenterX, powerCenterY, powerRadius));
    }
    private RemoteLayoutProtocol.Item remoteTool(String id, String label, float x, float y, float radius) {
        int left = Math.max(0, (int)Math.floor(x - radius)), top = Math.max(0, (int)Math.floor(y - radius));
        return new RemoteLayoutProtocol.Item(id, label, 1, new ControlRect(left, top,
                Math.min(getWidth(), (int)Math.ceil(x + radius)) - left,
                Math.min(getHeight(), (int)Math.ceil(y + radius)) - top));
    }
    void performClickHaptic() {
        boolean performed = clickFeedback.acceptedClick();
        android.util.Log.i("RightpadHaptic", "click_requested effect=CONFIRM performed=" + performed);
    }
    private final TouchpadClickFeedback clickFeedback;
    private final TouchSampleLogger logger = new TouchSampleLogger();
    private final TouchDiagnostics diagnostics;
    private final UdpTouchSender udpSender;
    private String receiverAddress;
    private final Runnable requestExit;
    private final Runnable requestSettings;
    final ScreenControls controls;
    private final ScreenControlRouter router = new ScreenControlRouter();
    private boolean reservedContact; // Consume orphan MOVE/UP after a reserved release/cancel until the next DOWN.
    private long modeDownTime = Long.MIN_VALUE;
    private long unbufferedDispatchRequests;
    private int lastUnbufferedEventIdentity;
    long unbufferedDispatchRequestsForDiagnostics() { return unbufferedDispatchRequests; }
    int lastUnbufferedEventIdentityForDiagnostics() { return lastUnbufferedEventIdentity; }
    private final PowerGestureTracker settingsGesture = new PowerGestureTracker();
    private boolean inputModal;
    private final float density;
    private int inputInsetTop,inputInsetBottom;
    private long modeGeometryIdentity;
    private ModeFixedRegions.Geometry modeGeometry;
    ModeFixedRegions.Geometry geometryFor(ControlRect rect,long identity) {
        return new ModeFixedRegions.Geometry(identity,getWidth(),getHeight(),density,rect,
                safeInsetLeft,inputInsetTop,getWidth()-safeInsetRight,getHeight()-inputInsetBottom);
    }
    boolean modeLayoutAllowed(ControlRect rect) { return udpSender.modeLayoutAllowed(geometryFor(rect,Math.max(1,modeGeometryIdentity))); }
    String modeLayoutError(ControlRect rect) { return udpSender.modeLayoutError(geometryFor(rect,Math.max(1,modeGeometryIdentity))); }
    void refreshModeGeometry(boolean boundary) {
        ControlRect r=controls.rects().get(ScreenControlRouter.MODE_ID);
        if(r==null) return;
        var next=geometryFor(r,Math.max(1,modeGeometryIdentity));
        var old=modeGeometry;
        boolean changed=old==null || old.width()!=next.width() || old.height()!=next.height() || old.density()!=next.density() ||
                old.left()!=next.left() || old.top()!=next.top() || old.right()!=next.right() || old.bottom()!=next.bottom() ||
                old.mode().x!=r.x || old.mode().y!=r.y || old.mode().width!=r.width || old.mode().height!=r.height;
        if(!boundary && !changed) return;
        udpSender.modeCancel();
        modeGeometry=geometryFor(r,++modeGeometryIdentity);
        udpSender.modeGeometry(modeGeometry);
        android.util.Log.i("RightpadMode","geometry id="+modeGeometryIdentity+" view="+getWidth()+"x"+getHeight()+
                " density="+density+" mode="+r.x+","+r.y+","+r.width+","+r.height+" safe="+safeInsetLeft+","+inputInsetTop+","+(getWidth()-safeInsetRight)+","+(getHeight()-inputInsetBottom));
    }
    private final float scaledDensity;

    private final Paint backgroundPaint = fillPaint();
    private final Paint ambientPaint = fillPaint();
    private final Paint topArcPaint = fillPaint();
    private final Paint topArcStrokePaint = strokePaint();
    private final Paint bottomBackPaint = fillPaint();
    private final Paint bottomMiddlePaint = fillPaint();
    private final Paint bottomFrontPaint = fillPaint();
    private final Paint statusGlowPaint = fillPaint();
    private final Paint statusFillPaint = fillPaint();
    private final Paint statusStrokePaint = strokePaint();
    private final Paint wifiPaint = strokePaint();
    private final Paint statusTextPaint = fillPaint();
    private final Paint addressTextPaint = fillPaint();
    private final Paint healthTextPaint = fillPaint();
    private final Paint healthDotPaint = fillPaint();
    private InputHealthStatus inputHealth = InputHealthStatus.OFFLINE;
    private final Paint settingsFillPaint = fillPaint();
    private final Paint settingsStrokePaint = strokePaint();
    private final Paint gearPaint = strokePaint();
    private final Paint batteryOutlinePaint = strokePaint();
    private final Paint batteryTerminalPaint = fillPaint();
    private final Paint batteryFillPaint = fillPaint();
    private final Paint batteryTextPaint = fillPaint();
    private final Paint powerFillPaint = fillPaint();
    private final Paint powerIconPaint = strokePaint();

    private final Path bottomBackPath = new Path();
    private final Path bottomMiddlePath = new Path();
    private final Path bottomFrontPath = new Path();
    private final Path gearPath = new Path();
    private final RectF wifiOuterArc = new RectF();
    private final RectF wifiInnerArc = new RectF();
    private final RectF batteryBody = new RectF();
    private final RectF batteryTerminal = new RectF();
    private final RectF batteryFill = new RectF();
    private final RectF powerIconArc = new RectF();
    private final PowerGestureTracker powerGesture = new PowerGestureTracker();

    private int activePointerId = MotionEvent.INVALID_POINTER_ID;
    private long sessionId;
    private int safeInsetTop;
    private int safeInsetLeft;
    private int safeInsetRight;
    private float statusCenterX;
    private float statusCenterY;
    private float statusRadius;
    private float statusTextX;
    private float statusTitleBaseline;
    private float addressBaseline;
    private float settingsCenterX;
    private float settingsCenterY;
    private float settingsRadius;
    private float wifiDotY;
    private float wifiDotRadius;
    private float statusGlowRadius;
    private float gearHoleRadius;
    private float batteryTextX;
    private float batteryTextBaseline;
    private float powerCenterX;
    private float powerCenterY;
    private float powerRadius;
    private float powerLineTop;
    private int batteryPercent = BatteryDisplay.UNKNOWN_PERCENT;
    private String batteryText = BatteryDisplay.text(BatteryDisplay.UNKNOWN_PERCENT);

    TouchCaptureView(Context context, TouchDiagnostics diagnostics, UdpTouchSender udpSender,
            Runnable requestExit, Runnable requestSettings) {
        super(context);
        clickFeedback = new TouchpadClickFeedback(new TouchpadClickHapticFeedback(this));
        this.diagnostics = diagnostics;
        this.udpSender = udpSender;
        this.requestExit = requestExit;
        this.requestSettings = requestSettings;
        controls = new ScreenControls(this, udpSender::submitGamepad);
        density = getResources().getDisplayMetrics().density;
        scaledDensity = getResources().getDisplayMetrics().scaledDensity;
        configurePaints();
        updateContentDescription();
        setOnApplyWindowInsetsListener((view, windowInsets) -> {
            Insets cutoutSafe = windowInsets.getInsets(WindowInsets.Type.displayCutout());
            // Both controls sit outside the centered camera cutout. Preserve side
            // cutout safety without shifting the whole row below its top inset;
            // transient system bars overlay the edge-to-edge surface without a jump.
            if (inputInsetTop != cutoutSafe.top || inputInsetBottom != cutoutSafe.bottom || safeInsetTop != 0 || safeInsetLeft != cutoutSafe.left
                    || safeInsetRight != cutoutSafe.right) {
                safeInsetTop = 0;
                inputInsetTop=cutoutSafe.top;inputInsetBottom=cutoutSafe.bottom;
                safeInsetLeft = cutoutSafe.left;
                safeInsetRight = cutoutSafe.right;
                prepareGeometry(getWidth(), getHeight());
                refreshModeGeometry(true);
                  remoteGeometryChanged.run();
                invalidate();
            }
            return windowInsets;
        });
    }

    private static Paint fillPaint() {
        Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG | Paint.DITHER_FLAG);
        paint.setStyle(Paint.Style.FILL);
        return paint;
    }

    private static Paint strokePaint() {
        Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG | Paint.DITHER_FLAG);
        paint.setStyle(Paint.Style.STROKE);
        paint.setStrokeCap(Paint.Cap.ROUND);
        paint.setStrokeJoin(Paint.Join.ROUND);
        return paint;
    }

    private void configurePaints() {
        statusFillPaint.setColor(Color.rgb(7, 48, 43));
        statusStrokePaint.setColor(Color.rgb(7, 151, 105));
        statusStrokePaint.setStrokeWidth(dp(0.8f));
        wifiPaint.setColor(Color.rgb(32, 249, 174));
        wifiPaint.setStrokeWidth(dp(3f));

        statusTextPaint.setColor(Color.rgb(241, 245, 250));
        statusTextPaint.setTextSize(sp(15.5f));
        statusTextPaint.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
        addressTextPaint.setColor(Color.rgb(139, 151, 177));
        addressTextPaint.setTextSize(sp(12f));
        addressTextPaint.setTypeface(Typeface.create("sans-serif", Typeface.NORMAL));
        healthTextPaint.setColor(Color.rgb(139, 151, 177));
        healthTextPaint.setTextSize(sp(9f));
        healthTextPaint.setTypeface(Typeface.create("sans-serif", Typeface.NORMAL));

        settingsFillPaint.setColor(Color.argb(128, 31, 41, 58));
        settingsStrokePaint.setColor(Color.argb(112, 76, 89, 112));
        settingsStrokePaint.setStrokeWidth(dp(0.7f));
        gearPaint.setColor(Color.rgb(213, 220, 234));
        gearPaint.setStrokeWidth(dp(2f));
        batteryOutlinePaint.setColor(Color.rgb(170, 181, 201));
        batteryOutlinePaint.setStrokeWidth(dp(1f));
        batteryTerminalPaint.setColor(Color.rgb(170, 181, 201));
        batteryFillPaint.setColor(Color.rgb(0, 240, 181));
        batteryTextPaint.setColor(Color.rgb(164, 174, 194));
        batteryTextPaint.setTextSize(sp(13f));
        batteryTextPaint.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
        powerFillPaint.setColor(Color.rgb(252, 26, 23));
        powerIconPaint.setColor(Color.WHITE);
        powerIconPaint.setStrokeWidth(dp(2.1f));
        topArcStrokePaint.setColor(Color.argb(90, 66, 82, 111));
        topArcStrokePaint.setStrokeWidth(dp(0.45f));
    }

    @Override
    protected void onAttachedToWindow() {
        super.onAttachedToWindow();
        requestApplyInsets();
    }

    @Override
    protected void onSizeChanged(int width, int height, int oldWidth, int oldHeight) {
        super.onSizeChanged(width, height, oldWidth, oldHeight);
        prepareGeometry(width, height);
        controls.resize(width, height);
        refreshModeGeometry(true);
        remoteGeometryChanged.run();
    }

    private void prepareGeometry(int width, int height) {
        if (width <= 0 || height <= 0) return;

        backgroundPaint.setShader(new LinearGradient(0f, 0f, width * 0.72f, height,
                new int[] {Color.rgb(25, 33, 48), Color.rgb(13, 19, 31), Color.rgb(6, 10, 17)},
                new float[] {0f, 0.48f, 1f}, Shader.TileMode.CLAMP));
        ambientPaint.setShader(new RadialGradient(width * 0.37f, height * 0.12f,
                width * 0.72f,
                new int[] {Color.argb(112, 42, 57, 83), Color.argb(30, 24, 34, 52), Color.TRANSPARENT},
                new float[] {0f, 0.52f, 1f}, Shader.TileMode.CLAMP));

        float topArcX = width * 1.14f;
        float topArcY = -width * 0.39f;
        float topArcRadius = width * 0.67f;
        topArcPaint.setShader(new RadialGradient(width * 0.72f, -width * 0.04f,
                width * 0.76f,
                new int[] {Color.rgb(43, 59, 86), Color.rgb(24, 35, 55), Color.rgb(11, 17, 28)},
                new float[] {0f, 0.58f, 1f}, Shader.TileMode.CLAMP));
        topArcPaint.setAlpha(205);
        topArcStrokePaint.setShader(null);
        topArcStrokePaint.setColor(Color.argb(86, 69, 87, 119));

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

        float top = Math.max(safeInsetTop, dp(5f)) + dp(14.5f);
        statusRadius = dp(19f);
        statusCenterX = safeInsetLeft + dp(24f) + statusRadius;
        statusCenterY = top + dp(25f);
        statusTextX = statusCenterX + statusRadius + dp(10.5f);
        statusTitleBaseline = top + dp(20f);
        addressBaseline = top + dp(40f);

        settingsRadius = dp(19f);
        powerRadius = settingsRadius;
        TopToolLayout toolLayout = TopToolLayout.create(width, safeInsetRight, density,
                settingsRadius, batteryTextPaint.measureText("100%"));
        settingsCenterX = toolLayout.settingsCenterX;
        settingsCenterY = statusCenterY;
        powerCenterX = toolLayout.powerCenterX;
        powerCenterY = statusCenterY;
        batteryTextX = toolLayout.percentTextX;
        batteryTextBaseline = statusCenterY
                - (batteryTextPaint.ascent() + batteryTextPaint.descent()) * 0.5f;
        float batteryHalfHeight = dp(6f);
        batteryBody.set(toolLayout.batteryBodyLeft, statusCenterY - batteryHalfHeight,
                toolLayout.batteryBodyRight, statusCenterY + batteryHalfHeight);
        batteryTerminal.set(batteryBody.right + dp(1.5f), statusCenterY - dp(3f),
                batteryBody.right + dp(3.5f), statusCenterY + dp(3f));
        updateBatteryFillGeometry();
        wifiOuterArc.set(statusCenterX - dp(13f), statusCenterY - dp(11.5f),
                statusCenterX + dp(13f), statusCenterY + dp(11.5f));
        wifiInnerArc.set(statusCenterX - dp(8f), statusCenterY - dp(5f),
                statusCenterX + dp(8f), statusCenterY + dp(8.5f));
        wifiDotY = statusCenterY + dp(9.5f);
        wifiDotRadius = dp(2.6f);
        statusGlowRadius = dp(32f);
        statusGlowPaint.setShader(new RadialGradient(statusCenterX, statusCenterY, statusGlowRadius,
                Color.argb(76, 20, 224, 154), Color.TRANSPARENT, Shader.TileMode.CLAMP));

        prepareGearPath(settingsCenterX, settingsCenterY, dp(9.6f), dp(7.3f));
        gearHoleRadius = dp(3.7f);
        float powerIconRadius = dp(8f);
        powerIconArc.set(powerCenterX - powerIconRadius, powerCenterY - powerIconRadius,
                powerCenterX + powerIconRadius, powerCenterY + powerIconRadius);
        powerLineTop = powerCenterY - dp(10f);

        topArcGeometryX = topArcX;
        topArcGeometryY = topArcY;
        topArcGeometryRadius = topArcRadius;
    }

    private float topArcGeometryX;
    private float topArcGeometryY;
    private float topArcGeometryRadius;

    private void prepareGearPath(float centerX, float centerY, float outerRadius, float innerRadius) {
        gearPath.reset();
        for (int i = 0; i < 48; i++) {
            double angle = -Math.PI / 2.0 + i * Math.PI * 2.0 / 48.0;
            int toothPhase = i % 6;
            float radius = toothPhase == 2 || toothPhase == 3 ? outerRadius : innerRadius;
            float x = centerX + (float) Math.cos(angle) * radius;
            float y = centerY + (float) Math.sin(angle) * radius;
            if (i == 0) gearPath.moveTo(x, y); else gearPath.lineTo(x, y);
        }
        gearPath.close();
    }

    void setConnection(String address) {
        if (java.util.Objects.equals(receiverAddress, address)) return;
        receiverAddress = address;
        updateContentDescription();
        invalidate();
    }

    private void updateContentDescription() {
        String description = ConnectionDisplay.title(receiverAddress) + " " + ConnectionDisplay.address(receiverAddress);
        setContentDescription(description);
    }

    void setInputHealth(InputHealthStatus value) {
        if (inputHealth.equals(value)) return;
        inputHealth = value;
        android.util.Log.i("RightpadHealth", "input=" + value.input() + " xbox=" + value.xbox() + " config=" + value.config());
        invalidate();
    }

    private float drawHealthItem(Canvas canvas, String label, InputHealthStatus.Health health, float x, float baseline) {
        healthDotPaint.setColor(switch (health) {
            case GOOD -> Color.rgb(0, 240, 181);
            case PENDING -> Color.rgb(198, 168, 93);
            case ERROR -> Color.rgb(211, 106, 104);
            case OFFLINE -> Color.rgb(100, 111, 132);
        });
        canvas.drawText(label, x, baseline, healthTextPaint);
        float dotX = x + healthTextPaint.measureText(label) + dp(5f);
        canvas.drawCircle(dotX, baseline + (healthTextPaint.ascent() + healthTextPaint.descent()) / 2f,
                dp(2f), healthDotPaint);
        return dotX + dp(12f);
    }

    void setBatteryLevel(int level, int scale) {
        int nextPercent = BatteryDisplay.percent(level, scale);
        if (batteryPercent == nextPercent) return;
        batteryPercent = nextPercent;
        batteryText = BatteryDisplay.text(nextPercent);
        switch (BatteryDisplay.colorBand(nextPercent)) {
            case BatteryDisplay.COLOR_LOW:
                batteryFillPaint.setColor(Color.rgb(211, 106, 104));
                break;
            case BatteryDisplay.COLOR_MEDIUM:
                batteryFillPaint.setColor(Color.rgb(198, 168, 93));
                break;
            default:
                batteryFillPaint.setColor(Color.rgb(0, 240, 181));
                break;
        }
        updateBatteryFillGeometry();
        invalidate();
    }

    private void updateBatteryFillGeometry() {
        float inset = dp(2f);
        float availableWidth = Math.max(0f, batteryBody.width() - inset * 2f);
        float fraction = batteryPercent == BatteryDisplay.UNKNOWN_PERCENT
                ? 0f : batteryPercent / 100f;
        batteryFill.set(batteryBody.left + inset, batteryBody.top + inset,
                batteryBody.left + inset + availableWidth * fraction, batteryBody.bottom - inset);
    }

    @Override
    protected void onDraw(Canvas canvas) {
        super.onDraw(canvas);
        canvas.drawRect(0f, 0f, getWidth(), getHeight(), backgroundPaint);
        canvas.drawRect(0f, 0f, getWidth(), getHeight(), ambientPaint);
        canvas.drawCircle(topArcGeometryX, topArcGeometryY, topArcGeometryRadius, topArcPaint);
        canvas.drawCircle(topArcGeometryX, topArcGeometryY, topArcGeometryRadius, topArcStrokePaint);
        canvas.drawPath(bottomBackPath, bottomBackPaint);
        canvas.drawPath(bottomMiddlePath, bottomMiddlePaint);
        canvas.drawPath(bottomFrontPath, bottomFrontPaint);

        canvas.drawCircle(statusCenterX, statusCenterY, statusGlowRadius, statusGlowPaint);
        canvas.drawCircle(statusCenterX, statusCenterY, statusRadius, statusFillPaint);
        canvas.drawCircle(statusCenterX, statusCenterY, statusRadius, statusStrokePaint);
        canvas.drawArc(wifiOuterArc, 205f, 130f, false, wifiPaint);
        canvas.drawArc(wifiInnerArc, 210f, 120f, false, wifiPaint);
        canvas.drawCircle(statusCenterX, wifiDotY, wifiDotRadius, wifiPaint);

        canvas.drawText(ConnectionDisplay.title(receiverAddress),
                statusTextX, statusTitleBaseline, statusTextPaint);
        canvas.drawText(ConnectionDisplay.address(receiverAddress), statusTextX, addressBaseline, addressTextPaint);
        float healthBaseline = addressBaseline + dp(17f);
        float healthX = drawHealthItem(canvas, "INPUT", inputHealth.input(), statusTextX, healthBaseline);
        healthX = drawHealthItem(canvas, "XBOX", inputHealth.xbox(), healthX, healthBaseline);
        drawHealthItem(canvas, "CONFIG", inputHealth.config(), healthX, healthBaseline);

        canvas.drawRoundRect(batteryBody, dp(2f), dp(2f), batteryOutlinePaint);
        canvas.drawRoundRect(batteryTerminal, dp(1f), dp(1f), batteryTerminalPaint);
        if (batteryFill.width() > 0f) {
            canvas.drawRoundRect(batteryFill, dp(1f), dp(1f), batteryFillPaint);
        }
        canvas.drawText(batteryText, batteryTextX, batteryTextBaseline, batteryTextPaint);

        canvas.drawCircle(settingsCenterX, settingsCenterY, settingsRadius, settingsFillPaint);
        canvas.drawCircle(settingsCenterX, settingsCenterY, settingsRadius, settingsStrokePaint);
        canvas.drawPath(gearPath, gearPaint);
        canvas.drawCircle(settingsCenterX, settingsCenterY, gearHoleRadius, gearPaint);
        canvas.drawCircle(powerCenterX, powerCenterY, powerRadius, powerFillPaint);
        canvas.drawArc(powerIconArc, -44f, 268f, false, powerIconPaint);
        canvas.drawLine(powerCenterX, powerLineTop, powerCenterX, powerCenterY - dp(1f),
                powerIconPaint);
        controls.draw(canvas, router.profile());
    }

    private float dp(float value) {
        return value * density;
    }

    private float sp(float value) {
        return value * scaledDensity;
    }

    void setInputModal(boolean modal) {
        stopCapture("input_mode_changed");
        inputModal = modal;
    }

    @SuppressLint("ClickableViewAccessibility")
    @Override
    public boolean onTouchEvent(MotionEvent event) {
        if (event.getActionMasked() == MotionEvent.ACTION_DOWN) {beforeRemoteDown.run();refreshModeGeometry(false);}
        int action = event.getActionMasked();
        if (controls.editing()) {
            controls.editTouch(event);
            return true;
        }
        if (inputModal) return true;
        if (action == MotionEvent.ACTION_DOWN) {
            if(reservedContact && event.getDownTime()<=modeDownTime) return true;
            if (event.getPointerCount() != 1) { stopCapture("new_down"); return true; }
            boolean settings = settingsGesture.onDown(event.getX(), event.getY(), event.getEventTime(),
                    settingsCenterX, settingsCenterY, settingsRadius);
            boolean power = powerGesture.onDown(event.getX(), event.getY(), event.getEventTime(),
                    powerCenterX, powerCenterY, powerRadius);
            boolean reserved = !settings && !power && ScreenControlRouter.MODE_ID.equals(
                    ScreenControlRouter.controlAt(event.getX(), event.getY(), controls.rects()));
            // An idle reserved contact must not emit even a safety Neutral or cancel an X/B tap pulse.
            // Replacing a live input owner still follows the existing lifecycle cancellation.
            if (!reserved || (router.owner() != ScreenControlRouter.Owner.NONE && router.owner() != ScreenControlRouter.Owner.MODE)
                    || activePointerId != MotionEvent.INVALID_POINTER_ID) {
                stopCapture("new_down");
                settings = settingsGesture.onDown(event.getX(), event.getY(), event.getEventTime(),
                        settingsCenterX, settingsCenterY, settingsRadius);
                power = powerGesture.onDown(event.getX(), event.getY(), event.getEventTime(),
                        powerCenterX, powerCenterY, powerRadius);
            }
            ScreenControlRouter.Owner owner = router.down(event.getX(), event.getY(), event.getPointerId(0),
                    settings, power, udpSender.canCapture() && event.getToolType(0) == MotionEvent.TOOL_TYPE_FINGER,
                    controls.rects());
            reservedContact = owner == ScreenControlRouter.Owner.MODE;
            if (reservedContact) {
                modeDownTime = event.getDownTime();
                if (udpSender.modeDown(event.getX(),event.getY()))
                    controls.feedback.emit(ScreenControlFeedback.Event.PRESS, ScreenControlFeedback.Style.STRONG_ONE_SHOT);
            }
            if (owner == ScreenControlRouter.Owner.SCREEN_CONTROL) {
                controls.down(router.controlId(), event);
            } else if (owner == ScreenControlRouter.Owner.MOUSE) {
                // Fixed acquisition policy for admitted Touchpad contacts in both M and C.
                unbufferedDispatchRequests++;
                lastUnbufferedEventIdentity = System.identityHashCode(event);
                requestUnbufferedDispatch(event);
                sessionId++;
                activePointerId = event.getPointerId(0);
                captureEvent(event, 0, TouchSample.Action.DOWN);
            }
            return true;
        }

        if (reservedContact) {
            if (action == MotionEvent.ACTION_CANCEL) {udpSender.modeCancel();router.cancel();}
            else if (router.owner()!=ScreenControlRouter.Owner.MODE) return true; // Completed contact: orphan UP/MOVE cannot cancel a toggle.
            else if (!router.accepts(event.getPointerCount(), event.getPointerId(0), action == MotionEvent.ACTION_POINTER_DOWN)) udpSender.modeCancel();
            else if(action == MotionEvent.ACTION_MOVE || action == MotionEvent.ACTION_UP) {
                udpSender.modeBeginEvent();
                for(int i=0;i<event.getHistorySize();i++) udpSender.modeSample(event.getHistoricalX(i),event.getHistoricalY(i),action==MotionEvent.ACTION_MOVE);
                udpSender.modeSample(event.getX(),event.getY(),action==MotionEvent.ACTION_MOVE);
                if(action==MotionEvent.ACTION_MOVE && udpSender.modeEventHint())
                    controls.feedback.emit(ScreenControlFeedback.Event.DIRECTION_COMMIT,ScreenControlFeedback.Style.STRONG_ONE_SHOT);
                if(action==MotionEvent.ACTION_UP && router.modeUp(event.getPointerCount(),event.getPointerId(0))) udpSender.modeUp();
            }
            return true;
        }
        if (action == MotionEvent.ACTION_CANCEL) {
            if (activePointerId != MotionEvent.INVALID_POINTER_ID) {
                int index = event.findPointerIndex(activePointerId);
                if (index >= 0) captureEvent(event, index, TouchSample.Action.CANCEL);
            }
            stopCapture("cancelled");
            return true;
        }
        if (!router.accepts(event.getPointerCount(), event.getPointerId(0),
                action == MotionEvent.ACTION_POINTER_DOWN)) {
            stopCapture("multiple_or_missing_pointer");
            return true;
        }
        ScreenControlRouter.Owner owner = router.owner();
        if (owner == ScreenControlRouter.Owner.SETTINGS || owner == ScreenControlRouter.Owner.POWER) {
            boolean settings = owner == ScreenControlRouter.Owner.SETTINGS;
            PowerGestureTracker tracker = settings ? settingsGesture : powerGesture;
            for (int i = 0; i < event.getHistorySize(); i++) {
                tracker.onMove(event.getHistoricalX(i), event.getHistoricalY(i), dp(8));
            }
            tracker.onMove(event.getX(), event.getY(), dp(8));
            if (action == MotionEvent.ACTION_UP) {
                boolean activate = tracker.onUp(event.getX(), event.getY(), event.getEventTime(),
                        settings ? settingsCenterX : powerCenterX, settings ? settingsCenterY : powerCenterY,
                        settings ? settingsRadius : powerRadius, 300);
                router.cancel();
                if (activate) { if (settings) requestSettings.run(); else requestExit.run(); }
            }
            return true;
        }
        if (owner == ScreenControlRouter.Owner.SCREEN_CONTROL) {
            controls.touch(router.controlId(), event);
            if (action == MotionEvent.ACTION_UP) router.cancel();
            return true;
        }
        if (owner != ScreenControlRouter.Owner.MOUSE || activePointerId == MotionEvent.INVALID_POINTER_ID) return true;
        int pointerIndex = event.findPointerIndex(activePointerId);
        switch (action) {
            case MotionEvent.ACTION_MOVE:
                captureEvent(event, pointerIndex, TouchSample.Action.MOVE);
                break;
            case MotionEvent.ACTION_UP:
                captureEvent(event, pointerIndex, TouchSample.Action.UP);
                activePointerId = MotionEvent.INVALID_POINTER_ID;
                router.cancel();
                break;
            default:
                break;
        }
        return true;
    }

    void stopCapture(String reason) {
        if(!"new_down".equals(reason) || router.owner()==ScreenControlRouter.Owner.MODE) udpSender.modeCancel();
        reservedContact = false;
        controls.cancel();
        router.cancel();
        powerGesture.onCancel();
        settingsGesture.onCancel();
        if (activePointerId != MotionEvent.INVALID_POINTER_ID) {
            udpSender.cancelTouch();
            logger.logInterruption(sessionId, activePointerId, reason);
            activePointerId = MotionEvent.INVALID_POINTER_ID;
        }
        if (diagnostics != null && ("view_detached".equals(reason) || "input_mode_changed".equals(reason)))
            diagnostics.stop(reason);
    }

    @Override
    protected void onDetachedFromWindow() {
        stopCapture("view_detached");
        super.onDetachedFromWindow();
    }

    // MainActivity constructs the right-hand capture view only on API 34+.
    @SuppressLint("NewApi")
    private void captureEvent(MotionEvent event, int pointerIndex, TouchSample.Action action) {
        int historySize = action == TouchSample.Action.MOVE ? event.getHistorySize() : 0;
        TouchSample[] samples = new TouchSample[historySize + 1];
        for (int i = 0; i < historySize; i++) {
            samples[i] = new TouchSample(event.getHistoricalX(pointerIndex, i),
                    event.getHistoricalY(pointerIndex, i), event.getHistoricalEventTimeNanos(i),
                    action, activePointerId, sessionId, true);
        }
        samples[historySize] = new TouchSample(event.getX(pointerIndex), event.getY(pointerIndex),
                event.getEventTimeNanos(), action, activePointerId, sessionId, false);
        // Raw CANCEL is diagnostic only; stopCapture submits the distinct reliable barrier.
        if (action != TouchSample.Action.CANCEL) udpSender.submit(samples);
        if (diagnostics != null && diagnostics.active()) diagnostics.samples(samples, event.getHistorySize());
    }
}
