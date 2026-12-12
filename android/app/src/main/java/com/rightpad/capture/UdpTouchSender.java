package com.rightpad.capture;

import android.util.Log;
import java.io.Closeable;
import java.io.IOException;
import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.InetSocketAddress;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.ThreadLocalRandom;
import java.util.concurrent.TimeUnit;

final class UdpTouchSender implements Closeable {
    interface UpObserver { void submitted(long runId, long sessionId, long sequence); }
    private UpObserver upObserver; // UI-thread raw packet identity notification; never a gesture decision.
    private volatile TouchDiagnostics diagnostics;
    void setDiagnostics(TouchDiagnostics value) { diagnostics = value; }
    private static final String TAG = "RightpadUdp";
    private static final int QUEUE_CAPACITY = 8;
    private static final class Route {
        final InetSocketAddress endpoint;
        final long runId = ThreadLocalRandom.current().nextLong();
        final byte[] heartbeatBytes = ProtocolV2Encoder.heartbeat(runId);
        boolean firstHeartbeat = true; // Accessed only under sendGate.
        Route(InetSocketAddress endpoint) { this.endpoint = endpoint; }
    }
    private static final class Pending {
        final Route route;
        final byte[] bytes;
        Pending(Route route, byte[] bytes) { this.route = route; this.bytes = bytes; }
    }
    private final ArrayBlockingQueue<Pending> pending = new ArrayBlockingQueue<>(QUEUE_CAPACITY);
    // Lifecycle and control edges share this gate. Touchpad and aiming MOVE never acquire it.
    // Completion of a transition guarantees no subsequent send can use the previous route.
    private final Object sendGate = new Object();
    private final Thread thread;
    private final Runnable beforeSendForTest;
    interface SendOperation { void send(DatagramSocket socket, DatagramPacket packet) throws IOException; }
    private final SendOperation sendOperation;
    private long heartbeatFailures;
    private long admissionAborts;
    private volatile TouchCancellation cancellation;
    private volatile boolean resyncRequired;
    private Pending retiredTouchCancel;
    private long activeDown = -1;
    // UP ends UI sampling immediately. Keep the release identity under touchEdgeGate
    // until a socket send succeeds or a newer ordinary DOWN supersedes it.
    private long pendingUpSession = -1;
    // The UI never waits for socket I/O to publish an ordinary DOWN or UP.
    private final Object touchEdgeGate = new Object();
    private volatile DrivingContactProtocol.Edge drivingEdge = DrivingContactProtocol.EMPTY;
    private DrivingContactProtocol.Query drivingQuery;
    void drivingQuery(DrivingContactProtocol.Query query) {
        synchronized (sendGate) {
            if (!canCapture() || query.run() != route.runId) return;
            drivingQuery = query;
        }
        thread.interrupt();
    }
    private volatile long cancelledThrough = -1;
    private final android.os.Handler resyncUi = new android.os.Handler(android.os.Looper.getMainLooper());
    private Runnable resyncObserver = () -> { };
    void setResyncObserver(Runnable observer) { resyncObserver=observer; }
    void cancelReply(TouchCancellation.Ack ack) {
        synchronized(sendGate) {
            if (!closed && !closing && !resyncRequired && cancellation!=null && cancellation.matches(ack)) cancellation=null;
        }
        thread.interrupt();
    }
    void cancelTouch() {
        synchronized(sendGate) { cancelTouchLocked(); }
        thread.interrupt();
    }
    private void cancelTouchLocked() {
        synchronized (touchEdgeGate) {
            long session = activeSession >= 0 ? activeSession : pendingUpSession;
            if(closed || closing || session<0 || route.endpoint==null) return;
            cancellation=new TouchCancellation(route.runId,session,activeDown,nextSequence++,System.nanoTime());
            cancelledThrough=cancellation.sequence;
            drivingEdge = new DrivingContactProtocol.Edge(2, cancellation.sequence, session);
            activeSession = pendingUpSession = -1;
            pending.clear();
        }
    }
    private void retireTouchLocked() {
        cancelTouchLocked();
        if(cancellation!=null) {
            // Only one final old-route cancellation; absence of all old-run presence
            // traffic guarantees Receiver expiry even if this datagram is lost.
            TouchCancellation c=cancellation;
            retiredTouchCancel=new Pending(route,new TouchCancellation(c.run,c.session,c.down,c.sequence,0).claim(0));
        }
        cancellation=null; resyncRequired=false;
    }
    private volatile boolean closed, closing, foreground;
    private volatile Route route = new Route(null);
    private final HeartbeatSchedule heartbeat = new HeartbeatSchedule();
    private GamepadSendState gamepad = new GamepadSendState();
    private volatile ModeContactStream mode = new ModeContactStream();
    private Pending retiredModeCancel;
    private boolean pauseModeCancelPending;
    private ModeFixedRegions.Geometry modeGeometry;
    void modeGeometry(ModeFixedRegions.Geometry geometry) {
        synchronized(sendGate) { modeGeometry=geometry;mode.geometry(geometry); }
        thread.interrupt();
    }
    boolean modeLayoutAllowed(ModeFixedRegions.Geometry geometry) { synchronized(sendGate) { return mode.layoutAllowed(geometry); } }
    String modeLayoutError(ModeFixedRegions.Geometry geometry) { synchronized(sendGate) { return mode.layoutError(geometry); } }
    ModeContactStream.Admission modeDown(TouchSample down,boolean finger) {
        synchronized(sendGate) {
            if(!canCapture()) return ModeContactStream.Admission.REJECTED;
            long now=System.nanoTime();
            if(mode.usesAim()) {
                if(!finger || !submitAimLocked(new TouchSample[]{down},now)) return ModeContactStream.Admission.REJECTED;
                thread.interrupt();
                return ModeContactStream.Admission.AIM;
            }
            boolean accepted=mode.down(now,down.x,down.y);
            thread.interrupt();
            return accepted ? ModeContactStream.Admission.CONTROL : ModeContactStream.Admission.REJECTED;
        }
    }
    void submitAim(TouchSample[] samples) {
        if(samples.length==0 || !canCapture()) return;
        if(samples[0].action==TouchSample.Action.MOVE) {
            Route current=route;
            byte[] bytes=encodeAim(samples,current);
            if(bytes!=null && mode.aimMove(bytes)) {
                nextSequence++;
                enqueue(new Pending(current,bytes));
            }
        } else if(samples[0].action==TouchSample.Action.UP) {
            synchronized(sendGate) {
                if(canCapture()) submitAimLocked(samples,System.nanoTime());
            }
        }
    }
    private byte[] encodeAim(TouchSample[] samples,Route current) {
        try { return ProtocolV2Encoder.encode(samples,nextSequence,current.runId,ModeContactStream.AIM_HEADER); }
        catch(IllegalArgumentException exception) {
            modeCancel();
            Log.e(TAG,"aim_packet_rejected",exception);
            return null;
        }
    }
    private boolean submitAimLocked(TouchSample[] samples,long now) {
        byte[] bytes=encodeAim(samples,route);
        if(bytes==null) return false;
        TouchSample first=samples[0];
        boolean accepted=first.action==TouchSample.Action.DOWN ? mode.aimDown(now,first.x,first.y,bytes) :
                mode.aimUp(bytes);
        if(!accepted) return false;
        nextSequence++;
        // Send the real-time edges with MOVE, without waiting for a round trip.
        // The same immutable DOWN/UP also live in Mode's acknowledged retry queue.
        enqueue(new Pending(route,bytes));
        return true;
    }
    void modeBeginEvent() { synchronized(sendGate) {mode.beginEvent();} }
    void modeSample(float x,float y,boolean feedback) { synchronized(sendGate) {mode.sample(x,y,feedback);} }
    boolean modeEventHint() { synchronized(sendGate) {return mode.eventHint();} }
    void modeReply(ModeContactStream.Reply reply) {
        synchronized(sendGate) { if(!closed && !closing && foreground && reply!=null && reply.run()==route.runId) mode.reply(reply,System.nanoTime()); }
        thread.interrupt();
    }
    void modeUp() { synchronized(sendGate) {mode.up();} thread.interrupt(); }
    void modeCancel() { synchronized(sendGate) {mode.cancel();} thread.interrupt(); }
    // Transport mirror of ScreenControlRouter's authoritative UI state, guarded by sendGate.
    private int latestProfile;
    private long profileSequence;
    private boolean profilePending = true;
    private Pending retiredGamepadNeutral;
    private long nextSequence;
    private long activeSession = -1;
    private boolean controlRequests;
    private long configEpoch, configRevision, requestAt;
    private Pending layoutResponse;
    void submitLayout(byte[] bytes) {
        synchronized (sendGate) {
            if (!closed && !closing && foreground && route.endpoint != null && bytes.length >= 16 &&
                    ByteBuffer.wrap(bytes).order(ByteOrder.LITTLE_ENDIAN).getLong(8) == route.runId)
                layoutResponse = new Pending(route, bytes);
        }
        thread.interrupt();
    }
    void enableControlRequests() { synchronized (sendGate) { controlRequests = true; requestAt = 0; } thread.interrupt(); }
    void knownControlConfig(long epoch, long revision) {
        synchronized (sendGate) { configEpoch = epoch; configRevision = revision; }
    }

