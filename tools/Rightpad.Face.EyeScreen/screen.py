"""T10-3M. Offline, pinned synthetic stills only. No device or receiver APIs."""
import csv
import gc
import hashlib
import importlib.util
import json
import math
import os
from pathlib import Path
import sys
from time import perf_counter as now, process_time, sleep

root = Path(__file__).resolve().parent
source = Path(sys.argv[1])
work = Path.cwd()
mode = sys.argv[2]
os.environ.update(TEMP=str(work), TMP=str(work), MPLCONFIGDIR=str(work / "mpl"),
                  MPLBACKEND="Agg", OPENBLAS_NUM_THREADS="1", OMP_NUM_THREADS="1")
assert sys.flags.isolated and sys.flags.no_site and sys.dont_write_bytecode
assert sys.version_info[:3] == (3, 14, 11) and not sys.flags.optimize
assert list(map(Path, sys.path)) == [root/"runtime"/p for p in ("python314.zip", ".", "packages")]
assert importlib.util.find_spec("sounddevice") is None
if __name__ == "__main__":
    assert mode in ("evaluate", "reopen", "cancel", "reject")


def guard(event, args):
    if event in ("subprocess.Popen", "os.system", "socket.connect"):
        raise PermissionError(event)


sys.addaudithook(guard)
started = now()
import cv2
import numpy as np
import onnxruntime as ort
from google.protobuf import __version__ as protobuf_version

cv2.setNumThreads(1)
cv2.ocl.setUseOpenCL(False)
assert (np.__version__, ort.__version__, protobuf_version) == ("2.5.5", "1.32.0", "7.37.0")
print("versions", sys.version, np.__version__, cv2.__version__, ort.__version__, protobuf_version,
      "importMs", round((now()-started)*1000, 2))


def checked(name, digest, algorithm="sha256"):
    assert Path(name).name == name
    data = (source/name).read_bytes()
    if hashlib.new(algorithm, data).hexdigest() != digest:
        raise ValueError("Bad digest: " + name)
    return data


def session(data, threads):
    opts = ort.SessionOptions()
    opts.intra_op_num_threads = threads
    opts.inter_op_num_threads = 1
    opts.execution_mode = ort.ExecutionMode.ORT_SEQUENTIAL
    opts.add_session_config_entry("session.intra_op.allow_spinning", "0")
    opts.add_session_config_entry("session.inter_op.allow_spinning", "0")
    result = ort.InferenceSession(data, sess_options=opts, providers=["CPUExecutionProvider"])
    assert result.get_providers() == ["CPUExecutionProvider"]
    return result


