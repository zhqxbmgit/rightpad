"""Single-face CPU VIDEO locator. No camera, training, classifiers, audio or recording."""
import ctypes as c
import hashlib
import importlib.util
import math
import os
from pathlib import Path
import re
import struct
import sys
from types import SimpleNamespace

root = Path(sys.executable).parent
kernel = c.WinDLL("kernel32", use_last_error=True)
P, D = c.c_void_p, c.c_uint32
kernel.CreateFileW.restype = P
kernel.CreateFileW.argtypes = [c.c_wchar_p, D, D, P, D, D, P]
request = struct.Struct("<qqqqii")
coordinates = struct.Struct("<qqii16d")
width, height = 1920, 1080
size = width * height * 4
missing = (0.,) * 8


def require(value):
    if not value:
        raise ValueError("location contract")


def ticks(func=kernel.QueryPerformanceCounter):
    value = c.c_int64()
    require(func(c.byref(value)))
    return value.value


freq = ticks(kernel.QueryPerformanceFrequency)


def positions(mesh, indices):
    points = [mesh[i] for i in indices]
    if not all(math.isfinite(p.x) and math.isfinite(p.y) and
               0 <= p.x * width <= width - 1 and 0 <= p.y * height <= height - 1
               for p in points):
        return None
    return tuple(t for p in points for t in (p.x * width, p.y * height))


def corners(faces):
    if not faces:
        return 0, 0, missing, missing
    if len(faces) != 1 or len(faces[0]) != 478:
        return 1, 0, missing, missing
    # Anatomical left first. The non-mirrored input has increasing X from
    # the inner to outer left corner and from the outer to inner right corner.
    values = positions(faces[0], (362, 263, 33, 133))
    if not values or not values[4] < values[6] < values[0] < values[2]:
        return 1, 0, missing, missing
    # Independent of eyelid spacing. A clipped forehead disables the extra
    # check only, never the original corner path.
    support = positions(faces[0], (127, 356, 168, 10))
    if not support or not support[0] < support[4] < support[2] or support[7] >= support[5]:
        return 2, 0, values, missing
    return 2, 1, values, support


def verify_adapter():
    points = [SimpleNamespace(x=.5, y=.5)] * 478
    for i, x in ((362, 1050), (263, 1120), (33, 880), (133, 950)):
        points[i] = SimpleNamespace(x=x/width, y=.5)
    status, extra, values, support = corners([points])
    require(status == 2 and extra == 0 and support == missing and all(abs(a-b) < 1e-9 for a, b in
            zip(values, (1050, 540, 1120, 540, 880, 540, 950, 540))))
    require(corners([]) == (0, 0, missing, missing) and corners([points, points]) == (1, 0, missing, missing))
    require(corners([points[:-1]]) == (1, 0, missing, missing))
    for i, x, y in ((127, 800, 520), (356, 1200, 520), (168, 1000, 535), (10, 1000, 290)):
        points[i] = SimpleNamespace(x=x/width, y=y/height)
    status, extra, values, support = corners([points])
    require(status == 2 and extra == 1)
    points[10] = SimpleNamespace(x=.5, y=-.1)
    require(corners([points]) == (2, 0, values, missing))
    for x in (0., -.1, 1., math.nan, math.inf):
        points[263].x = x
        require(corners([points]) == (1, 0, missing, missing))
    return values + support


