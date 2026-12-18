"""Rebuild Reed from original editable row masks. Requires fontTools only for authoring."""
from pathlib import Path
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen
# Each hex pair is one 5-bit row from top to bottom. First row is y=7.
UP = """A 0e11111f111111
B 1e11111e11111e
C 0f10101010100f
D 1e11111111111e
E 1f10101e10101f
F 1f10101e101010
G 0f10101311110f
H 1111111f111111
I 07020202020207
J 0701010101110e
K 11121418141211
L 1010101010101f
M 111b1515111111
N 11191915131311
O 0e11111111110e
P 1e11111e101010
Q 0e11111115120d01
R 1e11111e141211
S 0f10100e01011e
T 1f040404040404
U 1111111111110e
V 11111111110a04
W 1111111515150a
X 11110a040a1111
Y 11110a04040404
Z 1f01020408101f
0 0e11131519110e
1 040c040404040e
2 0e11010204081f
3 1e01010601011e
4 02060a121f0202
5 1f10101e01011e
6 0610181e11110e
7 1f010202040408
8 0e11110e11110e
9 0e11110f01020c"""
LOW = """a 00000e010f110f
b 10101e1111111e
c 00000f1010100f
d 01010f1111110f
e 00000e111f100e
f 0304040e040404
g 00000f1111110f010e
h 10101e11111111
i 01000301010103
j 010003010101010106
k 101011121c1211
l 06020202020203
m 00001a15151515
n 00001e11111111
o 00000e1111110e
p 00001e1111111e1010
q 00000f1111110f0101
r 00000b0c080808
s 00000f100e011e
t 00040e04040403
u 0000111111110f
v 00001111110a04
w 0000111115150a
x 0000110a040a11
y 0000111111110f010e
z 00001f0204081f"""
PUN = {' ':'00','.':'00000000000001',',':'0000000000000102','!':'01010101010001','?':'0e110102040004',':':'00000100000100',';':'0000010000010102',"'":'010101','"':'050505','-':'00000007000000','_':'0000000000001f','/':'01010204081010','\\':'10100804020101','(':'01020202020201',')':'02010101010102','[':'03020202020203',']':'03010101010103','{':'03020204020203','}':'06020201020206','+':'000004041f0404','=':'00001f001f','<':'01020408040201','>':'08040201020408','#':'0a0a1f0a1f0a0a','%':'19190204081313','*':'0004150e1504','&':'0c120c1015120d','@':'0e11171517100e','|':'01010101010101','~':'0000000916','^':'040a11','`':'0201','$':'040f140e051e04','×':'0000110a040a11','·':'00000001','…':'00000000000015','–':'0000001f','—':'0000001f','’':'010102','‘':'010201','“':'050a05','”':'05050a','•':'0000040e040000','→':'0004021f0204','≡':'001f001f001f00'}
# Additional original UI signs; accented names and other scripts retain the native fallback.
PUN.update({'€':'0708101e101e0f','±':'0004041f0404001f','−':'0000001f','↔':'000a111f110a'})
rows={c:h for line in (UP+'\n'+LOW).splitlines() for c,h in [line.split()]};rows.update(PUN)
step=106; fb=FontBuilder(1024,isTTF=True); cmap={ord(k):f'uni{ord(k):04X}' for k in rows}
order=['.notdef']+list(cmap.values());fb.setupGlyphOrder(order);fb.setupCharacterMap(cmap)
glyphs={};metrics={}
for name,hexrows in [('.notdef','1f11151515111f')]+[(cmap[ord(k)],v) for k,v in rows.items()]:
    masks=bytes.fromhex(hexrows);width=max(masks).bit_length();pen=TTGlyphPen(None)
    # Trace the boundary of the union, not one polygon per dot (no internal seams).
    edges=set()
    for r,mask in enumerate(masks):
        for x in range(width):
            if mask & (1<<(width-x-1)):
                y=6-r
                contour=[(x,y),(x,y+1),(x+1,y+1),(x+1,y)]
                for a,b in zip(contour,contour[1:]+contour[:1]):
                    if (b,a) in edges: edges.remove((b,a))
                    else: edges.add((a,b))
    while edges:
        start,cur=min(edges);prev=start;path=[start];edges.remove((start,cur))
        while cur!=start:
            path.append(cur);opts=[b for a,b in edges if a==cur]
            dx,dy=cur[0]-prev[0],cur[1]-prev[1]
            # At a corner kiss follow the right-hand outline.
            def turn(b):
                vx,vy=b[0]-cur[0],b[1]-cur[1];return(dx*vy-dy*vx, -(dx*vx+dy*vy))
            nxt=min(opts,key=turn);edges.remove((cur,nxt));prev,cur=cur,nxt
        scale=lambda p:(p[0]*step,p[1]*step)
        pen.moveTo(scale(path[0]))
        for point in path[1:]: pen.lineTo(scale(point))
        pen.closePath()
    glyphs[name]=pen.glyph();metrics[name]=((width+1)*step if width else 3*step,0)
fb.setupGlyf(glyphs);fb.setupHorizontalMetrics(metrics);fb.setupHorizontalHeader(ascent=824,descent=-220,lineGap=0)
fb.setupNameTable(dict(familyName='Reed Pixel',styleName='Regular',uniqueFontIdentifier='Fronglet-Reed-1.1',fullName='Reed Pixel Regular',psName='ReedPixel-Regular',version='Version 1.1'))
fb.setupOS2(sTypoAscender=824,sTypoDescender=-220,sTypoLineGap=0,usWinAscent=824,usWinDescent=220);fb.setupPost()
fb.font.recalcTimestamp=False;fb.font['head'].created=fb.font['head'].modified=3786912000
fb.save(Path(__file__).with_name('ReedPixel.ttf'))
