# Proposed house asset v2: shared source, two representations

2026-12-12. **Implementation assignment, not current runtime capability.** Restrict this experiment to the existing roofless house. The game remains in its present 2D renderer.

## Why v1 needs another step

The reviewed v1 kit has editable procedural source and independently sorted shell/front/bed/chest layers. It has no mesh export. Its Python polygon routines mix ground coordinates with projected vertical rise; face colours include fixed directional shading. The runtime validates one pinned 512x256 atlas, five named layers, exact hashes and fixed registration. Simply adding normal maps or calling this atlas "3D-ready" would not establish reusable geometry.

Create one authoritative asset definition from which both the present atlas and a real, importable 3D house are generated. Do not maintain a second hand-built house whose dimensions can drift. Neither representation owns gameplay state.

## Coordinates and calibration

Use asset-local **X/Z ground, Y up**, in simulation-world units; one plot is 20 ground units. The footprint is 60x60, three plots each way. Local origin is the rear ground corner at floor level; the current engine placement remains `building.Position - (10,10)`. The camera translation `(650,10)` belongs only to the current renderer.

Current projection, written in the new axes:

```text
u = 64 + 0.85*(X-Z)
v = 48 + 0.42*(X+Z) - H*Y
S = 0.85*sqrt(2)
elevation = asin(0.42/0.85)    approximately 29.61 degrees
H = sqrt(2*(0.85^2-0.42^2))   approximately 1.04508
```

This describes a candidate matching orthographic camera at 45-degree ground azimuth; implementation must verify handedness, view direction and screen-Y sign with axis markers. The old `rise` parameter is a projected distance, **not** world height. Convert it to Y using `rise/H`, and compute from the exact coefficients rather than rounded numbers.

| Existing contract | Shared-source representation |
| --- | --- |
| Ground corners | `(0,0)`, `(60,0)`, `(60,60)`, `(0,60)` in X/Z |
| Projected corners in the registered cell | `(64,48)`, `(115,73.2)`, `(64,98.4)`, `(13,73.2)` |
| Wall thickness / projected rise | 2 ground units / 22; world height `22/H` |
| Foundation / front trim | 4 projected units below floor / 2 above floor; divide heights by H |
| Bed footprint / projected rise | X=8, Z=8, size30x17 / 7 |
| Chest footprint / projected rise | X=45, Z=43, size10x10 / 10 |
| Sleeping attachment | `(23,7/H,16.5)`; preserve the engine's existing offset and assignment |
| Chest reference | `(50,10/H,48)`; reference metadata only, no new interaction rule |

The original front trim spans and open corner must remain recognizable. Capture and explicitly review changes to purely decorative details. Empty/assigned bed variants use identical transforms, bounds, pivots and attachment registration. Preserve bed index0 and chest index1 in the existing house adapter.

The 3D export must record a positive `metersPerWorldUnit` and apply it only at the export boundary; reimport tests must invert it. Choose and document the scale, without changing simulation positions or assuming Frongs have human dimensions. Do not use the 2D cell pivot as a mesh origin.

## Authoring definition

Provide a versioned, validated definition with stable part IDs, transforms, geometry, material references, semantic render roles, bounds and named sockets. Include the floor, foundation, rear walls, front trim, window frame/recess, independent bed components and independent chest components. Mesh normals and a declared material mapping must be produced from this source, not reconstructed from screenshots.

Keep the window's present decorative/no-gameplay contract. If it is a visual opening in the 3D export, author the actual opening/recess geometry; do not claim a painted dark rectangle transmits light. Mark any decorative geometry change for Vivi and leave navigation/visibility rules untouched.

The material source separates base colours from optional stylized face shading. Use restrained timber/stone/textile palettes; fixed upper-left shading may be applied by the 2D adapter but must not be baked into the 3D base colour as a permanent cast shadow. Document ambient/contact shading separately. No surrounding cast-shadow artwork should conflict with a later real light.

Represent roofless/cutaway visibility and layer roles explicitly, without building a general roof system. Sockets and geometric occluders are rendering/attachment metadata, never authoritative navigation, collision, occupancy or pick state. Future renderers can use them without moving the simulation.

## Two derived outputs

1. **Current 2D:** deterministically rasterize/bake the shared source at the calibrated projection into separately registered shell, front, empty/assigned bed and chest layers. Keep nearest sampling, binary-alpha baseline, in-cell borders/gutters, bounded atlas size and independent furniture sorting. Preserve v1 as a selectable comparison in the fixture; keep original code art as the default/failure fallback. Accept intentional reviewed art differences, not misregistration.
2. **3D proof:** export a valid glTF2.0 scene or GLB with independent furniture nodes, material references and sockets, then import it in an isolated Godot 3D proof scene. Capture the matching orthographic view and one changed-light/changed-view view to demonstrate real geometry. The proof may use a separate test scene, with no simulation or inference. Shipping normal play must not instantiate that scene or require Blender.

An optional Blender authoring front end is acceptable; committing only a `.blend` file or a decorative camera-facing quad is not acceptance. Keep a reproducible documented export route. Pixel material detail should remain light and readable; no production normal/depth maps are required for this bounded unit. If supplied, name coordinate/channel/colour-space conventions and validate them. Missing channels must be explicit, not silently represented as working dynamic lighting.

Use an asset-schema revision independent of app version and SQLite save version. Manifests must identify source/generator/projection hashes, layer regions, dimensions, materials and produced channels. Retain strict integrity checks for each supported revision; reject an invalid kit as a whole. Do not weaken existing hash checks to load arbitrary files. Portable determinism means identical decoded pixels and metadata across compressors, and reproducible encoded bytes on the same host, as in Sam's v1 fix.

## Acceptance and performance

Verify source validation, geometry bounds/normals, axis/corner/height calibration, all sockets, empty/assigned registration, export/reimport scale and independent furniture placement. Missing/corrupt/mismatched asset cases must use original art; unrequested normal play must not load experimental resources. The current 45% standing-face furniture fade, opaque sleeping bed, selection, picking, draw depth and physical state must survive.

Take fresh matched original/v1/v2 native screenshots at actual 1440x900 and 960x640, zoom1.45 and4.0, using the existing fixture states: selected, standing behind/in front of bed/chest, asleep, pickup, doorway, all eight directions of both species, night, pan, expansion and unchanged full town hall. Record seed, camera, tick, variant, source hashes and actual viewport size. Assess motion shimmer during a slow pan separately from still screenshots.

Cache parsed definitions, meshes, textures and alpha data once; no per-frame generation or file I/O. Repeat the existing paused CPU renderer/allocation sampler on comparable original/v1/v2 arms. Record explicit memory accounting and sampler limitations. Before production promotion, additionally measure GPU frame time where supported, a moving populated world and shared-GPU inference against unchanged controls; unavailable measurements stay unavailable. The December5 six-actor paused CPU result does not cover these gates. A working glTF export alone is not a game-wide HD2D migration.

## Official references checked 2026-12-12

Godot recommends [glTF2.0 for 3D scenes](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/available_formats.html). Exported glTF avoids requiring Blender on every player's machine. [CanvasTexture](https://docs.godotengine.org/en/stable/classes/class_canvastexture.html) supports normal/specular maps for the 2D path but cannot be used as a 3D material; keep authoring data reusable and renderer adapters explicit.
