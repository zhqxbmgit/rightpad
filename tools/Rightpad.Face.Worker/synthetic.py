"""Synthetic RGB only. V2 historical probe or V4 observation without simulation."""
import ctypes as c
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import struct
import sys
import threading
import time
import traceback
import zlib
from concurrent.futures import ThreadPoolExecutor

MAGIC = 0x46505252
HELLO, PEER, READY, BEAT, FRAME, EVALUATE, EMPTY, RESET, ACK, STOP, BYE, PULSE, CLOSING = range(1, 14)
ORIGIN, WAITING, TIMING, PROOF, ERROR = range(14, 19)
WIRE = struct.Struct("<IHH16sqqqq")
K = c.WinDLL("kernel32", use_last_error=True)
P, D = c.c_void_p, c.c_uint32
K.CreateFileW.restype = P
K.CreateFileW.argtypes = [c.c_wchar_p, D, D, P, D, D, P]
ROOT = Path(sys.executable).parent
WORK = Path.cwd()
MODE = sys.argv[3]
OBSERVE = MODE.startswith("Observe:")
if OBSERVE:
    _, MODE, PICTURE_PIPE = MODE.split(":")
    from preview import Preview
    from vectors import pack_result, sample
PROTOCOL = 4 if OBSERVE else 2
CONSTRUCTED = OBSERVE and MODE == "Constructed"
CAPABILITY = (6 if CONSTRUCTED else 5) if OBSERVE else (2 if MODE == "Image" else 3)
VIDEO = MODE != "Image"
FPS = 60 if MODE == "Video60" else 30
REPORT = dict(case=MODE, pid=os.getpid(), python=sys.version.split()[0],
              mode="VIDEO" if VIDEO else "IMAGE", targetFps=FPS, delegate="CPU", threadsRequested=1,
              numFaces=1 if OBSERVE else 2, blendshapes=True, width=640, height=480, calls=0, empty=0,
              pixelChecks=0, maxSlots=0, lastVideoMs=-1, blockedChildStarts=0)
if OBSERVE:
    REPORT.update(protocol=4, constructed=CONSTRUCTED, capability=CAPABILITY)


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def qpc(fn=K.QueryPerformanceCounter):
    result = c.c_int64()
    if not fn(c.byref(result)):
        raise c.WinError(c.get_last_error())
    return result.value


FREQ = qpc(K.QueryPerformanceFrequency)


def save():
    (WORK / "worker.json").write_text(json.dumps(REPORT, indent=2), encoding="utf-8")


def guard(event, args):
    # Keep platform's version query from spawning a shell. No network hooks.
    if event in ("subprocess.Popen", "os.system"):
        REPORT["blockedChildStarts"] += 1
        raise PermissionError(event)


def create():
    global np, mp
    os.environ.update(TEMP=str(WORK), TMP=str(WORK), MPLCONFIGDIR=str(WORK / "mpl"),
                      MPLBACKEND="Agg", OPENBLAS_NUM_THREADS="1")
    sys.addaudithook(guard)
    require(sys.version_info[:3] == (3, 14, 11) and sys.flags.no_site and sys.flags.isolated
            and sys.dont_write_bytecode and c.sizeof(P) == 8, "unexpected runtime")
    require(list(map(Path, sys.path)) == [ROOT / "python314.zip", ROOT, ROOT / "packages"], "paths")
    require(importlib.util.find_spec("sounddevice") is None, "audio dependency")
    model = (ROOT.parent / "model" / "face_landmarker.task").read_bytes()
    if MODE == "InvalidModel":
        model = model[:-1]
    REPORT["model"] = hashlib.sha256(model).hexdigest()
    require(len(model) == 3758596 and REPORT["model"] ==
            "64184e229b263107bc2b804c6625db1341ff2bb731874b0bcc2fe6544e0bc9ff", "model integrity")
    dll = ROOT / "packages/mediapipe/tasks/c/libmediapipe.dll"
    REPORT["library"] = hashlib.sha256(dll.read_bytes()).hexdigest()
    require(REPORT["library"] == "ac9d4a1fd9869dfce2d66ccca5bb6f658c0b66421d75a9226d8364c28021af3d",
            "library integrity")
    start = qpc()
    import numpy as np
    import mediapipe as mp
    from mediapipe.tasks.python.core import mediapipe_c_bindings
    from mediapipe.tasks.python.audio.core import audio_record
    require(Path(mediapipe_c_bindings.load_raw_library()._name) == dll, "library location")
    require(mp.__version__ == "1.4.0" and np.__version__ == "2.5.5" and audio_record.sd is None,
            "dependency version")
    REPORT.update(mediapipe=mp.__version__, numpy=np.__version__, importMs=(qpc()-start)*1000/FREQ)
    vision = mp.tasks.vision
    base = mp.tasks.BaseOptions
    options = vision.FaceLandmarkerOptions(
        base_options=base(model_asset_buffer=model, delegate=base.Delegate.CPU, cpu_num_threads=1),
        running_mode=vision.RunningMode.VIDEO if VIDEO else vision.RunningMode.IMAGE,
        num_faces=REPORT["numFaces"], output_face_blendshapes=True)
    start = qpc()
    task = vision.FaceLandmarker.create_from_options(options)
    REPORT["createMs"] = (qpc()-start)*1000/FREQ
    save()
    return task