class EyeModel:
    def __init__(self, blink, threads=1):
        self.blink = blink
        self.name = "blinkcnn" if blink else "intel"
        start = now()
        if blink:
            data = checked("blinkcnn.onnx", "6ae7083ad1883c5ab512d559764a9db14a45df441f189a32fd5269bf538a56b4")
        else:
            data = checked("intel.onnx", "2615bce53b55620c629db21b043057600ccc53466f053c0a8277c43577c2db21e48f330cf9b15213016d17cddb8cba27", "sha384")
        self.net = session(data, threads)
        i, = self.net.get_inputs()
        o, = self.net.get_outputs()
        print(self.name, "threads", threads, "loadMs", round((now()-start)*1000, 3),
              self.net.get_providers(), i.name, i.shape, o.name, o.shape, i.type, o.type)
        assert i.type == o.type == "tensor(float)"
        if blink:
            assert (i.name, o.name) == ("crops", "sequence") and i.shape[-3:] == [3, 64, 64]
        else:
            assert (i.name, o.name) == ("input.1", "19") and i.shape == [1, 3, 32, 32]
        self.key = i.name

    def crop(self, rgb, corners):
        if corners is None or not np.isfinite(corners).all():
            return None
        (x, y), (u, v) = corners
        width = math.hypot(u-x, v-y)
        if u <= x or width < 4:
            return None
        cx, cy = round((x+u)/2), round((y+v)/2)
        side = round((2.0 if self.blink else 1.8) * width)
        h, w = rgb.shape[:2]
        x0, y0 = cx-side//2, cy-side//2
        if x0 < 0 or y0 < 0 or x0+side > w or y0+side > h:
            return None
        if self.blink:
            patch = cv2.resize(rgb[y0:y0+side, x0:x0+side], (64, 64))
            return patch.transpose(2, 0, 1).astype(np.float32)/255
        # Correct roll on a bounded local area before downsampling.
        angle = math.degrees(math.atan2(v-y, u-x))
        rotation = cv2.getRotationMatrix2D((cx, cy), angle, 1)
        radius = side * (abs(rotation[0, 0]) + abs(rotation[0, 1])) / 2
        if radius >= min(cx, cy, w-cx, h-cy):
            return None
        rotation[:, 2] -= (x0, y0)
        patch = cv2.warpAffine(rgb, rotation, (side, side))
        bgr = cv2.resize(patch, (32, 32))[:, :, ::-1]
        return (bgr.transpose(2, 0, 1).astype(np.float32)-127)/255

    def infer(self, patches):
        batch = np.ascontiguousarray(np.stack(patches))
        if self.blink:
            logits, = self.net.run(None, {self.key: batch[:, None]})
            assert logits.shape == (len(batch), 1, 1) and np.isfinite(logits).all()
            return 1/(1+np.exp(-logits[:, 0, 0].astype(float)))
        scores = []
        for item in batch:
            out, = self.net.run(None, {self.key: item[None]})
            pair = out.ravel()
            assert len(pair) == 2 and abs(float(pair.sum())-1) < 1e-5 and np.all(pair >= 0)
            # Explicit hypothesis from MRL labels, never swap after looking at results.
            scores.append(float(pair[0]))
        return np.asarray(scores)

    def score(self, frame, corners, frame_id, expected_id):
        if frame_id != expected_id or len(corners) != 2:
            return None
        patches = [self.crop(frame, c) for c in corners]
        if any(p is None for p in patches):
            return None
        return self.infer(patches)


def controls(model):
    frame = np.zeros((150, 300, 3), np.uint8)
    frame[:, :150, 0] = 255
    frame[:, 150:, 2] = 255
    eyes = [((192, 75), (247, 75)), ((52, 76), (107, 74))]
    start = now()
    vals = model.score(frame, eyes, 1, 1)
    print(model.name, "firstMs", round((now()-start)*1000, 3))
    crops = [model.crop(frame, p) for p in eyes]
    np.testing.assert_allclose(crops[0][:, 10, 10],
                               [0, 0, 1] if model.blink else np.array([128, -127, -127])/255, atol=1e-6)
    np.testing.assert_allclose(model.infer(crops[::-1]), vals[::-1], atol=1e-5)
    assert model.score(frame, eyes, 1, 2) is None
    for bad in [None, ((1, 1), (50, 5)), ((90, 60), (30, 60)), ((math.nan, 50), (30, 50))]:
        assert model.score(frame, [bad, eyes[1]], 1, 1) is None
        assert model.score(frame, [eyes[0], bad], 1, 1) is None
    try:
        model.infer([np.zeros((3, 10, 10), np.float32)])
    except Exception as exc:
        assert type(exc).__name__ == "InvalidArgument", repr(exc)
    else:
        raise AssertionError("wrong shape accepted")
    np.testing.assert_allclose(model.score(frame, eyes, 2, 2), vals, atol=1e-6)
    print(model.name, "PASS colors, swap, invalid crops, stale ID, bad dimensions, recovery")
    return vals.tolist()


