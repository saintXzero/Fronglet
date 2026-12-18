"""Audit the native isolated open/shutter optical matrix; Pillow used only to read real PNG pixels."""
import argparse, hashlib, json, math
from pathlib import Path
from PIL import Image, ImageChops

ARMS = {"open","no-contact","no-window","no-shafts","no-depth","no-panes","shutter","shutter-no-panes","simple","balanced","night","dawn"}

def need(ok, detail):
    if not ok: raise ValueError(detail)

def delta(a,b):
    if a.size!=b.size: raise ValueError("unmatched aperture pixels")
    r,g,z=ImageChops.difference(a,b).split()
    hist=ImageChops.lighter(ImageChops.lighter(r,g),z).histogram()
    return {"pixelsOver2":sum(hist[3:]),"sumLargestChannelDelta":sum(i*v for i,v in enumerate(hist)),"maxChannelDelta":max(i for i,v in enumerate(hist) if v)}

def audit(folder,size):
    rec=json.loads((folder/"receipt.json").read_text(encoding="utf-8-sig"))
    need(rec["schema"]==1 and rec["display"]!="headless" and rec["renderer"]=="forward_plus" and
         rec["scene"].startswith("procedural physical window booth") and isinstance(rec["worldSnapshotSha256"],str) and
         len(rec["worldSnapshotSha256"])==64,"not a real controlled Forward+ optical receipt")
    need(rec["deviceWideVram"] is None and rec["externalModelMemory"] is None,"device attribution must remain unknown")
    ids=[r["id"] for r in rec["results"]];need(len(ids)==len(set(ids)) and set(ids)==ARMS,"missing or duplicate matched arm")
    images={};rows=[];views={}
    for s in rec["results"]:
        k=s["id"];need(s["file"]==k+".png","unexpected receipt path")
        p=folder/s["file"]; need(s["sha256"]==hashlib.sha256(p.read_bytes()).hexdigest(),"PNG digest mismatch")
        with Image.open(p) as img:
            need(img.size==size==(s["width"],s["height"]) and img.format=="PNG","native pixel size differs");images[k]=img.convert("RGB")
        need(s["cameraSize"]==1.5 and s["frames"]==12 and s["warmup"]==8 and 0<s["frameMsP50"]<=s["frameMsP95"] and math.isfinite(s["frameMsP95"]),"incomparable measurement window")
        need(s["receipt"]["Quality"]==s["quality"] and s["receipt"]["InstanceWrites"]==0,"wrong quality or transform churn")
        need(s["engineTrackedBytes"]>=s["engineBufferBytes"]>0 and s["engineTrackedBytes"]>=s["engineTextureBytes"]>0,"native graphics counters unavailable")
        views[k]=s["receipt"]; rows.append({j:s[j] for j in ("id","file","sha256","quality","disabled","shutter","phase","cameraSize","frames","warmup","frameMsP50","frameMsP95","engineTrackedBytes","engineTextureBytes","engineBufferBytes")}|{"receipt":s["receipt"]})
    def effects(k):return (views[k]["WindowPatches"],views[k]["Shafts"])
    for k in ("open","balanced"):need(effects(k)==(2,2),k+" did not mount both real panes")
    for k in ("shutter","shutter-no-panes","no-panes","night","simple"):need(effects(k)==(0,0),k+" falsely submitted a pane")
    need(effects("no-window")== (0,2) and effects("no-shafts")== (2,0),"floor/air masks not independently isolated")
    need(views["simple"]["Batches"]==0 and not views["no-depth"]["DepthEnabled"] and views["open"]["DepthEnabled"],"quality or depth arm mismatch")
    stats={k:delta(images["open"],images[k]) for k in ("no-contact","no-window","no-shafts","no-depth","no-panes")}
    for k in stats:need(stats[k]["pixelsOver2"]>8,k+" had no material visible change")
    sealed=delta(images["shutter"],images["shutter-no-panes"])
    need(sealed["maxChannelDelta"]==0,"opaque shutter leaked an additive light cue")
    return {"size":size,"worldSnapshotSha256":rec["worldSnapshotSha256"],"adapter":rec["adapter"],"renderer":rec["renderer"],
        "display":rec["display"],"openVsIndependentlyDisabled":stats,"closedVsBothDisabled":sealed,"run":rows}

def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("small",type=Path);parser.add_argument("large",type=Path);parser.add_argument("report",type=Path)
    p=parser.parse_args()
    if p.report.exists():raise SystemExit("use a new aggregate output")
    out={"schema":1,"evidence":"Synthetic frozen optical booth in a real window; static per-arm geometry/camera/clock. NOT whole-world artistic or sustained-performance acceptance. The two sizes have independent world IDs; only arms within one size are paired.","deviceWideVram":None,"externalModelMemory":None,
        "arms":[audit(p.small,(960,640)),audit(p.large,(1440,900))]}
    with p.report.open("x",encoding="utf8") as f:json.dump(out,f,indent=2);f.write("\n")
    print("FRONGLET_OPTICAL_PIXELS_OK two sizes, actual open effect and zero shutter leakage")
if __name__=="__main__":main()
