# Decisions — 2026-11-28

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