def samples():
    data = checked("metadata.csv", "c43a856cba6fab435447353c0f76252bf41ce5d1122dcd2460b925521d2f9153")
    tree = json.loads(checked("tree.json", "9ae4f9364215e3f387b0d07b284aa1d498b70d4888cb3288fbb19948170784fe"))
    hashes = {Path(f["path"]).name: f["lfs"]["oid"] for f in tree if "lfs" in f}
    labels = list(csv.DictReader(data.decode().splitlines()))
    assert len(labels) == len(hashes) == 40 and {r["file_name"] for r in labels} == hashes.keys()
    for row in labels:
        name = row["file_name"]
        image = cv2.imdecode(np.frombuffer(checked(name, hashes[name]), np.uint8), cv2.IMREAD_COLOR)
        assert image.shape == (int(row["height_px"]), int(row["width_px"]), 3)
        yield row, cv2.cvtColor(image, cv2.COLOR_BGR2RGB)


def measure(landmarker, mp, rgb):
    result = landmarker.detect(mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb))
    if not result.face_landmarks:
        return None
    points = result.face_landmarks[0]
    h, w = rgb.shape[:2]
    eyes = [[(points[i].x*w, points[i].y*h) for i in pair] for pair in ((362, 263), (33, 133))]
    assert eyes[0][0][0] > eyes[1][1][0]
    features = {c.category_name: c.score for c in result.face_blendshapes[0]}
    widths = [math.dist(a, b) for a, b in eyes]
    return eyes, widths, [features["eyeBlinkLeft"], features["eyeBlinkRight"]]


def evaluate(models):
    import mediapipe as mp
    from mediapipe.tasks.python.audio.core import audio_record
    assert mp.__version__ == "1.4.0" and audio_record.sd is None
    base, vision = mp.tasks.BaseOptions, mp.tasks.vision
    options = vision.FaceLandmarkerOptions(
        base_options=base(model_asset_buffer=(root/"model/face_landmarker.task").read_bytes(),
                          delegate=base.Delegate.CPU, cpu_num_threads=1),
        running_mode=vision.RunningMode.IMAGE, num_faces=1, output_face_blendshapes=True)
    rows, inputs = [], []
    with vision.FaceLandmarker.create_from_options(options) as detector:
        for record, original in samples():
            full = measure(detector, mp, original)
            if full is None:
                print("NO FACE", record["file_name"])
                continue
            factor = 55/np.mean(full[1])
            small = cv2.resize(original, None, fx=factor, fy=factor, interpolation=cv2.INTER_AREA)
            for size, rgb, result in (("native", original, full), ("55px", small, measure(detector, mp, small))):
                if result is None:
                    print("NO FACE", size, record["file_name"])
                    continue
                eyes, widths, mp_scores = result
                if size == "55px":
                    inputs.append((rgb, eyes))
                scores = {"mp": mp_scores}
                for model in models:
                    values = model.score(rgb, eyes, 1, 1)
                    if values is None:
                        print("MISSING", model.name, size, record["file_name"])
                        continue
                    individual = [model.infer([model.crop(rgb, c)])[0] for c in eyes]
                    np.testing.assert_allclose(values, individual, atol=1e-5)
                    np.testing.assert_allclose(model.score(rgb, eyes[::-1], 1, 1), values[::-1], atol=1e-5)
                    scores[model.name] = values
                # The source labels are viewer-relative. Our columns are subject-relative.
                for j, side in enumerate(("L", "R")):
                    rows.append(dict(subject=record["subject_id"], state=record["eye_state"], size=size,
                                     eye=side, truth=record[("image_right_eye", "image_left_eye")[j]],
                                     width=widths[j], **{k: float(v[j]) for k, v in scores.items()}))
    with (work/"eyes.csv").open("x", newline="") as out:
        writer = csv.DictWriter(out, fieldnames=["subject","state","size","eye","truth","width","mp","intel","blinkcnn"])
        writer.writeheader()
        writer.writerows(rows)
    return rows, inputs


