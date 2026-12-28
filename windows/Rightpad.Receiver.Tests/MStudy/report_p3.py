"""Read-only P3 summary. Pass the synthetic and development evidence directories,
then optionally the frozen confirmation evidence directory. Python stdlib only.
"""
from collections import defaultdict
from hashlib import sha256
import json
from math import ceil
from pathlib import Path
import sys


def digest(path):
    return sha256(path.read_bytes()).hexdigest().upper()


def check(ok, message):
    if not ok:
        raise ValueError(message)


def load(directory, phase, evaluation=None):
    meta = json.loads((directory / "p3.json").read_bytes())
    check(meta["stage"] == phase, "wrong stage")
    if evaluation:
        check(meta["evaluation"] == evaluation, "evaluation changed")
    for name, expected in meta["files"].items():
        check(digest(directory / name) == expected, "changed input " + name)
    return meta


def rows(directory, table):
    with (directory / (table + ".jsonl")).open(encoding="utf-8") as f:
        for line in f:
            yield json.loads(line)


def pairs(directory, table, fields, ids, gain, burst=0):
    result = defaultdict(dict)
    for r in rows(directory, table):
        if r["gain"] != gain or r.get("burst", 0) != burst:
            continue
        group = result[tuple(r[f] for f in fields.split())]
        check(r["Id"] not in group, "duplicate " + table)
        group[r["Id"]] = r
    check(result and all(set(g) == ids for g in result.values()), "unpaired " + table)
    return list(result.values())


def q(values, p=.5):
    a = sorted(values)
    t = p * (len(a) - 1)
    return a[int(t)] + (a[ceil(t)] - a[int(t)]) * (t - int(t))


def summary(values):
    a = list(values)
    if not a:
        return {"n": 0}
    return dict(n=len(a), low=min(a), median=q(a), p95=q(a, .95), high=max(a))


def strata(data, name):
    groups = defaultdict(list)
    for r in data:
        groups[r["M0"][name]].append(r)
    return groups


def score(directory, variants, gain):
    waits = {v["Id"]: v["Wait"] for v in variants}
    ids = set(waits)
    timing = pairs(directory, "timing", "speed angle phase", ids, gain)
    corners = pairs(directory, "corners", "type setting angle", ids, gain)
    paths = pairs(directory, "corridors", "speed route mode hz amplitude", ids, gain)
    check((len(timing), len(corners), len(paths)) == (128, 104, 384), "synthetic matrix")
    timing = [r for r in timing if r["M0"]["speed"] != 500 and not r["C-Z1"]["limited"]]
    short = [r for r in corners if r["M0"]["type"] == "short"]
    lateral = [r for r in paths if r["M0"]["mode"] == "normal" and r["M0"]["rms"] >= 1]
    result = {}
    for v in waits:
        def reduction(group):
            return summary(100 * (1 - r[v]["rms"] / r["M0"]["rms"]) for r in group)

        def latency(group, k, p, who):
            return q((r[who][k] for r in group), p)

        report = {}
        metrics = ["Half", "Follow", "Turn"]
        for k in ["First", "Ten", *metrics, "Confirm", "OldWay", "cut"]:
            report[k] = summary(r[v][k] for r in timing)
            report[k + "MinusC"] = summary(r[v][k] - r["C-Z1"][k] for r in timing)
        groups = [timing, *strata(timing, "speed").values(), *strata(timing, "angle").values()]
        fast = all(latency(g, k, .5, v) < latency(g, k, .5, "C-Z1") - 1
                   and latency(g, k, .95, v) <= latency(g, k, .95, "C-Z1")
                   for g in groups for k in metrics)
        report["reduction"] = reduction(lateral)
        for key in ["speed", "route", "hz", "amplitude"]:
            report[key] = {x: reduction(group) for x, group in strata(lateral, key).items()}
        report["retained"] = {n: min(r[v]["peak"] / r["M0"]["peak"] for r in group)
                              for n, group in strata(short, "setting").items()}
        actions = (all(r[v]["peak"] > 0 and r[v]["second"] > 0 for r in corners)
                   and all(r[v]["Back"] < 1e-8 for r in timing)
                   and all(x >= .5 - 1e-10 for n, x in report["retained"].items() if n >= 16))
        side = (report["reduction"]["median"] >= 10 and
                all(x["median"] >= 0 for key in ["speed", "route"] for x in report[key].values()))
        report.update(fast=fast, actions=actions, side=side, wait=waits[v])
        result[v] = report

    def family(v):
        return "triangle" if v in ("M1", "M2", "M3") else v.split("-")[0]

    def benefit(v):
        return result[v]["reduction"]["median"]

    valid = [v for v, r in result.items() if v.startswith("M") and v != "M0"
             and r["fast"] and r["actions"] and r["side"]]
    chosen = []
    if valid:
        best = max(valid, key=benefit)
        chosen.append(best)
        quick = [v for v in valid if family(v) != family(best) and waits[v] <= waits[best] - 4
                 and benefit(v) >= benefit(best) / 3]
        if quick:
            chosen.append(min(quick, key=lambda v: (waits[v], -benefit(v))))
    return dict(gain=gain, ranking=result, eligible=valid, shortlist=chosen)


