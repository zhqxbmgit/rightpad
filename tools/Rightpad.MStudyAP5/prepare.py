"""Verify pinned evidence, then derive a test-only C reconstruction clock."""
from pathlib import Path
import hashlib
import json
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
CORE = "windows/Rightpad.Receiver/Motion/ResampledMotion.cs"
ARCHIVE = "20261224-m-study-a-p3-r3"
ORACLE = "20261224-m-study-p15-t1"


def digest(file):
    with file.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest().upper()


def require(ok, msg):
    if not ok:
        raise ValueError(str(msg))


def write(file, value):
    with file.open("x", encoding="utf-8", newline="\n") as f:
        json.dump(value, f, sort_keys=True, indent=2)


def local_sources():
    files = [p for p in HERE.iterdir() if p.suffix in (".cs", ".ps1", ".py", ".targets")]
    files.extend(ROOT / p for p in ("docs/M_MODE_A_P4_PROTOCOL.md", "global.json", "Directory.Build.targets"))
    return {p.relative_to(ROOT).as_posix(): digest(p) for p in files}


def prepare(scope):
    e = scope / "evidence"
    old = scope.parent / ARCHIVE / "evidence"
    captured = {}

    def pinned(file, expected):
        require(digest(file) == expected, file)
        captured[str(file)] = expected

    pinned(old / "audit.json", "F4568D18B34E7EF5DCA285FF638AEA545C74B822907A5DBA434EE2F3008D8266")
    checks = json.loads((old / "audit.json").read_text())["sha"]
    for name in ("baseline.json", "steps.bin.gz", "cases.jsonl.gz", "AThree.cs", "Replay3.cs"):
        pinned(old / name, checks[name])
    sources = json.loads((old / "baseline.json").read_text())
    for name, sha in sources.items():
        p = Path(name)
        if not p.is_absolute():
            pinned(ROOT / p, sha)
        elif ORACLE in p.parts and p.name in ("capture.json", "recordings.jsonl.gz", "frames.bin.gz"):
            pinned(scope.parent / ORACLE / "evidence" / p.name, sha)
    require(sum(ORACLE in Path(key).parts for key in captured) == 3, "P15 evidence")
    require(CORE in sources, "Missing production source pin")
    content = (ROOT / CORE).read_text(encoding="utf-8-sig")
    # Narrow substitutions only. The default C clock stays at 12; init-only
    # StudyDelayMs is applied when RequestProfile activates C at the idle boundary.
    edits = [
        ("internal sealed class ResampledMotion :", "internal sealed partial class StudyMotion5 :"),
        ("public ResampledMotion(", "public StudyMotion5("),
        ("return profileEnabled && !UsesLongDelay ?", "return IsC ? StudyDelayMs : profileEnabled && !UsesLongDelay ?"),
        ("C-Z1 · Reconstruction 12 ms", "C-Z1 · Reconstruction {StudyDelayMs} ms"),
    ]
    for before, after in edits:
        require(content.count(before) == 1, before)
        content = content.replace(before, after)
    require("ResampledMotion" not in content, "Unexpected source self-reference")
    generated = scope / "study" / "StudyMotion5.cs"
    generated.parent.mkdir()
    with generated.open("x", encoding="utf-8", newline="\n") as f:
        f.write(content)
    write(e / "preflight.json", dict(sources=local_sources(), pinned=captured, copy=digest(generated), edits=edits))
    print("PASS A-P5 preflight", len(captured), "pinned inputs and sources")


if __name__ == "__main__":
    prepare(Path(sys.argv[1]).resolve())
