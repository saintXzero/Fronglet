# Vivi occupant C verdict — rejected and stopped

2026-12-13. **REJECT C as the accepted house presentation.** Reviewed source is `b8df20ea257ab0bcf68e4862fa1fbdc9e64120f7` on isolated `review/vivi-occupant-cutaway`. C remains disabled by default; A/B/C code and evidence are retained. No variant D, merge, version bump, production promotion or further visual implementation is started by this intake.

## Why it fails

C restores full standing-body readability and resolves B's detached head. However, its furniture holes erase real depth cues: behind-bed feet appear to stand on the mattress, and behind-chest feet appear on the lid. Both normal-resolution evidence and ordered movement samples show the ambiguity. Correct silhouette and color do not establish credible floor contact or apparent action.

Sam inspected Vivi's normal-view and close comparison sheets and agrees that this is a blocking presentation tradeoff for an observation-driven simulation. This is image inspection, not a fresh runtime or collision diagnosis. A's ghosting and B's fragmented shape remain unresolved controls; neither receives new approval.

V2 architecture, materials and shared-source house geometry retain their prior scoped approval. The occupant presentation does not. No sprite, coordinate, furniture-height, sorting, lighting or gameplay change is made to disguise the issue.

## Reinforced owner vision

The owner clarified the intended destination after this return: a lightly pixelated world with convincing 3D depth, house shadows, sunlight shafts over buildings and rays entering through windows, in the HD2D direction. **Frongs must eventually be real 3D characters rendered with a pixelated filter.** This supersedes the earlier description of 3D Frongs as merely optional.

[Owner direction](../docs/OWNER_DIRECTION.md) and [the retained HD2D contract](agent-briefs/2026-12-13/occupant-hd2d-contract.md) record that target. The future world, buildings and actors need consistent camera/feet/sockets, posed depth, lighting and controlled pixel rendering. Today's 23×26 masks remain current-sprite adapters, not the future 3D model/filter implementation or accepted visual target. This direction does not make C approved or deliver a runtime renderer migration.

## Archived evidence

Read [Vivi's HANDOVER](agent-returns/2026-12-13-vivi-occupant-cutaway/HANDOVER.md), [full review](agent-returns/2026-12-13-vivi-occupant-cutaway/VISUAL_REVIEW.md), [independent verification](agent-returns/2026-12-13-vivi-occupant-cutaway/evidence-verification.json) and [local intake receipt](agent-returns/2026-12-13-vivi-occupant-cutaway/intake-receipt.json). The supplied sheets are native crops/strips, not new concept art or new game captures.

Vivi reports 1,714 input payload SHA/size checks, 1,680 included PNG decoded-hash checks and 546 complete included A/B/C triplets matching the compared state/camera/time/picking/selection fields. Her visual review is targeted, not exhaustive inspection of every image. The full raw receipts report 2,722 captures; the omitted images were not independently checked by Vivi. Her pixel-equal control findings cover 12 triplets across both resolutions, including sleep, empty bed, chest-front, expansion and full hall.

Sam checks archive CRC, exact extracted bytes, source identity/status and report consistency in this documentation-only intake. Previous 998-core/867-assertion/native results remain historical; no new game, save, model or performance test is claimed. Vivi ran no live tests.

## Remaining gates

Performance is unapproved. Historical 6,928-byte and fresh 6,752-byte untimed B allocations remain unattributed; the latter is narrowed only to sweep/submission, with collection zero. Warmed C samples do not explain either spike. Fresh 960 warmed timings, moving-40/repeated-house, whole-frame/GPU/VRAM and shared-inference/TTFT gates remain open before any future promotion.

No new external-agent assignment is issued. An owner choice favoring C's visibility over physical depth would need to be recorded as that explicit tradeoff, not Vivi acceptance. Current intake preserves the rejected experiment, updates the direction and stops implementation.