def personal(directory, meta, gain):
    ids = {v["Id"] for v in meta["variants"]}
    observed = {r["key"]: r for r in rows(directory, "observed")}
    strokes = pairs(directory, "strokes", "key contact", ids, gain)
    tasks = pairs(directory, "tasks", "key", ids, gain)
    check(len(tasks) == len(observed) and len(strokes) == sum(r["Contacts"] for r in observed.values()),
          "joined or missing strokes, inspect before summarizing")
    result = {}
    for v in sorted(ids):
        valid = [r for r in tasks if r[v]["local"] is not None]
        result[v] = dict(
            differentEnds=sum((r[v]["dx"], r[v]["dy"]) != (r["M0"]["dx"], r["M0"]["dy"])
                              for r in strokes),
            local=summary(r[v]["local"] for r in valid),
            pairedLocal=summary(r[v]["local"] - r["M0"]["local"] for r in valid),
            lower=sum(r[v]["local"] < r["M0"]["local"] for r in valid),
            maxStep=summary(r[v]["maxStep"] for r in strokes),
            hold=summary(r[v]["hold"]["ms"] for r in strokes),
            lift=summary(r[v]["lift"]["counts"] for r in strokes),
            afterUp=sum(r[v]["lift"]["counts"] > 0 for r in strokes),
            afterLastUp=sum(r[v]["lift"]["counts"] > 0 and
                            r[v]["contact"] == observed[r[v]["key"]]["Contacts"] for r in strokes),
        )
    return dict(targets=len(tasks), contacts=len(strokes), variants=result)


def main(synthetic, development, confirm=None):
    meta = load(synthetic, "synthetic")
    evaluation = meta["evaluation"]
    dev = load(development, "development", evaluation)
    scores = score(synthetic, meta["variants"], 18)
    if not scores["shortlist"]:
        scores = score(synthetic, meta["variants"], 15)
    report = dict(evaluation=evaluation, synthetic=scores,
                  development=personal(development, dev, scores["gain"]))
    if confirm:
        review = load(confirm, "confirm", evaluation)
        lock = json.loads((Path(__file__).resolve().parents[3] / "docs/M_MODE_P3_FREEZE.json").read_bytes())
        check(lock["Evaluation"] == evaluation and lock["Gain"] == scores["gain"] and
              lock["Candidates"] == scores["shortlist"] == review["locked"]["Candidates"] and
              lock["Gain"] == review["locked"]["Gain"] and
              lock["Synthetic"] == digest(synthetic / "p3.json") and
              lock["Development"] == digest(development / "p3.json") and
              lock["Report"] == digest(Path(__file__)), "frozen report mismatch")
        report["confirm"] = personal(confirm, review, scores["gain"])
    print(json.dumps(report, indent=2, allow_nan=False))


if __name__ == "__main__":
    main(*(Path(arg) for arg in sys.argv[1:]))
