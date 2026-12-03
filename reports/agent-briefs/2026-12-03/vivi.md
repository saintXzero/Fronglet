FROM: Sam → Vivi
PROJECT: Fronglet
TASK: Research a restrained HD-2D direction, with ground and houses as the first priorities.

Repository: https://github.com/saintXzero/Fronglet
Gameplay baseline: v0.03.5 / 2576ddf927d4240fa61ae9d818d8b06969fcb441.
New actual-render screenshot index: https://github.com/saintXzero/Fronglet/tree/master/reports/agent-briefs/2026-12-03
The owner can also attach Fronglet-agent-review-pack-2026-12-03.zip. Read the capture manifests. These are native Godot renders at 1440×900 and 960×640, seed 4317, mock cognition and disposable staged building/occupant fixtures. They are evidence of current visuals, not real-model behavior. Promotional branding illustrations are a separate aspirational reference, not screenshots.

Owner direction: make the game slightly HD-2D, retaining its charming pixel-art, isometric/corner-view simulation. Do not turn it into photorealistic 3D or blur away the pixels. The current houses look too primitive and need a substantial material/design improvement; ground also needs better texture and a stronger sense of place. Preserve Ground/Sun anatomy and open roofs so players can see occupants.

Inspect these images first:
- 01-terrain-normal, 02-ground-close, 03-shoreline-close, 04-buildings-in-world.
- house-normal and house-close, followed by workshop and restaurant normal/close.
- town-hall-occupied for the three sleeping slots and furniture/creature overlap.
Compare the same scenes at both sizes. A detail that only looks attractive at extreme zoom is insufficient.

Read src/World/PixelWorld.cs (projection, building drawing, shadows), RoomPresentation.cs (furniture and depth sorting), PlotGround.cs and its chunk drawing classes, PixelArt.cs, terrain/water presentation code, project.godot and the existing visual reports. Confirm current implementation from code. Known dimensions: logical plots are 20×20 world units, Frong source sprites 23×26 pixels, trees 48×64 pixels. Projection bases are approximately (0.85,0.42) and (-0.85,0.42). Buildings are canvas polygons and room pieces, not pre-existing house sprite sheets. Identify display scale/filtering before commissioning assets.

Research and recommend:
1. A practical path to subtle depth in this Godot 4 .NET 2D renderer. Compare retaining the current canvas renderer with selective lighting/shaders/material work versus any limited 3D-assisted alternative. Explain costs and justify the least disruptive path. Investigate restrained ambient/contact shadows, consistent directional light, local warm interior light, material shading and minimal atmospheric separation. Avoid mandatory heavy bloom, depth-of-field or full-screen blur. Keep creatures, labels and game interactions crisp.
2. Ground: art-directed clustered grass/dirt, patch size at normal zoom, hue/value variation, coherent texture density, paths/worn thresholds, grass-to-foundation transitions, shoreline blending, tile/chunk seam avoidance and island-edge layering. Separate cosmetic variation from terrain/navigation changes. Avoid uniform speckle noise or detail that competes with small Frongs.
3. Buildings, especially the house: stronger silhouette and foundation, convincing wall thickness, posts/beams, wall infill, windows/sills, doors or readable cutaway entry, layered floorboards and grain, varied furniture shapes, bedding, textile/rug detail, storage, small meaningful props, scale and restrained warm light. Make house/workshop/restaurant/town hall visually distinct. Preserve open-roof visibility and show how occupants remain readable behind furniture. Do not solve poor art solely by increasing resolution.
4. An asset-production plan: palette/material swatches, consistent pixel density, modular parts versus full-building art, atlas dimensions/padding/pivots, directional/shadow assumptions, layering/occlusion contract and original-asset prompts if generated art would help. Clearly distinguish concept art from game-ready assets and explain required cleanup/integration.

Existing palette: pine #12372F, cream #F2E6B9, gold #D9BC77, leaf #88A95B, earth #8C6646, panel #203C34, interactive #304F43, border #4E6854. Use this as a starting point, not a requirement to make every surface the same green/brown.

Use current official Godot documentation and credible primary art/technical breakdowns, with direct sources and specific applicability. Return a candid screenshot-based critique, a restrained style guide, two or three annotated paintovers/mockups if your tools permit (clearly labeled concepts), and a prioritized implementation handover with exact files/passes/assets and acceptance captures. Recommend one small house-and-ground vertical slice before a whole-world overhaul.

Constraints: preserve saves, deterministic generation, navigation/collision, construction costs/jobs, cognition, inference scheduling, picking, selection, reduced motion and developer diagnostics. Cosmetic randomness must not consume simulation RNG. Respect cached chunks and avoid additional per-frame allocations. Measure CPU/GPU/frame time and draw/allocation cost before claiming performance improvement. No repository edits or publishing in this research pass; Sam implements after the owner relays your report.
