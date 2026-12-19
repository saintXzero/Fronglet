# Architecture

## v0.03.7 opt-in live world adapter

PixelWorld retains simulation/input/poses and original rendering. Its guarded Hd2dWorldScene consumes read-only live identities and shared ActorPresentationFrame values, references PropWorld/Props, and owns one disposable depth-consistent 3D viewport with bounded meshes/materials and dirty-chunk terrain. Unsupported content releases that view and restores the whole original path. No Core-to-PropWorld/Godot dependency or saved visual manifest was introduced. Future 3D actor rigs can replace the billboard presenter through the existing interface. [Acceptance and scope](../reports/2026-12-17-v0037-acceptance.md). Older module-isolation statements below precede this adapter.

## Independent procedural props

`src/Props/Fronglet.Props.csproj` owns versioned preset validation, stable named seed streams, resolved immutable mesh/descriptor data, bounded per-queue caching and protected cosmetic interior recipes. It depends on neither Godot nor simulation/inference. `assets/props/presets` holds the six v1 tree/stone/bush and template-only building presets. Resolved descriptors freeze the parameters/palette; they are not yet fields in actual world snapshots. Simulation continues to own placement, resources, jobs, occupancy and gameplay construction.

The main Godot project explicitly excludes the module/gallery C# and keeps the existing renderer active. `tools/prop-gallery` consumes the module in a standalone exporter, maps neutral surfaces to GLB and uses a separate native gallery. Future 2D/3D render and save adapters can reference these contracts without moving cognition or simulation into an asset generator. [Current acceptance and limits](../reports/2026-12-13-prop-module-integration.md).

## Isolated v0.03 candidate

The model-aware dispatcher reserves a ready actual instance before charging weighted inference permits, skips saturated instances, bounds outstanding actor/request identities and separates queue age from admitted deadlines. A noncooperative task retains its reservation until it returns; failed shutdown drain prevents model release and world resume. Runtime bindings separate saved resource choices from unique owned aliases. Atomic per-session lease intent/receipts verify current-session cleanup and preserve borrowed or ambiguous prior-session instances. See [backend contracts](BACKEND_STABILITY.md), [presentation contracts](CONVERSATION_PRESENTATION.md) and [local validation](../reports/2026-11-30-coda-backend-stability-review.md). Older sections below describe the released foundation; the candidate is not a complete v0.03 release.

## P6 interface candidate

The shared five-action pause contract, scoped settings, save/restore transitions and native fixture routes are described in [P6 interface contracts](P6_INTERFACE.md). No migration or backend policy change. Runtime acceptance pending.

## Queued cognition in v0.02

WorldSettings.Minds stores per-world CognitionTuning. A saved conversation-admission queue separates population from engaged speakers. CognitionScheduler uses a weighted InferencePermits gate: ordinary requests cost one; self review costs two. Queue ordering favors survival, ready responders and older routine eligibility. Existing per-profile HTTP admission remains independent of the global budget.

SocialMemory owns bounded attributed utterance archives, cached lexical retrieval and recent own speech. LocalInferenceProvider compacts offered evidence to the observed model context and optionally caches one short social focus per exchange/evidence key. Meditation is a single pending decision with an offered-goal contract and a saved intention summary. ObservationJournal persists a bounded event list; its influence forest is derived per observer, never a global authority assignment. Optional snapshot fields preserve older v3 worlds and ordinary rollback.

PlayCalibration observes hardware/backend configuration, probes mixed permit loads and runs serial paired conversations for each preset. A report records failures, usage and queue/decision times. Explicit UI selection alone applies verified profiles/tuning. The simulation scheduler is drained before calibration and restored after close/cancel. See COGNITION_AND_CALIBRATION.md for measurement limits.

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

On real world entry, resolve the explicit launch override or machine selection before model preparation. Fresh v0.04 installs require reviewed direct bindings; previously recorded Bionic remains explicit. Runtime endpoints and context/slot mappings belong to clones, never to the saved profiles or portable model setups. Direct mode retains its own process handles and never needs Bionic. The legacy route may use the locally installed Bionic CLI to load missing explicitly selected models. No model request occurs behind the save hub. See [the v0.04 runbook](RELEASE_V004.md).

## Audio and measurement

VoiceSynth deterministically generates bounded PCM meows from sentence rhythm and GUID traits. FrongVoicePlayer synthesizes on workers and plays a bounded positional pool. Root detects new speech events once, including session turns. Translation independently reveals actual semantic text.

CommunicationBenchmark uses synchronized message waves (pairs or odd-population rings) and records exact/unknown token usage, HTTP concurrency, backend limits and device-wide GPU samples. A single actor gets a generation probe. It does not equate client requests with simultaneous GPU predictions or evaluate conversational quality. See dated reports for measured runs.

The ordinary menu now supplies actual living participant IDs, names and registry profiles to RunForSetupAsync. Even populations pair, odd populations form a directed two-wave ring, one actor gets a single generation probe and zero actors cannot start. Current-setup requests obey per-profile client semaphores. The old explicit stress entry point remains isolated from the normal GUI. Assignments and actual request budgets are saved with the report; missing reasoning usage makes visible-only totals unknown.

## Causal appraisal, ownership and group communication

Appraisal.cs turns local perceptions into bounded causal episodes with explicit certainty, threat, loss, injustice, reward and novelty. Multiplicative saturation and component-specific half lives derive the six emotional channels; physiological vulnerability changes the interpretation of the same remembered event. Old v3 scalar fear/sadness receive an explicit legacy memory on migration. Emotion meters are output views. Relevant episodes survive low-salience clutter. Per-creature visited plots persist and rank future exploration; social utility ranks familiar/trusted company versus novelty, fear and travel cost. The LLM receives compact explanations, not every object.

