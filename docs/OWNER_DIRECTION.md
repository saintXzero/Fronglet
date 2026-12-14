# Owner direction — 2026-11-28

## Final visual destination — 2026-12-13

The owner reinforced a lightly pixelated world with convincing 3D depth: shadows around/over houses, sunlight shafts across buildings and rays entering through window openings, in the HD2D direction. Keep textures restrained; geometry, lighting and depth should carry the scene.

Frongs must eventually be actual 3D characters rendered with a pixelated filter. This supersedes earlier wording that 3D Frongs were merely optional. Preserve recognizable Ground/Sun anatomy and expressive movement while keeping simulation, saves, world coordinates, interaction/picking and sockets independent of render representation. Calibrate actors, houses and camera together; use actual posed depth/coverage for future models.

Vivi's rejection of the full-occupant cutaway remains: it improves readability but can make a creature behind furniture appear to stand on top. A/B/C remain disabled review experiments. The destination above does not approve C, commission another cutaway variant or itself deliver a runtime 3D migration. See [the final review](../reports/2026-12-13-occupant-cutaway-verdict.md).

## Release direction — 2026-11-30

The owner requested final game testing and release of v0.03. Bionic stays in v0.03;
the direct llama.cpp switch is assigned to v0.04. Existing saves/model settings and
local configuration must remain intact. Historical direction below is retained.

## Latest implemented direction

The owner requested a savegame hub with custom new worlds and per-save model settings; three rollback backups preserving the live current point; rounded mobile-inspired trees; varied lakes; less costly chunk expansion; a compact five-icon toolbar with only Menu at the top; ground dragging and deselection; a relationship/memory inspector; timber designation, homes, workshops and restaurants; tools, fishing/cooking and more foods; knife bleeding and crushed deaths; a six-minute day; and approaching/facing/departing conversations with persistent participant perspectives. These are implemented as basic prototype systems. Autonomous angry combat is explicitly eventual. The one-egg opening, full care/growth, autonomous construction and hierarchy remain future milestones. Earlier descriptions below reflect the sequence of owner direction, not the current implementation status.

These later instructions supersede conflicting points in the primary handover.

- Project root: C:\Users\GPT-CODEX\Documents\Fronglet. Preserve its existing Godot installation.
- Visual target: closely resemble the Thronglets seen in Black Mirror: Plaything. Use original art with large heads, drooping ears, tall white eyes, small bodies/feet, vivid green terrain, blue water and a retro presentation. Ground remains earth brown; Sun remains golden yellow. The corner/isometric view should feel semi-3D, with upright sprites and visible open-roof building interiors.
- This is a simulation: creatures physically walk, perceive, communicate and eventually gather and construct. Future affordances include houses, gathering places, material sites, gates and speaking platforms. Supply tools and light hints, not assigned leaders or fixed civilization outcomes. Hierarchies should arise from actual interaction if they arise at all.
- Bionic is the local model host, not a development worker. Normal play requires it running a local API. The verified endpoint is http://127.0.0.1:1244/v1, superseding the handover's initial port 1234.
- Use Qwen3.5-0.8B Artemis and Qwen2.5-0.5B-Instruct. The owner's informal reference to Qwen2.5 0.6B was resolved against the explicit handover and discovered installed Qwen2.5 0.5B identifier. Ground's installed quantization is Q8_0; preferred Q6_K_L was not installed. No model family substitution was made.
- Generate a map from a seed at world creation and allow adding adjacent chunks to an existing save. Preserve existing terrain, identities, world history and modifications.
- The eventual canonical opening is a single egg. It hatches into the first creature and growth follows through mechanics. The two-adult scene is now a development fixture for model testing, not the final opening. Species/egg origin and conditions for introducing Sun descendants still need creative design before reproduction is implemented.
- Include the care-and-growth direction of the episode/game: feeding, bathing/cleanliness, play/stimulation, hatching/growth, communication and increasing population complexity. Do not treat fictional world takeover or a predetermined hierarchy as a required real system behavior.

## Reference evidence and scope

Netflix's official launch announcement describes hatching, feeding, bathing, entertaining and multiplying creatures. Its Tudum article describes keeping them clean, fed and exercised and later structures. These establish useful care-loop references; they do not establish that every mobile-game mechanic appeared in the episode.

- https://about.netflix.com/en/news/experience-black-mirror-like-never-before-introducing-the-long-lost-game
- https://www.netflix.com/tudum/articles/black-mirror-thronglets-mobile-game-news

