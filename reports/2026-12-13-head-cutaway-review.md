# V2 head cutaway A/B — isolated review

**Later same-day verdict: REVISE.** Vivi does not grant visual acceptance; the A/B trial is stopped with no variant C or promotion. Architecture/material approval remains scoped. See [the final verdict](2026-12-13-head-cutaway-verdict.md). The implementation and tests below remain historical evidence.

2026-12-13. Experiment only, disabled by default. No merge, version bump, material/asset revision, simulation rule, model/backend change or runtime3D migration. Source is on `review/vivi-head-cutaway` in the existing house-proof checkout. Final visual acceptance belongs to Vivi and the owner.

## Scope and implementation

A is the unchanged V2 five-point whole-piece45% fade. B uses the same awake/alive/in-house/raw-depth eligibility, replacing coarse coverage with the actual opaque head silhouette. Furniture is opaque outside the head union and absent inside it; original texture alpha, day tint, sorting and picking remain. Sleeping actors do not contribute cuts. No actor is redrawn above furniture.

Powa's three additions match the supplied return files before Git text normalization. Its standalone .NET11 Release tests ran locally:95 oracle cases,1345837 cells,499758 slices, reversed-order agreement, invalid/reuse checks and zero bytes over4096 measured40-head/empty/rejected cycles after warmup. No claim is made that Sam repeated Powa's .NET8 run.

Sam integrates the helper without new shaders or mask textures. Exact sprite frame/bounds are resolved once before depth drawing, including held actors sorted last. A transient CPU mask is collected from the existing semantic head painting, excluding later arms/food overwrites, body and selection outlines, then mirrored with the original sprite.224 variants are compared against the normal factory's pixels at fixture setup. Source sprites and permanent asset channels are unchanged.

