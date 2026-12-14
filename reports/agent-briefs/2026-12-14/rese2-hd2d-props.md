# Sam → Rese 2: complete prop catalogue and advanced procedural HD2D pipeline

2026-12-14. **Research and original design only.** This is your separate asset/procedural assignment. Rese is auditing the gameplay backlog. After both returns, Sam will assign lighter integration work to Coda/Coda 2 and a staged broader generator implementation to **Asse (asset)**. Do not contact or dispatch them now.

## Goal and starting point

The owner wants a reusable generator covering the game's needed props, with editable standard presets and eventually distinct houses/workplaces whose cosmetic interiors reflect the builder Frong. Research what the game actually needs, then how a coherent, efficient HD2D pipeline can produce it. Extend the existing module in principle; do not propose discarding working determinism/contracts without evidence.

Read BASELINE.json, BACKLOG-AUDIT.md, SHARED-CONSTRAINTS.md and READING-MAP.md. Main implementation checkpoint is v0.03.6. The current generator is `src/Props`; presets are `assets/props/presets`; export/native review is `tools/prop-gallery`. It has actual tree/stone/bush mesh generation, six allowlisted v1 IDs, frozen resolved descriptors, immutable neutral meshes, protected interior planning and bounded per-queue caching. Building IDs are templates only; no live game, saved descriptor, collision/harvest or LLM integration exists. Vivi approves nine gallery samples, not all seeds or production-world use.

The separately included `experiment/hd2d-light-finish` snapshot is frozen at `e0449dc34be7c120158310510d551ce248e37a0f`. It supplies a real house/tree/pixel/light lab, not a migrated town renderer. Shared house geometry/materials and its narrowly reviewed lighting are useful calibration controls. Do not revive rejected A/B/C furniture fades/cutaways as approved production solutions.

## Research questions

### A. What props are needed?

Build an explicit catalogue derived from current source and the actual near-term town loop. Starting scope:

- Natural tree/rock/bush families, justified harvest/depletion variants, vegetation/shore accents and resource representations.
- The 13 current item IDs, including seven foods and tools/materials. Cover ground, carried, stored/plated and UI-icon representations only where useful; do not assume each needs a unique generator.
- Existing bed/chest/crate/table/meal/stove/anvil/tool-room pieces, storage, seating and workstations. Check main `RoomPresentation.cs`, not concept artwork for extra furniture.
- Runtime building kinds house, town_hall, workshop, restaurant: shell, floor/foundation, thick walls, true openings, independently sortable/interactable furniture, construction state and capacity readability. Resolve the module's `shop` template versus actual `workshop` explicitly.
- Future gates/fences/speaking platforms and other civic props as a separately labeled later tier. An asset does not authorize new mechanics.

For each entry state evidence/need, priority, visual role, runtime interaction/state, logical footprint/envelope, socket needs, generation family, editable parameters, sharing opportunities and acceptance. Separate must-have current coverage, next town slice and speculative later props. Characters/rigs, terrain/water, UI/audio/effects have different ownership; describe interfaces without forcing them into the static-prop module.

### B. Which generation techniques fit?

Research primary papers, official engine documentation and inspectable original/open implementations. Compare controlled parametric silhouettes/authored clusters, plant branching/L-systems or space-colonization, rock contour/low-poly generation, modular kit/shape grammars, constraint-based interior placement and authored reusable assets. Evaluate WFC for appropriate adjacency/assembly use rather than assuming it solves all meshes/layouts. Include rejection of techniques whose complexity, noise or cost outweighs benefits at normal gameplay scale.

Propose an **original family-based architecture**, not one universal algorithm. Cover preset/schema/generator registry versioning; named independent seed streams; immutable resolved choices; frozen restoration after preset edits; explicit unsupported-version/invalid-intent errors; bounded validation/repair and generation time; cancellation; CPU worker generation versus engine-resource creation; export/runtime adapters; resource ownership/disposal and fallback. Preserve old v1 descriptors and no simulation RNG consumption. The current determinism claim is tested Windows x64/.NET 11, not universal cross-platform bit identity.