def load():
    global mp, np
    require(sys.version_info[:3] == (3, 14, 11) and sys.flags.isolated and sys.flags.no_site
            and sys.dont_write_bytecode and c.sizeof(P) == 8)
    require(list(map(Path, sys.path)) == [root / "python314.zip", root, root / "packages"])
    require(importlib.util.find_spec("sounddevice") is None)
    model = (root.parent / "model/face_landmarker.task").read_bytes()
    dll = root / "packages/mediapipe/tasks/c/libmediapipe.dll"
    require(hashlib.sha256(model).hexdigest() == "64184e229b263107bc2b804c6625db1341ff2bb731874b0bcc2fe6544e0bc9ff")
    require(hashlib.sha256(dll.read_bytes()).hexdigest() == "ac9d4a1fd9869dfce2d66ccca5bb6f658c0b66421d75a9226d8364c28021af3d")
    work = Path.cwd()
    os.environ.update(TEMP=str(work), TMP=str(work), MPLCONFIGDIR=str(work / "mpl"),
                      MPLBACKEND="Agg", OPENBLAS_NUM_THREADS="1", OMP_NUM_THREADS="1",
                      CUDA_VISIBLE_DEVICES="-1")

    def guard(event, args):
        if event in ("subprocess.Popen", "os.system", "socket.connect"):
            raise PermissionError(event)
    sys.addaudithook(guard)
    import numpy as np
    import mediapipe as mp
    from mediapipe.tasks.python.core import mediapipe_c_bindings
    from mediapipe.tasks.python.audio.core import audio_record
    require(Path(mediapipe_c_bindings.load_raw_library()._name) == dll)
    require(mp.__version__ == "1.4.0" and np.__version__ == "2.5.5" and audio_record.sd is None)
    base, v = mp.tasks.BaseOptions, mp.tasks.vision
    return v.FaceLandmarker.create_from_options(v.FaceLandmarkerOptions(
        base_options=base(model_asset_buffer=model, delegate=base.Delegate.CPU, cpu_num_threads=1),
        running_mode=v.RunningMode.VIDEO, num_faces=1, output_face_blendshapes=False,
        output_facial_transformation_matrixes=False))


def serve(pipe, offline):
    def send(data):
        n = D()
        require(kernel.WriteFile(pipe, data, len(data), c.byref(n), None) and n.value == len(data))

    def read(buf):
        pos, n = 0, D()
        while pos < len(buf):
            require(kernel.ReadFile(pipe, c.byref(buf, pos), len(buf)-pos, c.byref(n), None) and n.value)
            pos += n.value

    raw = c.create_string_buffer(size)
    header = c.create_string_buffer(request.size)
    with load() as task:
        send(struct.pack("<4sIqq", b"RBC3", 1 if offline else 2, freq, os.getpid()))
        if offline:
            send(struct.pack("<16d", *verify_adapter()))
        rgba = np.frombuffer(raw, np.uint8).reshape(height, width, 4)
        sequence = previous = 0
        last_time = last_source = -1
        try:
            while True:
                read(header)
                if header.raw == bytes(request.size):
                    break
                num, capture, at, source, slot, length = request.unpack(header.raw)
                stamp = at * 1000 // freq
                require(num == sequence+1 and capture > previous and 0 < at <= ticks() and
                        source > last_source and 0 <= slot < 3 and length == size and stamp > last_time)
                sequence, previous, last_time, last_source = num, capture, stamp, source
                read(raw)
                digest = hashlib.sha256(raw).digest()
                image = mp.Image(image_format=mp.ImageFormat.SRGBA, data=rgba)
                require(not image.uses_gpu())
                if offline:
                    require(np.array_equal(image.numpy_view(), rgba))
                began = ticks()
                result = task.detect_for_video(image, stamp)
                ended = ticks()
                require(isinstance(result, mp.tasks.vision.FaceLandmarkerResult)
                        and not result.face_blendshapes and not result.facial_transformation_matrixes)
                status, extra, values, support = corners(result.face_landmarks)
                send(header.raw + coordinates.pack(began, ended, status, extra, *values, *support) + digest)
                del image, result, values, support, digest
                c.memset(raw, 0, size)
        finally:
            c.memset(raw, 0, size)
            c.memset(header, 0, request.size)
    send(b"DONE")


def main():
    _, name, parent, mode = sys.argv
    require(mode in ("pattern", "once") and re.fullmatch(r"rpguide-[0-9a-f]{32}", name))
    pipe = P(kernel.CreateFileW("\\\\.\\pipe\\" + name, 0xc0000000, 0, None, 3, 0x30000, None))
    require(pipe.value != P(-1).value)
    try:
        pid = D()
        require(kernel.GetNamedPipeServerProcessId(pipe, c.byref(pid)) and pid.value == int(parent))
        serve(pipe, mode == "pattern")
    finally:
        kernel.CloseHandle(pipe)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        sys.exit(72)
