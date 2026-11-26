package com.rightpad.capture;

public final class HandRoleTest {
    public static void main(String[] args) {
        for (int api : new int[]{31, 32, 33, 34, 35, 36}) {
            for (Boolean saved : new Boolean[]{null, false, true}) {
                for (boolean layout : new boolean[]{false, true}) {
                    HandRole expected = HandRole.LEFT_ONLY;
                    if (api >= 34) {
                        if (saved == null) expected = layout ? HandRole.RIGHT : HandRole.CHOOSE;
                        else expected = saved ? HandRole.LEFT : HandRole.RIGHT;
                    }
                    if (HandRole.onStartup(api, saved, layout) != expected)
                        throw new AssertionError("API " + api + ", saved=" + saved + ", layout=" + layout);
                }
            }
        }
        System.out.println("PASS 36 startup role cases on API 31-36");
    }
}