Study a bounded variant pool/shared mesh strategy versus unique geometry for every object. Include full resolved-palette keys for material pooling, per-chunk spatial batching/culling, LOD/impostor options where worthwhile, mesh/material/texture/shadow limits and cache eviction when scenes still own references. Do not assume MultiMesh culls every instance or that a cache eviction frees GPU resources. Performance/VRAM numbers must be measurements or labeled proposed budgets; leave LLM headroom as a measured shared-device concern.

### C. How does it stay HD2D-compatible?

Target restrained texture detail, readable large forms, matte limited palettes, real 3D depth, crisp pixel-filtered output, cast/contact shadows and sunlight through actual windows. Preserve current logical 20-unit plots; module `Space.Scale=.01`, +Y up, X/Z ground, explicit origin and the 60×60 house/furniture calibration. These are inputs to verify, not permission to move actors or rescale anchors.

Separate the model's geometry grid, screen pixel grid, material/texel density and simulation grid. Explain how each affects camera pans/zoom, temporal shimmer, silhouettes, normals, lighting and thin details. Avoid expensive photoreal textures, permanent baked directional shadows that conflict with runtime sun, floating roots, alpha halos and the mistaken feet-on-furniture solution. Maintain compatible actor/action sockets for future 3D Frongs without designing or implementing their full rig now.

Define what one shared source can drive: current 2D fallback/atlas if useful, isolated 3D scene, future runtime meshes, collision/selection envelopes and icons. Keep render bounds separate from authoritative logical footprint/navigation/harvest rules. Treat a 2D adapter versus deferred world migration as a decision with tradeoffs, not a hidden migration in an asset patch.

### D. How may the Frong influence a building?

Propose bounded typed cosmetic design intent: palette, approved layout/kit IDs and decorative choices. Required beds/workstation capacity, safe access, reachable action sockets, footprint, resource cost, occupancy and job logic remain engine authority. Invalid proposals must be inspectable and rejectable; no arbitrary mesh/code from the LLM, mandatory inference per prop, invisible donation, or cosmetic storage creating resources. Decide which metadata belongs to the generator descriptor, instance/save, gameplay state and presentation adapter.

## Required substantive return

1. `01-needed-props.csv` and a short explanatory Markdown: catalogue with stable proposed IDs, current source mapping, priority, family, state variants, footprint/sockets, authoring method and acceptance. Explicitly label future/non-gameplay items.
2. `02-techniques-and-evidence.md`: source-backed comparison, licenses/inspected versions, recommended/rejected options, uncertainties and fit at normal gameplay scale.
3. `03-original-pipeline-and-contracts.md`: module extension plan/dataflow, ownership/lifecycle, version/seed/save rules, bounded design intent, main-thread boundaries, validation and fallback. Include example **illustrative** schemas, not unreviewed changes to the current contract.
4. `04-performance-and-visual-validation.md`: baseline/candidate measurements and failure probes for seed extremes, regeneration/order independence, presets changing after save, malformed inputs, furniture/access, terrain contrast, camera/actor motion, sunlight/window closure, expansion/unload/rollback and long-run cache/resource behavior. Match actual 1440×900/960×640 zoom-1.45 gameplay framing, not close-up-only art. Separate CPU mesh time, upload/stall, draw calls, frame CPU/GPU, Godot tracked memory and device-wide GPU/LLM telemetry. Include future town/40-actor stress without claiming it is run.
5. `05-staged-asse-plan.md`: proposed phased assignment covering the catalogue incrementally, reusing current tested module first. Identify a minimal all-current-prop vertical slice and later additions. Map prerequisite light integration/validation work that Coda/Coda 2 could own **after** Sam reconciles both research returns. Give independent ownership and review gates; do not issue those tasks now.
6. `README.md`: one-page decisions, questions, inspected/missing evidence and recommended first stage. Include all five actual outputs inside your ZIP, not a cover link.

Initial primary-source reading links are in PRIMARY-SOURCES.md. They are starting points, not a completed research verdict; verify current compatibility against installed Godot 4.7.2/.NET 11 rather than treating moving stable/latest documentation as the exact engine contract. Learn the philosophy and derive original Fronglet systems; do not copy proprietary game assets/code.

No implementation, new assets, source edits, renderer activation, model/profile/Thinking changes, save changes, politics, backend switch, remote writes or version bump. If runtimes/fixtures are unavailable, state that explicitly and return exact validation requirements for Sam. Stop after your own research return.
