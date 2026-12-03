# Decisions — 2026-11-28

## Owner directions — v0.02, 2026-11-29

- Publish the project publicly under saintXzero/Fronglet. This supersedes the earlier Desktop-only instruction. Keep AI changes attributable with `Codex (AI)` / `codex-ai@fronglet.invalid`; authentication remains the owner's account. Do not invent a personal AI GitHub account or rewrite old authors.
- Finished updates advance by 0.01 with matching annotated tags; working commits do not each bump the release. v0.01 marks the prior stable baseline; this milestone is v0.02.
- Use the owner's term **inference permits**. Population, conversation participants, client permits and backend prediction slots are different quantities. Meditation reserves two permits as one pending actor decision.
- Subjective hierarchy impressions are allowed by the new owner direction; global political authority, orders and imposed social ranks remain outside this milestone.
- Calibration does not apply itself. Native thinking requires observed reasoning plus completed workload; short retrieved-memory planning is an explicit fallback, not a hidden reinterpretation of reasoning.

## Latest gameplay and save-library revision

- Schema v3 is the current save format: one independent GUID world directory, embedded model profiles, and three rotating prior commits. Rollback validates its target before rotation and preserves the exact live current point for roll-forward. Legacy imports are non-destructive and keep algorithm-1 water geography.
- The main menu precedes simulation construction and model checks. Global files provide new-world defaults; loaded worlds and backups carry their own assignments. Optional exact local model loading now runs on world entry, not before the menu.
- Original rounded tree art and polygon-clipped lakes replace the previous stacky canopy and diamond ponds for new worlds. Collision and rendering share geometry. Per-chunk retained canvas commands reduce expansion work; measured CPU command-generation timings are not whole-frame/GPU/FPS claims.
- Dropped stones crush only when their visual gravity fall lands. Knife injuries cause ongoing bleeding and a distinct corpse. Weapons can be crafted; autonomous anger/combat remains future work.
- Basic gathering and work rules now support marked timber, axes, workshop recipes, fishing/cooking and assigned homes. Player-placed buildings appear immediately; autonomous planning/construction and hierarchy remain future work. The clock takes 360 simulated seconds per day.
- Conversation sessions own rendezvous, facing, alternating turns and departure. Both perspectives retain actual dialogue extracts and affinity changes. Direct conversational speech uses one request; latency improvement has not been measured against a matched baseline.

## Earlier decisions (historical scope)

1. Use the owner's C:\Users\GPT-CODEX\Documents\Fronglet repository root and preserve the adjacent Godot distribution. The first scratch files were relocated after the owner clarified the destination.
2. Godot.NET.Sdk 4.7.2 and net11.0 match the installed SDK/runtime. The engine reports 4.7.2.stable.mono.official.ed1daf0bf and permits major runtime roll-forward. Build and actual mock/live headless scene execution verified this environment. Revisit portability before packaging.
3. Restore Godot packages from the installed engine's nupkgs directory. No global NuGet changes or extra package dependencies are needed. SQLite uses the Windows-provided native library for the initial Windows-only target.
4. The owner's Bionic requirement supersedes the initial mock-only plan. Port 1234 refused connection; lms server status revealed port 1244. Exact requested API identifiers were discovered, loaded with context=2048 and parallel=4, and tested. Existing unrelated loaded models were left alone. Ground's available Q8_0 quantization was used and disclosed; the model family was not changed.
5. Rendering, physical simulation and async cognition are separate. Bounded FIFO scheduling plus per-model semaphores provides basic backpressure; each creature owns one pending request. No model may directly mutate numeric state or use real-computer tools.
6. Action-only structured responses are the small-model adapter. Initial combined action/speech output harmed behavior. Speech is generated in a second short request only after the creature selects speak. Explicit reasoning_effort=none and enable_thinking=false resolved the tested Sun reasoning-budget failure. Do not parse hidden reasoning as an action.
7. User requested near-Thronglets appearance and a corner view. Author original drooping-ear, large-eye, small-body pixel sprites, vivid palette and upright scenery over an isometric ground transform. No downloaded proprietary sprites are shipped. Final visual verification remains open because computer use was stopped.
8. Seeded 560x380 chunks and global terrain sampling preserve existing land when expanding. Keep 64 active chunks as a preview limit, not an infinite-world promise. Persist active chunk coordinates, state and simulation PRNG continuation.
9. Versioned snapshots inside transactional SQLite provide a first manual/autosave system without speculative normalized schemas. Capture world state on the simulation thread and do database I/O on a worker. Validate loaded state before replacing the running world. No network requests are persisted.
10. Local speech affects only its participants. Store bounded short memories and small engine-controlled affinity changes with cooldowns. Do not prescribe ranks, societies or political outcomes.
11. The owner revised canonical Genesis to one egg with a care/growth loop. Keep the current adult pair as a development fixture only; implement the egg/reproduction loop as the next gameplay milestone. Full construction, hierarchy, observation, audio and advanced expansion remain deferred.
12. Use dependency-free executable tests for simulation/scheduling/persistence plus optional real API evaluation. Report behavior quality separately from schema validity and short latency samples separately from sustained benchmarks.

## 2026-11-28 — Plot-world, voices and configurable cognition update