PersonalEconomy.cs owns finite stack containers, stable personality, dropped items and exchange proposals. Accepted barter preflights cloned source/destination containers and commits both or neither. Offers do not mint/reserve duplicate possessions. Revalidation catches stale ownership, capacity, distance, death and repeated acceptance. Dead actors retain lootable belongings. Shared building stock and its world aggregate move together; tool equipment references an actual personal item. Player creation of offerings is an explicit unlimited affordance.

GroupConversations.cs retains legacy two-person founders while persisting dynamic membership, listeners, reserved joining seats, speaker history, message identities, intended recipients, topics and heard ranges. Approaching actors cannot speak until seated; addressed speakers receive priority and ordinary turns select one candidate. Survival and voluntary departure release only that member. Public claims keep their speaker and certainty; late joiners cannot read earlier transcripts. One pending decision per creature remains unchanged.

Lifecycle.cs adds an optional egg opening, care, stable preallocated child identity, hatching and juvenile maturation. Missing lifecycle data leaves old adults intact. All new systems use optional additive fields in v3 snapshots; v1/v2 terrain migration and v3 rollback remain supported. Settings persist inside WorldSettings; metadata includes the day duration to display correct savegame days.

Native close stops stepping, waits for serialized save I/O and quits only on success. A failed save keeps the scene alive. ModelResponseException categories distinguish model mismatch, invalid speech/JSON, truncation, transport and cancellation. LocalInferenceProvider counts actual chat HTTP attempts (including its single bounded parse/truncation retry), separate discovery GETs, and exact nullable token totals. Missing/cancelled usage is not fabricated as zero. Regression protocol tests use an injected HTTP handler; real Bionic evidence is separate.

PersonalityDefaults and initial needs live in WorldSettings and use additive defaults on older snapshots. Initialization applies them only to genuinely new Frongs/hatchlings. DevMode gates an atomic CreatureEdit API; values validate before mutation, stale cognition is invalidated, and emotions are recomputed from their causes. The UI persists changes through the ordinary world checkpoint path.

ModelRequestPolicy joins editable profile guidance with immutable action/speech contracts and calculates a combined visible-plus-reasoning generation allowance. Actual loaded context overrides stale load-time profile context; insufficient room fails before dispatch. ModelLeaseManager records only exact instances newly loaded through this process. World leave/profile changes/normal exit dispose cognition before bounded cleanup. Unload failures retain ownership for retry, and pre-existing instances are preserved.

VocalLanguage.cs assigns normalized words stable sequential IDs and collision-free sound seeds when speech is accepted. Its additive v3 snapshot is authoritative; WorldLibrary exports the readable `frong-language.json` projection after checkpoint/load/rollback. VocabularySynth generates complete independent word waveforms with stable motifs and speaker timbre. The audio mixer receives immutable token copies for worker synthesis. DialoguePresentation caches wrapping for the last three conversation lines, interpolates vertical offsets, and draws at world/life-stage scale; zoom does not independently resize the font.

ResponseMode offers automatic/schema/prompt-validated JSON/direct Qwen. Automatic mode uses the official closed-thinking template through raw completions for managed Qwen 3.5 4B/9B with thinking off, and prompt validation with thinking on. Other routes retain schemas. The exact schema/allowed choices move into the system contract; engine parsing and rejection remain unchanged. Hidden reasoning is never treated as the answer. Backend thinking support remains observable rather than assumed.

ModelBootScreen renders native terminal controls in a SubViewport and applies a curved phosphor shader to that screen only. ModelLoadProgress streams real CLI lines/percentages through progress callbacks; unavailable percentages remain indeterminate. Startup pauses the world, checks loaded instances/contexts and tests one real context per represented profile before enabling simulation. Cancellation reaches the CLI and HTTP requests. Explicit fast-mode recovery uses the ordinary profile-save/backup path. Partial model loads remain tracked for cleanup.

The CRT filter defines a rounded phosphor-cell/cross mesh in source-screen coordinates, then evaluates it through the same curved mapping as the text. Thus the grid bends with the glass. Linear source filtering, derivative-smoothed cell/tube boundaries and a four-sample subpixel resolve reduce shimmer and preserve readable glyphs. The inner tube uses a rounded distance-field mask. Reference images guide the procedural effect; their pixels are not shipped as assets.

Inference failures preserve HTTP status, server explanation, model and stage in DecisionResult.ErrorDetail and the creature inspector. Context overflow is distinguished from transport failure. Per-request deadlines begin after profile admission and reset for action/speech attempts; an outer scheduler deadline still bounds the entire logical decision.

Perception separates circular hearing (two-tile radius) from eight-tile, 90-degree forward sight. PublishEvent records witnesses immediately; body discovery cannot manufacture a past witness. DeathKnowledge owns personal life-status evidence and bounded panic/warning/investigation phases. Qualified injury mechanisms replace the original death appraisal; matching personally witnessed attacks are the only source of attacker identification. Reports remain attributed and uncertain. Actual hearing audiences accompany new conversation lines and constrain LLM context and summaries. New knowledge/reaction fields are additive v3 awareness data. See PERCEPTION_AND_DEATH.md.

Conversation founders reserve land positions 36 units apart, settle before speaking and preserve actual facing on interruption. A 0.35-second eligibility interval replaces the fixed 2.5-second generation delay. Pending replies may outlast the ordinary idle cutoff within a 90-second hard bound. Group markers and pending-reply bubbles identify engagement; selected ranges expose the same simulation senses. Death-interrupted dialogue stops rendering old speech. Headless UI tests skip the unsupported graphical CRT material; native captures render the actual shader.
