"""Read-only proof checks. Run with Python 3.10+ without -O from any directory."""
from pathlib import Path
from math import sqrt
import hashlib, json, struct, sys

if not __debug__:
    raise RuntimeError("Enable Python assertions")
root = Path(__file__).resolve().parents[1]
samples = root / "samples"
shots = root / "captures"
sys.path.insert(0,str(root / "support/tools/prop-gallery/Catalogue"))
from audit import check_glb


def read(path):
    return json.loads(path.read_bytes())


def coverage(kit):
    # Independent orthographic pixel-center test on the frozen triangles.
    # Measure only the stem below the small crown fleck. No image is synthesized.
    h = 1.045083728703112
    s = 49.3 / (.6 * sqrt(2))
    eye = (h / 1.7, .42 / .85, h / 1.7)
    def project(p):
        x, y, z = p
        return (s*(x-z)/sqrt(2),s*((x+z)*eye[1]/sqrt(2) - y*eye[0]*sqrt(2)),
                sum(a*b for a,b in zip(p,eye)))
    def side(a,b,c):
        return (b[0]-a[0])*(c[1]-a[1]) - (b[1]-a[1])*(c[0]-a[0])
    result = {}
    part, = kit["parts"]
    assert part["offset"] == [0,0,0]
    for surface in part["surfaces"]:
        v = surface["positions"]
        pixels = list(map(project,v))
        idx = surface["indices"]
        for i in range(0,len(idx),3):
            tri = idx[i:i+3]
            a,b,c = (pixels[k] for k in tri)
            area = side(a,b,c)
            if area >= -1e-10:
                continue
            stem = surface["material"] == 0 and max(v[k][1] for k in tri) < .06
            for y in range(-7,3):
                for x in range(-4,4):
                    p = (x+.5,y+.5)
                    weights = (side(b,c,p)/area,side(c,a,p)/area,side(a,b,p)/area)
                    if min(weights) < -1e-8:
                        continue
                    depth = sum(pt[2]*w for pt,w in zip((a,b,c),weights))
                    if (x,y) not in result or result[x,y][0] < depth:
                        result[x,y] = (depth,stem)
    return sorted(p for p,(_,stem) in result.items() if stem)


def main():
    report = read(samples/"pair.json")
    rows = report["rows"]
    assert [r["name"] for r in rows] == ["item.apple","item.mushroom","item.mushroom-g2"]
    for row in rows:
        check_glb(samples,row)
        assert hashlib.sha256((samples/row["descriptor"]).read_bytes()).hexdigest() == row["descriptorSha256"]
    apple,old,new = rows
    for field in ("binding","sockets","bounds"):
        assert old[field] == new[field]
    assert new["selection"] == dict(old["selection"],generatorVersion=2) == read(samples/"item.mushroom-g2.selection.json")
    assert old["parts"][0]["materials"][1] == new["parts"][0]["materials"][1] == apple["parts"][0]["materials"][0]
    a,b = (coverage(read(samples/r["descriptor"])["kit"]) for r in (old,new))
    assert a == [(-1,-1),(0,-1)] and b == [(-1,-2),(-1,-1),(0,-2),(0,-1)]
    print("PASS exact glTF attributes and indices, envelope, sockets, cap paint and explicit recipe")
    print("Projected stem pixels relative to root, legacy",a,"candidate",b)
    receipt = read(shots/"native.json")
    assert receipt["gpuRun"] and not receipt["failures"] and len(receipt["captures"]) == 4
    views = {c["file"]: c for c in receipt["captures"]}
    for w,h,scale in [(960,640,2),(1440,900,3)]:
        for mode,ground in [("light","#b1bf92"),("dark","#557358")]:
            name = f"pair-{w}-{mode}"
            shot = views[name]
            assert shot["ground"] == ground and shot["zoom"] == 1.45
            assert abs(shot["houseFootprintPx"]-49.3*scale)<.001
            assert shot["nearest"] == scale and shot["raw"] == [480,h//scale]
            assert shot["readbackPixelMismatches"] == shot["guidePixelMismatches"] == 0
            for suffix in ("","-raw","-guide"):
                data = (shots/(name+suffix+".png")).read_bytes()
                assert data[:8] == b"\x89PNG\r\n\x1a\n"
                assert list(struct.unpack_from(">II",data,16)) == (shot["raw"] if suffix == "-raw" else [w,h])
            for i,(r,p) in enumerate(zip(rows,shot["placements"],strict=True)):
                assert p["name"] == r["name"] and p["root"][1] == 0
                assert p["wholePixelShift"] == [[72,-152],[144,-152],[288,-152]][i]
                for coord,delta,ref in zip(p["projectedPixel"],p["wholePixelShift"],p["originalPixel"]):
                    assert abs(coord-ref-delta)<.001 and abs(coord-round(coord))<.001
            def values(i,points):
                pixels = shot["placements"][i]["rgbWindowXminus2Yminus5"]
                return [pixels[y+5][x+2] for x,y in points]
            print("PASS",name,"phase, PNG sizes, readback and guide receipts. Native stem RGB",values(1,a),"->",values(2,b))


if __name__ == "__main__":
    main()
