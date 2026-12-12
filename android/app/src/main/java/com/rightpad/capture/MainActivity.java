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
    private HandRole role;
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
    private enum RightState { PAUSED, SEARCHING, CONNECTED, CLOSED }
    private RightState rightState = RightState.PAUSED;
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
        var preferences = getPreferences(MODE_PRIVATE);
        Boolean savedLeft = preferences.contains("leftHand") ? preferences.getBoolean("leftHand", false) : null;
        role = HandRole.onStartup(Build.VERSION.SDK_INT, savedLeft,
                new java.io.File(getFilesDir(), "screen-controls.properties").exists());
        switch (role) {
            case LEFT_ONLY, LEFT -> leftScreen = new LeftHandScreen(this,
                    role == HandRole.LEFT_ONLY ? null : () -> selectHand(false));
            case CHOOSE -> showHandChooser();
            case RIGHT -> createRightHand(savedInstanceState);
        }
    }

    // Do not start discovery or announce a sender until the user has chosen a hand.
    private void showHandChooser() {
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
    }

    private void createRightHand(Bundle savedInstanceState) {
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
        configureFeedback();
        discovery = new ReceiverDiscoveryClient(this, this::receiverChanged);
    }

    private void configureFeedback() {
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
            syncReceiverFeedback();
        });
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
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        if (role == HandRole.CHOOSE || rightState == RightState.CLOSED) return;
        if (!batteryReceiverRegistered) {
            Intent stickyBattery = Build.VERSION.SDK_INT >= 33
                    ? registerReceiver(batteryReceiver, batteryFilter, Context.RECEIVER_NOT_EXPORTED)
                    : registerReceiver(batteryReceiver, batteryFilter);
            batteryReceiverRegistered = true;
            updateBattery(stickyBattery);
        }
        if (leftScreen != null) { leftScreen.resume(); return; }
        if (rightState == RightState.PAUSED) {
            rightState = RightState.SEARCHING;
            discovery.setForeground(true);
        }
    }

    @Override
    public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) applyImmersiveMode();
    }

    @Override
    protected void onPause() {
        getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        if (batteryReceiverRegistered) {
            unregisterReceiver(batteryReceiver);
            batteryReceiverRegistered = false;
        }
        if (leftScreen != null) leftScreen.pause();
        else if (rightState == RightState.CONNECTED || rightState == RightState.SEARCHING) {
            rightState = RightState.PAUSED;
            if (diagnostics != null) diagnostics.stop("activity_paused");
            discovery.setForeground(false);
            remoteLayout.abort();
            clearReceiverFeedback();
            captureView.setConnection(null);
            udpSender.setForeground(false);
            captureView.stopCapture("activity_paused");
        }
        super.onPause();
    }

    @Override
    protected void onDestroy() {
        if (leftScreen != null) leftScreen.close();
        else if (role == HandRole.RIGHT && rightState != RightState.CLOSED) {
            if (diagnostics != null) diagnostics.stop("activity_destroyed");
            closeRightHand("activity_destroyed");
        }
        super.onDestroy();
    }

    private void closeRightHand(String reason) {
        boolean paused = rightState == RightState.PAUSED;
        rightState = RightState.CLOSED;
        closeEditor();
        healthUi.removeCallbacks(expireHealth);
        if (!paused) {
            remoteLayout.abort();
            captureView.stopCapture(reason);
        }
        haptics.close();
        discovery.close();
        udpSender.close();
    }

    private void receiverChanged(java.net.InetSocketAddress target, String id) {
        if (rightState == RightState.PAUSED || rightState == RightState.CLOSED) return;
        boolean changed = !java.util.Objects.equals(receiverTarget, target)
                || !java.util.Objects.equals(receiverId, id);
        boolean connected = rightState == RightState.CONNECTED;
        boolean enable = target != null;
        if (!changed && connected == enable) return;
        if (changed) {
            // Initial discovery is part of startup; subsequent target loss/replacement fences diagnostics.
            if (receiverTarget != null && diagnostics != null) diagnostics.stop("receiver_changed");
            remoteLayout.abort();
            clearReceiverFeedback();
            captureView.stopCapture("receiver_changed");
            udpSender.setTarget(target);
            captureView.controls.config.reset();
            receiverTarget = target;
            receiverId = id;
        }
        if (connected != enable) udpSender.setForeground(enable);
        rightState = enable ? RightState.CONNECTED : RightState.SEARCHING;
        captureView.setConnection(enable ? target.getAddress().getHostAddress() : null);
        syncReceiverFeedback();
    }

    private void clearReceiverFeedback() {
        healthUi.removeCallbacks(expireHealth);
        health.configure(false, 0);
        haptics.setActive(null, 0);
        refreshHealth();
    }

    private void syncReceiverFeedback() {
        // A cancellation timeout can rotate the run before the first post-resume OFFER.
        // The retained address alone must never reactivate the feedback listener.
        if (rightState != RightState.CONNECTED) return;
        long run = udpSender.getSenderRunId();
        haptics.setActive(receiverTarget.getAddress(), run);
        health.configure(true, run);
        refreshHealth();
    }

    private void refreshHealth() {
        captureView.setInputHealth(health.display(captureView.controls.config, System.nanoTime()));
    }

    private void exit() {
        if (rightState == RightState.CLOSED) return;
        if (diagnostics != null) diagnostics.stop("power_exit");
        closeRightHand("power_exit");
        finishAndRemoveTask();
    }

    private void enterInputModal() {
        remoteLayout.abort();
        captureView.setInputModal(true);
    }

    private void confirmSwitchToLeft() {
        enterInputModal();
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
        enterInputModal();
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
        enterInputModal();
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
