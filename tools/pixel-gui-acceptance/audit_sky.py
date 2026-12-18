#!/usr/bin/env python3
"""Kitepost's secondary-surface regression on *actual* route PNGs (test-only Pillow).

These masks cover text-dense inner form/HUD regions, not the scenery. They catch
a dark old canvas, faint/absent foreground, or a staged solid fill. They are a
palette regression check, not OCR, a per-glyph contrast claim or art approval.
The production control-pair ratios are measured separately in PixelGuiRoute.
"""
import argparse,json,math
from pathlib import Path
from PIL import Image
from audit import inspect

# Coordinates normalized to the 16:10 viewport. The windowed 960 client has real
# 20px letterboxes; remove them only from the read coordinates, never from evidence.
MASKS={
    '02-world-form':(.29,.28,.69,.66),
    '03-model-form':(.29,.28,.69,.66),
    '04-personality':(.29,.24,.68,.59),
    '06-preview-result':(.28,.22,.71,.65),
    '07-graphics':(.30,.29,.69,.65),
    '09-world-events':(.025,.69,.24,.89),
    '11-pause':(.405,.41,.595,.64),
    '12-backups':(.37,.29,.63,.54),
}
BG=['A8DAFA','E7F4FB','FFF5DF','C6DCE7','F9FDFF','F5C776','AFCEDE']
FG=['20374A','405568','154D78','4B5C69','26583F','834333','705024']
def rgb(h):return tuple(bytes.fromhex(h))
BG,FG=tuple(map(rgb,BG)),tuple(map(rgb,FG))

def viewport_box(size):
    if size==(960,640):return 0,20,960,600
    if size in ((960,600),(1440,900)):return 0,0,*size
    raise ValueError(f'Unsupported sky-audit framing {size}; do not resize a capture to fit.')

def check_region(image,stage):
    x,y,w,h=viewport_box(image.size)
    l,t,r,b=MASKS[stage];box=(x+round(l*w),y+round(t*h),x+round(r*w),y+round(b*h))
    region=image.crop(box).convert('RGB'); n=region.width*region.height
    def matches(c,roles):return any(all(abs(a-b)<=6 for a,b in zip(c,t)) for t in roles)
    counts=region.getcolors(n)
    light=sum(k for k,c in counts if matches(c,BG))
    ink=sum(k for k,c in counts if matches(c,FG))
    # An outline alone is not a glyph: measure darkest *text-role* pixels, excluding Outline.
    if light/n<.25 or ink/n<.0010:
        raise ValueError(f'{stage}: missing readable light panel or text ink in {box}: light={light/n:.4f}, ink={ink/n:.4f}')
    return dict(region=box,samples=n,light=light,ink=ink)

def pixel_count(image,color,box=None,tolerance=7):
    src=image if box is None else image.crop(box)
    return sum(k for k,c in src.convert('RGB').getcolors(src.width*src.height)
               if all(abs(a-b)<=tolerance for a,b in zip(c,color)))

