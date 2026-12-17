"""Reject incomplete or unmatched native proofs. Does not infer visual quality."""
import hashlib
import json
import pathlib
import struct
import sys

root = pathlib.Path(sys.argv[1])
digest = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
frozen = digest(root / "frozen-world.json")
arms = {"compatibility": "gl_compatibility", "forward-control": "forward_plus", "candidate": "forward_plus"}
for size in ("960x640", "1440x900"):
    baseline = None
    for arm, renderer in arms.items():
        folder = root / size / arm
        receipt = json.loads((folder / "receipt.json").read_text())
        assert receipt["arm"] == arm and receipt["renderer"] == renderer
        assert receipt["fixtureSha256"] == frozen and receipt["checks"]
        assert receipt["timings"] and all(t["frames"] == 60 and t["warmup"] == 30 for t in receipt["timings"])
        images = {c["filename"]: c for c in receipt["captures"]}
        required = {"meadow-normal.png"}
        if arm == "candidate":
            required |= {"pan-zoom.png", "stone-lift.png", "stone-landed.png", "actor-behind-tree.png", "tree-removed.png",
                         "night.png", "hub-cleanup.png"} | {f"direction-{i}.png" for i in range(8)}
        assert required <= images.keys()
        for name, cap in images.items():
            path = folder / name
            assert path.parent == folder and path.is_file()
            with path.open("rb") as f:
                header = f.read(24)
            assert header[:8] == b"\x89PNG\r\n\x1a\n" and header[12:16] == b"IHDR"
            assert struct.unpack(">II", header[16:24]) == (cap["width"], cap["height"])
            assert (cap["width"], cap["height"]) == tuple(map(int, size.split("x"))), (size, arm, name)
            assert digest(path) == cap["sha256"] and cap["actualRenderer"] == renderer
        meadow = images["meadow-normal.png"]
        assert meadow["preview"] == (arm == "candidate")
        if arm == "candidate":
            room_paths = {"supported-room.png", "unsupported-room-fallback.png"} & images.keys()
            assert len(room_paths) == 1
            room = next(iter(room_paths))
            assert images[room]["preview"] == (room == "supported-room.png")
            assert not images["hub-cleanup.png"]["preview"]
        match = tuple(meadow[k] for k in ("width", "height", "zoom", "cameraX", "cameraY", "worldTime"))
        if baseline is None:
            baseline = match
        assert baseline == match, (size, arm, baseline, match)
        print(size, arm, "actual screenshot:", match[:2], "checks:", len(receipt["checks"]))
    if tuple(map(int, size.split("x"))) != baseline[:2]:
        print("NOTE: captured pixel dimensions differ from requested window; inspect viewport stretch and DPI.")
print("Matched receipt and PNG integrity audit passed; inspect native captures separately.")
