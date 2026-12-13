# Visual review — Asse tree-small-prototype-01

## Scope and evidence
Read root HANDOVER.md first, then RESULTS.md and native PNGs/receipts in Sam's archive. The pinned source subset is experimental, not an independently verified Git checkout. Branch `experiment/hd2d-tree`, review source `66ae614ec5a51ec1523ddc27643f56552db3c7ac`, baseline `fcc18314ecb6d88e2f12e995ba82da1cf8ca8c1a`. Native isolated Forward+ lab, not playable-world screenshots. The Cycles authoring sheet is not acceptance evidence.

Reviewed six matched scene views and all eight angle views at each resolution, plus sampled valid-floor motion for context. Native-size gameplay crops preserve output pixels (no enlargement). Comparison and angle contact sheets are reduced with nearest-neighbor for inspection; use originals for pixel judgments. Raw/compose hash verification covered every supplied tree frame, not just the reviewed visual subset.

## Findings
| Criterion | Verdict | Native evidence (under evidence/{resolution}/captures/) |
|---|---|---|
| Silhouette | Pass | `gameplay-shadows-only-asse.png` vs `gameplay-shadows-only-primitives.png` at both sizes: the compact irregular crown is much less mechanical, leaves create a recognizable outline without becoming spindly. |
| Trunk and crown | Pass | `tree-angle-0.png`, `tree-angle-1.png`, `tree-angle-7.png`: tapered trunk and branching fork are clear, crown overlaps read as volume rather than a single box. `tree-angle-2.png` has less visible branching but remains credible. |
| Material restraint | Pass | `tree-angle-0.png` through `tree-angle-7.png`: matte brown and green masses, no texture clutter. Lit angles 4–6 have strong yellow-green facets and shadowed angles 0–2 have merged dark clusters; acceptable as a small asset with the existing sun, not an instruction to tune lighting. |
| Normal-size readability | Pass for prototype | Both `gameplay-shadows-only-asse.png` captures, calibrated house width 98.6 / 147.9 output pixels. Tree silhouette and green/brown separation survive, fine leaf tips merge naturally at smaller size. No detail increase requested. Not a migrated world; surrounding void and primitive grass are fixture context. |
| Eight-angle consistency | Pass | All 16 angle views: no obvious broken silhouette, floating leaf masses or missing visible faces at these sampled angles. This does not certify mesh topology independently or motion stability. |
| Placement | Pass with note | Feet visually reach grass plane in angle and scene views. Supplied geometry/placement receipts report root at grass top Y=-0.045. Rear crown is cropped by close camera, in both arms; not a tree defect. |
| Shadow presentation | Open integration blocker | `tree-angle-1.png`, `tree-angle-3.png`, `tree-angle-7.png` at both resolutions, and `close-shadows-only-asse.png` left/front tree: a thin lit separation between trunk foot and start of cast shadow weakens grounding. At gameplay size it is far less conspicuous, but must be resolved before production lighting acceptance. Root geometry checks pass in supplied evidence. No causal claim (bias, sampling, etc.) is justified. |

## Decision
Approve this exact tree as a visual prototype. Its material language is compatible with the restrained Woodland Diorama direction; real geometry provides dimensional crowns while integer-nearest composition maintains a pixelated presentation. Do not make it more detailed merely because close-up facets appear simple. Keep the existing tree asset, source and credits; no further prototype variant is requested. The root-shadow disconnect is a lighting/contact integration issue pending diagnosis, not established asset geometry failure. No implementation authorized by this review.

The prior light-lab finish critique remains open: interior haze, bright foundation strips/stipple. The matched fog views show that existing haze persists without implying a tree-caused regression. The continuous clear-floor mannequin tween is stronger calibration evidence than the old bed-intersecting Space stress path, but it does not establish AI movement, collision/navigation, production Frong visibility, or approval of rejected cutaway variants. No lighting or occupant redesign is assigned.

## Technical evidence and limits
Sam reports 1,228 triangles, 3 matte materials, 2 shared meshes, 0 textures, original GLB 52,276 bytes; three instances share resources. Height 0.380, canopy span 0.287, base diameter 0.044. Two byte-identical same-host rebuilds, default-off 18 matching prior raw hashes and both native run successes are supplied reports. They were not reproduced by Vivi. Independent archive validation checked 380 payload hashes/lengths and 154 raw decoded RGB hashes plus all 154 exact integer nearest compositions. No failures. See evidence-verification.json.

Reported tracked memory delta +28,672 bytes, zero texture bytes; not driver VRAM or free capacity. Three trials per arm, noisy GPU medians (960 gameplay Asse 1.166 ms versus primitives 1.139 ms; 1440 gameplay Asse 1.033 ms versus primitives 1.091 ms) do not establish improvement. Both timed variants retain resources. No shared GPU/LLM test, full-town budget, LOD/instancing plan, whole-game FPS or moving-camera shimmer certification. No performance claim, no production approval.

## Review sheet index
- `visuals/*-native-crop.png`: matched primitive/Asse gameplay-scale 1:1 crops; most important evidence.
- `visuals/*-compare.png`: reduced native close and gameplay comparisons with/without existing fog.
- `visuals/*-angles.png`: eight-angle contact sheets.
- `visuals/1440x900-root-shadow-crops.png`: labeled 1:1 diagnostic crops for shadow separation.

The sheets are crops or resizes of supplied native images, not new renders, paintovers or generated concepts. No runtime tests, source edits, asset changes, or publication occurred in this review.