def summarize(rows):
    for size in ("native", "55px"):
        for name in ("mp", "blinkcnn", "intel"):
            for subset, ids in (("check", range(1, 3)), ("holdout", range(3, 11))):
                records = [r for r in rows if r["size"] == size and int(r["subject"][-2:]) in ids and name in r]
                lookup = {(r["subject"], r["state"], r["eye"]):r for r in records}
                paired, unilateral, labeled = [], [], []
                for i in ids:
                    for side, other, state in [("L", "R", "closed_image_right"), ("R", "L", "closed_image_left")]:
                        key = f"eye_{i:02d}"
                        a = lookup.get((key, "open", side))
                        b = lookup.get((key, "closed_both", side))
                        c = lookup.get((key, state, side))
                        d = lookup.get((key, state, other))
                        if a and b:
                            assert a["truth"] == "open" and b["truth"] == "closed"
                            paired.append(b[name]-a[name])
                        if c and d:
                            assert c["truth"] == "closed" and d["truth"] == "open"
                            unilateral.append(c[name]-d[name])
                            labeled.append(c[name] >= .5 and d[name] < .5)
                def describe(values):
                    return dict(n=len(values), positive=sum(x > 0 for x in values),
                                minimum=round(min(values), 5) if values else None,
                                median=round(float(np.median(values)), 5) if values else None)
                print(size, name, subset, "expected", 2*len(ids), "closed-open", describe(paired),
                      "target-other", describe(unilateral), "bothCorrectAt0.5", sum(labeled))
                for truth in ("open", "closed"):
                    values = [r[name] for r in records if r["truth"] == truth]
                    print(truth, len(values), "min/p50/max", np.round(np.percentile(values,[0,50,100]), 5) if values else [])


def sensitivity(models, rows, inputs):
    # Exploratory analysis. Choose cutoffs only on the two check identities.
    check = [r for r in rows if r["size"] == "55px" and r["subject"] in ("eye_01", "eye_02")]
    test = [r for r in rows if r["size"] == "55px" and r not in check]
    assert len(check) == 16 and len(test) == 64
    thresholds = {}
    for name in ("mp", "intel", "blinkcnn"):
        lo = max(r[name] for r in check if r["truth"] == "open")
        hi = min(r[name] for r in check if r["truth"] == "closed")
        assert hi > lo
        t = thresholds[name] = (lo + hi) / 2
        correct = sum((r[name] >= t) == (r["truth"] == "closed") for r in test)
        print("explore", name, "cutoff", round(t, 7), "correctEyes", correct, "/", len(test))
    # Shift one factor at a time. The samples are correlated, not new subjects.
    output = []
    small = [r for r in rows if r["size"] == "55px"]
    assert len(inputs)*2 == len(small) == 80
    for name, dx, dy, scale in [("x-", -3, 0, 1), ("x+", 3, 0, 1),
                                 ("y-", 0, -3, 1), ("y+", 0, 3, 1),
                                 ("narrow", 0, 0, .9), ("wide", 0, 0, 1.1)]:
        for model in models:
            gaps, errors, flips, reversed_count = [], 0, 0, 0
            for i, (frame, eyes) in enumerate(inputs):
                a, b = small[2*i:2*i+2]
                assert a["eye"] == "L" and b["eye"] == "R" and a["subject"] == b["subject"]
                if a not in test:
                    continue
                center = np.mean(eyes, axis=1, keepdims=True)
                displaced = center + (np.array(eyes)-center)*scale + (dx, dy)
                scores = model.score(frame, displaced, i, i)
                assert scores is not None
                if a["truth"] != b["truth"]:
                    reversed_count += int((scores[0]-scores[1]) * (1 if a["truth"] == "closed" else -1) <= 0)
                for rec, val in zip((a, b), scores):
                    ref = rec[model.name]
                    t = thresholds[model.name]
                    gaps.append(abs(val-ref))
                    errors += int((val >= t) != (rec["truth"] == "closed"))
                    flips += int((val >= t) != (ref >= t))
                    output.append([model.name, name, rec["subject"], rec["state"], rec["eye"], rec["truth"], ref, val, t])
            print("offset", model.name, name, "eyes", len(gaps), "errors", errors, "flips", flips,
                  "wrongOrder", reversed_count, "maxDelta", round(float(max(gaps)), 6))
    with (work/"sensitivity.csv").open("x", newline="") as out:
        writer = csv.writer(out)
        writer.writerow(["model", "offset", "subject", "state", "eye", "truth", "base", "score", "cutoff"])
        writer.writerows(output)


