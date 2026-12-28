"""Read-only checks on P7. Given an audit directory, compare separate P8 measurements."""
import json
import sys
from collections import Counter
from hashlib import sha256
from math import isfinite
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
FREEZE = REPO / "docs/M_MODE_P7_FREEZE.json"
P7 = "20261224-m-study-p7-"
BASE = ["M0", "M5-L24", "C-Z1"]
FIVE = BASE + ["M-C", "Z-16"]


def require(condition, where):
    if not condition:
        raise ValueError(where)


def sha(path):
    return sha256(path.read_bytes()).hexdigest().upper()


def verify(root):
    require(sha(FREEZE) == "7CA29DD775B9E45A1FB84DFD79259C89A6E22EA403FA262FAF0DAFA17437CA36", "P7 freeze")
    lock = json.loads(FREEZE.read_bytes())
    folders = [root / (P7 + tag) / "evidence" for tag in ("s1", "d1", "c1")]
    syn, dev, held = folders
    hashes = [lock["Synthetic"], lock["Development"], "869AB860CBBCE6CBCF1A1EADB34698A710BC77B89F50DF39643CEEE1D067912E"]
    require(sha(REPO / "tools/Rightpad.MStudy/P7/report.py") == lock["Analysis"], "analysis hash")
    require(sha(dev / "ranking.json") == lock["Ranking"], "ranking hash")
    require(sha(held / "confirmation.json") == "E9D8D3B35EA7261AF6EC1BBE64E557175A0DE88F4757BB0BC5B7C3BFD0CEEDCF",
            "confirmation hash")
    for folder, h, stage in zip(folders, hashes, ("synthetic", "development", "confirm")):
        manifest = folder / "p7.json"
        require(sha(manifest) == h, stage)
        meta = json.loads(manifest.read_bytes())
        require(meta["stage"] == stage and meta["evaluation"] == lock["Evaluation"], stage)
        require(len(meta["sources"]) == 31 and len(meta["files"]) == 3, stage)
        for directory, key in ((REPO, "sources"), (folder, "files")):
            for rel, digest in meta[key].items():
                require(sha(directory / rel) == digest, rel)
        if stage == "confirm":
            require(all(lock[k] == v for k, v in meta["frozen"].items()), "nested freeze")
            require(set(x["Id"] for x in meta["methods"]) == set(FIVE), "candidate set")
            for spec in lock["Methods"]:
                require(any(x["Spec"] == spec for x in meta["methods"]), "candidate parameters")
    print("PASS P7 freeze, 31 source hashes per stage, 9 datasets, both reports")
    return folders


def read(folder, name):
    with (folder / (name + ".jsonl")).open(encoding="utf8") as source:
        yield from map(json.loads, source)


def pair_rows(folders, out):
    syn, dev, held = folders
    total, differences = Counter(), []
    checks = Counter()
    max_error = {}
    def compare(old, new, path, identity):
        if isinstance(old, dict):
            for k, v in old.items():
                compare(v, new[k], path + "." + k, identity)
            return
        checks[path] += 1
        if isinstance(old, float) or isinstance(new, float):
            if old is not None and new is not None:
                delta = abs(old - new)
                max_error[path] = max(max_error.get(path, 0), delta)
                if isfinite(delta) and delta <= 1e-8:
                    return
        elif old == new:
            return
        differences.append([path, identity, old, new])

    def check(table, incoming, keys, columns, sources, count, accept):
        def key(r):
            return tuple(r[k] for k in keys.split())
        fresh = {}
        for r in read(out, incoming):
            require(key(r) not in fresh, "duplicate " + incoming)
            fresh[key(r)] = r
        require(len(fresh) == count, incoming)
        for directory in sources:
            for old in read(directory, table):
                if old["gain"] != 15 or not accept(old):
                    continue
                idx = key(old)
                new = fresh.pop(idx)
                for k in columns.split():
                    compare(old[k], new[k], table + "." + k, idx)
                total[table] += 1
        require(not fresh, "extra " + incoming)

    check("timing", "time8", "Id speed angle phase burst",
          "First Ten Half Follow Turn Confirm OldWay Back Side limited hold brake lift errorHold errorLift errorBrake",
          [syn], 128*21, lambda r: not r["burst"] or r["Id"] in FIVE)
    check("corridors", "spatial8", "Id speed route hz amplitude", "rate rms paired limited", [syn],
          11*24*16, lambda r: not r["burst"] and r["mode"] in ("clean", "normal"))
    check("corners", "turns8", "Id angle setting type", "peak closest second returning error", [syn],
          11*112, lambda r: True)
    check("tasks", "history8", "Id key", "n local Late Missed Duplicates signature lastLift",
          [dev, held], 26*11+34*5, lambda r: not r["burst"])
    check("strokes", "pens8", "Id key contact", "dx dy px py nx ny err wait tailX tailY hold lift",
          [dev, held], 43*11+56*5, lambda r: not r["burst"])
    print("Compared", dict(total), sum(checks.values()), "fields")
    print("Differences", len(differences), dict(Counter(x[0] for x in differences)))
    for issue in differences[:5]:
        print(issue)
    return dict(rows=total, fields=checks, maxError=max_error, differences=differences)


def save(path, content):
    data = json.dumps(content, indent=2, sort_keys=True, allow_nan=False).encode("utf8")
    if path.exists():
        require(path.read_bytes() == data, "Evidence changed: " + path.name)
    else:
        with path.open("xb") as f:
            f.write(data)
    print(path.name, sha(path))


if __name__ == "__main__":
    if len(sys.argv) not in (2, 3):
        raise SystemExit("review.py TEST_RESULTS [P8_EVIDENCE]")
    stages = verify(Path(sys.argv[1]))
    if len(sys.argv) == 3:
        dest = Path(sys.argv[2])
        report = pair_rows(stages, dest)
        report.update(frozen=sha(FREEZE), sources={p.name: sha(p) for p in HERE.iterdir()
                      if p.suffix in (".cs", ".ps1", ".targets") or p.name == "review.py"},
                      outputs={p.name: sha(p) for p in dest.glob("*8.jsonl")})
        save(dest / "audit.json", report)
        require(not report["differences"], "Investigate differences")
