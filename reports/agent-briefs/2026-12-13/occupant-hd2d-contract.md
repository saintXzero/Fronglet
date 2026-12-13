# Occupant visibility and future HD2D

**Latest owner direction and verdict — 2026-12-13:** eventual Frongs are required to be real 3D models rendered with a pixelated filter. The world targets convincing 3D depth, restrained pixel textures, house shadows and sunlight shafts over buildings/through windows. Vivi rejects C for false apparent floor contact; preserve the representation/registration contract below, not C as a visual target. Current sprite masks are not future model coverage. [Final verdict](../../2026-12-13-occupant-cutaway-verdict.md). Earlier experiment-scope text below is historical.

## Scope

2026-12-13: the owner reopened the stopped A/B review with “okay then continue” and added that future Frongs may be pixelated 3D models. This authorizes a bounded new occupant-silhouette experiment, not promotion, a version bump or runtime 3D migration. Preserve the A/B evidence at `ded8d29`. Current C is gated behind `--review-house-occupant` plus all existing explicit V2 mock-house flags. Normal play is unchanged.

## Representation-independent rule

An awake living occupant behind eligible house furniture should retain a coherent standing outline. C tests removing furniture coverage only at the occupant's actual opaque projected silhouette; B removes head coverage only, while A is the existing whole-piece 45% fade. Surrounding furniture remains opaque. Sleeping actors retain the existing bed/anchor/depth presentation. Do not redraw actors over the scene or change physical positions to satisfy this visual rule.

Authoritative simulation coordinates, identity, actions, facing, occupancy and picking belong to the simulation/input contracts. Occlusion coverage is transient rendering data, never a saved-state field. Existing sprite art, anchors, atlas/materials and draw order remain unchanged.

## Current 2D adapter

The existing sprite factory optionally caches 23×26 alpha rows after all source painting and mirroring, alongside the established semantic-head rows. The final projected sprite bounds are resolved once for the frame. C feeds the full opaque rows and those exact bounds to Powa's reusable union/complement sweep. Shadows and selection outlines are separate draw operations and do not become coverage. A/B remain selectable controls in the same fixture.

Coverage is built at fixture setup, not read back or allocated per render frame. The fixed 23×26 layout is an adapter for today's sprites, not a required resolution or topology for future Frong models. Current helper names retain “Head” for reversible review provenance; they do not assign anatomy to gameplay.

## Registration to preserve

Current adult standing bounds are 23×26 projected units at life scale 1, anchored at bottom center (11.5,26 in sprite coordinates). The bottom remains at the projected feet minus pickup height; breathing changes the top, not ground contact. Sleep and meditation use their existing presentation sizes/offsets. World ground basis vectors are X=(0.85,0.42), Y=(-0.85,0.42), with the established canvas origin (650,10). Future model calibration must reproduce this projection and feet registration before replacing any sprite path; these are current reference values, not a new physics scale. Camera zoom and display stretch apply after projection. Use actual posed bounds for coverage and keep interaction tests in authoritative world space.

## Future pixelated 3D adapter

A future rendering implementation can obtain projected opaque coverage and per-pixel depth from an original rigged model rendered at a controlled pixel resolution. It should use the same feet origin, world scale, facing convention, camera calibration, animation phase and interaction anchors. Its coverage/depth must follow the actual rendered pose; do not scale or reuse today's bitmap mask over a new model.

Keep body/animation, material palette, lighting and coverage generation as separate presentation concerns. Reuse shared-source house geometry, furniture sockets and calibrated camera contracts. With a true 3D renderer, prefer ordinary depth-tested models and a localized visibility material only where needed; the 2D sweep is not a replacement for a 3D depth buffer. Quantize at the offscreen pixel target before integer/nearest display scaling, rather than applying a screen-fixed grid that swims over moving geometry.

This is an interface/design contract. No Frong mesh, rig, normal map, 3D pipeline, GPU coverage readback or runtime performance claim is delivered here. Existing Ground/Sun anatomy and save compatibility remain authoritative.

## Acceptance

Compare A/B/C at actual 960×640 and 1440×900, zoom 1.45 and 4.0, with real forward/reverse walks over bed/chest depth boundaries. Judge full standing shape, floor contact, furniture readability, hole appearance and transitions. Verify sleeping, pickup, eight directions, multi-actor overlap, day/night, fallback and runtime restoration. Numeric color/mask/state checks support but do not replace visual acceptance.

Measure allocation and canvas cost separately from GPU/FPS. Retain the previous 6,928-byte inclusive allocation outlier as unresolved until attributed; added collection/submission counters can narrow a recurrence but cannot prove a historical cause. Broader moving-world/shared-inference and owner/Vivi acceptance precede production promotion.
