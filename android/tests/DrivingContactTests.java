package com.rightpad.capture;

import java.net.*;
import java.nio.*;

public final class DrivingContactTests {
    private static void check(boolean value, String message) { if (!value) throw new AssertionError(message); }

    private static ByteBuffer readReport(DatagramSocket socket, UdpTouchSender sender, long stamp) throws Exception {
        long run = sender.getSenderRunId();
        sender.drivingQuery(new DrivingContactProtocol.Query(run, 17, stamp));
        long deadline = System.nanoTime() + 2_000_000_000L;
        while (System.nanoTime() < deadline) {
            var data = new DatagramPacket(new byte[256], 256);
            socket.receive(data);
            var b = ByteBuffer.wrap(data.getData()).order(ByteOrder.LITTLE_ENDIAN);
            if (b.get(1) != 13) continue;
            check(data.getLength() == 40 && b.get(0) == 2 && b.getLong(2) == run && b.getLong(10) == 17 &&
                  b.getLong(18) == stamp && b.get(27) == 0 && b.getFloat(36) == 2.75f, "report identity/scale");
            return b;
        }
        throw new AssertionError("no contact report");
    }

    public static void main(String[] args) throws Exception {
        var q = ByteBuffer.allocate(32).order(ByteOrder.LITTLE_ENDIAN);
        q.put(new byte[]{'R','P','D','Q',1,0,0,0}).putLong(7).putLong(17).putLong(21);
        check(DrivingContactProtocol.decode(q.array(), 32).stamp() == 21, "shared query layout");
        for (int n = 0; n < 32; n++) check(DrivingContactProtocol.decode(q.array(),n)==null, "reject truncated query");
        q.put(7,(byte)1); check(DrivingContactProtocol.decode(q.array(),32)==null, "reserved byte rejected");
        try (var socket = new DatagramSocket(new InetSocketAddress(InetAddress.getLoopbackAddress(),0));
             var sender = new UdpTouchSender("127.0.0.1",socket.getLocalPort())) {
            socket.setSoTimeout(2000);
            sender.modeGeometry(new ModeFixedRegions.Geometry(1,1200,2670,2.75f,new ControlRect(300,300,50,100),0,0,1200,2670));
            sender.setForeground(true);
            check(readReport(socket,sender,1).get(26)==0,"no touch initially");
            sender.submit(UdpTouchSenderTest.touch(TouchSample.Action.DOWN));
            var held=readReport(socket,sender,2);
            check(held.get(26)==1 && held.getInt(28)==0 && held.getInt(32)==1,"held raw DOWN, sequence zero valid");
            sender.submit(UdpTouchSenderTest.touch(TouchSample.Action.MOVE));
            check(readReport(socket,sender,3).getInt(28)==0,"MOVE does not change contact identity");
            sender.submit(UdpTouchSenderTest.touch(TouchSample.Action.UP));
            var released=readReport(socket,sender,4);
            check(released.get(26)==2 && released.getInt(28)==2,"UP is still discoverable after all raw edge copies are gone");
            sender.submit(UdpTouchSenderTest.touch(TouchSample.Action.DOWN));
            sender.cancelTouch();
            sender.cancelReply(new TouchCancellation.Ack(sender.getSenderRunId(),1,3,4));
            check(readReport(socket,sender,5).get(26)==2,"cancellation terminates held observation");
        }
        System.out.println("PASS DrivingContactTests sender loopback, stationary touch, release and cancellation");
    }
}
