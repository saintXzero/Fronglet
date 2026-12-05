# Single-house proof: native review for Vivi

2026-12-05. **Review branch only; not merged or released.** Canonical gameplay, model/backend settings and v0.03.5 remain unchanged. The house atlas is available only in the explicit mock capture fixture; there is no production settings toggle. Owner/Vivi visual approval is pending.

## Replay and asset contract

Coda 2's two patches were replayed on canonical `26f81ddcbc9f809ef4172c730403d25d85885be4` in `review/coda2-single-house-proof`. Asset-only tree matches `f3e81e8afb450a6f9cec6f86059cfdb023202d13`; full original implementation matches `d6b38eb27c5b76cb8756b7adfc50bec8c2891d37`. This verifies the actual full repository, including images omitted from the source pack. The delivered author identity is preserved as supplied. Local Coda replay commits: `a9c7f9d`, `15195c6`.

The original procedural 2D route was used; no Blender bake or runtime 3D is claimed. The atlas is **512×256 RGBA8: eight 128×128 cells, five used, three empty, 524,288 decoded bytes (0.5 MiB)**. The shell's cropped 104×78 source region fits the proposed 128×96 budget. Source texels, projected units and 20-unit simulation plots remain separate. Existing footprint, bed/chest extents, anchors and sleeping assignment are preserved. Cropped signed pivots are checked against the shared `(64,48)` cell registration; transparent borders and two extruded gutter texels lie within their cells. Empty/assigned bed geometry and registration match. No baked cast shadows, extra functional furniture, new roof, navigation or collision changes.

## Findings and Sam's separate review fixes

1. **Cross-host PNG encoding:** Windows zlib-ng produced byte-identical decoded pixels and identical portable metadata, but different compressed PNG bytes/hash from the supplied atlas. The original validator incorrectly failed this case. It now verifies each PNG against its own metadata, compares all decoded pixels/portable metadata against the shipped proof, and requires exact compressed/metadata bytes between two clean builds on the same host. The mismatch with shipped compressed bytes is reported explicitly. Shipped assets and runtime hash pins are unchanged. Fix commit `91b02c2`.
2. **Standing face obstruction:** the unmodified Coda native captures reproduced the existing bed obstruction, including selected standing actors. Sleeping actors were already readable. The reviewed-house bed/chest layer now fades to 45% only when its opaque pixels cover sampled standing-face points and it sorts in front of that actor. Only the affected furniture layer fades; sleeping furniture stays opaque, and no actor moves or changes draw order, anchors, hit regions, species art or physical state. The candidate fixture checks standing-bed fade and opaque sleeping-bed presentation. Native captures are the visual evidence; readability/strength still need Vivi's judgment.
3. **Measurement:** Sam added an explicit `--house-proof-metrics` fixture flag. It samples paused, frozen-pose off/on renderer trials without touching normal gameplay. Source-level visibility and measurement changes are in separate-from-Coda commit `a51f131`.
4. **Capture dimensions:** the engine's aspect-keep mode initially returned a 960×600 viewport texture inside the requested 960×640 window. Those cropped runs are excluded from final review/timing evidence. The proof branch now requests a full expanded viewport and asserts its image dimensions before saving. Both variants use that same fixture-only layout; the width/pixel scale and world projection remain intact, with additional vertical view at the smaller aspect ratio. Normal gameplay's window/aspect settings are unchanged. The final package distinguishes the full viewport from the earlier discarded crop.

The cached atlas retains its decoded alpha pixels on the CPU for face-mask checks, adding 0.5 MiB of managed pixel storage while the experimental kit is loaded. It performs no per-frame asset I/O, image decoding or texture packing. This storage is not GPU VRAM. Normal/default-off play does not load it.

## Local checks and native evidence

- Asset validation: two clean local builds pass decoded pixels, metadata, palette, binary alpha, dimensions, bounds, pivots, gutters and unused-cell checks. Local compressed files agree with each other; the shipped file's different encoding remains explicitly recorded.
- **996 core checks; 36 aggregate suites / 867 assertions, zero failing suites.** The seven new house-staging assertions run in the ordinary core suite. No rejected cognition candidate was used.
- Godot build: zero warnings/errors. Full `tools/Test-Fronglet.ps1` passed the actual mock scene, lazy hub, close/save, input/render/audio/creation/pause/rollback/exit checks. Expected deliberate failed-save warnings remain part of the test suite.
- **111 previously copied owner databases** load and round-trip without failures; no owner database was opened for writing.