def cue_counts(folder):
    # These are actual, unscaled Godot embedded-window readbacks of named controls;
    # not re-painted reference swatches or a claim about their device-pixel dimensions.
    with Image.open(folder/'cue-name-rest.png') as rest,Image.open(folder/'cue-name-selection.png') as sel,Image.open(folder/'cue-adults-readonly.png') as num:
        if rest.size!=sel.size or not (40<sel.width<=2048 and 12<sel.height<=150):
            raise ValueError('Missing matching form input crop framing.')
        # Only the central band of the first characters; exclude the outside borders,
        # explicit focus brackets, clear button, spin arrows and empty trailing space.
        w,h=sel.size
        inside=(max(6,round(h*.23)),round(h*.22),min(w//2,round(h*3.4)),round(h*.78))
        base=pixel_count(rest,rgb('375A73'),inside);selected=pixel_count(sel,rgb('375A73'),inside)
        inverse=pixel_count(sel,rgb('FFF5DF'),inside)
        focused=pixel_count(sel,rgb('154D78'))-pixel_count(rest,rgb('154D78'))
        if selected-base<20 or inverse<3 or focused<12:
            raise ValueError(f'Native focus or selected name glyphs missing: {base=} {selected=} {inverse=} {focused=}')
        w,h=num.size
        if w<40 or h<12 or w>2048 or h>150:raise ValueError('Invalid native read-only crop.')
        number_box=(max(4,round(h*.18)),round(h*.22),min(w//2,round(h*1.6)),round(h*.80))
        # The real digit must have at least three unambiguously dark pixels in its
        # own area; a pale digit, border, spin arrows or a disabled gray rectangle fails.
        area=num.crop(number_box).convert('RGB')
        readable=[rgb(c) for c in ('4B5C69','405568')]
        digits=sum(k for k,c in area.getcolors(area.width*area.height) if any(all(abs(a-b)<=10 for a,b in zip(c,t)) for t in readable))
        disabled_fill=pixel_count(num,rgb('C6DCE7'))
        if digits<3 or disabled_fill<w*h*.25:
            raise ValueError(f'Native read-only digit missing: {digits=} {disabled_fill=}')
        return {'selectionFillDelta':selected-base,'selectedTextPixels':inverse,'focusColorDelta':focused,
                'readonlyDigitPixels':digits,'readonlyFillPixels':disabled_fill,'nameCrop':list(sel.size),'numberCrop':list(num.size)}

def caption_tails(img,probes):
    if not isinstance(probes,list) or sorted(p.get('glyph','') for p in probes)!=['body_ellipsis','body_ellipsis','hint_final_s','hint_final_s']:
        raise ValueError('Missing expected caption glyph probes.')
    ends=[]
    for p in probes:
        x,y,w,h=(p[k] for k in ('x','y','w','h'))
        if not (0<=x<x+w<=img.width and 0<=y<y+h<=img.height and 2<=w<=30 and 4<=h<=30):
            raise ValueError('Caption glyph region outside the unmodified frame.')
        area=img.crop((x,y,x+w,y+h)).convert('RGB');pixels=area.getcolors(w*h)
        ink=sum(n for n,(r,g,b) in pixels if r<.62*255 and g<.65*255 and b<.67*255)
        paper=sum(n for n,(r,g,b) in pixels if r>.77*255 and g>.73*255 and b>.60*255)
        if ink<2 or paper<2 or (ink,paper)!=(p['ink'],p['paper']):raise ValueError(f"{p['glyph']}: terminal glyph absent or disagrees with native readback")
        ends.append(dict(glyph=p['glyph'],ink=ink,paper=paper))
    return ends

def notice_rows(im,probe):
    if not isinstance(probe,dict):raise ValueError('Missing actual world-name/status witness.')
    x,y,w,h=(probe[k] for k in ('x','y','w','h'))
    if w<40 or h<10 or not (0<=x<x+w<=im.width and 0<=y<y+h<=im.height) or probe['nominal']<13.3:
        raise ValueError('Status size below the readable bound.')
    rows=im.crop((x,y,x+w,y+h)).convert('RGB')
    paper=pixel_count(rows,rgb('FFF5DF'),tolerance=8)
    if 5*paper<3*w*h or paper!=probe.get('paper'):
        raise ValueError('Status paper missing from the saved frame or disagrees with native readback.')
    px=rows.load();tallest=occupied=run=0
    for yy in range(h):
        ink=sum(r<.42*255 and g<.47*255 and b<.52*255 for r,g,b in (px[xx,yy] for xx in range(w)))
        run=run+1 if ink>=3 else 0
        tallest=max(tallest,run);occupied+=ink>=3
    if not 8<=tallest<=math.ceil(probe['nominal'])+3 or occupied>=h or (tallest,occupied)!=(probe['tallest'],probe['occupied']):
        raise ValueError('Status actual glyph height does not match the readable bound.')
    return {'longestInkBand':tallest,'occupiedRows':occupied,'nominalPhysicalPx':round(probe['nominal'],2),'paperPixels':paper}

def sky(folder):
    receipt=inspect(folder)
    data=json.loads((folder/'receipt.json').read_text(encoding='utf-8'))
    ratios=data.get('skyControls',{})
    thresholds={'selectedNameText':4.5,'nameSelectionAgainstField':3,'selectedGuidanceText':4.5,'uneditableAdultsText':4.5,
        'guidanceSelectionAgainstField':3,'disabledSetupText':4.5,'transcriptAgainstPaper':4.5}
    if set(ratios)!=set(thresholds) or not all(isinstance(ratios[k],(float,int)) and thresholds[k]<=ratios[k]<=21.01 for k in thresholds):
        raise ValueError('Missing or failing resolved production control color pairs.')
    measured={}
    for stage in MASKS:
        with Image.open(folder/(stage+'.png')) as im: measured[stage]=check_region(im,stage)
    tail_stages=('10-world-captions','10b-close-captions')
    native_tails=data.get('captionGlyphProbes',{})
    if set(native_tails)!=set(tail_stages): raise ValueError('Missing both native caption zoom witnesses.')
    tails={}
    for stage in tail_stages:
        with Image.open(folder/(stage+'.png')) as im: tails[stage]=caption_tails(im,native_tails[stage])
    with Image.open(folder/'09-world-events.png') as im: notice=notice_rows(im,data.get('noticeGlyphs'))
    return dict(viewportEvidence=receipt['pixels'],regions=measured,controlContrast=ratios,renderedInputCues=cue_counts(folder),captionTails=tails,worldNotice=notice,
        scope='Native secondary-surface/foreground masks plus resolved production control roles; not OCR or universal accessibility certification.')

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('folder',type=Path)
    print(json.dumps(sky(p.parse_args().folder),indent=2))
