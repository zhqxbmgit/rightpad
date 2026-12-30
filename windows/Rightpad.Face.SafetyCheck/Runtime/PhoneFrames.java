package com.rightpad.capture;

import java.net.InetSocketAddress;
import java.util.HexFormat;
import static com.rightpad.capture.TouchSample.Action.*;

// JVM only. Feed the original Android encoders their normal state changes.
// The left sender's transport is removed in the isolated build directory.
final class PhoneFrames {
    static void emit(String name, byte[] frame) {
        System.out.println(name + " " + HexFormat.of().formatHex(frame));
    }

    static void pad(String name, GamepadSendState sender, long now, int copies) {
        var p = sender.claim(now, true);
        if (p == null || p.copies() != copies) throw new AssertionError(name);
        emit(name, GamepadProtocol.encode(42, p.sequence(), p.submission()));
        sender.sent(p, now);
    }

    static void touch(String name, TouchSample.Action phase, int id, int sequence, float x) {
        var point = new TouchSample(x, 150, sequence * 20_000_000L, phase, 0, id, false);
        emit(name, ProtocolV2Encoder.encode(new TouchSample[]{point}, sequence, 42));
    }

    public static void main(String[] args) throws Exception {
        emit("heartbeat", ProtocolV2Encoder.heartbeat(42));
        var b = new GamepadSendState();
        b.change(new GamepadState(GamepadState.B), 0);
        pad("bDown", b, 0, 3);
        if (b.claim(99_999_999L, true) != null) throw new AssertionError();
        pad("bHeld", b, 100_000_000L, 1);
        pad("bHeldAgain", b, 200_000_000L, 1);
        b.change(GamepadState.NEUTRAL, 210_000_000L);
        pad("bUp", b, 210_000_000L, 3);
        if (b.claim(5_000_000_000L, true) != null || b.waitNanos(5_000_000_000L, true) != Long.MAX_VALUE)
            throw new AssertionError("no periodic neutral");
        b.change(new GamepadState(GamepadState.B), 5_100_000_000L);
        pad("bNew", b, 5_100_000_000L, 3);
        b.change(GamepadStateSubmission.safety(), 5_200_000_000L);
        pad("bSafety", b, 5_200_000_000L, 3);
        b.change(new GamepadState(GamepadState.Y), 5_300_000_000L);
        pad("bNext", b, 5_300_000_000L, 3);

        var left = new LeftHandSender();
        left.setTarget(InetSocketAddress.createUnresolved("memory.invalid", 1));
        emit("lIdle", left.read());
        left.touch(true);
        emit("lDown", left.read());
        emit("lHeld", left.read());
        left.touch(false);
        emit("lUp", left.read());
        emit("lReleased", left.read());
        emit("lIdleAgain", left.read());
        left.touch(true);
        emit("lNew", left.read());
        left.touch(false);
        emit("lEnd", left.read());

        var mode = new ModeContactStream();
        mode.geometry(new ModeFixedRegions.Geometry(1,1080,2200,3,new ControlRect(85,450,230,220),0,0,1080,2200));
        mode.reply(new ModeContactStream.Reply(42,101,0,false,2,0,8,10,1,1),0);
        emit("mIdle", mode.claim(42,0));
        mode.reply(new ModeContactStream.Reply(42,101,0,true,2,0,8,10,1,1),1);
        if (!mode.down(2,100,500)) throw new AssertionError();
        emit("mDown", mode.claim(42,2));
        mode.reply(new ModeContactStream.Reply(42,101,1,true,2,0,8,10,1,1),3);
        emit("mHeld", mode.claim(42,100_000_003L));
        mode.up();
        emit("mUp", mode.claim(42,110_000_000L));
        mode.cancel();
        emit("mCancel", mode.claim(42,120_000_000L));

        touch("oldDown", DOWN, 1, 1, 10);
        touch("oldMove", MOVE, 1, 2, 50);
        touch("oldUp", UP, 1, 3, 50);
        touch("moveStart", DOWN, 2, 4, 100);
        touch("move", MOVE, 2, 5, 145);
        touch("moveEnd", UP, 2, 6, 145);
        touch("tapDown", DOWN, 3, 7, 180);
        touch("tapUp", UP, 3, 8, 180);
    }
}