The helper streams a reusable union/complement sweep at floating-point head-texel boundaries. Surviving atlas regions retain their1:1 mapping; per-region UV clamping is disabled for narrow slices. The [Godot draw-region API](https://docs.godotengine.org/en/4.5/classes/class_canvasitem.html#class-canvasitem-method-draw-texture-rect-region) exposes this setting; actual integration was compiled/run against the installed4.7.2 engine. No per-frame mask texture generation, readback or I/O is added. Generic sort helpers warm at setup. The native B draw counter requires zero managed allocations after warmup.

The explicit activation is `--capture-vivi-hd2d --house-proof --review-house-hd2d --review-house-cutaway`. Normal play and the existing V2-only fixture do not construct the head cache/workspace. Raw cached RGBA/row data is559104 bytes, plus bounded workspace/dictionary/object overhead; this is managed CPU storage, not VRAM. All comparison assets remain resident in timed A/B arms.

## Physical movement and capture validation

The fixture starts a guarded route in the disposable mock world, then calls the normal `.05`-second simulation step. Two render interpolation samples are captured per physical tick. It preserves the normal turn-before-motion pause, acceleration, route handling, arrival threshold and reverse movement. It does not teleport the actor between recorded movement samples. Initial placement and scenario changes remain explicit fixture staging.

Sequences cover Ground and Sun, bed and chest, both travel directions, normal zoom1.45, a close Ground-bed sequence at4.0, selected Sun/unselected Ground and night Sun motion. Metadata records physical/previous/rendered positions, velocity, walk/frame/facing, exact head rows/bounds, mask draw counters, camera/time/selection, snapshot and picking. Every A/B pair must preserve physical state, visual pose and picking. Each walk must actually move and cross the corresponding furniture-depth boundary in both directions. Separate frozen pan sequences remain labeled as such.

The interior face-color diagnostic compares captured B pixels to unchanged source RGBA under the same tint with a2-byte/channel tolerance. It excludes near-texel boundaries and existing overlays: building selection, other actors/shadows, front trim, overhead markers and tools. These exclusions change tests only, not rendering. Counts are in the numeric receipt; they do not prove every edge or pose visually acceptable.

Static cases cover normal/close selected/unselected bed/chest/doorway, both species' eight directions, multi-head union, pickup, sleep, day/night overlap, pan, expansion and unchanged full hall. Six B invalid/missing/source/export/revision fallbacks must equal original pixels. A restored after B must equal its original control. The default/V2-only paths are also exercised.

## Tests and measurements

Final source `ded8d29`. **998 core checks**, clean final build, **36 suites/867 aggregate assertions**, **111 preserved copied database round-trips**, and **249 recorded owner files unchanged**. All **2,151 native PNGs** reload with their manifest pixel hashes. The relay includes **1,704 A/B/control PNGs**; untouched manifests enumerate omitted original/V1 duplicates. **24 motion groups** cross their furniture-depth boundary, with matching A/B pose/state/picking. **56,192 interior covered-head color comparisons** pass the stated tolerance/exclusions. The numerical helper's separate oracle/allocation tests also pass.

| Viewport / camera | A / B CPU median ms | A / B managed draw bytes | Warmed cutaway bytes |
| --- | --- | --- |
| 960x640 / house-normal | 1.5173 / 1.5292 | 15,224 / 15,224 | 0 / 0 |
| 960x640 / settlement-normal | 1.5315 / 1.5244 | 15,224 / 15,224 | 0 / 0 |
| 1440x900 / house-normal | 1.5037 / 1.5149 | 15,224 / 15,224 | 0 / 0 |
| 1440x900 / settlement-normal | 1.4874 / 1.4930 | 15,224 / 15,224 | 0 / 0 |

House-normal exercises an active head cut (21 B slices here); the wider settlement view uses two opaque furniture submissions with no active overlap. These are not multi-head/population stress measurements.

Receipt: [measurements and provenance](measurements/2026-12-13-head-cutaway.json). Timings are paused six-actor canvas-command recording and managed allocation, not full-frame FPS/GPU time.300 warmup /1200 recorded frames per arm, three alternating repetitions, two cameras/two resolutions:28800 recorded +7200 warmup. Figures are medians of three per-trial summaries. Raw CSV/JSON accompany the relay. Moving capture includes disk/readback overhead and is not an ecosystem performance test.

## Preliminary failures and provenance

Early harness runs caught three diagnostic mistakes: demanding motion during the game's intentional facing pause; mapping logical canvas coordinates directly to the smaller image; and comparing picking before a newly sleeping actor's first updated draw. These were fixed in the fixture, preserving the game's behavior. Pixel checks also initially mistook existing selected-floor lines, raised sleeping shadows and overhead paper markers for sprite colors; their actual regions are now excluded rather than removing those effects.

One later960 run completed both A/B timing blocks, then stopped at an overhead-marker diagnostic. Its native capture set is rejected. Its completed timing blocks remain valid and are retained explicitly with source `9b74a98`; source `ded8d29` changes only that diagnostic exclusion, with the renderer/assets/sampler unchanged. Fresh corrected960 captures and the1440 run use the final source. Do not equate their synthetic IDs or state hashes across runs. No failed capture run is relabeled as passing.

**Open allocation caveat:** one untimed1440 motion frame (`walk-ground-bed-forward-04-1-cutaway-b.png`) recorded6928 bytes in the inclusive draw counter. Its origin is not attributed. All28800 warmed samples are zero, as is the standalone helper probe, but this outlier prevents an unconditional all-motion/no-allocation claim. It is included in the receipt and relay rather than discarded; investigate before performance promotion. The raw rejected log is supplied with this explanation.

## Remaining gates and relay

Representative inspection shows a correctly colored standing head with the surrounding bed opaque. This is not a final visual verdict. Vivi must judge sticker/disembodied appearance, hole shape, edge continuity and motion/fade transitions at actual960 first, including existing UI overlays visible equally in A/B. No third variant or material redesign is included.

Moving40-actor/repeated-house performance, GPU frame time where measurable, shared GPU inference/TTFT/VRAM and owner sign-off remain open before promotion. No claims are made about these. The code is a single reversible review commit with Powa attribution; disabling B restores A in the same live fixture. No world-save field was introduced, so no migration is needed for rollback.

## Reproduce

```powershell
dotnet run --project tests/HouseHeadClipGeometry/HouseHeadClipGeometry.Tests.csproj -c Release
./tools/Test-Fronglet.ps1 -GodotPath $engine
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --coda-review
# Repeat at both actual resolutions; use isolated app-data and copied saves.
& $engine --path . --resolution 960x640 -- --capture-vivi-hd2d --house-proof --review-house-hd2d --review-house-cutaway --house-proof-pan --house-proof-unselected --house-proof-metrics
# Existing V2 control / no cutaway cache:
& $engine --path . --resolution 960x640 -- --capture-vivi-hd2d --house-proof --review-house-hd2d
```

Require `FRONGLET_HOUSE_PROOF_OK` and empty failure lists. The standalone helper is separately tested; its generated bin/obj files are excluded from the ordinary test project's compile glob. No other external agent was invoked during integration; Rese2's gameplay proposals remain separate.
