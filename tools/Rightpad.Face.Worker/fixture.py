"""T09-2 and T09-4 synthetic, local named pipe peer. No device or inference imports."""
import ctypes as c
import os
import struct
import sys
import threading
import time

MAGIC = 0x46505252
HELLO, PEER, READY, BEAT, FRAME, EVALUATE, EMPTY, RESET, ACK, STOP, BYE, PULSE, CLOSING = range(1, 14)
WIRE = struct.Struct("<IHH16sqqqq")
kernel = c.WinDLL("kernel32", use_last_error=True)
P, D = c.c_void_p, c.c_uint32
kernel.CreateFileW.restype = P
kernel.CreateFileW.argtypes = [c.c_wchar_p, D, D, P, D, D, P]


def counter(fn=kernel.QueryPerformanceCounter):
    value = c.c_int64()
    if not fn(c.byref(value)):
        raise c.WinError(c.get_last_error())
    return value.value


def serve(pipe, parent, mode):
    numeric = mode.startswith('Vector:')
    protocol = 3 if numeric else 1
    if numeric:
        from vectors import sample
        scenario, *display = mode.removeprefix('Vector:').split(':')
        mode = 'SlowClose' if scenario == 'SlowClose' else 'Normal'
    actual = D()
    if not kernel.GetNamedPipeServerProcessId(pipe, c.byref(actual)) or actual.value != parent:
        return 66
    freq = counter(kernel.QueryPerformanceFrequency)
    generation = 1
    # Backstop if the supervisor is alive but stops servicing the pipe. A
    # separate thread also covers a synchronous WriteFile blocked by backpressure.
    last_contact = time.monotonic()
    finished = threading.Event()

    def watchdog():
        while not finished.wait(.1):
            if time.monotonic() - last_contact >= 3.5:
                os._exit(74)

    threading.Thread(target=watchdog, daemon=True).start()

    def receive():
        data = c.create_string_buffer(WIRE.size)
        pos = 0
        while pos < WIRE.size:
            count = D()
            if not kernel.ReadFile(pipe, c.byref(data, pos), WIRE.size - pos, c.byref(count), None) or count.value == 0:
                raise BrokenPipeError()
            pos += count.value
        return WIRE.unpack(data.raw)

    magic, version, op, run, pid, origin, expected_freq, initial = receive()
    if (magic, version, op, pid, expected_freq, initial) != (MAGIC, protocol, HELLO, parent, freq, 1) or origin > counter():
        return 67
    last_contact = time.monotonic()

    def send(op, number=0, value=0, stamp=None, epoch=None, payload=b''):
        data = WIRE.pack(MAGIC, 2 if mode == 'Version' else protocol, op,
                         bytes(16) if mode == 'Nonce' else run, number,
                         counter() if stamp is None else stamp, value,
                         generation if epoch is None else epoch) + payload
        if mode == 'Partial' and op == READY and not numeric:
            data = data[:11]
        parts = (data[:5], data[5:]) if mode == 'Split' else (data,)
        for part in parts:
            count = D()
            if not kernel.WriteFile(pipe, part, len(part), c.byref(count), None) or count.value != len(part):
                raise BrokenPipeError()
        if len(data) != WIRE.size + len(payload):
            time.sleep(20)

    preview = None
    if numeric and display:
        from preview import Preview
        preview = Preview(parent, run, *display)
    send(PEER, os.getpid() + int(mode == 'Pid'), freq + int(mode == 'Frequency'),
         origin - 1 if mode == 'Origin' else None)
    if mode == 'NotReady':
        time.sleep(20)
    capability = 4 if numeric and scenario != 'OldCapability' else 1
    send(READY, value=2 if mode == 'Capability' else capability)
    if mode == 'UnknownKind':
        send(65535)
    if mode == 'Exit' and not numeric:
        os._exit(73)
    if mode == 'Disconnect' and not numeric:
        kernel.CloseHandle(pipe)
        pipe.value = None
        time.sleep(20)
    if mode == 'Hang':
        time.sleep(20)

    beat = frame = last_pulse = step = 0
    next_beat = next_frame = 0
    work = None
    available = D()
    while True:
        if not kernel.PeekNamedPipe(pipe, None, 0, None, c.byref(available), None):
            raise BrokenPipeError()
        if available.value >= WIRE.size:
            magic, version, op, session, number, when, value, epoch = receive()
            if (magic, version, session) != (MAGIC, protocol, run) or not origin <= when <= counter():
                return 68
            if (op == PULSE and epoch == generation and last_pulse < number <= beat
                    and counter() - when < freq):
                last_pulse = number
                last_contact = time.monotonic()
                continue
            if op == STOP:
                send(CLOSING, number, epoch=epoch)
                if mode == 'SlowClose':
                    time.sleep(7)
                send(BYE, number, epoch=epoch)
                if mode == 'HangAfterBye':
                    time.sleep(20)
                finished.set()
                return 0
            if op == RESET and epoch == generation + 1:
                if mode == 'NoAck':
                    continue
                if mode == 'StopDuringReset':
                    time.sleep(.1)
                generation = epoch
                frame = 0
                send(ACK, number - int(mode == 'BadAck'))
                if mode == 'OldStamp':
                    send(FRAME, 1, stamp=when)
            elif op == EVALUATE and epoch == generation and 0 < number <= frame and work is None:
                delay = freq // (4 if mode == 'Delayed' else 40)
                if numeric and scenario == 'QuickJump':
                    delay = freq // 200  # Leave headroom for continuous 5 FPS confirmation.
                if numeric and scenario == 'LateBrow' and step == 6:
                    delay = freq // 4
                work = (number, value, epoch, counter() + delay, when)
            else:
                return 69
        now = counter()
        if now >= next_beat and mode != 'NoHeartbeat':
            beat += 1
            send(BEAT, beat)
            next_beat = now + freq // 20
        if now >= next_frame and mode != 'NoCapture':
            frame += 1
            if preview is not None:
                preview.capture(frame, now)
            send(FRAME, frame, stamp=now + freq if mode == 'Future' else (now if preview is not None else None))
            if mode == 'Replay':
                send(FRAME, frame)
            next_frame = now + freq // 50
        if work and now >= work[3] and mode != 'NoInference':
            num, taken, original, _, dispatched = work
            if numeric:
                step += 1
                if step == 10:
                    if scenario == 'Exit':
                        os._exit(73)
                    if scenario == 'Disconnect':
                        kernel.CloseHandle(pipe)
                        pipe.value = None
                        time.sleep(20)
                    if scenario == 'Stall':
                        mode = 'NoInference'
                        continue
                body = sample(step, scenario)
                if step == 10 and scenario == 'Partial':
                    send(19, num, taken, payload=body[:20])
                    time.sleep(20)
                if step == 10 and scenario == 'OldResult':
                    send(EMPTY, num, taken)
                send(19, num + int(step == 10 and scenario == 'BadFrame'), taken, epoch=original, payload=body)
                if step == 7 and scenario == 'Freeze':
                    time.sleep(20)
                if step == 10 and scenario == 'Replay':
                    send(19, num, taken, epoch=original, payload=body)
                work = None
                continue
            send(EMPTY, num + int(mode == 'WrongFrame'), taken + int(mode == 'WrongStamp'),
                 stamp=dispatched - 1 if mode == 'BeforeDispatch' else None, epoch=original)
            if mode == 'ResultReplay':
                send(EMPTY, num, taken, epoch=original)
            work = None
        time.sleep(.004)


def main():
    if not (sys.flags.isolated and sys.flags.no_site and sys.dont_write_bytecode):
        return 64
    name, parent, mode = sys.argv[1:]
    if len(name) != 41 or not name.startswith("rpadface-") or not all(v in "0123456789abcdef" for v in name[9:]):
        return 65
    if mode == 'NoConnect':
        time.sleep(20)
    # SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION
    pipe = P(kernel.CreateFileW("\\\\.\\pipe\\" + name, 0xc0000000, 0, None, 3, 0x30000, None))
    if pipe.value == P(-1).value:
        return 70
    try:
        return serve(pipe, int(parent), mode)
    except BrokenPipeError:
        return 71
    finally:
        if pipe.value:
            kernel.CloseHandle(pipe)


if __name__ == "__main__":
    sys.exit(main())
