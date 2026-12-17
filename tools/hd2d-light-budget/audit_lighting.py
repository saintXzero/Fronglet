"""Audit two actual Forward+ previews. Headless/markers alone cannot substitute for real captures."""
import hashlib
import json
import math
from pathlib import Path
import struct
import sys

def need(ok, explanation):
    if not ok:
        raise ValueError(explanation)

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def validate(folder, frozen, size, arm):
    r = json.loads((folder / "receipt.json").read_text(encoding="utf-8-sig"))
    marker = (folder.parent.parent / f"{size}-{arm}.log").read_text(encoding="utf-8-sig", errors="replace")
    need(("FRONGLET_LIGHT_NEXT_MOUNT" in marker) == (arm == "light-next"), "mounted-light marker mismatch: "+arm)
    need("FRONGLET_HD2D_WORLD_PROOF_OK" in marker, "native run did not finish")
    need(r["arm"] == "candidate" and r["renderer"] == "forward_plus" and r["checks"] and r["fixtureSha256"] == frozen, "wrong fixture or renderer")
    caps = {}
    actual_size = tuple(map(int, size.split("x")))
    for c in r["captures"]:
        name = c["filename"]
        need(isinstance(name,str) and Path(name).name == name and "/" not in name and "\\" not in name and name not in caps, "bad/duplicate capture name")
        p = folder / name
        need(p.suffix == ".png" and p.is_file() and c["sha256"] == digest(p), "missing or altered PNG: "+name)
        with p.open("rb") as f: header = f.read(24)
        need(len(header) == 24 and header[:8] == b"\x89PNG\r\n\x1a\n" and header[12:16] == b"IHDR" and
             struct.unpack(">II", header[16:24]) == (c["width"], c["height"]) == actual_size, "wrong PNG dimensions")
        need(c["actualRenderer"] == "forward_plus", "capture used wrong renderer")
        if "worldTime" in c:
            need(all(isinstance(c[k], (int,float)) and math.isfinite(c[k]) for k in ("worldTime","zoom","cameraX","cameraY")), "missing camera/clock")
        caps[name] = c
    need({"meadow-normal.png","night.png","pan-zoom.png","stone-lift.png","actor-behind-tree.png","hub-cleanup.png"} <= caps.keys(), "required actual transitions missing")
    need(caps["meadow-normal.png"]["preview"] and not caps["hub-cleanup.png"]["preview"], "wrong preview state")
    stages = {}
    for t in r["timings"]:
        need(t["stage"] not in stages and t["warmup"] == 30 and t["frames"] == 60 and math.isfinite(t["frameMsP95"]) and t["frameMsP95"]>0, "missing matched frame window")
        g=t["graphics"]
        need(isinstance(g["Available"], bool), "missing graphics availability")
        if g["Available"]:
            need(g["Renderer"] == "forward_plus" and all(isinstance(g[k],int) and g[k]>=0 for k in ("TotalBytes","BufferBytes","TextureBytes")), "invalid engine counters")
        stages[t["stage"]]=t
    need(len(stages)>0, "no measured stages")
    return caps,stages

def compare(root,size):
    frozen=digest(root/"frozen-world.json")
    baseline, candidate=[validate(root/size/a,frozen,size,a) for a in ("light-control","light-next")]
    a,at=baseline; b,bt=candidate
    need(a.keys()==b.keys() and at.keys()==bt.keys(),"capture or timing stage mismatch")
    for n in a:
        for key in ("width","height","zoom","cameraX","cameraY","worldTime","preview"):
            need(a[n].get(key) == b[n].get(key), f"unmatched {key} for {n}")
    need(a["meadow-normal.png"]["sha256"] != b["meadow-normal.png"]["sha256"],"identical native meadow bytes despite enabled lighting")
    rows=[]
    for name in at:
        def tracked(t):
            g=t["graphics"]
            return {k:g[k] for k in ("TotalBytes","TextureBytes","BufferBytes")} if g["Available"] else None
        rows.append({"stage":name,"size":size,"frames_each":60,
                     "control_p95_ms":at[name]["frameMsP95"],"candidate_p95_ms":bt[name]["frameMsP95"],
                     "control_engine_tracked_bytes":tracked(at[name]),"candidate_engine_tracked_bytes":tracked(bt[name])})
    return rows

if __name__=="__main__":
    root=Path(sys.argv[1])
    print(json.dumps([r for size in ("960x640","1440x900") for r in compare(root,size)],indent=2))
    print("Paired native file integrity and camera controls only. Assess pixels manually. Engine-tracked counters exclude external models; no device/process VRAM or sustained FPS inference.")
