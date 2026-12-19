# Fronglet development instructions

Sam is the implementation engineer; Peter is the external architect. The owner relays reports; do not assume direct access to Peter.

Powa, Coda/Coda 2/Coda 3/Coda 4, Rese2, Vivi and Asse refer to the owner's separate external chats. Do not substitute local subagents for them unless the owner explicitly requests that. Prepare separate bounded handover packages; when requesting external work, pause for the owner's relayed return. Powa is reserved for short, difficult coding units because its higher reasoning usage shares the owner's allowance. Asse is the external asset builder: use bounded original-asset briefs with editable sources, exact scale/origin/material contracts and labeled previews; Sam validates native integration before promotion.

- Work in this repository. Godot is registered once in a shared tools folder; preserve that installation and never commit it. See docs/FOLDERS_AND_RUNTIME.md.
- Read README.md, docs/ARCHITECTURE.md, docs/DECISIONS.md, docs/KNOWN_ISSUES.md and reports/LATEST.md before significant changes.
- Build a runnable core before advanced expansion. Initial species: Ground and Sun; configurable default cap 40. Do not implement the Spirit, evolution, training or political systems yet.
- Godot 4 .NET / C#; keep engine-independent simulation separate from rendering and asynchronous inference. Fixed physical timestep; no synchronous inference on the render thread.
- Exactly one pending decision per creature. Bound queues, support cancellation, reject stale/invalid responses, and retain independent contexts. No silent model substitutions. Clearly label mock cognition.
- Models never control numeric state or access the real computer. Keep species separate from model profiles.
- Use original pixel art and procedural audio. Sentence-shaped meows and per-world Windows SQLite v3 snapshots with three rollback backups are implemented. Preserve legacy terrain geography, exact plot footprints, moved props, gameplay and per-save profiles; do not falsely label client concurrency or device-wide GPU telemetry as simultaneous model GPU execution.
- Read docs/OWNER_DIRECTION.md: the owner's isometric visual direction, seeded expandable chunks, mandatory Bionic local API, emergent tools/hints and eventual one-egg opening supersede conflicting handover defaults. The current adult clearing is a development fixture. Main-menu listing must not instantiate a world or contact models. Never replace loaded-world model profiles with global defaults.
- Never fabricate runtime checks or performance. Report measured values separately from estimates. Test small populations before scaling.
- Keep changes small and maintainable. Update docs and reports/LATEST.md at milestones, retain dated reports, commit coherent changes. Do not commit weights, credentials, caches, build products or the Godot engine.
- The initial handover is archived in docs/PRIMARY_HANDOVER_v1.4.txt and is the scope reference; user directions take precedence.

## Extended assignment — 2026-11-28

- Follow docs/EXTENDED_ASSIGNMENT_2026-11-28.txt in priority order. Preserve regressions/saves first, then substantial original world/sprite/retro UI polish, face before movement, local awareness, personal ownership/trade and bounded group conversations.
- Capture actual before/after Godot renders at several zooms/window sizes. Inspect and iterate; compilation alone is not visual acceptance. Store representative evidence under reports/visuals.
- Keep player placement resources unlimited; personal inventories and building stock remain finite, owned and transactional. Never duplicate items or infer attackers from corpse discovery.
- Perception is local, salient, deduplicated and persistent; reported claims remain distinct from witnessing. One active decision per creature, bounded group turns, survival priority.
- Commit independently tested subsystems throughout; push only to an authorized configured remote, never force push. Preserve owner config and personal saves.

## Owner refinement after usage reset

- Follow the two supplied menu/settings images as visual direction using original assets. Keep controls functional and ordinary diagnostics hidden.
- Tiny Frong names reveal near the cursor; selected Frongs have a silhouette outline.
- Emotional state derives from causal appraisals and changing needs, not simple independent point increments. Movement/social proposals consider utility, memory and local evidence. Keep motivations inspectable.
- Easily frightened Frongs use a deduplicated original vibrato scream when witnessing/discovering a death.
- Personal inventories, barter, dynamic groups, optional egg care and saved runtime settings are implemented; preserve their additive v3 migration and rollback tests.
- Word speech now uses a persistent per-world ID/seed dictionary. Register words on accepted speech, preserve motifs across sentences, retain complete utterances, and keep the readable frong-language.json export subordinate to authoritative SQLite/rollback state. Preserve the bounded audio pool and nonverbal fear screams.
- Dialogue keeps the latest three conversation outputs with smooth upward movement and a world/life-stage-scaled font. Cache layout and honor reduced motion.
- Current-setup benchmarking supersedes the fixed 50-context GUI test. The local Qwen3.5 4B/9B pair is verified with Thinking off and the official direct template; thinking-on runs remain host-limited. See docs/MODEL_COMPATIBILITY.md; never silently change saved thinking preferences or interpret hidden reasoning as the answer.
- World startup uses a curved CRT driven by real loader events and one real readiness context per represented profile. Never invent numeric progress. Preserve explicit fast-mode recovery, cancellation/partial-load cleanup and per-request deadlines after admission. The owner's later public-publication instruction supersedes Desktop-only registration: the authorized public remote is https://github.com/saintXzero/Fronglet.

