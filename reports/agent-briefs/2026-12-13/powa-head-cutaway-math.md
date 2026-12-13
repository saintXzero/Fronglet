# Sam to Powa — one short, difficult clipping unit

2026-12-13. **Powa is the owner's separate external chat.** The owner relays this package and your return. Do not start local agents, contact other agents or write remotely. Keep this task small; your reasoning budget is shared with Sam's.

Read `vivi/HANDOVER.md` first. The approved experiment has exactly two arms: A is currentV2's whole-furniture45% fade when the existing five-point test triggers; B removes only furniture coverage at actual opaque standing-head silhouettes and keeps the remaining furniture opaque. Materials and all simulation/interaction contracts stay unchanged. No third variant, merge, bump or runtime3D migration.

## Your bounded implementation

Deliver **only an engine-independent, allocation-free clipping helper and focused tests**, plus at most a short integration note. Sam owns sprite-mask extraction, Godot integration, actual walking/capture fixtures, native pixel validation and renderer measurements. Do not rewrite the game renderer or implement Rese2's separate gameplay research.

Exact source baseline: `review/vivi-head-cutaway` at `511450a8d5cef7fb1499a4b0d51ad00401ba830a`, tree `5d1c71a3f803672aa23d0acc45cf4db6c244ba07`. This is the existing reviewed house source. The new branch has no code changes yet. Public Git may lag; the supplied source excerpts are exact Git blobs. They are not a complete checkout or a fabricated Git baseline. Return a standalone changed-file patch/diff, exact files and hashes; do not claim a full-tree replay without the full repository.

Suggested file: `src/World/HouseHeadClipGeometry.cs`, pureC# with no Godot dependency. A small standalone console test or linked test file is acceptable. Aim for roughly150–250 readable implementation lines rather than a general graphics framework; correctness takes precedence over a line target. No new runtime package dependency.

## Inputs and output

- Furniture destination rectangle in projected canvas coordinates; the atlas maps1 source texel to1 projected canvas unit. Source-crop origin is separate metadata supplied by the renderer.
- Up to40 eligible head descriptors initially, with an explicit configured maximum. Each supplies its exact drawn floating-point destination rectangle and23x26 semantic head row bitsets. The helper does not decide eligibility or read textures.
- Head rows represent actual opaque head pixels only; feet, shirt, arms, held food and selection outline are excluded. Both species, all directions/expressions, juvenile scaling, breath, room offset and pickup/lift are caller responsibilities. Do not replace these masks with circles, rectangles or five sample points.
- Return/stream the rectangle complement of the union of all head support, clipped to the furniture rectangle. A caller draws those visible furniture slices with the original atlas/tint, preserving sort order. Alpha outside cuts is1, inside cuts0; source alpha still controls transparent furniture texels.

One viable design is a reusable workspace: collect head descriptors, sort/deduplicate projectedY row boundaries, and for each horizontal band merge head-run X intervals and expose their complement. Use fixed preallocated arrays and value types/Spans; do not allocate arrays, iterator objects, closures, boxed comparers or textures during rendering. Check all capacities/finite bounds before a caller emits any partial draw. Do not silently drop extra heads or return a partial union. Support clearing/reusing the workspace across frames and bed/chest pieces.

**Critical:** split at the exact floating-point actor texel boundaries. Rounding the head to whole furniture pixels creates halos and inaccurate holes at fractional placement/scale. Maintain half-open coverage and shared edges; do not pad or dilate. Include overlap of multiple heads, disjoint row runs and fractional/narrow slices. Source mapping for each visible slice is `sourceCropOrigin + (sliceDestination - furnitureDestinationOrigin)` with unchanged1:1 scale. Godot subregion UV clamping may alter texel sampling on narrow slices: verify any API-specific advice against the installed4.7.2 engine/official source and label native acceptance pending. Do not change materials to hide sampling faults.

## Existing caller constraints to inspect

`HouseKitPresentation.cs::HouseFurnitureOpacity` is the unchanged A control. B keeps its standing/alive/non-sleeping/in-house and raw pose-depth eligibility; actual silhouette intersection replaces the coarse coverage probe for B. Held actors sort last, so a cache populated only while drawing earlier actors can miss their bounds; do not silently change eligibility to work around that. Caller must resolve shared actual sprite geometry once before drawing, without duplicating per-frame interpolated-key allocations.

`PixelWorld.cs::DrawFrong` determines23x26 texture, expression/walk frame, life scale, breath, lift and room offset. `PixelArt.cs::Frong` paints semantic head before feet/arms/food; raised arms and food can overwrite rows14–16. Head extraction must account for later overwrites and mirroring without modifying any sprite pixels or creating a new permanent asset channel. You need not implement that extraction in this unit; flag integration traps concisely.

## Acceptance you can execute independently

Use a separate scalar point-in-mask oracle, not the helper's own merging logic, to verify visible-complement coverage across fractional translations/nonuniform scaling. Include touching edges, empty/no heads, fully covered bands, holes/disjoint runs, overlapping/disjoint heads, reversed input order, repeated reuse, outside-only masks,40-head unions and invalid/capacity inputs. Verify no overlaps/gaps in emitted visible slices except the intended union, no source-UV translation drift and deterministic output. Warm caches before a repeated `GC.GetAllocatedBytesForCurrentThread` check and require zero helper allocations. Keep tests focused on geometry; do not claim they prove actual GPU sampling or visual quality.

Return `HANDOVER.md`, helper/test files, a diff, SHA256 manifest, exact test command/results and all unavailable tests. If .NET/Godot is absent, say so plainly and provide reproducible commands. No owner settings, private saves, model changes, weights, images or broader game work. Stop after this unit. Sam will integrate and test native A/B movement in the original project after the owner relays your return.
