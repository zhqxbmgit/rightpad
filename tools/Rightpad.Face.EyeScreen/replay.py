"""Offline eye pipeline. Only the pinned synthetic fixture driver writes numeric results."""
from dataclasses import dataclass
from pathlib import Path
from time import perf_counter_ns, sleep
from threading import Event, Timer
import csv
import hashlib
import importlib.util
import math
import sys
import weakref


def module(name):
    spec = importlib.util.spec_from_file_location(name, Path(__file__).with_name(name + ".py"))
    obj = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(obj)
    return obj


if __name__ == "__main__":
    assert sys.argv[2] in ("boundaries", "compare", "interrupt", "fault", "restart")
screen, old = module("screen"), module("natural")
np, cv2 = screen.np, screen.cv2
clock = perf_counter_ns
LEFT, RIGHT = (362, 263), (33, 133)


class Cancelled(Exception):
    pass


@dataclass(frozen=True)
class Readings:
    blink: tuple
    joint: tuple  # squint L/R, then two (width, signed gap A/B/C) tuples


@dataclass(frozen=True)
class Sample:
    seq: int
    us: int
    group: int
    status: str
    old: Readings | None
    tiles: tuple


def measurements(result, shape):
    h, w = shape[:2]
    raw = old.interpret(result)
    if not raw[0]:
        return None, None
    pts = result.face_landmarks[0]
    eyes = tuple(tuple((pts[i].x*w, pts[i].y*h) for i in pair) for pair in (LEFT, RIGHT))
    return eyes, Readings(tuple(raw[2:4]), old.joint_values(result, w, h))


def tile_bounds(shape, eye):
    if eye is None or not np.isfinite(eye).all():
        return None
    (x, y), (u, v) = eye
    span = math.hypot(u-x, v-y)
    if u <= x or span < 4:
        return None
    cx, cy = round((x+u)/2), round((y+v)/2)
    # Keep the original pixel grid and an even origin for round-to-even pixel centres.
    radius = max(span, round(1.8*span)*(abs(u-x)+abs(v-y))/(2*span))
    pad = math.ceil(radius)+2
    l, t = (cx-pad) & ~1, (cy-pad) & ~1
    r, b = cx+pad, cy+pad
    if max(r-l, b-t) > 256 or min(l, t) < 0 or r > shape[1] or b > shape[0]:
        return None
    return l, t, r, b


class Clip:
    """One owner and one writer. Seal before playback. Never queue a full frame."""
    def __init__(self, limit=384*1024*1024, count=3840):
        self.limit, self.count = limit, count
        self.rows, self.used = [], 0
        self.cancel = Event()
        self.closed = self.sealed = False
        self.group = 0

    def __enter__(self):
        return self

    def __exit__(self, *exc):
        self.clear()

    def check(self):
        if self.closed:
            raise RuntimeError("closed")
        if self.cancel.is_set():
            raise Cancelled()

    def clear(self):
        for row in self.rows:
            for tile, _ in row.tiles:
                tile.fill(0)
        self.rows.clear()
        self.used = 0
        self.closed = True

    def add(self, seq, us, age, rgb, eyes, raw):
        self.check()
        if self.sealed:
            raise RuntimeError("sealed")
        prev = self.rows[-1] if self.rows else None
        if (seq < 1 or us < 0 or age < 0 or
                (prev and (seq <= prev.seq or us <= prev.us))):
            raise ValueError("order")
        if len(self.rows) >= self.count:
            raise BufferError("count")
        if rgb.ndim != 3 or rgb.shape[2] != 3 or rgb.dtype != np.uint8:
            raise ValueError("pixels")
        state = "ok"
        if age > 100_000:
            state = "expired"
        elif raw is None:
            state = "face"
        elif eyes is None or len(eyes) != 2 or any(c is None for c in eyes):
            state = "missing"
        else:
            boxes = [tile_bounds(rgb.shape, e) for e in eyes]
            if None in boxes or eyes[0][0][0] <= eyes[1][1][0]:
                state = "bounds"
        if (not prev or state != "ok" or prev.status != "ok" or
                seq != prev.seq+1 or us-prev.us > 50_000):
            self.group += 1
        if state != "ok":
            self.rows.append(Sample(seq, us, self.group, state, None, ()))
            return
        need = sum((r-l)*(b-t)*3 for l,t,r,b in boxes)
        if self.used + need > self.limit:
            raise BufferError("bytes")
        tiles = []
        try:
            for eye, (l,t,r,b) in zip(eyes, boxes):
                self.check()
                local = tuple((x-l, y-t) for x,y in eye)
                tiles.append((rgb[t:b, l:r].copy(), local))
            self.check()
            self.rows.append(Sample(seq, us, self.group, state, raw, tuple(tiles)))
        except BaseException:
            for tile, _ in tiles:
                tile.fill(0)
            raise
        self.used += need

    def seal(self):
        self.check()
        self.sealed = True

    def replay(self, model):
        self.check()
        if not self.sealed:
            raise RuntimeError("unsealed")
        values = {}
        for row in self.rows:
            self.check()
            if not row.tiles:
                continue
            parts = []
            try:
                for tile, corners in row.tiles:
                    patch = model.crop(tile, corners)
                    if patch is None:
                        raise ValueError("invalid crop")
                    parts.append(patch)
                self.check()
                pair = model.infer(parts)
                self.check()
                if len(pair) != 2 or not np.isfinite(pair).all() or min(pair) < 0 or max(pair) > 1:
                    raise ValueError("invalid score")
                values[row.seq, row.us] = tuple(map(float, pair))
            finally:
                for part in parts:
                    part.fill(0)
        self.check()
        return values


