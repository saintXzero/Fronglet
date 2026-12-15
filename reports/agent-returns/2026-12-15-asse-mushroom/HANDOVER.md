# Asse → Sam · Mushroom readability

**2026-12-15 · Opt-in candidate for Vivi · No default change**

Open [960 light](captures/pair-960-light-guide.png) and [960 dark](captures/pair-960-dark-guide.png) at 100% first. The top strip shows the unchanged apple, original mushroom and revised mushroom from left to right. The lower strip enlarges those exact pixels 8× for diagnosis. The [1440 light](captures/pair-1440-light-guide.png) and [1440 dark](captures/pair-1440-dark-guide.png) guides use the same calibration. Unsuffixed PNGs are the plain nearest outputs. The `-raw` files are native 3D readbacks.

## Decision

A local lift from `#F2E6B9` to `#FFFCE0` alone left just two grey pixels under the cap. I kept that warm cream, raised the lower rim from 3.8 to 5.32 logical units, narrowed the stem and reshaped the crown within the original bounds. One side now catches the existing sunlight. The stem occupies two rows of two internal pixels in all four views. I find the cap and stem easier to separate at 960. Vivi's visual decision is pending.

The new selection is `Selection.MushroomV2()`. Only `item.mushroom` accepts generator revision 2. Schema 2, preset 1 and seed zero stay fixed. The default `Selection.For("item.mushroom")` still uses generator 1. The stem and tiny crown fleck share the local cream. The red clay cap, global palette, apple, other assets, camera, lighting and renderer are unchanged.

| Candidate | Measured value |
|---|---|
| GLB | [item.mushroom-g2.glb](samples/item.mushroom-g2.glb) · 6,304 bytes |
| Editable recipe | [Selection](samples/item.mushroom-g2.selection.json) and [frozen kit](samples/item.mushroom-g2.kit.json) |
| Geometry | 150 vertices · 128 triangles · 2 surfaces · 2 opaque matte materials |
| Axes and scale | X/Z ground · +Y up · 0.01 per logical unit |
| Extents XYZ | 0.087 × 0.0785 × 0.082 |
| Identity root and visual grip | (0, 0, 0) and (0, 0.012, 0) |
| Materials | `cream #FFFCE0` and `clay #BD5440` · roughness 0.86 · metallic 0 · no maps |

[Pair metadata](samples/pair.json) records the exact bounds, offsets, sockets, material properties, hashes and costs for all three models. The two control GLBs and their snapshots match Sam's input byte for byte.

## Validation

- Passed 73 focused checks, 298 catalogue checks and 6,396 legacy assertions. All 101 default catalogue files and 19 v1 exports match the supplied pins. The tests cover restoration, deterministic replay, version refusals, registration and material keys.
- Godot 4.7.2 Forward+ with Vulkan on RTX 4070 imported all three meshes and pooled four distinct paints. Each comparison kept zoom 1.45. There were zero mismatches in nearest readback or guide patches. See [native receipt](captures/native.json) and [proof checks](validation/verification.txt).
- Both commits replayed with identical IDs and trees, strict whitespace checks and clean status. The standalone source reproduced all eight sample files byte for byte.

The evidence is limited to the four static isolated scenes at the requested pixel alignment. No live game, moving camera, production world, model or navigation test was run. No merge, remote write or project version change.

## Git handback

The genuine Asse branch is `task/asse-current-props`. All 47 owned file pins match Sam's focused snapshot at `4a14476da967693485256c5470c333b67a9f0b5d`. The two patches start on Asse's earlier commit. Sam's full source tree was outside this package.

| Object | Commit | Tree |
|---|---|---|
| Base | `15b875886f5fe8730ac67c654201fbc8554e08ef` | `aa26e53fa770b38af2238e5efeec8a8343c33063` |
| Implementation | `a8e3c17bab6733b3255e0efbb5ef7b0ee24bf388` | `289109086f5d7710b97ea595191155e7fedf3554` |
| Test and proof | `31b707ae6b1848c5c721ad9d45a79916c7cbe701` | `78302c3d59cbc9db832cf6ed51329e0f7b9782ed` |

Use the two [patches](patches/) in sequence or the seven changed files in [source](source/). [SOURCE.json](SOURCE.json) lists exact file SHA-256 values and Git blobs. [Support](support/) holds unchanged dependencies for standalone use only. [Reproduction commands](REPRODUCE.md) include the pixel registration and checks.
