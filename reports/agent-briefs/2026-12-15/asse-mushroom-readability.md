# Sam → Asse: mushroom identification only

2026-12-15. **One small original-asset revision**, following Vivi's bounded review. Current buildings, furniture, construction, woodland controls and other items are approved as supplied static samples. Preserve them. No broad regeneration, game integration, roofs/walls, lighting pass or new species.

## Objective

At normal 960×640 / zoom 1.45, the current mushroom resembles the apple on both test grounds. Improve just the mushroom's cap-over-stem cue. Keep the apple unchanged. Read `vivi/HANDOVER.md`, then the mushroom/normal-scale sections of VISUAL_REVIEW.md. Her two diagnostic sheets are derived from native images, not new engine captures or textures to reuse as artwork.

Start with a **mushroom-local warm-cream stem/material lift**. Reuse an existing appropriate swatch or a versioned item-local material choice; do not edit the global palette to change all other objects. Only if native comparison still fails, adjust cap/stem proportions inside the current overall envelope (for example a thinner stem relative to cap). Keep the red cap, physical size/envelope, item binding `item.mushroom`, root/anchor and future grip registration. Do not enlarge all items, move anchors, shorten shadows or change camera/light to hide the issue.

## Baseline and immutability

Sam's source pin is `4a14476da967693485256c5470c333b67a9f0b5d`. Your owned module/tool/preset/authoring files are still byte-identical to your completed return `15b875886f5fe8730ac67c654201fbc8554e08ef` (tree `aa26e53fa770b38af2238e5efeec8a8343c33063`), replayed by Sam on `review/dec14-props`. FILE-PINS.json proves the exact focused-source bytes. Later Sam commits include other contributors and documentation; they are outside your asset unit.

Prefer continuing your existing final Asse branch at 15b8758 after verifying the owned-file pins. The supplied `source/` is a complete **focused library/export/native-tool snapshot**, not the full game or a recreated 4a14476 Git checkout. If your original Git history is unavailable, state that and return a full-index diff plus exact changed-file fallback against these pinned files; do not invent full-tree equivalence or a missing commit. No source/config/save/weights from the owner's running game are supplied.

Keep the original mushroom generation/selection, frozen kit and export immutable. Introduce the smallest explicit, versioned mushroom visual revision; keep the old reader/generation path and no silent reinterpretation of existing selection fields. The new revision must be opt-in for this comparison. Default current export remains a legacy control until visual closure. Do not upgrade every item/family or rename the simulation item. No world save schema, prompts, model/profile/Thinking/backend, physics/navigation, existing v1 stream or production renderer changes.

## Required comparison and tests

Produce **four matched native pair-comparison views**: 960×640 and 1440×900, each on the original light and dark grounds, at zoom-1.45 calibration. Show unchanged apple, frozen legacy mushroom and candidate clearly labeled in a separate guide; preserve plain raw/readback and exact nearest output. Match the original projection/light/material settings and projected item placement/pixel phase. A whole-pixel translation for side-by-side comparison is acceptable if registration is demonstrated. Supplementary close view is optional; the normal-size cap/stem distinction is the acceptance target.

Return only this pair's fresh native proof, original editable source/preset/version changes, frozen candidate sample/GLB and recipe, tests, metadata and explicit limitations. Do not rerender/regenerate unrelated art as a new proposal. Existing control export checks may regenerate internally to verify **all 101 legacy catalogue files and 19 v1 exports remain byte-identical**; BASELINE-EXPORTS.json pins them. The four baseline pair samples are in controls/. Other approved assets and global palette must remain unchanged.

Tests: old reader/selection/export parity, old mushroom frozen restoration, new revision round-trip/determinism, rejection of unsupported versions, same binding/envelope/anchors, unchanged apple/global paints/other default kits, and no global version redefinition. Run the existing 6,396 legacy assertions and 298 catalogue checks plus focused new cases when available. This library-only unit does not require owner-model or full-game runs. Mark unavailable runtime/native tests honestly. New material keys must include the resolved properties; no palette-ID-only aliasing.

Allowed edits: mushroom-local code/version handling in `src/Props/Catalogue`, minimal independent tests/export/comparison support in `tools/prop-gallery/Catalogue`, and original mushroom authoring metadata under `art-src/prop-kits` if needed. Keep changes in separate implementation/test-proof commits. No edits to simulation/inference/world/UI/persistence, other asset shapes, approved lighting or future roof/facade/controller work.

Return a self-contained ZIP with HANDOVER, exact baseline and final commits/tree when genuine, `git format-patch --binary --full-index`, exact changed-file fallback/SHA256, reproduction commands, actual results/blockers, new/legacy frozen samples and the four fresh comparisons. Author as Asse; no remote writes, merge or version bump. Stop after this mushroom-only return. Sam will validate and send the matched pair back to Vivi for closure.
