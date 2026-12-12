package com.rightpad.capture;

import android.os.SystemClock;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import static com.rightpad.capture.RemoteLayoutProtocol.*;

// Compiled separately with the real bridge, router, editor, codec and session.
final class UdpTouchSender {
    Message response;
    long getSenderRunId() { return 99; }
    boolean canCapture() { return true; }
    void submitLayout(byte[] bytes) { response = decode(bytes, bytes.length); }
}

final class TouchCaptureView {
    static final class Store {
        int writes;
        void save(Map<String,ControlRect> layout, int width, int height) { writes++; }
    }
    static final class Controls {
        final List<ScreenControlDefinition> definitions = ScreenControlDefinition.rightHand(1);
        final Store store = new Store();
        ScreenControlLayoutEditor layout;
        long localLayoutRevision;
        boolean editing() { return layout.editing(); }
        Controls() {
            var initial = new LinkedHashMap<String,ControlRect>();
            for (var d : definitions) initial.put(d.id, d.defaultRect(1000, 2000));
            layout = new ScreenControlLayoutEditor(definitions, initial, 1000, 2000);
        }
    }
    final Controls controls = new Controls();
    final ScreenControlRouter router = new ScreenControlRouter();
    Runnable beforeRemoteDown, remoteGeometryChanged, scheduled;
    int stops, geometryUpdates;
    int getWidth() { return 1000; }
    int getHeight() { return 2000; }
    List<Item> remoteTools() { return List.of(new Item("settings","Settings",1,new ControlRect(800,20,40,40))); }
    boolean modeLayoutAllowed(ControlRect r) { return r != null; }
    boolean remoteIdle() { return !controls.editing() && router.owner() == ScreenControlRouter.Owner.NONE; }
    void stopCapture(String reason) { stops++; router.cancel(); }
    void refreshModeGeometry(boolean boundary) { geometryUpdates++; }
    void invalidate() { }
    void postDelayed(Runnable wake, long delay) { scheduled = wake; }
    void removeCallbacks(Runnable wake) { if (scheduled == wake) scheduled = null; }
}

public final class RemoteLayoutBridgeTests {
    private final TouchCaptureView view = new TouchCaptureView();
    private final UdpTouchSender sender = new UdpTouchSender();
    private final RemoteLayoutBridge bridge = new RemoteLayoutBridge(view, sender);
    private final String b = "xbox.b.slide";
    private static void check(boolean ok, String label) { if (!ok) throw new AssertionError(label); }
    private Message send(Message m) {
        bridge.receive(encode(m));
        return sender.response;
    }
    private Message command(int kind, long txn, List<Item> items) {
        Message s = bridge.session.snapshot(99,0,SystemClock.now,0);
        return new Message(kind,0,0,99,s.epoch(),s.revision(),s.geometry(),txn,1,0,0,0,1000,2000,items);
    }
    private int x() { return view.controls.layout.layout().get(b).x; }
    private void run() {
        view.remoteGeometryChanged.run();
        var original = view.controls.layout.layout();
        int oldX = x();
        var proposal = List.of(new Item(b,"B",0,new ControlRect(10,200,100,100)),
                new Item(ScreenControlRouter.MODE_ID,"M",0,original.get(ScreenControlRouter.MODE_ID)));
        var trial = command(TRY,1,proposal);
        var r = original.get(b);
        view.router.down(r.x+1,r.y+1,7,false,false,true,original);
        var waiting = send(trial);
        System.out.printf("held B: state=%d stops=%d owner=%s x=%d%n", waiting.state(),view.stops,view.router.owner(),x());
        check(waiting.state()==RemoteLayoutSession.WAITING && x()==oldX && b.equals(view.router.controlId()),
                "Try must observe actual contact before publication");
        send(trial);
        send(command(KEEP,99,List.of()));
        check(view.stops==0 && view.geometryUpdates==0 && view.router.accepts(1,7,false),
                "duplicate and rejected commands leave B alone");
        SystemClock.now = 500;
        view.router.cancel();
        view.scheduled.run();
        check(x()==10 && sender.response.remaining()==60000, "full trial starts on real idle");
        view.router.down(300,300,8,false,false,true,view.controls.layout.layout());
        send(trial);
        send(command(REVERT,1,List.of()));
        check(x()==oldX && view.router.owner()==ScreenControlRouter.Owner.MOUSE && view.stops==0,
                "restore changes rectangles without ending a mouse drag");
        send(command(TRY,2,proposal));
        SystemClock.now += 10000;
        view.scheduled.run();
        check(x()==oldX && sender.response.state()==RemoteLayoutSession.RESTORED && view.router.accepts(1,8,false),
                "busy timeout preserves original and held mouse");
        view.router.cancel();
        send(command(TRY,3,proposal));
        view.router.down(11,201,9,false,false,true,view.controls.layout.layout());
        SystemClock.now += 60000;
        view.scheduled.run();
        check(x()==oldX && b.equals(view.router.controlId()) && view.router.accepts(1,9,false),
                "expiry keeps trial B owner despite restored location");
        view.router.cancel();
        send(command(TRY,4,proposal));
        var keep = command(KEEP,4,List.of());
        view.router.down(300,300,10,false,false,true,view.controls.layout.layout());
        send(keep); send(keep); send(trial);
        check(view.controls.store.writes==1 && x()==10 && view.router.accepts(1,10,false) && view.stops==0,
                "Keep, duplicate Keep and stale Try preserve active mouse and write only once");
        System.out.println("PASS RemoteLayoutBridge held B, duplicate, reject, wait, restore, expiry and Keep");
    }
    public static void main(String[] args) { new RemoteLayoutBridgeTests().run(); }
}
