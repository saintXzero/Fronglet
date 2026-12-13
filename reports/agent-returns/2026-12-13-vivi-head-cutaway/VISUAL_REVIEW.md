# V2 head cutaway | visual review
## Decision
REVISE, not approve-for-owner-review. A is unchanged V2 whole-piece 45% opacity; B cuts furniture at exact eligible head texels while keeping body occlusion and other furniture pixels opaque. B is technically convincing, but the result trades the original washed-out character for a disembodied/sticker-like head in important bed poses. The issue is visual communication, not an allegation of bad geometry, pixel-color test failure or changed actor state.

## Primary evidence: actual 960×640 native pixels, zoom 1.45
Paths below are relative to Sam's input ZIP. Sheets use native-resolution crops (no resampling); A above B in motion sheets, A left B right in static sheets. Full unselected normal pair also included.
- `native/960x640/bed-front-normal-unselected-cutaway-b.png`: head is crisp and correctly brown, bed teal and opaque, but the head sits visually on the mattress with almost no visible shirt/legs. A's faded bed shows more of the character's shape at the expense of color and furniture readability. B's improvement is real, but not a pass against the agreed coherent-standing-occupant requirement.
- `native/960x640/house-normal-cutaway-b.png`: same issue in the unzoomed settlement context; other Frongs read as upright bodies, house occupant reads as a face in the bed.
- `native/960x640/bed-front-unselected-cutaway-b.png` (4.0): the opaque rim masks torso, visible head overlaps bedding, shadow sits on floor underneath. Confirms the normal-size issue; not just a close-up aesthetic objection.
- `native/1440x900/bed-front-normal-unselected-cutaway-b.png` and `bed-front-unselected-cutaway-b.png`: same visual result at larger viewport; resolution does not fix body continuity.
- `native/960x640/union-heads-cutaway-b.png`: multiple heads can be exposed but overlap reads as a cluster of heads on bedding. No rectangular transparent box apparent in reviewed samples.

## Real movement
The supplied routes use actual mock physics and interpolation per native-review.md. I reviewed ordered sample strips from all 12 movement groups at 960, three representative groups at 1440, plus adjacent 960 Ground-bed forward samples 11-1 through 13-2. This was sampled visual inspection, not continuous live playback or exhaustive visual review of 1,704 images.
- `native/960x640/walk-ground-bed-forward-09-1-cutaway-b.png` and `walk-ground-bed-close-forward-09-1-cutaway-b.png`: face remains sharp while head appears on bed with body masked. Close sequence 01-1 to 11-1 makes this repeated condition obvious.
- `native/960x640/walk-ground-bed-forward-11-2-cutaway-b.png` → `walk-ground-bed-forward-12-1-cutaway-b.png`: visible shirt returns quickly at the crossing. A also switches fade near the boundary; B does not demonstrate a consistently coherent standing silhouette through this transition. Do not infer measured flicker, timing or FPS from these stills.
- `native/960x640/walk-ground-bed-close-reverse-11-1-cutaway-b.png`: back of the head becomes isolated by bed as the torso is masked. At 13-1 and 14-2, head continues to read as a separate object on mattress.
- `native/960x640/walk-sun-bed-forward-09-1-cutaway-b.png`: brighter species remains recognizable, but selection outline/nearby actor make pose harder to judge. Night samples show correct dimmer palette, same head/body tradeoff. Selection marks and existing shadows are not new defects to remove.
- Chest sequences: sampled crossings largely look less problematic because chest is smaller; some selected Sun poses have body obscured by chest. No separate chest-specific revision requested.

## Acceptance matrix
| Criterion | Verdict |
|---|---|
| Face color under furniture | Pass in inspected samples; Sam reports 56,192 passing interior comparisons (not independently re-run) |
| Opaque furniture outside head | Pass in inspected samples |
| Standing silhouette at normal zoom | Fail: head appears attached to bedding, not body |
| No conspicuous rectangular mask | No rectangular hole seen; sticker/disembodied effect remains |
| Edge continuity, no halos | No obvious broad halo in samples; full temporal edge stability unverified |
| Movement transition | Revise: repeated head/body discontinuity; live flicker unverified |
| Sleep, nonoverlap, hall, fallback | Pass for verified controls |
| Architecture/materials | Prior V2 approval remains |
| Performance promotion | Pending, not approved |

## Independently checked evidence
1,735/1,735 payload SHA-256 and lengths; archive self-manifest excluded by design. 1,704/1,704 included native PNGs decoded RGBA and hashed against their capture manifest, sizes match. 417 matched A/B pairs per resolution; 180 pixel-identical and 237 different per resolution. Recorded state hash, picking signature, camera/zoom/time/day phase, world, selection, image size, and entire recorded Cutaway.Actors arrays match within each pair. These checks authenticate internal consistency, not live simulation execution. Full manifests also list omitted images; no claim to verify those. Both six-fallback sets match original pixels and restored A equals A. Seven static pairs per resolution (sleep close/normal, empty bed, hall, expansion, bed-behind unselected normal, chest-front unselected normal) are identical.

## Performance / tests (reported by Sam)
`native-review.md` and `measurements.json` report 998 core checks, 36 suites/867 assertions, 111 copied DB round-trips, 249 owner files unchanged, 24 actual-motion groups, 28,800 recorded paused renderer frames and 7,200 warmup frames. Six-actor medians A/B ms: 960 house 1.5173/1.5292, settlement 1.5315/1.5244; 1440 house 1.5037/1.5149, settlement 1.4874/1.4930. Managed draw medians 15,224 bytes both; warmed helper 0. No new performance tests performed by Vivi. Unattributed 6,928-byte inclusive allocation spike in one untimed 1440 frame (see HANDOVER). Earlier 960 timing blocks precede later diagnostic rejection; Sam states renderer/sampler unchanged and final images freshly captured. GPU/whole-frame/shared inference and moving stress gates remain open.

## Deliverable index
- `visuals/960x640-static.png`, `1440x900-static.png`: static comparisons with sleep and union controls.
- `visuals/960x640-bed-front-normal-unselected-{v2,cutaway-b}.png`: full native evidence.
- `visuals/960-ground-bed-boundary-adjacent.png`: adjacent normal movement.
- `visuals/960-*.png`: sampled strips for each of the 12 movement groups.
- `visuals/1440-*.png`: selected larger-view movement strips.

No new artwork or variant C, repository edits, runtime execution, merge, version bump or approval of default activation. Sam should preserve the current reversible experiment and relay this review to owner.
