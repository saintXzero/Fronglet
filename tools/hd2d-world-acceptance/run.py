"""Orchestrate one or more fresh actual-window captures on a local trusted Godot installation."""
import argparse, os, re, subprocess, sys
from pathlib import Path
from audit import audit
p=argparse.ArgumentParser();p.add_argument("--godot",required=True,type=Path);p.add_argument("--token",required=True);p.add_argument("--population",type=int,choices=[1,2,6,40],default=6)
p.add_argument("--size",choices=["960x640","1440x900","both"],default="both");p.add_argument("--night",action="store_true");p.add_argument("--quality",choices=["simple","balanced","enhanced"],default="balanced")
p.add_argument("--disable",default="",help="Candidate effect subset, comma-separated: contact,window,shafts,depth"); p.add_argument("--headless-mechanics",action="store_true")
a=p.parse_args(); project=Path(__file__).resolve().parents[2]; godot=a.godot.resolve()
if not re.fullmatch(r"[a-zA-Z0-9_-]{1,48}",a.token) or not godot.is_file():p.error("Use a fresh simple token and installed Godot .NET executable.")
if a.disable and any(x not in {"contact","window","shafts","depth"} for x in a.disable.split(",")):p.error("unknown disable option")
folder=project/"work"/"hd2d-six-proof"/a.token
if folder.exists():p.error("Use a fresh token; never overwrite/reuse an earlier managed run.")
for k,size in enumerate(("960x640","1440x900") if a.size=="both" else (a.size,)):
    for j,arm in enumerate(("original","current","candidate")):
        cmd=[str(godot),"--path",str(project),"--resolution",size,"--audio-driver","Dummy",
            *(["--headless"] if a.headless_mechanics else ["--rendering-method","forward_plus"]),
            "res://tools/hd2d-world-acceptance/World.tscn","--",f"--world-proof-run={a.token}",f"--world-proof-size={size}",f"--world-proof-population={a.population}",f"--world-proof-arm={arm}","--next-visual-saves"]
        if a.headless_mechanics:cmd.append("--hd2d-next-mechanics-proof")
        if k==0 and j==0:cmd.append("--world-proof-write-fixture")
        if a.night:cmd.append("--world-proof-night")
        if arm!="original":cmd.append("--hd2d-world-preview")
        if arm=="candidate":cmd.extend(["--hd2d-world-next","--hd2d-light-quality="+a.quality]);cmd.extend(["--hd2d-light-disable="+a.disable] if a.disable else [])
        # No shell interpolation, ownership of local test process only; no real inference.
        subprocess.run(cmd,cwd=project,check=True,timeout=420)
    if not a.headless_mechanics:print(audit(folder,size,a.population),flush=True)
print("HD2D_WORLD_GATE_COMPLETE", "headless scene mechanics only" if a.headless_mechanics else "native framebuffer evidence", "private/ and fixture JSON must stay local")