def mask(gaps):
    width, *values = gaps
    if not math.isfinite(width) or width < 4:
        return 0
    return sum(1 << i for i, g in enumerate(values) if 0 <= g <= width)


def ratio(gaps, bits):
    return 100*sum(gaps[i+1]/gaps[0] for i in range(3) if bits & (1 << i))/bits.bit_count()


class Reference:
    """Offline counterpart of Aperture.cs. Only use an explicit preparation interval."""
    def __init__(self, rows):
        self.refs = {}
        pairs = [(r.old.joint[2:6], r.old.joint[6:]) for r in rows if r.old]
        complete = [p for p in pairs if all(mask(g) == 7 for g in p)]
        if len(complete) >= 45:
            for eye in (0, 1):
                for bits in range(1, 8):
                    vals = sorted(round(10*ratio(p[eye], bits)) for p in complete)
                    self.refs[eye, bits] = vals[math.ceil(.75*len(vals))-1]/10

    def read(self, eye, gaps):
        bits = mask(gaps)
        if bits.bit_count() < 2:
            return "insufficient", None
        sets = [b for b in (1, 2, 4) if bits & b]
        if not all(self.refs.get((eye,b), 0) > 0 for b in sets+[bits]):
            return "no_reference", None
        def closure(b):
            return 100-100*ratio(gaps, b)/self.refs[eye, b]
        values = [closure(b) for b in sets]
        if max(values)-min(values) > 12:
            return "disagreement", None
        return "full" if bits == 7 else "partial", min(100, max(0, closure(bits)))


def compare(clip, models, prep_end):
    clip.seal()
    reference = Reference([r for r in clip.rows if r.us < prep_end])
    start = clock()
    first = clip.replay(models[0])
    mid = clock()
    second = clip.replay(models[1])
    end = clock()
    expected = {(r.seq, r.us) for r in clip.rows if r.tiles}
    if first.keys() != expected or second.keys() != expected:
        raise ValueError("unaligned")
    print("replay pairs", len(first), "payloadBytes", clip.used, "ms",
          round((mid-start)/1e6, 2), round((end-mid)/1e6, 2))
    records = []
    for r in clip.rows:
        clip.check()
        fields = dict(seq=r.seq, us=r.us, group=r.group, status=r.status)
        if r.tiles:
            k = r.seq, r.us
            j = r.old.joint
            for i, side in enumerate("LR"):
                g = j[2+4*i:6+4*i]
                status, closure = reference.read(i, g)
                fields.update({side+key: val for key, val in dict(
                    width=g[0], a=g[1], b=g[2], c=g[3], mask=mask(g), geometry=status,
                    closure=closure, blink=r.old.blink[i], squint=j[i],
                    blinkcnn=first[k][i], intel=second[k][i]).items()})
        records.append(fields)
    return records


