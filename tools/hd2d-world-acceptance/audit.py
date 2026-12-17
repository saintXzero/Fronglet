"""Audit native triples using declared registered dimensions, SHA-256, actual state and pixel contents.
Only aggregate evidence is public; do not copy private SQLite data or manufactured input snapshots."""
from pathlib import Path
import argparse, hashlib, json, math, struct, sys, zlib
ARMS=("original","current","candidate")
STAGES={"settlement-before","settlement-reloaded","close-interior","far-roof","motion-0","motion-1","motion-2","expanded","expanded-reload","rollback","roll-forward"}
def require(ok, reason):
    if not ok: raise ValueError(reason)
def png(path, dims):
    b=path.read_bytes(); require(b[:8]==b"\x89PNG\r\n\x1a\n","not png"); at=8; hdr=None; data=bytearray(); end=False
    while at<len(b):
        require(at+12<=len(b),"truncated PNG"); n=struct.unpack_from(">I",b,at)[0]; require(n<=32_000_000 and at+12+n<=len(b),"invalid chunk bound")
        kind=b[at+4:at+8]; chunk=b[at+8:at+8+n]; crc=struct.unpack_from(">I",b,at+8+n)[0]
        require(zlib.crc32(kind+chunk)&0xffffffff==crc,"bad PNG CRC"); at+=12+n
        if kind==b"IHDR":
            require(hdr is None and len(chunk)==13,"invalid header"); hdr=struct.unpack(">IIBBBBB",chunk)
        elif kind==b"IDAT": data.extend(chunk)
        elif kind==b"IEND": end=True; break
    require(end and at==len(b) and hdr and hdr[:2]==tuple(dims) and hdr[2:]==(8,6,0,0,0),"unexpected size or image encoding")
    width,height=dims; limit=height*(1+4*width); dec=zlib.decompressobj(); raw=dec.decompress(data,limit+1)
    require(len(raw)==limit and dec.eof and not dec.unused_data and not dec.unconsumed_tail,"invalid framebuffer length")
    return hashlib.sha256(b).hexdigest()
def audit(root, size, population):
    out={}; dims=tuple(map(int,size.split("x")))
    for arm in ARMS:
        folder=root/f"{arm}-{size}-n{population}"; r=json.loads((folder/"receipt.json").read_text())
        require(r["schema"]=="fronglet-hd2d-six-proof/1" and r["arm"]==arm and r["pop"]==population and r["seed"]==4317 and r["actualModelCalls"]==0,"wrong arm")
        require(r["evidence"]=="native-framebuffer" and r["display"]!="headless" and r["outputPixels"]==list(dims) and r["actualRenderer"]=="forward_plus" and r.get("adapter"),"no verified native render")
        require(len(r["frames"])==len(STAGES) and {f["stage"] for f in r["frames"]}==STAGES,"missing or duplicate capture")
        for f in r["frames"]:
            require(f["renderer"]=="forward_plus" and f["preview"]==(arm!="original"),"unwanted presentation fallback")
            require(f["internalSize"]==(None if arm=="original" else list(dims)),"unmatched internal pixels")
            require(f["anchorWorstPixels"] is None if arm=="original" else isinstance(f["anchorWorstPixels"],(int,float)) and 0<=f["anchorWorstPixels"]<=1,"missing projected actor/canvas calibration")
            require(f["actualRigidActorCount"]==(population if arm=="candidate" else 0),"rig fallback or control contamination")
            require(png(folder/(f["stage"]+".png"),dims)==f["sha256"],"mismatched captured PNG")
        require(len(r["hub"])>=3 and all(h["providerDrained"] and h["viewReleased"] for h in r["hub"]),"incomplete lifecycle")
        require(len(r["intervals"])==2 and all(len(i["loopMs"])==10 and all(math.isfinite(x) and x>=0 for x in i["loopMs"]) for i in r["intervals"]),"incomplete frame intervals")
        require(r["parity"] and r["parity"][0]["fractionPixelsChannelDeltaAbove12"]<=.015 and r["parity"][0]["meanAbsoluteChannelDelta"]<=1.5,"actual picture parity failed")
        if arm=="candidate":
            require(isinstance(r["identityBefore"],str) and len(r["identityBefore"])==64 and r["identityBefore"]==r["identityReload"],"registration did not survive real load")
            require(all(i["grassInstances"]>0 and i["grassBatches"]>0 and i["rigParts"]>=population and i["rigMeshes"]>0 and i["roomParts"]>0 and i["roomShadowCasters"]>0 and i["effects"]["quality"] in ("balanced","simple","enhanced") for i in r["intervals"]),"candidate evidence missing")
        else: require(r["identityBefore"] is None and r["identityReload"] is None,"control unexpectedly used world-next")
        out[arm]=r
    require(len({r["inputSha256"] for r in out.values()})==1,"different synthetic input")
    for stage in STAGES:
        rows=[next(f for f in r["frames"] if f["stage"]==stage) for r in out.values()]
        require(all(f["camera"]==rows[0]["camera"] and f["worldTime"]==rows[0]["worldTime"] for f in rows),"unmatched camera/time "+stage)
    require(len({r["frames"][0]["sha256"] for r in out.values()})==3,"identical control/candidate images")
    for arm,r in out.items():
        motion=[f["sha256"] for f in r["frames"] if f["stage"].startswith("motion-")]
        require(len(set(motion))>=2,"identical motion captures "+arm)
    return {"size":size,"population":population,"input":out["candidate"]["inputSha256"],"capturesPerArm":len(STAGES),"nativeControlTriple":True,
            "adapter":out["candidate"]["adapter"],"artAuthorized":False,"longRunPerformance":None,"deviceVram":None}
if __name__=="__main__":
    p=argparse.ArgumentParser();p.add_argument("root",type=Path);p.add_argument("--size",choices=["960x640","1440x900"],required=True);p.add_argument("--population",type=int,choices=[1,2,6,40],required=True)
    a=p.parse_args()
    try: print(json.dumps(audit(a.root,a.size,a.population),indent=2))
    except (ValueError,TypeError,KeyError,OSError) as exc: sys.exit("HD2D audit failed: "+str(exc))