All four final native runs pass: **170 review frames** (58 requested + 27 default-off at each resolution), no manifest failures. Actual image dimensions match 1440×900/960×640. All complete fallback/reversal and unchanged-hall pixel checks pass. All **238 recorded owner files** remain byte-identical. No real model requests were made by the mock fixture. Review head `6937d33b6d22251259f1da0dd61cbfe4cb98ccea`; 1440 evidence uses the identical renderer before the viewport-only guard refinement, 960 is recaptured with it.

Final requested runs compare original/candidate within the same paused world, camera, pose and simulation time. Manifests record actual image sizes, camera, zoom, state hash and asset hash. Cases include normal 1.45 / close 4.0, empty/assigned bed, standing/selected/picked-up/asleep, behind/front bed/chest, threshold, both species' eight directions, night, pan, expansion and the unchanged funded three-sleeper hall. Missing/corrupt/invalid-metadata/reversal comparisons must match the original exactly. Requested candidate images must differ where house art is visible; the hall must not differ. Separate unrequested runs exercise the no-atlas-load path. Cross-run/cross-resolution random GUID worlds are not claimed to be pixel-matched.

Representative native frames were inspected for standard standing obstruction before/after, normal/close house appearance, selected and sleeping actors, and the unchanged hall. This does not claim individual manual inspection of every frame. Full evidence is packaged for Vivi, with original/candidate names and manifests, rather than repainted comparison images. Schematic research concepts are not native evidence.

## Renderer measurements and limits

| Viewport / camera | Original CPU median ms | House CPU median ms | Original / house p95 ms | Original / house draw bytes |
|---|---:|---:|---:|---:|
| 1440x900 / house-normal | 1.5126 | 1.4634 | 1.6295 / 1.5816 | 16,496 / 15,232 |
| 1440x900 / settlement-normal | 1.5057 | 1.4545 | 1.6332 / 1.5682 | 16,496 / 15,232 |
| 960x640 / house-normal | 1.5097 | 1.4603 | 1.6184 / 1.5886 | 16,488 / 15,224 |
| 960x640 / settlement-normal | 1.5075 | 1.4561 | 1.6246 / 1.5759 | 16,488 / 15,224 |

Values are medians of three per-trial summaries, not pooled independent replications. CPU recording and managed allocation do not regress in these local samples. **28,800 recorded frames + 7,200 warmup frames**, four scene/viewport cells and two variants; earlier cropped 960 samples are excluded. This is not an FPS or shared-inference performance claim. [Full local receipt](measurements/2026-12-05-single-house.json).

The sampler uses 300 warmup / 1,200 recorded frames for each off/on trial, three repeats with alternating arm order, at the same frozen house and settlement cameras in both resolutions. CSV data and per-trial distributions accompany the summary. It forces entity redraw while simulation/poses are paused. CPU figures are canvas-command recording; frame intervals include scheduling/render waits and are not GPU timestamps. VSync-disabled/unlimited settings were requested only inside the fixture, then restored; observed intervals may remain display/compositor constrained.

The atlas stays loaded in **both** timed arms. Engine texture counters therefore cannot establish an off/on VRAM saving or the kit's unloaded-to-loaded delta. Process memory is not isolated asset memory. GPU frame time, model-only/concurrent inference throughput/TTFT and sustained moving-world/40-actor performance were not measured. No FPS, live-inference safety, shader performance or motion-shimmer improvement is claimed. The fuller shared-GPU protocol remains pending before any promotion/generalization.

## Commands

```powershell
python art-src/house-kit/validate.py --assets assets/house-kit
./tools/Test-Fronglet.ps1
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --coda-review
# Repeat at 960x640; visible engine, isolated mock fixture:
& $engine --path . --resolution 1440x900 -- --capture-vivi-hd2d --house-proof --review-house-kit --house-proof-metrics
# Default-off/no atlas load; repeat at 960x640:
& $engine --path . --resolution 1440x900 -- --capture-vivi-hd2d --house-proof
```

Do not regenerate the pinned files over `assets/house-kit` without an explicit reviewed revision; use ignored work outputs for generation experiments. Revert presentation before asset commits if removing the proof. Neither an isolated native pass nor this report is owner approval.

## Request to Vivi

Judge normal zoom at 960×640 first: material/silhouette clarity, window/foundation, recognizable bed/chest, standing and sleeping faces, selection and the 45% furniture fade. Review close-ups for noise, alignment, alpha edges and gutters; compare day/night and unaffected buildings/hall. Identify exact frames and the smallest needed changes. Return approve-for-owner-review, revise, or reject; do not broaden to other buildings, meadow, rays, shaders, gameplay or cognition. Temporal shimmer and shared-GPU performance remain explicit open gates. The owner will relay this package; no agent was contacted automatically.