- The owner's detailed mobile-game direction supersedes the curved river/bridge presentation. Use 20x20 square plots, straight diagonal split shore tiles and ragged finite void borders; start with nine chunks. Preserve exact footprint and moved props in schema v2; explicitly import v1 worlds.
- Use 20 Hz physical stepping plus render interpolation, acceleration/routing and distance-driven foot frames. Remove vertical walking bob and author eight distinct small facing views. Input reads event positions for buffered fast drags. A spring handles lift/follow, while gravity accelerates release; fast releases finish their lift animation first.
- Expose editable API/model discovery, inference parameters, type caps and next-launch map/population controls. Store both model overrides atomically; never imply client settings reloaded backend context/parallel slots. Retain existing creatures when lowering caps.
- Use an original additive/formant meow synthesizer shaped by sentence rhythm/punctuation and immutable creature voice traits. Play bounded positional PCM audio; semantic translation is a separate toggle, not TTS.
- Add an isolated two-wave 50-context communication benchmark rather than claiming a 50-creature ecosystem benchmark. Report exact/unknown usage, native backend slots and device-wide GPU telemetry. Do not load duplicate model copies or reconfigure unrelated user models for the test.

## 2026-11-28 — Extended assignment and later owner refinements

- The two owner images establish the visual target: warm cream/gold over dark pine, illustrated floating-island menu, grouped settings and restrained pixel typography. Original generated menu illustration is decorative; controls remain native Godot and live world art remains independently authored code sprites.
- Emotions must be algorithmic causal appraisals, not independently incremented point counters. Persist causes/uncertainty; derive emotion views. Movement/social proposals use explicit utility and remembered local experience, while the model retains choice and the engine validates effects.
- Small names reveal near the cursor (100 screen pixels), with selected silhouettes outlined. Easily frightened witnesses/discoverers give a bounded vibrato scream once per death event, deduplicated across reload.
- Unlimited observer supplies supersede the earlier finite-player-stock prototype. Personal inventories and shared creature/building resources remain finite. Dead owners retain lootable items; exchanges are atomic, bounded, expiring and local.
- Group conversations keep the working pair case but allow listeners, joining/leaving, spatial seats and addressed/broadcast turns. Never infer all-to-all model responses or omniscient pre-arrival knowledge.
- Basic one-egg care/hatch/juvenile growth is now implemented. Reproduction, Sun lineage, autonomous construction planning, angry attacks, hierarchy and advanced civilizations remain deferred.
- No remote was configured during this session; commits are local. Preserve the owner's pre-existing config/world.json changes.
- The owner's current-setup test request supersedes the fixed 50-context menu test. Route actual living IDs through their assigned profiles and client limits; preserve the earlier stress runner only as explicit tooling. A single actor is a generation probe, never a conversation claim.
- Editable personality/start defaults apply to future lives. Explicit DevMode edits can change living individuals' traits/needs while preserving causal memories and item ownership. Emotions stay derived and cannot be directly set as arbitrary point counters.
- Thinking needs generation headroom beyond a tiny visible JSON budget. Expose a reasoning allowance, observe loaded context and preserve unknown usage. It is a combined host generation limit, not a verified independent hard reasoning cap. Never reinterpret hidden reasoning as a visible answer.
- Release game-created local model instances on leaving, profile replacement and normal exit. Preserve pre-existing user instances and unrelated models; use exact identifiers and an idle TTL as a crash fallback.
- The owner's word-language request supersedes sentence-dependent pitch hashing in production speech. Persist normalized words, sequential IDs and unique seeds per world; keep the motif independent of sentence context and retain speaker identity. Store vocabulary in rollback snapshots and export a readable per-world dictionary. Never omit later words to satisfy the old seven-syllable cap.
- Dialogue now keeps three chronological outputs per conversation with smooth upward reflow. Font, wrapping geometry and life-stage scale are world-relative, so text follows the creatures under zoom. Cache layout and honor reduced motion.
- Interpret the owner's four-square hearing diameter as radius two plots, and forward eight-square vision as a 90-degree cone. Record event witnesses at occurrence. Keep personal life beliefs, direct proof and uncertain testimony separate from world truth; only personally witnessed matching attacks may identify responsibility. Physical investigation and cause conclusions reappraise episodes rather than increment emotion meters. Conversation membership does not grant hearing outside range.


## 2026-12-03 — creation, dialogue length, plans and sound versions

- Creation is World / Models / Personality / Conversation. Personality subtabs represent type defaults, initially Ground and Sun, and remain extensible to configured types. Preview speakers sample those distributions; there is no disposable simulation world.
- Spoken replies request at most 180 visible answer tokens, preserving lower profile allowances and Thinking settings. One to three short sentences is guidance, never a sentence-count rejection, automatic cut or reason for another inference call.
- Preview model retention is explicit. Changing a model binding or leaving creation drains before releasing verified owned instances, while borrowed instances remain untouched. Sampling/prompt edits can reuse weights.
- Personal food promises are the first concrete persistent plan: an actually delivered own commitment plus a model choice is validated against finite food, inventory, locality and routes. Persist each physical step and its transfers; summaries cannot invent completed actions or numerical state.
- Sound 1.0 retains neutral word waveforms with sentence-level punctuation expression. Sound 2.0 offers richer deterministic contours and articulation. Both use the same persistent vocabulary IDs/seeds; the selected sound version belongs to the world and complete setup.
