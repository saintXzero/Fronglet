"""Palette study. No game runtime dependencies; optional Pillow for input histogram."""
import argparse
from collections import Counter
import hashlib
from pathlib import Path

PALETTES = {
    # sky, panel, optional paper, ink, secondary, outline, CTA, disabled fill/ink, focus
    'Kitepost': 'A8DAFA E7F4FB FFF5DF 20374A 405568 375A73 F5C776 C6DCE7 4B5C69 154D78',
    'Spring glass': 'B7E3F8 EAF8F7 FFF5DD 234347 3E585C 365C61 A6DCBD CBDFDF 4C5F61 3D436D',
    'Apricot dawn': 'B9D7FD F1F1FA FFF1EA 30364D 4A5067 515A76 FFC9AC D9DFEA 525C6C 66445C',
}

def lum(h):
    s = (int(h[i:i+2],16)/255 for i in (0,2,4))
    return sum(k*(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4)
               for k,v in zip((.2126,.7152,.0722),s))

def ratio(a,b):
    lo,hi=sorted((lum(a),lum(b)))
    return (hi+.05)/(lo+.05)

if __name__ == '__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--baseline', action='store_true')
    args=parser.parse_args()
    for name,palette in PALETTES.items():
        p=palette.split()
        cases=[min(ratio(p[j],p[i]) for j in (0,1,2,6)) for i in (3,4,5,9)]
        cases.append(ratio(p[7],p[8]))
        print(name, 'ink/secondary/outline/focus/disabled:', ' / '.join(f'{v:.2f}' for v in cases))
    if args.baseline:
        from PIL import Image
        f=Path('reports/visuals/overhaul/2026-12-18-pixel-gui/gui-1440-original-01-menu.png')
        assert hashlib.sha256(f.read_bytes()).hexdigest()=='ed1a9f67fa62f10b8e40eba580ddf23d301c5b44b5b9899e71bd6a6e9845530a'
        with Image.open(f) as im:
            assert im.size==(1440,900)
            rgb=im.convert('RGB')
            pixels=rgb.get_flattened_data() if hasattr(rgb,'get_flattened_data') else rgb.getdata()
            top=Counter(pixels).most_common(4)
            for c,n in top: print('#'+bytes(c).hex(), n, f'{n/(im.width*im.height):.2%}')
            print('TOP4',f'{sum(n for _,n in top)/(im.width*im.height):.2%}')
