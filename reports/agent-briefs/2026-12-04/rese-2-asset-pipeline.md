# Sam → Rese 2: how Codex and ChatGPT can produce Fronglet's visuals

2026-12-04. Research only; return a reproducible asset-production proposal. Do not implement or publish changes, spend money, subscribe to services or invoke more agents.

## Meaning and source

In this assignment, “models” means visual/3D game models and the assets used to render them. LLM replacement/training is outside scope. If you identify another interpretation the owner must decide, flag it without blocking the useful visual research.

Repository https://github.com/saintXzero/Fronglet; inspect `feat/state-and-living-hall` at `26f81ddcbc9f809ef4172c730403d25d85885be4`. The shared pack contains exact source, manifests, actual screenshots and the parallel Vivi brief. Current world art is C# canvas/pixel code, logical plots 20 units, Frong bitmaps 23×26, tree bitmaps 48×64; buildings are polygons and room pieces. There is no existing production 3D building pipeline to assume. Preserve the Ground/Sun designs and original asset provenance.

## Goal

Find the best practical division of work between Codex's code/tool execution and ChatGPT's image/concept capabilities to produce consistent, editable, high-quality but visually simple HD2D assets. A nice single illustration is not a validated modular game asset. Coordinate with Vivi's proposed renderer and pixel grid; leave overall art direction to Vivi.

## Compare and substantiate

1. Script-authored modular geometry in Godot versus Blender/Python-generated meshes versus hand-authored/procedural 2D sprites and atlases. Also evaluate image-assisted modeling or external AI 3D tools only if they offer a clear advantage. Research current actual tool/API/export capabilities, terms, commercial asset rights, local/offline options, costs and failure modes from primary official sources. Separate what Codex can directly automate here from what requires an installed tool, paid account, manual editing or another service. Do not assume a cloud agent can inspect this Windows workspace.
2. Define what ChatGPT should generate: mood references, shape sheets, material/palette guidance or texture candidates. Define what must be engineered and checked: dimensions, topology, pivots, UVs, consistent texel density, alpha edges, lighting orientation, exact sprite cells, animation alignment and export metadata. Compare reproducibility and editing costs. Explain how inconsistent multi-view images can be corrected; do not promise image generation supplies exact geometry or stable sprite sheets automatically.
3. Research low-detail paletted materials, grid-snapped meshes, orthographic renders, nearest filtering, reusable atlases and optional normal/height/depth information. Explain how pixel resolution is chosen, how it behaves under camera zoom and whether a shared light/shadow direction survives changing time of day. Avoid photoreal textures or a noisy detail-heavy pipeline.
4. Propose a version-controlled source-to-runtime workflow: generator inputs, editable source assets, deterministic seeds, validation, previews, exports, import settings and attribution/licensing manifest. Preserve reproducible rebuilding and allow one asset/material change to be reviewed or rolled back. Do not commit engine binaries, weights, credentials or generated caches.
5. Specify one small demonstrator: a house kit with floor, two wall orientations, corner, door/window and a bed/table, plus the same creature at the door and inside. List exact inputs, commands/tool steps, outputs, machine/human responsibilities and pass/fail checks. Provide a sprite-only fallback if the 3D route is unsuitable. Extend the specification to town hall/workshop/restaurant only after the house passes.

## Deliverable and boundaries

Return a concise comparison matrix, a recommended pipeline with alternatives, a staged reproducible recipe, capability/install requirements, estimated effort and costs explicitly labeled estimates, and a technical handoff Codex can implement. Include small example generator/schema/prompt templates if useful; do not create an oversized untested framework. Identify where human visual judgment remains necessary.

Use the supplied screenshots to define objective checks: coherent scale, eight-direction compatibility, readable silhouettes, correct open-roof interiors, occupied halls, seam-free modules, shadows, normal/close zoom and both viewport sizes. Give a performance/VRAM measurement plan suitable for a 12 GB GPU also serving local inference; do not assign an unmeasured safe budget. Preserve simulation/navigation/saves/settings/backend and do not bump a version. Cite dated official sources and clearly distinguish supported capability, experiment and conjecture.
