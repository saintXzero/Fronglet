# Fronglet — research handoffs and current visual evidence

2026-12-03. Gameplay baseline **v0.03.5**, commit `2576ddf927d4240fa61ae9d818d8b06969fcb441`. The additional capture tool changes only opt-in review fixtures, not production art or game behavior. No release bump.

## Agent assignments

- [Rese: prompt usage, repetition and inference efficiency](rese.md)
- [Vivi: restrained HD-2D, ground textures and building quality](vivi.md)
- [Coda 2: meaningful gameplay implementations](coda-2.md)

These are owner-relayed research prompts, not reports from agents. No external agent has been contacted or started by Sam.

## Screenshots

22 unretouched native Godot PNGs: the same 11 scene types at **1440×900** and **960×640**. Seed 4317, paused mock cognition, reduced motion, disposable fixture saves; no live model calls or personal save use. Ordinary buildings were placed with the observer tool; the town hall uses the funded construction fixture and three assigned sleepers. These images show current art, not proposed HD-2D or a successful autonomous settlement. Menu promotional artwork is deliberately excluded from this pack.

[Open the local gallery](index.html), or inspect individual images below. The per-resolution capture manifests record world/projected camera coordinates, zoom, simulation time, source dimensions and staging notes. Small animation/ambient states can differ between captures; no pixel-exact performance comparison is claimed.

| View | 1440×900 | 960×640 |
|---|---|---|
| Terrain at normal zoom | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-1440x900/01-terrain-normal.png) | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-960x640/01-terrain-normal.png) |
| Ground and vegetation close-up | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-1440x900/02-ground-close.png) | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-960x640/02-ground-close.png) |
| Shoreline close-up | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-1440x900/03-shoreline-close.png) | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-960x640/03-shoreline-close.png) |
| Buildings in the world | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-1440x900/04-buildings-in-world.png) | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-960x640/04-buildings-in-world.png) |
| House at normal zoom | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-1440x900/house-normal.png) | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-960x640/house-normal.png) |
| House close-up | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-1440x900/house-close.png) | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-960x640/house-close.png) |
| Workshop at normal zoom | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-1440x900/workshop-normal.png) | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-960x640/workshop-normal.png) |
| Workshop close-up | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-1440x900/workshop-close.png) | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-960x640/workshop-close.png) |
| Restaurant at normal zoom | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-1440x900/restaurant-normal.png) | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-960x640/restaurant-normal.png) |
| Restaurant close-up | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-1440x900/restaurant-close.png) | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-960x640/restaurant-close.png) |
| Town hall with three sleepers | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-1440x900/town-hall-occupied.png) | [PNG](../../visuals/overhaul/hd2d-review-2026-12-03-960x640/town-hall-occupied.png) |

[1440 manifest](../../visuals/overhaul/hd2d-review-2026-12-03-1440x900/capture-manifest.json) · [960 manifest](../../visuals/overhaul/hd2d-review-2026-12-03-960x640/capture-manifest.json)

Known source dimensions: logical plots 20 world units; Frong sprites 23×26 pixels; tree sprites 48×64. Buildings are canvas polygons plus depth-sorted room pieces, not a building sprite atlas. The close-ups expose plain wall infill, limited floor/furniture material detail, simple shadows and occupant/furniture occlusion; Vivi should assess these at gameplay scale as well.

## Reproduction

Build with `tools/Run-Fronglet.ps1 -BuildOnly`, then run the registered shared Godot .NET engine with `--path . --resolution 1440x900 -- --capture-vivi-hd2d` (or `960x640`). The fixture creates only ignored `work` saves and writes screenshots into the dated review folders. Both native runs passed `FRONGLET_HD2D_REVIEW_OK`; build had zero warnings/errors. No ordinary full regression rerun was needed for this isolated capture-only addition. Owner world/model config hashes remained unchanged.