    UdpTouchSender() { this(null, null); }
    // Test-only endpoint / dequeue barrier injection, never used by the Activity.
    UdpTouchSender(String address, int port) { this(new InetSocketAddress(address, port), null); }
    UdpTouchSender(InetSocketAddress endpoint, Runnable beforeSendForTest) {
        this(endpoint,beforeSendForTest,DatagramSocket::send);
    }
    UdpTouchSender(InetSocketAddress endpoint, Runnable beforeSendForTest, SendOperation operation) {
        this.beforeSendForTest = beforeSendForTest;
        sendOperation=operation;
        if (endpoint != null) route = new Route(endpoint);
        thread = new Thread(this::sendLoop, "RightpadUdpSender");
        thread.start();
    }
    boolean hasTarget() { return route.endpoint != null; }
    boolean canCapture() { return !closed && !closing && foreground && route.endpoint != null && cancellation==null && !resyncRequired; }
    long getSenderRunId() { return route.runId; }
    void setUpObserver(UpObserver observer) { upObserver = observer; }
    int queuedForTest() { return pending.size(); }

    // Capture the old route under sendGate. Only the worker sends these final releases.
    private void retireGamepadLocked() {
        if (route.endpoint == null || !gamepad.used()) return;
        GamepadSendState.Packet neutral = gamepad.retire();
        retiredGamepadNeutral = new Pending(route, GamepadProtocol.encode(route.runId, neutral.sequence(), neutral.submission()));
    }
    private void retireModeLocked() {
        pauseModeCancelPending = false;
        mode.cancel();
        byte[] cancel = mode.claim(route.runId, System.nanoTime());
        if (route.endpoint != null && cancel != null) retiredModeCancel = new Pending(route, cancel);
    }

