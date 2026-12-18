"""Audit the native fixture output without any third-party Python packages."""
import argparse, hashlib, json, struct
from pathlib import Path

STAGES = ["01-menu","02-world-form","03-model-form","04-personality","05-preview-empty",
          "06-preview-result","07-graphics","08-actual-mock-boot","09-world-events","10-world-captions",
          "10b-close-captions","11-pause","12-backups","13-returned-menu"]

def inspect(folder, require_client=False):
    """Raise ValueError instead of producing a pass if receipts or requested framing are absent."""
    r=json.loads((folder/"receipt.json").read_text(encoding="utf-8"))
    if r["mode"]!="mock" or not r["nativePixels"] or r["realModelLoads"]!=0 or r["stages"]!=STAGES:
        raise ValueError("Missing or non-native mock route.")
    if r.get("crtPixelGuard") is not True or r.get("offscreenAudience") is not True:
        raise ValueError("Missing visual CRT or offscreen audience control.")
    native=(r["imageWidth"],r["imageHeight"])
    if require_client and (native!=(r["width"],r["height"]) or r["captureMethod"]!="dedicated X11 client rectangle"):
        raise ValueError("Different client/viewport framing.")
    if not 0<r["closeWidth"]<=263 or not 0<r["normalWidth"]<=263:
        raise ValueError("Caption width outside the declared fixture limit.")
    seen=set()
    for stage in STAGES:
        b=(folder/(stage+".png")).read_bytes()
        if b[:8]!=b"\x89PNG\r\n\x1a\n" or b[12:16]!=b"IHDR" or len(b)<300 or struct.unpack(">II",b[16:24])!=native:
            raise ValueError("Invalid image for "+stage)
        digest=hashlib.sha256(b).hexdigest()
        if digest in seen: raise ValueError("Duplicate frame at "+stage)
        seen.add(digest)
    return dict(frames=len(seen),pixels=native,client=(r["width"],r["height"]),renderer=r["captureMethod"],mesh=r["usedMesh"],close_width=r["closeWidth"])

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("folder",type=Path);p.add_argument("--require-client",action="store_true")
    args=p.parse_args();print(json.dumps(inspect(args.folder,args.require_client),indent=2))
