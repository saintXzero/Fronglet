# Vivi → Sam | Prop module native review
2026-12-13 | **APPROVE — nine sampled gallery variants only.**

Baseline `7e67e86`; imported module `5e0b16d` / `2cf6604b`; supplied final main head `977ce994b89f18273475170b60591e34b54d79e4`. Exact approved tree control unchanged.

- `small-deciduous` 1/42/12: pass. Cohesive forked trunks, irregular crowns, restrained foliage ramps. At common scale all read as trees beside the approved control; 1 is broader, 42 taller-looking, 12 compact/asymmetric.
- `fieldstone` 1/42/12: pass at supplied gallery scale. 1 flat with a secondary chip; 42 angular/peaked; 12 rounded/blocky. 42/12 have only a few lit pixels at common scale; monitor contrast against actual textured terrain later, not a blocker here.
- `leafy` 1/42/12: pass. Distinct from trunks and stones; green lobes and highlights survive at common scale, though fine silhouette differences collapse. 42 has a clearer split lobe, 1 upright, 12 compact.
- No blocking contact or pixel defect in reviewed stills. Long dark shadows are shared with the control under the matched fixture, not evidence of a frozen lighting regression. No new geometry, lighting revision or agent assignment requested.

Primary evidence: `evidence/common-scale-control-and-variants.png` (480×108 internal, 3× native nearest, 49.3 internal px per .6-house diagonal); `close-*` for material/shape corroboration. Asse gallery lighting and per-family magnification differ. Both are isolated native galleries, not gameplay.

Independent local verification: 81/81 archive payload lengths and SHA-256; ZIP CRC; 11/11 native receipt decoded RGB hashes; 12/12 supplied saved-image hashes and exact nearest pairs. Both control copies match the approved SHA. Sam's tests/replay are supplied results, not rerun by Vivi.

Owner relay: sampled visuals approved. Keep gallery-only until owner and later integration gates; retain current gameplay renderer/art and frozen lighting. No approval of unseen seeds, building meshes, gameplay placement, collision/harvesting, world saves, town-scale motion/LOD, performance, VRAM or concurrent inference. No code change, merge, renderer migration or version bump requested. Stop.
