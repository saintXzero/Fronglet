"""Audit this prototype's GLB layout and measure its packed data, using Python only.
Checks the tree contract, not arbitrary glTF files. Run after build_tree.py.
"""
import argparse
from collections import Counter
import hashlib
from itertools import combinations
import json
import math
from pathlib import Path
import struct

DEFAULT = Path(__file__).resolve().parent.parent / 'delivery'


def check(ok, label):
    if not ok:
        raise ValueError(label)


def decode(raw):
    magic, version, length = struct.unpack_from('<4sII', raw)
    check((magic, version, length) == (b'glTF', 2, len(raw)), 'GLB header')
    n, kind = struct.unpack_from('<I4s', raw, 12)
    check(n%4 == 0 and kind == b'JSON', 'JSON chunk')
    doc = json.loads(raw[20:20+n])
    size, kind = struct.unpack_from('<I4s', raw, 20+n)
    blob = raw[28+n:]
    check(kind == b'BIN\0' and size%4 == 0 and len(blob) == size, 'BIN chunk')
    check(doc['asset']['version'] == '2.0' and doc['buffers'] == [{'byteLength':size}], 'internal buffer')
    check(set(doc).issubset({'asset', 'scene', 'scenes', 'nodes', 'meshes', 'materials', 'buffers',
                             'bufferViews', 'accessors', 'extensionsUsed'}), 'unexpected GLB content')
    check(doc['extensionsUsed'] == ['GODOT_single_root'], 'optional root hint')
    check(doc['scene'] == 0 and doc['scenes'] == [dict(name='Tree', nodes=[0])], 'scene')
    check(doc['nodes'] == [dict(name='TreeRoot', children=[1, 2]), dict(name='Trunk', mesh=0),
                         dict(name='Canopy', mesh=1)], 'hierarchy and identity transforms')
    check([m['name'] for m in doc['meshes']] == ['Trunk', 'Canopy'], 'mesh names')
    return doc, blob


def read(doc, blob, i, index=False):
    a = doc['accessors'][i]
    v = doc['bufferViews'][a['bufferView']]
    fmt, typ, component, target = ('<H', 'SCALAR', 5123, 34963) if index else ('<3f', 'VEC3', 5126, 34962)
    check((a['type'], a['componentType'], v['target']) == (typ, component, target), 'component format')
    start = v['byteOffset']
    end = start+v['byteLength']
    check(v['buffer'] == 0 and start%4 == 0 and 0 <= start < end <= len(blob), 'buffer bounds')
    check('byteStride' not in v and not a.get('byteOffset') and 'sparse' not in a, 'packed layout')
    check(v['byteLength'] == a['count']*struct.calcsize(fmt), 'accessor span')
    data = list(struct.iter_unpack(fmt, blob[start:end]))
    if index:
        return [r[0] for r in data], end-start
    check(all(math.isfinite(x) for row in data for x in row), 'finite attribute')
    check(list(map(min, zip(*data))) == a['min'] and list(map(max, zip(*data))) == a['max'], 'accessor limits')
    return data, end-start


def cross(a, b):
    x, y, z = a
    u, v, w = b
    return (y*w-z*v, z*u-x*w, x*v-y*u)


def minus(a, b):
    return [x-y for x, y in zip(a, b)]


def audit(xyz, normals, indices):
    check(len(normals) == len(xyz) and len(indices)%3 == 0, 'attribute counts')
    check(set(indices) == set(range(len(xyz))), 'valid indices and referenced vertices')
    check(all(abs(math.hypot(*n)-1) < 1e-6 for n in normals), 'unit normals')
    edges = Counter()
    for i in range(0, len(indices), 3):
        tri = indices[i:i+3]
        a, b, c = [xyz[k] for k in tri]
        face = cross(minus(b, a), minus(c, a))
        check(math.hypot(*face) > 1e-12, 'zero-area triangle')
        for k in tri:
            check(sum(x*y for x, y in zip(face, normals[k])) > 0, 'face vs corner normal')
        edges.update(((a, b), (b, c), (c, a)))
    # Ignore hard-normal splits by comparing decoded positions.
    check(all(n == 1 and edges[(b, a)] == 1 for (a, b), n in edges.items()), 'closed oriented edges')


def srgb(rgb):
    def channel(c):
        return round(255*(12.92*c if c <= .0031308 else 1.055*c**(1/2.4)-.055))
    return '#' + ''.join('%02X'%channel(x) for x in rgb[:3])


def bounds(points):
    lo, hi = list(map(min, zip(*points))), list(map(max, zip(*points)))
    return {k:[round(x, 9) for x in v] for k, v in
            [('min', lo), ('max', hi), ('size', minus(hi, lo))]}