    // UI thread only, after TouchCaptureView.stopCapture. Identity changes also force a new run.
    void setTarget(InetSocketAddress target) {
        if (route.endpoint != null && diagnostics != null) diagnostics.stop("receiver_changed");
        synchronized (sendGate) {
            if (closed || closing) return;
            retireTouchLocked();
            retireGamepadLocked();
            gamepad = new GamepadSendState();
            retireModeLocked();
            mode=new ModeContactStream();
            mode.geometry(modeGeometry);
            pending.clear();
            activeSession = -1;
            layoutResponse = null;
            drivingEdge = DrivingContactProtocol.EMPTY;
            drivingQuery = null;
            nextSequence = 0;
            cancelledThrough=-1;
            route = new Route(target);
            profileSequence = 0;
            profilePending = true;
            configEpoch = configRevision = requestAt = 0;
            heartbeat.setEnabled(foreground && target != null, System.nanoTime());
        }
        thread.interrupt();
        Log.i(TAG, "target_changed destination=" + target + " senderRunId="
                + Long.toUnsignedString(route.runId, 16) + " sequence=0");
    }

    // Called only on UI. Only encoded bytes and their immutable route cross the boundary.
    void submit(TouchSample[] samples) {
        if (samples.length == 0) return;
        if (samples[0].action == TouchSample.Action.MOVE) submitRaw(samples);
        else synchronized (touchEdgeGate) { submitRaw(samples); }
    }
    private void submitRaw(TouchSample[] samples) {
        Route current = route;
        if (!canCapture()) return;
        TouchSample first = samples[0];
        if (first.action != TouchSample.Action.DOWN && first.sessionId != activeSession) return;
        long sequence = nextSequence;
        byte[] bytes;
        try { bytes = ProtocolV2Encoder.encode(samples, sequence, current.runId); }
        catch (IllegalArgumentException exception) {
            Log.e(TAG, "packet_rejected sequence=" + sequence + " reason=" + exception.getMessage());
            return;
        }
        nextSequence++;
        if (first.action == TouchSample.Action.UP && upObserver != null)
            upObserver.submitted(current.runId, first.sessionId, sequence);
        if (first.action == TouchSample.Action.DOWN) {
            activeSession = first.sessionId;
            activeDown = sequence;
            pendingUpSession = -1;
        } else if (first.action == TouchSample.Action.UP) {
            pendingUpSession = activeSession;
            activeSession = -1;
        }
        if (first.action != TouchSample.Action.MOVE)
            drivingEdge = new DrivingContactProtocol.Edge(first.action == TouchSample.Action.DOWN ? 1 : 2, sequence, first.sessionId);
        enqueue(new Pending(current, bytes));
    }
    private void enqueue(Pending packet) {
        if (!pending.offer(packet)) {
            Pending dropped = pending.poll();
            if (dropped != null) Log.w(TAG, "queue_overflow droppedSequence=" + sequenceOf(dropped.bytes));
            pending.offer(packet);
        }
    }
    void setForeground(boolean enabled) {
        if (!enabled && diagnostics != null) diagnostics.stop("sender_paused");
        synchronized (sendGate) {
            if (closed || closing) return;
            if(!enabled) cancelTouchLocked();
            // A targetless route cannot drain gamepad work; keep its wait deadline idle.
            if (!enabled && route.endpoint != null) gamepad.change(GamepadStateSubmission.safety(), System.nanoTime());
            if (enabled) {
                pauseModeCancelPending = false;
                requestAt = 0;
                profilePending = true;
            } else if (foreground) {
                // The reply listener stops on pause. Keep the generation fenced for
                // resume, but give the worker only one chance to send while paused.
                mode.cancel();
                pauseModeCancelPending = route.endpoint != null;
            }
            foreground = enabled;
            heartbeat.setEnabled(enabled && route.endpoint != null, System.nanoTime());
            if (!enabled) { pending.clear(); activeSession = -1; layoutResponse = null; drivingQuery = null; }
        }
        thread.interrupt();
        Log.i(TAG, "foreground=" + enabled + " senderRunId=" + Long.toUnsignedString(route.runId, 16));
    }
    void submitGamepad(GamepadState state) {
        submitGamepad(GamepadStateSubmission.ordinary(state));
    }
    void publishProfile(int profile) {
        if (profile < 0 || profile > 1) throw new IllegalArgumentException("profile");
        synchronized (sendGate) {
            if (closed || closing || profile == latestProfile) return;
            latestProfile = profile;
            profileSequence = (profileSequence + 1) & 0xffffffffL;
            profilePending = true;
        }
        thread.interrupt();
    }
    void submitGamepad(GamepadStateSubmission submission) {
        synchronized (sendGate) {
            if (closed || closing || route.endpoint == null || (!foreground && !submission.state().neutral())) return;
            gamepad.change(submission, System.nanoTime());
        }
        thread.interrupt();
    }
    private void sendLoop() {
        try (DatagramSocket senderSocket = new DatagramSocket()) {
            Log.i(TAG, "sender_started queueCapacity=" + QUEUE_CAPACITY);
            while (!closed) {
                long wait;
                synchronized (sendGate) {
                    sendRetiredLocked(senderSocket);
                    if (closing) { closed = true; continue; }
                    sendTouchCancellationLocked(senderSocket);
                    if (resyncRequired) {
                        try {TimeUnit.MILLISECONDS.timedWait(sendGate,100);}
                        catch(InterruptedException ignored) { }
                        continue;
                    }
                    boolean admitted = sendHeartbeat(senderSocket, route);
                    if (admitted && profilePending) sendProfileLocked(senderSocket);
                    if (route.endpoint != null && (admitted || !foreground)) sendGamepadStateLocked(senderSocket);
                    long now = System.nanoTime();
                    if (admitted || pauseModeCancelPending) sendModeLocked(senderSocket, now);
                    if (admitted) sendResponsesAndRequestsLocked(senderSocket, now);
                    wait = nextWaitNanosLocked(now, admitted);
                }
                Pending packet;
                try { packet = pending.poll(wait, TimeUnit.NANOSECONDS); }
                catch (InterruptedException exception) { continue; }
                if (packet == null) continue;
                if (beforeSendForTest != null) beforeSendForTest.run();
                synchronized (sendGate) {
                    sendQueuedTouchLocked(senderSocket, packet);
                }
            }
        } catch (IOException exception) { if (!closed) Log.e(TAG, "sender_open_failed", exception); }
        finally { closed = true; pending.clear(); Log.i(TAG, "sender_stopped"); }
    }

