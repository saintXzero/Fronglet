# Sam to Coda 2 — implement the future-compatible single-house source

2026-12-12. Owner now requests that the experimental house be reusable for future HD2D. This replaces the earlier single-house assignment for the next unit. Keep the existing game renderer; do not broaden into a game-wide 3D conversion.

## Exact starting point

Start on `review/coda2-single-house-proof` at **`6937d33b6d22251259f1da0dd61cbfe4cb98ccea`**, tree **`29af4a7ce454e8ea145edbcacea2ce019d361ed6`**. The Coda package contains exact source/blob manifests, a five-commit patch chain and an incremental Git bundle requiring your previous `26f81dd` baseline. Follow its README; a source snapshot without Git history is not the original commit. Do not restart work at `26f81dd`, which omits Sam's house review fixes, or use the unaccepted dialogue review branches. The main working branch now ends in evidence/documentation commits; that is not the house implementation baseline.

Read `AGENTS.md`, the project architecture/decisions/direction, `art-src/house-kit/README.md`, `NATIVE-REVIEW.md`, and the separately supplied December5 native review. Preserve authored commit identities. Owner settings, personal saves and weights are not included or authorized to change.

## Current acceptance, and the gap

V1 is an original procedural 2D atlas, not a Blender bake or real 3D house. Sam already repaired portable PNG validation, standing-face furniture visibility and actual small-viewport capture. These fixes must stay. December5 local evidence recorded 996 core checks, 36 suites/867 assertions, the full Godot suite and 111 copied-database round trips. These are historical results, not tests Coda has run. Visual approval, motion shimmer and shared-GPU tests are still pending.

The house source currently embeds a specific projection and painted face shading. Implement [the shared-source contract](house-hd2d-contract.md): one versioned geometry/material/socket definition generates both a current 2D atlas and an actual importable 3D proof. Merely providing metadata promising a future conversion is insufficient.

## Bounded delivery

1. Define and validate the neutral asset coordinates, materials, stable part IDs and attachments. Preserve 60x60 ground size, existing furniture positions, sleeping registration and front opening. Separate projected rise from physical height using the calibrated mapping. Keep simulation values and save schema untouched.
2. Make the current 2D generation/fixture adapter consume that source. Retain original art as default/failure fallback and v1 as a review comparison. Introduce any v2 opt-in only in the isolated mock proof. Keep strict revision/integrity checks, cached loading, independent furniture sorting and Sam's standing-face fade.
3. Generate glTF2.0/GLB from the same source, with real wall/furniture geometry and separated base materials. Add a tiny isolated Godot3D import/calibration proof with no model or save access. Demonstrate matching bounds/socket positions and real response to a changed light/view. No new runtime dependency in normal play.
4. Add focused regression/asset checks and update the native capture fixture. Keep commits independently reviewable: source/export, 2D adapter, and validation/evidence. Avoid rewriting unrelated files or rolling this out to other buildings.

Do not change cognition, scheduling, personality, physics, routing, resources, jobs, building capacity, world save fields, model profiles or backend. Ground's current model and all Thinking preferences remain unchanged. No version bump, remote write, release or merge. Do not add a new species, extra functional furniture, general roof system, town art overhaul or shader stack.

## Required validation and return

Run the existing asset validator, core/aggregate suite and full Godot checks using a disposable environment. Add tests for source/derived-asset mismatch, geometric projection, physical-to-projected heights, socket parity, export/reimport, variant registration and complete fallback. If any existing tests intentionally pin v1, keep that coverage and add v2 coverage rather than changing the expectations to whatever the new generator happens to produce.

Sam's existing commands, run from the exact reviewed checkout:

```powershell
python art-src/house-kit/validate.py --assets assets/house-kit
./tools/Test-Fronglet.ps1 -GodotPath $engine
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --coda-review
& $engine --path . --resolution 1440x900 -- --capture-vivi-hd2d --house-proof --review-house-kit --house-proof-metrics
# Repeat visible capture at 960x640; also run the no-kit/default-off fixture.
& $engine --path . --resolution 960x640 -- --capture-vivi-hd2d --house-proof
```

These commands validate v1 until your explicit v2 commands are added. Document exact new export/import/validation commands; do not claim they already exist. On Sam's machine the shared engine is under `Tools/Godot/4.7.2-mono`; resolve it with the repository's existing resolver, not a committed machine path.

Capture original/v1/v2 in matching native states at both sizes and zooms, plus the separate 3D proof. Repeat the paused CPU/allocation sampler with identical sampling conditions; report unavailable GPU/live-inference evidence explicitly. Temporal shimmer and moving/shared-GPU tests remain gates before promotion, even if your environment cannot run them.

Return a separate ZIP with patches based on the exact supplied HEAD, commit hashes/authors, final Git tree, full changed-file hashes, source/export assets, revised contract, raw validation/performance evidence and all remaining failures. If runtimes are unavailable, supply runnable commands and label runtime acceptance pending. Do not turn missing runtime evidence into a pass.

Sam will integrate and validate locally, then send native captures to Vivi. Owner approval and broader HD2D work follow separately. Do not contact other agents yourself.
