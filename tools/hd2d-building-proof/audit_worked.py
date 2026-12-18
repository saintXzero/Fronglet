"""Audit explicitly labelled, separately rendered X11/Windows Godot room proof images.
No model/render benchmarking; captures must have been produced by the real scene first."""
from pathlib import Path
import argparse, hashlib, json, struct

V1="fronglet.shell.four-facades.v1"
V2="fronglet.shell.settlement.v2"
SHOTS=("four-rooms-normal-occupied","hall-inspect-three-sleep-one-standing",
       "rotating-hall-transition","opposite-cutaway","far-closed")
def require(value, message):
    if not value: raise ValueError(message)
def read_png(path):
    data=path.read_bytes()
    require(len(data)>32 and data[:8]==b"\x89PNG\r\n\x1a\n" and data[12:16]==b"IHDR",str(path))
    return struct.unpack(">II",data[16:24]),hashlib.sha256(data).hexdigest(),len(data)
def scan(root):
    records=[]; fingerprints={}
    for width,height in ((960,640),(1440,900)):
        for mode,revision in (("v1",V1),("v2",V2)):
            for day in ("day","night"):
                key=f"{mode}-{width}x{height}-{day}"
                folder=root/key; r=json.loads((folder/"receipt.json").read_text())
                require(r.get("actualRoomRevision")==revision,key+" actual revision missing or wrong")
                require(r.get("seed")==4317 and r.get("night")==(day=="night"),key+" fixture mismatch")
                require(r.get("renderer")=="forward_plus" and r.get("viewport")==f"{width}x{height}",key+" not native Forward+ capture at requested size")
                checks=r.get("checks",[]); require("disposal releases room nodes" in checks and "same triangle picker hits restored pitched roof" in checks,key+" incomplete scene receipt")
                require(sum("stored real native" in row for row in checks)==len(SHOTS),key+" missing shots")
                row={"arm":mode,"window":[width,height],"light":day,"revision":revision,"assertions":len(checks),"shots":{}}
                for shot in SHOTS:
                    size,h,n=read_png(folder/(shot+".png"));require(size==(width,height),key+"/"+shot+" dimensions")
                    require(h not in fingerprints,key+"/"+shot+" duplicates "+fingerprints.get(h,""))
                    fingerprints[h]=key+"/"+shot
                    row["shots"][shot]={"sha256":h,"bytes":n}
                records.append(row)
    return {"schema":1,"evidence":"Synthetic occupancy and camera in actual Godot room presenter, not spontaneous gameplay or the integrated 3D actor rig.",
        "paired":True,"captures":len(fingerprints),"renderer":"forward_plus","records":records}
if __name__=="__main__":
    p=argparse.ArgumentParser();p.add_argument("directory",type=Path);p.add_argument("--out",type=Path);a=p.parse_args()
    result=scan(a.directory);s=json.dumps(result,indent=2)+"\n"
    if a.out:
        with a.out.open("x",encoding="utf-8") as f: f.write(s)
    print(f"FRONGLET_WORKED_ROOM_IMAGES_OK arms={len(result['records'])} images={result['captures']}")
