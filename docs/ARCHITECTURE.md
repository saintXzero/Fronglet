# Architecture

## Authoritative physical simulation

Fronglet.Core contains no Godot dependency. SimulationWorld owns positions, bounded needs, finite food, speech validity, participant-local memories, relationship changes and pickup state. Default stepping is 0.05 seconds with a bounded render accumulator. Each Frong has immutable identity, a species/model-profile reference, previous/current position, velocity, route and independent pending request. Position interpolation belongs to rendering. Route search uses square plots with sampled straight-segment checks and path smoothing; acceleration and arrival slowing reduce abrupt motion. Tree/stone collisions remain future work.

Pickup invalidates pending cognition and suspends creature movement. Release validates the drop surface; stone placement snaps to plot centers. The independent render-time PickupMotion spring lifts and follows the pointer, then integrates gravity. Very fast releases finish the initial visible lift before dropping. Re-catching a falling object retains its current height. Input hit testing uses the event's position through the inverse canvas transform so buffered fast drags cannot miss their source by reading a later global cursor position.

## Plots and rendering

A chunk remains 560x380 world units. Each logical plot is a 20x20 square; the starting map is three by three chunks. PlotTerrain hashes seed/global coordinates and cuts a ragged finite outline. Straight diamond-shaped ponds pass through plot diagonals, yielding split shoreline tiles. Physics uses the same wet/dry predicate as the rendered cut. Expansion adds plots and fills joining old void margins without replacing existing plots, modifications or moved props. Props only generate for the new chunk, preventing moved stones from respawning at their old locations.

PlotGround caches its CanvasItem drawing until topology/grid visibility changes. PixelWorld draws upright props and actors sorted by x+y, using an isometric plane transform and its inverse for input. PixelArt creates original shaded plot trees, rocks and eight distinct actor directions with foot frames. The small walking sprites have no whole-body vertical bob; distance, rather than world coordinates/time, advances their walk phase. Previous/current simulation positions interpolate at render frequency.

## Configurable cognition

IInferenceProvider takes immutable creature-specific context. Bounded FIFO scheduling, one pending request per creature, cancellation, timeout and stale revision validation isolate async HTTP work from authoritative world state. LocalInferenceProvider reuses HttpClient and per-profile semaphores. Exact returned API model IDs and action eligibility are validated. Invalid/truncated results fail visibly; mock is explicit only.

ModelConfigurationStore merges the shipped profiles with one validated atomic local override. ModelSettingsWindow discovers models from edited addresses and validates both exact IDs before applying. Request/sampling settings apply after the old scheduler is canceled; pending revisions are invalidated, while physical actions are retained. Context/backend parallel are load settings, not falsely represented as changed by client semaphores. Species caps limit new population, retaining already-existing creatures. A separate world-settings window saves next-launch seed/size/population configuration.

The compact adapter requests action-only JSON, then generates a short semantic utterance only after a speak choice. A nearby creature, recent memory and ordinary affordance hints enter context. No kings, roles or civilization outcomes are assigned. Small-model behavior can still be poor despite valid JSON.

## Meows and translation

VoiceSynth is a pure deterministic PCM16 synthesizer. Sentence-derived rhythm and melody drive a harmonic/formant meow contour. Creature GUID-derived traits control pitch, timbre, tempo, breath and vibrato. It generates no intelligible human speech. FrongVoicePlayer synthesizes on workers, queues bounded results and plays them through a capped positional AudioStreamPlayer2D pool with controlled gain. No sample extraction or neural TTS is used. Translation toggles semantic text independently of sound. Unique recognizable recipient sound-name reproduction remains future work.

## Measurement and saves

CommunicationBenchmark runs two synchronized waves for 50 independent paired contexts, bypassing gameplay client semaphores on purpose. It feeds actual first-wave partner utterances into replies. It records nullable provider token usage, success/failure, latency, peak client HTTP requests, native backend load limits and bounded nvidia-smi samples. GPU telemetry is device-wide and cannot prove weight placement or 50 simultaneous GPU predictions. The menu UI supports cancellation and writes detailed JSON under user://benchmarks/.

Version 2 snapshots store exact plot coordinates and props, including moved stones, alongside previous implemented world/creature state and PRNG continuation. Capture is on the simulation thread; SQLite commits occur on a worker with transaction/WAL/FULL synchronous protection. Version 1 data is explicitly imported into new terrain, retaining identity and memory. Pending HTTP requests and transient lift state are not saved. No creature is given filesystem, shell, browser or general network tools; the benchmark diagnostic is a player/developer action outside the action registry.