    private void sendRetiredLocked(DatagramSocket senderSocket) {
        if(retiredTouchCancel!=null) {
            try {sendOperation.send(senderSocket,new DatagramPacket(retiredTouchCancel.bytes,retiredTouchCancel.bytes.length,retiredTouchCancel.route.endpoint));}
            catch(IOException exception) {Log.w(TAG,"retired_touch_cancel_failed");}
            retiredTouchCancel=null;
        }
        if (retiredGamepadNeutral != null) {
            sendGamepad(senderSocket, retiredGamepadNeutral, 3);
            retiredGamepadNeutral = null;
        }
        if(retiredModeCancel!=null) {
            try {senderSocket.send(new DatagramPacket(retiredModeCancel.bytes,retiredModeCancel.bytes.length,retiredModeCancel.route.endpoint));}
            catch(IOException exception) {Log.e(TAG,"mode_cancel_failed",exception);}
            retiredModeCancel=null;
        }
    }

    private void sendTouchCancellationLocked(DatagramSocket senderSocket) {
        if (cancellation == null) return;
        long cancelNow=System.nanoTime();
        if(cancellation.expired(cancelNow)) {
            // No old-route heartbeat/gamepad/Mode/config work may keep a
            // failed cancellation alive. UI rotates the run and fences all
            // caches before resuming; if UI cannot run, presence expires.
            resyncRequired=true;
            Route failedRoute=route;
            resyncUi.post(()-> {
                if(!closed && !closing && route==failedRoute && resyncRequired) {
                    setTarget(failedRoute.endpoint);
                    resyncObserver.run();
                }
            });
            cancellation=null;
            Log.w(TAG,"touch_cancel_unconfirmed resync_required");
        } else {
            byte[] cancel=cancellation.claim(cancelNow);
            if(cancel!=null) {
                try {sendOperation.send(senderSocket,new DatagramPacket(cancel,cancel.length,route.endpoint));}
                catch(IOException exception) { /* Bounded cancellation attempts; report once at exhaustion. */ }
            }
        }
    }

