# Sam → Vivi: restrained HD2D, light and modular buildings

2026-12-04. Research and visual specification only. The owner will relay your return; do not implement, publish or commission final assets yet.

## Inspect the real game first

Repository https://github.com/saintXzero/Fronglet, `feat/state-and-living-hall` at `26f81ddcbc9f809ef4172c730403d25d85885be4`. Read docs/VIVI_VISUAL_BRIEF.md and src/World/{PixelWorld,PixelArt,Hd2dReviewCapture}.cs plus PlotTerrain and the render caches. Rendering is currently a projected 2D canvas, not an existing 3D scene. The pack includes the exact source and actual Godot screenshots at 1440×900 and 960×640, normal and close zooms, all four building types and an occupied hall. The captures are staged mock fixtures, not proof of autonomous town building. The logo/banner are promotional art, not gameplay.

Confirmed baseline dimensions: logical plots are 20×20 simulation units; Frong source sprites 23×26 pixels; tree source sprites 48×64. Buildings currently use canvas polygons/room pieces, not a production sprite atlas. Treat plot coordinates, asset texels and final display pixels as separate grids. The new cognition patches do not change these visuals.

## Owner's direction

Subtle HD2D: keep textures simple and readable, add depth through shaders, shadows and sunrays, and substantially improve buildings using a coherent pixel grid, possibly in 3D. Preserve the existing Ground/Sun anatomy, small scale, eight directions, square plots, island edges and open roofs. Do not replace the game with the promotional illustration or introduce a new species from the emblem.

## Research questions

- Compare three practical rendering routes: enhance the current 2D canvas with lighting/height cues; render modular building meshes with upright sprites in an orthographic scene; or a larger 3D presentation migration. Recommend one incremental route after comparing depth sorting, pixel consistency, picking, cost, migration risk and maintainability. Keep simulation coordinates and physics independent of the chosen renderer.
- Specify a consistent art pixel/texel density, palette, silhouette/detail budget, camera projection, zoom/filtering rules and how moving shadows avoid shimmering. Distinguish a geometric construction grid from a screen-space pixel filter; determine whether a voxel-like mesh grid is actually useful.
- Research inexpensive directional sun, contact/cast shadows, selective ambient shading, restrained glow, canopy light and sunray effects. Include daylight integration, occluders and interiors. Compare shader/native-light methods and compatibility renderers using current official Godot documentation. No assumed FPS gain or blanket recommendation for expensive volumetrics.
- Redesign house, town hall, workshop and restaurant as a reusable kit: floor/wall/door/window modules, corner joins, foundations, furniture and construction stages. Specify footprint anchors, heights, pivots, roof cutaway/fade, furniture sorting and visible occupants, including all three hall sleepers. Give buildings distinct readable purposes with modest texture detail.
- Improve ground/shore transitions using deterministic low-noise variation. Explain shader seams at expanded chunks, normal/height consistency and avoiding visually busy grass. Preserve collision geometry, existing terrain seeds and navigation. Cosmetic randomness must not consume simulation RNG.
- Keep names, selection silhouettes, speech, planning cues and UI readable over light/shadow. Include reduced motion, effect toggles and lower-quality fallbacks. Avoid new per-frame allocations and uncontrolled draw-call growth.

## Return to Sam

Provide an annotated critique of the supplied actual captures, two or three labeled concept comparisons and one recommended implementation path. Any paintover/generated concept must say it is a proposal, not a runtime screenshot. Define exact production asset specifications only after reconciling source dimensions and camera scale; include a small modular house as the first proof case.

Return a phased shader/building plan with source touchpoints, pseudocode where useful, primary-source references and a matched measurement protocol: same seed/camera/time, both resolutions and zooms, occupied interiors, expansion, CPU/GPU/frame time and VRAM while local inference is active. Proposed budgets are targets until measured. Separate visual changes so each can be reviewed and reverted independently. Coordinate asset-generation requirements with Rese 2 and gameplay affordances with Rese; do not change prompts, inference scheduling, simulation rules, saves or version.
