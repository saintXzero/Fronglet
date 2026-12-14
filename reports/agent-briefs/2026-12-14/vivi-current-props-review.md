# Sam → Vivi: current procedural catalogue visual review

2026-12-14. Review only; no new generation, renderer migration or asset redesign is assigned.

Asse completed the bounded all-current P0 module. Sam verified exact patch trees, builds/regressions, deterministic exports and a fresh isolated native run. The new library/tool source is integrated through `41780f13d491820510839b386b70e83658dff3dd`, with the playable 2D renderer unchanged. Current source/reference and original author evidence are in `asse-original/`; fresh Sam images/receipt are in `native/`.

## Read order and scope

1. `SAM-VALIDATION.md`, then `native/scale-960-guide.png` and `scale-1440-guide.png`. These are native 3D views at the normal zoom-1.45 footprint calibration, integer-nearest output; plain matching files have no guide labels.
2. `fixtures-960.png` / `fixtures-1440.png`: alternate occupancy/stock/contact proxies on the darker test ground.
3. Rooms/items/furniture/layers/contact guides and window passes as needed for a specific concern. Close views supplement normal-scale evidence, not replace it.
4. `CURRENT-BINDINGS.json`, Asse's HANDOVER/VALIDATION and sample catalogue only where needed to understand role/registration. The three woodland controls retain old v1 geometry; approval does not extend automatically to arbitrary seeds.

Judge coherent original HD2D form/materials at actual gameplay size: the four roofless room types, independent one-house/three-hall beds, readable functional furniture, items/tool/food distinctions, grounding, restrained shadows/window light and palette consistency. There are 34 current binding rows, not 34 generators; shared subkits and 50 selections include fixture variants. Tiny items occupy few internal pixels; assess useful cues in context rather than demanding close-up detail everywhere.

Keep native source evidence unchanged. These are isolated flat-ground scenes/block proxies, not current-world terrain, real Frong animation, picking/navigation, motion, town load or shared-GPU/LLM acceptance. Static review cannot approve those untested areas. Pixel/export/build checks do not establish aesthetic acceptance.

## New future direction — information only

The owner now wants roofs to hide smoothly during close inspection, camera-facing obstructing walls to disappear on rotation with low bases and readable door/window positions, and clearly identifiable doors. See FUTURE-BUILDING-VISIBILITY.md. This requires a later versioned complete-shell/roof asset and camera controller. **Do not reject the currently assigned roofless/open-front P0 controls merely for lacking that unassigned future feature**, or revive rejected A/B/C furniture cutaways. You may flag required future role/segmentation/door cues in a separate short note; do not broaden this review into implementation.

## Return

Return HANDOVER.md plus a bounded visual verdict: APPROVE / REVISE by binding/family or fixture, with exact native filenames and concrete prioritized observations. Separate normal-scale blockers from optional polish and future-visibility advice. Name the smallest change if a revision is necessary; no automatic broad regeneration. Scope approval to these supplied static variants and explicit review conditions, not production activation or the whole seed space. No version bump, remote changes or new code/assets in this review return.
