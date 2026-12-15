"""Read-only package pin and source registration audit. Does not compile or run C#."""
import hashlib
import json
from pathlib import Path
import re
import struct
import subprocess
import sys
import xml.etree.ElementTree as ET

root = Path.cwd()
seed = Path(sys.argv[1]) if len(sys.argv) > 1 else root.parent / 'SOURCE-BASELINE.json'
ref = Path(sys.argv[2]) if len(sys.argv) > 2 else root.parent / 'reference/CURRENT-BINDINGS.json'
base = json.loads(seed.read_text())
registry = (root / 'src/Props/Catalogue/Registry.cs').read_text()
room_source = (root / 'src/World/RoomPresentation.cs').read_text()
contract = json.loads(ref.read_text())

pins = [e for e in base['files'] if e['materialized']]
for e in pins:
    assert hashlib.sha256((root / e['path']).read_bytes()).hexdigest() == e['sha256'], e['path']
print(f'BASELINE_MATERIALIZED_UNCHANGED {len(pins)}')
changed = subprocess.check_output(['git', 'diff', '--name-only', base['baseline_commit'] + '..HEAD'], text=True).splitlines()
assert changed and all(p.startswith(('src/PropWorld/', 'tools/prop-world-checks/', 'reports/coda3-prop-world-bridge/')) for p in changed), changed
print(f'OWNERSHIP_PATHS_OK {len(changed)}')

piece_count = 0
names = {'house': 'House', 'town_hall': 'Hall', 'workshop': 'Workshop', 'restaurant': 'Restaurant'}
for kind, layout in contract['runtime_buildings'].items():
    row = re.search(rf'{names[kind]}Pieces=\[(.*?)\];', room_source).group(1)
    observed = re.findall(r'new\((\d+),(\d+),(\d+),(\d+),(\d+),new\("(#[\da-f]+)"\),"([^"]+)"\)', row)
    expect = []
    for p in layout['furniture']:
        x,z,w,d = map(int, p['logical_rect_xz'])
        rise = int(p['projected_rise_pixels'])
        color = p['source_color_srgb']
        detail = p['source_detail']
        expect.append(tuple(map(str,[x,z,w,d,rise])) + (color,detail))
        literal = f'new({p["index"]},"{p["binding"]}","{detail}",new({x},{z},{w},{d}),{rise},"{color}")'
        assert literal in registry, literal
        piece_count += 1
    assert observed == expect, (kind, observed, expect)
print(f'ROOM_REFERENCE_PARITY_OK {piece_count} pieces / {len(names)} room kinds')

bindings = set(contract['woodland_mapping'].values()) | {'item.'+i for i in contract['item_ids']}
bindings |= {'building.'+kind for kind in names}
bindings |= {p['binding'] for layout in contract['runtime_buildings'].values() for p in layout['furniture']}
bindings |= {'building.foundation', 'building.wall-opening', 'construction.site'}
assert len(bindings) == contract['catalogue_counts']['P0'] == 34
print(f'FROZEN_REFERENCE_BINDINGS {len(bindings)} (reference count, not runtime coverage)')

for proj in ['src/PropWorld/Fronglet.PropWorld.csproj', 'tools/prop-world-checks/Fronglet.PropWorld.Checks.csproj']:
    path = root / proj
    tree = ET.parse(path)
    assert tree.findtext('.//TargetFramework') == 'net11.0'
    for r in tree.findall('.//ProjectReference'):
        assert (path.parent / r.attrib['Include']).resolve().is_file()
rootproj = (root / 'Fronglet.csproj').read_text()
assert 'src/PropWorld/**/*.cs' in rootproj and 'tools/**/*.cs' in rootproj
print('PROJECT_REFERENCE_PATHS_AND_EXISTING_EXCLUSIONS_OK')

fields = ['Fronglet.PropWorld/woodland/v1','sample-world','prop','12345678123412341234123456789abc','fieldstone']
digest = hashlib.sha256(json.dumps(fields,separators=(',',':'),ensure_ascii=True).encode()).digest()
seed = [1,42,12][struct.unpack('<Q',digest[:8])[0] % 3]
sample = json.loads((root/'reports/coda3-prop-world-bridge/illustrative-sample.json').read_text())
assert sample['seedGolden']['sha256'] == digest.hex() and sample['seedGolden']['seed'] == seed
print(f'ASCII_IDENTITY_HASH_GOLDEN {digest.hex()} seed={seed} (independent calculation)')
subprocess.run(['git','diff','--check',base['baseline_commit']+'..HEAD'],check=True)
print('GIT_DIFF_WHITESPACE_OK')
