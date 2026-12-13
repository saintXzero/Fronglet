"""Asse · Fronglet · tree-small-prototype-01. Run with stock Python 3.10+.

Edit the profiles in wood(), CROWN and shoots(). Coordinates below are
tenths of a simulation unit (0.001 export units), in a 45-degree drafting
frame: right, height, towards the viewer. The rotation is in the vertices.
"""
from collections import defaultdict
from math import cos, sin, sqrt, pi, radians
from pathlib import Path
import json
import struct
import sys

BARK, FOLIAGE, FLUSH = range(3)
PALETTE = [
    ("Hazel", "#956543", 0.90),
    ("Laurel", "#4D7744", 0.87),
    ("Leaf", "#83A552", 0.85),
]
BASE = Path(__file__).resolve().parent.parent / "delivery"


def add(a, b):
    return tuple(x+y for x, y in zip(a, b))


def sub(a, b):
    return tuple(x-y for x, y in zip(a, b))


def mul(a, k):
    return tuple(x*k for x in a)


def dot(a, b):
    return sum(x*y for x, y in zip(a, b))


def cross(a, b):
    x, y, z = a
    u, v, w = b
    return (y*w-z*v, z*u-x*w, x*v-y*u)


def unit(a):
    return mul(a, 1/sqrt(dot(a, a)))


def radial(u, v, angle):
    return add(mul(u, cos(angle)), mul(v, sin(angle)))


def export_xyz(point):
    x, y, z = point
    return ((x+z)*.001/sqrt(2), y*.001, (z-x)*.001/sqrt(2))


class Surface:
    """Triangle construction in local units, with shared ring indices."""
    def __init__(self):
        self.points = []
        self.faces = []

    def point(self, xyz):
        self.points.append(xyz)
        return len(self.points)-1

    def cap(self, ring, center, top):
        k = self.point(center)
        for a, b in zip(ring, ring[1:]+ring[:1]):
            self.faces.append((a, b, k) if top else (b, a, k))

    def band(self, lower, upper, omit=()):
        for i in range(len(lower)):
            if i in omit:
                continue
            j = (i+1) % len(lower)
            a, b, c, d = lower[i], lower[j], upper[j], upper[i]
            # Use the shorter diagonal when triangulating a bent panel.
            ac = sub(self.points[a], self.points[c])
            bd = sub(self.points[b], self.points[d])
            if dot(ac, ac) <= dot(bd, bd):
                self.faces.extend(((a, b, c), (c, d, a)))
            else:
                self.faces.extend(((a, b, d), (b, c, d)))

    def packed(self, crease):
        # Split normals at broad plane changes. Smooth the triangulation on
        # each side of a crease, never across a material or a separate lobe.
        points = [export_xyz(p) for p in self.points]
        normals = []
        incident = defaultdict(list)
        for index, tri in enumerate(self.faces):
            a, b, c = (points[k] for k in tri)
            normals.append(unit(cross(sub(b, a), sub(c, a))))
            for k in tri:
                incident[k].append(index)
        order, xyz, nrm, indices = {}, [], [], []
        limit = cos(radians(crease))
        for index, tri in enumerate(self.faces):
            for k in tri:
                group = {index}
                todo = [index]
                while todo:
                    f = todo.pop()
                    for g in incident[k]:
                        if g in group or dot(normals[f], normals[g]) < limit:
                            continue
                        if len(set(self.faces[f]).intersection(self.faces[g])) == 2:
                            group.add(g)
                            todo.append(g)
                key = (k, min(group))
                if key not in order:
                    total = (0, 0, 0)
                    for g in sorted(group):
                        total = add(total, normals[g])
                    order[key] = len(xyz)
                    xyz.append(points[k])
                    nrm.append(unit(total))
                indices.append(order[key])
        return xyz, nrm, indices


