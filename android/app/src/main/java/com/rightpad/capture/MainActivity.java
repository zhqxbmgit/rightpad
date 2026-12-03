package com.rightpad.capture;

import android.app.Activity;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.os.BatteryManager;
import android.os.Bundle;
import android.os.Build;
import android.view.Window;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;

public final class MainActivity extends Activity {
    private LeftHandScreen leftScreen;
    private boolean choosingHand;
    private TouchCaptureView captureView;
    private android.widget.FrameLayout root;
    private ScreenControlEditorPanel editorPanel;
    private Runnable removeEditorBack;
    private TouchDiagnostics diagnostics;
    private UdpTouchSender udpSender;
    private ReceiverDiscoveryClient discovery;
    private HapticFeedbackListener haptics;
    private RemoteLayoutBridge remoteLayout;
    private final InputHealthTracker health = new InputHealthTracker();
    private final android.os.Handler healthUi = new android.os.Handler(android.os.Looper.getMainLooper());
    private final Runnable expireHealth = this::refreshHealth;
    private java.net.InetSocketAddress receiverTarget;
    private String receiverId;
    private boolean foreground;
    private boolean senderEnabled;
    private boolean batteryReceiverRegistered;
    private final IntentFilter batteryFilter = new IntentFilter(Intent.ACTION_BATTERY_CHANGED);
    private final BroadcastReceiver batteryReceiver = new BroadcastReceiver() {
        @Override
        public void onReceive(Context context, Intent intent) {
            updateBattery(intent);
        }
    };

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        configureEdgeToEdge();
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        var preferences = getPreferences(MODE_PRIVATE);
        Boolean savedLeft = preferences.contains("leftHand") ? preferences.getBoolean("leftHand", false) : null;
        HandRole role = HandRole.onStartup(Build.VERSION.SDK_INT, savedLeft,
                new java.io.File(getFilesDir(), "screen-controls.properties").exists());
        if (role == HandRole.LEFT_ONLY || role == HandRole.LEFT) {
            leftScreen = new LeftHandScreen(this, role == HandRole.LEFT_ONLY ? null : () -> selectHand(false));
            applyImmersiveMode();
            return;
        }
        // A new second phone must not announce itself as a right-hand sender before selection.
        // A phone with an existing right-hand layout keeps its working startup path on upgrade.
        if (role == HandRole.CHOOSE) {
            choosingHand = true;
            android.widget.LinearLayout choices = new android.widget.LinearLayout(this);
            choices.setOrientation(android.widget.LinearLayout.VERTICAL);
            choices.setGravity(android.view.Gravity.CENTER);
            for (boolean left : new boolean[] {true, false}) {
                android.widget.Button button = new android.widget.Button(this);
                button.setText(left ? "使用左手" : "使用右手");
                button.setOnClickListener(view -> selectHand(left));
                choices.addView(button);
            }
            setContentView(choices);
            return;
        }
        boolean diagnosticRequested = savedInstanceState == null
                && getIntent().getBooleanExtra(TouchDiagnostics.EXTRA, false);
        getIntent().removeExtra(TouchDiagnostics.EXTRA); // One launch only, never persistent.
        diagnostics = diagnosticRequested ? TouchDiagnostics.start(true, getFilesDir()) : null;
        udpSender = new UdpTouchSender();
        udpSender.setDiagnostics(diagnostics);
        captureView = new TouchCaptureView(this, diagnostics, udpSender,
                this::exit, this::showSettings, this::confirmSwitchToLeft);
        root = new android.widget.FrameLayout(this);
        root.addView(captureView);
        setContentView(root);
        remoteLayout = new RemoteLayoutBridge(captureView, udpSender);
        captureView.controls.boundsChanged = this::closeEditor;
        getWindow().setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_NOTHING);
        udpSender.enableControlRequests();
        haptics = new HapticFeedbackListener(captureView::performClickHaptic, snapshot -> {
            if (captureView.controls.config.accept(snapshot)) {
                // v1 can update B during deployment, but does not acknowledge a complete B+X config.
                udpSender.knownControlConfig(snapshot.version() == 2 ? snapshot.epoch() : 0,
                        snapshot.version() == 2 ? snapshot.revision() : 0);
                android.util.Log.i("RightpadControl", "config_accepted epoch=" + Long.toUnsignedString(snapshot.epoch(), 16)
                        + " revision=" + Long.toUnsignedString(snapshot.revision()) + " version=" + snapshot.version()
                        + " records=" + snapshot.records() + " lrRecords=" + snapshot.lrRecords());
                refreshHealth();
            }
        }, (snapshot, receivedAt) -> {
            if (health.accept(snapshot, receivedAt)) {
                refreshHealth();
                healthUi.removeCallbacks(expireHealth);
                long remaining = InputHealthTracker.STALE_NS - (System.nanoTime() - receivedAt);
                healthUi.postDelayed(expireHealth, Math.max(1, remaining / 1_000_000 + 1));
            }
        });
        udpSender.setUpObserver(haptics::expectUp);
        haptics.layouts = remoteLayout::receive;
        haptics.modes = udpSender::modeReply;
        haptics.driving = udpSender::drivingQuery;
        haptics.cancellations = udpSender::cancelReply;
        udpSender.setResyncObserver(() -> {
            captureView.stopCapture("touch_cancel_resync");
            remoteLayout.abort();
            captureView.controls.config.reset();
            haptics.setActive(foreground && receiverTarget!=null ? receiverTarget.getAddress() : null,udpSender.getSenderRunId());
            health.configure(foreground && receiverTarget!=null,udpSender.getSenderRunId());
            refreshHealth();
        });
        discovery = new ReceiverDiscoveryClient(this, this::receiverChanged);
        updateBattery(registerReceiver(null, batteryFilter));
        applyImmersiveMode();
    }

    private void configureEdgeToEdge() {
        Window window = getWindow();
        window.setDecorFitsSystemWindows(false);
        window.setStatusBarContrastEnforced(false);
        window.setNavigationBarContrastEnforced(false);
        WindowManager.LayoutParams attributes = window.getAttributes();
        attributes.layoutInDisplayCutoutMode =
                WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_ALWAYS;
        window.setAttributes(attributes);
    }

    private void selectHand(boolean left) {
        getPreferences(MODE_PRIVATE).edit().putBoolean("leftHand", left).apply();
        recreate();
    }

    // API 31/32 dispatch Back here. Modern Android has a registered platform callback.
    @android.annotation.SuppressLint("GestureBackNavigation")
    @Override public void onBackPressed() {
        if (leftScreen != null) leftScreen.showMenu();
        else super.onBackPressed();
    }

    private void applyImmersiveMode() {
        WindowInsetsController controller = getWindow().getDecorView().getWindowInsetsController();
        if (controller != null) {
            controller.setSystemBarsAppearance(0,
                    WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS
                            | WindowInsetsController.APPEARANCE_LIGHT_NAVIGATION_BARS);
            controller.setSystemBarsBehavior(
                    WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
            controller.hide(WindowInsets.Type.statusBars()
                    | WindowInsets.Type.navigationBars());
        }
    }

    @Override
    protected void onResume() {
        super.onResume();
        applyImmersiveMode();
        if (choosingHand) return;
        if (!batteryReceiverRegistered) {
            Intent stickyBattery = Build.VERSION.SDK_INT >= 33
                    ? registerReceiver(batteryReceiver, batteryFilter, Context.RECEIVER_NOT_EXPORTED)
                    : registerReceiver(batteryReceiver, batteryFilter);
            batteryReceiverRegistered = true;
            updateBattery(stickyBattery);
        }
        if (leftScreen != null) { leftScreen.resume(); return; }
        foreground = true;
        discovery.setForeground(true); // Resume input only after a fresh Wi-Fi OFFER confirms readiness.
    }

    @Override
    public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) applyImmersiveMode();
    }

    @Override
    protected void onPause() {
        if (choosingHand) { super.onPause(); return; }
        if (batteryReceiverRegistered) {
            unregisterReceiver(batteryReceiver);
            batteryReceiverRegistered = false;
        }
        if (leftScreen != null) { leftScreen.pause(); super.onPause(); return; }
        if (diagnostics != null) diagnostics.stop("activity_paused");
        remoteLayout.abort();
        foreground = false;
        healthUi.removeCallbacks(expireHealth);
        health.configure(false, 0);
        refreshHealth();
        haptics.setActive(null, 0);
        senderEnabled = false;
        captureView.setConnection(null);
        discovery.setForeground(false);
        udpSender.setForeground(false);
        captureView.stopCapture("activity_paused");
        super.onPause();
    }

    @Override
    protected void onDestroy() {
        if (choosingHand) { super.onDestroy(); return; }
        if (leftScreen != null) { leftScreen.close(); super.onDestroy(); return; }
        remoteLayout.abort();
        haptics.close();
        discovery.close();
        udpSender.close();
        if (diagnostics != null) diagnostics.stop("activity_destroyed");
        super.onDestroy();
    }

    private void receiverChanged(java.net.InetSocketAddress target, String id) {
        if (!foreground) return;
        if (!java.util.Objects.equals(receiverTarget, target) || !java.util.Objects.equals(receiverId, id)) {
            // Initial discovery is part of startup; subsequent target loss/replacement fences diagnostics.
            if (receiverTarget != null && diagnostics != null) diagnostics.stop("receiver_changed");
            remoteLayout.abort();
            health.configure(false, 0);
            healthUi.removeCallbacks(expireHealth);
            haptics.setActive(null, 0);
            captureView.stopCapture("receiver_changed");
            udpSender.setTarget(target);
            captureView.controls.config.reset();
            receiverTarget = target;
            receiverId = id;
        }
        boolean enable = target != null;
        if (senderEnabled != enable) {
            udpSender.setForeground(enable);
            senderEnabled = enable;
        }
        captureView.setConnection(target == null ? null : target.getAddress().getHostAddress());
        haptics.setActive(target == null ? null : target.getAddress(), udpSender.getSenderRunId());
        health.configure(target != null, udpSender.getSenderRunId());
        refreshHealth();
    }

    private void refreshHealth() {
        captureView.setInputHealth(health.display(captureView.controls.config, System.nanoTime()));
    }

    private void exit() {
        if (diagnostics != null) diagnostics.stop("power_exit");
        haptics.close();
        captureView.stopCapture("power_exit");
        discovery.close();
        udpSender.close();
        finishAndRemoveTask();
    }

    private void confirmSwitchToLeft() {
        remoteLayout.abort();
        captureView.setInputModal(true);
        android.app.AlertDialog dialog = new android.app.AlertDialog.Builder(this)
                .setTitle("切换为左手？")
                .setMessage("这部手机将进入左手整屏控制。按系统返回键可以切回右手。")
                .setNegativeButton("保持右手", null)
                .setPositiveButton("切换为左手", (d, which) -> selectHand(true))
                .create();
        dialog.setOnDismissListener(d -> captureView.setInputModal(false));
        dialog.show();
    }

    private void showSettings() {
        remoteLayout.abort();
        captureView.setInputModal(true);
        android.app.AlertDialog dialog = new android.app.AlertDialog.Builder(this)
                .setTitle("Settings")
                .setItems(new String[] {"Edit Controls Layout", "切换为左手"}, (d, which) -> {
                    if (which == 0) openEditor(); else selectHand(true);
                })
                .create();
        dialog.setOnDismissListener(d -> {
            if (editorPanel == null) captureView.setInputModal(false);
        });
        dialog.show();
    }

    private void openEditor() {
        remoteLayout.abort();
        captureView.setInputModal(true);
        captureView.controls.layout.begin();
        editorPanel = new ScreenControlEditorPanel(this, captureView.controls, captureView, this::closeEditor);
        android.widget.FrameLayout.LayoutParams p = new android.widget.FrameLayout.LayoutParams(
                android.view.ViewGroup.LayoutParams.MATCH_PARENT, android.view.ViewGroup.LayoutParams.WRAP_CONTENT,
                android.view.Gravity.BOTTOM);
        root.addView(editorPanel, p);
        removeEditorBack = BackRegistration.register(this, this::closeEditor);
        captureView.invalidate();
    }

    private void closeEditor() {
        if (editorPanel == null) return;
        if (captureView.controls.editing()) captureView.controls.layout.cancel();
        ((android.view.inputmethod.InputMethodManager) getSystemService(INPUT_METHOD_SERVICE))
                .hideSoftInputFromWindow(editorPanel.getWindowToken(), 0);
        root.removeView(editorPanel);
        removeEditorBack.run();
        removeEditorBack = null;
        editorPanel = null;
        captureView.controls.draftChanged = () -> { };
        captureView.setInputModal(false);
    }

    private void updateBattery(Intent intent) {
        int level = intent == null ? -1
                : intent.getIntExtra(BatteryManager.EXTRA_LEVEL, -1);
        int scale = intent == null ? 0
                : intent.getIntExtra(BatteryManager.EXTRA_SCALE, 0);
        if (leftScreen != null) leftScreen.setBatteryLevel(level, scale);
        else if (captureView != null) {
            captureView.setBatteryLevel(level, scale);
            discovery.setBattery(level, scale);
        }
    }
}
