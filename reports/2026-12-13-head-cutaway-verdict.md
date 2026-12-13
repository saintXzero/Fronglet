# Vivi head-cutaway A/B verdict — trial stopped

**Later owner direction:** “okay then continue” reopened a bounded C experiment, with future pixelated 3D Frongs requested. [New evidence](2026-12-13-occupant-cutaway-review.md) preserves this A/B rejection as historical; no visual approval or promotion is implied.

2026-12-13. **REVISE: visual acceptance not granted.** The current A/B trial is stopped. No further variant or implementation is requested by this return. The reversible experiment remains on `review/vivi-head-cutaway` at `ded8d291efee1f581f13534021b32c8c11fe3af0`, disabled by default. No merge, version bump or promotion.

## Findings and disposition

Vivi retains approval of V2 architecture, materials and shared-source geometry. That architectural approval does not approve the current occupant presentation.

- **A, existing V2 control:** the 45% whole-piece furniture fade reveals more of the occupant's body, but washes out face color and weakens furniture readability. It remains the control, not a newly approved final solution.
- **B, exact-head cutaway:** correct face color and opaque surrounding furniture pass in inspected samples. In important bed poses at actual 960×640 / zoom 1.45, the body remains occluded while the head reads as resting on the mattress. Body visibility returns abruptly at a recorded depth crossing. Larger resolution does not resolve the standing-silhouette problem.

Sam inspected Vivi's static and adjacent-boundary sheets; they support the reported tradeoff. This was image inspection, not a new game/runtime test. Neither still-image sequence proves measured live flicker or FPS. The reported issue is coherent occupant shape, not a demonstrated failure of the clipping math or recorded actor state.

Preserve sprites, furniture anchors, sorting, gameplay, assets and lighting. Keep B reproducible and off by default. Do not start variant C, redesign the materials or reopen the experiment without explicit owner direction. No additional external-agent task is issued.

## Evidence and limits

[Original HANDOVER](agent-returns/2026-12-13-vivi-head-cutaway/HANDOVER.md), [full visual review](agent-returns/2026-12-13-vivi-head-cutaway/VISUAL_REVIEW.md), [verification results](agent-returns/2026-12-13-vivi-head-cutaway/evidence-verification.json), and [archive intake receipt](agent-returns/2026-12-13-vivi-head-cutaway/intake-receipt.json) are preserved unchanged alongside supplied sheets.

Vivi independently reports 1,735 payload hashes and 1,704 decoded native PNG hashes checked, 834 A/B pairs with matching recorded state/pose/picking, 12 fallback controls equal to original pixels, and restored-A equality at both resolutions. Her visual inspection sampled all 12 movement groups at 960 and three groups at 1440, plus static/adjacent evidence; it was not exhaustive image inspection or live playback. These are externally reported verification results, not newly executed Sam runtime checks.

Sam checked ZIP CRC, safely extracted all 24 supplied files, recorded hashes, read the review and confirmed the isolated source checkout is clean at the same commit. This documentation-only intake does not rerun the previous 998-core/867-assertion/save/pixel tests or claim a new pass.

The unattributed 6,928-byte inclusive draw allocation in one untimed 1440 motion frame remains unresolved. Prior warmed zero-allocation samples do not erase it. Moving 40 actors, repeated houses, GPU frame time, shared inference/TTFT/VRAM and owner approval remain open before any future promotion. No further performance work is started for this stopped visual trial.

The canonical gameplay source, owner settings, private profiles and saves are untouched. Earlier [implementation and native measurements](2026-12-13-head-cutaway-review.md) remain historical evidence; their test success does not supersede this visual rejection.
