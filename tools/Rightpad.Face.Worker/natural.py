"""One local VIDEO observer. No camera API, recording, control or simulation."""
import ctypes as c
import hashlib
import importlib.util
import math
import os
from pathlib import Path
import struct
import sys
from types import SimpleNamespace as Item

root = Path(sys.executable).parent
k = c.WinDLL("kernel32", use_last_error=True)
P, D = c.c_void_p, c.c_uint32
k.CreateFileW.restype = P
k.CreateFileW.argtypes = [c.c_wchar_p, D, D, P, D, D, P]
request = struct.Struct("<qqq")
reply = struct.Struct("<qqqqii5d")
names = ("eyeBlinkLeft", "eyeBlinkRight", "browInnerUp", "browOuterUpLeft",
         "browOuterUpRight", "jawLeft", "jawRight")
size = 1280*720*4


def check(ok):
    if not ok:
        raise ValueError("invalid observation")


def clock(func=k.QueryPerformanceCounter):
    value = c.c_int64()
    check(func(c.byref(value)))
    return value.value


freq = clock(k.QueryPerformanceFrequency)


def direct_blinks(result):
    groups = result.face_blendshapes
    if not groups:
        return (0, 0, -1., -1., -1., -1., -1.)
    check(len(groups) == 1)
    scores = {}
    for cat in groups[0]:
        if cat.category_name in ("eyeBlinkLeft", "eyeBlinkRight"):
            check(cat.category_name not in scores and 0 <= cat.score <= 1)
            scores[cat.category_name] = cat.score
    return (1, 1, scores["eyeBlinkLeft"], scores["eyeBlinkRight"], -1., -1., -1.)


def interpret(result):
    faces, groups = result.face_landmarks, result.face_blendshapes
    check(len(faces) == len(groups) <= 1 and not result.facial_transformation_matrixes)
    if not faces:
        return (0, 0, -1., -1., -1., -1., -1.)
    points = faces[0]
    check(len(points) == 478)
    scores = {}
    for cat in groups[0]:
        name = cat.category_name
        if name in names:
            check(name not in scores and 0 <= cat.score <= 1)
            scores[name] = cat.score
    a, b, inner, l, r, j, h = (scores.get(name, -1.) for name in names)
    brow = min(inner, l, r) if min(inner, l, r) >= 0 and abs(l-r) <= .40 else -1.

    # These bits only test in-frame geometry, never certify visibility or identity.
    def inside(*indices):
        return all(0 <= points[i].x <= 1 and 0 <= points[i].y <= 1 for i in indices)

    flags = 0
    if inside(33, 263) and points[33].x < points[263].x:
        if inside(386, 374, 159, 145) and min(a, b) >= 0:
            flags |= 1
        if inside(334, 105, 336, 107) and brow >= 0:
            flags |= 2
        if inside(152, 172, 397) and min(j, h) >= 0:
            flags |= 4
    # Retain raw jaw scores only. A plausible mesh can be inferred behind the mask.
    return (1, flags, a if flags & 1 else -1., b if flags & 1 else -1.,
            brow if flags & 2 else -1., j if flags & 4 else -1., h if flags & 4 else -1.)


def self_check():
    points = [Item(x=.5, y=.5)]*478
    points[33] = Item(x=.4, y=.5)
    scores = [Item(category_name=n, score=s) for n, s in zip(names, (.91,.07,.8,.7,.6,.1,.9))]
    result = Item(face_landmarks=[points], face_blendshapes=[scores[::-1]], facial_transformation_matrixes=[])
    check(direct_blinks(Item(face_blendshapes=[scores[::-1]])) == (1,1,.91,.07,-1.,-1.,-1.))
    check(direct_blinks(Item(face_blendshapes=[])) == (0,0,-1.,-1.,-1.,-1.,-1.))
    check(interpret(result) == (1,7,.91,.07,.6,.1,.9))
    points[152] = Item(x=1.1, y=.5)
    check(interpret(result) == (1,3,.91,.07,.6,-1.,-1.))
    points[152] = points[0]
    result.face_blendshapes = [scores[1:]]
    check(interpret(result) == (1,6,-1.,-1.,.6,.1,.9))
    for bad in ([], [scores,scores], [scores+scores[:1]], [[Item(category_name=names[0], score=math.nan)]]):
        result.face_blendshapes = bad
        try:
            interpret(result)
        except ValueError:
            continue
        raise RuntimeError("adapter allowed malformed data")


