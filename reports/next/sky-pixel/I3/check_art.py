#!/usr/bin/env python3
"""Compare the actual atlas PNG to the separate human-readable masks and test the plate auditor.
These in-memory/Pillow controls are NOT game-frame or native-render evidence.
Run from anywhere. Optional: --board output.png writes the small source-art review plate.
"""
import argparse, hashlib, json, sys, tempfile
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT/'tools/pixel-icon-kit'))
from audit_plate import audit
from bake import read_masks

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--board', type=Path)
args = parser.parse_args()
art = ROOT/'assets/gui/icons'
atlas = Image.open(art/'field-notes-atlas.png').convert('RGBA')
palette, masks = read_masks()
cells = {}
for i,k in enumerate(masks):
    x,y = i%8*16,i//8*16
    cells[k] = atlas.crop((x,y,x+16,y+16))
swatches = [(0,'203c34'), (19,'e7f4fb'), (38,'f5c776'), (57,'a8dafa'), (80,'fff5df')]
receipts = []
with tempfile.TemporaryDirectory() as work:
    for w,h in [(960,640),(1440,900)]:
        frame = Image.new('RGB',(w,h),'#A8DAFA')
        pitch = min(145,(w-16)//8)
        for i,k in enumerate(masks):
            for d,swatch in swatches:
                x,y = 8+i%8*pitch+d, 5+i//8*42
                scale = 2 if d==80 else 1
                cell = cells[k].resize((16*scale,16*scale),Image.Resampling.NEAREST)
                patch = Image.new('RGB',cell.size,'#'+swatch); patch.paste(cell,mask=cell.getchannel('A'));frame.paste(patch,(x,y))
        path = Path(work)/'fixture.png';frame.save(path);result = audit(path,state_controls=False)
        assert result['comparedPixels']==len(cells)*256*8 and result['maxChannelError']==0
        # A one-pixel error must turn the evidence red on EACH new/control surface.
        for d,_ in swatches: frame.putpixel((8+d,5),(255,0,255))
        frame.save(path); mutated=audit(path,state_controls=False)
        assert mutated['pixelsOver2']==5
        receipts.append(dict(size=[w,h],compared=result['comparedPixels'],maxChannelError=result['maxChannelError'],mutationErrors=mutated['pixelsOver2']))
def coords(k):
    return {(x,y) for y in range(16) for x in range(16) if cells[k].getpixel((x,y))[3]}
pairs = {}
for a,b in [('apple','mushroom'),('raw_fish','cooked_fish'),('knife','weapon')]:
    a1,b1=coords(a),coords(b)
    pairs[a+'/'+b]={'differentAlphaLocations':len(a1^b1),'union':len(a1|b1)}
    assert len(a1^b1)>=12
if args.board:
    fontpath = str(ROOT/'assets/gui/fonts/ReedPixel.ttf')
    title=ImageFont.truetype(fontpath,25); sub=ImageFont.truetype(fontpath,17); small=ImageFont.truetype(fontpath,15)
    board=Image.new('RGB',(820,356),'#A8DAFA'); ink='#20374A'; draw=ImageDraw.Draw(board)
    draw.text((24,12),'FIELD NOTES  /  SHAPE STUDY',font=title,fill=ink)
    draw.text((24,47),'Actual atlas artwork on Kitepost surfaces. Not a game frame.',font=small,fill=ink)
    surfaces=[('CLOUD','#E7F4FB'),('PAPER','#FFF5DF'),('HONEY','#F5C776'),('SKY','#A8DAFA')]
    for r,(label,color) in enumerate(surfaces):
        y=82+r*63
        draw.rectangle((24,y,795,y+59),fill=color,outline='#375A73',width=2)
        draw.text((36,y+20),label,font=sub,fill=ink)
        for j,k in enumerate(['apple','mushroom','raw_fish','cooked_fish','knife','weapon']):
            x=164+j*107; scaled=cells[k].resize((32,32),Image.Resampling.NEAREST)
            board.paste(scaled,(x+8,y+5),scaled);draw.text((x-5,y+39),k.replace('_',' '),font=small,fill=ink)
    board.save(args.board)
sha = lambda b: hashlib.sha256(b).hexdigest()
print(json.dumps({
    'kind':'source-art/independent PNG-to-mask auditor controls; NOT a render',
    'artSha256':{k:sha((art/k).read_bytes()) for k in ['field-notes.pixels','field-notes-atlas.png','FieldNoteGlyphs.cs','aliases.tsv']},
    'decodedRgbaSha256':sha(atlas.tobytes()),'alphaSilhouetteComparisons':pairs,'positiveAndNegativeControls':receipts},indent=2))
