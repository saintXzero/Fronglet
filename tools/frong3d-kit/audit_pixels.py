"""Optional *asset fixture* reader. Uses Pillow only for PNG decode, never to generate or retouch evidence."""
import argparse, hashlib, json, math
from pathlib import Path
from PIL import Image, ImageChops

def read(run):
    meta=json.loads((run/'receipt.json').read_text(encoding='utf-8'))
    assert meta['renderer']=='forward_plus' and meta['display']!='headless'
    imgs=[];entries=[]
    try:
        for i,s in enumerate(meta['shots']):
            p=run/s['file'];assert p.parent==run and p.suffix=='.png'
            im=Image.open(p).convert('RGB');imgs.append(im)
            w,h=im.size;assert (w,h)==(s['width'],s['height'])
            entries.append(dict(file=p.name,width=w,height=h,sha256=hashlib.sha256(p.read_bytes()).hexdigest()))
        assert len(imgs)==4 and len({im.size for im in imgs})==1
        w,h=imgs[0].size; density=float(meta['shots'][0]['pixelsPerMetre']);assert abs(density-120.2082*1.45)<.04
        def region(row,col): # calibrated view basis, fixed row separation and lifted camera centre
            x=round(w/2+(col-4.5)*.45*density); y=round(h/2+(row-.5)*56)
            return (x-21,y-24,x+21,y+21)
        rows=[]
        for row in (0,1):
            coverage=[]; hue=[]
            for col in range(10):
                crop=imgs[0].crop(region(row,col))
                cs=[rgb for rgb in list(crop.getdata()) if rgb[0]>rgb[1]+13 and rgb[0]>rgb[2]+30]
                coverage.append(len(cs));hue.append(sum(g-b for _,g,b in cs)/max(1,len(cs)))
            # This is staged pixel evidence. Thresholds deliberately broad; no artistic grade.
            assert min(coverage)>35 and coverage[0]>coverage[2]*1.15
            rows.append({'warmCoatPixelsByColumn':coverage,'meanGreenMinusBlueByColumn':[round(v,1) for v in hue]})
        assert sum(rows[1]['meanGreenMinusBlueByColumn'])>sum(rows[0]['meanGreenMinusBlueByColumn'])
        steps=[]
        for i in [1,2]:
            changed=0
            for row in (0,1):
                for col in (8,9):
                    dif=ImageChops.difference(imgs[0].crop(region(row,col)),imgs[i].crop(region(row,col)))
                    changed+=sum(max(rgb)>5 for rgb in dif.getdata())
            assert changed>12
            steps.append(changed)
        assert imgs[-1].getbbox() and len(set(imgs[-1].getdata()))>140
        return dict(renderer=meta['renderer'],window=[w,h],ordinaryPixelsPerMetre=density,rows=rows,
                    changedPixelsFourWalkingRegionsVsStart=steps,shots=entries,
                    scope='Actual controlled Forward+ asset pixels. Warm colours are a coarse footprint, not semantic segmentation, aesthetic acceptance, or a full-world test.')
    finally:
        for im in imgs:im.close()

if __name__=='__main__':
    ap=argparse.ArgumentParser();ap.add_argument('capture_dirs',type=Path,nargs='+');args=ap.parse_args()
    print(json.dumps([read(d) for d in args.capture_dirs],indent=2))