def capture(number):
    pixels = np.zeros((480, 640, 3), dtype=np.uint8)
    if number % 2 == 0:
        x = number * 13 % 450
        pixels[60:220, x:x+150] = [210, 120, 50]
        pixels[290:410, 470:575] = [0, 80, 240]
        pixels[::16, :200] = 255
    taken = qpc()
    pixels[0, :8].reshape(-1).view("<u8")[:] = (1, number, taken)
    if OBSERVE:
        # Keep the full source ticket in the nearest-neighbour thumbnail too.
        pixels[2, :16:2] = pixels[0, :8]
    digest = zlib.crc32(pixels)
    if MODE == "WrongPixels" and REPORT["calls"] >= 3:
        pixels[50, 50, 0] ^= 1
    pixels.flags.writeable = False
    return taken, digest, pixels


def infer(task, number, slot, stamp, preview):
    taken, digest, pixels = slot
    if MODE == "Pressure":
        time.sleep(.080)
    if REPORT["calls"] >= 4:
        if MODE == "Stall":
            time.sleep(20)
        if MODE == "Abort":
            os._exit(73)
        if MODE == "StopBusy":
            time.sleep(.45)
    im = mp.Image(image_format=mp.ImageFormat.SRGB, data=pixels)
    view = im.numpy_view()
    require(view.shape == (480, 640, 3) and view.dtype == np.uint8 and not im.uses_gpu(), "RGB frame")
    require(struct.unpack("<QQQ", view[0, :8].tobytes()) == (1, number, taken), "pixel identity")
    proof = zlib.crc32(view)
    require(proof == digest, "pixel checksum")
    REPORT["pixelChecks"] += 1
    if VIDEO:
        require(stamp > REPORT["lastVideoMs"], "timestamp order")
        REPORT["lastVideoMs"] = stamp
    started = qpc()
    result = task.detect_for_video(im, stamp) if VIDEO else task.detect(im)
    ended = qpc()
    REPORT["calls"] += 1
    require(isinstance(result, mp.tasks.vision.FaceLandmarkerResult), "result type")
    fields = (result.face_landmarks, result.face_blendshapes, result.facial_transformation_matrixes)
    require(all(isinstance(field, list) and len(field) == 0 for field in fields),
            "unexpected detection or invalid output")
    require(zlib.crc32(view) == proof, "input changed during detection")
    REPORT["empty"] += 1
    if REPORT["calls"] == 4 and MODE in ("Stall", "Abort", "WrongProof", "WrongTime", "StopBusy"):
        save()
    body = b""
    if OBSERVE:
        # Always verify a real empty inference first. Only capability 6 can
        # substitute constructed evidence, never an ordinary model result.
        body = pack_result(result, False)
        if CONSTRUCTED:
            body = sample(number, "Observation")
        preview.capture(number, taken, slot)
    return number, taken, started, ended, proof, body


class Link:
    def __init__(self):
        name = sys.argv[1]
        require(len(name) == 41 and name.startswith("rpadface-") and
                all(x in "0123456789abcdef" for x in name[9:]), "pipe name")
        self.pipe = P(K.CreateFileW("\\\\.\\pipe\\" + name, 0xc0000000, 0, None, 3, 0x30000, None))
        require(self.pipe.value != P(-1).value, "open pipe")
        pid = D()
        require(K.GetNamedPipeServerProcessId(self.pipe, c.byref(pid)) and pid.value == int(sys.argv[2]), "peer")
        self.run = None
        op, parent, sent, freq = self.receive()
        require(op == HELLO and parent == pid.value and freq == FREQ, "hello")
        self.send(PEER, os.getpid(), FREQ)
        op, number, self.origin, self.capability = self.receive()
        require(op == ORIGIN and number == 0 and 0 < self.origin <= sent and
                self.capability == CAPABILITY, "source capability")
        self.preview = Preview(pid.value, self.run, PICTURE_PIPE, MODE, model=True) if OBSERVE else None

    def send(self, op, number=0, value=0, at=None, body=b""):
        data = WIRE.pack(MAGIC, PROTOCOL, op, self.run, number, qpc() if at is None else at, value, 1) + body
        size = D()
        if not K.WriteFile(self.pipe, data, len(data), c.byref(size), None) or size.value != len(data):
            raise BrokenPipeError()

    def available(self):
        size = D()
        if not K.PeekNamedPipe(self.pipe, None, 0, None, c.byref(size), None):
            raise BrokenPipeError()
        return size.value >= WIRE.size

    def receive(self):
        data = c.create_string_buffer(WIRE.size)
        pos = 0
        while pos < WIRE.size:
            count = D()
            if not K.ReadFile(self.pipe, c.byref(data, pos), WIRE.size-pos, c.byref(count), None) or not count.value:
                raise BrokenPipeError()
            pos += count.value
        magic, version, op, session, number, at, value, generation = WIRE.unpack(data.raw)
        if self.run is None:
            self.run = session
        require((magic, version, session, generation) == (MAGIC, PROTOCOL, self.run, 1) and 0 < at <= qpc(),
                "session or clock")
        return op, number, at, value


