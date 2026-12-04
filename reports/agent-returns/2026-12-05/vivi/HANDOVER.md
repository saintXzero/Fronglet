# SAM IMPLEMENTATION HANDOVER — HD2D V01

FROM Vivi • 2026-12-05 • Research complete, implementation not started.
BASE `feat/state-and-living-hall` / `26f81ddcbc9f809ef4172c730403d25d85885be4` / v0.03.5. Do not mix in Coda 2 review candidates. Read RESEARCH.md for exact dimensions, screenshots, source audit and technical sources.

## Decision

Retain current GL Compatibility 2D canvas. First proof: one existing house and surrounding 9×9 plot study, then separate light/shadow and canopy ray experiments. No runtime 3D migration, full-world overhaul, final asset commission or new gameplay. Use provisional original art or cached primitives; owner approves before generalization. Offline orthographic meshes are allowed as asset authoring experiments only. Rese 2 owns asset production; Rese owns gameplay/affordances; owner relays requirements, no agents contacted by Vivi.

## Independent reviewable stages

1. **Baseline**: disposable worktree and isolated user data. Preserve capture manifests. Run existing visual capture and regression suite; add matched day/night, standing/sleeping/selected house, occupied hall and expansion fixtures. Capture baseline and measure before changes. Add fixture-only reversible visual flags with old renderer path intact; no version or save schema changes.
2. **V01A modular shell/materials**: `src/World/PixelWorld.cs` (`DrawBuilding`), `WorldAtmosphere.cs` (`InteriorDetail`), proposed `HousePresentation.cs`. Preserve transform, 60×60 footprint, floor plane and cutaway. Back wall 22–26 projected rise, 2–3 world-unit thickness, exposed caps, posts, inset windows, stone foundation 4–6 projected pixels down, staggered board joints. Cache static geometry/textures. Keep building depth sorting. No new roof or collision. Preserve all non-house types unchanged.
3. **V01B furniture/occlusion**: `RoomPresentation.cs`, `PixelWorld.cs`. Keep house bed (8,8,30,17,rise7) and chest (45,43,10,10,rise10), order, indices, visual anchors and assignment. Improve frame/mattress/pillow/blanket/chest silhouette. Separate raised decorative pieces from shell pass. Test standing face behind bed; use selective fade/cutaway of obstructing layer only when needed; no teleport, fake walkability or all-actors-on-top. Preserve picking and three hall sleepers; no new inventory. Stable depth tie-break if necessary, with parity checks.
4. **V01C meadow**: `PlotGround.cs`/`PlotChunkGround`, `WorldAtmosphere.cs`. Add low-contrast clustered texture 4–12 projected pixels, 10–20% coverage, coordinate hash independent of simulation RNG. 3–7 world-unit worn threshold/apron and interrupted shoreline fringe clipped to true geometry. Keep shared vertices, water polygons, terrain algorithm, chunk invalidation. Separate cached building-derived overlays from terrain revision; no rebuild on camera movement. Do not change navigation. Initial meadow study limited to fixture; defer world-wide deployment.
5. **V01D light**: `PixelWorld.cs`, `WorldAtmosphere.cs`, proposed cached cosmetic shadow/light pass. Upper-left fixed sun, day-phase intensity, finite 5–18 canvas-unit cast shadows, stronger contacts, local window warmth. Do not double-darken existing world modulation. Preserve names/speech/selection/planning indicators with separate overlay or equivalent bounded pass. Test stationary and moving shadows. Optional distinct reversible V01E canopy ray mask pass (1–2 per visible tree cluster, alpha .03–.09, 25–70 projected units); no screen-copy shader or volumetric fog. Reduced motion freezes phase; low quality disables rays/local lights. Native PointLight2D or SDF shader only separately after measured art/mask proof; no global DirectionalLight2D shadows. No new per-frame allocations from static geometry/texture work. No mandatory renderer change.
6. **Review and expansion decision**: matched evidence, performance receipts and regression logs for each independent change. Owner decides before applying modules to workshop, restaurant, town hall, broader terrain, or optional live orthographic 3D prototype. Construction stages must reflect real delivery/work state; no gameplay changes.