def metadata(raw):
    doc, blob = decode(raw)
    points = {'Trunk':set(), 'Canopy':set()}
    primitives = []
    materials = []
    for m in doc['materials']:
        p = m['pbrMetallicRoughness']
        color = p['baseColorFactor']
        check(m['alphaMode'] == 'OPAQUE' and color[3] == 1 and not m['doubleSided'], 'opacity and culling')
        check(0.75 <= p['roughnessFactor'] <= 1 and p['metallicFactor'] == 0, 'PBR')
        check(set(m) == {'name', 'alphaMode', 'doubleSided', 'pbrMetallicRoughness'} and
              set(p) == {'baseColorFactor', 'roughnessFactor', 'metallicFactor'}, 'no maps or emission')
        materials.append(dict(name=m['name'], baseColorSRGB=srgb(color), roughness=p['roughnessFactor'],
                              metallic=p['metallicFactor'], alphaMode=m['alphaMode']))
    for mesh in doc['meshes']:
        for prim in mesh['primitives']:
            a = prim['attributes']
            check(prim['mode'] == 4 and set(a) == {'POSITION', 'NORMAL'} and 'targets' not in prim, 'triangle surface')
            xyz, xlen = read(doc, blob, a['POSITION'])
            normals, nlen = read(doc, blob, a['NORMAL'])
            idx, ilen = read(doc, blob, prim['indices'], True)
            audit(xyz, normals, idx)
            points[mesh['name']].update(xyz)
            primitives.append(dict(node=mesh['name'], material=materials[prim['material']]['name'],
                                   triangles=len(idx)//3, vertices=len(xyz), positionBytes=xlen,
                                   normalBytes=nlen, indexBytes=ilen))
    def total(key):
        return sum(p[key] for p in primitives)
    attr = total('positionBytes')+total('normalBytes')
    ix = total('indexBytes')
    check(attr+ix == len(blob), 'byte accounting')
    check(total('triangles') <= 1500 and len(primitives) <= 4 and len(materials) <= 3, 'budget')
    crown = points['Canopy']
    all_points = crown|points['Trunk']
    box = bounds(all_points)
    foot = [(x, z) for x, y, z in points['Trunk'] if y == 0.0]
    check(foot and all(abs(sum(a)) < 1e-8 for a in zip(*foot)), 'ground center')
    def diam(pts):
        return max(math.dist(a, b) for a, b in combinations(pts, 2))

    base = diam(foot)
    xz = [(x, z) for x, y, z in crown]
    width, extent = diam(xz), diam(crown)
    radius = max(math.hypot(x, z) for x, z in xz)
    check(box['min'][1] == 0 and abs(box['size'][1]-.38) < 1e-6 and box['size'][1] <= .42, 'height')
    check(base <= .045 and max(width, extent, 2*radius) <= .30, 'diameters')
    return dict(assetId='tree-small-prototype-01', author='Asse (AI)', status='Experimental prototype',
                file='delivery/tree-small.glb', sha256=hashlib.sha256(raw).hexdigest(),
                format='glTF 2.0 binary', optionalExtensions=doc['extensionsUsed'],
                generation=dict(source='source/build_tree.py', requires='Python 3.10+ standard library', seed=None),
                axes='X/Z ground, +Y up', exportUnitsPerSimulationUnit=.01,
                root=dict(name=doc['nodes'][0]['name'], origin='ground contact center',
                          translation=[0, 0, 0], rotationXYZDegrees=[0, 0, 0], scale=[1, 1, 1]),
                nodes=[n['name'] for n in doc['nodes']], sockets=[],
                bounds=box, canopyBounds=bounds(crown), height=box['size'][1],
                canopyDiameterXZ=round(width, 9), canopyMaxRadiusFromRootXZ=round(radius, 9),
                canopyMaxChord3D=round(extent, 9), trunkBaseDiameterXZ=round(base, 9),
                counts=dict(meshes=len(doc['meshes']), primitives=len(primitives), materials=len(materials),
                            triangles=total('triangles'), vertices=total('vertices'), textures=0),
                geometryBytes=dict(positions=total('positionBytes'), normals=total('normalBytes'),
                                   attributes=attr, indices=ix, binChunk=len(blob), glbFile=len(raw)),
                storage='Float32 XYZ positions and normals, uint16 indices. Packed bytes only. Runtime VRAM unmeasured.',
                materials=materials, primitives=primitives, externalDependencies=[], textures=[],
                emission=False, lightOrShadowBake=False, groundPlane=False, rig=False,
                animation=False, colliders=False, scripts=False)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder', nargs='?', type=Path, default=DEFAULT)
    parser.add_argument('--write', action='store_true', help='write metadata instead of comparing it')
    args = parser.parse_args()
    result = metadata((args.folder/'tree-small.glb').read_bytes())
    path = args.folder/'asset-metadata.json'
    if args.write:
        path.write_bytes((json.dumps(result, indent=2)+'\n').encode())
    else:
        check(result == json.loads(path.read_bytes()), 'metadata mismatch')
    print('PASS', result['sha256'], result['counts'], result['geometryBytes'])
