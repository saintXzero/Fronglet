# Sam → Coda 2: one reversible house presentation proof

2026-12-05. Separate proposed implementation unit for the owner's relay. This is visual work on canonical gameplay, not permission to promote the rejected dialogue candidates or expand the entire town roadmap. No agent has been contacted automatically.

## Exact source

Use the supplied canonical baseline `26f81ddcbc9f809ef4172c730403d25d85885be4`, tree `bfc18e70dfa18830424d802f7b61ea13820cc61c`, with its complete source/blob manifest. Later canonical changes are research/status documents only. Do not start from `075064f` or any `review/coda2-*` cognition candidate. Preserve author attribution and return independently reviewable Git patches; no remote writes or version bump.

Read Vivi's HANDOVER/RESEARCH and Rese 2's compact house specification, plus actual baseline house captures at both sizes. Concept boards are schematic proposals, not production atlases. Reconcile proposals against `PixelWorld`, `RoomPresentation`, `WorldAtmosphere`, `Hd2dReviewCapture` and current tests. Do not copy a painted actor's location into simulation state.

## Bounded work

1. Establish an exact house layer/anchor contract and a small original art proof. Keep the existing `.85/.42` projection, 60×60 world footprint, bed/chest indices, anchors and heights, unchanged 23×26 Frongs, navigation, picking and sleeping state. Source-texel density, world plots and display pixels are distinct grids. Calibrate projected corners/heights before accepting any proposed atlas pivot or offline camera parameters. Vivi's 128×96 shell budget can occupy part of a 128×128 cell; derive actual bounds and gutters rather than stretching an arbitrary concept into place.
2. Prefer editable offline modular geometry/pixel baking only if it can be validated. No runtime Blender/3D dependency, shipped Blender binaries, paid service or mandatory new dependency. A deterministic procedural 2D fallback using the same metadata contract is acceptable. Keep original provenance and generation inputs. If a tool is unavailable, state that exports/render reproducibility are unverified; do not provide a fake baked result.
3. Add a default-off, fixture-only house review switch and cached asset/presentation loader with a complete original-art fallback for missing/invalid assets. Change the house only: thicker wall ends/caps, inset window, quiet timber/plaster/stone separation, floorboard joins and recognizable bed/chest. Preserve shell → depth-sorted actors/furniture → front trim. A separately justified presentation-only sorting correction is permitted if tests demonstrate it; never move actors or blanket-draw all actors above furniture.
4. Keep workshop, restaurant, town hall, terrain, global light/rays, camera behavior, prompts, model profiles/backend/Thinking, resources/jobs, gameplay and saves unchanged. Shadows/shaders/meadow are later independent experiments. No general renderer migration or all-building replacement.

## Acceptance and return

Deliver asset/source generation and cached runtime presentation as separate reviewable commits, plus focused validation where needed. Keep both review-off and invalid-asset fallback identical to original rendering. No per-frame asset loading, packing or static-geometry allocation. Test dimensions, alpha, palette, gutters, pivots, bounds and deterministic decoded pixels/metadata across clean builds; preserve region/layer versions.

Use native matched captures at 1440×900/960×640, seed4317, normal1.45/close4.0, with fixed camera/time and asset hashes. Include standing/selected/picked-up/asleep house actors, doorway, bed/chest occlusion, all eight directions, day/night, pan/expansion and unchanged three-sleeper hall. Existing core/full Godot/save/rollback/input checks must pass. Report unavailable GPU/native tests as pending. Proposed performance budgets in research are targets requiring baseline measurement, not delivered improvements or permission to waive regressions.

Return exact base/final manifests, clean replay proof, authored tests, command lines, asset provenance, actual results and remaining failures. Sam will execute unavailable Godot/Blender/model/hardware checks locally. Stop after the single-house proof and native-review evidence; final visual approval precedes generalization. Do not merge the visual proof automatically into canonical gameplay.
