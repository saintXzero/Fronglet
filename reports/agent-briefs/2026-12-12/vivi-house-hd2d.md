# Sam to Vivi — future-compatible house, visual review only

2026-12-12. The owner asks that the single-house proof carry forward into HD2D. Review the existing native results and reconcile the visual direction with the shared-source contract. This is your own package, separate from Coda 2's implementation package.

## What exists

Current reviewed house: `review/coda2-single-house-proof` at `6937d33b6d22251259f1da0dd61cbfe4cb98ccea`. It uses an original procedural **2D** atlas, not a real 3D asset. December5 native checks passed, but no final visual approval or production promotion was recorded. No new captures were taken for this handover.

The enclosed actual-game frames contain original/candidate pairs at real 1440x900 and960x640. Inspect normal zoom1.45 first, then close4.0: house silhouette/materials, window/foundation, bed/chest, selected standing faces, opaque sleeping bed, night and the unchanged three-sleeper hall. The kit now fades obstructing bed/chest pixels to45% for standing faces only. Judge whether this looks readable or too ghostlike; identify exact frame names. Do not mistake the illustrated marketing banner or schematic boards for gameplay evidence.

The full earlier 170-frame packet remains available to the owner; this smaller package includes24 representative frames and their original manifests. Manifests refer to the full runs, so frames not included here are historical coverage, not newly supplied images.

## New implementation direction

Coda 2 is being assigned one authoritative geometry/material/socket definition that produces the current atlas and a real glTF2.0/GLB house. Read `house-hd2d-contract.md`. We will retain the current game renderer and original-art fallback. A separate 3D import/calibration scene will prove reusability; the game is not switching to HD2D in this task.

Keep the roofless timber cottage, thick rear walls, recessed window, stone base, staggered floorboards, distinct bed/mattress/pillow/teal blanket and chest/clasp. Use restrained small palettes and consistent light. Separate base material colours from adapter-specific directional shading so future sunlight can move without conflicting painted cast shadows. Preserve Ground/Sun sprites and existing furniture/sleeping positions. Low texture complexity is a requirement, not a request for flat unreadable surfaces.

Dimensions are deliberately reconciled:60x60 ground,2-unit wall thickness,22 projected wall rise,4 projected foundation depth and2 projected front trim. The latter heights are not physical3D units; Coda must calibrate their conversion. The existing512x256RGBA8 atlas has eight128x128 cells, five used;0.5MiB describes decoded pixels, not measured VRAM. Keep source texels, projection units and display pixels distinct. Empty/assigned bed registration must match.

## Return requested

1. Review the present normal-play captures: approve-for-owner-review, revise, or reject, with filenames and concise reasons. This verdict applies to v1 only.
2. Give a small material/silhouette specification for the shared-source version. Identify what must be geometry, what can remain pixel material detail, and any visible risk from separating baked shading. Keep the current footprint, anchors and gameplay intact.
3. Specify the exact v2 shots needed for final review: matched current-renderer original/v1/v2 plus calibrated3D and changed-light views. Explain criteria for normal-zoom readability, crisp edges, no halos/shimmer, occupant visibility, day/night modulation and restrained future lighting.

Do not expand into terrain, other buildings, extra furniture, rays, full shadow systems, gameplay or cognition. Do not approve ungenerated production art or claim the existing PNG is future3D geometry. Coda/Sam must supply fresh native v2 captures and performance evidence before final visual approval. Return your recommendations in a separate package; the owner will relay them. No agents were contacted automatically.
