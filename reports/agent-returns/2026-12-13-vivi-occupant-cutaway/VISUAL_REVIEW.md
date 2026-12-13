# Visual review — C full occupant silhouette

## Scope and evidence
Read Sam's HANDOVER, native-review, measurement receipts, both capture manifests, inclusion index, HD2D contract and cutaway implementation. Source is the supplied packet, not independently fetched Git. Evidence is mock seed 4317 native Godot captures, v0.03.5, 960×640 / 1440×900, default-off C. Prior V2 material/architecture approval remains distinct. Review prioritized the native 960×640 1.45 view, close views (4.0 fixture), selected/unselected poses, both directions, chest, Sun, night and union. Visual inspection is targeted, not a claim that every one of the 1,680 included PNGs was manually reviewed; all included decoded hashes were checked.

A = V2 45% whole-piece fade where eligible; B = semantic head cut; C = final sprite opaque silhouette cut. In supplied source `CollectFurnitureHeads` filters living non-sleeping occupants within the house and behind the piece by depth, then selects `OccupantRows` for C. `DrawHeadCutawayFurniture` draws texture-region complement slices, not an actor redraw. That preserves color but intentionally removes normal occlusion. C also affects body-only intersections where A does not fade.

## Verdict by criterion

| Criterion | Judgment |
|---|---|
| 960×640 / 1.45 face/body readability | Pass, materially better than A/B |
| Detached head in former B failure poses | Resolved in C |
| Floor contact and physical depth | Fail; apparent standing on bed/chest |
| Furniture material and surrounding opacity | Pass outside silhouette; local depth cue lost |
| Eight-direction / species / night identity | Pass in inspected examples |
| Boundary transition | Full silhouette remains visible, but apparent traversal of furniture is unacceptable; no measured shimmer/FPS claim |
| Sleeping and unaffected control poses | Pass pixel equality checks below |
| Architecture/materials | Prior V2 approval remains |
| Performance and production | Open, not approved |

## Exact visual findings

Paths below relative to `native/<resolution>/`; paired names use suffixes `-v2.png`, `-cutaway-b.png`, `-occupant-c.png`.

1. **Bed-front unselected**, `bed-front-normal-unselected`, both sizes. A looks ghosted, B looks like a head on the bedding, C restores torso, feet and face color. At close zoom `bed-front-unselected`, C still reads clearly as a standing Frong near the edge. This is a real improvement, not enough to clear other poses.
2. **Body-only behind-bed**, `bed-behind-normal-unselected` and `bed-behind-unselected` at both sizes. C's feet sit visually on the teal mattress at both native normal sizes. A/B leave that bed opaque; the apparent foot-height error is new with C. At normal zoom a viewer cannot infer the cutaway intent. The manifest confirms no selection in the primary normal pose and C's bed ControlOpacity=1, 13 slices. This is not a request to change actor coordinates or furniture heights.
3. **Behind chest**, `chest-behind-normal-unselected` / `chest-behind-unselected` at both sizes. C restores legs across the front/top of the small chest; its apparent position is on the lid rather than behind. The normal pose has C crate ControlOpacity=1 and 15 total slices. The `chest-front-normal-unselected` control is unchanged, so this is not a global palette or sprite defect.
4. **Real Ground bed walk**, 960×640 `walk-ground-bed-close-forward-01-1`, `07-1`, `10-1`, `13-1`, and `walk-ground-bed-close-reverse-10-1`, `13-1`. The face and torso are continuous, but the opaque actor tracks through the mattress silhouette, as though walking on bedding or projected onto it, then appears grounded on the floor when clearing the edge. Normal sequences show the same loss of depth at 1.45 (e.g. `walk-ground-bed-forward-07-1`, `walk-ground-bed-reverse-13-1`). In contrast A keeps a larger furniture ghost cue but loses character contrast; B preserves furniture but fragments character. Neither control is newly approved. Sample sequences are not proof of actual gameplay collision or a renderer movement bug. The issue is the presentation of the supplied poses.
5. **Chest, Sun, night and unions.** Inspect the 960 normal movement sheets 10–17 (e.g. `walk-ground-chest-forward-05-1`, `walk-sun-chest-reverse-05-1`, `walk-sun-bed-forward-05-1`, `walk-night-sun-bed-forward-05-1`). C retains the blue/teal torso and day/night color distinction while exhibiting the same overlay-like overlap. `night-bed-front-close` also retains visible bodies; no tint redesign requested. `union-heads` shows stronger coherence where actors overlap the bed; overlapping figures and unchanged overhead indicators can still make individual silhouettes difficult to distinguish. No independent complete union animation claim. All eight `direction-normal-0` through `direction-normal-7` at 960 retain intended orientation in inspected crops. Selected poses retain their pre-existing outlines and markers; do not remove those to improve appearance.
6. **Controls.** Independent decoded hashes confirm equality across A/B/C for sleeping normal/close, empty-bed, chest-front-normal-unselected, after-expansion and town-hall-occupied at both resolutions (12 triplets). This does not certify every interaction or fallback at runtime.

