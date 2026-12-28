"""Guide worker. One channel, in-memory eye tiles, bounded numeric summaries only."""
import ctypes as c
import hashlib
import importlib.util
import os
from pathlib import Path
import struct
import sys

root = Path(__file__).resolve().parent
_, path, mode, name, parent = sys.argv
assert not sys.flags.optimize and Path(path) == root
assert mode in ("offline", "view")
assert len(name) == 40 and name.startswith("rpguide-") and all(x in "0123456789abcdef" for x in name[8:])
spec = importlib.util.spec_from_file_location("pipeline", root/"replay.py")
rp = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rp)
np, cv2, old = rp.np, rp.cv2, rp.old
k, check = old.k, old.check
k.OpenEventW.argtypes = [old.D, c.c_int, c.c_wchar_p]
k.OpenEventW.restype = old.P
k.WaitForSingleObject.argtypes = [old.P, old.D]
size = 1920*1080*4
timeline = struct.Struct("<13q")
methods = ("blink", "blinkcnn", "intel")
phases = ("prep","natural","watch","rest1","left1","rest2","right1","rest3","left2","rest4","right2","end")


class Signal:
    def __init__(self, handle):
        self.handle = handle

    def is_set(self):
        status = k.WaitForSingleObject(self.handle, 0)
        check(status in (0, 258))
        return status == 0


def paired(label, event, rows, offset):
    # Common interval beginning at a BlinkCNN change. No per-frame export.
    start = event["startUs"]
    limit = min(start+160_000, event["bothBackUs"] or start+160_000)
    window = [r for r in rows if r["group"] == event["group"] and start <= r["us"] < limit]
    def means(key):
        pairs = [(r["L"+key], r["R"+key]) for r in window]
        usable = [(l,r) for l,r in pairs if l is not None and r is not None and l >= 0 and r >= 0]
        if not usable:
            return "?"
        l, r = np.mean(usable, axis=0)
        return f"{l:.3f},{r:.3f}/{len(usable)}"
    return (f"PAIRED {label} startMs={round((start-offset)/1000)} n={len(window)} " +
            " ".join(k+"="+means(k) for k in ("blink","squint","closure","blinkcnn","intel")))


def summarize(clip, models, marks):
    check(len(marks) == 13 and all(a < b for a, b in zip(marks, marks[1:])))
    # Use actual UI announcements, never response times or scheduled cue offsets.
    clip.rows[:] = [retain(row, marks) for row in clip.rows]
    start = rp.clock()
    rows = rp.compare(clip, models, marks[1])
    replay_ms = round((rp.clock()-start)/1e6)
    result = [f"GUIDE frames={len(rows)} usable={sum(r['status']=='ok' for r in rows)} bytes={clip.used} replayMs={replay_ms}"]
    for idx, label in enumerate(phases):
        group = [r for r in rows if marks[idx] <= r["us"] < marks[idx+1]]
        valid = [r for r in group if r["status"] == "ok"]
        missing = sum(r["Lclosure"] is None or r["Rclosure"] is None for r in valid)
        result.append(f"BLOCK {label} frames={len(group)} usable={len(valid)} geometryMissing={missing}")
    for key in methods:
        rest = [[r[s+key] for s in "LR"] for r in rows if r["status"] == "ok"
                and marks[0] <= r["us"] < marks[1] and all(0 <= r[s+key] <= 1 for s in "LR")]
        if len(rest) < 45:
            result.append(f"REFERENCE {key} insufficient={len(rest)}")
            continue
        base = np.median(rest, axis=0)
        episodes = rp.episodes(rows, key, marks[1], base)
        result.append(f"REFERENCE {key} n={len(rest)} L={base[0]:.4f} R={base[1]:.4f} changes={len(episodes)}")
        for i, label in enumerate(phases):
            clip.check()
            block = [e for e in episodes if marks[i] <= e["startUs"] < marks[i+1]]
            if not block:
                continue
            result.append(f"CHANGES {key} {label} total={len(block)}")
            for e in block[:6]:
                def delta(field):
                    return "?" if e[field] is None else str(round((e[field]-marks[i])/1000))
                result.append(f"EVENT {key} {label} startMs={delta('startUs')} Lms={delta('LfirstUs')} "
                              f"Rms={delta('RfirstUs')} Lpeak={e['Lpeak']:.4f} Rpeak={e['Rpeak']:.4f} "
                              f"startDiff={e['LminusRAtStart']:.4f} backMs={delta('bothBackUs')} "
                              f"end={e['end']} missing={e['samePairGeometryMissing']}")
                if key == "blinkcnn":
                    result.append(paired(label, e, rows, marks[i]))
    text = ("\n".join(result)+"\n").encode("ascii")
    check(0 < len(text) <= 65536)
    return text


