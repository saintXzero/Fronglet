# Full-occupant cutaway C — isolated native comparison

**Later same-day final verdict: REJECT C.** Full-body visibility fixes the detached head but misrepresents behind-bed/chest floor contact. The trial is stopped without a new variant or promotion. [Final verdict and reinforced owner HD2D direction](2026-12-13-occupant-cutaway-verdict.md). Results below remain historical validation, not visual acceptance.

2026-12-13. The owner reopened the stopped A/B review with “okay then continue” and added possible future pixelated 3D Frongs. C is a bounded new rendering experiment. Source `b8df20e` on `review/vivi-occupant-cutaway`; original A/B branch remains at `ded8d29`. No merge, normal-play activation, version bump, sprite/material/asset revision, simulation/save/backend change or runtime 3D migration.

## Result and remaining judgment

C uses the final opaque standing sprite silhouette, including torso/feet, in the existing union/complement clipping helper. Furniture stays opaque elsewhere. No actor is redrawn above furniture or moved to satisfy presentation. Sleeping actors retain the original presentation. A remains the 45% whole-piece control and B the visually rejected head-only control.

Sam inspected native normal/close bed, union and walking samples: the full body is visible where B isolated the head. This is a candidate for Vivi, not final visual approval. Full-body visibility intentionally reveals parts that would be physically occluded; Vivi must judge furniture readability, coherent floor contact, sticker-like appearance and transitions.

The `bed-behind-normal-unselected` pose has no head overlap but does have body overlap, so C differs from A/B. An initial private metadata check incorrectly classified it as unchanged; that assumption was corrected without changing renderer/native images. Both resolutions retain it for review. Sleeping, empty-bed, chest-front and occupied-hall controls compare identically; six invalid/missing C asset fallbacks equal original pixels, and disabling C restores A.

## Future HD2D

[The rendering contract](agent-briefs/2026-12-13/occupant-hd2d-contract.md) preserves simulation/input independently of representation. Current projected bottom-center registration, ground basis, animation/room/pickup offsets and camera/display transform are recorded. The fixed 23×26 rows are today's sprite adapter. Future pixelated 3D models must supply their own pose-aligned coverage/depth and use shared house sockets/camera calibration; do not stretch the sprite mask over a mesh or store it in saves. No mesh/rig/3D actor renderer is implemented here.

## Fresh validation

- Full `tools/Test-Fronglet.ps1`: 998 core checks, zero build warnings/errors, actual mock scene, lazy hub, close/save, input/render/audio and P6 pause/settings/rollback/exit checks passed.
- Aggregate review: 36 suites / 867 assertions, zero failing suites. Standalone numerical helper: 95 cases, 1,345,837 oracle cells, 499,758 slices, reversed-order agreement, invalid/reuse checks and zero bytes over 4,096 measured cycles after 512 warmup cycles.
- Two successful native runs: 1,281 PNGs at 960×640 and 1,441 at 1440×900. All 2,722 reload to exact recorded decoded-pixel hashes. Native fixtures verify all 224 source variants unchanged and full mask rows equal final sprite alpha.
- 802 matching A/B/C triplets retain state, pose, camera, time and picking. 24 real forward/reverse motion groups move and cross their target furniture eligibility boundary using normal fixed-step physics and interpolation. 80,752 interior covered-occupant color probes pass the existing tint/tolerance/overlay exclusions; not every edge or pose is thereby proven.
- All 249 recorded owner files are unchanged. No new copied-save audit is claimed in this rendering-only iteration; actual regression save/rollback tests pass.

## Measurements and unresolved allocations

Fresh paused 1440×900 six-actor recording only: 300 warmup / 1,200 recorded frames per arm, three alternating repetitions, A/B/C, two cameras (21,600 recorded + 5,400 warmup frames). All warmed cutaway allocation samples are zero; total managed entity-draw median is 15,232 bytes in every arm. Resident raw mask/RGBA cache is 582,400 bytes plus object/workspace overhead, shared across arms; this is CPU storage, not VRAM.

| Camera | A / B / C CPU canvas median ms | A / B / C median p95 ms | B / C slice count |
| --- | --- | --- | --- |
| House normal | 1.4771 / 1.4863 / 1.4841 | 1.5818 / 1.5765 / 1.5906 | 21 / 32 |
| Settlement normal | 1.4595 / 1.4675 / 1.4714 | 1.5538 / 1.5800 / 1.5752 | 2 / 5 |

C's wider view has a body-only overlap even where B has none; do not label it an identical active-overlap workload. These small differences do not demonstrate an FPS gain. Existing desktop work was not globally suspended; the short standalone helper run overlapped part of the paused measurement window. Raw trials are supplied, not a clean-room benchmark. No fresh 960 warmed timings, GPU/whole-frame results or moving-population inference benchmark is claimed.

**A fresh untimed B frame records 6,752 bytes:** `native/1440x900/walk-sun-chest-forward-07-2-cutaway-b.png`, collection 0, sweep/submission 6,752. C's captured counters in these runs are zero. The new split narrows this recurrence but does not attribute its cause. The earlier 6,928-byte B outlier remains unresolved. Both are retained in the receipt; all anomalous fresh frames and matched controls are explicitly included in the relay. Do not approve performance from warmed zeros alone.

## Relay and reproduction

The Vivi package includes selected original native A/B/C frames, full capture manifests, explicit inclusion/omission index, a native-size HTML viewer, current source/HD2D contract, patch, raw timing tables and test/pixel receipts. Primary Ground bed normal/close sequences are contiguous; other packet sequences are explicitly sampled. Playback speed is for inspection, not FPS. Vivi should return a narrow visual verdict before any further variant or promotion.

From the isolated checkout, with isolated APPDATA/LOCALAPPDATA:

```powershell
./tools/Test-Fronglet.ps1 -GodotPath $engine
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --coda-review
dotnet run --project tests/HouseHeadClipGeometry/HouseHeadClipGeometry.Tests.csproj -c Release
& $engine --path . --resolution 960x640 -- --capture-vivi-hd2d --house-proof --review-house-hd2d --review-house-cutaway --review-house-occupant --house-proof-unselected
& $engine --path . --resolution 1440x900 -- --capture-vivi-hd2d --house-proof --review-house-hd2d --review-house-cutaway --review-house-occupant --house-proof-unselected --house-proof-pan --house-proof-metrics
```

[Numeric receipt](measurements/2026-12-13-occupant-cutaway.json). Wider moving-40/repeated-house, shared-inference/GPU and owner gates remain open. Rese2 gameplay recommendations remain separate.
