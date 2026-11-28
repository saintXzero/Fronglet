# Architecture

## Physical world

src/Simulation/Fronglet.Core.csproj contains engine-independent simulation, inference adapters and persistence. It uses System.Numerics rather than Godot vectors. SimulationWorld.Step owns movement, bounded needs, finite food, sleeping, local speech and action completion. Rendering supplies a configurable fixed-step accumulator (default 0.1 seconds); catch-up is capped at 0.8 seconds per frame. This keeps stalls bounded but can discard wall-clock time. No offline progression exists.

Immutable GUID identities are assigned at birth, independent of species and model profiles. A small deterministic PRNG drives exploration candidates; its state is saved. Physical stepping is deterministic for the same state and accepted inputs. Full async cognition replay is not deterministic.

## Rendering and geography

PixelWorld generates separate 560x380 terrain textures for active chunks. Terrain samples use global coordinates and the world seed, avoiding geographic discontinuity at shared edges. Scenery uses a stable per-chunk seed. Adding an adjacent chunk leaves existing textures, entities and random simulation state intact. Four chunks start the world; 64 is the preview limit. Seed-dependent river geography and seeded scenery are implemented; biomes, elevation and caves are not.

Ground coordinates project through a 2:1-style diamond transform. Upright trees, rocks and Frong sprites are depth-sorted by x+y; cutaway shelter faces add height. Input uses the inverse projection, while simulation stays in world-plane coordinates. The implementation is 2D with an isometric presentation, not a 3D physics engine.

## Cognition

IInferenceProvider accepts immutable independent contexts. CognitionScheduler uses a bounded FIFO Channel, configurable workers, one outstanding request per creature, request cancellation and deadlines. Godot never waits synchronously on inference. Results are applied only while the world runs. Creature ID, request ID, action revision, action eligibility, finite targets, food availability, communication distance and cooldown are validated by the engine.

LocalInferenceProvider routes model-profile assignments to configurable endpoints, reuses an HttpClient and enforces per-profile semaphores (4 concurrent predictions each). GET /models validates exact IDs. The launcher additionally checks loaded instances through the local lms CLI and loads missing assigned models without unloading unrelated models. The HTTP discovery endpoint can list available but unloaded models, so discovery is not represented as loaded-state proof.

Small-model evaluation found action+speech JSON harmed decision quality. The adapter now uses an action-only JSON schema (maximum 32 output tokens), then a separate short speech request only if the creature chose speak. Both calls belong to one active creature decision. Explicit reasoning_effort=none and enable_thinking=false, plus template kwargs, disabled reasoning in the tested Sun request. Schema validity and exact returned model ID are checked; truncated/invalid output is rejected. No content is recovered from hidden reasoning fields.

Available actions carry ordinary survival and social affordance hints; there are no prescribed leaders or social outcomes. Nearby speech, a recent memory and current needs enter context. Numeric state remains authoritative in the engine. Rules rank opportunities in the prompt; actual choices remain model outputs and may be poor. Mock provider is an explicit development mode, never an automatic replacement.

## Local social state

Speak is valid only for a creature within 85 world units with a 20-second per-speaker cooldown. Each participant stores a timestamped memory; a third distant creature learns nothing. Relationship affinity changes are small and bounded. Memory retains at most 12 entries; semantic relevance retrieval, rich emotional associations and long-term memory are future work. Rendered Bii? bubbles are placeholders for future synthesized gibberish; there is no sound yet.

## Persistence

WorldSnapshots captures immutable lists and dictionaries on the simulation thread, dropping pending network requests. SqliteWorldStore writes a schema-versioned JSON snapshot inside SQLite on a background worker. Transactions, WAL, busy timeout and FULL synchronous mode protect commits. The adapter uses winsqlite3.dll on the initial Windows target. Normalized tables/migrations can replace the snapshot layout as the game matures. Save/load restores active chunk coordinates, seed, random state, time, identities, model assignments, implemented needs/actions, food, local memories and relationships. One save slot and a 60-simulated-second autosave are implemented.

No creature has filesystem, shell, browser or general network tools. Development launch/setup scripts are outside the in-game action registry.