Visual episode references inspected during implementation:

- https://cdn.thetab.com/wp-content/uploads/2025/04/22160658/VS-Netflix-BlackMirrorPlaything-2206.jpg
- https://tvobsessive.com/wp-content/smush-webp/2025/04/black-mirror-plaything-throng-700x461.jpg.webp

Downloaded reference images are research scratch files, not shipped assets. Sprite pixel maps were authored in code. One egg, bathing/play, construction and self-created hierarchy remain planned; this milestone does not claim them as implemented.

## Detailed refinement — 2026-11-28

The owner requested editable API/model/inference settings and limits; a larger more attractive starting map; synthesized sentence-shaped meows with optional readable translation; smooth Frong and stone pickup; smaller, fluid, eight-direction actors; shaded pixel trees on square plots; diagonal half-water/half-land tiles; and ragged tile edges extending into the void, with no curved stream/bridge. The owner additionally requested a menu test for 50 concurrent Frong communication contexts on GPU with measured token usage. These are implemented as the current prototype update, with benchmark client/backend/GPU distinctions reported explicitly. One-egg care/growth and construction remain subsequent work.

## Later owner refinement — 2026-11-28

The owner resumed after a usage reset and supplied two visual reference images: an illustrated floating-island main menu and grouped forest/cream Settings panel. They requested tiny cursor-radius names, an outline on the selected Frong, and algorithmic emotions/movement/social preferences rather than simple independent emotion-point data. They also requested strong-vibrato screams from easily frightened Frongs when a death is perceived. These refinements extend the ongoing assignment; they do not replace it. The chosen technical basis is persistent causal appraisal episodes, local evidence/uncertainty, explicit utility proposals, bounded inference and authoritative physical state. Technological ambition is a direction, not evidence of intelligence or consciousness.

## Continued refinement — 2026-11-29

The owner requested a persistent, learnable sound code: each normalized word receives a sequential ID and seed in its saved world's dictionary, then reuses a unique procedural motif across sentences and speakers. Export the mapping per save while retaining authoritative rollback snapshots. They also requested improved dialogue typography proportional to Frong size, three recent outputs and smooth upward reflow when another speaker replies. These additions preserve the ongoing GUI, personality and local-model work.
## Vivi visual workflow — 2026-11-30

The owner designated Vivi as the external visual agent. The owner supplies
screenshots and relays Vivi's generated assets and visual/coding recommendations;
Sam implements and validates them. The five branding images and P1–P5 handoff
arrived on 2026-12-01, lifting the requested image wait. The owner asked Sam to
work solo, repair new-game startup and verify real Bionic/LMS operation, then
implement visual priorities incrementally without decorative simulation changes.
The branding emblem does not create a new species. Source Frongs remain 23×26,
trees 48×64, and logical plots 20×20. See [Vivi's brief](VIVI_VISUAL_BRIEF.md).

Maintenance version v0.03.1 distinguishes this repair/presentation update without
moving the v0.03 tag. **v0.04 remains the direct llama.cpp migration.** Existing
owner configuration, model setups, saves, and borrowed loaded models must remain
intact. Subsequent visual reviews continue through owner-supplied screenshots.


## Procedural prop module — 2026-12-13

After finishing the current visual pass, delegate a separate reusable prop-generation module to the owner's external **Asse (asset)** chat (the owner corrected Powa). Standard editable presets start with stones, bushes and trees. Extend the recipe/design contract for future houses, shops and restaurants with slight interior variation influenced by the builder Frong's validated preferences. Keep generation deterministic and independent of simulation RNG; preserve saved/resolved choices, footprints, functional anchors, capacities and finite resources. Geometry, rendering/lighting and cognition remain separate. The first handover implements the prop module and basic presets in an isolated gallery; broader building art, live model-driven construction and production migration follow separate acceptance. No direct external messaging or local substitute agent.


## Camera-aware building visibility — 2026-12-14

Future HD2D houses should have clear doors; roofs disappear smoothly on close inspection, and only camera-facing/near-side obstructing wall bodies hide as the view rotates, leaving short base strips and readable door/window positions. Preserve physical geometry, occupants and shadows/light contracts. This requires a future roof/complete-shell variant, not changes to the current roofless P0 return. See [the planned feature and acceptance](BUILDING_VISIBILITY_PLAN.md). No implementation or production activation is claimed.