def fixture():
    rgb = np.full((160, 320, 3), 96, np.uint8)
    eyes = (((200, 80), (255, 79)), ((50, 75), (105, 75)))
    raw = Readings((.6, .4), (.2, .4, 55, 6, 8, 6, 55, 6, 8, 6))
    return rgb, eyes, raw


def expect(error, action):
    try:
        action()
    except error:
        return
    raise AssertionError("expected " + error.__name__)


def episodes(rows, key, start_us, baseline):
    """Descriptive changes relative to rest. No access to cues, instructions or action output."""
    result, current, previous = [], None, None
    for row in rows:
        if row["us"] < start_us:
            continue
        values = [row.get(side+key) for side in "LR"]
        known = row["status"] == "ok" and all(x is not None and 0 <= x <= 1 for x in values)
        if current and (not known or row["group"] != previous):
            current["end"] = "interrupted"
            current = None
        previous = row["group"]
        if not known:
            continue
        t = row["us"]
        change = [v-base for v,base in zip(values,baseline)]
        if current is None:
            if max(change) < .35:
                continue
            current = dict(model=key, group=previous, startUs=t, end="unfinished",
                           LfirstUs=None, RfirstUs=None, Lpeak=0., Rpeak=0.,
                           LminusRAtStart=change[0]-change[1], lagRightUs=None,
                           bothBackUs=None, samples=0, samePairGeometryMissing=0)
            result.append(current)
        current["samples"] += 1
        if any(row.get(s+"closure") is None for s in "LR"):
            current["samePairGeometryMissing"] += 1
        for s, value in zip("LR", change):
            if value >= .35 and current[s+"firstUs"] is None:
                current[s+"firstUs"] = t
            current[s+"peak"] = max(current[s+"peak"], value)
        if current["LfirstUs"] is not None and current["RfirstUs"] is not None:
            current["lagRightUs"] = current["RfirstUs"]-current["LfirstUs"]
        if max(map(abs, change)) <= .15:
            current["bothBackUs"] = t
            current["end"] = "back"
            current = None
    return result


def describe(rows, prep):
    changes = []
    for key in ("blink", "blinkcnn", "intel"):
        rest = [[r[s+key] for s in "LR"] for r in rows if r["us"] < prep and r["status"] == "ok"
                and all(0 <= r[s+key] <= 1 for s in "LR")]
        if len(rest) < 45:
            print("no baseline", key)
            continue
        base = np.median(rest, axis=0)
        found = episodes(rows, key, prep, base)
        print("changes", key, "baseline", base, "episodes", len(found),
              "returned", sum(c["end"] == "back" for c in found))
        changes.extend(found)
    return changes


def timeline_tests():
    def row(t, l, r, group=1):
        return dict(us=t, group=group, status="ok", Lblinkcnn=l, Rblinkcnn=r)
    # Partial follow, simultaneous blink, delayed follow, interruption, unrecovered end.
    rows = [row(0,.1,.1), row(16667,.8,.28), row(33333,.7,.36), row(50000,.1,.1),
            row(66667,.8,.8), row(83333,.2,.2), row(100000,.2,.8), row(116667,.8,.8),
            row(133333,.1,.1), row(150000,.8,.4), row(220000,.1,.1,2), row(236667,.1,.9,2)]
    a,b,c,d,e = episodes(rows, "blinkcnn", 0, (.1,.1))
    assert a["RfirstUs"] is None and a["Rpeak"] > .25 and a["bothBackUs"] == 50000
    assert b["lagRightUs"] == 0 and c["lagRightUs"] == -16667
    assert d["end"] == "interrupted" and d["bothBackUs"] is None
    assert e["end"] == "unfinished" and e["bothBackUs"] is None
    rows[2]["Rblinkcnn"] = -1
    assert episodes(rows, "blinkcnn", 0, (.1,.1))[0]["end"] == "interrupted"
    print("PASS partial follow, simultaneous and delayed blink, interruption, unknown and unfinished")


