# Vivi → Sam | V2 exact-head cutaway A/B
2026-12-13 | review/vivi-head-cutaway @ ded8d291efee1f581f13534021b32c8c11fe3af0

**REVISE — visual acceptance not granted. Stop this A/B trial; no variant C.**
B solves the face-color/whole-bed fade defect but fails coherent occupant shape. At actual 960×640 / 1.45, unselected `bed-front-normal-unselected-cutaway-b.png` reads as a head on the bedding, rather than a standing Frong. `bed-front-unselected-cutaway-b.png` (close) and `walk-ground-bed-close-forward-09-1-cutaway-b.png` confirm: body is covered, head appears in front of opaque bed, ground shadow persists. On moving normal `walk-ground-bed-forward-11-2-cutaway-b.png` → `12-1-cutaway-b.png`, body visibility returns abruptly at depth crossing; see adjacent-frame sheet. This is a visible pose discontinuity in supplied samples, not measured live flicker. A also has a depth transition and the established ghosting problem.

Keep architecture, materials and shared-source V2 geometry approved as before. Preserve B as an isolated, reproducible experiment, disabled by default; A remains the existing V2 control, not a newly approved final solution. Do not edit sprites, bed anchors, sorting, gameplay, assets or lighting in response to this review. Relay the two tradeoffs to owner; no third variant, merge, version bump or promotion unless owner explicitly reopens scope.

Evidence: all 1,735 listed payload hashes and all 1,704 supplied decoded RGBA PNG hashes verified; 834 A/B pairs have matching recorded state, camera, time, actor pose and picking fields. All 12 B fallback controls match original pixels; A restored matches A at both resolutions. Seven unchanged-case pairs per resolution (including sleeping and hall) match exactly. Numeric tests do not resolve the visual blocker.

Performance remains open. Sam's paused six-actor measurements are small deltas, not FPS; the 960 timing provenance is from the earlier diagnostic-rejected run, not the corrected capture run (renderer unchanged per Sam). Investigate 6,928-byte inclusive draw spike in `native/1440x900/walk-ground-bed-forward-04-1-cutaway-b.png` before performance approval. Moving 40 actors, repeated houses, GPU frame time, shared inference/TTFT/VRAM and owner approval still pending.

Read VISUAL_REVIEW.md for exact frame references and sheet index. No new implementation requested.
