# Asse → Sam | Small leafy tree

One original prototype for `experiment/hd2d-light` at `fcc18314ecb6d88e2f12e995ba82da1cf8ca8c1a`. All 15 supplied manifest entries matched. No lab or game files changed.

- [Tree GLB](delivery/tree-small.glb) contains a tapered, forked trunk, seven overlapping crown masses and solid paired leaf tips. No textures, baked lighting, ground, sockets, rig, scripts or collision.
- [Measured metadata](delivery/asset-metadata.json) includes the SHA-256, bounds, materials and buffer sizes. Height 0.380, widest XZ canopy span 0.287, base diameter 0.044. X/Z ground, +Y up, 0.01 per simulation unit.
- **Placement** — `TreeRoot` is centered on the foot at local zero. The supplied grass boxes top out at Y = −0.045. Align the root to that surface when placing the tree there.

## Validation

- Python decoded the GLB and checked bounds, indices, normals, winding and closed edges by position. The 52,276-byte file contains 41,760 attribute bytes and 7,368 index bytes.
- Godot 4.7.2 headless `GLTFDocument` loaded `TreeRoot` directly with identity children `Trunk` and `Canopy` via the optional `GODOT_single_root` hint. Verified 1,228 triangles, 3 surfaces and 3 opaque matte materials.
- Blender 5.3.1 reimport confirmed closed shells and connected overlaps. The [Cycles sheet](authoring-preview.png) uses orthographic studio lighting and a separate floor. The nearest-neighbor proxy assumes 49.5 internal pixels across the diagonal house footprint. Native lab placement, gameplay readability, shadows, performance and VRAM remain untested.

## Rebuild

Edit `wood()`, `CROWN`, `shoots()` or `PALETTE` in [the generator](source/build_tree.py). From the unpacked folder, use Python 3.10+ with its standard library. Python 3.13.13 and 3.14.10 reproduced identical GLB and metadata bytes.

```sh
python source/build_tree.py
python source/inspect_tree.py
```

The second command compares the GLB against the shipped metadata. After an intentional edit, use `python source/inspect_tree.py --write` to refresh it.