The depth defect is visually blocking even though the geometry and covered-color probes can pass. C's implementation is a useful diagnostic proof, not an appropriate final visual presentation without owner acceptance of the trade-off. Stop here as requested. Do not commission D or prescribe another design change.

## Future HD2D
The supplied contract correctly distinguishes authoritative simulation/input from transient visual coverage. Keep the 23×26 rows as a current sprite adapter only. For a future 3D actor use pose-aligned coverage and depth, calibrated feet and camera, shared furniture/bed sockets and controlled pixel quantization. No mesh/rig or runtime 3D implementation in the packet, and no implication that exact full-silhouette holes should replace normal depth testing.

## Validation and measurements
Independently checked archive bytes and decoded pixel hashes for included payloads. Complete included triplets: 268 at 960 and 278 at 1440; StateHash, PickSignature, Camera, Zoom, Time, DayPhase, SelectedActor and SelectedBuilding match across each. Sam's receipts report 802 total matching triplets, 24 actual fixed-step motion groups, 80,752 interior color probes, 998 core checks, 36 suites/867 assertions and 95 geometry cases. These are reported results, not tests re-run by Vivi. Packet includes 825 and 855 PNGs respectively; omitted raw frames cannot be independently visually reviewed/hashed here.

Paused 1440 six-actor CPU canvas median A/B/C: house 1.4771/1.4863/1.4841 ms; settlement 1.4595/1.4675/1.4714 ms. Median p95 A/C: house 1.5818/1.5906; settlement 1.5538/1.5752 ms. C slices 32 vs B 21 at house, 5 vs B 2 at settlement. C wider-view workload has body-only overlap B does not. Warm cutaway bytes zero, total managed draw median 15,232 each; raw CPU cache 582,400 bytes excluding overhead, not VRAM. Fresh 6,752-byte B frame `native/1440x900/walk-sun-chest-forward-07-2-cutaway-b.png`, collection 0, sweep/submission 6,752; prior 6,928-byte B spike still unresolved. Timing confounds reported by Sam (desktop activity/helper overlap); no FPS/GPU/live capacity or clean-room claim. No fresh warmed 960 timing. Preserve moving 40/repeated-house, expansion, GPU/VRAM/whole-frame and concurrent inference gates before promotion.

## Visual evidence guide
All images in `visuals/` are crops or full-size strips of supplied native PNGs, not generated concept art. No interpolation/scaling; view at 100% for native pixels. 01 full frames, 02/03 normal, 04/18 close, 05–08 primary Ground bed sequences (every included primary frame), 09 directions, 10–17 supplemental sequences (all included samples, raw sequence may be sampled per inclusion index), 19 union. Static rows and motion groups use A/B/C order; in motion sheets each labeled column contains A top, B middle, C bottom. The crop may omit adjacent actors/markers outside its bounds; original archive viewer is authoritative. Motion sheets are ordered images, not frame-rate playback.