def pump(link, task, executor):
    # Exactly one inference. A waiting offer is retained until the manager
    # acknowledges its successor; this also covers an Evaluate crossing Frame.
    slots = {}
    offered = running = None
    frame = beat = last_pulse = next_beat = next_frame = 0
    last_contact = time.monotonic()
    stopped = threading.Event()

    def watch():
        while not stopped.wait(.1):
            if time.monotonic() - last_contact >= 3.5:
                os._exit(74)

    threading.Thread(target=watch, daemon=True).start()
    link.send(READY, value=4 if MODE == "WrongCapability" else link.capability)
    start = qpc()
    cpu = time.process_time()
    while True:
        if link.available():
            op, number, when, value = link.receive()
            if op == STOP and number == 1:
                stopped.set()
                link.send(CLOSING, number)
                REPORT.update(stopBusy=running is not None and not running.done(),
                              elapsedMs=(qpc()-start)*1000/FREQ, cpuMs=(time.process_time()-cpu)*1000)
                if running is not None:
                    running.result()
                return
            if op == PULSE and last_pulse < number <= beat and qpc()-when < FREQ:
                last_contact = time.monotonic()
                last_pulse = number
            elif op in (WAITING, EVALUATE):
                require(number in slots and slots[number][0] == value, "unavailable pixels")
                if op == WAITING:
                    require(number == offered, "offer order")
                    slots = {number: slots[number]}
                    offered = None
                else:
                    require(running is None, "overlapping inference")
                    if number == offered:
                        offered = None
                    slot = slots.pop(number)
                    stamp = (value-link.origin)*1000//FREQ if VIDEO else -1
                    wrong_time = MODE == "WrongTime" and REPORT["calls"] == 4
                    link.send(TIMING, number, stamp + int(wrong_time))
                    if wrong_time:
                        time.sleep(5)
                        raise RuntimeError("manager did not reject timestamp mismatch")
                    running = executor.submit(infer, task, number, slot, stamp, link.preview)
                    del slot
            else:
                raise ValueError("command")
        if running is not None and running.done():
            num, taken, began, ended, proof, body = running.result()
            running = None
            link.send(PROOF, num, proof ^ int(MODE == "WrongProof" and REPORT["calls"] == 4), began)
            if OBSERVE:
                if MODE == "WrongBody":
                    body = sample(7, "Sequence")
                link.send(20, num, taken, ended, body)
            else:
                link.send(EMPTY, num, taken, ended)
        now = qpc()
        if now >= next_beat:
            beat += 1
            link.send(BEAT, beat)
            next_beat = now + FREQ//20
        if offered is None and now >= next_frame:
            frame += 1
            slots[frame] = capture(frame)
            require(len(slots) <= 2, "excess waiting pixels")
            REPORT["maxSlots"] = max(len(slots), REPORT["maxSlots"])
            offered = frame
            link.send(FRAME, frame, slots[frame][1], slots[frame][0])
            # Pace against the original clock. Skip a missed period instead of
            # generating a catch-up burst or accumulating loop sleep jitter.
            period = FREQ // FPS
            next_frame = next_frame + period if next_frame else now + period
            if next_frame <= now:
                next_frame = now + period
        time.sleep(.001)


def main():
    link = Link()
    stage = 1
    try:
        with ThreadPoolExecutor(max_workers=1) as executor:
            task = executor.submit(create).result()
            stage = 2
            pump(link, task, executor)
            stage = 3
            if OBSERVE:
                REPORT.update(previews=link.preview.produced, missed=link.preview.missed)
            if MODE == "SlowClose":
                save()
                time.sleep(10)
            before = qpc()
            executor.submit(task.close).result()
            REPORT["closeMs"] = (qpc()-before)*1000/FREQ
            save()
        link.send(BYE, 1)
        return 0
    except Exception:
        REPORT["error"] = ("worker failure stage %d" % stage) if OBSERVE else traceback.format_exc()
        save()
        link.send(ERROR, value=stage)
        return 75
    finally:
        K.CloseHandle(link.pipe)


if __name__ == "__main__":
    sys.exit(main())
