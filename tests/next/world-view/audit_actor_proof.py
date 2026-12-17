"""Audit mechanical receipts, or a matched Forward+ PNG pair. Does not judge artwork."""

import argparse
import hashlib
import json
from pathlib import Path
import re
import struct
import sys


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def audit(path, mode):
    receipt = json.loads(path.read_text(encoding="utf-8-sig"))
    require(receipt["seed"] == 4317 and receipt["engine"].startswith("4.7.2"), "wrong seed/engine")
    frozen = receipt["fixtureSha256"]
    require(re.fullmatch(r"[a-f0-9]{64}", frozen), "missing fixture fingerprint")
    checks = receipt["checks"]
    expected = (
        "mixed forty admitted without hiding eggs, deceased, or juvenile",
        "three-person conversation and real next speaker survive normal snapshot restoration",
        "eight authoritative ground headings select distinct camera-relative art",
        "nearby actor legally rejoins the group and reserves a real seat",
        "group membership changes do not replace actors or duplicate a delivered bubble",
        "mixed view leaves complete gameplay snapshot and turn order unchanged",
        "40 actor identities, one egg and one blood mark reconciled",
        "transparent body corner is not an actor hit",
        "visible shell has a depth-registered care hit",
        "catalogue tree triangles block at least one previously pickable juvenile pixel",
        "removing real occluder restores prior actor coverage",
        "released actor uses gravity/fall pose",
        "removed actors/eggs/marks retire without world restart",
        "65th actor requests whole-view fallback, never truncation",
    )
    require(len(checks) >= 28 and len(checks) == len(set(checks)), "incomplete/duplicated checks")
    require(set(expected) <= set(checks), "missing required engine checks")
    if mode == "mechanics":
        require(receipt["display"] == "headless" and receipt["shots"] == [], "not a headless mechanics receipt")
        require("not a pixel" in receipt["scope"], "headless results must not certify pixels")
        return frozen, None
    require(receipt["display"] != "headless" and receipt["actualRenderer"] == "forward_plus", "not a native Forward+ viewport")
    require("Forward+ main-game alternate engaged" in checks and "actual viewport captured" in checks, "renderer not active")
    require(len(receipt["shots"]) == 1, "expected one native image")
    shot = receipt["shots"][0]
    require(shot["name"] == "mixed-forty.png", "unexpected screenshot filename")
    data = (path.parent / shot["name"]).read_bytes()
    require(len(data) > 24 and data[:8] == b"\x89PNG\r\n\x1a\n" and data[12:16] == b"IHDR", "not a PNG")
    dimensions = struct.unpack(">II", data[16:24])
    require(dimensions == (shot["width"], shot["height"]), "PNG dimensions mismatch")
    require(hashlib.sha256(data).hexdigest() == shot["sha256"], "PNG hash mismatch")
    return frozen, dimensions


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=["mechanics", "pixels"])
    parser.add_argument("receipts", nargs="+", type=Path)
    parser.add_argument("--fixture", type=Path, help="optionally verify the original disposable mock bytes")
    args = parser.parse_args()
    outcomes = [audit(p, args.mode) for p in args.receipts]
    require(len({x[0] for x in outcomes}) == 1, "input identities differ; not a matched pair")
    if args.fixture:
        require(hashlib.sha256(args.fixture.read_bytes()).hexdigest() == outcomes[0][0], "frozen fixture differs")
    if args.mode == "pixels":
        require(len(outcomes) == 2 and {x[1] for x in outcomes} == {(960, 640), (1440, 900)}, "actual pixel sizes must be 960x640 and 1440x900")
    print(f"FRONGLET_ACTOR_AUDIT_OK mode={args.mode} receipts={len(outcomes)} fixture={outcomes[0][0]}")


if __name__ == "__main__":
    try:
        main()
    except (OSError, KeyError, TypeError, ValueError) as error:
        print("FRONGLET_ACTOR_AUDIT_FAIL:", error, file=sys.stderr)
        sys.exit(1)