    private void sendProfileLocked(DatagramSocket senderSocket) {
        // Latest-state coalescing: one immutable version, exactly three attempts,
        // on the existing socket after heartbeat, without blocking Touch on an ACK.
        byte[] bytes = MotionProfileProtocol.encode(route.runId, profileSequence, latestProfile);
        profilePending = false;
        for (int copy = 0; copy < 3; copy++) {
            try { senderSocket.send(new DatagramPacket(bytes, bytes.length, route.endpoint)); }
            catch (IOException exception) { Log.e(TAG, "profile_send_failed", exception); }
        }
        Log.i(TAG, "profile_sent senderRunId=" + Long.toUnsignedString(route.runId, 16)
                + " sequence=" + profileSequence + " profile=" + latestProfile + " copies=3");
    }

    private void sendGamepadStateLocked(DatagramSocket senderSocket) {
        GamepadSendState.Packet state = gamepad.claim(System.nanoTime(), foreground);
        if (state != null) sendGamepad(senderSocket, new Pending(route,
                GamepadProtocol.encode(route.runId, state.sequence(), state.submission())), state.copies(), state);
    }

    private void sendModeLocked(DatagramSocket senderSocket, long now) {
        pauseModeCancelPending = false;
        byte[] modePacket = mode.claim(route.runId, now);
        if (modePacket == null || aimWaitingInFifo(modePacket)) return;
        try { senderSocket.send(new DatagramPacket(modePacket, modePacket.length, route.endpoint)); }
        catch (IOException exception) { Log.e(TAG, "mode_send_failed", exception); }
    }