def benchmark(model, inputs):
    for i in range(24):
        assert model.score(*inputs[i % len(inputs)], i, i) is not None
    trials = []
    for trial in range(3):
        cpu, start = process_time(), now()
        times, late, missed = [], [], 0
        for i in range(180):
            target = start+i/60
            delay = target-now()
            if delay > 0:
                sleep(delay)
            a = now()
            assert model.score(*inputs[i % len(inputs)], i, i) is not None
            b = now()
            times.append((b-a)*1000)
            late.append((b-target)*1000)
            missed += int(b > target + 1/60)
        elapsed = now()-start
        summary = dict(run=trial+1, n=len(times), corePercent=round((process_time()-cpu)*100/elapsed, 2),
                       ms=np.round(np.percentile(times, [50, 95, 99, 100]), 4).tolist(),
                       scheduledFinishP95=round(float(np.percentile(late, 95)), 4), overFrame=missed)
        print(model.name, summary)
        trials.append(dict(summary=summary, ms=times, scheduledFinishMs=late))
    return trials


def cancel_probe(models):
    # Inject cancellation during an offline loop. Only the current inference may finish.
    from threading import Event, Timer
    stop = Event()
    stamps = []
    def request():
        stamps.append(now())
        stop.set()
    frame = np.zeros((150, 300, 3), np.uint8)
    eyes = [((192, 75), (247, 75)), ((52, 76), (107, 74))]
    timer = Timer(.2, request)
    timer.start()
    count = 0
    while not stop.is_set():
        assert models[count % 2].score(frame, eyes, count, count) is not None
        count += 1
    delay = (now()-stamps[0])*1000
    timer.join()
    print("cancelled at sample", count, "loopStopMs", round(delay, 4))
    assert count > 1 and delay < 100


def main():
    if mode == "reject":
        # Fail before opening any inference session.
        try:
            checked("intel.onnx", "0"*64)
        except ValueError as error:
            assert str(error) == "Bad digest: intel.onnx"
            print("PASS rejected wrong digest, exiting with expected code 23")
            sys.exit(23)
        raise AssertionError("accepted invalid digest")
    models = [EyeModel(True), EyeModel(False)]
    values = {m.name: controls(m) for m in models}
    snapshot = work/"control.json"
    if mode == "evaluate":
        with snapshot.open("x") as out:
            json.dump(values, out)
        rows, inputs = evaluate(models)
        print("sample rows", len(rows), "resized images", len(inputs))
        summarize(rows)
        assert len(inputs) > 0
        print("paired crop + inference p50 p95 p99 max in ms, scheduled 60 Hz, one thread")
        results = {m.name: benchmark(m, inputs) for m in models}
        sensitivity(models, rows, inputs)
        extra = EyeModel(True, threads=2)
        extra.name = "blinkcnn_2t"
        for rgb, eyes in inputs:
            np.testing.assert_allclose(extra.score(rgb, eyes, 1, 1), models[0].score(rgb, eyes, 1, 1),
                                       atol=1e-5, rtol=0)
        print("PASS two-thread parity across", len(inputs), "pairs")
        results[extra.name] = benchmark(extra, inputs)
        del extra
        with (work/"timing.json").open("x") as out:
            json.dump(results, out)
    elif mode == "cancel":
        cancel_probe(models)
    else:
        previous = json.loads(snapshot.read_text())
        for key in values:
            np.testing.assert_allclose(values[key], previous[key], atol=1e-6, rtol=0)
        print("PASS cross-process replay of synthetic control")
    start = now()
    models.clear()
    gc.collect()
    print("releaseMs", round((now()-start)*1000, 3))


if __name__ == "__main__":
    main()
