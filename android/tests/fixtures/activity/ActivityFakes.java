package com.rightpad.capture;

import java.io.File;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.util.function.BiConsumer;
import java.util.function.Consumer;

// Only MainActivity and HandRole are under test. No Android runtime, network, timers or user files.
class Context {
    static final int RECEIVER_NOT_EXPORTED = 4, MODE_PRIVATE = 0, INPUT_METHOD_SERVICE = 1;
}
class Activity extends Context {
    Boolean left;
    boolean awake, finished, backRegistered;
    int registrations, batteryQueries;
    ReceiverDiscoveryClient discoveryFake;
    LeftHandScreen leftFake;
    TouchCaptureView view;
    void onCreate(Bundle state) {}
    void onResume() {}
    void onPause() {}
    void onDestroy() {}
    public void onWindowFocusChanged(boolean focus) {}
    public void onBackPressed() {}
    void finishAndRemoveTask() { finished = true; }
    void recreate() {}
    Window getWindow() { return new Window(this); }
    File getFilesDir() { return new File("activity-empty-files"); }
    Object getSystemService(int service) { return new InputMethodManager(); }
    void setContentView(Object content) {}
    Activity getPreferences(int mode) { return this; }
    boolean contains(String key) { return left != null; }
    boolean getBoolean(String key, boolean fallback) { return left; }
    Activity edit() { return this; }
    Activity putBoolean(String key, boolean value) { left = value; return this; }
    void apply() {}
    Intent getIntent() { return new Intent(); }
    Intent registerReceiver(BroadcastReceiver receiver, IntentFilter filter, int... flags) {
        if (receiver != null) registrations++;
        batteryQueries++;
        return new Intent();
    }
    void unregisterReceiver(BroadcastReceiver receiver) { registrations--; }
}
class Intent {
    static final String ACTION_BATTERY_CHANGED = "battery";
    boolean getBooleanExtra(String key, boolean fallback) { return fallback; }
    int getIntExtra(String key, int fallback) { return fallback; }
    void removeExtra(String key) {}
}
record IntentFilter(String action) {}
abstract class BroadcastReceiver { abstract void onReceive(Context context, Intent intent); }
class BatteryManager { static final String EXTRA_LEVEL = "level", EXTRA_SCALE = "scale"; }
class Build { static class VERSION { static int SDK_INT; } }
class Bundle {}
@interface SuppressLint { String value(); }
class Log { static void i(String tag, String value) {} }
class Looper { static Looper getMainLooper() { return new Looper(); } }
record Handler(Looper looper) {
    void removeCallbacks(Runnable task) {}
    void postDelayed(Runnable task, long delay) {}
}
class WindowManager {
    static class LayoutParams {
        static final int FLAG_KEEP_SCREEN_ON = 128, SOFT_INPUT_ADJUST_NOTHING = 48,
                LAYOUT_IN_DISPLAY_CUTOUT_MODE_ALWAYS = 3;
        int layoutInDisplayCutoutMode;
    }
}
record Window(Activity owner) {
    void addFlags(int flags) { if ((flags & WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON) != 0) owner.awake = true; }
    void clearFlags(int flags) { if ((flags & WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON) != 0) owner.awake = false; }
    void setSoftInputMode(int mode) {}
    void setDecorFitsSystemWindows(boolean value) {}
    void setStatusBarContrastEnforced(boolean value) {}
    void setNavigationBarContrastEnforced(boolean value) {}
    WindowManager.LayoutParams getAttributes() { return new WindowManager.LayoutParams(); }
    void setAttributes(WindowManager.LayoutParams params) {}
    Window getDecorView() { return this; }
    WindowInsetsController getWindowInsetsController() { return null; }
}
class WindowInsetsController {
    static final int APPEARANCE_LIGHT_STATUS_BARS = 1, APPEARANCE_LIGHT_NAVIGATION_BARS = 2,
            BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE = 3;
    void setSystemBarsAppearance(int flags, int mask) {}
    void setSystemBarsBehavior(int flags) {}
    void hide(int types) {}
}
class WindowInsets { static class Type { static int statusBars() { return 1; } static int navigationBars() { return 2; } } }
class Gravity { static final int CENTER = 1, BOTTOM = 2; }
class ViewGroup { static class LayoutParams { static final int MATCH_PARENT = -1, WRAP_CONTENT = -2; } }
record FrameLayout(Activity owner) {
    record LayoutParams(int width, int height, int gravity) {}
    void addView(Object child, LayoutParams... params) {}
    void removeView(Object child) {}
}
record LinearLayout(Activity owner) {
    static final int VERTICAL = 1;
    void setOrientation(int orientation) {}
    void setGravity(int gravity) {}
    void addView(Button button) {}
}
record Button(Activity owner) {
    void setText(String text) {}
    void setOnClickListener(Consumer<Button> action) {}
}
class AlertDialog {
    static BiConsumer<Object,Integer> items;
    static class Builder {
        Builder(Activity activity) {}
        Builder setTitle(String title) { return this; }
        Builder setMessage(String message) { return this; }
        Builder setNegativeButton(String text, BiConsumer<Object,Integer> listener) { return this; }
        Builder setPositiveButton(String text, BiConsumer<Object,Integer> listener) { return this; }
        Builder setItems(String[] labels, BiConsumer<Object,Integer> listener) { items = listener; return this; }
        AlertDialog create() { return new AlertDialog(); }
    }
    void setOnDismissListener(Consumer<Object> listener) {}
    void show() {}
}
class InputMethodManager { void hideSoftInputFromWindow(Object token, int flags) {} }
class BackRegistration {
    static Runnable register(Activity owner, Runnable callback) {
        owner.backRegistered = true;
        return () -> owner.backRegistered = false;
    }
}
record ScreenControlEditorPanel(Activity owner, Controls controls, TouchCaptureView view, Runnable close) {
    Object getWindowToken() { return null; }
}
class LeftHandScreen {
    boolean active, closed;
    final Runnable switchHand;
    LeftHandScreen(Activity owner, Runnable switchHand) { owner.leftFake = this; this.switchHand = switchHand; }
    void resume() { active = true; }
    void pause() { active = false; }
    void close() { closed = true; }
    void setBatteryLevel(int level, int scale) {}
    void showMenu() {}
}
class ReceiverDiscoveryClient {
    boolean enabled;
    int closes;
    final BiConsumer<InetSocketAddress,String> offer;
    ReceiverDiscoveryClient(Activity owner, BiConsumer<InetSocketAddress,String> listener) {
        owner.discoveryFake = this;
        offer = listener;
    }
    void setForeground(boolean value) { enabled = value; }
    void setBattery(int level, int scale) {}
    void close() { enabled = false; closes++; }
}
class UdpTouchSender {
    long run;
    int closes;
    boolean enabled;
    Runnable resync;
    void setDiagnostics(TouchDiagnostics diagnostics) {}
    void enableControlRequests() {}
    void knownControlConfig(long epoch, long revision) {}
    void setUpObserver(Runnable observer) {}
    void setResyncObserver(Runnable observer) { resync = observer; }
    void modeReply() {}
    void drivingQuery() {}
    void cancelReply() {}
    void setTarget(InetSocketAddress target) { run++; }
    void setForeground(boolean value) { enabled = value; }
    long getSenderRunId() { return run; }
    void close() { enabled = false; closes++; }
}
class TouchCaptureView {
    final Controls controls = new Controls();
    final UdpTouchSender sender;
    final Runnable exit, settings;
    boolean healthyRoute;
    String address;
    TouchCaptureView(Activity activity, TouchDiagnostics diagnostics, UdpTouchSender sender,
                     Runnable exit, Runnable settings, Runnable switchHand) {
        activity.view = this;
        this.sender = sender;
        this.exit = exit;
        this.settings = settings;
    }
    void setInputHealth(boolean connected) { healthyRoute = connected; }
    void setConnection(String value) { address = value; }
    void setBatteryLevel(int level, int scale) {}
    void performClickHaptic() {}
    void stopCapture(String reason) {}
    void setInputModal(boolean value) {}
    void invalidate() {}
}
class Controls {
    Runnable boundsChanged, draftChanged;
    final Controls layout = this, config = this;
    boolean editing;
    boolean editing() { return editing; }
    void begin() { editing = true; }
    void cancel() { editing = false; }
    void reset() {}
    boolean accept(Object snapshot) { return false; }
}
class TouchDiagnostics {
    static final String EXTRA = "diagnostics";
    static TouchDiagnostics start(boolean enabled, File directory) { throw new AssertionError("unexpected diagnostics"); }
    void stop(String reason) {}
}
class HapticFeedbackListener {
    static HapticFeedbackListener last;
    record Snapshot(int version, long epoch, long revision, int records, int lrRecords) {}
    Runnable layouts, modes, driving, cancellations;
    boolean active;
    int updates, closes;
    long run;
    HapticFeedbackListener(Runnable click, Consumer<Snapshot> config, BiConsumer<Object,Long> health) { last = this; }
    void expectUp() {}
    void setActive(InetAddress address, long id) { updates++; active = address != null; run = id; }
    void close() { active = false; closes++; }
}
record RemoteLayoutBridge(TouchCaptureView view, UdpTouchSender sender) {
    void abort() {}
    void receive() {}
}
class InputHealthTracker {
    static final long STALE_NS = 1_500_000_000L;
    boolean active;
    void configure(boolean value, long run) { active = value; }
    boolean accept(Object snapshot, long receivedAt) { return false; }
    boolean display(Controls config, long now) { return active; }
}
