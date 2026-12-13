# Native visual review — generated woodland props

**Verdict:** APPROVE the nine sampled variants as isolated gallery artwork. No revision blocker identified. This is not a production or seed-space certification.

## Evidence and method

Read Sam's root HANDOVER.md first, then RESULTS.md and the Asse provenance. Reviewed all ten matched close views (control plus nine variants), both common-scale scenes, and the nine-panel native gallery. Source frame names below are relative to the incoming `evidence/` folder. The returned visuals preserve native panel pixels; captions are outside them. Raw common scale is 480×108, composed by the engine to 1440×324 at exact 3× nearest. Density is 49.3 internal pixels per diagonal .6 house footprint. Close views are 192×144 internal / 576×432 output; trees share a camera with the control, and stones and bushes have their own fixed family magnification. This means close family sizes cannot be compared directly. Asse's original gallery uses different fixture lighting. Neither scene is a gameplay capture, nor a 960×640 gameplay acceptance test.

## 1. Primary common-scale judgement

`common-scale-control-and-variants.png`: the four trees read first as trees, the stones as small grey/tan angular objects, and bushes as low green foliage. The visual hierarchy is appropriate: tall crown and trunk, low neutral stone, low clustered foliage. The three tree variants resemble the approved control without being copies. Small rocks and bushes retain a basic material distinction but not every individual facet; that is expected at this density. The elongated shadows contribute to the silhouettes but also occupy considerably more pixels than the small props under this lighting. The common scene is sparse; it cannot establish readability against densely textured grass, items or actors.

`scale-3x.png`: the brighter Asse fixture corroborates recognizable families and small-prop color separation. It is not a direct lighting A/B or a reason to alter the frozen finish.

## 2. Family and seed decisions

| Family / seed | Common-scale impression | Close corroboration | Verdict |
|---|---|---|---|
| `small-deciduous` 1 | Broader, lower crown; obvious trunk | `close-small-deciduous-1.png`: forked trunk, staggered leaf masses, flatter crown cap | Approve |
| `small-deciduous` 42 | Slightly taller-looking, full crown | `close-small-deciduous-42.png`: stronger upright volume, coherent branch structure | Approve |
| `small-deciduous` 12 | Compact, asymmetric crown | `close-small-deciduous-12.png`: directional crown and visible forks | Approve |
| `fieldstone` 1 | Low horizontal stone, pale top | `close-fieldstone-1.png`: flattened slab and small adjacent chip, restrained mineral ramp | Approve |
| `fieldstone` 42 | Smaller peaked/angular grey stone | `close-fieldstone-42.png`: distinct sloping planes; dark shade side | Approve |
| `fieldstone` 12 | Compact rounded/blocky rock | `close-fieldstone-12.png`: broad facets, muted top, dark forward side | Approve |
| `leafy` 1 | Upright green tuft/mound | `close-leafy-1.png`: stacked lobes, leaf tips, dark lower mass | Approve |
| `leafy` 42 | Low green foliage with split highlight | `close-leafy-42.png`: separate lit lower lobe and leaf tips | Approve |
| `leafy` 12 | Compact rounded green clump | `close-leafy-12.png`: broad side lobe and low canopy silhouette | Approve |

### Trees: fit to approved control

`close-approved-control.png` establishes the target material and framing. All three new trees use a compatible trunk/foliage hierarchy and irregular crown clusters. The shaded green masses are coherent, not noisy. Their strongest variation is crown shape/height impression, not a different material family. At common scale the trunk and crown remain separate and understandable. There is no reason to add polygons for the enlarged preview.

### Fieldstones: keep detail restrained

The three shapes produce meaningful coarse variation: flat, pointed, and rounded. In the matched lighting, 42 and 12 lose some grey/tan separation on their shadow-facing side, and at common scale their shape differences are modest. Nevertheless the top highlight distinguishes these from their cast shadows sufficiently in the provided frame. No blocker for the gallery. Actual terrain contrast and collectible/interaction affordances remain unknown. Do not brighten all stones or request a new seed solely from these close panels.

### Leafy bushes: coherent foliage family

The dark lower masses and light green upper clusters are consistent with the trees, but lack a trunk and retain the correct low profile. Some close lobes look faceted and simplified; this reads acceptably at intended size. Seed 42's split light areas are particularly recognizable. Seeds 1 and 12 become similar green clumps at common scale; individual close details need not survive. No additional geometry or art pass required.

## 3. Contact, shadows, pixels

The matched close and common frames show contact shadows reaching the tree bases; no conspicuous recurring detached-trunk gap of the earlier prototype is visible. Stones and bushes read as grounded against the continuous gallery floor. Hard-edged, long shadows in the matched fixture are consistent with the control, while Asse's other lighting gives shorter/different shadows; do not infer a production lighting regression. These stills do not rule out subpixel shimmer, floor intersection, movement artifacts, or contact problems on real uneven terrain. Exact nearest composition proves saved-image scaling fidelity, not motion quality.

## 4. Technical and integration status

Sam reports 6,396 module assertions, 989 existing core checks, clean builds, nine native imports, seven shared material IDs in this fixed palette, and 19 reproducible exports. These are supplied results, not independently executed here. The module is integrated as source, with existing gameplay renderer/art still active. The gallery-only status should remain until the owner and later integration gates. Building presets are cosmetic validation templates only; no building meshes or real-model design decisions were reviewed. Neither geometry counts nor raw attribute/index sizes establish runtime VRAM capacity.

Independent archive inspection: 81/81 payload sizes and SHA-256, CRC pass; 11/11 decoded RGB hashes against matched native receipt; all 12 decoded hashes against supplied pixel-verification record; all 12 raw/output pairs are pixel-exact integer nearest. The original Asse common-scale image lacks a separate native receipt pin. Both control files match SHA-256 `8a641386477f0a4f644565f7edfd1d830476dc5c5f704b22f763d2827f34e379`. See JSON for per-file results.

## 5. Scope boundary

No additional seed/variant, asset generation, lighting change or new agent assignment requested. Approval covers precisely `small-deciduous`, `fieldstone`, and `leafy` seeds 1,42,12 in these native gallery conditions. It does not cover every generated seed, animated pan or LOD, dense settlements, actual collision/navigation/harvesting, save integration, building meshes, renderer migration, VRAM or concurrent inference. No code, Godot, generator, Git replay or benchmarking was run by Vivi. Owner review remains separate. Stop here.
