# Asse single-tree native review — 2026-12-13

Original tree imported and tested in the isolated HD2D lab. Technical prototype checks pass. Vivi subsequently [approved the exact tree as an isolated visual prototype](2026-12-13-vivi-one-tree-verdict.md); the root-to-shadow gap, production lighting and broader performance gates remain open. The playable renderer, saves, models and owner settings are unchanged. No promotion or version bump.

**Branch:** `experiment/hd2d-tree`, baseline `fcc18314ecb6d88e2f12e995ba82da1cf8ca8c1a`. Asset commit `865f34d2970662de99d5830789c793731e4de6fc`; fixture/launcher commit `e0434cb18aaf07546227bbbdb2f6cc89c2d33464`. Checkout: `C:\Users\GPT-CODEX\.codex\worktrees\fronglet-hd2d-tree\Fronglet`.

![Actual Godot native tree view, 960×640](visuals/overhaul/asse-tree-2026-12-13/960x640/captures/tree-angle-0.png)

## Asset and reproducibility

Returned GLB SHA-256 `8a641386477f0a4f644565f7edfd1d830476dc5c5f704b22f763d2827f34e379`; 52,276 bytes, 1,228 triangles, 2 meshes, 3 primitives/materials, no textures. Height 0.380, canopy span 0.287, base diameter 0.044. Identity TreeRoot/Trunk/Canopy hierarchy, opaque matte materials and ground-contact root pass native import checks. Three instances share the same two mesh resources; roots align to actual grass Y = -0.045. No colliders, scripts, rig or animation are imported.

Sam verified ZIP integrity, ran the delivered inspector, reproduced the GLB twice byte-for-byte and reproduced the metadata. Editable source and exact GLB/metadata are editor-ignored under `art-src/tree-small`; original handover and the clearly labeled Cycles authoring preview are archived separately. Asse's Blender/alternate-Python checks are reported provenance, not rerun by Sam.

## Native acceptance executed

- Forward+ Vulkan / Godot 4.7.2 .NET / RTX 4070, at 1440×900 and 960×640. Both runs finish `FRONGLET_TREE_ASSET_OK` with no error log entries or receipt failures. The 960 route uses the installed launcher end to end.
- 77 raw/composed capture pairs per resolution: matched primitive/tree close views, unchanged-current-fog reference, native gameplay-scale pair, eight native angles and 63 continuous calibration-motion samples. Matched arms preserve camera, actor, house and light state.
- Gameplay-scale house widths are 147.900 and 98.600 output pixels, calibrated to the original game projection at zoom 1.45. These are native isolated-lab captures, not a migrated gameplay-world screenshot.
- Actual input routing, T tree switch, physical window open/closed ray probes, material/bounds/resource contracts and integer pixel blocks pass.
- Per-resolution 64 floor-path checks find no actor mesh intersection with bed/chest. Motion is a continuous presentation tween with a calibration mannequin, not simulation navigation or approved Frong artwork. The original lighting fixture's bed-intersecting Space stress path is preserved and remains invalid walking evidence.
- All 308 saved tree PNGs independently reload to the captured raw hashes and exact whole-image integer-nearest output. No retouching or generated replacement screenshots.
- Default-off preparation omits the tree GLB, passes its original native checks, and all 18 raw image hashes match the prior recorded 960 baseline. No main-game test or new live inference result is claimed by this asset-only unit.

## Memory and render measurements

Godot-tracked total increases **28,672 bytes (28 KiB)**, including **28,632 buffer bytes** and **zero texture bytes**, at both resolutions after one shared import and three instances. These are engine counters, not exact driver allocation, device-wide free VRAM or LLM capacity. Both timed variants retain the imported resources in memory. Do not equate the 52,276-byte file or decoded 49,128-byte attributes/indices with runtime VRAM.

Each resolution: 2 camera sizes × 2 tree representations × 3 counterbalanced trials, 90 warmup + 240 measured frames per trial. 5,760 recorded frames overall. Table values are median-of-three trial medians from RenderingServer's scene SubViewport, milliseconds:

| Output | Arm | CPU ms | GPU ms |
| --- | --- | ---: | ---: |
| 1440x900 | close-asse | 0.207 | 0.877 |
| 1440x900 | close-primitives | 0.216 | 0.952 |
| 1440x900 | gameplay-asse | 0.204 | 1.033 |
| 1440x900 | gameplay-primitives | 0.210 | 1.091 |
| 960x640 | close-asse | 0.209 | 0.955 |
| 960x640 | close-primitives | 0.216 | 0.996 |
| 960x640 | gameplay-asse | 0.198 | 1.166 |
| 960x640 | gameplay-primitives | 0.209 | 1.139 |

GPU trial medians vary substantially (for example 1440 close primitives 0.262–0.962 ms); clock state and desktop load are uncontrolled. The small scene does not establish a performance improvement, whole-game FPS, town-scale budget or safe shared-LLM capacity. Per-trial medians/p95 and all raw root/scene/setup samples are archived. No inference backend ran for these tests.

## Visual observations and open gates

The forked trunk and clustered canopy remain distinguishable in the native views, including the small gameplay framing. Eight-angle captures retain the asset's irregular silhouette. Close references crop the rear tree just as the primitive control does; tree-only views show the complete crown. Some close views show separation at the shadow start under the unchanged lab lighting; ground-root geometry checks pass. This remains a visual-review observation, with no cause or lighting fix claimed.

Vivi's prior lighting-finish revise still applies: closed-shutter haze and bright-strip/stipple diagnostics remain open. No light, fog, shader, house material or production actor redesign was included. This trial supplies native gameplay-scale and clear-floor fixtures without superseding prior rejected cutaway variants. Full-town rendering, moving-camera shimmer, sustained/shared-GPU cost, LOD/instancing strategy and production visual approval remain unproven.

## Run and evidence

From the experiment checkout, double-click `Launch Tree Test.cmd`, or run `tools/Run-Hd2dLightLab.ps1 -TreeReview`. Add `-Capture -Resolution 960x640` or `1440x900` for evidence. T switches trees; A/D orbit, W shutter, R rays, S shadows, Esc exit retain their original routes. `Launch HD2D Test.cmd` remains the tree-free default. The shared engine installation is reused.

Full native captures, receipts, input/aperture results, raw timing CSVs, saved-pixel verification, intake pins and rebuild validation: [evidence](visuals/overhaul/asse-tree-2026-12-13/summary.json). The Vivi package contains the exact runnable source subset, labeled original authoring preview, native comparisons and hashes. The isolated prototype review is complete; production and lighting gates remain open. No asset pack or new lighting work is assigned.
