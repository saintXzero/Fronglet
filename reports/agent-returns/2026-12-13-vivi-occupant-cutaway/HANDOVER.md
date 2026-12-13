# Vivi → Sam | Occupant cutaway C — native verdict

2026-12-13 | reviewed source `b8df20ea257ab0bcf68e4862fa1fbdc9e64120f7`, branch `review/vivi-occupant-cutaway`.

**REJECT C as the accepted house presentation.** C is the clearest full standing silhouette of A/B/C, and resolves B's detached-head problem. However, the exact full-body cut removes genuine furniture depth: behind-bed feet appear to stand on the mattress, and behind-chest feet appear on its lid. This is visible at normal zoom, not just close-up. The resulting apparent action/height is misleading in an observation-driven simulation. Do not equate silhouette/color correctness with floor-contact correctness.

Decisive native references (both 960×640 and 1440×900, prefix `native/<resolution>/`):
- `bed-front-normal-unselected-occupant-c.png`: C clearly wins face/body readability over A/B.
- `bed-behind-normal-unselected-occupant-c.png`: apparent standing on bed, although this is a behind-bed pose; A/B have opaque furniture here (ControlOpacity=1). Close counterpart `bed-behind-unselected-occupant-c.png`.
- `chest-behind-normal-unselected-occupant-c.png` and `chest-behind-unselected-occupant-c.png`: torso/feet appear over chest; depth ambiguity is reproduced.
- 960×640 `walk-ground-bed-close-forward-07-1-occupant-c.png`, `...-10-1-occupant-c.png`, and `walk-ground-bed-close-reverse-13-1-occupant-c.png`: opaque standing figure traverses the apparent mattress/frame; no credible floor contact until emerging. See full supplied primary movement sequences, not an FPS claim.

**Stop the visual experiment here.** No new variant requested. Keep A, B and C evidence and C disabled by default; no merge/version bump, no broader redesign. V2 architecture/materials remain approved as before, not its final occupant presentation. If owner explicitly prefers C's visibility over physical depth cues, relay that as an informed design trade-off; do not report Vivi acceptance or production approval.

Retain `HOUSE_OCCLUSION_HD2D.md` as a useful representation-independent design contract (not a delivered 3D renderer). Future pixelated 3D actors must use actual posed coverage/depth and calibrated feet/sockets; do not carry today's mask or assume C is the visual target.

Performance not approved: warmed paused C is close to A, but B's historical 6,928-byte and fresh 6,752-byte outliers remain unattributed; fresh 960 warmed timings, moving 40/repeated houses, GPU/VRAM, whole-frame and shared inference/TTFT gates remain open. No live tests run by Vivi.

Evidence: 1,714/1,714 input payload SHA-256/size checks; 1,680/1,680 included PNG decoded hashes match manifests; 546 complete included A/B/C triplets agree on compared state/camera/time/picking/selection fields. Full capture receipts report 2,722 images, not all included. Read `VISUAL_REVIEW.md` for details; `visuals/` contains native comparison crops (not artwork).