def load():
    global np, mp
    check(sys.version_info[:3] == (3,14,11) and sys.flags.isolated and sys.flags.no_site
          and sys.dont_write_bytecode and c.sizeof(P) == 8)
    check(list(map(Path, sys.path)) == [root / "python314.zip", root, root / "packages"])
    check(importlib.util.find_spec("sounddevice") is None)
    model = (root.parent / "model/face_landmarker.task").read_bytes()
    dll = root / "packages/mediapipe/tasks/c/libmediapipe.dll"
    check(hashlib.sha256(model).hexdigest() == "64184e229b263107bc2b804c6625db1341ff2bb731874b0bcc2fe6544e0bc9ff")
    check(hashlib.sha256(dll.read_bytes()).hexdigest() == "ac9d4a1fd9869dfce2d66ccca5bb6f658c0b66421d75a9226d8364c28021af3d")
    work = Path.cwd()
    os.environ.update(TEMP=str(work), TMP=str(work), MPLCONFIGDIR=str(work / "mpl"),
                      MPLBACKEND="Agg", OPENBLAS_NUM_THREADS="1")
    def guard(event, args):
        if event in ("subprocess.Popen", "os.system"):
            raise PermissionError(event)
    sys.addaudithook(guard)
    import numpy as np
    import mediapipe as mp
    from mediapipe.tasks.python.core import mediapipe_c_bindings
    from mediapipe.tasks.python.audio.core import audio_record
    check(Path(mediapipe_c_bindings.load_raw_library()._name) == dll)
    check(mp.__version__ == "1.4.0" and np.__version__ == "2.5.5" and audio_record.sd is None)
    base, v = mp.tasks.BaseOptions, mp.tasks.vision
    return v.FaceLandmarker.create_from_options(v.FaceLandmarkerOptions(
        base_options=base(model_asset_buffer=model, delegate=base.Delegate.CPU, cpu_num_threads=1),
        running_mode=v.RunningMode.VIDEO, num_faces=1, output_face_blendshapes=True))


optical_reply = struct.Struct("<21d")
oval = (10,338,297,332,284,251,389,356,454,323,361,288,397,365,379,378,400,377,
        152,148,176,149,150,136,172,58,132,93,234,127,162,21,54,103,67,109)
eyes = ((362,263,385,380,386,374,387,373), (33,133,160,144,159,145,158,153))


joint_reply = struct.Struct("<qq10d")
# Outside the signed diagonal of a 1920x1080 frame. -1 is a possible gap.
absent = -4096.


def joint_values(result, width, height):
    if not result.face_landmarks:
        return (-1., -1.) + (absent,)*8
    points = result.face_landmarks[0]
    scores = {}
    for cat in result.face_blendshapes[0]:
        if cat.category_name in ("eyeSquintLeft", "eyeSquintRight"):
            check(cat.category_name not in scores and 0 <= cat.score <= 1)
            scores[cat.category_name] = cat.score

    def point(i):
        p = points[i]
        if 0 <= p.x <= 1 and 0 <= p.y <= 1:
            return p.x*width, p.y*height

    def measure(indices):
        a, b, *lids = map(point, indices)
        if a is None or b is None:
            return (absent,)*4
        dx, dy = b[0]-a[0], b[1]-a[1]
        span = math.hypot(dx, dy)
        if span < 4 or dx <= 0:
            return (absent,)*4
        return (span,) + tuple(
            absent if u is None or v is None else
            ((v[1]-u[1])*dx-(v[0]-u[0])*dy)/span
            for u, v in zip(lids[::2], lids[1::2]))

    return (scores.get("eyeSquintLeft", -1.), scores.get("eyeSquintRight", -1.)) + (
        measure(eyes[0]) + measure(eyes[1]))


