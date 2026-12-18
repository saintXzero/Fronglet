#!/usr/bin/env python3
"""Verify every 1x/2x screen pixel against the independently baked editable masks (Pillow, test only)."""
import argparse,json
from pathlib import Path
from PIL import Image
from bake import read_masks

def tile_checks(frame):
    # Independent screen-pixel witness of focus vs selection, disabled text, name and
    # quantity. Do not use the game's receipt or just check !Disabled/HasFocus().
    w,_=frame.size
    ip=min(125,max(86,int(w*.71/7))); bx=12+7*ip; ap=min(154,(w-bx-8)//2)
    def count(x,y,width,height,hex_color):
        rgb=tuple(bytes.fromhex(hex_color)); region=frame.crop((x,y,x+width,y+height))
        return dict((c,n) for n,c in region.getcolors(width*height)).get(rgb,0)
    return {
        'focusedHouseHasBracket':count(bx,384,ap-4,106,'154d78')>=48,
        'selectedHallNotFocus':count(bx+ap,384,ap-4,106,'154d78')==0,
        'selectedHallHasCheck':count(bx+ap+6,390,16,16,'fff5df')>=24,
        'equippedAxeHasCheck':count(18+2*ip,510,16,16,'fff5df')>=24,
        'futureNameInkOnDisabledFill':count(17+6*ip,567,ip-14,50,'4b5c69')>=20 and count(17+6*ip,567,ip-14,50,'c6dce7')>=100,
        'appleNameHasInk':count(17,446,ip-14,50,'20374a')>=12,
        'visibleFiniteCount':count(17,388,ip-14,23,'405568')>=4,
    }

def audit(path, *, state_controls=True):
    frame=Image.open(path).convert('RGB');w,h=frame.size
    palette,tiles=read_masks();pitch=min(145,(w-16)//8);mx=0;bad=0;pixels=0
    for i,rr in enumerate(tiles.values()):
        ox,oy=8+i%8*pitch,5+i//8*42
        for dx,dy,scale,bg in [(0,0,1,'203c34'),(19,0,1,'e7f4fb'),(38,0,1,'f5c776'),(57,0,1,'a8dafa'),(80,0,2,'fff5df')]:
            for y,row in enumerate(rr):
                for x,index in enumerate(row):
                    color=bytes.fromhex(bg if index=='.' else palette[index][:6])
                    for sy in range(scale):
                        for sx in range(scale):
                            measured=frame.getpixel((ox+dx+x*scale+sx,oy+dy+y*scale+sy))
                            delta=max(abs(a-b) for a,b in zip(color,measured))
                            mx=max(mx,delta);bad+=delta>2;pixels+=1
    return {'size':[w,h],'decodedSprites':len(tiles),'surfaces':['legacy dark 1x','cloud 1x','honey 1x','sky 1x','paper 2x'],'comparedPixels':pixels,'maxChannelError':mx,'pixelsOver2':bad, 'tileStateChecks':tile_checks(frame) if state_controls else {}}
if __name__=='__main__':
    a=argparse.ArgumentParser(description=__doc__);a.add_argument('paths',nargs='+',type=Path);args=a.parse_args()
    reports=[audit(p) for p in args.paths];print(json.dumps(reports,indent=2));raise SystemExit(any(r['pixelsOver2'] or not all(r['tileStateChecks'].values()) for r in reports))
