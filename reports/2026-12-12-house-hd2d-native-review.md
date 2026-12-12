# Shared-source house V2 — isolated native review

2026-12-12. **Review branch only: no merge, release, version bump or normal-world activation.** The current renderer remains2D. This unit demonstrates a reusable house definition and an actual3D export, not a game-wide HD2D conversion. Vivi's final visual verdict remains pending.

## Incoming returns and exact replay

Read Vivi's `HANDOVER.md` first. Her V1 verdict is narrowly **revise**: architectural/material direction can continue, but the normal-zoom standing face still looks washed through the faded bed. Sleeping-bed and supplied night poses passed; the supplied hall pairs were unchanged. This is not V2 approval.

Coda2's38 return-manifest entries match SHA256/length. The three patches replay from reviewed house `6937d33b6d22251259f1da0dd61cbfe4cb98ccea` to exact full trees:

| Local authored replay | Full Git tree |
| --- | --- |
| `6aa3d68` shared source/export | `734cb9cb9320f610a11076fa7e0c7665021eaf53` |
| `6913597` fixture/presentation | `167b06201e9c70856248f8e98266378996d6f02d` |
| `83bdd6c` validation/3D proof | `f349dc2007ef13cadd94dc69b32bb9d1533d0a92` |

All22 delivered changed files match their Git blobs. Author identity is preserved. Coda's source-only commit IDs were not represented as historical parent objects. The work continues on `review/coda2-house-hd2d` in the existing house-proof checkout; canonical gameplay, owner settings and private saves are not replaced.

The initial Windows patch checkout converted some pinned text to CRLF despite the new LF attributes. Refreshing those files from their verified Git blobs and refreshing the index restored the declared LF representation; no content/hash validation was weakened. Initial shippedV1/V2 validation explicitly reports the cross-host PNG compression difference while accepting identical decoded pixels and portable metadata. Shipped V1 pins are unchanged.

## What is now implemented experimentally

One schema2 source defines physical X/Z ground, Y up, stable parts/roles, materials and sockets. It generates both the separately sorted2D layers and real empty/assigned GLBs. The512x256 atlas uses five128x128 cells, with three unused; decoded RGBA storage is524288 bytes per kit. Each GLB contains92 independent cuboid mesh parts /1104 triangles. This is a correctness proof, not optimized production batching.

The existing60x60 ground size, wall thickness, projected heights, front opening, bed/chest bounds, sleeping socket and piece indices remain. Physical export uses0.01m/world-unit only at its boundary. The GLB has an actual opaque-pane recess and neutral base materials;2D face shading is separate. No extra functional furniture, actor pixels, baked surrounding cast shadow, collision rule, navigation rule or save field is introduced. Source/atlas/GLB mismatches reject the complete kit; original code art stays the default/failure fallback. Normal play does not instantiate meshes or require Blender.

## Sam's separate follow-up

`300c64a` changes materials only: bed-specific darker timber, quieter linen and deeper teal/empty-bed colours. Geometry, sockets,45% standing-face furniture fade, opaque sleeping bed, species art, draw order and picking remain. All derived assets and strict pins were regenerated together. The original CodaV2 remains in its authored commit for comparison. This refinement is **not a claim that ghosting is solved**; initial inspection still shows some blending and final normal-zoom judgment belongs to Vivi.

`511450a` adds opt-in selected/unselected bed/chest/doorway comparisons and explicit selection metadata;30 pose/arm combinations preserve physical state, camera and time while toggling selection. `092baca` adds fixture-only `--house-proof-pan`:32 sequential native camera steps per original/V1/V2 arm, identical frozen state and path, with camera/pixel/state records. This does not change ordinary camera movement. Playback intervals in the review viewer are chosen for inspection and must not be interpreted as measured FPS.

## Native and regression evidence

The full Godot regression script passed after Coda replay:996 core checks, clean build, actual mock scene/hub/native-close/input/render/audio/menu/save/rollback/exit checks. The aggregate runner passed36 suites /867 assertions. The follow-up compiled with zero warnings/errors and passed fresh2D and3D fixture checks. The final full suite also passed on `511450a` with996 core checks, zero build warnings/errors and the native UI/exit markers. The aggregate core code is unchanged by the later material/fixture-only follow-up.

All111 current owner SQLite snapshots were first copied to a private fixture directory; those copies loaded and round-tripped without failures. No owner database was opened for writing. The final receipt verifies all249 recorded owner files are unchanged. No real model load/unload/inference workload was requested by this unit.