def joint_fixture():
    points = [Item(x=.5, y=.5)]*478
    for indices, x, gaps in zip(eyes, (400,200), ((8,12,-1),(6,9,6))):
        points[indices[0]] = Item(x=x/640, y=.5)
        points[indices[1]] = Item(x=(x+40)/640, y=.5)
        for i, g in enumerate(gaps):
            points[indices[3+2*i]] = Item(x=.5, y=(180+g)/360)
    scores = [Item(category_name="eyeSquintRight", score=.2),
              Item(category_name="eyeSquintLeft", score=.7)]
    obj = Item(face_landmarks=[points], face_blendshapes=[scores])
    first = joint_values(obj, 640, 360)
    check(np.allclose(first, (.7,.2,40,8,12,-1,40,6,9,6)))
    points[386] = Item(x=math.nan,y=.5)
    scores.pop()
    check(np.allclose(joint_values(obj,640,360), (-1,.2,40,8,absent,-1,40,6,9,6)))
    for bad in (scores[0], Item(category_name="eyeSquintLeft",score=math.inf)):
        obj.face_blendshapes = [scores+[bad]]
        try:
            joint_values(obj,640,360)
        except ValueError:
            continue
        raise RuntimeError("invalid squint accepted")
    return joint_reply.pack(0,0,*first)


def scaled_edge(lum):
    # Box-average to a common 40 x 20 eye region before measuring texture.
    def weights(n, target):
        cells = np.arange(n,dtype=np.float32)
        bounds = np.linspace(0,n,target+1,dtype=np.float32)[:,None]
        return np.diff(np.clip(bounds-cells,0,1),axis=0)*(target/n)
    h,w = lum.shape
    tile = weights(h,20) @ lum @ weights(w,40).T
    lap = tile[2:,1:-1]+tile[:-2,1:-1]+tile[1:-1,2:]+tile[1:-1,:-2]-4*tile[1:-1,1:-1]
    return float(np.sqrt(np.mean(lap*lap)))


def residual(lum):
    # Robust high-frequency residual. Edges, compression and denoising affect it too.
    d = lum[:-1,:-1]-lum[1:,:-1]-lum[:-1,1:]+lum[1:,1:]
    return float(np.median(np.abs(d)) / 2)


def optics(result, rgb, compare=False, noise=None, centers=None):
    """Only the local eye viewer also receives two transient patch centers. No crop is sent."""
    if not result.face_landmarks:
        return (-1.,)*21
    points = result.face_landmarks[0]
    h, w = rgb.shape[:2]

    def valid(indices):
        return all(0 <= points[i].x <= 1 and 0 <= points[i].y <= 1 for i in indices)

    box = (-1.,)*7
    if valid(oval):
        x = [points[i].x for i in oval]
        y = [points[i].y for i in oval]
        dx, dy = max(x)-min(x), max(y)-min(y)
        if dx > 0 and dy > 0:
            box = tuple(v*100 for v in (dx, dy, min(x), 1-max(x), min(y), 1-max(y), dx*dy))

    def eye(indices, side):
        if not valid(indices):
            return (-1.,)*7
        coords = [(points[i].x*w, points[i].y*h) for i in indices]
        (x, y), (u, v) = coords[:2]
        dx, dy = u-x, v-y
        width = math.hypot(dx, dy)
        if width < 4 or dx <= 0:
            return (-1.,)*7
        # Project each upper-to-lower segment onto the normal of the eye axis.
        gaps = [((d-b)*dx-(c-a)*dy)/width
                for (a,b),(c,d) in zip(coords[2::2], coords[3::2])]
        geometry = (width, sum(gaps)/3, gaps[1]) if all(0 <= g <= width for g in gaps) else (width,-1.,-1.)
        cx, cy = round((x+u)/2), round((y+v)/2)
        rx, ry = round(.625*width), round(.33*width)
        if cx-rx<0 or cy-ry<0 or cx+rx>=w or cy+ry>=h or ry<2:
            return geometry + (-1.,)*4
        if centers is not None:
            centers[side*2:side*2+2] = [cx,cy]
        patch = rgb[cy-ry:cy+ry+1,cx-rx:cx+rx+1].astype(np.float32)
        lum = .299*patch[:,:,0] + .587*patch[:,:,1] + .114*patch[:,:,2]
        if noise is not None:
            noise[side] = residual(lum)
        lap = (lum[2:,1:-1]+lum[:-2,1:-1]+lum[1:-1,2:]+lum[1:-1,:-2]-4*lum[1:-1,1:-1])
        return geometry + (float(lum.mean()), float(lum.std()), float(np.sqrt(np.mean(lap*lap))),
                           scaled_edge(lum) if compare else 100*float(np.mean((lum<=5) | (lum>=250))))

    return box + eye(eyes[0], 0) + eye(eyes[1], 1)