    private void sendResponsesAndRequestsLocked(DatagramSocket senderSocket, long now) {
        if (layoutResponse != null) {
            Pending response = layoutResponse; layoutResponse = null;
            if (response.route == route) {
                try { senderSocket.send(new DatagramPacket(response.bytes, response.bytes.length, route.endpoint)); }
                catch (IOException exception) { Log.e(TAG, "layout_response_failed", exception); }
            }
        }
        if (drivingQuery != null) {
            var query = drivingQuery;
            drivingQuery = null;
            if (modeGeometry != null && modeGeometry.valid()) {
                byte[] report = DrivingContactProtocol.report(query, drivingEdge, modeGeometry.density());
                try { sendOperation.send(senderSocket, new DatagramPacket(report, report.length, route.endpoint)); }
                catch (IOException exception) { Log.w(TAG, "driving_contact_report_failed"); }
            }
        }
        if (controlRequests && now >= requestAt) {
            requestAt = now + (configEpoch == 0 ? 1_000_000_000L : 5_000_000_000L);
            byte[] request = ControlConfigProtocol.request(route.runId, configEpoch, configRevision);
            try { senderSocket.send(new DatagramPacket(request, request.length, route.endpoint)); }
            catch (IOException exception) { Log.e(TAG, "control_request_failed", exception); }
        }
    }

    private long nextWaitNanosLocked(long now, boolean admitted) {
        long wait = Math.min(heartbeat.waitNanos(now), gamepad.waitNanos(now, foreground));
        if (foreground && route.endpoint != null) {
            wait = Math.min(wait, mode.waitNanos(now));
            if (controlRequests) wait = Math.min(wait, Math.max(0, requestAt - now));
        }
        if (!admitted && foreground) wait = Math.max(heartbeat.waitNanos(now), TimeUnit.MILLISECONDS.toNanos(10));
        if(cancellation!=null) wait=Math.min(wait,cancellation.waitNanos(now));
        return wait;
    }

    private void sendQueuedTouchLocked(DatagramSocket senderSocket, Pending packet) {
        boolean aim=packet.bytes[1]==ModeContactStream.AIM_TYPE;
        long sequence = sequenceOf(packet.bytes);
        if (closed || closing || !foreground || packet.route != route || route.endpoint == null || sequence<=cancelledThrough ||
                aim && !mode.canSendAim(packet.bytes)) return;
        if (!sendHeartbeat(senderSocket, route)) {
            // Before the first successful heartbeat, reject this bounded
            // local queue as a safety cancellation rather than replaying
            // stale DOWN/UP later. A periodic failure still attempts Touch.
            cancelTouchLocked();
            if(aim) mode.cancel();
            pending.clear();
            if(++admissionAborts==1 || admissionAborts%64==0) Log.w(TAG,"touch_admission_aborted first_heartbeat_not_sent count="+admissionAborts);
            return;
        }
        if(cancellation!=null || resyncRequired) return;
        byte[] bytes = packet.bytes;
        int copies = aim || bytes[1] == 2 ? 1 : 3;
        boolean ordinaryUp = bytes[1] == 3;
        DatagramPacket datagram = new DatagramPacket(bytes, bytes.length, route.endpoint);
        int sent = 0;
        for (int copy = 0; copy < copies; copy++) {
            try {
                sendOperation.send(senderSocket, datagram);
                sent++;
            } catch (IOException exception) {
                // Until the first failure, every preceding copy was sent.
                if (!closed && sent == copy) Log.e(TAG, "send_failed", exception);
                if (!ordinaryUp) return;
            }
        }
        if (ordinaryUp) {
            synchronized (touchEdgeGate) {
                // UI may already have queued the next contact while this UP was in flight.
                if (pendingUpSession >= 0 && activeDown < sequence) {
                    if (sent > 0) pendingUpSession = -1;
                    else if (nextSequence == sequence + 1) cancelTouchLocked();
                }
            }
        }
        TouchDiagnostics diagnostic = diagnostics;
        if (sent > 0 && diagnostic != null && diagnostic.active())
            diagnostic.packet(sequence, bytes.length, sent, false);
    }

