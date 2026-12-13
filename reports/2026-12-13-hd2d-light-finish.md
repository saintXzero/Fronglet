# HD2D lighting finish — 2026-12-13

Implemented and natively tested the owner-requested follow-up before the procedural-prop module handover. **Visual acceptance remains with Vivi.** The candidate stays opt-in on `experiment/hd2d-light-finish`, source `fb45fa00e6161b9f5faf9f1b3fbb48e4e9240a5f`, based on the unchanged approved tree experiment `66ae614ec5a51ec1523ddc27643f56552db3c7ac`. No playable renderer migration, asset replacement, model/save/settings change, merge or version bump.

![Actual 960×640 native candidate, physical window open](visuals/overhaul/lighting-finish-2026-12-13/960x640/captures/close-candidate-open.png)

## Changes and diagnosis

The geometry, ground roots, house/tree GLBs, source units, sockets, camera basis, light direction/energy and matte materials remain unchanged. Candidate shadow bias is 0.02, normal bias 2.0, with hard sampling. The original 2048 / 16-bit directional atlas remains; SSAO and reverse culling are off. B toggles the exact legacy/candidate presets in the isolated review. Normal default and tree-review launches retain their earlier behavior.

Bias-only tests moved the detached shadow toward the trunk but introduced visible self-shadow acne at small values. Reverse-cull, 32-bit-map, filter, normal-bias and contact/AO diagnostic images were compared before choosing the candidate. Low bias alone, reverse culling and wider memory settings were not adopted. The selected normal-bias/filter combination improves contact in the supplied angles and removes the noisy soft-shadow sample pattern. It does not certify every future scene/camera scale; remaining visual judgments include hard-edge aliasing and any residual front-trim marks. Source assets were not shifted or edited to hide a gap.

The local fog becomes a real ellipsoid aligned along the existing sun direction, size (0.15, 0.09, 0.33), center (0.16, 0.065, 0.40), density 0.35, volumetric light strength 2.0. The shutter only changes its physical mesh/collision state; fog density/visibility are never keyed to shutter closure. The narrower air volume preserves a small open-window contribution without washing the actor and room in broad golden haze. Roofless sunlight remains legitimate.

Godot documents the [bias/self-shadow tradeoff](https://docs.godotengine.org/en/latest/tutorials/3d/lights_and_shadows.html#shadow-mapping) and [16-bit precision/filter controls](https://docs.godotengine.org/en/4.6/classes/class_projectsettings.html#class-projectsettings-property-rendering-lights-and-shadows-directional-shadow-16-bits). Installed-engine introspection and native measurements, rather than documentation defaults alone, informed this test.

## Native checks executed

- Godot 4.7.2 .NET, Forward+ Vulkan, RTX 4070; 1440×900 and 960×640 pass with `FRONGLET_LIGHT_FINISH_OK`, no receipt failures or error log entries. The second resolution runs through the installed launcher end to end.
- 104 raw/composed pairs per output: matched legacy, same-shadow/original-fog, shadows-only and candidate open/closed house views at close and native gameplay scale; eight matched tree angles; 42 continuous valid-floor mannequin frames and 30 actual camera-sweep frames.
- 43 bed/chest mesh-intersection checks per output pass. Actor tweens and camera motion are render calibration, not simulation navigation, production Frong artwork or occupant acceptance. The old Space stress path remains unchanged and intersects the bed.
- Physical shutter rays (two open clear/two closed blocked), input including B, open/closed floor-patch response, pinned asset import and integer pixel blocks pass.
- House footprints retain the 147.9 / 98.6 output-pixel native gameplay calibration at zoom 1.45. This is a one-patch isolated scene, not a migrated gameplay-world screenshot.
- All **416 final PNGs** independently reload to the captured hashes and exact whole-image integer-nearest output. No retouching or generated replacement captures. The 960 tree-free default passes and all **18 previous raw hashes** match. The legacy close fog view also matches the earlier tree-review raw hash at 1440.

## Fog measurements

A fixed world-space window/air ROI compares positive sRGB-luma differences against identical candidate-shadow pixels with fog off. The same-shadow/original-fog arm isolates scattering from the shadow-setting change. Both aperture states and framings:

| Output | Framing | Shutter | Original-fog positive mean | Candidate positive mean |
| --- | --- | --- | ---: | ---: |
| 1440x900 | close | open | 0.081953 | 0.006630 |
| 1440x900 | close | closed | 0.081483 | 0.002193 |
| 1440x900 | gameplay | open | 0.068291 | 0.004915 |
| 1440x900 | gameplay | closed | 0.067747 | 0.001560 |
| 960x640 | close | open | 0.081322 | 0.006496 |
| 960x640 | close | closed | 0.081064 | 0.002193 |
| 960x640 | gameplay | open | 0.066509 | 0.004586 |
| 960x640 | gameplay | closed | 0.065870 | 0.001465 |

Closed-shutter means decrease by roughly 97% against the matched original-fog control. Open-window scattering remains measurable at each framing/resolution. These are image metrics, not physical luminance or proof of zero light leakage. The closed result is substantially lower, not mathematically zero. Aperture, floor light and native images are supplied together for visual review.

## Rendering and memory

Nine counterbalanced trials per resolution (legacy, candidate-shadow/no-fog, full candidate), 90 warmup + 240 recorded frames per trial: 4,320 recorded frames overall. Values below are medians of three per-trial scene-SubViewport medians, milliseconds:

| Output | Arm | CPU ms | GPU ms |
| --- | --- | ---: | ---: |
| 1440x900 | legacy | 0.214 | 1.080 |
| 1440x900 | shadows | 0.204 | 0.980 |
| 1440x900 | candidate | 0.216 | 1.077 |
| 960x640 | legacy | 0.208 | 1.221 |
| 960x640 | shadows | 0.201 | 1.172 |
| 960x640 | candidate | 0.207 | 1.276 |

Raw scene/root/setup CSVs and per-trial p95 are archived. Clock state and desktop load are uncontrolled. The candidate is not a measured performance gain; these small stationary trials do not establish whole-game FPS, town scale, temporal stability across a full map or shared-GPU/LLM capacity. The native camera sweep provides limited visible motion evidence only.

Godot-tracked memory readings are identical across the three timed arms within each resolution, including texture and buffer counters. This is the existing scene's tracked resource footprint, not exact driver VRAM/free capacity. No larger shadow atlas, extra texture pack, SSAO buffers or model backend was introduced; retained resources make these matched-arm readings different from an allocation/deallocation stress test. See raw memory samples for exact bytes.

## Run and next handover

From `C:\Users\GPT-CODEX\.codex\worktrees\fronglet-hd2d-light-finish\Fronglet`, double-click `Launch Lighting Review.cmd` or run `tools/Run-Hd2dLightLab.ps1 -LightingReview`. Add `-Capture -Resolution 960x640` or `1440x900` for evidence. B compares presets; other existing controls remain. Review source, native PNGs, receipt settings, diagnostics and timing/memory data are in the Vivi packet.

[Evidence summary](visuals/overhaul/lighting-finish-2026-12-13/summary.json). The owner corrected the next procedural prop-module recipient to **Asse (asset)**. A separate bounded handover/preset contract is prepared; no prop module or building-interior gameplay is implemented in this lighting pass. The approved original tree and legacy experiments remain frozen. Vivi review, final owner visual approval and broader performance gates remain open.