def optics_test():
    rgb = np.full((360,640,3), 100, dtype=np.uint8)
    obj = Item(face_landmarks=[])
    check(optics(obj,rgb)==(-1.,)*21)
    pts = [Item(x=.5,y=.5)]*478
    obj.face_landmarks = [pts]
    pts[10],pts[152] = Item(x=.25,y=.125),Item(x=.75,y=.875)
    for indices, x, gap in zip(eyes,(400,200),(12,6)):
        for i,(xx,yy) in zip(indices,[(x-20,180),(x+20,180)]+[(x,180-gap/2),(x,180+gap/2)]*3):
            pts[i]=Item(x=xx/640,y=yy/360)
    noise = [-1., -1.]
    centers=[-1]*4
    first=optics(obj,rgb,noise=noise,centers=centers)
    check(centers == [400,180,200,180])
    check(noise==[0.,0.] and residual(np.array([[0.,4.],[4.,0.]]))==4.)
    check(first[:7]==(50.,75.,25.,25.,12.5,12.5,37.5))
    check(np.allclose(first[7:14], (40,12,12,100,0,0,0),atol=.001) and abs(first[15]-6)<.001)
    rgb[:,400:]=220
    check(optics(obj,rgb)[12]>10 and optics(obj,rgb)[19]<.001)
    step = rgb[170:190,380:420,0].astype(np.float32)
    check(scaled_edge(step)>10 and abs(scaled_edge(step)-scaled_edge(step.repeat(3,0).repeat(3,1)))<.001)
    check(optics(obj,rgb,True)[13]>10 and optics(obj,rgb,True)[20]<.001)
    pts[386]=Item(x=-.1,y=.5)
    pts[10]=Item(x=1.1,y=.5)
    centers=[-1]*4
    cropped=optics(obj,rgb,centers=centers)
    check(cropped[:14]==(-1.,)*14 and cropped[14]>0 and centers==[-1,-1,200,180])