    // A reliable edge must not overtake the real samples ahead of its first FIFO send.
    // If the bounded FIFO dropped that edge, the Mode worker can send it immediately.
    private boolean aimWaitingInFifo(byte[] bytes) {
        if (bytes[1] != ModeContactStream.AIM_TYPE) return false;
        for (Pending packet : pending) {
            if (packet.bytes == bytes) return true;
        }
        return false;
    }

    private void sendGamepad(DatagramSocket senderSocket, Pending packet, int copies) {
        sendGamepad(senderSocket, packet, copies, null);
    }
    private void sendGamepad(DatagramSocket senderSocket, Pending packet, int copies, GamepadSendState.Packet state) {
        long firstSendNs = 0, lastSendNs = 0;
        try {
            DatagramPacket datagram = new DatagramPacket(packet.bytes, packet.bytes.length, packet.route.endpoint);
            for (int copy = 0; copy < copies; copy++) {
                senderSocket.send(datagram);
                lastSendNs = System.nanoTime();
                if (copy == 0) {
                    firstSendNs = lastSendNs;
                    if (state != null) gamepad.sent(state, firstSendNs);
                }
            }
            TouchDiagnostics diagnostic = diagnostics;
            if (diagnostic != null && diagnostic.active())
                diagnostic.packet(Integer.toUnsignedLong(ByteBuffer.wrap(packet.bytes)
                        .order(ByteOrder.LITTLE_ENDIAN).getInt(10)), packet.bytes.length, copies, true);
        } catch (IOException exception) {
            if (state != null && firstSendNs == 0) gamepad.failed(state, System.nanoTime());
            if (!closed) Log.e(TAG, "gamepad_send_failed", exception);
        }
    }
    private boolean sendHeartbeat(DatagramSocket senderSocket, Route current) {
        if (closed || !foreground || current.endpoint == null) return false;
        boolean due = heartbeat.claimDue(System.nanoTime());
        if (!due) return !current.firstHeartbeat;
        try {
            sendOperation.send(senderSocket,new DatagramPacket(current.heartbeatBytes, current.heartbeatBytes.length, current.endpoint));
            current.firstHeartbeat = false;
            return true;
        } catch (IOException exception) {
            if (!closed && (++heartbeatFailures==1 || heartbeatFailures%64==0)) Log.e(TAG, "heartbeat_send_failed count="+heartbeatFailures, exception);
            return !current.firstHeartbeat;
        }
    }
    private static long sequenceOf(byte[] bytes) {
        int prefix=bytes[1]==ModeContactStream.AIM_TYPE ? ModeContactStream.AIM_HEADER : 0;
        return Integer.toUnsignedLong(ByteBuffer.wrap(bytes).order(ByteOrder.LITTLE_ENDIAN).getInt(prefix+16));
    }
    @Override public void close() {
        if (diagnostics != null) diagnostics.stop("sender_closed");
        synchronized (sendGate) {
            if (closed || closing) return;
            retireTouchLocked();
            retireGamepadLocked();
            closing = true; foreground = false; pending.clear(); heartbeat.setEnabled(false, System.nanoTime());
            retireModeLocked();
        }
        thread.interrupt();
    }
}