def wood(s):
    # Eight-sided flared foot, a crooked leader and four lateral forks.
    # A branch replaces two panels of its parent, sharing the opening.
    stems = [  # (right, height, depth, radius)
        (0, 0, 0, 22), (-1, 11, 0, 19), (-4, 38, -1, 16), (-7, 77, -3, 15),
        (-4, 106, -3, 14), (6, 129, -6, 12.5), (18, 154, -9, 11.5),
        (25, 176, -10, 11), (24, 198, -7, 10), (18, 229, -11, 8),
        (9, 282, -16, 5)
    ]
    forks = {  # Each segment maps to a central sector and limb sections.
        3:(4, [(-31, 107, 0, 11), (-49, 127, 3, 9.5), (-69, 142, 5, 8.5), (-79, 164, 9, 7), (-81, 203, 12, 5)]),
        4:(2, [(-4, 137, -26, 9), (-11, 155, -51, 8), (3, 201, -70, 5)]),
        5:(0, [(36, 153, -3, 10.5), (56, 162, 9, 9.3), (76, 181, 10, 8.5), (85, 223, 13, 5)]),
        7:(6, [(15, 198, 16, 8), (-6, 213, 38, 7), (-14, 246, 57, 4)]),
    }
    rings = []
    for j, (x, y, z, r) in enumerate(stems):
        ring = []
        for i in range(8):
            angle = i*pi/4
            flare = .90 if j < 2 and i%2 else 1
            ring.append(s.point((x+r*flare*cos(angle), y, z-r*flare*sin(angle))))
        rings.append(ring)
    s.cap(rings[0], stems[0][:3], False)
    for j, (lo, hi) in enumerate(zip(rings, rings[1:])):
        if j not in forks:
            s.band(lo, hi)
            continue
        mid, branch = forks[j]
        left, right = (mid-1)%8, (mid+1)%8
        s.band(lo, hi, (left, mid))
        last = [lo[left], lo[mid], lo[right], hi[right], hi[mid], hi[left]]
        prev = mul(add(stems[j][:3], stems[j+1][:3]), .5)
        outward = (cos(mid*pi/4), 0, -sin(mid*pi/4))
        side = cross((0, 1, 0), outward)
        for k, row in enumerate(branch):
            center = row[:3]
            nxt = branch[min(k+1, len(branch)-1)][:3]
            tangent = unit(sub(nxt, prev))
            low = unit(cross(side, tangent))
            across = cross(tangent, low)
            ring = [s.point(add(center, mul(radial(low, across, (i-1)*pi/3), row[3])))
                    for i in range(6)]
            s.band(last, ring)
            last, prev = ring, center
        s.cap(last, prev, True)
    s.cap(rings[-1], stems[-1][:3], True)


# The crown is built in boughs. Each rolls over a sloped shoulder into
# a scalloped lip. Shape data is fixed, with no noise, UVs or light bake.
# (material, center, radii, heading, lean XZ, slope XZ, contour profile)
CROWN = [
    (FOLIAGE, ( 18, 239, -62), (85, 68, 68),  7, (-10, 4), (-10, 3), 1), # back
    (FLUSH,  (-56, 275, -29), (70, 53, 65), -9, ( -5, 10), ( 12, -4), 0), # saddle
    (FOLIAGE, (-80, 226, 11), (62, 48, 62), 18, ( 10, -5), ( 13, 6), 2), # low elbow
    (FOLIAGE, ( 75, 251, 17), (65, 58, 66), -6, ( -9, -9), (-14, 3), 0), # long arm
    (FOLIAGE, (-18, 255, 58), (68, 56, 64), 38, (  7, -5), ( -6, -8), 1), # near
    (FLUSH,  ( 22, 319, -3), (76, 61, 72), -18, ( 10, -6), ( -6, 4), 2), # high crown
    (FLUSH,  ( 73, 257, 65), (48, 41, 40), 16, ( -8, 2), (-10, 4), 0), # lateral flush
]

# Radius and edge height by sector. Alternating high cuts and longer tips
# break up the outline without introducing individual leaf cards.
CONTOURS = [
    ([99, 100, 80, 99, 94, 76, 98, 102, 93, 78, 101, 96], [ 1, -6, 8, 3, 0, 7, -6, -1, 2, 9, 0, 2]),
    ([90, 101, 98, 78, 96, 99, 80, 95, 101, 97, 76, 99], [ 5, 0, -4, 5, 6, 2, 8, 3, -2, -6, 7, -2]),
    ([97, 79, 101, 96, 79, 100, 96, 98, 77, 95, 101, 96], [ 3, 7, -3, -6, 6, 1, -2, 2, 7, 5, -2, -4]),
]


def lobe(s, center, radii, heading, lean, slope, profile):
    rx, ry, rz = radii
    reach, edge = CONTOURS[profile]
    rings = []
    # section height, width, twist, influence of the edge contour
    for h, width, turn, scallop in [(-.74, .69, 4, .75), (-.32, 1, 0, 1),
                                    (.20, .95, 2, .78), (.69, .72, 9, .32)]:
        ring = []
        for i, size in enumerate(reach):
            a = radians(heading + turn + 360*i/len(reach))
            u, v = cos(a), -sin(a)
            radius = width*(1+(size/100-1)*scallop)
            x = rx*u*radius + lean[0]*h
            z = rz*v*radius + lean[1]*h
            y = ry*h + (slope[0]*u+slope[1]*v)*width + edge[i]*ry*.025*scallop
            ring.append(s.point(add(center, (x, y, z))))
        if rings:
            s.band(rings[-1], ring)
        rings.append(ring)
    s.cap(rings[0], add(center, (-lean[0], -ry, -lean[1])), False)
    s.cap(rings[-1], add(center, (lean[0], ry, lean[1])), True)


