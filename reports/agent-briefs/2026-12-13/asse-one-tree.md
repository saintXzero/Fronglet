# Sam → Asse | First asset: one small leafy tree

2026-12-13. Owner-authorized asset prototype, separate from the pending lighting follow-up. Read this and `asset-contract.json` first; inspect the labeled references. Read lab code only if needed. Return one asset, not a pack.

## Build

Create one original stylized 3D deciduous tree to replace a primitive tree in the isolated HD2D lab. Give it a tapered woody trunk and an irregular rounded crown made of a few deliberate leafy masses. Preserve a clear silhouette at small display sizes. Restrained pine/leaf/earth colors, modest material variation; no dense bark/leaf texture, leaf cards, emissive surfaces, painted shadows or screen-space pixel grid. The renderer supplies pixelation and lighting.

Exact integration contract is in `asset-contract.json`: Godot/glTF X/Z ground, Y up, export convention 0.01 per simulation unit; root at ground contact, applied transforms, opaque PBR materials, bounded geometry. These are provisional prototype budgets, not measured population guarantees. Future animation/harvesting/physics belong to the game, not this model.

The owner also wants graphics-memory headroom for local LLMs. Keep this asset texture-free and report mesh attribute/index bytes in metadata when available; these are file/buffer sizes, not a runtime VRAM measurement or model-capacity promise.

## Return

- `delivery/tree-small.glb`, editable source (Blender scene or deterministic generator) and dependencies/rebuild command.
- `delivery/asset-metadata.json`: author Asse (AI), units, actual bounds, root transform, node/material names, triangle/primitive/material counts, texture use and generation seed if any.
- Short `HANDOVER.md`: files, actual checks, limitations. Up to four clearly labeled authoring previews if available. If export or runtime tools are unavailable, say so and return source as PARTIAL; do not fabricate GLBs, native captures or validation.

Do not change the supplied house, actor, shaders, fog, lights, camera, physics, save schema or gameplay. Do not fetch a whole checkout, spawn other agents, regenerate old evidence, commission more assets, push remotely or bump a version. No rig, LOD family or variations in this first unit.

## Evidence boundaries

Baseline lab `experiment/hd2d-light` @ `fcc18314ecb6d88e2f12e995ba82da1cf8ca8c1a`; the package is a hashed subset, not a complete checkout. Public Git may lag it. `reference/current-lab` supplies exact context, not files to modify.

Vivi approves isolated 3D/pixel/depth direction only. Lighting finish remains revise: shutter-closed haze, suspect bright strips/stipple and no native gameplay-size acceptance. Original lab frames are close framing (~5× intended house footprint). The derived scale proxy is explicitly NOT native gameplay. Existing block actor is a calibration target; its path intersects the bed. These are not tree-model defects and must not be hidden with new assets or lighting changes.

Sam will import your tree into an isolated copy, check pins/counts/bounds, capture actual close and gameplay-size views, inspect shadow/material response and measure cost. No integration or visual approval is assumed from this assignment. Keep the return concise and stop after this one tree.
