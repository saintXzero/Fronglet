# Visual review — first standalone HD2D light lab

## Scope and evidence
Source branch/commit: experiment/hd2d-light / fcc18314ecb6d88e2f12e995ba82da1cf8ca8c1a; primary evidence commit f0604091176fe77848973d71e673c3cc359ba198. Supplied runtime receipts identify Godot 4.7.2 Forward+; production Compatibility is unchanged per package. Read source, source README, native-review, both receipts, 12 timing CSVs and all 36 poses at both raw/composed presentation (18 poses per output, 72 PNGs). The package is a standalone lab, not a playable-world capture or proof of simulation integration. No independent live Git/owner config audit. Manifest excludes itself.

## Prioritized visual findings

| Evidence (both viewport folders unless indicated) | Finding / verdict |
|---|---|
| `01-window-open.png`, `03-rays-off.png` | Pixel presentation works: sharp stepped silhouettes, solid timber and foundation, coherent opaque furniture depth. Actual geometric shadows create depth without the transparent-furniture ghosting of A/B/C. Nearest scaling independently verified. **Pass direction**. |
| `01-window-open.png` vs `02-window-closed.png` | Window contribution is visible as a brighter patch on floor; closed shutter darkens the main patch. But warm cloudy glow remains across the left interior and actor in the closed frame. This reads as haze rather than a bounded aperture shaft. **Revise finish**; physical ray probes establish aperture state, not absence of all stray light. |
| `03-rays-off.png`, especially 1440×900 | Furniture and face colors are cleaner, but the neutral wall faces and actor in shadow are quite dark. Thin bright strips at rear wall/floor join, front floor edge, and dotted dark seams/bed-cover band are still visible with fog off. The bright rear strip is suspicious under this sun, not proven shadow leak: roofless light, actual mesh gaps, bias and shadow sampling should be separated. |
| `04-shadows-off.png` | Entire room becomes bright and flat, foundation and floor-contact cues weaken, trees lose anchoring shadows. Confirms shadows are essential, not a preferred look. |
| `05-sun-changed.png` | More readable plaster, bed and warm floor; clear directional exterior shadows. Good aesthetic reference for balancing ambient and sun. Different lighting direction, not a controlled fog comparison. |
| `06-camera-orbit.png` | Solid geometry remains coherent in a different view; room stays open. One still is not temporal proof. Keep fixed corner-view as gameplay reference, not a request for orbit controls in main game. |
| `actor-depth-00..01.png` | At rear bed edge, body is naturally partly occluded by bedding; no cutout or transparency. |
| `actor-depth-02..06.png` | Head and torso visibly intersect/appear above bed because scripted root traverses its physical volume. Particularly clear at 03–05. This is valid depth stress, not acceptable normal walking or proof of occupant solution. |
| `actor-depth-07..11.png` | Actor emerges toward foreground; legs and body become clearer, but golden fog washes contrast near middle/left. Final pose is better anchored than the old cutaways, subject to valid paths and production proportions. |

## Source explanation and smallest follow-up
`source/tools/hd2d-light-lab/lab.gd`: 0.55×0.18×0.30 fog volume centered at (0.25,0.085,0.425), density 0.45, light volumetric energy 3.0; directional shadow bias 0.10, normal bias 1.0, shadow distance 1.5; ambient energy 0.32. Global fog density zero, temporal reprojection off, SSAO off. These are current lab choices, not validated production settings. Local fog is active even when shutter closes; roofless walls allow legitimate overhead light. Do not artificially make all indoor daylight vanish on closing shutter. If authorized, reduce/shape local scattering in one controlled review, use fog-off reference; compare open/closed with matched sun/camera. Investigate geometry and shadow bias separately using debug controls and fixed lighting; do not blindly set bias to zero or enable SSAO/bloom. Improve contact and legibility before adding effects.

`house-source.json` bed-frame bounds world units X 8..38, Z 8..25; at 0.01 scale X .08..38, Z .08..25. Scripted path root X=.23, Z=.04..42 with Y=0, 12 equally spaced poses. Roots 02–06 lie within bed-frame rectangle; 01/07 may be near footprint depending on foot/body extent. The lab uses a Node3D with direct position assignment rather than collision-constrained character motion. This explains physical overlap; depth testing works but cannot fix intersecting geometry. Future nonintersecting test path should be verified against actual bounds, not change gameplay rules. Mannequin design, proportions, rig and future motion are not reviewed as Frong production art.

## Normal size and pixel density
Native 960×640 / 1440×900 outputs are 2× / 3× nearest displays of 480×320 / 480×300. The camera size 1.02 and 0.6×0.6 house at diagonal azimuth project a footprint approximately 266/250 internal px (about 532/750 output px). Prior actual gameplay targets ~99/148 output px; thus these are around 5× magnified in footprint width. `visuals/derived-gameplay-scale.png` nearest-resamples raw images as a rough readability stress proxy only. Actual native smaller house framing, actual Frong scale and UI contrast must be verified before any game acceptance. Integer block correctness does not demonstrate pixel stability as camera/actor move; no continuous frame-time/motion video furnished. Basic materials and shadows survive downsampling, but fog becomes broad and indistinct.

## Measurements / verification
All 107 manifest entries match size and SHA-256. Independent Pillow RGB decode hashes match both receipts for all 36 raw images; all 36 composed PNGs exactly equal nearest integer enlargement of their paired raw image. This verifies consistency, not independent engine provenance. Receipts show two clear/two blocked aperture rays and no failures at both outputs; mean sRGB floor probe open/closed ~0.688/0.358 and ~0.690/0.360. No claim of physical luminance or correct shadow field from one probe.

CSV recalculation using Sam's sorted sample indices 120 and 228 (240 samples each):

| Viewport | Shadows-only GPU median / p95 | Rays+shadows GPU median / p95 | Delta (median / p95) |
|---|---|---|---|
| 960×640 | .957 / 1.746 ms | 1.123 / 2.099 ms | +.166 / +.353 ms |
| 1440×900 | .931 / 1.021 ms | 1.072 / 1.964 ms | +.141 / +.943 ms |

Medians of three per-arm trial summaries; first rays trials much faster (.270/.556 median GPU respectively). Timing variability prevents causal or sustained performance claims. Scene viewport GPU/CPU timing only, not whole-frame or town/inference. Reported engine texture counter ~94.3/92.0 MiB (960/1440), not device VRAM. No new benchmarks by Vivi. No game tests, save regression, production GPU/inference gates or character visual approval here.

## Decision
Approve this as a promising isolated real-depth/pixel/light pipeline. Revise haze/shadow/contact finish; final visual acceptance and owner decision pending. Keep V2 materials unchanged in production; A/B/C rejection stands. No new variant, asset pack, runtime migration, repository modification, merge or version bump commissioned. Proposed follow-up in HANDOVER.md is contingent on owner authorization.