Final requested runs contain184 frames per viewport, including96 temporal frames each. Separate unchangedV1 runs contain58 each; default-off/no-load runs27 each. The six main runs produce538 fresh native2D PNGs at actual1440x900/960x640. Two supplemental103-frame runs add explicit selected/unselected overlap coverage; the packet retains30 targeted controls/comparisons per viewport from those runs. **598 native2D PNGs are delivered, plus4 final native3D captures; all744 freshly captured2D images reload with their manifest pixel hashes.** Each triple uses the same paused world/camera/tick. Do not equate synthetic IDs or snapshot hashes across separately generated runs/resolutions. Full fallback/reversal, mismatched source/export/revision, unchanged hall, face-fade/sleep, direction, pickup and pick-state checks remain in the native fixtures. Representative images are committed under `reports/visuals/overhaul/house-hd2d-native-2026-12-12-*`; the packet contains the full runs and manifests.

The separate Godot3D project actually imports both GLBs and validates whole-house/role bounds and named sockets. Seven actual camera-projected markers agree within approximately0.00003 screen pixels in rounded receipt coordinates, below the0.1px assertion. Matched, changed-light, changed-view and marker captures are supplied. Changed view retains the changed-light setup; no unrecorded relighting is inferred. This validates calibration and light/view response, not a playable3D simulation.

## Paused renderer measurements

| Viewport / camera | Original / V1 / V2 CPU median ms | Original / V1 / V2 draw bytes |
| --- | --- | --- |
| 1440x900 / house-normal | 1.5194 / 1.4707 / 1.4701 | 16,488 / 15,224 / 15,224 |
| 1440x900 / settlement-normal | 1.5141 / 1.4579 / 1.4569 | 16,488 / 15,224 / 15,224 |
| 960x640 / house-normal | 1.5213 / 1.4701 / 1.4726 | 16,488 / 15,224 / 15,224 |
| 960x640 / settlement-normal | 1.5106 / 1.4586 / 1.4578 | 16,488 / 15,224 / 15,224 |

The numeric receipt is [the authoritative measurement summary](measurements/2026-12-12-house-hd2d.json). Sampling uses300 warmup /1200 recorded frames per arm, three rotated repetitions, two cameras and two resolutions:43200 recorded +10800 warmup frames. Figures are medians of three per-trial summaries, not pooled independent replications. CSVs and per-trial JSON accompany the review packet.

Both atlases remain resident in every timed arm:1048576 managed decoded RGBA bytes plus engine textures. CPU numbers measure canvas-command recording; allocations are managed drawing bytes. Frame intervals include engine/presentation waits. Texture counters are not device VRAM. These local samples cannot demonstrate FPS gains, incremental unloaded-to-loaded VRAM, GPU frame time or inference safety. V1/V2 differences should not be inflated into a performance improvement claim.

## Remaining acceptance and relay

Inspect actual960 normal zoom first, with unselected standing faces. Material refinement may be insufficient under the retained fade. If so, Vivi should return the smallest bounded presentation-only A/B proposal with the current45% arm as control; no global actor-front override, sprite modification or attachment movement is included here. Review temporal edges/fade transitions from the saved pan steps; still images alone cannot certify motion stability.

Moving populated/40-actor worlds, GPU frame time where measurable, shared-GPU inference controls, broader lighting/shaders and owner approval remain gates before promotion. No such measurements are claimed. Timings use the renderer at `092baca`; the final `511450a` differs only in supplemental fixture/metadata/flag code, with renderer, assets and sampler verified unchanged. Other buildings, terrain, cognition, jobs/resources, models/Thinking, backend and version remain unchanged.

The owner will relay the new native packet to Vivi. A separate [Rese2 research brief](agent-briefs/2026-12-12/rese2-advanced-npc-interaction.md) requests several source-backed outputs about NPC interaction tactics and original Fronglet designs, not copied implementations. Its source snapshot identifies its exact pre-review primary HEAD; gameplay is unchanged by the house branch. No agent was contacted automatically.

## Reproduction

Use the shared engine resolver, isolated app-data folders and copied saves. On the final house review checkout:

```powershell
python art-src/house-kit/validate.py --assets assets/house-kit
python art-src/house-hd2d/validate.py --assets assets/house-hd2d
./tools/Test-Fronglet.ps1 -GodotPath $engine
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --coda-review
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --release-save-review $copiedSaves $newReceipt
# Repeat at both actual resolutions; separate default-off and v1-only runs:
& $engine --path . --resolution 960x640 -- --capture-vivi-hd2d --house-proof --review-house-hd2d --house-proof-pan --house-proof-metrics
python tools/Prepare-HouseHd2dProof.py --output work/choose-a-new-3d-directory
& $engine --path work/choose-a-new-3d-directory --resolution 512x512
```

Proof markers: `FRONGLET_HOUSE_PROOF_OK` and `FRONGLET_HOUSE_3D_OK`. Authoring/export details and scope are in `art-src/house-hd2d/README.md` on the isolated branch. Never regenerate over pinned assets casually or apply this checkout over the owner's configuration.
