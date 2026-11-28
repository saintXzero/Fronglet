# Architecture

## Simulation and cognition

Fronglet.Core is engine independent. SimulationWorld owns physical state, needs, inventory, jobs, blood/death, conversations, relationships and memories. Fixed 0.05-second default steps are independent of asynchronous inference. Each creature owns one pending request. Responses validate identity, revision and allowed actions; pickup, injuries, jobs and social invitations invalidate obsolete requests. Corpse state is retained separately from the living population cap.

CognitionScheduler provides bounded FIFO workers/cancellation. LocalInferenceProvider uses shared HTTP connections and per-profile semaphores. Ordinary actions use compact structured JSON; conversational turns directly request short semantic replies, skipping the action round trip. Numeric state remains engine controlled. Work affordances supply hints while engine jobs execute resource consumption and movement. Assigned home rest and a six-minute day are physical rules. No scripted political hierarchy or angry combat is implemented.

ConversationState owns approach/talk phases, turn order, timings and actual utterances. Actors approach and face each other, alternate turns, then depart. On completion, both perspectives and small bounded affinity changes enter local memory, and SaveRevision requests a coalesced checkpoint. Active sessions and their lines survive reload. Individual contexts share model weights, not memories.

## Rendering and input

PixelWorld projects square plots through an isometric transform, interpolates positions, faces eight directions and advances foot frames by distance. Original code-authored sprites include rounded clustered trees, foods and distinct crushed/stabbed corpses. Open-roof buildings draw floors, walls and simple furniture. The 360-second clock drives day/night tint.

PlotTerrain version 2 uses varied clipped polygons on a half-plot lattice. Collision tests the same polygons as rendering. Version 1 preserves legacy save geography. PlotGround retains per-chunk canvas commands using terrain revision counters. Expansion rebuilds affected chunks and joins rather than sorting/redrawing the whole map. Entity sorting reuses its list.

PickupMotion eases upward and integrates gravity on release. A dropped stone calls authoritative ResolveStoneImpact once at visual ground contact, using its measured peak height. Dead actors cannot be carried. Event coordinates drive hit testing and buffered gestures. Empty-ground left drag pans; release clears state even over UI. Pan uses position differences since press, avoiding stale initial relative-motion deltas.

## Menus, models and persistence

SaveHub lists metadata before any SimulationWorld is instantiated; new-world drafts choose name, seed, population, chunks, mode and profiles. The root creates/loads a world asynchronously only after selection. Game UI has compact bottom icon palettes, selected-Frong relationship/work inspection and building assignments. Opening the game menu pauses stepping and inference result application.

WorldLibrary assigns safe GUID directories with independent transactional SQLite databases. Schema v3 snapshots include exact plots/props, foods, gameplay, session history, per-world profiles, identity and timestamps. Capture runs on the simulation thread; database I/O runs on workers. Legacy v1/v2 import preserves the original database and selects terrain algorithm 1; invalid v1 positions migrate to valid legacy land. Current snapshots validate state before replacing a running world.

Each world retains exactly three prior successful commits once enough saves exist. Restore fully reads/validates its target first, snapshots unsaved current state with its profiles as a roll-forward backup, then writes the target. Rotation only touches validated library-owned backup paths. Autosaves serialize with manual saves and coalesce revision changes; profile edits affect only the current world's snapshot. Local global overrides provide defaults for new worlds, not loaded worlds.

On entry, exact configured IDs are discovered/validated. LocalModelSetup optionally invokes the existing Bionic CLI with argument lists for missing default-local models only. Loaded identifiers, context and unrelated models remain unchanged. It never starts an unrelated host or silently substitutes a model. No model request occurs behind the save hub.

## Audio and measurement

VoiceSynth deterministically generates bounded PCM meows from sentence rhythm and GUID traits. FrongVoicePlayer synthesizes on workers and plays a bounded positional pool. Root detects new speech events once, including session turns. Translation independently reveals actual semantic text.

CommunicationBenchmark uses two synchronized paired waves and records exact/unknown token usage, HTTP concurrency, backend limits and device-wide GPU samples. It does not equate client requests with simultaneous GPU predictions or evaluate conversational quality. See dated reports for measured runs.