def serve(pipe, mode):
    def send(data):
        n = D()
        check(k.WriteFile(pipe, data, len(data), c.byref(n), None) and n.value == len(data))

    def read(buf):
        pos, n = 0, D()
        while pos < len(buf):
            check(k.ReadFile(pipe, c.byref(buf, pos), len(buf)-pos, c.byref(n), None) and n.value)
            pos += n.value

    offline = mode.endswith("offline")
    direct = mode.startswith("direct-")
    joint = mode.startswith("joint-")
    eye_view = mode.startswith("joint-eyes-")
    rates = joint or mode.startswith("rates-")
    comparing = direct or rates or mode.startswith("compare")
    measuring = not direct and (mode.startswith("optics-") or comparing)
    height = 1080 if direct or rates else int(mode.split("-")[0][7:]) if comparing else 720
    width = height*16//9
    size = width*height*4
    if offline:
        self_check()
    raw = c.create_string_buffer(size)
    header = c.create_string_buffer(request.size)
    with load() as task:
        if offline and measuring:
            optics_test()
        tag = b"RFE1" if eye_view else b"RFB1" if direct else b"RFJ1" if joint else b"RFR1" if rates else b"RCO1" if comparing else b"ROP1" if measuring else b"RNO1"
        send(struct.pack("<4sIqq", tag, (height if comparing else 0)+(1 if offline else 2), freq, os.getpid()))
        if joint and offline:
            send(joint_fixture())
        rgb = np.empty((height,width,3), dtype=np.uint8)
        bgra = np.frombuffer(raw, np.uint8).reshape(height,width,4)
        sequence = 0
        last = -1
        while True:
            read(header)
            num, at, length = request.unpack(header.raw)
            if (num, at, length) == (0,0,0):
                break
            stamp = at*1000//freq
            check(num == sequence+1 and 0 < at <= clock() and length == size and stamp > last)
            sequence, last = num, stamp
            read(raw)
            digest = hashlib.sha256(raw).digest()
            for i in range(3):
                rgb[:,:,i] = bgra[:,:,2-i]
            image = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
            view = image.numpy_view()
            check(view.shape == rgb.shape and view.dtype == np.uint8 and not image.uses_gpu()
                  and np.array_equal(view, rgb))
            if mode == "joint-eyes-transfer-offline":
                # Counterclockwise 22 degrees, reduced non-face quadrants.
                y,x=height//2,width//2
                check(tuple(view[0,0])==(0,0,0) and tuple(view[-1,-1])==(0,0,0))
                check(tuple(view[y,x-200])==(0,128,255) and tuple(view[y,x+200])==(255,0,0))
                check(tuple(view[y-200,x])==(255,128,0) and tuple(view[y+200,x])==(0,0,255))
            elif mode in ("joint-near-offline", "direct-offline"):
                # Raw quadrant pattern rotated clockwise, without a mirror.
                y, x = height // 2, width // 2
                check(tuple(view[0, 0]) == (0, 0, 0) and tuple(view[-1, -1]) == (0, 0, 0))
                check(tuple(view[y, x-200]) == (0, 0, 255) and tuple(view[y, x+200]) == (255, 128, 0))
                check(tuple(view[y-200, x]) == (0, 128, 255) and tuple(view[y+200, x]) == (255, 0, 0))
            elif offline:
                check(tuple(view[0,0]) == (255,0,0) and tuple(view[-1,-1]) == (0,128,255))
            began = clock()
            result = task.detect_for_video(image, stamp)
            ended = clock()
            check(isinstance(result, mp.tasks.vision.FaceLandmarkerResult))
            values = direct_blinks(result) if direct else interpret(result)
            check(not offline or values[0] == 0)
            noise = [-1., -1.] if rates else None
            centers = [-1]*4 if eye_view else None
            extra = optical_reply.pack(*optics(result, view, comparing, noise, centers)) if measuring else b""
            if rates:
                extra += struct.pack("<dd", *noise)
            if joint:
                extra += joint_reply.pack(num, at, *joint_values(result, width, height))
            if eye_view:
                extra += struct.pack("<qq4i",num,at,*centers)
            send(reply.pack(num, at, began, ended, *values) + digest + extra)
            del view, image, result, values, digest, centers, extra
        rgb.fill(0)
        c.memset(raw, 0, size)
    send(b"DONE")


def main():
    _, name, parent, mode = sys.argv
    modes = {f"compare{h}-{m}" for h in (720,1080,2160) for m in ("offline","view")}
    modes.update(("direct-offline","direct-view"))
    modes.update(("joint-eyes-offline","joint-eyes-view","joint-eyes-transfer-offline"))
    check(mode in modes.union(("offline","view","optics-offline","optics-view","rates-offline","rates-view","joint-offline","joint-near-offline","joint-view")) and len(name) == 40 and name.startswith("rpnatur-")
          and all(x in "0123456789abcdef" for x in name[8:]))
    pipe = P(k.CreateFileW("\\\\.\\pipe\\" + name, 0xc0000000, 0, None, 3, 0x30000, None))
    check(pipe.value != P(-1).value)
    try:
        pid = D()
        check(k.GetNamedPipeServerProcessId(pipe, c.byref(pid)) and pid.value == int(parent))
        serve(pipe, mode)
    finally:
        k.CloseHandle(pipe)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        sys.exit(72)
