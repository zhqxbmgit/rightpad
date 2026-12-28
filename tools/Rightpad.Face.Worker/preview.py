"""Pull-only test pattern on a second local pipe. Never touches a camera or the result writer."""
import ctypes as c
import struct
import threading
import time

REQUEST = struct.Struct('<IHH16s6q')
LAYOUT = struct.Struct('<6I')
MAGIC = 0x56505252
P, D = c.c_void_p, c.c_uint32
kernel = c.WinDLL("kernel32", use_last_error=True)
kernel.CreateFileW.restype = P
kernel.CreateFileW.argtypes = [c.c_wchar_p, D, D, P, D, D, P]


class Preview:
    def __init__(self, parent, run, name, fault, model=False):
        self.model = model
        self.recent = [None] * (2 if model else 16)
        self.produced = self.missed = 0
        self.run = run
        self.fault = fault
        threading.Thread(target=self.serve, args=(parent, name), daemon=True).start()

    def capture(self, frame, taken, slot=None):
        # Atomic reference replacement; the reader owns its immutable snapshot.
        self.recent[frame % len(self.recent)] = (frame, taken, slot)

    def thumbnail(self, slot):
        import numpy as np
        import zlib
        taken, digest, rgb = slot
        if rgb.flags.writeable or zlib.crc32(rgb) != digest:
            raise ValueError("source changed")
        bgrx = np.empty((240, 320, 4), dtype=np.uint8)
        bgrx[:, :, :3] = rgb[::2, ::2, ::-1]
        bgrx[:, :, 3] = 255
        if self.fault == 'WrongPicture':
            bgrx[80, 160, 1] ^= 1
        self.produced += 1
        return bgrx.tobytes()

    @staticmethod
    def pattern(frame):
        # 640 x 480 source, top-down half-size BGRX. Left blue, right amber.
        row = b'\xd8\x70\x18\xff' * 160 + b'\x18\x98\xfa\xff' * 160
        x = frame % 305
        row = row[:4*x] + b'\xff\xff\xff\xff'*16 + row[4*(x+16):]
        # Frame number watermark and a moving stripe allow actual pixel checks.
        return struct.pack('<Q', frame) + row[8:] + row * 239

    def serve(self, parent, name):
        if not name.startswith("rpadview-") or len(name) != 41 or any(
                v not in "0123456789abcdef" for v in name[9:]):
            return
        if self.fault == 'NoConnect':
            return
        pipe = P(kernel.CreateFileW("\\\\.\\pipe\\" + name, 0xc0000000, 0, None, 3, 0x30000, None))
        if pipe.value == P(-1).value:
            return
        try:
            pid = D()
            if not kernel.GetNamedPipeServerProcessId(pipe, c.byref(pid)) or pid.value != parent:
                return
            last = 0
            request = c.create_string_buffer(REQUEST.size)
            count = D()
            while True:
                pos = 0
                while pos < REQUEST.size:
                    if not kernel.ReadFile(pipe, c.byref(request, pos), REQUEST.size-pos,
                                           c.byref(count), None) or not count.value:
                        return
                    pos += count.value
                args = list(REQUEST.unpack(request.raw))
                _, _, _, _, number, frame, taken, capture, decision, view = args
                if (args[:4] != [MAGIC, 1, 1, self.run] or capture != 1 or number <= last
                        or min(frame, taken, decision, view) <= 0):
                    return
                last = number
                if self.fault == 'Broken':
                    return
                if self.fault == 'Stalled':
                    time.sleep(20)
                if self.fault == 'Delayed' and number == 1:
                    time.sleep(.35)
                if self.fault == 'Slow':
                    time.sleep(.09)
                entry = self.recent[frame % len(self.recent)]
                if entry is None or entry[:2] != (frame, taken) or self.fault == 'Miss':
                    self.missed += 1
                    args[2] = 0  # Overwritten source, no pixels.
                    data = REQUEST.pack(*args)
                else:
                    layout = [640, 480, 320, 240, 1280, 307200]
                    if self.fault in ('WrongSize', 'WrongStride', 'Huge', 'WrongSource'):
                        layout[{'WrongSize': 2, 'WrongStride': 4, 'Huge': 5, 'WrongSource': 0}[self.fault]] = 0xffffffff
                    if self.fault == 'WrongRun':
                        args[3] = bytes(16)
                    for index, case in enumerate(('Replay', 'Frame', 'Stamp', 'Capture', 'Decision', 'View'), 4):
                        if self.fault == case:
                            args[index] -= 1
                    if self.fault == 'Format':
                        args[2] = 2
                    pixels = self.thumbnail(entry[2]) if self.model else self.pattern(frame)
                    data = REQUEST.pack(*args) + LAYOUT.pack(*layout) + pixels
                entry = None
                if self.fault == 'Partial':
                    data = data[:195]
                chunks = (data[:5], data[5:]) if self.fault == 'Split' else (data,)
                for part in chunks:
                    if not kernel.WriteFile(pipe, part, len(part), c.byref(count), None) or count.value != len(part):
                        return
                if self.fault == 'Partial':
                    time.sleep(20)
        finally:
            kernel.CloseHandle(pipe)