def capacity_test():
    rgb, eyes, raw = fixture()
    with Clip() as c:
        for i in range(3000):
            c.add(i+1, i*1_000_000//60, 0, rgb, eyes, raw)
        c.seal()
        assert c.used == sum(tile.nbytes for row in c.rows for tile,_ in row.tiles)
        print("synthetic 3000 pairs bytes", c.used)
        first, last = c.rows[0].tiles[0][0], c.rows[-1].tiles[1][0]
        start = clock()
    assert c.closed and not c.rows and not c.used and not first.any() and not last.any()
    print("PASS 3000-pair clearMs", round((clock()-start)/1e6, 3))


def boundaries():
    timeline_tests()
    capacity_test()
    rgb, eyes, raw = fixture()
    with Clip() as c:
        put = lambda seq, us, age=0: c.add(seq, us, age, rgb, eyes, raw)
        put(1, 0)
        expect(RuntimeError, lambda: c.replay(None))
        for args in [(1, 1), (2, 0), (2, -1), (2, 1, -1)]:
            expect(ValueError, lambda: put(*args))
        put(2, 50000, 100000)
        put(3, 100001)
        put(5, 100002)
        put(6, 100003, 100001)
        c.add(7, 100004, 0, rgb, None, None)
        c.add(8, 100005, 0, rgb, (None, eyes[1]), raw)
        c.add(9, 100006, 0, rgb, eyes[::-1], raw)
        c.add(10, 100007, 0, rgb, (((0, 0), (32, 0)), eyes[1]), raw)
        put(11, 100008)
        assert [r.group for r in c.rows[:4]] == [1,1,2,3]
        assert [r.status for r in c.rows[4:]] == ["expired","face","missing","bounds","bounds","ok"]
        assert all(not r.tiles and r.old is None for r in c.rows[4:-1])
        c.seal()
        expect(RuntimeError, lambda: put(12, 100009))
        block = c.rows[0].tiles[0][0]
        assert not np.shares_memory(block, rgb) and block.any()
        cost = c.used//5
    assert not block.any() and not c.used and not c.rows and c.closed
    expect(RuntimeError, lambda: c.replay(None))
    for config in [dict(limit=cost), dict(count=1)]:
        with Clip(**config) as c:
            put(1, 1)
            expect(BufferError, lambda: put(2, 2))
            assert c.used == cost and len(c.rows) == 1
            c.cancel.set()
            expect(Cancelled, c.seal)
        assert c.used == 0
    print("PASS timestamps 50/100ms, missing frames, bounds, ordering, seal, memory limits, clear")
    with Clip() as c:
        for i in range(45):
            c.add(i+1, i*16667, 0, rgb, eyes, raw)
        ref = Reference(c.rows)
        assert Reference(c.rows[:44]).read(0, (55,6,8,6))[0] == "no_reference"
        for gaps, expected in [((55,3,4,3), "full"), ((55,3,-1,3), "partial"),
                               ((55,6,1,6), "disagreement"), ((55,-1,-1,3), "insufficient")]:
            assert ref.read(0, gaps)[0] == expected
        broken = Readings((.8,.2), (.4,.2,55,-1,old.absent,4,55,6,8,6))
        c.add(46, 750015, 0, rgb, eyes, broken)
        c.add(47, 766682, 0, rgb, None, None)
        output = compare(c, [screen.EyeModel(True), screen.EyeModel(False)], 750015)
        assert output[45]["Lgeometry"] == "insufficient" and output[45]["Lclosure"] is None
        assert all(0 <= output[45][k] <= 1 for k in ("Lblinkcnn","Lintel","Rblinkcnn","Rintel"))
        assert "Lblinkcnn" not in output[46]
    print("PASS independent eye scores despite missing geometry, no inference on missing face")


def interrupted(fault):
    rgb, eyes, raw = fixture()
    model = screen.EyeModel(True)
    class Inject:
        crop = model.crop

        def infer(self, parts):
            if fault:
                raise ArithmeticError("injected")
            return model.infer(parts)

    stamps = []
    with_clip = Clip()
    def request():
        stamps.append(clock())
        with_clip.cancel.set()
    timer = Timer(.04, request)
    try:
        with with_clip as clip:
            for i in range(120):
                clip.add(i+1, i*16667, 0, rgb, eyes, raw)
            held = [a for r in clip.rows for a, _ in r.tiles]
            assert all(a.any() for a in held)
            clip.seal()
            if not fault:
                timer.start()
            clip.replay(Inject())
    except (Cancelled, ArithmeticError) as error:
        assert isinstance(error, ArithmeticError if fault else Cancelled)
        assert not clip.used and not clip.rows and clip.closed and not any(a.any() for a in held)
        print("PASS wiped", len(held), "tiles on", type(error).__name__)
        if fault:
            sys.exit(24)
        timer.join()
        print("cancelToCheckedClearMs", round((clock()-stamps[0])/1e6, 3))
    else:
        raise AssertionError("missed interruption")


def save(name, records):
    fields = list(dict.fromkeys(k for r in records for k in r))
    with Path(name).open("x", newline="") as out:
        writer = csv.DictWriter(out, fieldnames=fields)
        writer.writeheader()
        writer.writerows(records)


def static_compare(mp, models, restart):
    from collections import Counter
    base, v = mp.tasks.BaseOptions, mp.tasks.vision
    options = v.FaceLandmarkerOptions(
        base_options=base(model_asset_buffer=(screen.root/"model/face_landmarker.task").read_bytes(),
                          delegate=base.Delegate.CPU, cpu_num_threads=1),
        running_mode=v.RunningMode.IMAGE, num_faces=1, output_face_blendshapes=True)
    expected, labels, stream = [], [], {}
    with Clip() as clip:
        with v.FaceLandmarker.create_from_options(options) as detector:
            for record, original in screen.samples():
                full = screen.measure(detector, mp, original)
                factor = 55 / np.mean(full[1])
                rgb = cv2.resize(original, None, fx=factor, fy=factor, interpolation=cv2.INTER_AREA)
                image = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
                result = detector.detect(image)
                eyes, raw = measurements(result, rgb.shape)
                seq = len(labels)+1
                clip.add(seq, seq*16667, 0, rgb, eyes, raw)
                assert clip.rows[-1].status == "ok"
                direct = [model.score(rgb, eyes, seq, seq) for model in models]
                expected.append(direct)
                labels.append(record)
                if not restart and record["subject_id"] == "eye_01":
                    canvas = np.full((1080,1920,3), 80, np.uint8)
                    h, w = rgb.shape[:2]
                    y, x = (1080-h)//2, (1920-w)//2
                    canvas[y:y+h,x:x+w] = rgb
                    stream[record["eye_state"]] = cv2.cvtColor(canvas, cv2.COLOR_RGB2BGRA)
                if restart:
                    break
        held = weakref.ref(clip.rows[0].tiles[0][0])
        records = compare(clip, models, 0)
        assert len(records) == (1 if restart else 40)
        observed = np.array([[[r[s+k] for s in "LR"] for k in ("blinkcnn","intel")] for r in records])
        diff = np.max(np.abs(observed-expected), axis=(0,2))
        print("direct vs replay maxAbs", diff)
        np.testing.assert_allclose(observed, expected, atol=1e-5, rtol=0)
        if restart:
            with Path("static.csv").open(newline="") as inp:
                prior = next(csv.DictReader(inp))
            for k in ("Lblinkcnn","Rblinkcnn","Lintel","Rintel","Lblink","Rblink"):
                assert abs(records[0][k]-float(prior[k])) < 1e-5
            print("PASS new process after fault")
        else:
            for row, label in zip(records, labels):
                row.update(id=label["subject_id"], state=label["eye_state"])
            save("static.csv", records)
            print("signed masks", Counter(r[s+"mask"] for r in records for s in "LR"))
    assert held() is None
    print("PASS no tile retained across close")
    return stream


def quantiles(samples):
    return np.round(np.percentile(samples, [50,95,99,100]), 3).tolist()


def video(stream, models):
    # Only the fixture producer knows which static still is scheduled for each slot.
    pattern = [("open", 75), ("closed_image_left", 20), ("open", 20),
               ("closed_both", 15), ("open", 20), ("closed_image_right", 20), ("open", 25)]
    schedule = [name for name, n in pattern for _ in range(n)]
    elapsed, slots = [], []
    with Clip() as clip:
        with old.load() as detector:
            mp = old.mp
            old.joint_fixture()
            frames = np.empty((1080,1920,3), np.uint8)
            for j in range(8):
                cv2.cvtColor(stream["open"], cv2.COLOR_BGRA2RGB, dst=frames)
                detector.detect_for_video(mp.Image(image_format=mp.ImageFormat.SRGB, data=frames), j*17)
            start = clock()
            slot = 0
            while slot < len(schedule)*3:
                due = start + slot*1_000_000_000//60
                wait = (due-clock())/1e9
                if wait > 0:
                    sleep(wait)
                # Skip backlog, never replay a stale frame as a new capture.
                slot = max(slot, (clock()-start)*60//1_000_000_000)
                if slot >= len(schedule)*3:
                    break
                at = slot*1_000_000//60
                due = start + slot*1_000_000_000//60
                bgra = stream[schedule[slot % len(schedule)]]
                t0 = clock()
                digest = hashlib.sha256(bgra).digest()
                cv2.cvtColor(bgra, cv2.COLOR_BGRA2RGB, dst=frames)
                image = mp.Image(image_format=mp.ImageFormat.SRGB, data=frames)
                assert len(digest) == 32 and np.array_equal(image.numpy_view(), frames)
                t1 = clock()
                result = detector.detect_for_video(image, 1000+at//1000)
                t2 = clock()
                corners, readings = measurements(result, frames.shape)
                clip.add(slot+1, at, (clock()-due)//1000, frames, corners, readings)
                t3 = clock()
                elapsed.append([(a-b)/1e6 for a,b in ((t1,t0),(t2,t1),(t3,t2),(t3,t0),(t3,due))])
                slots.append(slot)
                slot += 1
            frames.fill(0)
            del frames, bgra, image, result
        stream.clear()
        print("input closed before playback", "scheduled", len(schedule)*3, "received", len(slots),
              "fresh", sum(r.status == "ok" for r in clip.rows))
        for trial in range(3):
            subset = np.array([v for s, v in zip(slots, elapsed) if s//len(schedule) == trial])
            print("pass", trial+1, "n", len(subset), "p50/p95/p99/max ms",
                  {k:quantiles(v) for k,v in zip(("convert","face","store","pipeline","age"), subset.T)})
        assert len(slots) > 0
        rows = compare(clip, models, 1_250_000)
        changes = describe(rows, 1_250_000)
        assert changes
        save("changes.csv", changes)
        assert len(rows) == len(slots)
        assert all((r["seq"],r["us"]) == (s+1,s*1_000_000//60) for r,s in zip(rows,slots))
        for row, slot, times in zip(rows, slots, elapsed):
            row.update(phase=schedule[slot % len(schedule)], trial=slot//len(schedule)+1,
                       pipelineMs=times[-2], ageMs=times[-1])
        save("video.csv", rows)
        active = [r for r in rows if r["status"] == "ok"]
        assert active and any(r["Lgeometry"] == "full" for r in active)
        assert len(active) / (len(schedule)*3/60) >= 55
        assert np.percentile([r["ageMs"] for r in rows], 95) < 100
        assert all(0 <= r[s+k] <= 1 for r in active for s in "LR" for k in ("blinkcnn","intel"))
        print("geometry blocked but scored", sum(any(r[s+"closure"] is None for s in "LR") for r in active))
        print("totalBytes at seal", clip.used, "maxFrameGapMs", max(np.diff(slots))*1000/60)
        for trial in (1,2,3):
            for phase in dict.fromkeys(schedule):
                block = [r for r in active if r["trial"] == trial and r["phase"] == phase]
                if block:
                    print(trial, phase, len(block), "median L/R", {
                        key: np.round(np.median([[r[s+key] for s in "LR"] for r in block],axis=0),4).tolist()
                        for key in ("blink","squint","blinkcnn","intel")})
    assert not clip.rows and not clip.used


def main():
    mode = screen.mode
    if mode == "boundaries":
        boundaries()
    elif mode in ("interrupt","fault"):
        interrupted(mode == "fault")
    else:
        import mediapipe as mp
        from mediapipe.tasks.python.audio.core import audio_record
        assert mp.__version__ == "1.4.0" and audio_record.sd is None
        models = (screen.EyeModel(True), screen.EyeModel(False))
        stream = static_compare(mp, models, mode == "restart")
        if mode == "compare":
            video(stream, models)
    print("PASS", mode)


if __name__ == "__main__":
    main()