def bud(s, origin, tip, breadth, normal):
    # A plump, folded bud with a closed diamond section, a midrib and
    # a short, turned-up point. Both shoulders emerge from the bough.
    d = sub(tip, origin)
    across = unit(cross(normal, d))
    up = cross(unit(d), across)
    rings = []
    for t, b, h in [(.40, 1, .20), (.74, .82, .22)]:
        p = add(add(origin, mul(d, t)), mul(up, h*breadth))
        ring = [s.point(add(p, mul(across, b*breadth))),
                s.point(add(p, mul(up, b*.65*breadth))),
                s.point(add(p, mul(across, -b*breadth))),
                s.point(add(p, mul(up, -b*.55*breadth)))]
        if rings:
            s.band(rings[-1], ring)
        rings.append(ring)
    s.cap(rings[0], origin, False)
    s.cap(rings[-1], tip, True)


def shoots(surfaces):
    # Paired growth tips. Bases sit inside their parent volumes.
    for material, origin, normal, tips in [
        (FLUSH, (-101, 274, -2), (-.3, .9, 1), [((-141, 257, 6), 14), ((-112, 243, 40), 15)]),
        (FLUSH, (-19, 285, 95), (0, .7, 1), [((-60, 266, 108), 13), ((-6, 252, 131), 16)]),
        (FOLIAGE, (-89, 227, 49), (0, .2, 1), [((-118, 195, 59), 13), ((-77, 180, 59), 18)]),
        (FLUSH, (31, 353, -36), (0, 1, 1), [((-2, 355, -74), 12), ((77, 371, -60), 16)]),
        (FOLIAGE, (99, 263, 29), (.7, .6, 1), [((136, 233, 54), 17), ((135, 278, 41), 14)]),
        (FLUSH, (19, 270, -106), (0, .5, -1), [((-26, 250, -124), 15), ((34, 232, -138), 16)]),
    ]:
        for tip, width in tips:
            # Keep each tip's buried base distinct when welding by position.
            base = add(origin, mul(sub(tip, origin), .03))
            bud(surfaces[material], base, tip, width, normal)


def linear(hexcode):
    def channel(i):
        c = int(hexcode[i:i+2], 16)/255
        return round(c/12.92 if c <= .04045 else ((c+.055)/1.055)**2.4, 8)
    return [channel(i) for i in (1, 3, 5)]+[1.0]


def build():
    surfaces = [Surface() for _ in PALETTE]
    wood(surfaces[BARK])
    for material, *shape in CROWN:
        lobe(surfaces[material], *shape)
    shoots(surfaces)

    blob = bytearray()
    views, accessors = [], []

    def store(values, indices=False):
        while len(blob)%4:
            blob.append(0)
        data = (struct.pack('<%dH' % len(values), *values) if indices else
                b''.join(struct.pack('<3f', *row) for row in values))
        views.append(dict(buffer=0, byteOffset=len(blob), byteLength=len(data),
                          target=34963 if indices else 34962))
        blob.extend(data)
        item = dict(bufferView=len(views)-1, componentType=5123 if indices else 5126,
                    type='SCALAR' if indices else 'VEC3', count=len(values))
        if not indices:
            actual = list(struct.iter_unpack('<3f', data))
            item.update(min=list(map(min, zip(*actual))), max=list(map(max, zip(*actual))))
        accessors.append(item)
        return len(accessors)-1

    def primitive(material, crease):
        positions, normals, indices = surfaces[material].packed(crease)
        return dict(attributes=dict(POSITION=store(positions), NORMAL=store(normals)),
                    indices=store(indices, True), material=material, mode=4)

    document = dict(
        asset=dict(version="2.0", generator="Asse (AI) / tree-small-prototype-01"),
        # Optional Godot import hint. The core glTF scene also has one root.
        extensionsUsed=["GODOT_single_root"],
        scene=0, scenes=[dict(name="Tree", nodes=[0])],
        nodes=[dict(name="TreeRoot", children=[1, 2]), dict(name="Trunk", mesh=0),
               dict(name="Canopy", mesh=1)],
        meshes=[dict(name="Trunk", primitives=[primitive(BARK, 32)]),
                dict(name="Canopy", primitives=[primitive(FOLIAGE, 26), primitive(FLUSH, 26)])],
        materials=[dict(name=name, alphaMode="OPAQUE", doubleSided=False,
                        pbrMetallicRoughness=dict(baseColorFactor=linear(color),
                                                  metallicFactor=0, roughnessFactor=rough))
                   for name, color, rough in PALETTE],
        accessors=accessors, bufferViews=views, buffers=[dict(byteLength=len(blob))])
    data = json.dumps(document, separators=(',', ':'), allow_nan=False).encode('utf-8')
    data += b' '*(-len(data)%4)
    blob.extend(b'\0'*(-len(blob)%4))
    return (struct.pack('<4sII', b'glTF', 2, 28+len(data)+len(blob)) +
            struct.pack('<I4s', len(data), b'JSON')+data +
            struct.pack('<I4s', len(blob), b'BIN\0')+blob)


if __name__ == '__main__':
    dest = Path(sys.argv[1]) if len(sys.argv) > 1 else BASE
    dest.mkdir(parents=True, exist_ok=True)
    path = dest / 'tree-small.glb'
    path.write_bytes(build())
    print(path, path.stat().st_size, "bytes")