## Commands and measurement

From each isolated source checkout on Sam's Windows environment (Godot .NET path supplied by Sam):

```powershell
.\tools\Run-Fronglet.ps1 -BuildOnly -GodotPath $GodotPath
.\tools\Test-Fronglet.ps1 -GodotPath $GodotPath
# Visible engine, NOT headless for screenshots; use isolated OS/app-data context.
& $GodotPath --path (Get-Location).Path --resolution 1440x900 -- --capture-vivi-hd2d
& $GodotPath --path (Get-Location).Path --resolution 960x640 -- --capture-vivi-hd2d
& $GodotPath --path (Get-Location).Path --resolution 1440x900 -- --capture-vivi --vivi-before
```

Existing capture dispatch verified in source. Commands are proposed, not executed here; use separate worktrees so existing output folder names do not overwrite evidence. Extend opt-in fixture for exact matched tick, lighting phases, flags and metrics; do not present new flag names as existing CLI options. Existing fixture uses mock cognition, disposable worlds but reads user preferences: isolate user data. Historical CPU capture is only command recording. New protocol: 300 warmup frames, 1200 sampled ×3, alternate A/B, same seed 4317, fixed camera/time, both resolutions, 1.45 primary, 1.70 settlement, 3.50 max, 4.00 fixture close, 0.45 stress. Capture matched occupied interiors, expansion/shore/chunk seams, pan/zoom sequence, day/dusk/night, reduced motion and overlays. Separate idle/mock and controlled live-inference run with identical owner-approved copied configuration and request load, record GPU/VRAM/headroom, inference latency/token counts and errors. No model or prompt changes. GPU metric unavailable => null and explanation.

## Gates (proposed relative to fresh baseline; no measured new results)

- At 1.45 and 960×640, house reads as timber/plaster/stone, bed/chest identifiable, occupant visible; Frongs remain primary. At 3.5 and 4.0, material alignment and crisp edges; no halo/UV bleed. No shimmering or labels under rays; reduced motion respected.
- Footprint/coordinate transforms, navigation/collision, construction costs/jobs, finite resources/stock, save/reload/rollback, picking/pickup, selection, sleeping offsets, all three hall occupants, eight-direction sprites, dialogue/planning cues and diagnostics unchanged. Existing non-house appearances unchanged for V01A/B. Compare deterministic world snapshots/terrain mask hashes and RNG behavior; no cosmetic consumption of simulation RNG.
- Unchanged chunks rebuild zero, seam/expansion checks pass, no new per-frame texture creation. CPU draw median +≤0.20 ms, p95 +≤0.35 ms, managed +≤1KiB/redraw, total frame p95 +≤5%, GPU frame +≤0.5 ms if measurable, texture memory +≤8 MiB, terrain rebuild +≤20%. Investigate draw calls +>10%; no inference regression outside repeat variance. Record actual distributions and any misses, not assumed improvement.
- Full native regression script, baseline and variant logs, matching screenshots and temporal clips, measurement JSON with hardware/driver/engine/settings/units, exact commit and asset provenance, clean separately reversible patches. No claims of GPU speed based on CPU command time; do not claim new runtime checks before executed.

## Rese 2 interface (owner relay)

Provisional atlas spec in RESEARCH.md: 1 texel/projected canvas unit, 20×20 logical plot projects 34×16.8, 3×3 house 102×50.4 floor, use 128×96 shell region budget. RGBA8 alpha, lossless nearest, ≥2px gutters, explicit pivots, footprint, height and layer/depth metadata. Separate shell/floor/walls/caps/foundation/furniture/contact/shadow/light; preserve 23×26 Frong and 48×64 tree. No final commission yet. Request normal-scale previews and original asset provenance; no simulation code edits.

## Evidence / limitations

327 included Git blobs match supplied manifest; 309 intentionally omitted, full tree not reconstructed. 22 actual screenshots inspected, two concept boards are schematic proposals, not game-ready sprites or engine renders. No Godot/.NET runtime execution, shader compilation, benchmarks or repository modification by Vivi. No automatic handoff to Codex; owner provides this bundle to Sam. Open decision: approve A first, then ray effect strength after matched captures.
