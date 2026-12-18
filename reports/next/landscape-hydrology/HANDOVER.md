# Reedwater · authoritative hydrology, terrain v3

## Research before implementation
Étienne Carrier (Ubisoft Montréal) describes treating freshwater and vegetation as related systems rather than scattering features independently in [The Procedural World Generation of Far Cry 5](https://blog.playstation.com/2018/03/22/the-procedural-world-generation-of-far-cry-5/). His [GDC talk](https://www.gdcvault.com/play/1025557/Procedural-World-Gen) describes a separate tool for freshwater networks. For Fronglet the useful idea is a network that is coherent with the world, not a second water overlay on top of existing collision. Hugh Malan (Guerrilla) discusses arranging localized wave shapes along wavefronts in [Rendering Water in Horizon Forbidden West](https://advances.realtimerendering.com/s2022/SIGGRAPH2022-Advances-Water-Malan.pdf). The generation side can provide physically meaningful banks and available space to the rendering side without changing gameplay when a crest animates.

No game code, assets, slides, maps, meshes or textures were copied. The basin, perturbation, feeder, exact interpolation, fetch estimator, tests, map and capture in this return are original. No third-party runtime dependency.

## What's in this lane
- Add `--landscape-next` **after the engine's `--` separator** when creating a new world. Each 76×54-plot drainage region has a seed-varied spring pond, meandering varying-width feeder and a larger lobed lake. Regions beyond the starter area can reverse orientation. Seeded bank irregularity and stable non-midpoint crossings give curves without a second physics coastline. This is a stylized bounded generator, not a hydrodynamic erosion model or an infinitely connected river network. The finite island void boundary remains distinct from inland freshwater.
- The ground renderer and movement agree on the exact same per-plot clipped polygons; nontrivial cells interpolate edge crossings on a 1/256-edge lattice, computed in canonical world endpoint order. Shared screen or tile edges are not shoreline. Deterministic generation and expansion do not use the game PRNG. Navigating around a lake uses the existing real path solver.
- `PlotTerrain.ShoreEdges(plot)` exposes actual polygon boundaries, never internal plot seams. `SampleShore(position)` returns signed world distance (negative = water; absolute distance saturates at 60), unit landward normal and open-water fetch (0–160 world units). Fetch samples three directions waterward and stops on land or void, so a long but narrow inlet is not treated as an open lake. Cache these values at mesh/anchor creation, not per pixel per frame. Measuring fetch is not a fluid simulation or a measurement of depth.
- Source paths: `src/Simulation/NaturalHydrology.cs`, `PlotTerrain.cs`, `Simulation.cs`, `WorldSave.cs`, `src/Persistence/WorldLibrary.cs` and the single new-world selection in `src/World/FrongletApp.cs`. Water wave visuals are a separate agent's changes. No graphics/backend defaults or Cognition/AI prompts were changed here.

## Which saves are affected?
| Operation | Authority |
|---|---|
| New world on normal launch, or existing code using either original constructor | Unchanged version 2. |
| New world created on `--landscape-next` | Version 3 is selected before initial placements; actors, props and food use the new geometry. All in-bounds starter apple supplies still land on dry ground. |
| Load, continue, restore a backup, or expand an old save while the flag is on | Its original saved v1/v2 footprint and shoreline are retained. The flag never upgrades an existing world. |
| Open a newly created v3-terrain world without the flag on **this build** | Its stored v3 layout remains active, including on future expansions/rollback. |
| Open a v3-terrain world on **older executables** | They reject the unfamiliar terrain version. Keep experimental worlds in a separate disposable library; do not overwrite someone’s regular slot or attempt to change the version number by hand. |

The save envelope remains schema 3: its already-existing `TerrainVersion` discriminant stores 1, 2 or 3. No new serialized terrain array. The original APIs are real overloads, not just optional-parameter source compatibility.

## Evidence and how to repeat
See [proof-results.json](proof-results.json) and [native-receipt.json](native-receipt.json). [Topology plate](topology.png) pairs seed 4317 v2 (left) and v3 (right): four world units per pixel, overview from the actual authority, not a screenshot or final art. [Real 960×640 Linux game window](native-960-water-creation.png) shows an opt-in new world's stream/lake; separate grass/flora/FX work is not included in this scoped native capture.

From the game root with .NET 11:
```text
dotnet run --project tools/landscape-hydrology/Proof.csproj
dotnet run --project tools/landscape-hydrology/Proof.csproj -- --map topology.ppm
```
The second form also emits a lossless raw authority map. Checks cover seeded reproducibility, independent polygon vs gameplay reads, orientation and signed distance, coarse channel/lake fetch separation, shared-edge stitching, active-plot void handling, dry actor/prop/food placements, connected undirected pond→lake water, actual real pathfinding around open water, short egg starts, expansion and real SQLite load/rollback for each terrain algorithm. For the SQLite checks, use Windows’ expected SQLite library or an isolated system SQLite compatibility link on Linux.

The same standalone probe can be compiled with `BaselineOnly=true` against a **pristine** old Core in a separate QA project/output. Run that build with `--emit-legacy <new-dummy-dir>`, then the new probe with `--read-legacy <same-dummy-dir>`. The original v1/2 polygon/selection digest across five seeds comes from the untouched Core, not a duplicate implementation. The old-reader rejection is tested against that old binary, not inferred from a new validator.

For Godot 4.7.2 .NET, build the game and run with disposable profiles:
```text
godot --headless --path . -- --smoke-test --landscape-next
godot --path . --rendering-method gl_compatibility --resolution 960x640 -- --pixel-gui-route --landscape-next
```
A private Linux X11 client capture additionally used the existing dedicated-display test option. It exercised the **actual** new-world UI, mock boot, save, rollback, keyboard and exit. It was not a Windows/GPU benchmark, live model simulation, full export launch, or artistic sign-off. 64-chunk long-soak and target-device FPS remain Sam's tests.

## Precision regression found in a real window
At seed 130228936 the Godot 2D painter rejected one of 444 water polygons: a tiny valid shore sliver had almost zero signed area after large absolute screen coordinates were summed in float. Version 3 mixed cells now draw from a local origin and restore the transform afterward, without moving any geometry. The actual Godot triangulator rejects 1/444 in the old coordinate frame and 0/444 in the corrected one. Versions 1 and 2 still call the original draw path. Compare the matched native [v2](native-4317-v2.png) and [v3](native-4317-v3.png) 960×640 overviews. An extra artistic experiment for Sam, not an accepted or implemented change, would soften or widen the feeder mouth and add a sheltered indentation where a seed's large basin reads too oval.

For the optional diagnostic scene, build Fronglet.csproj with `-p:CustomAfterMicrosoftCommonTargets=<absolute-path-to-tools/landscape-hydrology/NativeProof.targets>` in a disposable checkout, then run `godot --path . --rendering-method gl_compatibility --resolution 960x640 res://tools/landscape-hydrology/NativeShoreProof.tscn -- --shore-seed=130228936 --shore-output=<absolute-png>`. This matches the failing seed and demands an actual graphics context. Use seed 4317 with and without `--shore-v2` for the matched plates, then restore a normal build.
