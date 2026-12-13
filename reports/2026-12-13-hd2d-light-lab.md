# Isolated HD2D light lab — first native test

**Later Vivi verdict:** isolated 3D/pixel/depth direction approved, lighting finish remains revise. Current frames are close framing; actor-depth tests intersect the bed and do not prove valid walking/floor contact. No production promotion. [Final review and next bounded asset brief](2026-12-13-hd2d-light-lab-verdict.md). Prior measurements below remain historical.

**Experiment source:** `fcc18314ecb6d88e2f12e995ba82da1cf8ca8c1a` on `experiment/hd2d-light`, baseline `511450a`. Separate checkout: `C:\Users\GPT-CODEX\.codex\worktrees\fronglet-hd2d-light\Fronglet`. The launcher described below belongs to that checkout; primary playable Fronglet remains unchanged.


2026-12-13. Owner-authorized new experiment, separate from rejected occupant cutaways. Branch `experiment/hd2d-light`, baseline `511450a` (the calibrated shared-source V2 house). Playable Fronglet, current models, personal saves and renderer are unchanged. No merge, backend change or version bump.

![Actual 3D pixel-rendered house, sunlight and calibration actor](visuals/overhaul/hd2d-light-lab-2026-12-13/1440x900/01-window-open.png)

## Delivered

One real 3D roofless house with its existing partitioned GLB/furniture/sockets, ordinary opaque depth-tested materials, directional cast shadows and sunlight entering a real window aperture. Only in this disposable lab, the opaque pane is hidden and has no collision shape; a separate shutter can close it. The original source and shipped GLB remain byte-identical. Local FogVolume scattering makes shafts visible around the opening; no beam picture or screen-space ray overlay is painted over the scene.

The 3D world is rendered to a 480×300 SubViewport for 1440×900 (3× nearest display) or 480×320 for 960×640 (2×). Actual native 3D lighting/depth runs before the pixel presentation. HUD text remains full resolution. No production ground texture, character art or complete HD2D renderer migration is claimed.

A block mannequin demonstrates a future 3D Frong root: feet at Y=0, world X/Z placement, normal depth/shadows and replaceable geometry children. It is not approved Frong artwork, a rig, navigation or AI. It passes behind opaque furniture; no A/B/C visibility holes are used. Origin/sleep/chest sockets and the existing 29.61°/45° camera basis remain calibrated. Simulation X/Y will map to 3D X/Z at 0.01 asset units per world unit; future animation/picking/cognition remain separate.

## Run and inspect

Open `Launch HD2D Test.cmd` in this checkout, or `./tools/Run-Hd2dLightLab.ps1`. A new ignored `work/hd2d-light-...` standalone project is created each time. It uses the registered shared Godot 4.7.2 .NET install and local Python; no Bionic/model server is needed for this isolated scene. Requires Forward+ / Vulkan; renderer fallback fails explicitly. No change is made to the normal game's Compatibility backend.

A/D orbit, W shutter, R rays, S shadows, Space actor-depth probe, Esc close. Captures/receipts are produced by `./tools/Run-Hd2dLightLab.ps1 -Capture -Resolution 960x640`. A complete launch-through-wrapper capture also passed from the final installed checkout.

Start review with each viewport's `01-window-open.png` versus `02-window-closed.png`, then `03-rays-off`, `04-shadows-off`, changed sun/camera and actor-depth-00…11. Raw-target PNGs are also included. These are native renders, not generated concept images. The actor sequence is deliberately scripted rendering calibration; it is not evidence of in-game pathfinding or collision avoidance.

## Executed validation

- Both actual requested viewports run without SCRIPT ERROR/ERROR and return `FRONGLET_HD2D_LIGHT_OK`; each records 18 poses plus raw/composed PNGs.
- 36 raw/composed pairs, 72 saved PNGs: independent headless Godot reload verifies each recorded decoded raw hash and exact all-pixel equality of the composed output with nearest-integer enlargement. No display pixels have been synthesized outside the native renderer.
- Pinned neutral-source/GLB hashes and imported origin/sleep/chest sockets pass. Actual Godot injected keyboard events verify shutter/rays/shadows, camera orbit and actor-probe controls. This does not claim a human control-feel playtest.
- Both aperture probes are clear when open and blocked when shut. The floor-light probe rises from 0.36049 to 0.68984 at 1440, and 0.35772 to 0.68809 at 960 when opened (mean sRGB luma, not physical luminance).
- Fog-off, shadows-off, changed sun and camera produce different native images. Actor poses use genuine 3D depth, with opaque furniture retained.
- No .NET/core suite rerun is claimed: only the new standalone GDScript project, preparer and launcher are changed; gameplay assemblies are neither built nor loaded by this test.

## Small-scene measurements

Godot RenderingServer per-viewport CPU/GPU timings, 90 warmup + 240 recorded frames per arm, three counterbalanced repeats, both resolutions: 2,880 recorded frames plus 1,080 warmup. Raw CSV includes subviewport and root CPU/GPU columns plus global CPU setup. Values below are medians of the three per-trial medians/p95 summaries. Zero GPU results would be unavailable; this machine exposes nonzero queries.

| Output / internal | Shadows only GPU median ms | Rays + shadows GPU median / p95 ms | Rays + shadows viewport CPU median ms |
| --- | ---: | ---: | ---: |
| 1440×900 / 480×300 | 0.931 | 1.072 / 1.964 | 0.202 |
| 960×640 / 480×320 | 0.957 | 1.123 / 2.099 | 0.202 |

These time the isolated low-resolution 3D subviewport. They are not whole-frame FPS, full-town cost, shared-inference performance, a GPU population guarantee or a clean-room benchmark. Root composition/global setup have separate raw columns; scripts and other engine systems are outside the quoted viewport CPU time. GPU clock state and desktop workloads were not controlled. The receipt field `deviceTextureBytes` is the engine-reported texture allocation counter, not device-wide VRAM usage. Future moving populations, rigs, repeated houses, sustained GPU contention and temporal stability need separate work before promotion.

## Iteration and limits

The first quick proxy-box run had a null World3D aperture-test binding even though its final success marker printed; that run is rejected, not presented as acceptance. The explicit physics world and required probe-count check corrected it. Raw overlapping part boxes and large fog initially caused speckled/washed images; final captures use the existing partitioned GLB, smaller local fog and adjusted shadow bias/range at the tiny calibrated scale. An initial image-verifier log rotation was blocked under the restricted profile; the final verifier uses isolated app-data and passes without errors.

No house material redesign or production actor modeling is included. This establishes the small 3D/pixel/light pipeline and compatibility seam, not final visual approval. V2 architecture approval and A/B/C rejection remain unchanged. Current roofless geometry also admits sunlight over walls; the shutter controls the window contribution, not all room daylight. Localized shafts, small shadow bias/leaks and low-resolution shimmer still need visual review.

## Technical references

Godot documents [Forward+ volumetric fog and local volumes](https://docs.godotengine.org/en/stable/tutorials/3d/volumetric_fog.html), [SubViewport presentation](https://docs.godotengine.org/en/stable/classes/class_subviewport.html), and [per-viewport render timing](https://docs.godotengine.org/en/stable/classes/class_renderingserver.html#class-renderingserver-method-viewport-get-measured-render-time-cpu). The installed 4.7.2 runtime, not documentation alone, executed these checks.