## Release and cognition refinement — 2026-11-29

- Finished updates advance v0.01, v0.02 and onward. Keep project.godot version, visible menu/window label, release report and annotated Git tag consistent; do not bump for every working commit. Use tools/Bump-Version.ps1 once per finished update.
- Identify implementation commits as `Codex (AI)` / `codex-ai@fronglet.invalid`; preserve existing authors and owner authentication. See CONTRIBUTING.md. Never force push.
- Use **inference permits** for the weighted client budget: ordinary decisions cost one, meditation costs two. This is separate from conversation participants, population and backend prediction slots.
- Preserve queued conversation admission, bounded attributed retrieval, observation journals, subjective influence forests and self-review summaries through additive v3 snapshots and rollback. Hierarchy impressions do not grant global political authority or direct control of numeric stats.
- Calibrate current exact models before recommending presets; distinguish small isolated samples from sustained ecosystem evidence. Loaded small local contexts need the explicit measured client cache guard. Do not silently reload existing models or apply presets to owner saves.

## Owner delegation update — December 17, 2026

Most further implementation should be delegated through the external Dot chat, coordinating exactly six Astra 6.2 Max agents, not eight. Sam focuses on review, integration, local tests and small repairs. Prepare one bounded package with disjoint ownership and await one combined return; do not spawn a substitute local team or nested teams. Preserve original authors.

## Owner delegation/publication update — December 18, 2026

All new coding, research and other delegated work must go to the external Dot chat coordinating exactly six Astra 6.2 agents at Max or Ultra. Do not use internal agents or earlier named specialists for new work. Sam reviews, tests and integrates delivered returns; implementation repairs go back to Dot. This later direction takes precedence over earlier delegation rules. Push completed, tested milestones to the configured public feature branch when authorized; verify the remote ref and preserve uncommitted owner settings. Do not force push or silently change the default branch/release.

## Owner GUI exception — December 18, 2026

For the new pixel-art GUI task only, the owner explicitly requests 2–4 Astra agents. The handover uses exactly four external Astra 6.2 Max/Ultra workers, self-review and cross-review within that same team; no extra reviewer, nested or local agents. Build the actual pixel-art menus and every item/action icon without Imagegen. Main menu must render a small island, house/scenery and two Frongs with authored conversations and bounded sound, no LLM, simulation world or model initialization. Preserve existing functionality/owner settings; Sam validates and integrates. General future implementation retains the six-agent Dot rule unless the owner overrides it.

The bounded pixel-GUI PNG-check portability follow-up uses two external Astra6.2 Max/Ultra workers (PNG verifier and narrowly scoped cold-source GameUi font loader, with reciprocal tests/review), within the owner's GUI2–4-worker exception. It authorizes no application changes beyond that font loader and no artwork changes.

## Latest owner clarification — phased sky-blue GUI round

The active handover now uses TEN distinct external Astra6.2 Max agents across phases: two follow-up agents alongside two researchers; those researchers command FOUR NEW implementers total (two each); then TWO NEW agents independently review and build/verify the final combined ZIP. This replaces the earlier six-total reuse proposal and standalone two-agent GUI follow-up for this round. All ten use the same model/Max effort. This specific researcher-to-four-worker delegation is authorized; no further recursive or Sam-internal agents. The owner wants light sky blue as the dominant menu/interface color and stronger pixel-art text/borders, superseding the old pine/dark green GUI palette. Keep the native island/cottage/two scripted Frongs and zero menu LLM calls, no Imagegen. Preserve gameplay/backend/Thinking/saves. See reports/agent-briefs/2026-12-18/dot-phased-sky-pixel-gui.md and its ownership map. Sam prepares the handover and waits for one reviewed return.

## Owner v0.04 completion round — December 19, 2026

For the release-focused v0.04 assignment only, the owner now requests **6 + 6 = twelve distinct external Astra6.2 Max agents** coordinated by Dot: six implementers, then six independent testers/reviewers, reciprocal reviews, one combined return ZIP. No nested/extra/Sam-internal agents. This specific round supersedes the older six-total rule and completed GUI phases. Focus on the direct llama.cpp default/migration, inference/model lifecycle stability, measured capacity and Windows export/packaging. Preserve exact profiles/Thinking/saves, accepted pixel GUI and opt-in renderer/gameplay experiments; no broader roadmap work. See reports/agent-briefs/2026-12-19/dot-twelve-agent-v004.md and its ownership/acceptance/return contracts. Dot may prepare an explicitly labeled0.04 candidate, but cannot publish, move tags or change the owner live installation. Sam prepares/verifies the package and pauses for the owner-relayed return, then validates locally before release. General future work retains the six-agent rule unless the owner overrides it.
