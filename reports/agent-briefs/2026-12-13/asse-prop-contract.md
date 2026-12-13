# Procedural prop contract — first module

## Separation and API

Implement a small `Fronglet.Props` library independent of Godot, simulation and inference. Use System.Numerics or neutral value types. Separate preset loading/validation, deterministic generation, resolved recipes and renderer adaptation. Avoid a general plugin framework or speculative abstractions. A request identifies preset ID/version, generator version, seed and optional validated design intent. A resolved recipe contains immutable geometry/material descriptions, local bounds, logical footprint and named sockets/roles. Return structured validation failures; unsupported future generators must be explicit, not disguised fallback success.

Provide a basic command-line or gallery route to preview/export multiple seeds through the same module. A thin standalone Godot 3D adapter may consume neutral generated data; it must not start a world or models. Do not fork another geometry implementation for previews. Keep the existing playable 2D assets as the normal fallback. Main Godot C# glob includes nested .cs: handle the new module's exclusions/project references carefully, without loading its gallery at game startup.

## Preset folder

Proposed layout (adjust names if justified):

```
assets/props/presets/
  trees/small-deciduous.v1.json
  stones/fieldstone.v1.json
  bushes/leafy.v1.json
  buildings/house.v1.json
  buildings/shop.v1.json
  buildings/restaurant.v1.json
```

First three must actually generate distinct bounded seeded props. Building files declare template/intent/role extension data and clear implementation status; full building generators/art are future work. Include schema version, stable ID, generator/version, units, bounded parameters, palette/material limits, geometry budget, footprint and origin/role metadata. Validate finite values/ranges, unknown IDs/versions, counts, material references and malformed input. Data must remain human editable. No editable owner settings are copied into defaults.

## Determinism and compatibility

Use a specified stable PRNG/hash and separate named substreams. Never consume simulation RNG, depend on iteration order or use string.GetHashCode for seeds. Same resolved request produces the same recipe; unrelated prop/chunk generation must not change earlier props. Document the determinism scope and use stable canonical recipe serialization/hash (quantized geometry if needed), not incidental JSON ordering or unqualified cross-platform floating-point promises.

Preset ID/version, generator version, seed and **resolved design choices** form a serialization contract. Round-trip that descriptor without rerolling; demonstrate that later preset edits cannot silently alter an already resolved recipe. Persisting these descriptors into the actual game save library is a separate integration task: no save migration in this unit. Cache generated resources with an explicit bounded policy and observable counts; avoid unique textures/materials per prop and per-frame regeneration. Report real mesh/attribute/index bytes separately from runtime VRAM. A tiny gallery is not a town-capacity benchmark.

## Visual/geometry contract

Original restrained woodland style; tapered forked tree trunk and a few irregular rounded canopy masses, compact varied stones and bushes. No dense texture packs, randomized noise on every face, transparent leaf cards, baked shadows, emissive materials or painted pixel grids. Render supplies light/pixelation. First props should be opaque, texture-free, use at most three matte materials and stay within the reference tree's provisional 1,500-triangle ceiling. Smaller stone/bush budgets are appropriate; state actual counts and limitations.

Neutral simulation uses square plots of **20 units**, X/Y ground. 3D adapter: simulation (X,Y) → glTF/Godot (X×0.01, elevation, Y×0.01), X/Z ground, +Y up, root at ground-contact center with applied transforms. Tree reference: height .380, canopy span .287, base diameter .044 in exported units, envelope height ≤.42 and canopy diameter ≤.30. Canopy overhang is visual; do not silently make it an authoritative navigation obstacle. Lab grass top is Y=-.045; that is an instance placement, not a baked tree-root offset. Existing roofless house footprint is 60×60 simulation units (3×3 plots), .6×.6 export, with independent bed/chest roles and sleep/chest sockets. Preserve original reference asset bytes and credits.

## Future Frong-designed interiors

Define a compact `DesignIntent`/`InteriorRecipe` extension now, with an example and tests. The builder can eventually propose approved palette IDs, a layout ID and optional decorative preferences. The module resolves these within a template's allowed slots/clearances. It does not accept arbitrary code/paths or let dialogue directly create resources. Keep functional roles, doors/access paths, sleeping/work anchors, occupancy and required furniture valid. Demonstrate two valid cosmetic arrangements plus rejection/fallback for blocked access, overlap, invalid IDs and out-of-budget input. A safe refusal remains inspectable; do not silently turn it into a successful plan.

This unit does not call an LLM, add autonomous design decisions, grant capacity/jobs, invent items or transfer timber/food. The simulation remains authoritative for construction costs, ownership, work and resources. Preserve current internal building kinds (`house`, `workshop`, `restaurant`, `town_hall`); `shop` is a future preset/type, not a new working game building. Renderer recipes cannot grant extra town-hall sleep slots or alter existing furniture anchors. No new building gameplay or house-art redesign is assigned.

## Acceptance and return

Meaningful tests: seed/substream stability across generation order; preset/descriptor round-trips and version handling; invalid finite/range/count/index/material data; bounded vertex/triangle/material counts and ground/bounds across a seed corpus; cache capacity/reuse; interior slot/clearance invariants and invalid intents. Run available .NET checks and a native gallery smoke if possible. Measure timing/memory only with named methods, sample sizes and limitations. Do not mirror code with tautological tests.

Return HANDOVER.md first, patch commit(s) against the pinned baseline, source/presets/tests, actual validation commands/results, a manifest and clearly labeled previews (native versus authoring). No remote writes, release bump, owner-data edits or production activation. Sam will replay/review, run full appropriate checks and send bounded visual evidence to Vivi. Stop after this one module.
