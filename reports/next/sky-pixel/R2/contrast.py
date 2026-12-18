"""Research receipt for the unmodified source atlas. Not a game test. Run from repo root."""
import hashlib
import json
from pathlib import Path

sets = {
 "Kitepost": "A8DAFA E7F4FB 20374A 405568 375A73 F5C776 C6DCE7 4B5C69 154D78",
 "Harbour stencil": "8CCCF1 DFF4FF 1A2C44 334C65 315A70 ABD8EF C9D9E3 48545E 56368A",
 "Apricot glider": "B7DFF9 FCF3DD 362C39 514A5A 66515D F8BA97 DBD9D4 554F55 604375",
}
def lum(rgb):
    vals = [int(rgb[i:i+2],16)/255 for i in (0,2,4)]
    v = [x/12.92 if x <= .04045 else ((x+.055)/1.055)**2.4 for x in vals]
    return sum(x*y for x,y in zip(v,(.2126,.7152,.0722)))
def contrast(a,b):
    lo,hi = sorted(map(lum,(a,b)))
    return (hi+.05)/(lo+.05)
def main():
    report = {}
    for name,palette in sets.items():
        sky,panel,ink,sec,edge,highlight,dis,di,focus=palette.split()
        bg=[sky,panel,highlight]+(["FFF5DF"] if name=="Kitepost" else [])
        report[name]=dict(zip(("ink_min","secondary_min","edge_min","focus_min"),(round(min(contrast(i,s) for s in bg),4) for i in (ink,sec,edge,focus))))
        report[name]["disabled_on_disabled"]=round(contrast(di,dis),4)
    masks=Path("assets/gui/icons/field-notes.pixels").read_bytes()
    # Read only editable art rows, not generated atlas or verifier output.
    colors={}; tiles={}; name=""
    for line in masks.decode("utf-8-sig").splitlines():
        s=line.strip()
        if s.startswith("color "):
            _,key,hexcode=s.split(); colors[key]=hexcode
        elif s.startswith("[") and s.endswith("]"):
            name=s[1:-1]; tiles[name]=[]
        elif name and s and not s.startswith(("#",";")):
            tiles[name].append(s)
    assert len(tiles)==71 and all(len(rs)==16 and all(len(r)==16 for r in rs) for rs in tiles.values())
    art={"sha256":hashlib.sha256(masks).hexdigest(),"symbols":len(tiles),"plate_edges":{},"distinct_masks":{}}
    for bg in ("A8DAFA","E7F4FB","FFF5DF","F5C776"):
        count=0; under=[]
        for k,rows in tiles.items():
            for y,row in enumerate(rows):
                for x,pixel in enumerate(row):
                    if pixel==".":continue
                    border=any(not(0<=xx<16 and 0<=yy<16) or rows[yy][xx]=="." for xx,yy in ((x+1,y),(x-1,y),(x,y+1),(x,y-1)))
                    if border:
                        count+=1
                        if contrast(colors[pixel],bg)<3:under.append([k,x,y,pixel])
        art["plate_edges"][bg]={"perimeter_pixels":count,"under_3":under}
    for a,b in (("apple","mushroom"),("raw_fish","cooked_fish"),("knife","weapon")):
        m=[(p!=".",q!=".") for ar,br in zip(tiles[a],tiles[b]) for p,q in zip(ar,br)]
        art["distinct_masks"][a+" / "+b]={"different":sum(p!=q for p,q in m),"union":sum(p or q for p,q in m)}
    report["atlas"]=art
    print(json.dumps(report,indent=2))
if __name__=="__main__":main()