def retain(row, marks):
    if marks[0] <= row.us < marks[-1]:
        return row
    for tile, _ in row.tiles:
        tile.fill(0)
    return rp.Sample(row.seq, row.us, row.group, "outside", None, ())


class Channel:
    def __init__(self, pipe):
        self.pipe = pipe

    def send(self, data):
        n = old.D()
        check(k.WriteFile(self.pipe, data, len(data), c.byref(n), None) and n.value == len(data))

    def read(self, buf):
        pos, n = 0, old.D()
        while pos < len(buf):
            check(k.ReadFile(self.pipe, c.byref(buf, pos), len(buf)-pos, c.byref(n), None) and n.value)
            pos += n.value


def collect(channel, clip):
    raw = c.create_string_buffer(size)
    header = c.create_string_buffer(old.request.size)
    rgb = np.empty((1080,1920,3), np.uint8)
    bgra = np.frombuffer(raw, np.uint8).reshape(1080,1920,4)
    seq, last = 0, -1
    try:
        with old.load() as detector:
            channel.send(struct.pack("<4sIqq", b"RPG1", 1 if mode=="offline" else 2, old.freq, os.getpid()))
            while True:
                channel.read(header)
                num, at, length = old.request.unpack(header.raw)
                if num == 0:
                    check(at == 0 and length in (0, timeline.size))
                    if length == 0:
                        return None
                    buf = c.create_string_buffer(length)
                    channel.read(buf)
                    marks = timeline.unpack(buf.raw)
                    check(0 < marks[0] < marks[-1] <= old.clock())
                    return [m*1_000_000//old.freq for m in marks]
                stamp = at*1000//old.freq
                check(num == seq+1 and 0 < at <= old.clock() and length == size and stamp > last)
                seq, last = num, stamp
                channel.read(raw)
                proof = hashlib.sha256(raw).digest()
                cv2.cvtColor(bgra, cv2.COLOR_BGRA2RGB, dst=rgb)
                image = old.mp.Image(image_format=old.mp.ImageFormat.SRGB, data=rgb)
                begin = old.clock()
                result = detector.detect_for_video(image, stamp)
                end = old.clock()
                values = old.interpret(result)
                eyes, reading = rp.measurements(result, rgb.shape)
                clip.add(num, at*1_000_000//old.freq, (old.clock()-at)*1_000_000//old.freq,
                         rgb, eyes, reading)
                valid = clip.rows[-1].status == "ok"
                channel.send(old.reply.pack(num, at, begin, end, *values)+proof+bytes([valid]))
                del image, result, reading, eyes
    finally:
        rgb.fill(0)
        c.memset(raw, 0, size)


def serve(channel, signal):
    models = (rp.screen.EyeModel(True), rp.screen.EyeModel(False))
    summary = None
    with rp.Clip() as clip:
        marks = collect(channel, clip)
        if marks is not None:
            clip.cancel = signal
            channel.send(b"PLAY")
            try:
                summary = summarize(clip, models, marks)
                clip.check()
            except rp.Cancelled:
                summary = None
    check(not clip.rows and clip.used == 0 and clip.closed)
    if summary is None or signal.is_set():
        channel.send(b"STOP")
    else:
        channel.send(b"DONE"+struct.pack("<I", len(summary))+summary)


def main():
    pipe = old.P(k.CreateFileW("\\\\.\\pipe\\"+name, 0xc0000000, 0, None, 3, 0x30000, None))
    check(pipe.value != old.P(-1).value)
    try:
        pid = old.D()
        check(k.GetNamedPipeServerProcessId(pipe, c.byref(pid)) and pid.value == int(parent))
        handle = old.P(k.OpenEventW(0x100000, False, "Local\\"+name))
        check(handle.value)
        try:
            serve(Channel(pipe), Signal(handle))
        finally:
            k.CloseHandle(handle)
    finally:
        k.CloseHandle(pipe)


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        # No exception messages containing frame contents.
        sys.exit(72)
